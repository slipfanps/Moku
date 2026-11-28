using System.Runtime.InteropServices;
using Moku.Core.Widgets;
using Moku.Platform;

namespace Moku.Services;

internal static class ColorPicker
{
	private const uint ClrInvalid = uint.MaxValue;

	[DllImport("user32.dll")]
	private static extern nint GetDC(nint hwnd);

	[DllImport("user32.dll")]
	private static extern int ReleaseDC(nint hwnd, nint hdc);

	[DllImport("gdi32.dll")]
	private static extern uint GetPixel(nint hdc, int x, int y);

	public static ScreenColor? UnderCursor()
	{
		if (!Win32.GetCursorPos(out var lpPoint))
		{
			return null;
		}
		nint dC = GetDC(0);
		if (dC == 0)
		{
			return null;
		}
		try
		{
			uint pixel = GetPixel(dC, lpPoint.X, lpPoint.Y);
			return (pixel == uint.MaxValue) ? ((ScreenColor?)null) : new ScreenColor?(ScreenColor.FromColorRef(pixel));
		}
		finally
		{
			ReleaseDC(0, dC);
		}
	}
}
