using System;
using System.IO;
using System.Linq;

namespace Moku.Configuration;

internal static class AppPaths
{
	public static readonly string DataDirectory = ResolveDataDirectory(Environment.GetEnvironmentVariable("MOKU_DATA_DIR"));

	private static readonly string LegacyDirectory = ResolveLegacyDirectory(Environment.GetEnvironmentVariable("MOKU_DATA_DIR"), DataDirectory);

	internal static string ResolveDataDirectory(string? dataDirOverride)
	{
		if (!string.IsNullOrWhiteSpace(dataDirOverride))
		{
			return Path.GetFullPath(dataDirOverride.Trim());
		}
		return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Moku");
	}

	internal static string ResolveLegacyDirectory(string? dataDirOverride, string dataDirectory)
	{
		if (!string.IsNullOrWhiteSpace(dataDirOverride))
		{
			return Path.Combine(dataDirectory, "legacy");
		}
		return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Moku");
	}

	public static string SettingsFile => Path.Combine(DataDirectory, "settings.json");

	public static string LogFile => Path.Combine(DataDirectory, "moku.log");

	public static void Migrate()
	{
		try
		{
			string text = Path.Combine(LegacyDirectory, "settings.json");
			if (!File.Exists(SettingsFile) && File.Exists(text))
			{
				Directory.CreateDirectory(DataDirectory);
				File.Copy(text, SettingsFile);
				File.Delete(text);
			}
		}
		catch (Exception ex)
		{
			Log.Write("Settings migration failed: " + ex.Message);
		}
	}

	// Moku had an earlier name. On the first start under the new name its old folders move over:
	// settings, voices and history (roaming), speech models (local), recordings and received files.
	// Anything already in the new folder wins, and the old folder goes once it is empty. It is the same
	// drive, so each move is instant. Test runs on their own data folder never migrate.
	private const string OldName = "NotchPixel"; // keep-old-name

	public static void MigrateFromOldName()
	{
		if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MOKU_DATA_DIR")))
		{
			return;
		}
		string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
		string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
		string videos = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
		string downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
		MoveMerge(Path.Combine(roaming, OldName), Path.Combine(roaming, "Moku"));
		MoveMerge(Path.Combine(local, OldName), Path.Combine(local, "Moku"));
		MoveMerge(Path.Combine(videos, OldName), Path.Combine(videos, "Moku"));
		MoveMerge(Path.Combine(downloads, OldName), Path.Combine(downloads, "Moku"));
	}

	private static void MoveMerge(string from, string to)
	{
		try
		{
			if (!Directory.Exists(from))
			{
				return;
			}
			if (!Directory.Exists(to))
			{
				Directory.Move(from, to);
				Log.Write("Moved " + from + " to " + to + ".");
				return;
			}
			foreach (string entry in Directory.EnumerateFileSystemEntries(from).ToList())
			{
				string target = Path.Combine(to, Path.GetFileName(entry));
				if (Directory.Exists(entry))
				{
					if (!Directory.Exists(target) && !File.Exists(target))
					{
						Directory.Move(entry, target);
					}
					else
					{
						MoveMerge(entry, target);
					}
				}
				else if (!File.Exists(target))
				{
					File.Move(entry, target);
				}
			}
			if (!Directory.EnumerateFileSystemEntries(from).Any())
			{
				Directory.Delete(from);
			}
			Log.Write("Merged " + from + " into " + to + ".");
		}
		catch (Exception ex)
		{
			Log.Write("Moving " + from + " failed: " + ex.Message);
		}
	}
}
