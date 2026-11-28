namespace Moku.Platform;

internal struct FILETIME64
{
	public uint Low;

	public uint High;

	public readonly ulong Value => ((ulong)High << 32) | Low;
}
