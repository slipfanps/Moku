using System;

namespace Moku.Core.Performance;

/// <summary>
/// What a resource level does to Moku. One place for every renderer and service to read, so the levels
/// stay consistent: the island, the bar, the drawers, the glass capture, the stats sampler and the process.
/// </summary>
/// <param name="FrameRateCap">Highest frame rate for animations; infinity means the display's rate.
/// Applied as a whole-number vsync interval so frames stay evenly paced (165 Hz → 55 or 41 fps).</param>
/// <param name="MusicFrameSeconds">Shortest gap between visualizer frames (0 = as the Smoothness setting says).</param>
/// <param name="StillDecor">Continuous decorations (visualizer bars, pulses, scrolling titles) hold still;
/// opening and closing still animate.</param>
/// <param name="FlatSurfaces">Glass and acrylic give way to a flat fill of the same tint; the desktop capture stops.</param>
/// <param name="GlassFramesPerSecond">Ceiling for the desktop capture behind the glass (infinity = as set).</param>
/// <param name="StatsSeconds">Shortest gap between CPU/GPU/FPS readings for the game strip (0 = as set).</param>
/// <param name="Morph">The liquid morph between the island and its drawers may play.</param>
/// <param name="BelowNormalPriority">The process runs at BELOW_NORMAL priority.</param>
/// <param name="EcoQos">The process asks Windows for EcoQoS (PROCESS_POWER_THROTTLING_EXECUTION_SPEED).</param>
/// <param name="LowGpuPriority">The process's GPU scheduling priority drops to below normal.</param>
/// <param name="IdleWaitMs">How long the idle loop sleeps between checks when the pointer is away.</param>
/// <param name="ReleaseCaches">On entering the level, GPU and font caches are handed back.</param>
public sealed record ResourceProfile(
	ResourceLevel Level,
	double FrameRateCap,
	double MusicFrameSeconds,
	bool StillDecor,
	bool FlatSurfaces,
	double GlassFramesPerSecond,
	double StatsSeconds,
	bool Morph,
	bool BelowNormalPriority,
	bool EcoQos,
	bool LowGpuPriority,
	uint IdleWaitMs,
	bool ReleaseCaches)
{
	public static readonly ResourceProfile Normal = new ResourceProfile(
		ResourceLevel.Normal,
		FrameRateCap: double.PositiveInfinity,
		MusicFrameSeconds: 0.0,
		StillDecor: false,
		FlatSurfaces: false,
		GlassFramesPerSecond: double.PositiveInfinity,
		StatsSeconds: 0.0,
		Morph: true,
		BelowNormalPriority: false,
		EcoQos: false,
		LowGpuPriority: false,
		IdleWaitMs: 100u,
		ReleaseCaches: false);

	public static readonly ResourceProfile Saver = new ResourceProfile(
		ResourceLevel.Saver,
		FrameRateCap: 61.0,
		MusicFrameSeconds: 1.0 / 20.0,
		StillDecor: false,
		FlatSurfaces: false,
		GlassFramesPerSecond: 10.0,
		StatsSeconds: 0.25,
		Morph: true,
		BelowNormalPriority: true,
		EcoQos: false,
		LowGpuPriority: false,
		IdleWaitMs: 150u,
		ReleaseCaches: false);

	public static readonly ResourceProfile Minimal = new ResourceProfile(
		ResourceLevel.Minimal,
		FrameRateCap: 31.0,
		MusicFrameSeconds: 1.0,
		StillDecor: true,
		FlatSurfaces: true,
		GlassFramesPerSecond: 0.0,
		StatsSeconds: 0.5,
		Morph: false,
		BelowNormalPriority: true,
		EcoQos: true,
		LowGpuPriority: true,
		IdleWaitMs: 250u,
		ReleaseCaches: true);

	public static ResourceProfile For(ResourceLevel level)
	{
		return level switch
		{
			ResourceLevel.Saver => Saver,
			ResourceLevel.Minimal => Minimal,
			_ => Normal
		};
	}

	/// <summary>Presents per frame drawn: the smallest whole interval that keeps the rate at or under the cap (1–4).</summary>
	public int SyncInterval(double refreshHz)
	{
		if (!double.IsFinite(FrameRateCap) || FrameRateCap <= 0.0 || !double.IsFinite(refreshHz) || refreshHz <= FrameRateCap)
		{
			return 1;
		}
		return Math.Clamp((int)Math.Ceiling(refreshHz / FrameRateCap), 1, 4);
	}

	/// <summary>The frame rate animations actually run at on a display of <paramref name="refreshHz"/>.</summary>
	public double FramesPerSecond(double refreshHz)
	{
		return refreshHz / SyncInterval(refreshHz);
	}

	/// <summary>The glass capture rate to use, given the one the Smoothness setting asks for.</summary>
	public double GlassFps(double asked)
	{
		return FlatSurfaces ? 0.0 : Math.Min(asked, GlassFramesPerSecond);
	}

	/// <summary>The visualizer frame gap to use, given the one the Smoothness setting asks for.</summary>
	public double MusicSeconds(double asked)
	{
		return Math.Max(asked, MusicFrameSeconds);
	}

	/// <summary>The stats sampling gap to use, given the one the strip or widget asks for.</summary>
	public double StatsEvery(double asked)
	{
		return Math.Max(asked, StatsSeconds);
	}
}
