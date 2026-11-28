using System;
using Moku.Core.Motion;
using Moku.Core.Taskbar;
using Moku.Platform;
using SkiaSharp;

namespace Moku.Taskbar;

/// <summary>
/// The tray overflow flyout: a small rounded panel just above the bar's chevron or "•••" (or just below the top
/// capsule's), with the hidden tray icons in a grid and, for the dock styles and Minimal, the quick settings and the
/// clock under a hairline. Clicks on an icon reach its program exactly as on the bar. It closes on a click elsewhere,
/// Esc, the focus moving to another window, or once an icon has been used; it opens and closes with a short
/// scale-and-fade from its button (the fade alone with Reduce Motion). An icon dragged out of it onto the bar (or the
/// capsule) is shown there again: the window reaches over to the bar so the icon can be drawn on its way.
/// </summary>
internal sealed class TrayFlyout : IDisposable
{
	private const float DragStartDip = 8f;

	private const float ShadowRoom = 28f;

	private const float LabelRoom = 44f;

	private const float DragReach = 160f;

	private const double LabelDelaySeconds = 0.45;

	private const int VkLButton = 1;

	private const int VkRButton = 2;

	private const int VkMButton = 4;

	private const int VkEscape = 27;

	private readonly SkiaPopup _popup = new SkiaPopup("Tray flyout", Moku.Localization.Loc.T("Moku hidden icons"));

	private MONITORINFO _monitor;

	private float _scale = 1f;

	private SKRectI _anchor;

	private FlyoutSide _side;

	private TrayFlyoutContent? _content;

	private TrayFlyoutLayout _layout = TrayFlyoutLayout.Build(0, status: false);

	// The panel and the point it grows from, in dip from the stage's top-left corner.
	private SKRect _panel;

	private SKPoint _origin;

	private bool _open;

	private long _openedAt;

	private long _closedAt;

	private float _closedFrom;

	private bool _reduceMotion;

	private FlyoutHit _hover = FlyoutHit.None;

	private FlyoutHit _pressed = FlyoutHit.None;

	private double _hoverSince = double.MaxValue;

	private bool _labelShown;

	private double _now;

	private bool _pressDeferred;

	private bool _dragging;

	private float _pressX;

	private float _pressY;

	private float _dragX;

	private float _dragY;

	private bool _buttonsWereDown = true;

	private bool _escWasDown = true;

	private nint _front;

	private double _diagnosedAt;

	public TrayExtrasRenderer Renderer { get; } = new TrayExtrasRenderer();

	public bool IsOpen => _open;

	public bool NeedsRedraw { get; set; }

	public nint Handle => _popup.Window.Handle;

	public int SyncInterval
	{
		get => _popup.SyncInterval;
		set => _popup.SyncInterval = value;
	}

	public bool LastFrameSkipped => _popup.LastFrameSkipped;

	// Where letting go of a dragged icon puts it back out: the bar, or the top capsule. Empty when it cannot go anywhere.
	public SKRectI DropTarget { get; set; }

	public bool Animating
	{
		get
		{
			if (!_popup.Shown)
			{
				return false;
			}
			long now = Environment.TickCount64;
			if (_open)
			{
				return (float)(now - _openedAt) < FlyoutMotion.OpenMs + 16f;
			}
			return true;
		}
	}

	public SKRectI PanelOnScreen => new SKRectI(_popup.X + (int)MathF.Round(_panel.Left * _scale), _popup.Y + (int)MathF.Round(_panel.Top * _scale), _popup.X + (int)MathF.Round(_panel.Right * _scale), _popup.Y + (int)MathF.Round(_panel.Bottom * _scale));

	// A tray icon was pressed or let go (its place in the scene's tray, the button, down or up, its cell on screen).
	public event Action<int, TaskbarButton, bool, SKRectI>? IconPressed;

	// The quick settings or the clock row was clicked.
	public event Action<FlyoutPart>? StatusPressed;

	// A tray icon was dragged out and let go over the drop target.
	public event Action<int>? IconDropped;

