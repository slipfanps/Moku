using System;
using Moku.Platform;
using Moku.Rendering;
using SkiaSharp;

namespace Moku.Taskbar;

// A small always-on-top window drawn with Skia, built like the bar's: an overlay window that never takes the focus and
// lets clicks through outside what it draws, over a composition swap chain. The tray flyout and the status capsule use it.
internal sealed class SkiaPopup : IDisposable
{
	private readonly GpuCompositionHost _gpu = new GpuCompositionHost
	{
		PaceToDisplay = true,
		SkipWhenBehind = true
	};

	private int _framesFailed;

	private long _nextRebuildAt;

	private readonly string _name;

	public OverlayWindow Window { get; }

	public SkiaPopup(string name, string title)
	{
		_name = name;
		Window = new OverlayWindow
		{
			QuitOnDestroy = false,
			Title = title
		};
	}

	public bool Created => Window.Handle != 0;

	public bool Shown { get; private set; }

	public int X { get; private set; }

	public int Y { get; private set; }

	public int W { get; private set; }

	public int H { get; private set; }

	public double RefreshHz { get; private set; } = 60.0;

	public bool LastFrameSkipped => _gpu.LastFrameSkipped;

	public int SyncInterval
	{
		get => _gpu.SyncInterval;
		set => _gpu.SyncInterval = value;
	}

	public SKRectI OnScreen => new SKRectI(X, Y, X + W, Y + H);

	// Builds the window the first time (it then shows at once), or moves and resizes it.
	public void Place(int x, int y, int w, int h)
	{
		w = Math.Max(1, w);
		h = Math.Max(1, h);
		if (!Created)
		{
			Window.Create(x, y, w, h);
			_gpu.Initialize(Window.Handle, w, h);
			RefreshHz = Win32.RefreshRateFor(Window.Handle);
			Shown = true;
		}
		else if (x != X || y != Y || w != W || h != H)
		{
			Window.SetBounds(x, y, w, h);
			if (w != W || h != H)
			{
				try
				{
					_gpu.Resize(w, h);
				}
				catch (Exception ex)
				{
					Log.Write(_name + " resize: " + ex.Message);
				}
			}
		}
		X = x;
		Y = y;
		W = w;
		H = h;
	}

	public void Show(bool on)
	{
		if (!Created || on == Shown)
		{
			return;
		}
		Shown = on;
		if (!on)
		{
			Window.SetClickThrough(value: true);
		}
		Window.Show(on);
		if (on)
		{
			Window.RestoreTopmost();
		}
	}

	public bool Render(Action<SKCanvas> draw, bool clearType)
	{
		if (!Created || !Shown)
		{
			return false;
		}
		try
		{
			_gpu.ClearTypeText = clearType;
			_gpu.RenderFrame(draw);
			_framesFailed = 0;
			return !_gpu.LastFrameSkipped;
		}
		catch (Exception ex)
		{
			if (_gpu.DeviceLost)
			{
				Rebuild();
			}
			else if (++_framesFailed == 1)
			{
				Log.Write(_name + " frame failed, recovering: " + ex.Message);
			}
			return false;
		}
	}

	public bool CheckDevice()
	{
		if (!Created || !_gpu.DeviceLost)
		{
			return false;
		}
		Rebuild();
		return true;
	}

	private void Rebuild()
	{
		long now = Environment.TickCount64;
		if (now < _nextRebuildAt)
		{
			return;
		}
		_nextRebuildAt = now + 1000;
		try
		{
			_gpu.Recreate();
		}
		catch (Exception ex)
		{
			Log.Write(_name + " graphics device not back yet: " + ex.Message);
		}
	}

	public void PurgeCaches()
	{
		if (Created)
		{
			_gpu.PurgeCaches();
		}
	}

	public void Dispose()
	{
		_gpu.Dispose();
		Window.Dispose();
	}
}
