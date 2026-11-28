using System;
using System.Linq;
using System.Threading;
using Moku.Configuration;
using Moku.Platform;
using Moku.Rendering;
using Moku.Scene;
using SkiaSharp;

namespace Moku.Services;

internal abstract class SkiaDrawer : IDisposable
{
	private const uint FrameTimeoutMs = 2000u;

	private const int ReopenAttempts = 12;

	private const int ReopenDelayMs = 500;

	private const int BusyRetryMs = 500;

	private GpuCompositionHost? _gpu;

	private readonly WindowGlass _glass = new WindowGlass(64, 12.0, null);

	private bool _glassOn;

	private double _glassFps = 24.0;

	private RECT? _saved;

	private RECT _lastIsland;

	private volatile bool _open;

	private volatile bool _passThrough;

	private bool _inDrag;

	private bool _rebuildWanted;

	private bool _placingByCode;

	private int _redrawPending;

	private int _framesFailed;

	private bool _drawing;

	private Timer? _busyRetry;

	private Timer? _reopen;

	protected abstract string Name { get; }

	protected abstract int DefaultWidth { get; }

	protected abstract int DefaultHeight { get; }

	protected abstract int MinWidth { get; }

	protected abstract int MinHeight { get; }

	protected abstract float HeaderDip { get; }

	protected virtual float MorphRadiusDip => 22f;

	protected DrawerWindow? Window { get; private set; }

	protected double Scale => (double)(Window?.Dpi ?? 96) / 96.0;

	protected bool PointerInside { get; private set; }

	public bool IsOpen => _open;

	private static bool ButtonHeld => (Win32.GetAsyncKeyState(1) & 0x8000) != 0;

	public event Action? Changed;

	public event Action<RECT>? Placed;

	protected abstract void Paint(SKCanvas canvas);

	protected abstract RECT DefaultPlace(RECT island, double scale, RECT work);

	private RECT ScreenRect()
	{
		if (Window == null || !Win32.GetWindowRect(Window.Handle, out var lpRect))
		{
			return default(RECT);
		}
		return lpRect;
	}

	protected virtual bool Hover(POINT? p)
	{
		return false;
	}

	protected virtual bool Click(POINT p)
	{
		return false;
	}

	protected virtual nint ButtonCursor(POINT p)
	{
		return 0;
	}

	protected virtual void Wheel(POINT p, int delta)
	{
	}

	protected virtual void Opened()
	{
	}

	protected virtual void TornDown()
	{
	}

	protected virtual void SizeChanged()
	{
	}

	public void SetGlass(bool on, double framesPerSecond)
	{
		UiThread.Post(delegate
		{
			_glassOn = on;
			_glassFps = framesPerSecond;
			SyncGlass();
			if (_open)
			{
				Draw();
			}
		});
	}

	private void SyncGlass()
	{
		_glass.Sync(Window?.Handle ?? 0, _glassOn && _open && Window != null, _glassFps, delegate
		{
			UiThread.Post(delegate
			{
				if (_open)
				{
					Draw();
				}
			});
		});
	}

	protected void PaintCard(SKCanvas canvas, SKRect card, float radiusPx, SKColor surface, SKPaint fill)
	{
		if (!LiquidGlassCard(canvas, card, radiusPx, surface))
		{
			fill.Color = surface;
			canvas.DrawRoundRect(card, radiusPx, fill);
		}
	}

	private bool LiquidGlassCard(SKCanvas canvas, SKRect card, float radiusPx, SKColor surface)
	{
		if (!_glassOn)
		{
			return false;
		}
		using GlassLease glassLease = _glass.Lease();
		return LiquidGlass.FillCard(canvas, card, radiusPx, (float)Scale, glassLease.Picture, surface, _glass.WindowOnScreen());
	}

	public void SetSavedPlace(RECT? place)
	{
		UiThread.Post(delegate
		{
			RECT? saved = _saved;
			if (!saved.HasValue)
			{
				_saved = place;
			}
		});
	}

	public void Toggle(RECT island)
	{
		if (_open)
		{
			Hide();
		}
		else
		{
			Open(island);
		}
	}

