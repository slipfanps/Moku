using System;

namespace Moku.Core.Taskbar;

public static class TrayAnnouncements
{
	public const double GapSeconds = 31.0;

	public static double SecondsToWait(double now, double? lastAnnounced)
	{
		if (lastAnnounced.HasValue)
		{
			double valueOrDefault = lastAnnounced.GetValueOrDefault();
			return Math.Max(0.0, valueOrDefault + 31.0 - now);
		}
		return 0.0;
	}

	public static bool LeftOut(string className, string title)
	{
		if (title == "Lively WndProc")
		{
			return className.StartsWith("HwndWrapper[Lively;", StringComparison.Ordinal);
		}
		return false;
	}
}
