namespace Moku.Platform;

internal struct MSG
{
	public nint hwnd;

	public uint message;

	public nint wParam;

	public nint lParam;

	public uint time;

	public POINT pt;
}
