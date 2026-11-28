using System;
using System.Globalization;
using Moku.Core.Diagnostics;
using Moku.Core.Integrations;
using Moku.Core.Motion;
using Moku.Core.Rules;
using Moku.Core.Widgets;
using Moku.Platform;
using Moku.Rendering;
using Moku.Scene;
using SkiaSharp;

namespace Moku;

internal sealed class IslandHost : IDisposable
{
	private const float NearZoneDip = 120f;

	private const float GlassRestMarginDip = 40f;

	private const long GlassWholeHoldMs = 1000L;

	private const double PinSeconds = 10.0;

	private const double DragRestSeconds = 0.25;

	private readonly IslandMetrics _m;

	private double _hoverSince = -1.0;

	private double _leftAt = -1.0;

	private float _lastCursorX = float.NaN;

	private float _lastCursorY = float.NaN;

	private bool _mouseDownInside;

	private Hit _pressHit = Hit.None;

	private float _pressX;

	private float _pressY;

	private bool _hoverSuppressed;

	private bool _buttonWasDown;

	private bool _pressBeganOnIsland;

	private double _dragOverSince = -1.0;

	private bool _windowHidden;

	private double _pinnedUntil = -1.0;

	private bool _cursorVisitedPin;

	private bool _held;

	private bool _strip;

	public volatile Occlusion Occlusion;

	public volatile bool NeedsRedraw = true;

	private int _stageX;

	private int _stageY;

	private int _stageW;

	private int _stageH;

	private AcrylicBackdrop? _backdrop;

	private DesktopBackdrop? _glass;

	private bool _glassFailed;

	private bool _cursorNear;

	private long _glassWholeUntil;

	private bool _stripAtTop;

	private double _stripSeenAt = double.NegativeInfinity;

	private const double StripLeaveSeconds = 5.0;

	private readonly HiddenPointer _hiddenPointer = new HiddenPointer();

	private int _framesFailed;

	private long _nextRebuildAt;

	private bool _glassBlind;

	private long _blindCheckedAt;

	private const long BlindCheckMs = 250L;

	public OverlayWindow Window { get; } = new OverlayWindow
	{
		Title = Moku.Localization.Loc.T("Moku island")
	};

	public GpuCompositionHost Gpu { get; } = new GpuCompositionHost
	{
		PaceToDisplay = true,
		SkipWhenBehind = true
	};

	public bool GameInFront { get; set; }

	public IslandModel Model { get; }

	public IslandRenderer Renderer { get; }

	public ForegroundWatcher Watcher { get; } = new ForegroundWatcher();

	public MONITORINFO Monitor { get; private set; }

	public bool IsPrimary { get; }

	public float Scale { get; private set; } = 1f;

	public float StageWidthDip { get; private set; }

	public float TopGap { get; private set; } = 6f;

	public float MaxStripWidth => StageWidthDip - _m.StagePadding * 2f;

	public bool Hovered { get; private set; }

	public Func<int, bool>? CanSwipeNotice { get; set; }

	public SKPoint PressPoint => new SKPoint(_pressX, _pressY);

	public HoverDelays OpenDelays { get; set; } = HoverDelays.FromMilliseconds(150);

	public bool LiquidGlass => _glass != null;

	/// <summary>The glass has a picture of the desktop to draw (the resource saver waits for it before fading the flat fill out).</summary>
	public bool GlassReady => (object?)_glass?.Latest != null;

	public double RefreshHz { get; private set; } = 60.0;

	public FramePacer Pacer { get; } = new FramePacer();

	// When the person last had the island in front of them (hovered, open, a HUD, the assistant), in loop
	// seconds: App.Attended keeps the display's frame rate for the close that follows.
	public double AttendedAt { get; set; } = double.NegativeInfinity;

	public bool SideWanted { get; private set; }

	public bool OnSide => Renderer.Side != IslandSide.Top;

	public bool WindowHidden => _windowHidden;

	public bool Held => _held;

	public event Action<IslandHost, Hit, float, float>? Clicked;

	public event Action<IslandHost, int>? Scrolled;

	public event Action<IslandHost, int>? ScrolledSideways;

	public event Action<IslandHost, int>? NoticeSwiped;

	public event Action<IslandHost>? RightClicked;

