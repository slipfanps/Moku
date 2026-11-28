using Microsoft.Win32;

namespace MokuSetup.Core;

/// <summary>HKCU only: the "Apps &amp; features" entry and the app's own startup entry.</summary>
internal static class Registration
{
	private const string UninstallRoot = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";

	public const string UninstallKeyName = "Moku";

	public static string UninstallKey => UninstallRoot + "\\" + UninstallKeyName;

	/// <summary>The same entry the app writes from Settings (StartupRegistration in the app), named <see cref="Brand.StartupValue"/>.</summary>
	private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

	public sealed record Existing(string InstallDir, string Version);

	/// <summary>The install this installer made before, if its folder still has the app (under its current or an older name).</summary>
	public static Existing? FindExisting()
	{
		using RegistryKey? key = Registry.CurrentUser.OpenSubKey(UninstallKey);
		if (key?.GetValue("InstallLocation") is string dir && dir.Length > 0)
		{
			string version = key.GetValue("DisplayVersion") as string ?? "";
			if (File.Exists(Path.Combine(dir, Paths.RecordFile)) || Brand.AllAppExes.Any(exe => File.Exists(Path.Combine(dir, exe))))
			{
				return new Existing(Paths.Normalize(dir), version);
			}
		}
		return null;
	}

	public static void WriteUninstallEntry(string installDir, string version, long installedBytes)
	{
		string exe = Path.Combine(installDir, Paths.AppExe);
		string uninstaller = Path.Combine(installDir, Paths.UninstallerExe);
		using RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallKey, writable: true);
		key.SetValue("DisplayName", Brand.DisplayName);
		key.SetValue("DisplayVersion", version);
		key.SetValue("Publisher", Brand.Publisher);
		key.SetValue("DisplayIcon", "\"" + exe + "\",0");
		key.SetValue("InstallLocation", installDir);
		key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
		key.SetValue("UninstallString", "\"" + uninstaller + "\" --uninstall");
		key.SetValue("QuietUninstallString", "\"" + uninstaller + "\" --uninstall --quiet");
		key.SetValue("EstimatedSize", (int)Math.Min(int.MaxValue, installedBytes / 1024), RegistryValueKind.DWord);
		key.SetValue("NoModify", 1, RegistryValueKind.DWord);
		key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
		key.SetValue("Language", 1049, RegistryValueKind.DWord);
	}

	/// <summary>Removes the Apps entry when it belongs to <paramref name="installDir"/> (another install keeps its entry).</summary>
	public static void DeleteUninstallEntry(string installDir)
	{
		string? location;
		using (RegistryKey? key = Registry.CurrentUser.OpenSubKey(UninstallKey))
		{
			if (key == null)
			{
				return;
			}
			location = key.GetValue("InstallLocation") as string;
		}
		if (string.IsNullOrEmpty(location) || Paths.SameFile(location, installDir))
		{
			Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, throwOnMissingSubKey: false);
		}
	}

	private static string? Target(RegistryKey? key, string valueName)
	{
		return key?.GetValue(valueName) is string value && value.Trim().Length > 0 ? value.Trim().Trim('"') : null;
	}

	/// <summary>True when a startup entry (current or older name) starts the app from <paramref name="installDir"/>.</summary>
	public static bool StartupPointsInto(string installDir)
	{
		using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKey);
		return Brand.AllStartupValues.Any(name => Target(key, name) is string target && Paths.IsInside(target, installDir));
	}

	/// <summary>
	/// On: the startup entry points at this install (an older-named entry for this install goes). Off: removed, but
	/// only entries that point into this install; one that starts another copy is left alone.
	/// </summary>
	public static void SetStartup(string installDir, bool enabled)
	{
		using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
		foreach (string name in Brand.AllStartupValues)
		{
			bool ours = Target(key, name) is string target && Paths.IsInside(target, installDir);
			if (enabled && name == Brand.StartupValue)
			{
				key.SetValue(name, "\"" + Path.Combine(installDir, Paths.AppExe) + "\"");
			}
			else if (ours)
			{
				key.DeleteValue(name, throwOnMissingValue: false);
			}
		}
	}
}
