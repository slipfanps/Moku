namespace MokuSetup.Core;

/// <summary>Where things go. The app's own folders follow the app's rules, including its {Brand.EnvPrefix}* overrides.</summary>
internal static class Paths
{
	/// <summary>The app exe (see <see cref="Brand"/>): its startup entry and helpers expect this name.</summary>
	public const string AppExe = Brand.AppExe;

	public const string UninstallerExe = "MokuUninstall.exe";

	/// <summary>Written into the install folder: what was installed, so upgrades and the uninstaller remove exactly that.</summary>
	public const string RecordFile = "moku-install.json";

	public static string DefaultInstallDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Moku");

	/// <summary>Settings, logs and the web player profile: %APPDATA%\{Brand.DataFolder} (AppPaths.DataDirectory in the app).</summary>
	public static string DataDir => Override(Brand.EnvPrefix + "DATA_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Brand.DataFolder);

	/// <summary>Downloaded speech models (ModelStore.Root in the app).</summary>
	public static string ModelsDir => Override(Brand.EnvPrefix + "MODELS_DIR") ?? Path.Combine(LocalAppDir, "Assistant", "Models");

	/// <summary>Downloaded voices (VoiceStore.Root in the app).</summary>
	public static string VoicesDir => Override(Brand.EnvPrefix + "VOICES_DIR") ?? Path.Combine(LocalAppDir, "Assistant", "Voices");

	public static string LocalAppDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Brand.DataFolder);

	public static string TempDir
	{
		get
		{
			string dir = Path.Combine(Path.GetTempPath(), "MokuSetup");
			Directory.CreateDirectory(dir);
			return dir;
		}
	}

	private static string? Override(string name)
	{
		string? value = Environment.GetEnvironmentVariable(name);
		return string.IsNullOrWhiteSpace(value) ? null : Path.GetFullPath(value.Trim());
	}

	public static string Normalize(string path)
	{
		return Path.TrimEndingDirectorySeparator(Path.GetFullPath(Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'))));
	}

	public static bool SameFile(string a, string b)
	{
		return string.Equals(Normalize(a), Normalize(b), StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>True when <paramref name="path"/> is <paramref name="dir"/> or inside it.</summary>
	public static bool IsInside(string path, string dir)
	{
		string p = Normalize(path);
		string d = Normalize(dir);
		return p.Equals(d, StringComparison.OrdinalIgnoreCase) || p.StartsWith(d + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>Bytes in a folder tree, 0 when it does not exist.</summary>
	public static long SizeOf(string dir)
	{
		try
		{
			return Directory.Exists(dir) ? new DirectoryInfo(dir).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) : 0;
		}
		catch (Exception)
		{
			return 0;
		}
	}

	/// <summary>Free bytes on the drive that holds <paramref name="path"/> (or would hold it), or -1.</summary>
	public static long FreeSpace(string path)
	{
		try
		{
			string? root = Path.GetPathRoot(Normalize(path));
			return root == null ? -1 : new DriveInfo(root).AvailableFreeSpace;
		}
		catch (Exception)
		{
			return -1;
		}
	}

	/// <summary>
	/// Null when the folder can be used without administrator rights, otherwise the reason. Creates the folder
	/// to check, and removes it again if it was empty and new.
	/// </summary>
	public static string? CheckWritable(string dir)
	{
		try
		{
			string full = Normalize(dir);
			if (Path.GetPathRoot(full) == full)
			{
				return Loc.T("Выберите папку, а не корень диска.", "Choose a folder, not the root of a drive.");
			}
			foreach (Environment.SpecialFolder protectedFolder in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.Windows })
			{
				string p = Environment.GetFolderPath(protectedFolder);
				if (p.Length > 0 && IsInside(full, p))
				{
					return Loc.T("В эту папку можно писать только с правами администратора. Выберите другую.", "Only administrators can write to this folder. Choose another one.");
				}
			}
			bool existed = Directory.Exists(full);
			Directory.CreateDirectory(full);
			string probe = Path.Combine(full, ".moku-write-test-" + Guid.NewGuid().ToString("N"));
			File.WriteAllText(probe, "");
			File.Delete(probe);
			if (!existed && !Directory.EnumerateFileSystemEntries(full).Any())
			{
				Directory.Delete(full);
			}
			return null;
		}
		catch (Exception ex)
		{
			return Loc.T("В эту папку нельзя записать: ", "This folder cannot be written to: ") + ex.Message;
		}
	}
}
