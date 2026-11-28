using System;
using System.Text.Json;
using Moku.Core.Performance;
using Moku.Platform;
using Xunit;

namespace Moku.Tests;

/// <summary>Auto mode for games: levels, triggers, hysteresis and what each level does.</summary>
public class ResourceSaverTests
{
	// A governor without smoothing, so every timing below is exact.
	private static ResourceGovernor Governor(ResourceThresholds? t = null) => new ResourceGovernor(t ?? ResourceThresholds.Balanced, smoothingSeconds: 0.0);

	/// <summary>Feeds the same facts every 0.25 s from <paramref name="from"/> to <paramref name="to"/>; returns the last time fed.</summary>
	private static double Run(ResourceGovernor g, double from, double to, ResourceFacts facts)
	{
		double t = from;
		for (; t <= to + 1e-9; t += 0.25)
		{
			g.Update(t, in facts);
		}
		return t - 0.25;
	}

	// ---- LoadLatch ---------------------------------------------------------------------------------

	[Fact]
	public void LoadLatch_TurnsOnOnlyAfterTheHoldTime()
	{
		LoadLatch latch = new LoadLatch { SmoothingSeconds = 0.0 };
		Assert.False(latch.Update(0.0, 90.0, high: 85.0, holdSeconds: 5.0, margin: 15.0, releaseSeconds: 8.0));
		Assert.False(latch.Update(4.9, 90.0, 85.0, 5.0, 15.0, 8.0));
		Assert.True(latch.Update(5.0, 90.0, 85.0, 5.0, 15.0, 8.0));
	}

	[Fact]
	public void LoadLatch_ADipBelowTheThresholdRestartsTheHold()
	{
		LoadLatch latch = new LoadLatch { SmoothingSeconds = 0.0 };
		latch.Update(0.0, 90.0, 85.0, 5.0, 15.0, 8.0);
		latch.Update(3.0, 80.0, 85.0, 5.0, 15.0, 8.0);
		Assert.False(latch.Update(5.0, 90.0, 85.0, 5.0, 15.0, 8.0));
		Assert.False(latch.Update(9.9, 90.0, 85.0, 5.0, 15.0, 8.0));
		Assert.True(latch.Update(10.0, 90.0, 85.0, 5.0, 15.0, 8.0));
	}

	[Fact]
	public void LoadLatch_HysteresisBandKeepsItOn_ReleaseNeedsTheMarginForTheReleaseTime()
	{
		LoadLatch latch = new LoadLatch { SmoothingSeconds = 0.0 };
		latch.Update(0.0, 95.0, 85.0, 5.0, 15.0, 8.0);
		Assert.True(latch.Update(5.0, 95.0, 85.0, 5.0, 15.0, 8.0));
		// 75 % is under the threshold but inside the band (85 − 15 = 70): stays on however long.
		Assert.True(latch.Update(6.0, 75.0, 85.0, 5.0, 15.0, 8.0));
		Assert.True(latch.Update(60.0, 75.0, 85.0, 5.0, 15.0, 8.0));
		// Below 70 % starts the release clock; 8 s later it lets go.
		Assert.True(latch.Update(61.0, 60.0, 85.0, 5.0, 15.0, 8.0));
		Assert.True(latch.Update(68.9, 60.0, 85.0, 5.0, 15.0, 8.0));
		Assert.False(latch.Update(69.0, 60.0, 85.0, 5.0, 15.0, 8.0));
	}

	[Fact]
	public void LoadLatch_ABlipBackIntoTheBandRestartsTheRelease()
	{
		LoadLatch latch = new LoadLatch { SmoothingSeconds = 0.0 };
		latch.Update(0.0, 95.0, 85.0, 5.0, 15.0, 8.0);
		latch.Update(5.0, 95.0, 85.0, 5.0, 15.0, 8.0);
		latch.Update(6.0, 50.0, 85.0, 5.0, 15.0, 8.0);
		latch.Update(12.0, 72.0, 85.0, 5.0, 15.0, 8.0);
		Assert.True(latch.Update(14.5, 50.0, 85.0, 5.0, 15.0, 8.0));
		Assert.True(latch.Update(22.4, 50.0, 85.0, 5.0, 15.0, 8.0));
		Assert.False(latch.Update(22.5, 50.0, 85.0, 5.0, 15.0, 8.0));
	}

