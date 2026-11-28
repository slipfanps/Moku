using System;

namespace Moku.Core.Diagnostics;

public static class SystemLoad
{
	public static double? FromUtility(double utility)
	{
		if (!double.IsFinite(utility) || !(utility >= 0.0))
		{
			return null;
		}
		return Math.Min(utility, 100.0);
	}

	public static double? FromSystemTimes(ulong idleDelta, ulong kernelDelta, ulong userDelta)
	{
		ulong num = kernelDelta + userDelta;
		if (num == 0L || idleDelta > num)
		{
			return null;
		}
		return Math.Clamp(100.0 * (double)(num - idleDelta) / (double)num, 0.0, 100.0);
	}

	public static double MemoryPercent(ulong totalBytes, ulong availableBytes)
	{
		if (totalBytes == 0L)
		{
			return 0.0;
		}
		ulong num = ((availableBytes >= totalBytes) ? 0 : (totalBytes - availableBytes));
		return 100.0 * (double)num / (double)totalBytes;
	}
}
