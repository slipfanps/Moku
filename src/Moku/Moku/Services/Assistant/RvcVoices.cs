using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;

namespace Moku.Services.Assistant;

/// <summary>One RVC voice the user put in the voices folder: the model and, when there is one, its index.</summary>
public sealed record RvcModel(string Id, string Name, string PthPath, string IndexPath, long Bytes);

/// <summary>What the safe check found for a model file (by its SHA-256).</summary>
public sealed record RvcCheck(bool Safe, bool Usable, string Detail);

/// <summary>
/// The user's own RVC voices («Свои голоса»), for personal use: <c>%APPDATA%\Moku\voices</c> (or
/// <c>MOKU_RVC_DIR</c>). The user brings the models; Moku downloads none. A <c>.zip</c> dropped there
/// is unpacked into a folder of its own (only .pth, .index and .json, no paths outside it). Conversion runs in
/// the user's Applio install (<see cref="FindApplio"/>) through <see cref="RvcHelper"/>.
/// </summary>
public static class RvcVoices
{
	private const long MaxZipEntry = 2_000_000_000L;

	private static readonly object Gate = new object();

	private static readonly Dictionary<string, RvcCheck> Checks = new Dictionary<string, RvcCheck>(StringComparer.Ordinal);

	private static readonly Dictionary<string, (DateTime Stamp, long Size, string Hash)> Hashes = new Dictionary<string, (DateTime, long, string)>(StringComparer.OrdinalIgnoreCase);

	public static string Root
	{
		get
		{
			string? environmentVariable = Environment.GetEnvironmentVariable("MOKU_RVC_DIR");
			if (!string.IsNullOrWhiteSpace(environmentVariable))
			{
				return Path.GetFullPath(environmentVariable.Trim());
			}
			return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Moku", "voices");
		}
	}

	/// <summary>Raised when a safe check finishes, so the settings can show it.</summary>
	public static event Action? CheckChanged;

	/// <summary>Unpacks new zips, then lists every .pth up to two folders deep with the index next to it.</summary>
	public static IReadOnlyList<RvcModel> Scan()
	{
		return Scan(Root);
	}

