using System;

namespace Moku.Core.Motion;

public readonly record struct HoverDelays(double Normal, double Slim, double Overlay)
{
	public double Hidden => Slim;

	public const int DefaultMilliseconds = 150;

	public const int MinMilliseconds = 0;

	public const int MaxMilliseconds = 1500;

	public const double SlimFloorSeconds = 0.4;

	public const double OverlayFloorSeconds = 0.6;

	public const double CloseSeconds = 0.2;

	public static HoverDelays FromMilliseconds(int milliseconds)
	{
		double num = (double)Math.Clamp(milliseconds, 0, 1500) / 1000.0;
		return new HoverDelays(num, Math.Max(num, 0.4), Math.Max(num, 0.6));
	}

	public static bool CloseDue(double leftAt, double now, bool immediate)
	{
		if (!immediate)
		{
			return now - leftAt >= 0.2;
		}
		return true;
	}
}