	[Fact]
	public void LoadLatch_UnknownReadingsCountAsIdle()
	{
		LoadLatch latch = new LoadLatch { SmoothingSeconds = 0.0 };
		latch.Update(0.0, 99.0, 85.0, 1.0, 15.0, 2.0);
		Assert.True(latch.Update(1.0, 99.0, 85.0, 1.0, 15.0, 2.0));
		latch.Update(2.0, null, 85.0, 1.0, 15.0, 2.0);
		Assert.False(latch.Update(4.0, double.NaN, 85.0, 1.0, 15.0, 2.0));
	}

	[Fact]
	public void LoadLatch_SmoothingDelaysASuddenStepButReachesIt()
	{
		LoadLatch latch = new LoadLatch { SmoothingSeconds = 1.0 };
		latch.Update(0.0, 0.0, 85.0, 1.0, 15.0, 2.0);
		latch.Update(0.25, 100.0, 85.0, 1.0, 15.0, 2.0);
		Assert.InRange(latch.Smoothed, 15.0, 30.0);
		bool on = false;
		for (double t = 0.5; t <= 6.0; t += 0.25)
		{
			on = latch.Update(t, 100.0, 85.0, 1.0, 15.0, 2.0);
		}
		Assert.True(on);
		Assert.InRange(latch.Smoothed, 99.0, 100.0);
	}

	// ---- Debounce ----------------------------------------------------------------------------------

	[Fact]
	public void Debounce_EntersAndLeavesOnlyAfterTheirTimes()
	{
		Debounce d = new Debounce();
		Assert.False(d.Update(0.0, raw: true, enterSeconds: 1.0, leaveSeconds: 4.0));
		Assert.False(d.Update(0.9, true, 1.0, 4.0));
		Assert.True(d.Update(1.0, true, 1.0, 4.0));
		Assert.True(d.Update(2.0, false, 1.0, 4.0));
		Assert.True(d.Update(5.9, false, 1.0, 4.0));
		Assert.False(d.Update(6.0, false, 1.0, 4.0));
	}

	[Fact]
	public void Debounce_ABriefReturnCancelsLeaving()
	{
		Debounce d = new Debounce();
		d.Update(0.0, true, 1.0, 4.0);
		d.Update(1.0, true, 1.0, 4.0);
		d.Update(2.0, false, 1.0, 4.0);
		d.Update(4.0, true, 1.0, 4.0);
		Assert.True(d.Update(7.0, false, 1.0, 4.0));
		Assert.True(d.Update(10.9, false, 1.0, 4.0));
		Assert.False(d.Update(11.0, false, 1.0, 4.0));
	}

	// ---- Governor: windows in front ----------------------------------------------------------------

	[Fact]
	public void Governor_FullscreenGame_GoesMinimalAfterTheEnterTime()
	{
		ResourceGovernor g = Governor();
		ResourceFacts game = new ResourceFacts(Fullscreen: true, GameInFront: true);
		Assert.False(g.Update(0.0, in game));
		Assert.Equal(ResourceLevel.Normal, g.Level);
		Assert.False(g.Update(0.75, in game));
		Assert.True(g.Update(1.0, in game));
		Assert.Equal(ResourceLevel.Minimal, g.Level);
		Assert.Equal(ResourceTrigger.FullscreenGame, ResourceGovernor.Primary(g.Cause));
	}

	[Fact]
	public void Governor_WindowedGame_IsSaver_FullscreenApp_IsSaver_Exclusive_IsMinimal()
	{
		ResourceGovernor windowed = Governor();
		Run(windowed, 0.0, 2.0, new ResourceFacts(GameInFront: true));
		Assert.Equal(ResourceLevel.Saver, windowed.Level);
		Assert.Equal(ResourceTrigger.WindowedGame, ResourceGovernor.Primary(windowed.Cause));

		ResourceGovernor video = Governor();
		Run(video, 0.0, 2.0, new ResourceFacts(Fullscreen: true));
		Assert.Equal(ResourceLevel.Saver, video.Level);
		Assert.Equal(ResourceTrigger.FullscreenApp, ResourceGovernor.Primary(video.Cause));

		ResourceGovernor exclusive = Governor(ResourceThresholds.Gentle);
		Run(exclusive, 0.0, 3.0, new ResourceFacts(Fullscreen: true, ExclusiveFullscreen: true, GameInFront: true));
		Assert.Equal(ResourceLevel.Minimal, exclusive.Level);
		Assert.Equal(ResourceTrigger.ExclusiveFullscreen, ResourceGovernor.Primary(exclusive.Cause));
	}