	// A click elsewhere, Esc or the focus moving away: the flyout should close.
	public event Action? Dismissed;

	// Whether a tray icon (its place in the scene's tray) can be dragged out.
	public Func<int, bool>? CanDrag { get; set; }

	// What the label over a part says.
	public Func<TrayFlyoutContent, FlyoutHit, string?>? LabelFor { get; set; }

	public void Open(MONITORINFO monitor, float scale, SKRectI anchor, FlyoutSide side, TrayFlyoutContent content, bool reduceMotion)
	{
		bool wasCreated = _popup.Created;
		_monitor = monitor;
		_scale = scale;
		_anchor = anchor;
		_side = side;
		_reduceMotion = reduceMotion;
		_open = true;
		_openedAt = Environment.TickCount64;
		_hover = FlyoutHit.None;
		_pressed = FlyoutHit.None;
		_dragging = false;
		_pressDeferred = false;
		_labelShown = false;
		_hoverSince = double.MaxValue;
		// A button or Esc still held from the click that opened it does not count against it.
		_buttonsWereDown = true;
		_escWasDown = true;
		_front = 0;
		_content = content;
		_layout = Renderer.FlyoutLayout(content);
		Relayout();
		if (!wasCreated)
		{
			_popup.Window.HitTest = (int x, int y) => _open && _panel.Contains((float)x / _scale, (float)y / _scale);
			_popup.Window.MouseMoved += OnMouseMoved;
			_popup.Window.MouseLeft += OnMouseLeft;
			_popup.Window.MouseButton += OnLeftButton;
			_popup.Window.RightClicked += OnRightButton;
			_popup.Window.CaptureLost += OnCaptureLost;
		}
		_popup.Show(on: true);
		_popup.Window.RestoreTopmost();
		NeedsRedraw = true;
		SKRectI panel = PanelOnScreen;
		Log.Write($"Taskbar: tray flyout opens at {panel.Left},{panel.Top} {panel.Width}x{panel.Height} px ({content.Items.Count} icons{(content.Status ? ", quick settings and clock" : "")})");
	}

	// New content while open: the icons may have changed, so the panel is measured again.
	public void Update(TrayFlyoutContent content)
	{
		if (!_open)
		{
			return;
		}
		_content = content;
		TrayFlyoutLayout layout = Renderer.FlyoutLayout(content);
		if (layout.Width != _layout.Width || layout.Height != _layout.Height || layout.Cells.Count != _layout.Cells.Count)
		{
			_layout = layout;
			if (_pressed.Part == FlyoutPart.Icon && _pressed.Index >= layout.Cells.Count)
			{
				CancelPress();
			}
			Relayout();
		}
		else
		{
			_layout = layout;
		}
		NeedsRedraw = true;
	}

	public void MoveAnchor(SKRectI anchor)
	{
		if (_open && anchor != _anchor)
		{
			_anchor = anchor;
			Relayout();
			NeedsRedraw = true;
		}
	}

	public void Close(bool animate = true)
	{
		if (!_open)
		{
			return;
		}
		_closedFrom = Progress();
		_open = false;
		_closedAt = Environment.TickCount64;
		if (_pressed.Part != FlyoutPart.None)
		{
			_pressed = FlyoutHit.None;
			_dragging = false;
			OverlayWindow.ReleaseMouse();
		}
		_hover = FlyoutHit.None;
		_labelShown = false;
		_popup.Window.SetClickThrough(value: true);
		if (!animate)
		{
			_closedFrom = 0f;
			Render();
		}
		NeedsRedraw = true;
	}

