using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Moku.Platform;

namespace Moku.Services;

internal sealed class Footprint
{
	private const double BytesPerMegaByte = 1048576.0;

	private TimeSpan _cpuBefore;

	private long _before;

	public Footprint()
	{
		Reset();
	}

	public void Reset()
	{
		_cpuBefore = Environment.CpuUsage.TotalTime;
		_before = Stopwatch.GetTimestamp();
	}

	public FootprintSample Sample()
	{
		TimeSpan totalTime = Environment.CpuUsage.TotalTime;
		long timestamp = Stopwatch.GetTimestamp();
		TimeSpan elapsedTime = Stopwatch.GetElapsedTime(_before, timestamp);
		double value = ((elapsedTime > TimeSpan.Zero) ? ((totalTime - _cpuBefore) / elapsedTime / (double)Environment.ProcessorCount * 100.0) : 0.0);
		_cpuBefore = totalTime;
		_before = timestamp;
		return new FootprintSample((double)PrivateBytes() / 1048576.0, Math.Clamp(value, 0.0, 100.0));
	}

	private static long PrivateBytes()
	{
		PROCESS_MEMORY_COUNTERS_EX2 pROCESS_MEMORY_COUNTERS_EX = default(PROCESS_MEMORY_COUNTERS_EX2);
		pROCESS_MEMORY_COUNTERS_EX.cb = (uint)Marshal.SizeOf<PROCESS_MEMORY_COUNTERS_EX2>();
		PROCESS_MEMORY_COUNTERS_EX2 counters = pROCESS_MEMORY_COUNTERS_EX;
		if (!Win32.GetProcessMemoryInfo(Win32.GetCurrentProcess(), ref counters, counters.cb))
		{
			return Environment.WorkingSet;
		}
		return (long)((counters.PrivateWorkingSetSize != 0) ? counters.PrivateWorkingSetSize : counters.WorkingSetSize);
	}
}