	public void Open(RECT island)
	{
		UiThread.Post(delegate
		{
			if (!_inDrag)
			{
				if (_open && Window != null)
				{
					Draw();
				}
				else
				{
					try
					{
						EnsureWindow();
						_lastIsland = island;
						Place(island);
						if (Window.Visible || _passThrough)
						{
							Window.Show(visible: true, activate: false);
						}
						else
						{
							LiquidMorph.Open(ScreenRect(), MorphRadiusDip * (float)Scale, delegate
							{
								if (_open && Window != null)
								{
									Window.Show(visible: true, activate: false);
									Draw();
								}
							});
						}
						_open = true;
						Opened();
						Draw();
					}
					catch (Exception ex)
					{
						Log.Write(Name + " could not open: " + ex.Message);
						Teardown();
						_open = false;
					}
					this.Changed?.Invoke();
				}
			}
		});
	}

	public void Hide()
	{
		UiThread.Post(delegate
		{
			if (_open)
			{
				_open = false;
				if (_inDrag)
				{
					Window?.Show(visible: false);
				}
				else
				{
					DrawerWindow window = Window;
					if (window != null && window.Visible && !_passThrough)
					{
						LiquidMorph.Close(ScreenRect(), MorphRadiusDip * (float)Scale);
					}
					else
					{
						LiquidMorph.Cancel();
					}
					Teardown();
					this.Changed?.Invoke();
				}
			}
		});
	}

	public void Refresh()
	{
		if (!_open || Interlocked.Exchange(ref _redrawPending, 1) == 1)
		{
			return;
		}
		UiThread.Post(delegate
		{
			Volatile.Write(ref _redrawPending, 0);
			if (_open)
			{
				Draw();
			}
		});
	}

	public void SetPassThrough(bool value)
	{
		if (_passThrough == value)
		{
			return;
		}
		_passThrough = value;
		UiThread.Post(delegate
		{
			if (!_inDrag)
			{
				Window?.SetClickThrough(_passThrough);
			}
		});
	}

	private void EnsureWindow()
	{
		if (Window != null)
		{
			return;
		}
		DrawerWindow drawerWindow = new DrawerWindow
		{
			NoActivate = true
		};
		drawerWindow.Create(0, 0, DefaultWidth, DefaultHeight);
		double num = (double)drawerWindow.Dpi / 96.0;
		drawerWindow.MinSize = new POINT
		{
			X = (int)((double)MinWidth * num),
			Y = (int)((double)MinHeight * num)
		};
		drawerWindow.Paint += Draw;
		drawerWindow.Resized += OnResized;
		drawerWindow.MouseMoved += OnMouseMoved;
		drawerWindow.Moved += delegate
		{
			if (_glassOn)
			{
				_glass.Dragging = _inDrag;
				SyncGlass();
				Draw();
			}
		};
		drawerWindow.MouseButton += OnMouseButton;
		drawerWindow.MouseWheel += Wheel;
		drawerWindow.DoubleClicked += OnDoubleClick;
		drawerWindow.MouseLeft += OnMouseLeft;
		drawerWindow.Closed += Hide;
		drawerWindow.CursorFor = CursorAt;
		drawerWindow.SetClickThrough(_passThrough);
		Window = drawerWindow;
		try
		{
			_gpu = new GpuCompositionHost
			{
				FrameTimeoutMs = 2000u
			};
			_gpu.Initialize(drawerWindow.Handle, drawerWindow.Width, drawerWindow.Height);
		}
		catch (Exception)
		{
			_gpu?.Dispose();
			_gpu = null;
			Window = null;
			drawerWindow.Dispose();
			throw;
		}
	}

	private void Teardown()
	{
		_busyRetry?.Dispose();
		_busyRetry = null;
		_glass.Sync(0, on: false, 0.0, delegate
		{
		});
		_gpu?.Dispose();
		_gpu = null;
		Window?.Dispose();
		Window = null;
		PointerInside = false;
		TornDown();
	}

	private void OnResized(int width, int height)
	{
		try
		{
			_gpu?.Resize(width, height);
			SizeChanged();
			Draw();
			if (!_placingByCode && !_inDrag)
			{
				Remember();
			}
		}
		catch (Exception ex)
		{
			Log.Write(Name + " resize: " + ex.Message);
		}
	}