	[Fact]
	public void Governor_ASplashScreenShorterThanTheEnterTimeChangesNothing()
	{
		ResourceGovernor g = Governor();
		Run(g, 0.0, 0.75, new ResourceFacts(Fullscreen: true, GameInFront: true));
		Run(g, 1.0, 10.0, new ResourceFacts());
		Assert.Equal(ResourceLevel.Normal, g.Level);
	}

	[Fact]
	public void Governor_AQuickAltTabOutOfTheGameKeepsMinimal_ClosingTheGameBringsNormalBack()
	{
		ResourceGovernor g = Governor();
		ResourceFacts game = new ResourceFacts(Fullscreen: true, GameInFront: true);
		double t = Run(g, 0.0, 30.0, game);
		Assert.Equal(ResourceLevel.Minimal, g.Level);
		// Alt+Tab to the desktop for 3 s (LeaveSeconds is 4): still Minimal.
		t = Run(g, t + 0.25, t + 3.0, new ResourceFacts());
		Assert.Equal(ResourceLevel.Minimal, g.Level);
		t = Run(g, t + 0.25, t + 5.0, game);
		Assert.Equal(ResourceLevel.Minimal, g.Level);
		// The game closes: back to Normal once 4 s have passed without it.
		double closed = t + 0.25;
		Run(g, closed, closed + 3.75, new ResourceFacts());
		Assert.Equal(ResourceLevel.Minimal, g.Level);
		Run(g, closed + 4.0, closed + 4.0, new ResourceFacts());
		Assert.Equal(ResourceLevel.Normal, g.Level);
		Assert.Equal(ResourceTrigger.None, g.Cause);
	}

	[Fact]
	public void Governor_StepsDownStraightAway_StepsBackOnlyAfterTheMinimumDwell()
	{
		ResourceThresholds quick = ResourceThresholds.Balanced with { EnterSeconds = 0.0, LeaveSeconds = 0.0, MinDwellSeconds = 2.0 };
		ResourceGovernor g = Governor(quick);
		g.Update(0.0, new ResourceFacts(GameInFront: true));
		Assert.Equal(ResourceLevel.Saver, g.Level);
		// Gone at once, but the level waits out its 2 s.
		g.Update(0.5, new ResourceFacts());
		Assert.Equal(ResourceLevel.Saver, g.Level);
		g.Update(1.75, new ResourceFacts());
		Assert.Equal(ResourceLevel.Saver, g.Level);
		Assert.True(g.Update(2.0, new ResourceFacts()));
		Assert.Equal(ResourceLevel.Normal, g.Level);
		// Saving more is never held back.
		Assert.True(g.Update(2.25, new ResourceFacts(Fullscreen: true, GameInFront: true)));
		Assert.Equal(ResourceLevel.Minimal, g.Level);
	}

	[Fact]
	public void Governor_FromMinimalToSaverWhenOnlyAWeakerTriggerRemains()
	{
		ResourceGovernor g = Governor();
		double t = Run(g, 0.0, 10.0, new ResourceFacts(Fullscreen: true, GameInFront: true));
		Assert.Equal(ResourceLevel.Minimal, g.Level);
		// The game leaves fullscreen but stays in front (windowed): Saver after LeaveSeconds.
		Run(g, t + 0.25, t + 6.0, new ResourceFacts(GameInFront: true));
		Assert.Equal(ResourceLevel.Saver, g.Level);
		Assert.Equal(ResourceTrigger.WindowedGame, ResourceGovernor.Primary(g.Cause));
	}

	[Fact]
	public void Governor_ExcludedAppNeverTriggers_EvenFullscreenWithAPeggedGpu()
	{
		ResourceGovernor g = Governor();
		Run(g, 0.0, 30.0, new ResourceFacts(Fullscreen: true, GameInFront: true, Excluded: true, GpuPercent: 99.0, CpuPercent: 99.0));
		Assert.Equal(ResourceLevel.Normal, g.Level);
		Assert.Equal(ResourceTrigger.None, g.Active);
	}

