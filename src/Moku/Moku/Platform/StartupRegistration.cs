using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Win32;
using Windows.ApplicationModel;

namespace Moku.Platform;

internal static class StartupRegistration
{
	private const string KeyPath = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";

	private const string ValueName = "Moku";

	private const string TaskId = "MokuStartup";

	private static volatile int _known = -1;

	private static string ExecutablePath => Environment.ProcessPath ?? "";

	private static bool IsInstalledCopy => ExecutablePath.StartsWith(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Moku", "current"), StringComparison.OrdinalIgnoreCase);

	public static bool IsEnabledQuick
	{
		get
		{
			int known = _known;
			if (known < 0)
			{
				return Remember(IsEnabled);
			}
			RefreshInBackground();
			return known == 1;
		}
	}

	public static bool IsEnabled
	{
		get
		{
			if (PackageIdentity.IsPackaged)
			{
				try
				{
					StartupTaskState state = StartupTask.GetAsync("MokuStartup").AsTask().GetAwaiter()
						.GetResult()
						.State;
					return (state == StartupTaskState.Enabled || state == StartupTaskState.EnabledByPolicy) ? true : false;
				}
				catch (Exception ex)
				{
					Log.Write("StartupTask query failed: " + ex.Message);
					return false;
				}
			}
			try
			{
				using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run");
				return registryKey?.GetValue("Moku") is string text && text.Length > 0;
			}
			catch
			{
				return false;
			}
		}
	}

	// Test and screenshot runs use a data folder of their own (MOKU_DATA_DIR): they must never
	// write or repoint the real Windows startup entry, which belongs to the copy the user runs.
	private static bool IsolatedRun => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MOKU_DATA_DIR"));

	public static void Repair()
	{
		if (PackageIdentity.IsPackaged || IsolatedRun)
		{
			return;
		}
		// Started with Windows under the old name? Keep that choice under the new one. // keep-old-name
		try
		{
			using RegistryKey old = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", writable: true);
			if (old?.GetValue("NotchPixel") is string) // keep-old-name
			{
				old.DeleteValue("NotchPixel", throwOnMissingValue: false); // keep-old-name
				old.SetValue("Moku", "\"" + ExecutablePath + "\"");
				Log.Write("Startup entry moved to the new name.");
			}
		}
		catch (Exception ex)
		{
			Log.Write("Startup rename failed: " + ex.Message);
		}
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run", writable: true);
			if (registryKey?.GetValue("Moku") is string { Length: not 0 } text)
			{
				string text2 = text.Trim('"');
				if (!string.Equals(text2, ExecutablePath, StringComparison.OrdinalIgnoreCase) && (IsInstalledCopy || !File.Exists(text2)))
				{
					registryKey.SetValue("Moku", "\"" + ExecutablePath + "\"");
					Log.Write("Startup entry pointed at " + text2 + "; now this copy.");
				}
			}
		}
		catch (Exception ex)
		{
			Log.Write("Startup repair failed: " + ex.Message);
		}
	}

	public static void RefreshInBackground()
	{
		Task.Run(() => Remember(IsEnabled));
	}

	private static bool Remember(bool enabled)
	{
		_known = (enabled ? 1 : 0);
		return enabled;
	}

	public static bool Set(bool enabled)
	{
		return Remember(SetCore(enabled));
	}

	private static bool SetCore(bool enabled)
	{
		if (IsolatedRun)
		{
			Log.Write($"Startup: left alone in an isolated run (asked for {enabled}).");
			return enabled;
		}
		if (PackageIdentity.IsPackaged)
		{
			try
			{
				StartupTask result = StartupTask.GetAsync("MokuStartup").AsTask().GetAwaiter()
					.GetResult();
				if (enabled)
				{
					StartupTaskState result2 = result.RequestEnableAsync().AsTask().GetAwaiter()
						.GetResult();
					return (result2 == StartupTaskState.Enabled || result2 == StartupTaskState.EnabledByPolicy) ? true : false;
				}
				result.Disable();
				return false;
			}
			catch (Exception ex)
			{
				Log.Write("StartupTask change failed: " + ex.Message);
				return IsEnabled;
			}
		}
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run", writable: true);
			if (registryKey == null)
			{
				return false;
			}
			if (enabled)
			{
				registryKey.SetValue("Moku", "\"" + ExecutablePath + "\"");
			}
			else
			{
				registryKey.DeleteValue("Moku", throwOnMissingValue: false);
			}
			return enabled;
		}
		catch (Exception ex2)
		{
			Log.Write("Startup registration failed: " + ex2.Message);
			return false;
		}
	}
}
