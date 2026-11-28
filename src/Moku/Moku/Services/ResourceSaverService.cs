using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Moku.Core.Performance;
using Moku.Platform;

namespace Moku.Services;

/// <summary>What Settings shows under "Auto mode for games": the level now, why, and the latest reading.</summary>
internal sealed record ResourceSaverStatus(ResourceLevel Level, ResourceTrigger Cause, string Process, LoadSample Sample, bool Watching)
{
	public static readonly ResourceSaverStatus Idle = new ResourceSaverStatus(ResourceLevel.Normal, ResourceTrigger.None, "", LoadSample.Unknown, Watching: false);
}

/// <summary>
/// The one place that decides how much Moku may use. A background timer reads the machine once a second
/// (GPU engines through D3DKMT, CPU through GetSystemTimes, the battery); the island loop calls
/// <see cref="Update"/> with what is in front, and when the level changes it gets back the new
/// <see cref="ResourceProfile"/> to hand to every renderer. Off, the timer is stopped and the level is Normal.
/// </summary>
internal sealed class ResourceSaverService : IDisposable
{
	private sealed class SampleBox(LoadSample value)
	{
		public readonly LoadSample Value = value;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct SystemPowerStatus
	{
		public byte ACLineStatus;

		public byte BatteryFlag;

		public byte BatteryLifePercent;

		public byte SystemStatusFlag;

		public int BatteryLifeTime;

		public int BatteryFullLifeTime;
	}

	public const int SampleMs = 1000;

	private static readonly ResourceLevel? EnvironmentLevel = SaverKeys.ParseLevel(Environment.GetEnvironmentVariable("MOKU_RESOURCE_LEVEL"));

	/// <summary>MOKU_RESOURCE_TRACE=1 logs every reading (once a second), for checking the numbers against Task Manager.</summary>
	private static readonly bool Trace = Environment.GetEnvironmentVariable("MOKU_RESOURCE_TRACE") == "1";

	private static volatile ResourceSaverStatus _status = ResourceSaverStatus.Idle;

	private readonly GpuUsage _gpu = new GpuUsage();

	private readonly ResourceGovernor _governor = new ResourceGovernor();

	private readonly UsageMeter _meter = new UsageMeter();

	private readonly object _meterGate = new object();

	private readonly Timer _timer;

	private volatile SampleBox _latest = new SampleBox(LoadSample.Unknown);

	private volatile int _level;

	private bool _running;

	private int _sampling;

	private int _disposed;

	private long _lastSampleAt;

	private long _idle;

	private long _kernel;

	private long _user;

	private long _own;

	private bool _haveCpu;

	private double _stintLoggedAt;

	private string _process = "";

	private ResourceSaverSettings _settings = ResourceSaverSettings.Default;

	public ResourceSaverService()
	{
		_timer = new Timer(delegate
		{
			OnTimer();
		}, null, -1, -1);
		if (EnvironmentLevel.HasValue)
		{
			_governor.Forced = EnvironmentLevel;
			Log.Write($"Resource saver: level pinned to {EnvironmentLevel} by MOKU_RESOURCE_LEVEL");
		}
	}

	/// <summary>The latest status, safe to read from any thread (Settings polls it).</summary>
	public static ResourceSaverStatus Status => _status;

	public ResourceLevel Level => (ResourceLevel)_level;

	public ResourceProfile Profile { get; private set; } = ResourceProfile.Normal;

	public ResourceTrigger Cause => _governor.Cause;

	public LoadSample Latest => _latest.Value;

	public ResourceSaverSettings Settings => _settings;

	/// <summary>Pins the level for a measurement (null hands it back to the triggers, or to the environment variable).</summary>
	public ResourceLevel? Forced
	{
		get => _governor.Forced;
		set
		{
			_governor.Forced = value ?? EnvironmentLevel;
			Run(_settings.Auto || _governor.Forced.HasValue);
		}
	}