	[Fact]
	public void Governor_HeavyAppInFront_IsSaverInBalanced_NothingInGentle()
	{
		ResourceGovernor balanced = Governor();
		Run(balanced, 0.0, 3.0, new ResourceFacts(HeavyAppInFront: true));
		Assert.Equal(ResourceLevel.Saver, balanced.Level);
		ResourceGovernor gentle = Governor(ResourceThresholds.Gentle);
		Run(gentle, 0.0, 5.0, new ResourceFacts(HeavyAppInFront: true));
		Assert.Equal(ResourceLevel.Normal, gentle.Level);
	}

	// ---- Governor: load -----------------------------------------------------------------------------

	[Fact]
	public void Governor_GpuAboveTheThresholdForTheHoldTime_IsSaver()
	{
		ResourceGovernor g = Governor();
		ResourceFacts busy = new ResourceFacts(GpuPercent: 92.0, CpuPercent: 20.0);
		Run(g, 0.0, 4.75, busy);
		Assert.Equal(ResourceLevel.Normal, g.Level);
		Run(g, 5.0, 5.0, busy);
		Assert.Equal(ResourceLevel.Saver, g.Level);
		Assert.Equal(ResourceTrigger.GpuBusy, ResourceGovernor.Primary(g.Cause));
	}

	[Fact]
	public void Governor_GpuJustUnderTheThreshold_NeverTriggers()
	{
		ResourceGovernor g = Governor();
		Run(g, 0.0, 120.0, new ResourceFacts(GpuPercent: 84.0, CpuPercent: 84.0));
		Assert.Equal(ResourceLevel.Normal, g.Level);
	}

	[Fact]
	public void Governor_LoadHysteresis_HoldsInTheBand_ReleasesBelowIt()
	{
		ResourceGovernor g = Governor();
		double t = Run(g, 0.0, 6.0, new ResourceFacts(GpuPercent: 95.0));
		Assert.Equal(ResourceLevel.Saver, g.Level);
		t = Run(g, t + 0.25, t + 60.0, new ResourceFacts(GpuPercent: 75.0));
		Assert.Equal(ResourceLevel.Saver, g.Level);
		double low = t + 0.25;
		Run(g, low, low + 7.75, new ResourceFacts(GpuPercent: 40.0));
		Assert.Equal(ResourceLevel.Saver, g.Level);
		Run(g, low + 8.0, low + 8.0, new ResourceFacts(GpuPercent: 40.0));
		Assert.Equal(ResourceLevel.Normal, g.Level);
	}

	[Fact]
	public void Governor_CpuLoadCountsToo()
	{
		ResourceGovernor g = Governor();
		Run(g, 0.0, 6.0, new ResourceFacts(GpuPercent: 10.0, CpuPercent: 90.0));
		Assert.Equal(ResourceLevel.Saver, g.Level);
		Assert.Equal(ResourceTrigger.CpuBusy, ResourceGovernor.Primary(g.Cause));
	}

	[Fact]
	public void Governor_LoadTogetherWithAGame_IsMinimal()
	{
		ResourceGovernor g = Governor();
		Run(g, 0.0, 6.0, new ResourceFacts(GameInFront: true, GpuPercent: 97.0));
		Assert.Equal(ResourceLevel.Minimal, g.Level);
		Assert.True((g.Cause & ResourceTrigger.GpuBusy) != 0);
	}

	[Theory]
	[InlineData(SaverAggressiveness.Gentle, 94.0, ResourceLevel.Normal)]
	[InlineData(SaverAggressiveness.Gentle, 96.0, ResourceLevel.Saver)]
	[InlineData(SaverAggressiveness.Balanced, 80.0, ResourceLevel.Normal)]
	[InlineData(SaverAggressiveness.Balanced, 86.0, ResourceLevel.Saver)]
	[InlineData(SaverAggressiveness.Aggressive, 69.0, ResourceLevel.Normal)]
	[InlineData(SaverAggressiveness.Aggressive, 71.0, ResourceLevel.Minimal)]
	public void Governor_ThresholdsFollowTheAggressiveness(SaverAggressiveness aggressiveness, double gpu, ResourceLevel expected)
	{
		ResourceGovernor g = Governor(ResourceThresholds.For(aggressiveness));
		Run(g, 0.0, 30.0, new ResourceFacts(GpuPercent: gpu));
		Assert.Equal(expected, g.Level);
	}

