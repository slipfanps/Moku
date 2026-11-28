using System.Runtime.InteropServices;

namespace Moku.Platform;

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct MONITORINFOEXW
{
	public uint cbSize;

	public RECT rcMonitor;

	public RECT rcWork;

	public uint dwFlags;

	[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
	public string szDevice;
}
