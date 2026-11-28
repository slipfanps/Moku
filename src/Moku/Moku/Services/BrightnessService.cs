using System;
using System.Collections.Generic;
using System.Management;
using System.Threading;
using System.Threading.Tasks;
using Moku.Core.Displays;
using Moku.Platform;

namespace Moku.Services;

public sealed class BrightnessService : IDisposable
{
	private const string Scope = "root\\WMI";

	private ManagementEventWatcher? _watcher;

	private DdcMonitors? _ddc;

	private bool _hasPanel;

	private volatile string? _panelScreen;

	private volatile string? _screen;

	private readonly object _targetGate = new object();

	private BrightnessTarget _target = BrightnessTarget.Nothing;

	private int _panelLevel;

	private int _ddcBusy;

	private int _sets;

	private const long DdcQuietMs = 2000L;

	private int _wanted = -1;

	private int _applying;

	private long _lastSetAt;

	private const long OwnChangeMs = 800L;

	public BrightnessSnapshot Snapshot { get; private set; } = new BrightnessSnapshot(Available: false, 0);

	private BrightnessTarget Target
	{
		get
		{
			lock (_targetGate)
			{
				return _target;
			}
		}
	}

	public event Action? Changed;

	public void Start()
	{
		try
		{
			int? num = ReadPanel();
			if (num.HasValue)
			{
				int valueOrDefault = num.GetValueOrDefault();
				_hasPanel = true;
				_panelLevel = valueOrDefault;
				_panelScreen = DisplayPaths.BuiltInScreen();
				Log.Write("Brightness: built-in panel on " + (_panelScreen ?? "an unnamed screen"));
				WatchPanel();
			}
		}
		catch (Exception ex)
		{
			Log.Write("Brightness: no built-in panel (" + ex.Message + ")");
		}
		Retarget(read: false);
		FindMonitors();
	}

	private void WatchPanel()
	{
		_watcher = new ManagementEventWatcher(new ManagementScope("root\\WMI"), new EventQuery("SELECT * FROM WmiMonitorBrightnessEvent"));
		_watcher.EventArrived += delegate(object _, EventArrivedEventArgs e)
		{
			try
			{
				if (Environment.TickCount64 - Volatile.Read(in _lastSetAt) >= 800)
				{
					int num = Math.Clamp(Convert.ToInt32(e.NewEvent["Brightness"]), 0, 100);
					Volatile.Write(ref _panelLevel, num);
					if (Target.Way == BrightnessWay.Panel)
					{
						Snapshot = new BrightnessSnapshot(Available: true, num);
						this.Changed?.Invoke();
					}
				}
			}
			catch (Exception ex)
			{
				Log.Write("Brightness event: " + ex.Message);
			}
		};
		_watcher.Start();
	}

	public void UseScreen(string? screen)
	{
		if (!string.IsNullOrEmpty(screen) && !string.Equals(screen, _screen, StringComparison.OrdinalIgnoreCase))
		{
			_screen = screen;
			Retarget(read: true);
		}
	}

	private void Retarget(bool read)
	{
		IReadOnlyList<string> monitorScreens = _ddc?.Screens ?? Array.Empty<string>();
		BrightnessTarget brightnessTarget;
		lock (_targetGate)
		{
			brightnessTarget = (_target = BrightnessTarget.For(_screen, _hasPanel, _panelScreen, monitorScreens));
		}
		switch (brightnessTarget.Way)
		{
		case BrightnessWay.Panel:
			Snapshot = new BrightnessSnapshot(Available: true, Volatile.Read(in _panelLevel));
			break;
		case BrightnessWay.Monitor:
			if (!Snapshot.Available)
			{
				Snapshot = new BrightnessSnapshot(Available: true, 50);
			}
			if (read)
			{
				ReadMonitorSoon(brightnessTarget.Screen);
			}
			break;
		default:
			Snapshot = new BrightnessSnapshot(Available: false, 0);
			break;
		}
	}

	private void ReadMonitorSoon(string screen)
	{
		int sets = Volatile.Read(in _sets);
		Task.Run(delegate
		{
			try
			{
				int? num = _ddc?.Read(screen);
				if (num.HasValue)
				{
					int valueOrDefault = num.GetValueOrDefault();
					if (Volatile.Read(in _sets) == sets && !(Target.Screen != screen))
					{
						Snapshot = new BrightnessSnapshot(Available: true, Math.Clamp(valueOrDefault, 0, 100));
					}
				}
			}
			catch (Exception ex)
			{
				Log.Write("Monitor brightness read failed: " + ex.Message);
			}
		});
	}