	internal static IReadOnlyList<RvcModel> Scan(string root)
	{
		try
		{
			Directory.CreateDirectory(root);
			foreach (string item in Directory.EnumerateFiles(root, "*.zip", SearchOption.TopDirectoryOnly))
			{
				Unzip(item, root);
			}
		}
		catch (Exception ex)
		{
			Log.Write("Assistant: voices folder unreadable: " + ex.Message);
			return Array.Empty<RvcModel>();
		}
		List<RvcModel> list = new List<RvcModel>();
		foreach (string item2 in Files(root, "*.pth", 2))
		{
			string text = Path.GetDirectoryName(item2) ?? root;
			string name = Path.GetFileNameWithoutExtension(item2);
			string[] array = Directory.GetFiles(text, "*.index");
			string indexPath = array.OrderByDescending((string f) => Path.GetFileName(f).Contains(name, StringComparison.OrdinalIgnoreCase)).ThenByDescending((string f) => Path.GetFileName(f).StartsWith("added", StringComparison.OrdinalIgnoreCase)).FirstOrDefault() ?? "";
			string id = Path.GetRelativePath(root, item2).Replace('\\', '/');
			list.Add(new RvcModel(id, name, item2, indexPath, new FileInfo(item2).Length));
		}
		return list.OrderBy((RvcModel m) => m.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
	}

	public static RvcModel? Find(string id)
	{
		if (string.IsNullOrWhiteSpace(id))
		{
			return null;
		}
		return Scan().FirstOrDefault((RvcModel m) => m.Id == id);
	}

	private static IEnumerable<string> Files(string dir, string pattern, int depth)
	{
		foreach (string item in Directory.EnumerateFiles(dir, pattern))
		{
			yield return item;
		}
		if (depth <= 0)
		{
			yield break;
		}
		foreach (string item2 in Directory.EnumerateDirectories(dir))
		{
			foreach (string item3 in Files(item2, pattern, depth - 1))
			{
				yield return item3;
			}
		}
	}

	/// <summary>
	/// Unpacks <paramref name="zip"/> into a folder named after it, once. Only model files are taken, flattened,
	/// so nothing can land outside that folder.
	/// </summary>
	internal static void Unzip(string zip, string root)
	{
		string text = Path.Combine(root, Path.GetFileNameWithoutExtension(zip));
		if (Directory.Exists(text))
		{
			return;
		}
		try
		{
			using ZipArchive zipArchive = ZipFile.OpenRead(zip);
			Directory.CreateDirectory(text);
			foreach (ZipArchiveEntry entry in zipArchive.Entries)
			{
				string text2 = Path.GetExtension(entry.Name).ToLowerInvariant();
				if (entry.Name.Length != 0 && (text2 == ".pth" || text2 == ".index" || text2 == ".json") && entry.Length <= MaxZipEntry)
				{
					string text3 = Path.GetFullPath(Path.Combine(text, entry.Name));
					if (text3.StartsWith(Path.GetFullPath(text) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && !File.Exists(text3))
					{
						entry.ExtractToFile(text3);
					}
				}
			}
			Log.Write("Assistant: unpacked voice " + Path.GetFileName(zip));
		}
		catch (Exception ex)
		{
			Log.Write("Assistant: could not unpack " + Path.GetFileName(zip) + ": " + ex.Message);
		}
	}

	/// <summary>SHA-256 of a model file, cached by its size and time.</summary>
	public static string Sha256(string path)
	{
		FileInfo fileInfo = new FileInfo(path);
		lock (Gate)
		{
			if (Hashes.TryGetValue(path, out var value) && value.Stamp == fileInfo.LastWriteTimeUtc && value.Size == fileInfo.Length)
			{
				return value.Hash;
			}
		}
		string text;
		using (FileStream inputStream = File.OpenRead(path))
		{
			text = Convert.ToHexString(SHA256.HashData(inputStream)).ToLowerInvariant();
		}
		lock (Gate)
		{
			Hashes[path] = (fileInfo.LastWriteTimeUtc, fileInfo.Length, text);
		}
		return text;
	}

	/// <summary>The safe check result for a model, or null while it has not run.</summary>
	public static RvcCheck? CheckOf(RvcModel model)
	{
		string key;
		try
		{
			key = Sha256(model.PthPath);
		}
		catch (Exception ex)
		{
			return new RvcCheck(Safe: true, Usable: false, ex.Message);
		}
		lock (Gate)
		{
			return Checks.TryGetValue(key, out RvcCheck value) ? value : null;
		}
	}

	internal static void Remember(RvcModel model, RvcCheck check)
	{
		try
		{
			string key = Sha256(model.PthPath);
			lock (Gate)
			{
				Checks[key] = check;
			}
		}
		catch (Exception ex)
		{
			Log.Write("Assistant: RVC model " + model.Name + " unreadable: " + ex.Message);
		}
		CheckChanged?.Invoke();
	}

	/// <summary>True when the user allowed this exact file (by hash) to load without the safe check.</summary>
	public static bool Allowed(AssistantSettings settings, RvcModel model)
	{
		try
		{
			return settings.RvcUnsafe.Split(';', StringSplitOptions.RemoveEmptyEntries).Contains(Sha256(model.PthPath));
		}
		catch (Exception)
		{
			return false;
		}
	}

	/// <summary>
	/// The Applio install the user chose for RVC, with the Python of its environment, or null when none is set or
	/// the folder has none. Moku only runs that Python; it never installs anything into the user's environment.
	/// </summary>
	public static (string Folder, string Python)? FindApplio(string configured)
	{
		if (string.IsNullOrWhiteSpace(configured))
		{
			return null;
		}
		string text = configured.Trim().Trim('"');
		string? text2 = PythonOf(text);
		if (text2 == null)
		{
			return null;
		}
		return (Path.GetFullPath(text), text2);
	}

	/// <summary>An Applio install in a usual place, offered in the settings; it is used only once the user picks it.</summary>
	public static string? SuggestApplio()
	{
		string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
		string[] array = new string[6]
		{
			Path.Combine(folderPath, "Videos", "MokuVoice", "Applio"),
			Path.Combine(folderPath, "Applio"),
			Path.Combine(folderPath, "Documents", "Applio"),
			Path.Combine(folderPath, "Desktop", "Applio"),
			Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Applio"),
			"C:\\Applio"
		};
		return array.Where((string f) => PythonOf(f) != null).Select(Path.GetFullPath).FirstOrDefault();
	}

	/// <summary>The Python an Applio folder runs with: its own env, a .venv/venv inside, or a venv next to it.</summary>
	internal static string? PythonOf(string applio)
	{
		try
		{
			if (!File.Exists(Path.Combine(applio, "rvc", "infer", "infer.py")))
			{
				return null;
			}
			string[] array = new string[5]
			{
				Path.Combine(applio, "env", "python.exe"),
				Path.Combine(applio, ".venv", "Scripts", "python.exe"),
				Path.Combine(applio, "venv", "Scripts", "python.exe"),
				Path.Combine(applio, "..", "venv", "Scripts", "python.exe"),
				Path.Combine(applio, "..", ".venv", "Scripts", "python.exe")
			};
			return array.Select(Path.GetFullPath).FirstOrDefault(File.Exists);
		}
		catch (Exception)
		{
			return null;
		}
	}
}