	public event Action<IslandHost, int>? ShelfDragStarted;

	// The file the notice on show is about, if it can be dragged out (see OnMouseMoved).
	public Func<string?>? NoticeFile { get; set; }

	public event Action<IslandHost, string>? NoticeFileDragged;

	public event Action<IslandHost, WidgetTiles>? WidgetDragStarted;

	public event Action<IslandHost, Hit, float, float>? SliderDragged;

	public event Action<IslandHost>? DragCancelled;

	public void SetStripGlass(bool strip)
	{
		_strip = strip;
	}

	public IslandHost(IslandMetrics metrics, MONITORINFO monitor, bool isPrimary)
	{
		_m = metrics;
		Monitor = monitor;
		IsPrimary = isPrimary;
		Model = new IslandModel(metrics);
		Renderer = new IslandRenderer(metrics);
		Window.QuitOnDestroy = isPrimary;
	}

	public void SetLiquidGlass(bool on, double framesPerSecond, bool frozen = false)
	{
		if (on && _glass == null && Window.Handle != 0 && !_glassFailed)
		{
			try
			{
				DesktopBackdrop desktopBackdrop = new DesktopBackdrop(_stageX, _stageY, _stageW, _stageH)
				{
					FollowsLook = true
				};
				desktopBackdrop.FrameReady += delegate
				{
					NeedsRedraw = true;
					Window.Wake();
				};
				_glass = desktopBackdrop;
			}
			catch (Exception ex)
			{
				_glassFailed = true;
				Log.Write("Liquid Glass could not start, the island keeps the plain tint: " + ex.Message);
			}
		}
		else if (!on && _glass != null)
		{
			_glass.Dispose();
			_glass = null;
			Renderer.GlassBackdrop = null;
			NeedsRedraw = true;
		}
		if (_glass != null)
		{
			_glass.FramesPerSecond = framesPerSecond;
			_glass.Paused = frozen || WindowHidden || _strip || (Model.Mode == IslandMode.Hidden && !Model.IsAnimating);
			_glass.SetShown(GlassShown());
		}
	}

	private (int X, int Y, int W, int H)? GlassShown()
	{
		long tickCount = Environment.TickCount64;
		bool flag = !_cursorNear && !Hovered && !Model.IsAnimating && !Renderer.Animating;
		if (flag)
		{
			IslandMode mode = Model.Mode;
			bool flag2 = (((uint)mode <= 1u || mode == IslandMode.Slim) ? true : false);
			flag = flag2;
		}
		if (!flag)
		{
			_glassWholeUntil = tickCount + 1000;
		}
		if (tickCount < _glassWholeUntil)
		{
			return null;
		}
		RECT rECT = ToScreen(Renderer.IslandRect(Model, StageWidthDip));
		int num = (int)MathF.Ceiling(40f * Scale + 3f * GlassLook.Screen.Sigma);
		return GlassPart.Around((Left: rECT.Left, Top: rECT.Top, Right: rECT.Right, Bottom: rECT.Bottom), (X: _stageX, Y: _stageY, W: _stageW, H: _stageH), num, num);
	}

	public void SetAcrylic(bool on)
	{
		if (on == (_backdrop != null) || Window.Handle == 0)
		{
			return;
		}
		if (on)
		{
			_backdrop = AcrylicBackdrop.TryCreate(Window.Handle);
			try
			{
				if (_backdrop != null)
				{
					FollowIsland();
				}
			}
			catch (Exception ex)
			{
				Log.Write("Acrylic could not follow the island, the island keeps the plain tint: " + ex.Message);
				_backdrop?.Dispose();
				_backdrop = null;
			}
		}
		else
		{
			_backdrop.Dispose();
			_backdrop = null;
		}
		NeedsRedraw = true;
	}

	private void FollowIsland()
	{
		(SKRect Rect, float Radius, bool Notch, bool Visible) tuple = Renderer.VisibleOutline(Model, StageWidthDip);
		SKRect item = tuple.Rect;
		float item2 = tuple.Radius;
		bool item3 = tuple.Notch;
		bool item4 = tuple.Visible;
		SKRect rectPx = new SKRect(item.Left * Scale, item.Top * Scale, item.Right * Scale, item.Bottom * Scale);
		_backdrop.Follow(rectPx, item2 * Scale, item3, item4 && !WindowHidden);
	}

