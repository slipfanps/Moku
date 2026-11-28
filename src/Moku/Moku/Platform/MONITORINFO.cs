namespace Moku.Platform;

internal struct MONITORINFO
{
	public uint cbSize;

	public RECT rcMonitor;

	public RECT rcWork;

	public uint dwFlags;
}
