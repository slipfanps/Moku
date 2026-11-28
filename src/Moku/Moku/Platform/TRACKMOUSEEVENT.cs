namespace Moku.Platform;

internal struct TRACKMOUSEEVENT
{
	public uint cbSize;

	public uint dwFlags;

	public nint hwndTrack;

	public uint dwHoverTime;
}