	public void Create(Settings settings)
	{
		ComputeStage(settings);
		Window.Create(_stageX, _stageY, _stageW, _stageH);
		Window.HitTest = HitTestClient;
		Window.IsInteractive = delegate(int x, int y)
		{
			bool flag = Hovered && (Model.Mode == IslandMode.Expanded || (Model.Locked && Model.Mode == IslandMode.Hud));
			if (flag)
			{
				IslandHit kind = Renderer.HitTest((float)x / Scale, (float)y / Scale).Kind;
				bool flag2 = (uint)kind <= 1u;
				flag = !flag2;
			}
			return flag;
		};
		Window.MouseButton += OnMouseButton;
		Window.CaptureLost += delegate
		{
			if (IsDragged(_pressHit.Kind))
			{
				DropPress();
			}
		};
		Window.RightClicked += delegate
		{
			this.RightClicked?.Invoke(this);
		};
		Window.MouseWheel += delegate(int delta)
		{
			this.Scrolled?.Invoke(this, delta);
		};
		Window.MouseHWheel += delegate(int delta)
		{
			this.ScrolledSideways?.Invoke(this, delta);
		};
		Window.MouseMoved += OnMouseMoved;
		Gpu.Initialize(Window.Handle, _stageW, _stageH);
		RefreshHz = Win32.RefreshRateFor(Window.Handle);
		Watcher.StateChanged += delegate(Occlusion state)
		{
			Occlusion = state;
			NeedsRedraw = true;
			Window.Wake();
		};
		UpdateWatcherRect();
		Model.SnapToTargets();
	}

	private void ComputeStage(Settings settings)
	{
		Scale = (float)Win32.DpiForMonitor(Monitor) / 96f * (float)Math.Clamp(settings.Size, 70, 150) / 100f;
		if (float.TryParse(Environment.GetEnvironmentVariable("MOKU_SCALE"), NumberStyles.Float, CultureInfo.InvariantCulture, out var result) && result > 0.5f && result < 6f)
		{
			Scale = result;
		}
		float num = Math.Max(1f, settings.OpenScale);
		float num2 = _m.ExpandedWidth * num;
		float val = (float)(Monitor.rcMonitor.Right - Monitor.rcMonitor.Left) / Scale - _m.StagePadding * 2f;
		float num3 = Math.Max(num2, Math.Min(StripRoom(settings), val));
		TopGap = settings.TopGapDip;
		IslandEdge islandEdge = EdgeOf(settings.Position);
		IslandRenderer renderer = Renderer;
		renderer.Side = islandEdge switch
		{
			IslandEdge.Left => IslandSide.Left, 
			IslandEdge.Right => IslandSide.Right, 
			_ => IslandSide.Top, 
		};
		Model.Vertical = islandEdge != IslandEdge.Top;
		if (islandEdge != 0)
		{
			ComputeSideStage(settings, islandEdge, num3 + TopGap, num);
			return;
		}
		StageWidthDip = num3 + _m.StagePadding * 2f;
		int num4 = (int)MathF.Round((num3 - num2) * Scale / 2f);
		float num5 = TopGap + _m.MaxExpandedHeight * num + _m.StagePadding;
		_stageW = (int)MathF.Ceiling(StageWidthDip * Scale);
		_stageH = (int)MathF.Ceiling(num5 * Scale);
		RECT rcMonitor = Monitor.rcMonitor;
		int num6 = (int)(((float)settings.EdgeMargin - _m.StagePadding) * Scale);
		int num7 = (int)(_m.StagePadding * Scale);
		_stageX = settings.Position switch
		{
			IslandPosition.Left => rcMonitor.Left + num6 - num4, 
			IslandPosition.Right => rcMonitor.Right - _stageW - num6 + num4, 
			_ => rcMonitor.Left + (rcMonitor.Width - _stageW) / 2, 
		};
		_stageX = Math.Clamp(_stageX, rcMonitor.Left - num7, Math.Max(rcMonitor.Left, rcMonitor.Right - _stageW + num7));
		// The island hangs from the top of the work area: under a Windows taskbar (or any app bar) docked at
		// the top, rather than over it. With the taskbar at the bottom or a side, that is the screen's top edge.
		_stageY = Math.Max(rcMonitor.Top, Monitor.rcWork.Top);
	}

