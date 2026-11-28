using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Moku.Core.Diagnostics;
using Moku.Core.Integrations;
using Moku.Core.Widgets;
using Moku.Platform;

namespace Moku.Services;

internal sealed class StatsService : IDisposable
{
	private struct SystemPowerStatus
	{
		public byte ACLineStatus;

		public byte BatteryFlag;

		public byte BatteryLifePercent;

		public byte SystemStatusFlag;

		public int BatteryLifeTime;

		public int BatteryFullLifeTime;
	}

	public const double WidgetSampleSeconds = 0.9;

	public const double StripSampleSeconds = 0.1;

	private readonly Stopwatch _clock = Stopwatch.StartNew();

	private double _lastSampleAt = -10.0;

	private ulong _lastIdle;

	private ulong _lastKernel;

	private ulong _lastUser;

	private IReadOnlyList<InterfaceCounters> _lastInterfaces = Array.Empty<InterfaceCounters>();

	private double _lastNetworkAt;

	private double _lastSlowSampleAt = -10.0;

	private nint _pdhQuery;

	private nint _cpuCounter;

	private nint _gpuCounter;

	private nint _thermalCounter;

	private readonly GpuThermal _gpuThermal = new GpuThermal();

	private bool _temperaturesReported;

	private int _readings;

	private bool _pdhTried;

	private bool _pdhFresh;

	private long? _gpuAdapter;

	private bool _gpuAdapterIsGames;

	private string _adaptersLogged = "";

	private volatile int[] _focus = Array.Empty<int>();

	private int _sampling;

	private volatile bool _disposed;

	private static readonly Lazy<bool> ZonesFollowCpu = new Lazy<bool>(delegate
	{
		int num;
		if (GetSystemPowerStatus(out var status))
		{
			num = (Temperatures.ZonesFollowCpu(status.BatteryFlag) ? 1 : 0);
			if (num == 0)
			{
				Log.Write("Temperatures: a desktop (no battery); its thermal zones are not the CPU, so no CPU temperature");
			}
		}
		else
		{
			num = 1;
		}
		return (byte)num != 0;
	});

	public StatsSnapshot Snapshot { get; private set; } = StatsSnapshot.Empty;

	public void SetFocus(int occluding, int fullscreen, int foregroundGame)
	{
		if (!Same(_focus, occluding, fullscreen, foregroundGame))
		{
			_focus = new int[3] { occluding, fullscreen, foregroundGame }.Where((int p) => p > 0).Distinct().ToArray();
		}
	}

	private static bool Same(int[] focus, int a, int b, int c)
	{
		ReadOnlySpan<int> readOnlySpan = [a, b, c];
		for (int i = 0; i < readOnlySpan.Length; i++)
		{
			int num = readOnlySpan[i];
			if (num > 0 && Array.IndexOf(focus, num) < 0)
			{
				return false;
			}
		}
		foreach (int num2 in focus)
		{
			if (num2 != a && num2 != b && num2 != c)
			{
				return false;
			}
		}
		return true;
	}

	public void Sample(double everySeconds)
	{
		double totalSeconds = _clock.Elapsed.TotalSeconds;
		if (totalSeconds - _lastSampleAt < everySeconds || _disposed || Interlocked.CompareExchange(ref _sampling, 1, 0) != 0)
		{
			return;
		}
		_lastSampleAt = totalSeconds;
		Task.Run(delegate
		{
			try
			{
				Read();
			}
			catch (Exception ex)
			{
				Log.Write("Stats: " + ex.Message);
			}
			finally
			{
				Volatile.Write(ref _sampling, 0);
				if (_disposed && Interlocked.CompareExchange(ref _sampling, 1, 0) == 0)
				{
					CloseQuery();
				}
			}
		});
	}