	// The stage: the panel with room for its shadow and, on the side away from the button, its label; toward the button
	// it runs to the screen's edge, over the bar (or the capsule), so an icon dragged out can be drawn on its way.
	private void Relayout()
	{
		RECT mon = _monitor.rcMonitor;
		float s = _scale;
		StageRect screen = new StageRect(mon.Left, mon.Top, mon.Right, mon.Bottom);
		StageRect anchor = new StageRect(_anchor.Left, _anchor.Top, _anchor.Right, _anchor.Bottom);
		StageRect placed = TrayFlyoutLayout.Place(anchor, MathF.Round(_layout.Width * s), MathF.Round(_layout.Height * s), screen, _side, MathF.Round(TrayFlyoutLayout.AnchorGap * s), MathF.Round(TrayFlyoutLayout.ScreenMargin * s));
		int pl = (int)MathF.Round(placed.Left);
		int pt = (int)MathF.Round(placed.Top);
		int pr = (int)MathF.Round(placed.Right);
		int pb = (int)MathF.Round(placed.Bottom);
		int room = (int)MathF.Ceiling(ShadowRoom * s);
		int reach = (int)MathF.Ceiling(DragReach * s);
		int label = (int)MathF.Ceiling(LabelRoom * s);
		int left = Math.Max(mon.Left, pl - Math.Max(room, reach));
		int right = Math.Min(mon.Right, pr + Math.Max(room, reach));
		int top;
		int bottom;
		if (_side == FlyoutSide.Above)
		{
			top = Math.Max(mon.Top, pt - room - label);
			bottom = mon.Bottom;
		}
		else
		{
			top = mon.Top;
			bottom = Math.Min(mon.Bottom, pb + room + label);
		}
		_popup.Place(left, top, right - left, bottom - top);
		_panel = new SKRect((float)(pl - left) / s, (float)(pt - top) / s, (float)(pr - left) / s, (float)(pb - top) / s);
		float ox = Math.Clamp(((float)(_anchor.Left + _anchor.Right) / 2f - (float)left) / s, _panel.Left + TrayFlyoutLayout.Radius, _panel.Right - TrayFlyoutLayout.Radius);
		_origin = new SKPoint(ox, (_side == FlyoutSide.Above) ? _panel.Bottom : _panel.Top);
	}

	private float Progress()
	{
		long now = Environment.TickCount64;
		if (_open)
		{
			return FlyoutMotion.Opening(now - _openedAt);
		}
		return FlyoutMotion.Closing(_closedFrom, now - _closedAt);
	}

	// Once a loop pass: the pointer (hover, labels, whether clicks pass through) and what closes the flyout.
	public bool Poll(double now)
	{
		if (!_open)
		{
			return false;
		}
		_now = now;
		Win32.GetCursorPos(out POINT cursor);
		float x = (float)(cursor.X - _popup.X) / _scale;
		float y = (float)(cursor.Y - _popup.Y) / _scale;
		bool inPanel = _panel.Contains(x, y);
		_popup.Window.SetClickThrough(!inPanel && _pressed.Part == FlyoutPart.None);
		if (_pressed.Part == FlyoutPart.None)
		{
			SetHover(inPanel ? HitAt(x, y) : FlyoutHit.None);
		}
		if (_hover.Part != FlyoutPart.None && !_labelShown && now - _hoverSince >= LabelDelaySeconds)
		{
			_labelShown = true;
			NeedsRedraw = true;
		}
		bool down = Held(VkLButton) || Held(VkRButton) || Held(VkMButton);
		bool outside = !inPanel && !_anchor.Contains(cursor.X, cursor.Y);
		if (WindowSwitch.Diagnose && now - _diagnosedAt >= 0.5)
		{
			_diagnosedAt = now;
			Log.Write($"Taskbar: tray flyout poll: cursor {cursor.X},{cursor.Y} in panel {inPanel}, hover {_hover.Part}{_hover.Index}, button {down}, front 0x{Win32.GetForegroundWindow():X}/0x{_front:X}");
		}
		bool clickedAway = down && !_buttonsWereDown && outside && _pressed.Part == FlyoutPart.None;
		_buttonsWereDown = down;
		bool esc = Held(VkEscape);
		bool escPressed = esc && !_escWasDown;
		_escWasDown = esc;
		if (clickedAway || escPressed || FocusMovedAway())
		{
			Log.Write("Taskbar: tray flyout closes (" + (clickedAway ? "click elsewhere" : (escPressed ? "Esc" : "focus moved")) + ")");
			Dismissed?.Invoke();
			return false;
		}
		return true;
	}

