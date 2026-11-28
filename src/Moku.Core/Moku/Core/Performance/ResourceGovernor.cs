using System;

namespace Moku.Core.Performance;

/// <summary>
/// A load threshold with hysteresis. The reading is smoothed (exponential, time-based, so it does not
/// matter how often it is fed), switches on once the smoothed value stays at or above <c>high</c> for
/// <c>holdSeconds</c>, and off only after it stays below <c>high − margin</c> for <c>releaseSeconds</c>.
/// Anything in between keeps the current state and restarts neither clock.
/// </summary>
public sealed class LoadLatch
{
	private double _smoothed = double.NaN;

	private double _lastAt = double.NaN;

	private double _since = double.NaN;

	/// <summary>Time constant of the smoothing; 0 turns it off (tests use that for exact timing).</summary>
	public double SmoothingSeconds { get; init; } = 1.0;

	public bool On { get; private set; }

	public double Smoothed => double.IsNaN(_smoothed) ? 0.0 : _smoothed;

	public bool Update(double now, double? percent, double high, double holdSeconds, double margin, double releaseSeconds)
	{
		double value = percent.HasValue && double.IsFinite(percent.Value) ? Math.Clamp(percent.Value, 0.0, 100.0) : 0.0;
		if (double.IsNaN(_smoothed) || SmoothingSeconds <= 0.0)
		{
			_smoothed = value;
		}
		else if (now > _lastAt)
		{
			double k = 1.0 - Math.Exp(-(now - _lastAt) / SmoothingSeconds);
			_smoothed += (value - _smoothed) * k;
		}
		_lastAt = now;
		if (!On)
		{
			if (_smoothed >= high)
			{
				if (double.IsNaN(_since))
				{
					_since = now;
				}
				if (now - _since >= holdSeconds)
				{
					On = true;
					_since = double.NaN;
				}
			}
			else
			{
				_since = double.NaN;
			}
		}
		else if (_smoothed < high - margin)
		{
			if (double.IsNaN(_since))
			{
				_since = now;
			}
			if (now - _since >= releaseSeconds)
			{
				On = false;
				_since = double.NaN;
			}
		}
		else
		{
			_since = double.NaN;
		}
		return On;
	}

	public void Reset()
	{
		On = false;
		_smoothed = double.NaN;
		_lastAt = double.NaN;
		_since = double.NaN;
	}
}

/// <summary>A yes/no fact that must hold for <c>enterSeconds</c> to count and be gone for <c>leaveSeconds</c> to stop counting.</summary>
public sealed class Debounce
{
	private double _since = double.NaN;

	public bool On { get; private set; }

	public bool Update(double now, bool raw, double enterSeconds, double leaveSeconds)
	{
		if (raw == On)
		{
			_since = double.NaN;
			return On;
		}
		if (double.IsNaN(_since))
		{
			_since = now;
		}
		if (now - _since >= (raw ? enterSeconds : leaveSeconds))
		{
			On = raw;
			_since = double.NaN;
		}
		return On;
	}

	public void Reset()
	{
		On = false;
		_since = double.NaN;
	}
}

/// <summary>
/// Decides Moku's resource level from what is running. Pure and clock-free (the caller passes the time),
/// so it is tested without a game. Stepping down to save more happens as soon as a trigger counts;
/// stepping back up waits for the trigger to let go and for <see cref="ResourceThresholds.MinDwellSeconds"/>
/// at the current level, so it never flickers between levels.
/// </summary>
public sealed class ResourceGovernor
{
	private readonly Debounce _fullscreen = new Debounce();

	private readonly Debounce _exclusive = new Debounce();

	private readonly Debounce _game = new Debounce();

	private readonly Debounce _heavyApp = new Debounce();

	private readonly LoadLatch _gpu;

	private readonly LoadLatch _cpu;

	public ResourceGovernor(ResourceThresholds? thresholds = null, double smoothingSeconds = 1.0)
	{
		Thresholds = thresholds ?? ResourceThresholds.Balanced;
		_gpu = new LoadLatch { SmoothingSeconds = smoothingSeconds };
		_cpu = new LoadLatch { SmoothingSeconds = smoothingSeconds };
	}

	public ResourceThresholds Thresholds { get; set; }

	/// <summary>Off: the level drops back to Normal (after the usual dwell) and stays there.</summary>
	public bool Enabled { get; set; } = true;

	/// <summary>Pins the level (measurements, the MOKU_RESOURCE_LEVEL variable); null lets the triggers decide.</summary>
	public ResourceLevel? Forced { get; set; }

	public ResourceLevel Level { get; private set; }

	/// <summary>Every trigger that currently counts, whatever level it asks for.</summary>
	public ResourceTrigger Active { get; private set; }

	/// <summary>The triggers that ask for the current level (empty at Normal).</summary>
	public ResourceTrigger Cause { get; private set; }

	public double LevelSince { get; private set; }

	public double GpuSmoothed => _gpu.Smoothed;

	public double CpuSmoothed => _cpu.Smoothed;

