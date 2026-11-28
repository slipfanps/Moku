using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.Win32;
using Moku.Platform;

namespace Moku.Services.Assistant;

/// <summary>
/// Finds what "открой телеграм" means: a launcher slot, a Start-menu shortcut or a well-known site.
/// Spoken Russian names are transliterated and matched loosely against shortcut names.
/// </summary>
internal static class AppFinder
{
	private static readonly Dictionary<string, string> Aliases = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		["хром"] = "chrome",
		["гугл хром"] = "chrome",
		["браузер"] = "browser",
		["эдж"] = "edge",
		["едж"] = "edge",
		["фаерфокс"] = "firefox",
		["файрфокс"] = "firefox",
		["яндекс браузер"] = "yandex",
		["телеграм"] = "telegram",
		["телеграмм"] = "telegram",
		["телега"] = "telegram",
		["дискорд"] = "discord",
		["стим"] = "steam",
		["спотифай"] = "spotify",
		["ворд"] = "word",
		["эксель"] = "excel",
		["иксель"] = "excel",
		["пауэрпоинт"] = "powerpoint",
		["аутлук"] = "outlook",
		["блокнот"] = "notepad",
		["калькулятор"] = "calculator",
		["проводник"] = "explorer",
		["диспетчер задач"] = "taskmgr",
		["настройки"] = "ms-settings:",
		["параметры"] = "ms-settings:",
		["терминал"] = "terminal",
		["вс код"] = "visual studio code",
		["вскод"] = "visual studio code",
		["визуал студио код"] = "visual studio code",
		["обс"] = "obs studio",
		["зум"] = "zoom",
		["скайп"] = "skype",
		["вотсап"] = "whatsapp",
		["ватсап"] = "whatsapp",
		["фотошоп"] = "photoshop",
		["блендер"] = "blender",
		["эпик"] = "epic games",
		["клод"] = "claude",
		["чат гпт"] = "chatgpt",
		["чатгпт"] = "chatgpt"
	};

	private static readonly Dictionary<string, string> Sites = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		["ютуб"] = "https://www.youtube.com",
		["youtube"] = "https://www.youtube.com",
		["вконтакте"] = "https://vk.com",
		["вк"] = "https://vk.com",
		["почта"] = "https://mail.yandex.ru",
		["почту"] = "https://mail.yandex.ru",
		["яндекс музыка"] = "https://music.yandex.ru",
		["яндекс музыку"] = "https://music.yandex.ru",
		["кинопоиск"] = "https://www.kinopoisk.ru",
		["карты"] = "https://yandex.ru/maps",
		["гитхаб"] = "https://github.com",
		["github"] = "https://github.com"
	};

	private static readonly Dictionary<string, string> Builtins = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		["notepad"] = "notepad.exe",
		["calculator"] = "calc.exe",
		["explorer"] = "explorer.exe",
		["taskmgr"] = "taskmgr.exe",
		["ms-settings:"] = "ms-settings:",
		["terminal"] = "wt.exe"
	};

	public static string Translit(string text)
	{
		StringBuilder stringBuilder = new StringBuilder(text.Length);
		foreach (char c in text)
		{
			stringBuilder.Append(c switch
			{
				'а' => "a",
				'б' => "b",
				'в' => "v",
				'г' => "g",
				'д' => "d",
				'е' => "e",
				'ё' => "e",
				'ж' => "zh",
				'з' => "z",
				'и' => "i",
				'й' => "y",
				'к' => "k",
				'л' => "l",
				'м' => "m",
				'н' => "n",
				'о' => "o",
				'п' => "p",
				'р' => "r",
				'с' => "s",
				'т' => "t",
				'у' => "u",
				'ф' => "f",
				'х' => "h",
				'ц' => "ts",
				'ч' => "ch",
				'ш' => "sh",
				'щ' => "sch",
				'ъ' => "",
				'ы' => "y",
				'ь' => "",
				'э' => "e",
				'ю' => "yu",
				'я' => "ya",
				_ => c.ToString(),
			});
		}
		return stringBuilder.ToString();
	}

	/// <summary>What to start for a spoken name: the target (path, URI, shell verb or URL), a label to say, and the catalog app.</summary>
	internal sealed record AppTarget(string Target, string Label, CatalogApp? App)
	{
		public bool IsWeb
		{
			get
			{
				if (!(Target == "browser"))
				{
					return Target.StartsWith("http", StringComparison.OrdinalIgnoreCase);
				}
				return true;
			}
		}
	}

	/// <summary>What to start (a path, a URL, or a shell verb) for a spoken name; null when nothing fits.</summary>
	public static (string Target, string Label)? Find(string spoken, IReadOnlyList<(string Path, string Label)> slots)
	{
		AppTarget? appTarget = Locate(spoken, slots);
		if (appTarget == null)
		{
			return null;
		}
		return (appTarget.Target, appTarget.Label);
	}

	/// <summary>
	/// A catalog app first (its launcher slot, its install on this PC, then its website), then the old loose
	/// match over launcher slots, Start-menu shortcuts and the Apps folder. Does file and registry I/O: call it
	/// off the island loop.
	/// </summary>
	internal static AppTarget? Locate(string spoken, IReadOnlyList<(string Path, string Label)> slots)
	{
		bool russian = spoken.Any((char c) => c >= 'а' && c <= 'я' || c >= 'А' && c <= 'Я');
		IReadOnlyList<CatalogApp> candidates = AppCatalog.Candidates(spoken);
		foreach (CatalogApp item in candidates)
		{
			string? text = Resolve(item, slots);
			if (text != null)
			{
				return new AppTarget(text, item.Label(russian), item);
			}
		}
		foreach (CatalogApp item2 in candidates)
		{
			if (item2.Web != null)
			{
				return new AppTarget(item2.Web, item2.Label(russian), item2);
			}
		}
		(string, string)? tuple = FindLoose(spoken, slots);
		if (!tuple.HasValue)
		{
			return null;
		}
		return new AppTarget(tuple.Value.Item1, tuple.Value.Item2, (candidates.Count > 0) ? candidates[0] : null);
	}

	/// <summary>True when the app is on this PC (not just its website).</summary>
	internal static bool Installed(CatalogApp app)
	{
		return Resolve(app, Array.Empty<(string, string)>()) != null;
	}

	/// <summary>
	/// How to start a catalog app on this PC, or null when it isn't installed: launcher slot, Windows command,
	/// exe path or App Paths entry, Store app, Start-menu / Apps-folder name, URL scheme, uninstall record.
	/// </summary>
	internal static string? Resolve(CatalogApp app, IReadOnlyList<(string Path, string Label)> slots)
	{
		if (app.Id == "browser")
		{
			return "browser";
		}
		foreach (var (text, label) in slots)
		{
			if (text.Length != 0 && LabelFits(app, label))
			{
				return text;
			}
		}
		if (app.Is(AppTraits.System) && app.Launch != null && app.Protocol == null)
		{
			return app.Launch;
		}
		foreach (string exe in app.Exes)
		{
			string? text2 = ExePath(exe);
			if (text2 != null)
			{
				return text2;
			}
		}
		if (app.Aumid != null && PackageInstalled(app.Aumid))
		{
			return InstalledApps.Prefix + app.Aumid;
		}
		if (app.Labels.Length != 0)
		{
			foreach (var (text3, label2) in AppsFolder().Concat(Shortcuts()))
			{
				if (LabelFits(app, label2))
				{
					return text3;
				}
			}
		}
		if (app.Launch != null && app.Protocol != null && ProtocolRegistered(app.Protocol))
		{
			return app.Launch;
		}
		if (app.Labels.Length != 0)
		{
			foreach (var (label3, path) in Uninstalled())
			{
				if (LabelFits(app, label3))
				{
					return path;
				}
			}
		}
		if (app.Is(AppTraits.System))
		{
			return app.Launch;
		}
		return null;
	}

	/// <summary>A shortcut or slot name that is this app: one of its labels exactly, or a «Label*» prefix.</summary>
	internal static bool LabelFits(CatalogApp app, string name)
	{
		string text = name.Trim();
		foreach (string label in app.Labels.Append(app.Name))
		{
			if (label.EndsWith('*'))
			{
				string text2 = label.TrimEnd('*').TrimEnd();
				if (text.Equals(text2, StringComparison.OrdinalIgnoreCase) || text.StartsWith(text2 + " ", StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
			else if (text.Equals(label, StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
		}
		return false;
	}

	/// <summary>A full path with %VARIABLES% (one «*» folder allowed) that exists, or a bare exe name registered in App Paths.</summary>
	internal static string? ExePath(string exe)
	{
		try
		{
			if (!exe.Contains('\\'))
			{
				return AppPathRegistered(exe) ? exe : null;
			}
			string text = Environment.ExpandEnvironmentVariables(exe);
			if (text.Contains('%'))
			{
				return null;
			}
			int num = text.IndexOf('*');
			if (num < 0)
			{
				return File.Exists(text) ? text : null;
			}
			int num2 = text.LastIndexOf('\\', num);
			int num3 = text.IndexOf('\\', num);
			if (num2 < 0 || num3 < 0)
			{
				return null;
			}
			string path = text.Substring(0, num2);
			string searchPattern = text.Substring(num2 + 1, num3 - num2 - 1);
			string path2 = text.Substring(num3 + 1);
			if (!Directory.Exists(path))
			{
				return null;
			}
			foreach (string item in Directory.EnumerateDirectories(path, searchPattern).OrderByDescending((string d) => d, StringComparer.OrdinalIgnoreCase))
			{
				string text2 = Path.Combine(item, path2);
				if (File.Exists(text2))
				{
					return text2;
				}
			}
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
		{
		}
		return null;
	}

	private static bool AppPathRegistered(string exe)
	{
		foreach (RegistryKey item in new RegistryKey[2]
		{
			Registry.CurrentUser,
			Registry.LocalMachine
		})
		{
			try
			{
				using RegistryKey? registryKey = item.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths\" + exe);
				if (registryKey != null)
				{
					string? text = (registryKey.GetValue(null) as string)?.Trim('"');
					// Store aliases (mspaint.exe, wt.exe) have no readable target; the key alone is enough.
					if (string.IsNullOrEmpty(text) || File.Exists(text) || text.Contains("WindowsApps", StringComparison.OrdinalIgnoreCase))
					{
						return true;
					}
				}
			}
			catch (Exception ex) when (ex is System.Security.SecurityException || ex is UnauthorizedAccessException || ex is IOException)
			{
			}
		}
		return false;
	}

	internal static bool ProtocolRegistered(string scheme)
	{
		try
		{
			using RegistryKey? registryKey = Registry.ClassesRoot.OpenSubKey(scheme);
			return registryKey?.GetValue("URL Protocol") != null;
		}
		catch (Exception ex) when (ex is System.Security.SecurityException || ex is UnauthorizedAccessException || ex is IOException)
		{
			return false;
		}
	}

	/// <summary>A Store app is installed when the Apps folder lists it (or, before that list is ready, its package folder exists).</summary>
	private static bool PackageInstalled(string aumid)
	{
		IReadOnlyList<(string Path, string Label)> readOnlyList = AppsFolder();
		if (readOnlyList.Count > 0)
		{
			return readOnlyList.Any(((string Path, string Label) a) => a.Path.EndsWith("\\" + aumid, StringComparison.OrdinalIgnoreCase));
		}
		int num = aumid.IndexOf('!');
		string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages", (num > 0) ? aumid.Substring(0, num) : aumid);
		return Directory.Exists(path);
	}

	private static List<(string Path, string Label)>? _appsFolder;

	private static DateTime _appsFolderAt;

	/// <summary>Start's Apps folder (Store apps included), read on its own STA thread and kept for ten minutes.</summary>
	private static IReadOnlyList<(string Path, string Label)> AppsFolder()
	{
		List<(string, string)>? appsFolder = _appsFolder;
		if (appsFolder != null && DateTime.UtcNow - _appsFolderAt < TimeSpan.FromMinutes(10.0))
		{
			return appsFolder;
		}
		List<(string, string)> list = new List<(string, string)>();
		Thread thread = new Thread((ThreadStart)delegate
		{
			try
			{
				foreach (InstalledApp item in InstalledApps.List())
				{
					list.Add((item.ShellPath, item.Name));
				}
			}
			catch (Exception ex)
			{
				Log.Write("Assistant: Apps folder unreadable: " + ex.Message);
			}
		});
		thread.SetApartmentState(ApartmentState.STA);
		thread.IsBackground = true;
		thread.Start();
		if (!thread.Join(TimeSpan.FromSeconds(5.0)))
		{
			return appsFolder ?? new List<(string, string)>();
		}
		_appsFolder = list;
		_appsFolderAt = DateTime.UtcNow;
		return list;
	}

	private static List<(string Label, string Path)>? _uninstalled;

	private static DateTime _uninstalledAt;

	/// <summary>Installed programs from the uninstall records: their name and an exe (DisplayIcon or InstallLocation).</summary>
	private static IReadOnlyList<(string Label, string Path)> Uninstalled()
	{
		List<(string, string)>? uninstalled = _uninstalled;
		if (uninstalled != null && DateTime.UtcNow - _uninstalledAt < TimeSpan.FromMinutes(10.0))
		{
			return uninstalled;
		}
		List<(string, string)> list = new List<(string, string)>();
		(RegistryKey, string)[] array = new (RegistryKey, string)[3]
		{
			(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
			(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"),
			(Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall")
		};
		foreach (var (registryKey, name) in array)
		{
			try
			{
				using RegistryKey? registryKey2 = registryKey.OpenSubKey(name);
				if (registryKey2 == null)
				{
					continue;
				}
				foreach (string subKeyName in registryKey2.GetSubKeyNames())
				{
					using RegistryKey? registryKey3 = registryKey2.OpenSubKey(subKeyName);
					if (registryKey3?.GetValue("DisplayName") is string text && text.Length > 0)
					{
						string? text2 = UninstallExe(registryKey3);
						if (text2 != null)
						{
							list.Add((text, text2));
						}
					}
				}
			}
			catch (Exception ex) when (ex is System.Security.SecurityException || ex is UnauthorizedAccessException || ex is IOException)
			{
			}
		}
		_uninstalled = list;
		_uninstalledAt = DateTime.UtcNow;
		return list;
	}

	private static string? UninstallExe(RegistryKey key)
	{
		string text = (key.GetValue("DisplayIcon") as string) ?? "";
		int num = text.LastIndexOf(',');
		if (num > 0 && !text.Substring(num + 1).Contains('\\'))
		{
			text = text.Substring(0, num);
		}
		text = text.Trim().Trim('"');
		string fileName = Path.GetFileName(text);
		if (text.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !fileName.StartsWith("unins", StringComparison.OrdinalIgnoreCase) && !fileName.Contains("setup", StringComparison.OrdinalIgnoreCase) && !fileName.Contains("uninstall", StringComparison.OrdinalIgnoreCase) && !fileName.Contains("update", StringComparison.OrdinalIgnoreCase) && File.Exists(text))
		{
			return text;
		}
		return null;
	}

	/// <summary>The old loose match: sites, folders, a few aliases, launcher slots and Start-menu shortcuts.</summary>
	private static (string Target, string Label)? FindLoose(string spoken, IReadOnlyList<(string Path, string Label)> slots)
	{
		string text = IntentParser.Normalize(spoken);
		foreach (string item in new string[4] { "приложение ", "программу ", "игру ", "сайт " })
		{
			if (text.StartsWith(item, StringComparison.Ordinal))
			{
				text = text.Substring(item.Length);
			}
		}
		if (text.Length == 0)
		{
			return null;
		}
		if (Sites.TryGetValue(text, out string value))
		{
			return (value, spoken);
		}
		string? folder = Folder(text);
		if (folder != null)
		{
			return (folder, spoken);
		}
		string text2 = (Aliases.TryGetValue(text, out string value2) ? value2 : Translit(text));
		if (Builtins.TryGetValue(text2, out string value3))
		{
			return (value3, spoken);
		}
		(string, string, int) tuple = (null, null, int.MaxValue);
		foreach (var (text4, text5) in slots)
		{
			if (text4.Length != 0)
			{
				int num = Score(text2, text, text5);
				if (num < tuple.Item3)
				{
					tuple = (text4, text5, num);
				}
			}
		}
		foreach (var (text6, text7) in Shortcuts().Concat(AppsFolder()))
		{
			int num2 = Score(text2, text, text7) + 1;
			if (num2 < tuple.Item3)
			{
				tuple = (text6, text7, num2);
			}
		}
		if (tuple.Item1 == null || tuple.Item3 > 2)
		{
			return null;
		}
		return (tuple.Item1, tuple.Item2);
	}

	/// <summary>«загрузки», «документы», «рабочий стол»… as folder paths (or shell: folders).</summary>
	internal static string? Folder(string spoken)
	{
		string text = spoken.Replace("папку ", "").Replace("папка ", "").Trim();
		string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
		switch (text)
		{
		case "загрузки":
		case "загрузку":
		case "скачанное":
		case "downloads":
			return Path.Combine(folderPath, "Downloads");
		case "документы":
		case "мои документы":
		case "documents":
			return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
		case "рабочий стол":
		case "desktop":
			return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
		case "изображения":
		case "картинки":
		case "фотографии":
		case "фото":
		case "pictures":
			return Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
		case "музыку":
		case "музыка":
		case "music":
			return Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
		case "видео":
		case "videos":
			return Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
		case "корзину":
		case "корзина":
		case "recycle bin":
			return "shell:RecycleBinFolder";
		case "этот компьютер":
		case "мой компьютер":
			return "shell:MyComputerFolder";
		default:
			return null;
		}
	}

	/// <summary>0 = exact, 1 = starts with, 2 = contains or one letter off; higher is no match.</summary>
	internal static int Score(string latin, string spoken, string label)
	{
		string text = label.ToLowerInvariant().Replace("-", " ").Replace("_", " ")
			.Trim();
		if (text == latin || text == spoken)
		{
			return 0;
		}
		if (text.StartsWith(latin + " ", StringComparison.Ordinal) || text.StartsWith(spoken + " ", StringComparison.Ordinal))
		{
			return 1;
		}
		if (latin.Length >= 4 && (text.Contains(latin, StringComparison.Ordinal) || text.Replace(" ", "").Contains(latin.Replace(" ", ""), StringComparison.Ordinal)))
		{
			return 2;
		}
		string text2 = text.Split(' ')[0];
		if (latin.Length >= 5 && Math.Abs(text2.Length - latin.Length) <= 2 && Near(text2, latin))
		{
			return 2;
		}
		return 9;
	}

	private static bool Near(string a, string b)
	{
		int num = 0;
		int num2 = 0;
		int num3 = 0;
		while (num2 < a.Length && num3 < b.Length)
		{
			if (a[num2] == b[num3])
			{
				num2++;
				num3++;
				continue;
			}
			num++;
			if (num > 2)
			{
				return false;
			}
			if (a.Length > b.Length)
			{
				num2++;
			}
			else if (b.Length > a.Length)
			{
				num3++;
			}
			else
			{
				num2++;
				num3++;
			}
		}
		return num + (a.Length - num2) + (b.Length - num3) <= 2;
	}

	private static List<(string Path, string Label)>? _shortcuts;

	private static DateTime _shortcutsAt;

	private static IEnumerable<(string Path, string Label)> Shortcuts()
	{
		if (_shortcuts != null && DateTime.UtcNow - _shortcutsAt < TimeSpan.FromMinutes(10.0))
		{
			return _shortcuts;
		}
		List<(string, string)> list = new List<(string, string)>();
		string[] array = new string[2]
		{
			Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
			Environment.GetFolderPath(Environment.SpecialFolder.StartMenu)
		};
		foreach (string text in array)
		{
			try
			{
				if (!Directory.Exists(text))
				{
					continue;
				}
				foreach (string item in Directory.EnumerateFiles(text, "*.lnk", SearchOption.AllDirectories).Concat(Directory.EnumerateFiles(text, "*.url", SearchOption.AllDirectories)))
				{
					string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(item);
					if (!fileNameWithoutExtension.Contains("uninstall", StringComparison.OrdinalIgnoreCase) && !fileNameWithoutExtension.Contains("удал", StringComparison.OrdinalIgnoreCase))
					{
						list.Add((item, fileNameWithoutExtension));
					}
				}
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
			}
		}
		_shortcuts = list;
		_shortcutsAt = DateTime.UtcNow;
		return list;
	}
}