	private static bool Held(int key)
	{
		return (Win32.GetAsyncKeyState(key) & 0x8000) != 0;
	}

	// The window in front when the flyout opened (once focus has gone back from the bar to it); another one in front
	// means the user went elsewhere. Moku's own windows do not count.
	private bool FocusMovedAway()
	{
		nint front = Win32.GetForegroundWindow();
		if (front == 0)
		{
			return false;
		}
		Win32.GetWindowThreadProcessId(front, out uint pid);
		if (pid == (uint)Environment.ProcessId)
		{
			return false;
		}
		if (_front == 0)
		{
			_front = front;
			return false;
		}
		return front != _front;
	}

	private FlyoutHit HitAt(float x, float y)
	{
		if (!_panel.Contains(x, y))
		{
			return FlyoutHit.None;
		}
		return _layout.Hit(x - _panel.Left, y - _panel.Top);
	}

	private void SetHover(FlyoutHit hit)
	{
		if (hit != _hover)
		{
			_hover = hit;
			_hoverSince = _now;
			_labelShown = false;
			NeedsRedraw = true;
		}
	}

	private (float X, float Y) CursorDip()
	{
		Win32.GetCursorPos(out POINT cursor);
		return ((float)(cursor.X - _popup.X) / _scale, (float)(cursor.Y - _popup.Y) / _scale);
	}

	private void OnMouseMoved()
	{
		if (!_open)
		{
			return;
		}
		var (x, y) = CursorDip();
		if (_pressed.Part == FlyoutPart.Icon && TrackDrag(x, y))
		{
			return;
		}
		if (_pressed.Part == FlyoutPart.None)
		{
			SetHover(HitAt(x, y));
		}
	}

	private void OnMouseLeft()
	{
		if (_pressed.Part == FlyoutPart.None)
		{
			SetHover(FlyoutHit.None);
		}
	}

	private void OnCaptureLost()
	{
		if (_pressed.Part != FlyoutPart.None)
		{
			CancelPress();
		}
	}

	private void CancelPress()
	{
		_pressed = FlyoutHit.None;
		_dragging = false;
		_pressDeferred = false;
		NeedsRedraw = true;
	}

	private int TrayAt(int cell)
	{
		TrayFlyoutContent? content = _content;
		if ((object?)content == null || cell < 0 || cell >= content.Items.Count)
		{
			return -1;
		}
		return content.Items[cell];
	}

	private bool Draggable(int cell)
	{
		int tray = TrayAt(cell);
		if (tray >= 0 && DropTarget.Width > 0)
		{
			return CanDrag?.Invoke(tray) ?? false;
		}
		return false;
	}

	private bool TrackDrag(float x, float y)
	{
		if (!_dragging)
		{
			float dx = x - _pressX;
			float dy = y - _pressY;
			if (dx * dx + dy * dy < DragStartDip * DragStartDip || !Draggable(_pressed.Index))
			{
				return false;
			}
			_dragging = true;
			_pressDeferred = false;
			_labelShown = false;
		}
		_dragX = x;
		_dragY = y;
		NeedsRedraw = true;
		return true;
	}

	private bool OverDropTarget()
	{
		Win32.GetCursorPos(out POINT cursor);
		SKRectI target = DropTarget;
		return target.Width > 0 && target.Contains(cursor.X, cursor.Y);
	}

