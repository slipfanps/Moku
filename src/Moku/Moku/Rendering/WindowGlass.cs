using System;
using System.Collections.Generic;
using Moku.Core.Integrations;
using Moku.Platform;
using SkiaSharp;

namespace Moku.Rendering;

internal sealed class WindowGlass(int marginPx = 64, double idleFramesPerSecond = 12.0, float? blur = null, bool wholeScreens = false, float scale = 1f) : IDisposable
{
	private DesktopBackdrop? _backdrop;

	private nint _hwnd;

	private bool _excluded;

	public static volatile bool Frozen;

	private const double DragFramesPerSecond = 60.0;

	public GlassBackdrop? Latest => _backdrop?.Latest;

	public bool Dragging { get; set; }

	public GlassLease Lease()
	{
		return _backdrop?.Lease() ?? default(GlassLease);
	}

	public SKPointI WindowOnScreen()
	{
		if (_hwnd == 0 || !Win32.GetWindowRect(_hwnd, out var lpRect))
		{
			return default(SKPointI);
		}
		return new SKPointI(lpRect.Left, lpRect.Top);
	}

	public void Sync(nint hwnd, bool on, double framesPerSecond, Action redraw)
	{
		if (!on || hwnd == 0)
		{
			Stop();
			return;
		}
		if (_backdrop == null || _hwnd != hwnd)
		{
			Stop();
			_hwnd = hwnd;
			DesktopBackdrop obj = new DesktopBackdrop(() => (!wholeScreens) ? Bounds(hwnd) : Screens(hwnd))
			{
				Margin = marginPx,
				IdleFramesPerSecond = idleFramesPerSecond,
				Blur = (blur ?? 2.2f),
				Scale = scale
			};
			float? num = blur;
			obj.FollowsLook = !num.HasValue;
			_backdrop = obj;
			_backdrop.FrameReady += redraw;
		}
		_backdrop.FramesPerSecond = (Dragging ? Math.Max(framesPerSecond, 60.0) : framesPerSecond);
		_backdrop.Paused = Frozen && (object)_backdrop.Latest != null;
		bool flag = !_backdrop.Paused;
		if (flag != _excluded)
		{
			CapturePrivacy.SetGlass(hwnd, flag);
			_excluded = flag;
		}
	}

	private static (int X, int Y, int W, int H) Bounds(nint hwnd)
	{
		if (!Win32.GetWindowRect(hwnd, out var lpRect))
		{
			return (X: 0, Y: 0, W: 0, H: 0);
		}
		return (X: lpRect.Left, Y: lpRect.Top, W: lpRect.Right - lpRect.Left, H: lpRect.Bottom - lpRect.Top);
	}

	private static (int X, int Y, int W, int H) Screens(nint hwnd)
	{
		var (left, top, num, num2) = Bounds(hwnd);
		if (num <= 0 || num2 <= 0)
		{
			return (X: 0, Y: 0, W: 0, H: 0);
		}
		List<PixelRect> screens = Win32.GetMonitors().ConvertAll((MONITORINFO m) => new PixelRect(m.rcMonitor.Left, m.rcMonitor.Top, m.rcMonitor.Right - m.rcMonitor.Left, m.rcMonitor.Bottom - m.rcMonitor.Top));
		PixelRect pixelRect = GlassGeometry.ScreensUnder(new PixelRect(left, top, num, num2), screens);
		return (X: pixelRect.Left, Y: pixelRect.Top, W: pixelRect.Width, H: pixelRect.Height);
	}

	private void Stop()
	{
		_backdrop?.Dispose();
		_backdrop = null;
		if (_hwnd != 0 && _excluded)
		{
			CapturePrivacy.SetGlass(_hwnd, reading: false);
		}
		_hwnd = 0;
		_excluded = false;
	}

	public void Dispose()
	{
		Stop();
	}
}