	private IslandEdge EdgeOf(IslandPosition position)
	{
		IslandEdge islandEdge = NaturalEdge(position);
		SideWanted = islandEdge != IslandEdge.Top;
		if (!_stripAtTop)
		{
			return islandEdge;
		}
		return IslandEdge.Top;
	}

	private IslandEdge NaturalEdge(IslandPosition position)
	{
		IslandEdge islandEdge = position switch
		{
			IslandPosition.LeftEdge => IslandEdge.Left, 
			IslandPosition.RightEdge => IslandEdge.Right, 
			_ => IslandEdge.Top, 
		};
		if (islandEdge == IslandEdge.Top)
		{
			return islandEdge;
		}
		return SidePlacement.Effective(islandEdge, Box(Monitor.rcMonitor), Win32.GetMonitors().ConvertAll((MONITORINFO m) => Box(m.rcMonitor)));
		static PixelRect Box(RECT r)
		{
			return new PixelRect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
		}
	}

	public void SetStripAtTop(bool strip, Settings settings, double now)
	{
		if (strip)
		{
			_stripSeenAt = now;
		}
		bool flag = strip || (_stripAtTop && now - _stripSeenAt < 5.0);
		if (_stripAtTop != flag)
		{
			_stripAtTop = flag;
			if (SideWanted)
			{
				Retarget(Monitor, settings);
			}
		}
	}

	private void ComputeSideStage(Settings settings, IslandEdge edge, float content, float open)
	{
		StageWidthDip = content + _m.StagePadding * 2f;
		float num = _m.MaxExpandedHeight * open + _m.StagePadding * 2f;
		_stageW = (int)MathF.Ceiling(StageWidthDip * Scale);
		_stageH = (int)MathF.Ceiling(num * Scale);
		RECT rcWork = Monitor.rcWork;
		(int X, int Y, int CentreY) tuple = SidePlacement.Place(edge, new PixelRect(rcWork.Left, rcWork.Top, rcWork.Right - rcWork.Left, rcWork.Bottom - rcWork.Top), _stageW, _stageH, (int)(_m.StagePadding * Scale), settings.SidePositionPercent);
		int item = tuple.X;
		int item2 = tuple.Y;
		int item3 = tuple.CentreY;
		int stageX = item;
		int stageY = item2;
		_stageX = stageX;
		_stageY = stageY;
		Renderer.SideCentreY = (float)item3 / Scale;
		Renderer.StageHeightDip = num;
	}

	public static float StripRoom(Settings settings)
	{
		if (!settings.GamerOverlay)
		{
			return 0f;
		}
		return OverlayLayout.WidestWidth(settings.OverlayItems, settings.OverlayBars);
	}

	public static IslandSide SideOf(IslandPosition position)
	{
		return position switch
		{
			IslandPosition.LeftEdge => IslandSide.Left, 
			IslandPosition.RightEdge => IslandSide.Right, 
			_ => IslandSide.Top, 
		};
	}

	private SKRect FootprintDip()
	{
		if (!OnSide)
		{
			return Renderer.RestingRect(_m.CompactWidth, _m.CompactHeight, TopGap, StageWidthDip);
		}
		return Renderer.RestingRect(_m.SideCompactWidth, _m.SideCompactHeight, TopGap, StageWidthDip);
	}

	private RECT ToScreen(SKRect dip)
	{
		RECT result = default(RECT);
		result.Left = _stageX + (int)MathF.Round(dip.Left * Scale);
		result.Top = _stageY + (int)MathF.Round(dip.Top * Scale);
		result.Right = _stageX + (int)MathF.Round(dip.Right * Scale);
		result.Bottom = _stageY + (int)MathF.Round(dip.Bottom * Scale);
		return result;
	}

	private (float Across, float Down) EdgeFrame(float x, float y)
	{
		return Renderer.Side switch
		{
			IslandSide.Left => (Across: y, Down: x - _m.StagePadding), 
			IslandSide.Right => (Across: y, Down: StageWidthDip - _m.StagePadding - x), 
			_ => (Across: x, Down: y), 
		};
	}