	public void Configure(ResourceSaverSettings settings)
	{
		ResourceSaverSettings previous = _settings;
		_settings = settings.Normalized();
		_governor.Thresholds = ResourceThresholds.For(SaverKeys.Parse(_settings.Aggressiveness));
		_governor.Enabled = _settings.Auto;
		if (previous.Auto != _settings.Auto || previous.Aggressiveness != _settings.Aggressiveness)
		{
			Log.Write($"Resource saver: auto mode {(_settings.Auto ? "on, " + _settings.Aggressiveness : "off")}");
		}
		Run(_settings.Auto || _governor.Forced.HasValue);
	}

	private void Run(bool on)
	{
		if (on == _running || Volatile.Read(ref _disposed) != 0)
		{
			return;
		}
		_running = on;
		_haveCpu = false;
		_lastSampleAt = 0L;
		try
		{
			_timer.Change(on ? 0 : -1, on ? SampleMs : -1);
		}
		catch (ObjectDisposedException)
		{
		}
		if (!on)
		{
			_latest = new SampleBox(LoadSample.Unknown);
		}
	}

	/// <summary>Called on the island loop a few times a second. True when the level changed; <see cref="Profile"/> then holds the new one.</summary>
	public bool Update(double now, ResourceFacts facts, string foregroundProcess)
	{
		LoadSample sample = _latest.Value;
		facts = facts with
		{
			GpuPercent = sample.OthersGpu,
			CpuPercent = sample.OthersCpu,
			OnBattery = sample.OnBattery,
			BatterySaver = sample.BatterySaver,
			BatteryPercent = sample.BatteryPercent,
			SaveOnBattery = _settings.SaveOnBattery
		};
		ResourceLevel before = _governor.Level;
		if (!_running)
		{
			// Off: no readings, so only a forced level could hold; drop straight back to Normal.
			facts = new ResourceFacts();
		}
		bool changed = _governor.Update(now, in facts);
		if (_governor.Level != ResourceLevel.Normal && _governor.Cause != ResourceTrigger.None)
		{
			_process = foregroundProcess;
		}
		_status = new ResourceSaverStatus(_governor.Level, _governor.Cause, _process, sample, _running);
		if (!changed)
		{
			if (_governor.Level != ResourceLevel.Normal && now - _stintLoggedAt >= 600.0)
			{
				_stintLoggedAt = now;
				Log.Write($"Resource saver: still {_governor.Level} ({Describe(_governor.Cause)}); {SummaryOf(_governor.Level, clear: false)}");
			}
			return false;
		}
		_level = (int)_governor.Level;
		Profile = ResourceProfile.For(_governor.Level);
		_stintLoggedAt = now;
		string reason = _governor.Cause == ResourceTrigger.None ? "nothing holds it any more" : Describe(_governor.Cause);
		string what = foregroundProcess.Length > 0 && _governor.Cause != ResourceTrigger.None && (_governor.Cause & (ResourceTrigger.GpuBusy | ResourceTrigger.CpuBusy | ResourceTrigger.OnBattery | ResourceTrigger.LowBattery | ResourceTrigger.Forced)) == 0 ? (": " + foregroundProcess) : "";
		string load = sample.OthersGpu.HasValue ? $"others GPU {sample.OthersGpu.Value:0}%, CPU {sample.OthersCpu.GetValueOrDefault():0}%" : "load not read yet";
		Log.Write($"Resource saver: {before} → {_governor.Level} ({reason}{what}); {load}. Spent at {before}: {SummaryOf(before, clear: true)}");
		return true;
	}

	private string SummaryOf(ResourceLevel level, bool clear)
	{
		lock (_meterGate)
		{
			UsageSummary summary = _meter.Summary(level);
			if (clear)
			{
				_meter.Clear(level);
			}
			return summary.Seconds > 0.0 ? summary.Describe() : "no readings";
		}
	}

	/// <summary>Average use at a level since <see cref="ResetMeter"/>, for the measurement run.</summary>
	public UsageSummary Measure(ResourceLevel level)
	{
		lock (_meterGate)
		{
			return _meter.Summary(level);
		}
	}

	public void ResetMeter()
	{
		lock (_meterGate)
		{
			_meter.ClearAll();
		}
	}

