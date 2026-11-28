using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Moku.Core.Activities;
using Moku.Platform;
using Windows.Management.Deployment;

namespace Moku.Services;

internal static class SensorAppNames
{
	private static readonly ConcurrentDictionary<string, string> Names = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	private const int MaxKept = 256;

	public static string Name(string id)
	{
		if (string.IsNullOrWhiteSpace(id))
		{
			return "";
		}
		if (Names.TryGetValue(id, out string value))
		{
			return value;
		}
		string text = Look(id);
		if (Names.Count >= 256)
		{
			Names.Clear();
		}
		Names[id] = text;
		return text;
	}

	private static string Look(string id)
	{
		try
		{
			if (id.Contains('\\'))
			{
				if (!File.Exists(id))
				{
					return SensorApps.GuessName(id);
				}
				FileVersionInfo versionInfo = FileVersionInfo.GetVersionInfo(id);
				string text = (versionInfo.FileDescription ?? "").Trim();
				if (text.Length == 0)
				{
					text = (versionInfo.ProductName ?? "").Trim();
				}
				if (text.Length == 0 || text.StartsWith("Microsoft® Windows®", StringComparison.Ordinal))
				{
					return SensorApps.GuessName(id);
				}
				return text;
			}
			if (id.Contains('_'))
			{
				return PackageName(id) ?? SensorApps.GuessName(id);
			}
		}
		catch (Exception ex)
		{
			Log.Write("Sensor app name for " + SensorApps.GuessName(id) + ": " + ex.Message);
		}
		return SensorApps.GuessName(id);
	}

	private static string? PackageName(string familyName)
	{
		string text = new PackageManager().FindPackagesForUser("", familyName).FirstOrDefault()?.DisplayName?.Trim();
		if (!string.IsNullOrEmpty(text) && !text.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase))
		{
			return text;
		}
		return null;
	}

	public static string IdOf(int pid, string processName)
	{
		if (pid <= 0)
		{
			return processName;
		}
		nint num = Win32.OpenProcess(4096u, inheritHandle: false, (uint)pid);
		if (num == 0)
		{
			return processName;
		}
		try
		{
			char[] array = new char[256];
			uint length = (uint)array.Length;
			if (GetPackageFamilyName(num, ref length, array) == 0 && length > 1)
			{
				return new string(array, 0, (int)(length - 1));
			}
			char[] array2 = new char[1024];
			uint size = (uint)array2.Length;
			return (Win32.QueryFullProcessImageNameW(num, 0u, array2, ref size) && size != 0) ? new string(array2, 0, (int)size) : processName;
		}
		finally
		{
			Win32.CloseHandle(num);
		}
	}

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetPackageFamilyName(nint process, ref uint length, [Out] char[] name);
}
