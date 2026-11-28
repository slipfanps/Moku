using System;

namespace Moku.Core.Activities;

public static class SensorConsent
{
	public readonly record struct Entry(string Name, bool NonPackaged, long? Start, long? Stop)
	{
		public bool IsStarted
		{
			get
			{
				if (Start.HasValue)
				{
					return Stop == 0;
				}
				return false;
			}
		}
	}

	public readonly record struct Self(string ExecutablePath, string PackageFamily);

	public static string? ExecutableName(string keyName)
	{
		int num = keyName.LastIndexOf('#');
		if (num < 0 || num == keyName.Length - 1)
		{
			return null;
		}
		return keyName.Substring(num + 1);
	}

	public static bool IsSameExecutable(string keyName, string runningPath)
	{
		return string.Equals(keyName, runningPath.Replace('\\', '#'), StringComparison.OrdinalIgnoreCase);
	}

	public static bool IsLive(Entry entry, Self self, Func<string, bool> isExecutableRunning, Func<string, bool?> isPackageRunning)
	{
		if (!entry.IsStarted)
		{
			return false;
		}
		if (entry.NonPackaged)
		{
			if (self.ExecutablePath.Length > 0 && IsSameExecutable(entry.Name, self.ExecutablePath))
			{
				return false;
			}
			if (ExecutableName(entry.Name) == null)
			{
				return true;
			}
			return isExecutableRunning(entry.Name);
		}
		if (self.PackageFamily.Length > 0 && string.Equals(entry.Name, self.PackageFamily, StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}
		return isPackageRunning(entry.Name) ?? true;
	}
}