	public bool Update(double now, in ResourceFacts facts)
	{
		ResourceThresholds t = Thresholds;
		bool excluded = facts.Excluded;
		bool fullscreen = _fullscreen.Update(now, !excluded && facts.Fullscreen, t.EnterSeconds, t.LeaveSeconds);
		bool exclusive = _exclusive.Update(now, !excluded && facts.ExclusiveFullscreen, t.EnterSeconds, t.LeaveSeconds);
		bool game = _game.Update(now, !excluded && facts.GameInFront, t.EnterSeconds, t.LeaveSeconds);
		bool heavy = _heavyApp.Update(now, !excluded && facts.HeavyAppInFront, t.EnterSeconds, t.LeaveSeconds);
		bool gpu = _gpu.Update(now, excluded ? 0.0 : facts.GpuPercent, t.GpuHigh, t.HighSeconds, t.ReleaseMargin, t.ReleaseSeconds);
		bool cpu = _cpu.Update(now, excluded ? 0.0 : facts.CpuPercent, t.CpuHigh, t.HighSeconds, t.ReleaseMargin, t.ReleaseSeconds);
		bool battery = facts.SaveOnBattery && facts.OnBattery;
		bool lowBattery = facts.SaveOnBattery && (facts.BatterySaver || (facts.OnBattery && facts.BatteryPercent >= 0 && facts.BatteryPercent <= t.LowBatteryPercent));

		ResourceTrigger active = ResourceTrigger.None;
		if (fullscreen && game)
		{
			active |= ResourceTrigger.FullscreenGame;
		}
		if (exclusive)
		{
			active |= ResourceTrigger.ExclusiveFullscreen;
		}
		if (game && !fullscreen)
		{
			active |= ResourceTrigger.WindowedGame;
		}
		if (fullscreen && !game)
		{
			active |= ResourceTrigger.FullscreenApp;
		}
		if (heavy)
		{
			active |= ResourceTrigger.HeavyApp;
		}
		if (gpu)
		{
			active |= ResourceTrigger.GpuBusy;
		}
		if (cpu)
		{
			active |= ResourceTrigger.CpuBusy;
		}
		if (battery)
		{
			active |= ResourceTrigger.OnBattery;
		}
		if (lowBattery)
		{
			active |= ResourceTrigger.LowBattery;
		}
		Active = active;

		ResourceLevel target = ResourceLevel.Normal;
		ResourceTrigger cause = ResourceTrigger.None;
		if (Forced.HasValue)
		{
			target = Forced.Value;
			cause = ResourceTrigger.Forced;
		}
		else if (Enabled)
		{
			(target, cause) = Target(t, active, game || fullscreen || exclusive || heavy);
		}

		bool changed = false;
		if (target > Level || (target < Level && (now - LevelSince >= t.MinDwellSeconds || Forced.HasValue)))
		{
			Level = target;
			LevelSince = now;
			changed = true;
		}
		Cause = Level == target ? cause : CauseFor(t, active, Level, game || fullscreen || exclusive || heavy);
		return changed;
	}

	/// <summary>The level each counting trigger asks for; the highest wins.</summary>
	public static (ResourceLevel Level, ResourceTrigger Cause) Target(ResourceThresholds t, ResourceTrigger active, bool gameOrFullscreen)
	{
		ResourceLevel best = ResourceLevel.Normal;
		ResourceTrigger cause = ResourceTrigger.None;
		void Consider(ResourceTrigger trigger, ResourceLevel level)
		{
			if ((active & trigger) == 0 || level == ResourceLevel.Normal)
			{
				return;
			}
			if (level > best)
			{
				best = level;
				cause = trigger;
			}
			else if (level == best)
			{
				cause |= trigger;
			}
		}
		Consider(ResourceTrigger.ExclusiveFullscreen, t.ExclusiveFullscreen);
		Consider(ResourceTrigger.FullscreenGame, t.FullscreenGame);
		Consider(ResourceTrigger.WindowedGame, t.WindowedGame);
		Consider(ResourceTrigger.FullscreenApp, t.FullscreenApp);
		Consider(ResourceTrigger.HeavyApp, t.HeavyApp);
		ResourceLevel load = gameOrFullscreen ? t.HeavyLoadWithGame : t.HeavyLoad;
		Consider(ResourceTrigger.GpuBusy, load);
		Consider(ResourceTrigger.CpuBusy, load);
		Consider(ResourceTrigger.LowBattery, t.LowBattery);
		Consider(ResourceTrigger.OnBattery, t.OnBattery);
		return (best, cause);
	}

	private static ResourceTrigger CauseFor(ResourceThresholds t, ResourceTrigger active, ResourceLevel level, bool gameOrFullscreen)
	{
		// While waiting out the dwell on the way back, name what still holds at this level, if anything.
		(ResourceLevel target, ResourceTrigger cause) = Target(t, active, gameOrFullscreen);
		return target == level ? cause : ResourceTrigger.None;
	}

	/// <summary>The one trigger worth naming in the log and in Settings.</summary>
	public static ResourceTrigger Primary(ResourceTrigger cause)
	{
		ReadOnlySpan<ResourceTrigger> order =
		[
			ResourceTrigger.Forced,
			ResourceTrigger.ExclusiveFullscreen,
			ResourceTrigger.FullscreenGame,
			ResourceTrigger.WindowedGame,
			ResourceTrigger.HeavyApp,
			ResourceTrigger.GpuBusy,
			ResourceTrigger.CpuBusy,
			ResourceTrigger.LowBattery,
			ResourceTrigger.FullscreenApp,
			ResourceTrigger.OnBattery
		];
		foreach (ResourceTrigger trigger in order)
		{
			if ((cause & trigger) != 0)
			{
				return trigger;
			}
		}
		return ResourceTrigger.None;
	}

	public void Reset()
	{
		_fullscreen.Reset();
		_exclusive.Reset();
		_game.Reset();
		_heavyApp.Reset();
		_gpu.Reset();
		_cpu.Reset();
		Level = ResourceLevel.Normal;
		Active = ResourceTrigger.None;
		Cause = ResourceTrigger.None;
		LevelSince = 0.0;
	}
}