	private StageRect EdgeFrame(SKRect r)
	{
		var (x, x2) = EdgeFrame(r.Left, r.Top);
		var (y, y2) = EdgeFrame(r.Right, r.Bottom);
		return new StageRect(MathF.Min(x, y), MathF.Min(x2, y2), MathF.Max(x, y), MathF.Max(x2, y2));
	}

	public void Retarget(MONITORINFO monitor, Settings settings)
	{
		Monitor = monitor;
		ComputeStage(settings);
		Window.SetBounds(_stageX, _stageY, _stageW, _stageH);
		try
		{
			Gpu.Resize(_stageW, _stageH);
		}
		catch (Exception ex)
		{
			Log.Write("Island resize: " + ex.Message);
		}
		RefreshHz = Win32.RefreshRateFor(Window.Handle);
		_glass?.SetRegion(_stageX, _stageY, _stageW, _stageH);
		Model.SnapToTargets();
		UpdateWatcherRect();
		NeedsRedraw = true;
	}

	private void UpdateWatcherRect()
	{
		Watcher.SetIslandRect(IslandScreenRect(), Window.Handle);
	}

	public RECT IslandScreenRect()
	{
		return ToScreen(FootprintDip());
	}

	public RECT VisibleIslandScreenRect()
	{
		return ToScreen(Renderer.IslandRect(Model, StageWidthDip));
	}

	public void SetWindowHidden(bool hide)
	{
		if (hide != _windowHidden)
		{
			_windowHidden = hide;
			Window.Show(!hide);
			if (!hide)
			{
				Window.RestoreTopmost();
				NeedsRedraw = true;
			}
		}
	}

	public bool HitTestClient(int xPx, int yPx)
	{
		float num = (float)xPx / Scale;
		float num2 = (float)yPx / Scale;
		if (Model.Mode == IslandMode.Expanded)
		{
			if (Model.Panel != 0)
			{
				return Renderer.IslandRect(Model, StageWidthDip).Contains(num, num2);
			}
			IslandHit kind = Renderer.HitTest(num, num2).Kind;
			bool flag = (uint)kind <= 1u;
			return !flag;
		}
		// The sensor pixel sits just outside the pill and is part of it for hover and clicks.
		if (Renderer.IslandRect(Model, StageWidthDip).Contains(num, num2))
		{
			return true;
		}
		return Renderer.HitTest(num, num2).Kind == IslandHit.PrivacyDot;
	}

	private bool _overPixel;

	public SKPoint? CardPointer()
	{
		if ((!_overPixel && (!Hovered || Model.Mode != IslandMode.Expanded)) || !Win32.GetCursorPos(out var lpPoint))
		{
			return null;
		}
		return new SKPoint((float)(lpPoint.X - _stageX) / Scale, (float)(lpPoint.Y - _stageY) / Scale);
	}

	public Hit HitUnderCursor()
	{
		if (!HitTestClient(Window.CursorClient.X, Window.CursorClient.Y))
		{
			return Hit.None;
		}
		return Renderer.HitTest((float)Window.CursorClient.X / Scale, (float)Window.CursorClient.Y / Scale);
	}

	private void OnMouseButton(bool down)
	{
		float num = (float)Window.CursorClient.X / Scale;
		float num2 = (float)Window.CursorClient.Y / Scale;
		if (down)
		{
			_mouseDownInside = HitTestClient(Window.CursorClient.X, Window.CursorClient.Y);
			_pressHit = (_mouseDownInside ? Renderer.HitTest(num, num2) : Hit.None);
			Renderer.PressedHit = _pressHit;
			_pressX = num;
			_pressY = num2;
			if (IsDragged(_pressHit.Kind))
			{
				Window.CaptureMouse();
			}
			NeedsRedraw = true;
			return;
		}
		Renderer.PressedHit = Hit.None;
		Hit pressHit = _pressHit;
		_pressHit = Hit.None;
		if (IsDragged(pressHit.Kind))
		{
			OverlayWindow.ReleaseMouse();
		}
		if (_mouseDownInside)
		{
			_mouseDownInside = false;
			this.Clicked?.Invoke(this, IsDragged(pressHit.Kind) ? pressHit : Renderer.HitTest(num, num2), num, num2);
			NeedsRedraw = true;
		}
	}