	private void Read()
	{
		CollectCounters();
		float cpu = SampleCpu();
		float? gpu = SampleGpu();
		double now = _clock.Elapsed.TotalSeconds;
		StatsSnapshot prev = Snapshot;
		float item;
		double item2;
		double item3;
		double item4;
		double item5;
		float? cTemp;
		float? gTemp;
		if (now - _lastSlowSampleAt >= 0.95 || prev.TotalGb <= 0.0)
		{
			_lastSlowSampleAt = now;
			(float Percent, double UsedGb, double TotalGb) tuple = SampleMemory();
			item = tuple.Percent;
			item2 = tuple.UsedGb;
			item3 = tuple.TotalGb;
			(double Down, double Up) tuple2 = SampleNetwork();
			item4 = tuple2.Down;
			item5 = tuple2.Up;
			cTemp = SampleCpuTemperature();
			gTemp = SampleGpuTemperature();
		}
		else
		{
			item = prev.Memory;
			item2 = prev.UsedGb;
			item3 = prev.TotalGb;
			item4 = prev.DownBytesPerSec;
			item5 = prev.UpBytesPerSec;
			cTemp = prev.CpuTemp;
			gTemp = prev.GpuTemp;
		}
		Snapshot = new StatsSnapshot(cpu, gpu, item, item4, item5, item2, item3, cTemp, gTemp);
		if (!_temperaturesReported && _pdhTried && ++_readings >= 3)
		{
			_temperaturesReported = true;
			float? cpuTemp = Snapshot.CpuTemp;
			object obj;
			if (cpuTemp.HasValue)
			{
				float valueOrDefault = cpuTemp.GetValueOrDefault();
				obj = $"{valueOrDefault:0} °C";
			}
			else
			{
				obj = "not reported";
			}
			cpuTemp = Snapshot.GpuTemp;
			object obj2;
			if (cpuTemp.HasValue)
			{
				float valueOrDefault2 = cpuTemp.GetValueOrDefault();
				obj2 = $"{valueOrDefault2:0} °C";
			}
			else
			{
				obj2 = "not reported";
			}
			Log.Write("Temperatures: CPU " + (string?)obj + ", GPU " + (string?)obj2);
		}
	}

	private float SampleCpu()
	{
		float? num = SampleCpuTimes();
		if (_pdhFresh && _cpuCounter != 0)
		{
			List<(string, double)> list = Win32.ReadCounterItems(_cpuCounter);
			if (list != null && list.Count >= 1)
			{
				double? num2 = SystemLoad.FromUtility(list[0].Item2);
				if (num2.HasValue)
				{
					double valueOrDefault = num2.GetValueOrDefault();
					return (float)valueOrDefault;
				}
			}
		}
		return num ?? Snapshot.Cpu;
	}

	private float? SampleCpuTimes()
	{
		if (!Win32.GetSystemTimes(out var idle, out var kernel, out var user))
		{
			return null;
		}
		bool num = _lastKernel == 0;
		double? num2 = SystemLoad.FromSystemTimes(idle.Value - _lastIdle, kernel.Value - _lastKernel, user.Value - _lastUser);
		_lastIdle = idle.Value;
		_lastKernel = kernel.Value;
		_lastUser = user.Value;
		if (!num && num2.HasValue)
		{
			return (float)num2.Value;
		}
		return null;
	}

	private static (float Percent, double UsedGb, double TotalGb) SampleMemory()
	{
		MEMORYSTATUSEX mEMORYSTATUSEX = default(MEMORYSTATUSEX);
		mEMORYSTATUSEX.dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>();
		MEMORYSTATUSEX buffer = mEMORYSTATUSEX;
		if (!Win32.GlobalMemoryStatusEx(ref buffer))
		{
			return (Percent: 0f, UsedGb: 0.0, TotalGb: 0.0);
		}
		ulong num = ((buffer.ullTotalPhys > buffer.ullAvailPhys) ? (buffer.ullTotalPhys - buffer.ullAvailPhys) : 0);
		return (Percent: (float)SystemLoad.MemoryPercent(buffer.ullTotalPhys, buffer.ullAvailPhys), UsedGb: (double)num / 1073741824.0, TotalGb: (double)buffer.ullTotalPhys / 1073741824.0);
	}

	private (double Down, double Up) SampleNetwork()
	{
		IReadOnlyList<InterfaceCounters> readOnlyList = NetworkTraffic.Counted(InterfaceTable.Read());
		double totalSeconds = _clock.Elapsed.TotalSeconds;
		(double Down, double Up) result = NetworkTraffic.Rate(_lastInterfaces, readOnlyList, totalSeconds - _lastNetworkAt);
		_lastInterfaces = readOnlyList;
		_lastNetworkAt = totalSeconds;
		return result;
	}