	// ---- Governor: battery, switches -----------------------------------------------------------------

	[Fact]
	public void Governor_Battery_SaverUnplugged_MinimalWhenLowOrWithEnergySaver()
	{
		ResourceGovernor g = Governor();
		g.Update(0.0, new ResourceFacts(OnBattery: true, BatteryPercent: 80));
		Assert.Equal(ResourceLevel.Saver, g.Level);
		Assert.Equal(ResourceTrigger.OnBattery, ResourceGovernor.Primary(g.Cause));
		g.Update(0.25, new ResourceFacts(OnBattery: true, BatteryPercent: 15));
		Assert.Equal(ResourceLevel.Minimal, g.Level);
		ResourceGovernor saver = Governor();
		saver.Update(0.0, new ResourceFacts(OnBattery: true, BatterySaver: true, BatteryPercent: 70));
		Assert.Equal(ResourceLevel.Minimal, saver.Level);
		Assert.Equal(ResourceTrigger.LowBattery, ResourceGovernor.Primary(saver.Cause));
	}

	[Fact]
	public void Governor_Battery_IgnoredWhenTurnedOff_AndInGentleOnlyWhenLow()
	{
		ResourceGovernor off = Governor();
		Run(off, 0.0, 5.0, new ResourceFacts(OnBattery: true, BatteryPercent: 10, SaveOnBattery: false));
		Assert.Equal(ResourceLevel.Normal, off.Level);
		ResourceGovernor gentle = Governor(ResourceThresholds.Gentle);
		gentle.Update(0.0, new ResourceFacts(OnBattery: true, BatteryPercent: 60));
		Assert.Equal(ResourceLevel.Normal, gentle.Level);
		gentle.Update(0.25, new ResourceFacts(OnBattery: true, BatteryPercent: 18));
		Assert.Equal(ResourceLevel.Saver, gentle.Level);
	}

	[Fact]
	public void Governor_Disabled_DropsBackToNormalAndStays()
	{
		ResourceGovernor g = Governor();
		ResourceFacts game = new ResourceFacts(Fullscreen: true, GameInFront: true, GpuPercent: 99.0);
		double t = Run(g, 0.0, 10.0, game);
		Assert.Equal(ResourceLevel.Minimal, g.Level);
		g.Enabled = false;
		Run(g, t + 0.25, t + 5.0, game);
		Assert.Equal(ResourceLevel.Normal, g.Level);
	}

	[Fact]
	public void Governor_Forced_PinsTheLevelAtOnce_AndHandsBack()
	{
		ResourceGovernor g = Governor();
		g.Forced = ResourceLevel.Minimal;
		Assert.True(g.Update(0.0, new ResourceFacts()));
		Assert.Equal(ResourceLevel.Minimal, g.Level);
		Assert.Equal(ResourceTrigger.Forced, g.Cause);
		g.Forced = ResourceLevel.Normal;
		Assert.True(g.Update(0.25, new ResourceFacts()));
		Assert.Equal(ResourceLevel.Normal, g.Level);
		g.Forced = null;
		Run(g, 0.5, 2.0, new ResourceFacts(GameInFront: true));
		Assert.Equal(ResourceLevel.Saver, g.Level);
	}

	[Fact]
	public void Governor_NeverFlickersUnderALoadHoveringAtTheThreshold()
	{
		// GPU wobbling 80–92 % around the 85 % threshold every second: once on, it stays on (band to 70 %).
		ResourceGovernor g = new ResourceGovernor(ResourceThresholds.Balanced, smoothingSeconds: 1.0);
		int changes = 0;
		for (double t = 0.0; t <= 300.0; t += 0.25)
		{
			double gpu = ((int)t % 2 == 0) ? 92.0 : 80.0;
			if (g.Update(t, new ResourceFacts(GpuPercent: gpu)))
			{
				changes++;
			}
		}
		Assert.True(changes <= 1, $"{changes} level changes");
	}

	// ---- Profiles ---------------------------------------------------------------------------------------

