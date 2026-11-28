using System;

namespace Moku.Core.Motion;

public static class MotionPacing
{
	public const string Fluid = "fluid";

	public const string Balanced = "balanced";

	public const string Saver = "saver";

	public const string Default = "balanced";

	private const double SaverCeilingHz = 61.0;

	public static int SyncInterval(string motion, double refreshHz, bool onBattery, bool gameInFront = false)
	{
		if ((!gameInFront && !Saves(motion, onBattery)) || refreshHz <= 61.0 || double.IsNaN(refreshHz))
		{
			return 1;
		}
		return Math.Clamp((int)Math.Ceiling(refreshHz / 61.0), 1, 4);
	}

	public static double MusicFrameSeconds(string motion, bool gameInFront = false)
	{
		if (gameInFront)
		{
			return 0.05;
		}
		return (motion == "fluid") ? (1.0 / 60.0) : ((!(motion == "saver")) ? (1.0 / 30.0) : 0.05);
	}

	private static bool Saves(string motion, bool onBattery)
	{
		if (!(motion == "fluid"))
		{
			if (motion == "saver")
			{
				return true;
			}
			return onBattery;
		}
		return false;
	}
}
