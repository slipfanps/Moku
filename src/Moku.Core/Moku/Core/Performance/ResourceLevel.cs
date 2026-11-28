using System;

namespace Moku.Core.Performance;

/// <summary>
/// How hard Moku holds back so a game (or anything else that keeps the GPU or CPU busy) gets the machine.
/// Ordered: a higher value saves more.
/// </summary>
public enum ResourceLevel
{
	/// <summary>Everything as set: display-rate animations, live glass, the visualizer.</summary>
	Normal = 0,
	/// <summary>Animations near 60 fps, the visualizer at 20 fps, the glass refreshed rarely, lower CPU priority.</summary>
	Saver = 1,
	/// <summary>Animations near 30 fps, decorations still, glass and acrylic replaced by a flat fill,
	/// desktop capture stopped, EcoQoS and a lower GPU priority.</summary>
	Minimal = 2
}

/// <summary>How readily the automatic mode steps in.</summary>
public enum SaverAggressiveness
{
	Gentle = 0,
	Balanced = 1,
	Aggressive = 2
}

/// <summary>What made the level what it is; several can hold at once.</summary>
[Flags]
public enum ResourceTrigger
{
	None = 0,
	FullscreenGame = 1,
	ExclusiveFullscreen = 2,
	WindowedGame = 4,
	FullscreenApp = 8,
	HeavyApp = 16,
	GpuBusy = 32,
	CpuBusy = 64,
	OnBattery = 128,
	LowBattery = 256,
	Forced = 512
}

public static class SaverKeys
{
	public const string Gentle = "gentle";

	public const string Balanced = "balanced";

	public const string Aggressive = "aggressive";

	public static SaverAggressiveness Parse(string? key)
	{
		return key switch
		{
			Gentle => SaverAggressiveness.Gentle,
			Aggressive => SaverAggressiveness.Aggressive,
			_ => SaverAggressiveness.Balanced
		};
	}

	public static string KeyOf(SaverAggressiveness value)
	{
		return value switch
		{
			SaverAggressiveness.Gentle => Gentle,
			SaverAggressiveness.Aggressive => Aggressive,
			_ => Balanced
		};
	}

	/// <summary>Reads a forced level ("normal", "saver", "minimal"), as the MOKU_RESOURCE_LEVEL variable gives it.</summary>
	public static ResourceLevel? ParseLevel(string? text)
	{
		return text?.Trim().ToLowerInvariant() switch
		{
			"normal" or "0" => ResourceLevel.Normal,
			"saver" or "eco" or "1" => ResourceLevel.Saver,
			"minimal" or "min" or "2" => ResourceLevel.Minimal,
			_ => null
		};
	}
}
