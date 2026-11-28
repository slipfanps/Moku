using System;
using System.Collections.Generic;
using System.Globalization;

namespace Moku.Core.Diagnostics;

public static class SettingsRepair
{
	public const int MinPort = 1024;

	public const int MaxPort = 65535;

	public static string Text(string? value, string fallback)
	{
		return value ?? fallback;
	}

	public static IReadOnlyList<T> List<T>(IReadOnlyList<T?>? list, IReadOnlyList<T> fallback, Func<T, bool>? keep = null) where T : class
	{
		if (list == null)
		{
			return fallback;
		}
		bool flag = true;
		foreach (T item in list)
		{
			if (item == null || (keep != null && !keep(item)))
			{
				flag = false;
				break;
			}
		}
		if (flag)
		{
			return list;
		}
		List<T> list2 = new List<T>(list.Count);
		foreach (T item2 in list)
		{
			if (item2 != null && (keep == null || keep(item2)))
			{
				list2.Add(item2);
			}
		}
		return list2.ToArray();
	}

	public static int Port(int value, int fallback)
	{
		if (value < 1024 || value > 65535)
		{
			return fallback;
		}
		return value;
	}

	public static IReadOnlyList<string> RecoveryCandidates(string path, Func<string, bool> exists)
	{
		if (exists(path) || !exists(path + ".tmp"))
		{
			return Array.Empty<string>();
		}
		if (!exists(path + ".bak"))
		{
			return new _003C_003Ez__ReadOnlySingleElementList<string>(path + ".tmp");
		}
		return new _003C_003Ez__ReadOnlyArray<string>(new string[2]
		{
			path + ".tmp",
			path + ".bak"
		});
	}

	public static bool TempIsNewer(DateTime fileWrittenUtc, DateTime tempWrittenUtc)
	{
		return tempWrittenUtc > fileWrittenUtc;
	}

	public static string BadCopyPath(string path, DateTime now)
	{
		return path + ".bad-" + now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
	}
}