	public static string Describe(ResourceTrigger cause)
	{
		return ResourceGovernor.Primary(cause) switch
		{
			ResourceTrigger.Forced => "pinned",
			ResourceTrigger.ExclusiveFullscreen => "exclusive fullscreen",
			ResourceTrigger.FullscreenGame => "fullscreen game",
			ResourceTrigger.WindowedGame => "game in front",
			ResourceTrigger.HeavyApp => "heavy app in front",
			ResourceTrigger.GpuBusy => "GPU busy",
			ResourceTrigger.CpuBusy => "CPU busy",
			ResourceTrigger.LowBattery => "low battery or Energy saver",
			ResourceTrigger.FullscreenApp => "fullscreen app",
			ResourceTrigger.OnBattery => "on battery",
			_ => "nothing"
		};
	}

	private void OnTimer()
	{
		if (Volatile.Read(ref _disposed) != 0 || Interlocked.CompareExchange(ref _sampling, 1, 0) != 0)
		{
			return;
		}
		try
		{
			long now = Stopwatch.GetTimestamp();
			double wall = _lastSampleAt == 0 ? 0.0 : (double)(now - _lastSampleAt) / Stopwatch.Frequency;
			_lastSampleAt = now;
			(double Others, double Own, double OwnMsPerSecond)? gpu = _gpu.Sample();
			(double? othersCpu, double ownCores) = SampleCpu(wall);
			bool onBattery = false;
			bool saver = false;
			int percent = 100;
			if (GetSystemPowerStatus(out SystemPowerStatus power))
			{
				bool hasBattery = power.BatteryFlag != 128 && power.BatteryFlag != 255;
				onBattery = hasBattery && power.ACLineStatus == 0;
				saver = power.SystemStatusFlag == 1;
				percent = power.BatteryLifePercent <= 100 ? power.BatteryLifePercent : 100;
			}
			LoadSample sample = new LoadSample(gpu?.Others, gpu?.Own ?? 0.0, othersCpu, ownCores, gpu?.OwnMsPerSecond ?? 0.0, onBattery, saver, percent);
			_latest = new SampleBox(sample);
			if (Trace)
			{
				Log.Write(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Resource saver sample: others GPU {sample.OthersGpu?.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) ?? "?"}%, CPU {sample.OthersCpu?.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) ?? "?"}%; Moku CPU {sample.OwnCpuCores:0.00}% of a core, GPU {sample.OwnGpu:0.00}% ({sample.OwnGpuMsPerSecond:0.00} ms/s); level {(ResourceLevel)_level}"));
			}
			if (wall > 0.0)
			{
				lock (_meterGate)
				{
					_meter.Add((ResourceLevel)_level, wall, in sample);
				}
			}
		}
		catch (Exception ex)
		{
			Log.Write("Resource saver: reading failed: " + ex.Message);
		}
		finally
		{
			Volatile.Write(ref _sampling, 0);
		}
	}

	private (double? Others, double OwnCores) SampleCpu(double wall)
	{
		if (!GetSystemTimes(out long idle, out long kernel, out long user) || !GetProcessTimes(GetCurrentProcess(), out _, out _, out long ownKernel, out long ownUser))
		{
			return (null, 0.0);
		}
		long own = ownKernel + ownUser;
		(double? Others, double OwnCores) result = (null, 0.0);
		if (_haveCpu && wall > 0.0)
		{
			result = ResourceMath.CpuShare(idle - _idle, kernel - _kernel, user - _user, own - _own, wall);
		}
		_idle = idle;
		_kernel = kernel;
		_user = user;
		_own = own;
		_haveCpu = true;
		return result;
	}

	public void Dispose()
	{
		if (Interlocked.Exchange(ref _disposed, 1) != 0)
		{
			return;
		}
		_timer.Dispose();
		_gpu.Dispose();
		ProcessThrottle.Restore();
		_status = ResourceSaverStatus.Idle;
	}

	[DllImport("kernel32.dll")]
	private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

	[DllImport("kernel32.dll")]
	private static extern bool GetProcessTimes(nint process, out long creation, out long exit, out long kernel, out long user);

	[DllImport("kernel32.dll")]
	private static extern nint GetCurrentProcess();

	[DllImport("kernel32.dll")]
	private static extern bool GetSystemPowerStatus(out SystemPowerStatus status);
}