	private static bool IsDragged(IslandHit kind)
	{
		switch (kind)
		{
		case IslandHit.Progress:
		case IslandHit.BrightnessSlider:
		case IslandHit.VolumeSlider:
		case IslandHit.MusicVolume:
		case IslandHit.NoticeScrollbar:
		case IslandHit.MixerVolume:
		case IslandHit.MixerScrollbar:
			return true;
		default:
			return false;
		}
	}

	internal void DropPress()
	{
		if (_mouseDownInside || _pressHit.Kind != IslandHit.None)
		{
			_mouseDownInside = false;
			_pressHit = Hit.None;
			Renderer.PressedHit = Hit.None;
			NeedsRedraw = true;
			this.DragCancelled?.Invoke(this);
		}
	}

	private void OnMouseMoved()
	{
		if (!_mouseDownInside)
		{
			return;
		}
		if (!Window.ButtonHeld)
		{
			DropPress();
			return;
		}
		float num = (float)Window.CursorClient.X / Scale;
		float num2 = (float)Window.CursorClient.Y / Scale;
		if (_pressHit.Kind == IslandHit.Progress)
		{
			NeedsRedraw = true;
			return;
		}
		// A notice about a saved file (a screenshot) can be dragged out by its thumbnail or anywhere on
		// it, like macOS's floating thumbnail: into a chat, a folder or a browser. The wheel still flips
		// between notices.
		if ((_pressHit.Kind == IslandHit.Notification || _pressHit.Kind == IslandHit.NoticeIcon) && NoticeFile?.Invoke() is string file)
		{
			if (!(MathF.Abs(num - _pressX) < 8f) || !(MathF.Abs(num2 - _pressY) < 8f))
			{
				_mouseDownInside = false;
				_pressHit = Hit.None;
				Renderer.PressedHit = Hit.None;
				this.NoticeFileDragged?.Invoke(this, file);
			}
			return;
		}
		if (_pressHit.Kind == IslandHit.Notification)
		{
			int num3 = NoticeFlip.Swipe(num2 - _pressY);
			if (num3 != 0)
			{
				Func<int, bool>? canSwipeNotice = CanSwipeNotice;
				if (canSwipeNotice != null && canSwipeNotice(num3))
				{
					_mouseDownInside = false;
					_pressHit = Hit.None;
					Renderer.PressedHit = Hit.None;
					this.NoticeSwiped?.Invoke(this, num3);
				}
			}
			return;
		}
		IslandHit kind = _pressHit.Kind;
		if (IsDragged(kind) && kind != IslandHit.Progress)
		{
			this.SliderDragged?.Invoke(this, _pressHit, num, num2);
			NeedsRedraw = true;
			return;
		}
		kind = _pressHit.Kind;
		bool flag = ((kind == IslandHit.WidgetSettings || kind == IslandHit.PhotoOpen) ? true : false);
		if (flag && _pressHit.Index > 0)
		{
			if (!(MathF.Abs(num - _pressX) < 8f) || !(MathF.Abs(num2 - _pressY) < 8f))
			{
				WidgetTiles index = (WidgetTiles)_pressHit.Index;
				_mouseDownInside = false;
				_pressHit = Hit.None;
				Renderer.PressedHit = Hit.None;
				this.WidgetDragStarted?.Invoke(this, index);
			}
		}
		else if (_pressHit.Kind == IslandHit.ShelfItem && (!(MathF.Abs(num - _pressX) < 4f) || !(MathF.Abs(num2 - _pressY) < 4f)))
		{
			int index2 = _pressHit.Index;
			_mouseDownInside = false;
			_pressHit = Hit.None;
			this.ShelfDragStarted?.Invoke(this, index2);
		}
	}

	private bool HiddenCursorPoints()
	{
		int num = (GameInFront ? Watcher.ForegroundPid : 0);
		if (num == 0 || !Win32.GetClipCursor(out var lpRect))
		{
			return false;
		}
		RECT rcMonitor = Monitor.rcMonitor;
		return _hiddenPointer.IsPersons(num, HiddenPointer.Confined(lpRect.Width, lpRect.Height, rcMonitor.Width, rcMonitor.Height));
	}

