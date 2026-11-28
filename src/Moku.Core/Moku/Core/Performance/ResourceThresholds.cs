namespace Moku.Core.Performance;

/// <summary>
/// When each trigger steps in and how far it takes Moku down, for one aggressiveness.
/// Load triggers use hysteresis: on at <see cref="GpuHigh"/>/<see cref="CpuHigh"/> held for
/// <see cref="HighSeconds"/>, off only below the threshold minus <see cref="ReleaseMargin"/> held for
/// <see cref="ReleaseSeconds"/>. Window triggers (fullscreen, game in front) need <see cref="EnterSeconds"/>
/// of presence and <see cref="LeaveSeconds"/> of absence, so a splash screen or a quick Alt+Tab changes nothing.
/// </summary>
public sealed record ResourceThresholds(
	double GpuHigh,
	double CpuHigh,
	double HighSeconds,
	double ReleaseMargin,
	double ReleaseSeconds,
	double EnterSeconds,
	double LeaveSeconds,
	ResourceLevel FullscreenGame,
	ResourceLevel ExclusiveFullscreen,
	ResourceLevel WindowedGame,
	ResourceLevel FullscreenApp,
	ResourceLevel HeavyApp,
	ResourceLevel HeavyLoad,
	ResourceLevel HeavyLoadWithGame,
	ResourceLevel OnBattery,
	ResourceLevel LowBattery,
	int LowBatteryPercent = 20,
	double MinDwellSeconds = 2.0)
{
	/// <summary>Only the plain cases: exclusive or fullscreen games, a pegged GPU, a nearly flat battery.</summary>
	public static readonly ResourceThresholds Gentle = new ResourceThresholds(
		GpuHigh: 95.0, CpuHigh: 92.0, HighSeconds: 8.0, ReleaseMargin: 15.0, ReleaseSeconds: 12.0,
		EnterSeconds: 2.0, LeaveSeconds: 3.0,
		FullscreenGame: ResourceLevel.Saver,
		ExclusiveFullscreen: ResourceLevel.Minimal,
		WindowedGame: ResourceLevel.Normal,
		FullscreenApp: ResourceLevel.Normal,
		HeavyApp: ResourceLevel.Normal,
		HeavyLoad: ResourceLevel.Saver,
		HeavyLoadWithGame: ResourceLevel.Saver,
		OnBattery: ResourceLevel.Normal,
		LowBattery: ResourceLevel.Saver);

	/// <summary>The default: a game in fullscreen gets everything, a windowed game or a busy GPU gets most of it.</summary>
	public static readonly ResourceThresholds Balanced = new ResourceThresholds(
		GpuHigh: 85.0, CpuHigh: 85.0, HighSeconds: 5.0, ReleaseMargin: 15.0, ReleaseSeconds: 8.0,
		EnterSeconds: 1.0, LeaveSeconds: 4.0,
		FullscreenGame: ResourceLevel.Minimal,
		ExclusiveFullscreen: ResourceLevel.Minimal,
		WindowedGame: ResourceLevel.Saver,
		FullscreenApp: ResourceLevel.Saver,
		HeavyApp: ResourceLevel.Saver,
		HeavyLoad: ResourceLevel.Saver,
		HeavyLoadWithGame: ResourceLevel.Minimal,
		OnBattery: ResourceLevel.Saver,
		LowBattery: ResourceLevel.Minimal);

	/// <summary>Steps in early and all the way: for a weak PC or a laptop.</summary>
	public static readonly ResourceThresholds Aggressive = new ResourceThresholds(
		GpuHigh: 70.0, CpuHigh: 70.0, HighSeconds: 3.0, ReleaseMargin: 12.0, ReleaseSeconds: 6.0,
		EnterSeconds: 0.5, LeaveSeconds: 6.0,
		FullscreenGame: ResourceLevel.Minimal,
		ExclusiveFullscreen: ResourceLevel.Minimal,
		WindowedGame: ResourceLevel.Minimal,
		FullscreenApp: ResourceLevel.Saver,
		HeavyApp: ResourceLevel.Minimal,
		HeavyLoad: ResourceLevel.Minimal,
		HeavyLoadWithGame: ResourceLevel.Minimal,
		OnBattery: ResourceLevel.Minimal,
		LowBattery: ResourceLevel.Minimal);

	public static ResourceThresholds For(SaverAggressiveness aggressiveness)
	{
		return aggressiveness switch
		{
			SaverAggressiveness.Gentle => Gentle,
			SaverAggressiveness.Aggressive => Aggressive,
			_ => Balanced
		};
	}
}