	private void OnLeftButton(bool down)
	{
		if (!_open)
		{
			return;
		}
		var (x, y) = CursorDip();
		if (down)
		{
			FlyoutHit hit = HitAt(x, y);
			if (hit.Part == FlyoutPart.None)
			{
				return;
			}
			_pressed = hit;
			_pressX = x;
			_pressY = y;
			_dragging = false;
			_popup.Window.CaptureMouse();
			// An icon that could be dragged hears of its press only once letting go proves it a click, as on the bar.
			_pressDeferred = hit.Part == FlyoutPart.Icon && Draggable(hit.Index);
			if (hit.Part == FlyoutPart.Icon && !_pressDeferred)
			{
				RaiseIcon(hit.Index, TaskbarButton.Left, down: true);
			}
			NeedsRedraw = true;
			return;
		}
		FlyoutHit pressed = _pressed;
		bool dragging = _dragging;
		bool deferred = _pressDeferred;
		_pressed = FlyoutHit.None;
		_dragging = false;
		_pressDeferred = false;
		OverlayWindow.ReleaseMouse();
		NeedsRedraw = true;
		if (pressed.Part == FlyoutPart.None)
		{
			return;
		}
		if (dragging)
		{
			int tray = TrayAt(pressed.Index);
			if (tray >= 0 && OverDropTarget())
			{
				IconDropped?.Invoke(tray);
			}
			return;
		}
		if (HitAt(x, y) != pressed)
		{
			return;
		}
		if (pressed.Part == FlyoutPart.Icon)
		{
			if (deferred)
			{
				RaiseIcon(pressed.Index, TaskbarButton.Left, down: true);
			}
			RaiseIcon(pressed.Index, TaskbarButton.Left, down: false);
		}
		else
		{
			StatusPressed?.Invoke(pressed.Part);
		}
	}

	private void OnRightButton()
	{
		if (!_open || _pressed.Part != FlyoutPart.None)
		{
			return;
		}
		var (x, y) = CursorDip();
		FlyoutHit hit = HitAt(x, y);
		if (hit.Part == FlyoutPart.Icon)
		{
			RaiseIcon(hit.Index, TaskbarButton.Right, down: true);
			RaiseIcon(hit.Index, TaskbarButton.Right, down: false);
		}
	}

	private void RaiseIcon(int cell, TaskbarButton button, bool down)
	{
		int tray = TrayAt(cell);
		if (tray >= 0 && cell < _layout.Cells.Count)
		{
			IconPressed?.Invoke(tray, button, down, CellOnScreen(cell));
		}
	}

	private SKRectI CellOnScreen(int cell)
	{
		StageRect c = _layout.Cells[cell];
		return SKRectI.Round(new SKRect((float)_popup.X + (_panel.Left + c.Left) * _scale, (float)_popup.Y + (_panel.Top + c.Top) * _scale, (float)_popup.X + (_panel.Left + c.Right) * _scale, (float)_popup.Y + (_panel.Top + c.Bottom) * _scale));
	}

	public bool Render()
	{
		NeedsRedraw = false;
		TrayFlyoutContent? content = _content;
		if (!_popup.Shown || (object?)content == null)
		{
			return false;
		}
		float progress = Progress();
		if (!_open && progress <= 0.001f)
		{
			// One empty frame before hiding, so the next opening does not flash the last one.
			_popup.Render(delegate(SKCanvas canvas)
			{
				canvas.Clear(SKColors.Transparent);
			}, clearType: false);
			_popup.Show(on: false);
			return false;
		}
		string? label = (_labelShown && _hover.Part != FlyoutPart.None) ? LabelFor?.Invoke(content, _hover) : null;
		FlyoutPointer pointer = new FlyoutPointer(_hover, _pressed, _dragging ? _pressed.Index : (-1), new SKPoint(_dragX, _dragY), _dragging && OverDropTarget(), label);
		SKSize stage = new SKSize((float)_popup.W / _scale, (float)_popup.H / _scale);
		Renderer.StageOnScreen = new SKPointI(_popup.X, _popup.Y);
		bool drawn = _popup.Render(delegate(SKCanvas canvas)
		{
			Renderer.DrawFlyout(canvas, _scale, stage, _panel, _layout, content, pointer, progress, _origin, _reduceMotion, _side);
		}, Renderer.SolidUnderText);
		if (!drawn || (_open && progress < 0.999f))
		{
			NeedsRedraw = true;
		}
		return drawn;
	}

	public void PurgeCaches()
	{
		_popup.PurgeCaches();
	}

	public bool CheckDevice()
	{
		return _popup.CheckDevice();
	}

	public void Dispose()
	{
		Renderer.Dispose();
		_popup.Dispose();
	}
}