	[Theory]
	[InlineData(165.0, 1, 3, 4)]
	[InlineData(144.0, 1, 3, 4)]
	[InlineData(120.0, 1, 2, 4)]
	[InlineData(60.0, 1, 1, 2)]
	[InlineData(240.0, 1, 4, 4)]
	public void Profile_SyncIntervalKeepsFramesEvenAndUnderTheCap(double hz, int normal, int saver, int minimal)
	{
		Assert.Equal(normal, ResourceProfile.Normal.SyncInterval(hz));
		Assert.Equal(saver, ResourceProfile.Saver.SyncInterval(hz));
		Assert.Equal(minimal, ResourceProfile.Minimal.SyncInterval(hz));
		Assert.True(ResourceProfile.Saver.FramesPerSecond(hz) <= 61.0 || saver == 4);
	}

	[Fact]
	public void Profile_LevelsOnlyEverTakeAway()
	{
		Assert.Equal(30.0, ResourceProfile.Normal.GlassFps(30.0));
		Assert.Equal(10.0, ResourceProfile.Saver.GlassFps(30.0));
		Assert.Equal(0.0, ResourceProfile.Minimal.GlassFps(30.0));
		Assert.Equal(1.0 / 60.0, ResourceProfile.Normal.MusicSeconds(1.0 / 60.0), 6);
		Assert.Equal(1.0 / 20.0, ResourceProfile.Saver.MusicSeconds(1.0 / 60.0), 6);
		Assert.Equal(0.1, ResourceProfile.Normal.StatsEvery(0.1), 6);
		Assert.Equal(0.5, ResourceProfile.Minimal.StatsEvery(0.1), 6);
		Assert.Equal(0.9, ResourceProfile.Minimal.StatsEvery(0.9), 6);
		Assert.False(ResourceProfile.Normal.BelowNormalPriority || ResourceProfile.Normal.EcoQos || ResourceProfile.Normal.FlatSurfaces || ResourceProfile.Normal.StillDecor);
		Assert.True(ResourceProfile.Saver.BelowNormalPriority && !ResourceProfile.Saver.EcoQos && !ResourceProfile.Saver.FlatSurfaces);
		Assert.True(ResourceProfile.Minimal.EcoQos && ResourceProfile.Minimal.FlatSurfaces && ResourceProfile.Minimal.StillDecor && !ResourceProfile.Minimal.Morph && ResourceProfile.Minimal.ReleaseCaches);
		Assert.True(ResourceProfile.Normal.IdleWaitMs < ResourceProfile.Saver.IdleWaitMs && ResourceProfile.Saver.IdleWaitMs < ResourceProfile.Minimal.IdleWaitMs);
	}

	[Fact]
	public void Thresholds_EachAggressivenessIsStricterThanTheLast()
	{
		ResourceThresholds gentle = ResourceThresholds.Gentle;
		ResourceThresholds balanced = ResourceThresholds.Balanced;
		ResourceThresholds aggressive = ResourceThresholds.Aggressive;
		Assert.True(gentle.GpuHigh > balanced.GpuHigh && balanced.GpuHigh > aggressive.GpuHigh);
		Assert.True(gentle.HighSeconds > balanced.HighSeconds && balanced.HighSeconds > aggressive.HighSeconds);
		Assert.True(gentle.FullscreenGame <= balanced.FullscreenGame && balanced.WindowedGame <= aggressive.WindowedGame);
		Assert.All(new[] { gentle, balanced, aggressive }, t => Assert.True(t.ReleaseMargin >= 10.0));
	}

	// ---- Readings ---------------------------------------------------------------------------------------

	[Fact]
	public void Math_EngineBusy_TakesMokuOutOfTheWholeAdapter()
	{
		// One second = 10,000,000 × 100 ns. The adapter's engine ran 0.9 s, Moku 0.05 s of it.
		(double others, double own) = ResourceMath.EngineBusy(1_000_000, 10_000_000, 100_000, 600_000, 1.0);
		Assert.Equal(85.0, others, 3);
		Assert.Equal(5.0, own, 3);
		Assert.Equal((0.0, 0.0), ResourceMath.EngineBusy(10, 5, 0, 0, 1.0));
		Assert.Equal((0.0, 0.0), ResourceMath.EngineBusy(0, 10, 0, 0, 0.0));
	}

