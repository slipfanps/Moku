namespace Moku.Core.Performance;

/// <summary>
/// What the automatic mode looks at, read once per check on the island loop.
/// Load figures are what everything else asks of the machine: Moku's own share is taken out,
/// so lowering its own frame rate never talks it back out of saving.
/// </summary>
/// <param name="Fullscreen">A window covers the island's whole monitor (borderless or exclusive).</param>
/// <param name="ExclusiveFullscreen">Windows reports a Direct3D exclusive-fullscreen app (QUNS_RUNNING_D3D_FULL_SCREEN).</param>
/// <param name="GameInFront">The foreground app is a known game, or the user's per-app rule calls it one.</param>
/// <param name="HeavyAppInFront">The foreground app is on the list of known GPU/CPU-hungry tools (renderers, benchmarks, encoders).</param>
/// <param name="Excluded">The foreground app is on the user's exception list: it never triggers saving.</param>
/// <param name="GpuPercent">Busiest 3D/compute engine, other processes only; null when unknown.</param>
/// <param name="CpuPercent">Whole-machine CPU use by other processes; null when unknown.</param>
public readonly record struct ResourceFacts(
	bool Fullscreen = false,
	bool ExclusiveFullscreen = false,
	bool GameInFront = false,
	bool HeavyAppInFront = false,
	bool Excluded = false,
	double? GpuPercent = null,
	double? CpuPercent = null,
	bool OnBattery = false,
	bool BatterySaver = false,
	int BatteryPercent = 100,
	bool SaveOnBattery = true);