	public bool PollCursor(double t, out bool near)
	{
		near = false;
		if (!Win32.GetCursorPos(out var lpPoint))
		{
			return false;
		}
		float num = (float)(lpPoint.X - _stageX) / Scale;
		float num2 = (float)(lpPoint.Y - _stageY) / Scale;
		(float Across, float Down) tuple = EdgeFrame(num, num2);
		float item = tuple.Across;
		float item2 = tuple.Down;
		StageRect island = EdgeFrame(Renderer.IslandRect(Model, StageWidthDip));
		StageRect stageRect = EdgeFrame(FootprintDip());
		float num3 = (stageRect.Left + stageRect.Right) / 2f;
		float num4 = (stageRect.Right - stageRect.Left) / 2f;
		bool flag = Model.Mode == IslandMode.Slim;
		bool flag2 = Model.Mode == IslandMode.Hidden;
		StageRect? edgeStrip = null;
		if (Model.HiddenUntilHover && (flag2 || Hovered))
		{
			edgeStrip = new StageRect(num3 - num4, 0f, num3 + num4, _m.HiddenHoverHeight);
		}
		HoverZone hoverZone = new HoverZone(island, Hovered, _m.HoverSlack, flag ? new float?(_m.SlimHoverHeight) : ((float?)null), edgeStrip);
		bool flag3 = hoverZone.Contains(item, item2);
		// Resting on the sensor pixel names who uses what; it does not open the card.
		_overPixel = !Hovered && Model.Mode != IslandMode.Expanded && Renderer.HitTest(num, num2).Kind == IslandHit.PrivacyDot;
		if (_overPixel)
		{
			flag3 = false;
		}
		near = item2 < island.Bottom + 120f && item > island.Left - 120f && item < island.Right + 120f;
		_cursorNear = near;
		bool flag4 = Win32.CursorShowing();
		if (!flag4 && !HiddenCursorPoints() && (Model.OverlayActive || !Hovered))
		{
			flag3 = false;
		}
		bool flag5 = (Win32.GetAsyncKeyState(1) & 0x8000) != 0;
		if (flag5 && !_buttonWasDown && Hovered && Model.Mode == IslandMode.Expanded && !HitTestClient(lpPoint.X - _stageX, lpPoint.Y - _stageY))
		{
			SetHovered(hovered: false);
			_hoverSuppressed = true;
		}
		bool flag6 = MathF.Abs(item - num3) <= num4 && item2 >= 0f && item2 <= stageRect.Bottom;
		if (flag5 && !_buttonWasDown)
		{
			_pressBeganOnIsland = flag6;
		}
		_buttonWasDown = flag5;
		int num5;
		if (flag5 && !_pressBeganOnIsland && flag4 && !Model.OverlayActive && !Hovered && !_hoverSuppressed && !_mouseDownInside && Model.Mode != IslandMode.Overlay && flag6)
		{
			num5 = ((!OnSide) ? 1 : 0);
			if (num5 != 0)
			{
				if (_dragOverSince < 0.0)
				{
					_dragOverSince = t;
				}
				goto IL_02f6;
			}
		}
		else
		{
			num5 = 0;
		}
		_dragOverSince = -1.0;
		goto IL_02f6;
		IL_02f6:
		if (num5 != 0 && t - _dragOverSince >= 0.25)
		{
			SetHovered(hovered: true);
		}
		if (flag5 && Hovered && flag6 && flag4)
		{
			flag3 = true;
		}
		bool flag7 = !float.IsNaN(_lastCursorX) && MathF.Max(MathF.Abs(num - _lastCursorX), MathF.Abs(num2 - _lastCursorY)) > _m.OverlayRestSlackDip;
		_lastCursorX = num;
		_lastCursorY = num2;
		if (flag3 && flag7 && !Hovered && Model.OverlayActive)
		{
			_hoverSince = t;
		}
		if (flag3 && flag5 && _pressBeganOnIsland && !Hovered)
		{
			_hoverSince = t;
		}
		if (flag3)
		{
			_leftAt = -1.0;
			if (_hoverSince < 0.0)
			{
				_hoverSince = t;
			}
			double num6 = (Model.OverlayActive ? OpenDelays.Overlay : (flag2 ? OpenDelays.Hidden : (flag ? OpenDelays.Slim : OpenDelays.Normal)));
			if (!Hovered && !_hoverSuppressed && t - _hoverSince >= num6)
			{
				SetHovered(hovered: true);
			}
		}
		else
		{
			_hoverSince = -1.0;
			_hoverSuppressed = false;
			bool flag8 = Hovered && (_held || (t < _pinnedUntil && !_cursorVisitedPin));
			if (Hovered && !flag8)
			{
				if (_leftAt < 0.0)
				{
					_leftAt = t;
				}
				if (HoverDelays.CloseDue(_leftAt, t, Model.OverlayActive || !flag4))
				{
					SetHovered(hovered: false);
					_pinnedUntil = -1.0;
				}
			}
			else
			{
				_leftAt = -1.0;
			}
		}
		if (flag3 && Hovered)
		{
			_cursorVisitedPin = true;
		}
		return flag3;
	}

