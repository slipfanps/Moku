using System.Runtime.InteropServices;

namespace Moku.Platform;

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct WNDCLASSEXW
{
	public uint cbSize;

	public uint style;

	public nint lpfnWndProc;

	public int cbClsExtra;

	public int cbWndExtra;

	public nint hInstance;

	public nint hIcon;

	public nint hCursor;

	public nint hbrBackground;

	public nint lpszMenuName;

	[MarshalAs(UnmanagedType.LPWStr)]
	public string lpszClassName;

	public nint hIconSm;
}
