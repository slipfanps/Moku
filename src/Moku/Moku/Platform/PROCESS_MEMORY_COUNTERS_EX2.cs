namespace Moku.Platform;

internal struct PROCESS_MEMORY_COUNTERS_EX2
{
	public uint cb;

	public uint PageFaultCount;

	public nuint PeakWorkingSetSize;

	public nuint WorkingSetSize;

	public nuint QuotaPeakPagedPoolUsage;

	public nuint QuotaPagedPoolUsage;

	public nuint QuotaPeakNonPagedPoolUsage;

	public nuint QuotaNonPagedPoolUsage;

	public nuint PagefileUsage;

	public nuint PeakPagefileUsage;

	public nuint PrivateUsage;

	public nuint PrivateWorkingSetSize;

	public ulong SharedCommitUsage;
}