	public void SetHovered(bool hovered)
	{
		Hovered = hovered;
		_leftAt = -1.0;
		Model.SetHovered(hovered);
		Window.SetClickThrough(!hovered);
		NeedsRedraw = true;
	}

	public void SetCaptureExcluded(bool excluded)
	{
		Win32.SetWindowDisplayAffinity(Window.Handle, excluded ? 17u : 0u);
	}

	public void CloseCard()
	{
		_held = false;
		_pinnedUntil = -1.0;
		SetHovered(hovered: false);
		_hoverSuppressed = true;
	}

	public void HoldOpen(bool open)
	{
		_held = open;
		_hoverSuppressed = false;
		_pinnedUntil = -1.0;
		_cursorVisitedPin = false;
		SetHovered(open);
	}

	public void Release()
	{
		_held = false;
		_cursorVisitedPin = false;
	}

	public void ForceOpen(bool open, double now)
	{
		_held = false;
		_hoverSuppressed = false;
		_pinnedUntil = (open ? (now + 10.0) : (-1.0));
		_cursorVisitedPin = false;
		SetHovered(open);
	}

	public void Render(Action<SKCanvas> draw)
	{
		NeedsRedraw = false;
		using GlassLease glassLease = _glass?.Lease() ?? default(GlassLease);
		if (_glass != null)
		{
			long tickCount = Environment.TickCount64;
			if (tickCount - _blindCheckedAt >= 250)
			{
				_blindCheckedAt = tickCount;
				_glassBlind = Window.HiddenFromCaptureBelow(VisibleIslandScreenRect());
			}
			Renderer.GlassBackdrop = (_glassBlind ? null : glassLease.Picture);
			Renderer.StageOnScreen = new SKPointI(_stageX, _stageY);
		}
		Renderer.NoteSurface(Model);
		Gpu.ClearTypeText = Renderer.SolidUnderText;
		try
		{
			Gpu.RenderFrame(draw);
			_framesFailed = 0;
			if (Gpu.LastFrameSkipped)
			{
				NeedsRedraw = true;
			}
			else if (_backdrop != null)
			{
				FollowIsland();
			}
		}
		catch (Exception ex)
		{
			NeedsRedraw = true;
			if (!Gpu.DeviceLost)
			{
				if (++_framesFailed > 120)
				{
					throw;
				}
				if (_framesFailed == 1)
				{
					Log.Write("Frame failed, recovering: " + ex.Message);
				}
			}
			else
			{
				RebuildDevice();
			}
		}
		finally
		{
			Renderer.GlassBackdrop = null;
		}
	}

	public GlassLease LeaseGlass()
	{
		return _glass?.Lease() ?? default(GlassLease);
	}

	private void RebuildDevice()
	{
		long tickCount = Environment.TickCount64;
		if (tickCount < _nextRebuildAt)
		{
			return;
		}
		_nextRebuildAt = tickCount + 1000;
		try
		{
			Gpu.Recreate();
		}
		catch (Exception ex)
		{
			Log.Write("The graphics device is still away: " + ex.Message);
		}
	}

	public void Dispose()
	{
		_backdrop?.Dispose();
		_backdrop = null;
		_glass?.Dispose();
		_glass = null;
		Watcher.Dispose();
		Renderer.Dispose();
		Gpu.Dispose();
		Window.Dispose();
	}
}