	[Theory]
	[InlineData(1, "3D", true)]
	[InlineData(1, "High Priority 3D", true)]
	[InlineData(0, "Compute 0", true)]
	[InlineData(0, "High Priority Compute", true)]
	[InlineData(0, "", true)]
	[InlineData(0, "Video Codec 0", false)]
	[InlineData(0, "Video JPEG 0", false)]
	[InlineData(0, "True Audio 1", false)]
	[InlineData(0, "Timer 0", false)]
	[InlineData(0, "Security 1", false)]
	[InlineData(2, "Video Decode", false)]
	[InlineData(6, "Copy", false)]
	[InlineData(-1, "", false)]
	public void Math_OnlyRenderingEnginesCount_AmdOtherEnginesAreToldApartByName(int type, string name, bool counts)
	{
		Assert.Equal(counts, ResourceMath.CountsAsRendering(type, name));
	}

	[Fact]
	public void Math_CpuShare_OthersAreTheMachineMinusMoku()
	{
		// 8 logical CPUs for 1 s = 80,000,000 units; idle 40,000,000; kernel includes idle.
		(double? others, double ownCores) = ResourceMath.CpuShare(idleDelta: 40_000_000, kernelDelta: 50_000_000, userDelta: 30_000_000, ownDelta: 2_000_000, wallSeconds: 1.0);
		Assert.Equal(47.5, others!.Value, 3);
		Assert.Equal(20.0, ownCores, 3);
		Assert.Null(ResourceMath.CpuShare(0, 0, 0, 0, 1.0).Others);
	}

	[Fact]
	public void UsageMeter_AveragesPerLevelAndClears()
	{
		UsageMeter meter = new UsageMeter();
		meter.Add(ResourceLevel.Normal, 1.0, new LoadSample(50.0, 2.0, 30.0, 4.0, 3.0, false, false, 100));
		meter.Add(ResourceLevel.Normal, 3.0, new LoadSample(90.0, 1.0, 10.0, 2.0, 1.0, false, false, 100));
		meter.Add(ResourceLevel.Minimal, 2.0, new LoadSample(null, 0.1, null, 0.2, 0.1, false, false, 100));
		UsageSummary normal = meter.Summary(ResourceLevel.Normal);
		Assert.Equal(4.0, normal.Seconds, 6);
		Assert.Equal(2.5, normal.OwnCpuCores, 6);
		Assert.Equal(1.25, normal.OwnGpu, 6);
		Assert.Equal(80.0, normal.OthersGpu!.Value, 6);
		UsageSummary minimal = meter.Summary(ResourceLevel.Minimal);
		Assert.Null(minimal.OthersGpu);
		Assert.StartsWith("2 s, Moku CPU 0.20% of a core, GPU 0.10%", minimal.Describe());
		meter.Clear(ResourceLevel.Normal);
		Assert.Equal(0.0, meter.Summary(ResourceLevel.Normal).Seconds);
		Assert.Equal(2.0, meter.Summary(ResourceLevel.Minimal).Seconds, 6);
	}

	// ---- Apps and settings ------------------------------------------------------------------------------

	[Theory]
	[InlineData("blender", true, false)]
	[InlineData("C:\\Program Files\\Blender Foundation\\blender.exe", true, false)]
	[InlineData("FurMark.exe", true, false)]
	[InlineData("steam", false, true)]
	[InlineData("EpicGamesLauncher.EXE", false, true)]
	[InlineData("explorer", false, false)]
	[InlineData("", false, false)]
	[InlineData(null, false, false)]
	public void HeavyApps_KnowsToolsAndLaunchers(string? process, bool heavy, bool launcher)
	{
		Assert.Equal(heavy, HeavyApps.IsHeavy(process));
		Assert.Equal(launcher, HeavyApps.IsLauncher(process));
	}

	[Fact]
	public void HeavyApps_ExceptionListMatchesWithOrWithoutExeAndCase()
	{
		string[] list = { "OBS64.exe", " blender " };
		Assert.True(HeavyApps.IsListed(list, "obs64"));
		Assert.True(HeavyApps.IsListed(list, "C:\\Tools\\Blender.exe"));
		Assert.False(HeavyApps.IsListed(list, "r5apex_dx12"));
		Assert.False(HeavyApps.IsListed(Array.Empty<string>(), "obs64"));
		Assert.False(HeavyApps.IsListed(null, "obs64"));
	}