	private void CollectCounters()
	{
		_pdhFresh = false;
		if (!_pdhTried)
		{
			_pdhTried = true;
			if (Win32.PdhOpenQueryW(0, 0, out _pdhQuery) != 0)
			{
				_pdhQuery = 0;
				return;
			}
			if (Win32.PdhAddEnglishCounterW(_pdhQuery, "\\Processor Information(_Total)\\% Processor Utility", 0, out _cpuCounter) != 0)
			{
				_cpuCounter = 0;
			}
			if (Win32.PdhAddEnglishCounterW(_pdhQuery, "\\GPU Engine(*)\\Utilization Percentage", 0, out _gpuCounter) != 0)
			{
				_gpuCounter = 0;
			}
			if (Win32.PdhAddEnglishCounterW(_pdhQuery, "\\Thermal Zone Information(*)\\High Precision Temperature", 0, out _thermalCounter) != 0)
			{
				_thermalCounter = 0;
			}
			if (_cpuCounter == 0 && _gpuCounter == 0 && _thermalCounter == 0)
			{
				Win32.PdhCloseQuery(_pdhQuery);
				_pdhQuery = 0;
			}
			else
			{
				Win32.PdhCollectQueryData(_pdhQuery);
			}
		}
		else if (_pdhQuery != 0)
		{
			_pdhFresh = Win32.PdhCollectQueryData(_pdhQuery) == 0;
		}
	}

	private float? SampleGpu()
	{
		if (_pdhQuery == 0 || _gpuCounter == 0)
		{
			return null;
		}
		if (!_pdhFresh)
		{
			return Snapshot.Gpu;
		}
		IReadOnlyList<GpuAdapterLoad> adapters = GpuEngineLoad.PerAdapter(from i in Win32.ReadCounterItems(_gpuCounter)
			select (Name: i.Name, Value: i.Value), (IReadOnlyCollection<int>?)(object)_focus);
		LogAdapters(adapters);
		GpuAdapterLoad? gpuAdapterLoad = GpuEngineLoad.Choose(adapters, _gpuAdapter);
		if (gpuAdapterLoad.HasValue)
		{
			GpuAdapterLoad valueOrDefault = gpuAdapterLoad.GetValueOrDefault();
			_gpuAdapter = valueOrDefault.Luid;
			_gpuAdapterIsGames = valueOrDefault.FocusPercent > 0.0;
			return (float)valueOrDefault.Percent;
		}
		return Snapshot.Gpu;
	}

	private void LogAdapters(IReadOnlyList<GpuAdapterLoad> adapters)
	{
		string text = string.Join(", ", adapters.Select((GpuAdapterLoad a) => $"0x{a.Luid:X}"));
		if (!(text == _adaptersLogged))
		{
			_adaptersLogged = text;
			Log.Write("GPU load: adapters " + text);
		}
	}

	private float? SampleCpuTemperature()
	{
		if (_pdhQuery == 0 || _thermalCounter == 0 || !_pdhFresh || !ZonesFollowCpu.Value)
		{
			return null;
		}
		double? num = Temperatures.FromThermalZones(from i in Win32.ReadCounterItems(_thermalCounter)
			select i.Value);
		if (num.HasValue)
		{
			double valueOrDefault = num.GetValueOrDefault();
			return (float)valueOrDefault;
		}
		return null;
	}

	[DllImport("kernel32.dll")]
	private static extern bool GetSystemPowerStatus(out SystemPowerStatus status);

	private float? SampleGpuTemperature()
	{
		try
		{
			ulong num = _gpuThermal.Read(_gpuAdapter);
			if (num == 0L && !_gpuAdapterIsGames)
			{
				num = _gpuThermal.Read(null);
			}
			double? num2 = Temperatures.FromDriver(num);
			float? result;
			if (num2.HasValue)
			{
				double valueOrDefault = num2.GetValueOrDefault();
				result = (float)valueOrDefault;
			}
			else
			{
				result = null;
			}
			return result;
		}
		catch (Exception ex) when (((ex is DllNotFoundException || ex is EntryPointNotFoundException) ? 1 : 0) != 0)
		{
			return null;
		}
	}

	public static string FormatRate(double bytesPerSec)
	{
		if (!(bytesPerSec >= 1048576.0))
		{
			if (bytesPerSec >= 1024.0)
			{
				return $"{bytesPerSec / 1024.0:0} KB/s";
			}
			return $"{bytesPerSec:0} B/s";
		}
		return $"{bytesPerSec / 1048576.0:0.0} MB/s";
	}

	public void Dispose()
	{
		_disposed = true;
		if (Interlocked.CompareExchange(ref _sampling, 1, 0) == 0)
		{
			CloseQuery();
		}
	}

	private void CloseQuery()
	{
		if (_pdhQuery != 0)
		{
			Win32.PdhCloseQuery(_pdhQuery);
		}
		_pdhQuery = 0;
		_gpuThermal.Dispose();
	}
}
