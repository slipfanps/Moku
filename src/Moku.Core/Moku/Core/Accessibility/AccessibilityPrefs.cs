using System;

namespace Moku.Core.Accessibility;

public static class AccessibilityPrefs
{
	// 200 %: WCAG 1.4.4 asks that text can be doubled. Windows' own text size goes to 225 %.
	public const double MaxTextScale = 2.0;

	public static double TextScale(double setting, int windowsPercent)
	{
		return Math.Clamp((setting > 0.0) ? setting : ((double)((windowsPercent > 0) ? windowsPercent : 100) / 100.0), 1.0, MaxTextScale);
	}

	public static bool Resolve(bool? setting, bool windows)
	{
		return setting ?? windows;
	}

	public static float NoticeSeconds(float seconds, bool longer)
	{
		if (!longer)
		{
			return seconds;
		}
		return seconds * 2f;
	}
}