	protected void Draw()
	{
		if (_gpu == null || Window == null || Window.Width <= 0 || Window.Height <= 0 || _drawing)
		{
			return;
		}
		if (_glassOn)
		{
			SyncGlass();
		}
		_drawing = true;
		try
		{
			_gpu.RenderFrame(Paint);
			_framesFailed = 0;
		}
		catch (TimeoutException) when (!_gpu.DeviceLost)
		{
			_busyRetry?.Dispose();
			_busyRetry = new Timer(delegate
			{
				UiThread.Post(delegate
				{
					if (_open)
					{
						Draw();
					}
				});
			}, null, 500, -1);
		}
		catch (Exception ex2)
		{
			if (_framesFailed++ == 0)
			{
				Log.Write(Name + " draw: " + ex2.Message);
			}
			if (_gpu.DeviceLost || _framesFailed >= 4)
			{
				RebuildLater();
			}
		}
		finally
		{
			_drawing = false;
		}
	}

	private void RebuildLater()
	{
		if (_inDrag)
		{
			_rebuildWanted = true;
			if (Window != null)
			{
				Win32.PostMessageW(Window.Handle, 31u, 0, 0);
			}
			return;
		}
		if (Window != null && Win32.GetWindowRect(Window.Handle, out var lpRect) && lpRect.Width > 0)
		{
			_saved = lpRect;
		}
		Teardown();
		_framesFailed = 0;
		Reopen(1);
	}

	private void Reopen(int attempt)
	{
		_reopen?.Dispose();
		if (attempt > 12)
		{
			Log.Write(Name + ": no graphics device came back; it stays closed.");
			_open = false;
			this.Changed?.Invoke();
			return;
		}
		_reopen = new Timer(delegate
		{
			UiThread.Post(delegate
			{
				if (!_open || Window != null)
				{
					return;
				}
				try
				{
					EnsureWindow();
					Place(_lastIsland);
					Window.Show(visible: true, activate: false);
					Draw();
				}
				catch (Exception ex)
				{
					if (attempt == 1)
					{
						Log.Write(Name + " rebuild: " + ex.Message);
					}
					Teardown();
					Reopen(attempt + 1);
				}
			});
		}, null, 500, -1);
	}

	private void SetBounds(int x, int y, int width, int height)
	{
		_placingByCode = true;
		try
		{
			uint dpi = Window.Dpi;
			Window.SetBounds(x, y, width, height);
			if (Window.Dpi != dpi)
			{
				Window.SetBounds(x, y, width, height);
			}
			double scale = Scale;
			Window.MinSize = new POINT
			{
				X = (int)((double)MinWidth * scale),
				Y = (int)((double)MinHeight * scale)
			};
		}
		finally
		{
			_placingByCode = false;
		}
	}

	private void Remember()
	{
		if (Window == null)
		{
			return;
		}
		Win32.GetWindowRect(Window.Handle, out var rect);
		if (rect.Width <= 0 || rect.Height <= 0)
		{
			return;
		}
		RECT rECT = (from m in Win32.GetMonitors()
			orderby Overlap(m.rcWork, rect) descending
			select m.rcWork).FirstOrDefault();
		if (rECT.Right > rECT.Left)
		{
			int num = (int)Math.Round((double)HeaderDip * Scale);
			int num2 = Math.Clamp(rect.Left, rECT.Left - rect.Width / 2, rECT.Right - rect.Width / 2);
			int num3 = Math.Clamp(rect.Top, rECT.Top, rECT.Bottom - num);
			if (num2 != rect.Left || num3 != rect.Top)
			{
				SetBounds(num2, num3, rect.Width, rect.Height);
				rect = new RECT
				{
					Left = num2,
					Top = num3,
					Right = num2 + rect.Width,
					Bottom = num3 + rect.Height
				};
			}
		}
		_saved = rect;
		this.Placed?.Invoke(rect);
	}

	private static long Overlap(RECT area, RECT rect)
	{
		int num = Math.Max(0, Math.Min(area.Right, rect.Right) - Math.Max(area.Left, rect.Left));
		int num2 = Math.Max(0, Math.Min(area.Bottom, rect.Bottom) - Math.Max(area.Top, rect.Top));
		return (long)num * (long)num2;
	}

	private static bool OnScreen(RECT rect)
	{
		return Win32.GetMonitors().Any((MONITORINFO m) => rect.Left >= m.rcWork.Left - rect.Width / 2 && rect.Left < m.rcWork.Right - 40 && rect.Top >= m.rcWork.Top - 10 && rect.Top < m.rcWork.Bottom - 60);
	}