	[Theory]
	[InlineData("gentle", SaverAggressiveness.Gentle)]
	[InlineData("aggressive", SaverAggressiveness.Aggressive)]
	[InlineData("balanced", SaverAggressiveness.Balanced)]
	[InlineData("whatever", SaverAggressiveness.Balanced)]
	[InlineData(null, SaverAggressiveness.Balanced)]
	public void SaverKeys_ParseFallsBackToBalanced(string? key, SaverAggressiveness expected)
	{
		Assert.Equal(expected, SaverKeys.Parse(key));
		Assert.Equal(expected, SaverKeys.Parse(SaverKeys.KeyOf(expected)));
	}

	[Theory]
	[InlineData("minimal", ResourceLevel.Minimal)]
	[InlineData(" Saver ", ResourceLevel.Saver)]
	[InlineData("normal", ResourceLevel.Normal)]
	[InlineData("2", ResourceLevel.Minimal)]
	public void SaverKeys_ParseLevel(string text, ResourceLevel expected)
	{
		Assert.Equal(expected, SaverKeys.ParseLevel(text));
	}

	[Fact]
	public void Settings_AutoModeIsOnByDefault_AndOldFilesGetIt()
	{
		Settings fresh = new Settings();
		Assert.True(fresh.ResourceSaver!.Auto);
		Assert.Equal(SaverKeys.Balanced, fresh.ResourceSaver.Aggressiveness);
		Settings? old = JsonSerializer.Deserialize("{}", SettingsJsonContext.Default.Settings);
		Assert.True(old!.ResourceSaver!.Auto);
		string json = JsonSerializer.Serialize(new Settings { ResourceSaver = new ResourceSaverSettings { Auto = false, Aggressiveness = "gentle", Exceptions = new[] { "obs64" } } }, SettingsJsonContext.Default.Settings);
		Settings? back = JsonSerializer.Deserialize(json, SettingsJsonContext.Default.Settings);
		Assert.False(back!.ResourceSaver!.Auto);
		Assert.Equal("gentle", back.ResourceSaver.Aggressiveness);
		Assert.Equal(new[] { "obs64" }, back.ResourceSaver.Exceptions);
	}

	[Fact]
	public void Settings_NormalizedCleansTheExceptionListAndAggressiveness()
	{
		ResourceSaverSettings messy = new ResourceSaverSettings { Aggressiveness = "turbo", Exceptions = new[] { "OBS64.exe", "obs64", " ", "C:\\x\\Blender.EXE" } };
		ResourceSaverSettings clean = messy.Normalized();
		Assert.Equal(SaverKeys.Balanced, clean.Aggressiveness);
		Assert.Equal(new[] { "obs64", "blender" }, clean.Exceptions);
	}

	// ---- The machine itself (reads this PC; tolerant where a reading is unavailable) -------------------

	[Fact]
	public void GpuUsage_ReadsEnginesWithinRange()
	{
		using GpuUsage gpu = new GpuUsage();
		Assert.Null(gpu.Sample());
		System.Threading.Thread.Sleep(300);
		(double Others, double Own, double OwnMsPerSecond)? reading = gpu.Sample();
		if (reading.HasValue)
		{
			Assert.InRange(reading.Value.Others, 0.0, 100.0);
			Assert.InRange(reading.Value.Own, 0.0, 100.0);
			Assert.True(reading.Value.OwnMsPerSecond >= 0.0);
		}
	}

	[Fact]
	public void ProcessThrottle_AppliesAndRestores()
	{
		ProcessThrottle.Apply(belowNormal: true, ecoQos: true, lowGpu: true);
		Assert.Equal((true, true, true), ProcessThrottle.Current);
		Assert.Equal(System.Diagnostics.ProcessPriorityClass.BelowNormal, System.Diagnostics.Process.GetCurrentProcess().PriorityClass);
		ProcessThrottle.Restore();
		Assert.Equal((false, false, false), ProcessThrottle.Current);
		Assert.NotEqual(System.Diagnostics.ProcessPriorityClass.BelowNormal, System.Diagnostics.Process.GetCurrentProcess().PriorityClass);
	}
}