	public void FindMonitors()
	{
		if (Interlocked.CompareExchange(ref _ddcBusy, 1, 0) != 0)
		{
			return;
		}
		Task.Run(delegate
		{
			try
			{
				if (_hasPanel)
				{
					_panelScreen = DisplayPaths.BuiltInScreen();
				}
				DdcMonitors ddcMonitors = DdcMonitors.Open();
				Interlocked.Exchange(ref _ddc, (ddcMonitors.Count > 0) ? ddcMonitors : null)?.Dispose();
				if (ddcMonitors.Count == 0)
				{
					ddcMonitors.Dispose();
				}
				Retarget(read: true);
			}
			catch (Exception ex)
			{
				Log.Write("Monitor brightness scan failed: " + ex.Message);
			}
			finally
			{
				Volatile.Write(ref _ddcBusy, 0);
			}
		});
	}

	public void RefreshMonitors()
	{
		BrightnessTarget target = Target;
		if (target.Way != BrightnessWay.Monitor || _ddc == null || Volatile.Read(in _applying) != 0 || Environment.TickCount64 - Volatile.Read(in _lastSetAt) < 2000 || Interlocked.CompareExchange(ref _ddcBusy, 1, 0) != 0)
		{
			return;
		}
		Task.Run(delegate
		{
			try
			{
				int? num = _ddc?.Read(target.Screen);
				if (num.HasValue)
				{
					int valueOrDefault = num.GetValueOrDefault();
					if (Volatile.Read(in _applying) == 0 && !(Target.Screen != target.Screen))
					{
						valueOrDefault = Math.Clamp(valueOrDefault, 0, 100);
						if (valueOrDefault != Snapshot.Percent)
						{
							Snapshot = new BrightnessSnapshot(Available: true, valueOrDefault);
							this.Changed?.Invoke();
						}
					}
				}
			}
			catch (Exception ex)
			{
				Log.Write("Monitor brightness read failed: " + ex.Message);
			}
			finally
			{
				Volatile.Write(ref _ddcBusy, 0);
			}
		});
	}

	public void Set(int percent)
	{
		percent = Math.Clamp(percent, 0, 100);
		Interlocked.Increment(ref _sets);
		Volatile.Write(ref _lastSetAt, Environment.TickCount64);
		if (Snapshot.Available)
		{
			Snapshot = new BrightnessSnapshot(Available: true, percent);
		}
		Volatile.Write(ref _wanted, percent);
		if (Interlocked.CompareExchange(ref _applying, 1, 0) != 0)
		{
			return;
		}
		Task.Run(delegate
		{
			try
			{
				int percent2;
				while ((percent2 = Interlocked.Exchange(ref _wanted, -1)) >= 0)
				{
					Apply(percent2);
				}
			}
			finally
			{
				Interlocked.Exchange(ref _applying, 0);
				int num = Volatile.Read(in _wanted);
				if (num >= 0)
				{
					Set(num);
				}
			}
		});
	}

	private void Apply(int percent)
	{
		BrightnessTarget target = Target;
		if (target.Way == BrightnessWay.Monitor)
		{
			_ddc?.Set(target.Screen, percent);
			Snapshot = new BrightnessSnapshot(Available: true, percent);
		}
		else
		{
			if (target.Way != BrightnessWay.Panel)
			{
				return;
			}
			try
			{
				using ManagementObjectSearcher managementObjectSearcher = new ManagementObjectSearcher("root\\WMI", "SELECT * FROM WmiMonitorBrightnessMethods");
				using ManagementObjectCollection.ManagementObjectEnumerator managementObjectEnumerator = managementObjectSearcher.Get().GetEnumerator();
				if (managementObjectEnumerator.MoveNext())
				{
					ManagementObject managementObject = (ManagementObject)managementObjectEnumerator.Current;
					using (managementObject)
					{
						managementObject.InvokeMethod("WmiSetBrightness", new object[2]
						{
							1u,
							(byte)percent
						});
					}
					Volatile.Write(ref _panelLevel, percent);
					Snapshot = new BrightnessSnapshot(Available: true, percent);
				}
			}
			catch (Exception ex)
			{
				Log.Write("Set brightness failed: " + ex.Message);
			}
		}
	}

	private static int? ReadPanel()
	{
		using ManagementObjectSearcher managementObjectSearcher = new ManagementObjectSearcher("root\\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness");
		using (ManagementObjectCollection.ManagementObjectEnumerator managementObjectEnumerator = managementObjectSearcher.Get().GetEnumerator())
		{
			if (managementObjectEnumerator.MoveNext())
			{
				ManagementBaseObject current = managementObjectEnumerator.Current;
				using (current)
				{
					return Math.Clamp(Convert.ToInt32(current["CurrentBrightness"]), 0, 100);
				}
			}
		}
		return null;
	}

	public void Dispose()
	{
		try
		{
			_watcher?.Stop();
		}
		catch
		{
		}
		_watcher?.Dispose();
		Interlocked.Exchange(ref _ddc, null)?.Dispose();
	}
}