	private void Place(RECT island)
	{
		if (Window == null)
		{
			return;
		}
		RECT? saved = _saved;
		if (saved.HasValue)
		{
			RECT valueOrDefault = saved.GetValueOrDefault();
			if (OnScreen(valueOrDefault))
			{
				SetBounds(valueOrDefault.Left, valueOrDefault.Top, valueOrDefault.Width, valueOrDefault.Height);
				return;
			}
		}
		RECT work = Win32.GetMonitors().FirstOrDefault((MONITORINFO m) => m.rcMonitor.Left <= island.Left && island.Left < m.rcMonitor.Right).rcWork;
		if (work.Right <= work.Left)
		{
			RECT rECT = default(RECT);
			rECT.Left = 0;
			rECT.Top = 0;
			rECT.Right = island.Right + 2000;
			rECT.Bottom = island.Bottom + 2000;
			work = rECT;
		}
		RECT rECT2 = DefaultPlace(island, Scale, work);
		SetBounds(rECT2.Left, rECT2.Top, rECT2.Width, rECT2.Height);
	}

	private void OnMouseMoved(POINT p, uint keys)
	{
		bool num = !PointerInside;
		PointerInside = true;
		if (num | Hover((EdgeAt(p) == 0) ? new POINT?(p) : ((POINT?)null)))
		{
			Draw();
		}
	}

	private void OnMouseLeft()
	{
		PointerInside = false;
		Hover(null);
		Draw();
	}

	private void OnMouseButton(POINT p, bool pressed)
	{
		if (Window == null || !pressed)
		{
			return;
		}
		int edge = EdgeAt(p);
		if (edge != 0)
		{
			if (ButtonHeld)
			{
				RunDrag(delegate
				{
					Window.BeginSystemResize(edge);
				});
			}
		}
		else if (!Click(p) && ButtonHeld)
		{
			RunDrag(Window.BeginSystemMove);
		}
	}

	private void RunDrag(Action drag)
	{
		_inDrag = true;
		try
		{
			drag();
		}
		finally
		{
			_inDrag = false;
			if (_glass.Dragging)
			{
				_glass.Dragging = false;
				SyncGlass();
			}
		}
		if (_rebuildWanted)
		{
			_rebuildWanted = false;
			RebuildLater();
			return;
		}
		Remember();
		if (!_open)
		{
			Teardown();
			this.Changed?.Invoke();
		}
		else
		{
			Window?.SetClickThrough(_passThrough);
			Draw();
		}
	}

	private bool InHeader(POINT p)
	{
		return (double)p.Y < (double)HeaderDip * Scale;
	}

	private void OnDoubleClick(POINT p)
	{
		if (EdgeAt(p) == 0 && InHeader(p) && ButtonCursor(p) == 0)
		{
			_saved = null;
			Place(_lastIsland);
			Remember();
		}
	}

	private int EdgeAt(POINT p)
	{
		if (Window == null)
		{
			return 0;
		}
		double num = 8.0 * Scale;
		bool flag = (double)p.X < num;
		bool flag2 = (double)p.X >= (double)Window.Width - num;
		bool num2 = (double)p.Y < num;
		bool flag3 = (double)p.Y >= (double)Window.Height - num;
		if (num2)
		{
			if (!flag)
			{
				if (flag2)
				{
					return 14;
				}
				return 12;
			}
			return 13;
		}
		if (flag3)
		{
			if (!flag)
			{
				if (flag2)
				{
					return 17;
				}
				return 15;
			}
			return 16;
		}
		if (!flag)
		{
			if (flag2)
			{
				return 11;
			}
			return 0;
		}
		return 10;
	}

	private nint CursorAt(POINT p)
	{
		int num2;
		switch (EdgeAt(p))
		{
		case 10:
		case 11:
			num2 = 32644;
			goto IL_0054;
		case 12:
		case 15:
			num2 = 32645;
			goto IL_0054;
		case 13:
		case 17:
			num2 = 32642;
			goto IL_0054;
		default:
			num2 = 32643;
			goto IL_0054;
		case 0:
			{
				nint num = ButtonCursor(p);
				if (num != 0)
				{
					return num;
				}
				if (!InHeader(p))
				{
					return 0;
				}
				return Win32.LoadCursorW(0, 32646);
			}
			IL_0054:
			return Win32.LoadCursorW(0, num2);
		}
	}

	public void Dispose()
	{
		UiThread.Post(delegate
		{
			_open = false;
			_reopen?.Dispose();
			_reopen = null;
			if (_inDrag)
			{
				Window?.Show(visible: false);
			}
			else
			{
				Teardown();
			}
		});
	}
}
