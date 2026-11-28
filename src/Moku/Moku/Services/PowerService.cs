using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace Moku.Services;

public sealed class PowerService : IDisposable
{
	private struct SYSTEM_POWER_STATUS
	{
		public byte ACLineStatus;

		public byte BatteryFlag;

		public byte BatteryLifePercent;

		public byte SystemStatusFlag;

		public int BatteryLifeTime;

		public int BatteryFullLifeTime;
	}

	private const int LowPercent = 20;

	private const int CriticalPercent = 10;

	private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(60L);

	private readonly Timer _timer;

	private bool _warnedLow;

	private bool _warnedCritical;

	private readonly object _gate = new object();

	private bool _polling;

	private bool _disposed;

	public PowerSnapshot Snapshot { get; private set; }

	public event Action<PowerEvent>? Changed;

	public PowerService()
	{
		Snapshot = Read(out var noBattery);
		_warnedLow = Snapshot.Percent <= 20 && !Snapshot.OnAc;
		_warnedCritical = Snapshot.Percent <= 10 && !Snapshot.OnAc;
		_polling = !noBattery;
		_timer = new Timer(delegate
		{
			Poll();
		}, null, _polling ? PollInterval : Timeout.InfiniteTimeSpan, _polling ? PollInterval : Timeout.InfiniteTimeSpan);
	}

	private void Poll()
	{
		try
		{
			Refresh();
		}
		catch (Exception ex)
		{
			Log.Write("Battery read failed: " + ex.Message);
		}
	}

	public void Refresh()
	{
		PowerSnapshot snapshot = Snapshot;
		bool noBattery;
		PowerSnapshot powerSnapshot2 = (Snapshot = Read(out noBattery));
		SetPolling(!noBattery);
		if (!powerSnapshot2.HasBattery)
		{
			return;
		}
		PowerEvent powerEvent = PowerEvent.None;
		if (powerSnapshot2.OnAc && !snapshot.OnAc)
		{
			powerEvent = PowerEvent.PluggedIn;
			_warnedLow = (_warnedCritical = false);
		}
		else if (!powerSnapshot2.OnAc && snapshot.OnAc)
		{
			powerEvent = PowerEvent.Unplugged;
		}
		else if (!powerSnapshot2.OnAc && powerSnapshot2.Percent <= 10 && !_warnedCritical)
		{
			powerEvent = PowerEvent.CriticalBattery;
			_warnedCritical = true;
		}
		else if (!powerSnapshot2.OnAc && powerSnapshot2.Percent <= 20 && !_warnedLow)
		{
			powerEvent = PowerEvent.LowBattery;
			_warnedLow = true;
		}
		if (powerEvent == PowerEvent.None && powerSnapshot2.Percent == snapshot.Percent)
		{
			return;
		}
		try
		{
			this.Changed?.Invoke(powerEvent);
		}
		catch (Exception ex)
		{
			Log.Write("Battery change handler: " + ex.Message);
		}
	}

	private void SetPolling(bool on)
	{
		lock (_gate)
		{
			if (!_disposed && _polling != on)
			{
				_polling = on;
				TimeSpan timeSpan = (on ? PollInterval : Timeout.InfiniteTimeSpan);
				_timer.Change(timeSpan, timeSpan);
			}
		}
	}

	private static PowerSnapshot Read(out bool noBattery)
	{
		noBattery = false;
		if (!GetSystemPowerStatus(out var status))
		{
			return new PowerSnapshot(HasBattery: false, 0, OnAc: true, IsCharging: false);
		}
		noBattery = (status.BatteryFlag & 0x80) != 0 && status.BatteryFlag != byte.MaxValue;
		bool hasBattery = (status.BatteryFlag & 0x80) == 0 && status.BatteryFlag != byte.MaxValue;
		int percent = ((status.BatteryLifePercent != byte.MaxValue) ? status.BatteryLifePercent : 0);
		bool flag = status.ACLineStatus == 1;
		bool isCharging = (status.BatteryFlag & 8) != 0;
		int batteryLifeTime = status.BatteryLifeTime;
		return new PowerSnapshot(hasBattery, percent, flag, isCharging, flag ? (-1) : batteryLifeTime);
	}

	public void Dispose()
	{
		lock (_gate)
		{
			_disposed = true;
			_timer.Dispose();
		}
	}

	[DllImport("kernel32.dll")]
	private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS status);
}
