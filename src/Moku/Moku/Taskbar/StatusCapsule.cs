using System;
using System.Collections.Generic;
using Moku.Core.Motion;
using Moku.Core.Taskbar;
using Moku.Platform;
using Moku.Rendering;
using Moku.Scene;
using SkiaSharp;

namespace Moku.Taskbar;

/// <summary>
/// The optional status capsule at the top-right corner of the main screen (Settings.TrayPlacement "top"), macOS' menu
/// extras the Moku way: the tray icons kept out, a chevron to the hidden ones (which open in the tray flyout below it),
/// the quick settings and the clock with the date, in a pill with the island's surface, as tall as its resting pill and
/// level with it. It floats like the island: Windows keeps no room for it. It steps aside for games and fullscreen apps
/// as the bar does. A tray icon dragged onto the chevron goes behind it.
/// </summary>
internal sealed class StatusCapsule : IDisposable
{
	private const float ShadowRoom = 16f;

	private const float LabelRoom = 44f;

	private const float WidthStep = 64f;

	private const float DragStartDip = 6f;

	private const double LabelDelaySeconds = 0.45;

	private readonly SkiaPopup _popup = new SkiaPopup("Status capsule", Moku.Localization.Loc.T("Moku status"));

	private DesktopBackdrop? _glass;

	private MONITORINFO _monitor;

	private float _scale = 1f;

	private int _topPx;

	private int _heightPx;

	private int _rightPx;

	private float _radius;

	private TaskbarArrangement _layout = TaskbarLayout.Arrange(Array.Empty<TaskbarSlot>());

	// The pill, in dip from the stage's top-left corner.
	private SKRect _body;

	private int _hover = -1;

	private int _pressed = -1;

	private double _hoverSince = double.MaxValue;

	private bool _labelShown;

	private double _now;

	private bool _pressDeferred;

	private bool _dragging;

	private float _pressX;

	private float _grab;

	private float _dragX;

	private int _more = -1;

	private bool _gameInFront;

	private bool _hidden;

	private bool _wired;

	public TrayExtrasRenderer Renderer { get; } = new TrayExtrasRenderer();

	public bool NeedsRedraw { get; set; } = true;

	public bool Hidden => _hidden;

	public bool Created => _popup.Created;

	public double RefreshHz => _popup.RefreshHz;

	public int SyncInterval
	{
		get => _popup.SyncInterval;
		set => _popup.SyncInterval = value;
	}

	public bool LastFrameSkipped => _popup.LastFrameSkipped;

	public bool InUse
	{
		get
		{
			if (_hover < 0)
			{
				return _pressed >= 0;
			}
			return true;
		}
	}

	public float Scale => _scale;

	public MONITORINFO Monitor => _monitor;

	public SKRectI BodyOnScreen => ToScreen(_body);

	public TaskbarSlot? LabelSlot
	{
		get
		{
			if (!_labelShown || _hover < 0 || _hover >= _layout.Slots.Count || _dragging)
			{
				return null;
			}
			return _layout.Slots[_hover].Slot;
		}
	}

	public event Action<TaskbarPress>? Pressed;

	// A tray icon dragged across the chevron: false to go behind it.
	public event Action<TaskbarSlot, bool>? TrayDropped;

	public Func<TaskbarSlot, bool>? CanDragTray { get; set; }

	// Where the capsule goes: the screen, its scale (the island's), its band (top and height, in px) and its right edge.
	public void Place(MONITORINFO monitor, float scale, int topPx, int heightPx, int rightPx, float radiusDip)
	{
		bool changed = !_popup.Created || monitor.rcMonitor.Left != _monitor.rcMonitor.Left || monitor.rcMonitor.Top != _monitor.rcMonitor.Top || monitor.rcMonitor.Right != _monitor.rcMonitor.Right || monitor.rcMonitor.Bottom != _monitor.rcMonitor.Bottom || scale != _scale || topPx != _topPx || heightPx != _heightPx || rightPx != _rightPx || radiusDip != _radius;
		_monitor = monitor;
		_scale = scale;
		_topPx = topPx;
		_heightPx = heightPx;
		_rightPx = rightPx;
		_radius = radiusDip;
		if (changed)
		{
			Fit();
		}
	}

	public void SetLayout(TaskbarArrangement layout)
	{
		bool widthChanged = layout.Width != _layout.Width;
		_layout = layout;
		if (_hover >= layout.Slots.Count)
		{
			_hover = -1;
			_labelShown = false;
		}
		if (_pressed >= layout.Slots.Count)
		{
			CancelPress();
		}
		if (widthChanged)
		{
			Fit();
		}
		NeedsRedraw = true;
	}

	// The stage: the pill with room for its shadow and, below it, a label; as wide as the pill rounded up, so a clock
	// that grows a digit does not rebuild the window. It runs to the screen's right edge.
	private void Fit()
	{
		if (_layout.Slots.Count == 0 || _heightPx <= 0)
		{
			return;
		}
		float s = _scale;
		int bodyW = (int)MathF.Round(_layout.Width * s);
		int bodyLeft = _rightPx - bodyW;
		int room = (int)MathF.Ceiling(ShadowRoom * s);
		int stageRight = _monitor.rcMonitor.Right;
		float wantDip = (float)(stageRight - bodyLeft + room) / s;
		int stageW = (int)MathF.Ceiling(MathF.Ceiling(wantDip / WidthStep) * WidthStep * s);
		int stageLeft = Math.Max(_monitor.rcMonitor.Left, stageRight - stageW);
		int stageTop = _monitor.rcMonitor.Top;
		int stageH = _topPx - stageTop + _heightPx + room + (int)MathF.Ceiling(LabelRoom * s);
		bool wasCreated = _popup.Created;
		_popup.Place(stageLeft, stageTop, stageRight - stageLeft, stageH);
		if (!wasCreated)
		{
			Wire();
		}
		_body = new SKRect((float)(bodyLeft - stageLeft) / s, (float)(_topPx - stageTop) / s, (float)(_rightPx - stageLeft) / s, (float)(_topPx - stageTop + _heightPx) / s);
		_glass?.SetRegion(_popup.X, _popup.Y, _popup.W, _popup.H);
		SKRectI body = BodyOnScreen;
		SKRectI? chevron = SlotOnScreenOf(TaskbarSlotKind.TrayMore);
		Log.Write($"Taskbar: status capsule at {body.Left},{body.Top} {body.Width}x{body.Height} px" + (chevron.HasValue ? $", chevron at {chevron.Value.MidX},{chevron.Value.MidY}" : ""));
		if (_hidden)
		{
			_popup.Show(on: false);
		}
		NeedsRedraw = true;
	}

	private void Wire()
	{
		if (_wired)
		{
			return;
		}
		_wired = true;
		_popup.Window.HitTest = (int x, int y) => !_hidden && _body.Contains((float)x / _scale, (float)y / _scale);
		_popup.Window.MouseMoved += OnMouseMoved;
		_popup.Window.MouseLeft += OnMouseLeft;
		_popup.Window.MouseButton += OnLeftButton;
		_popup.Window.RightClicked += OnRightButton;
		_popup.Window.CaptureLost += delegate
		{
			if (_pressed >= 0)
			{
				CancelPress();
			}
		};
	}

	public void SetGameInFront(bool inFront)
	{
		if (_gameInFront == inFront)
		{
			return;
		}
		_gameInFront = inFront;
		Log.Write(inFront ? "Taskbar: the status capsule steps aside for a game or a fullscreen app" : "Taskbar: no game in front of the status capsule any more");
		ApplyHidden(fade: false);
	}

	// Whether the capsule is shown by the island's rule (ShowsWithIsland, or revealed on its own spot: RevealsOnHover).
	public void SetIslandShown(bool shown, string why)
	{
		if (_islandShown == shown)
		{
			return;
		}
		_islandShown = shown;
		Log.Write("Taskbar: status capsule " + (shown ? "shown" : "hidden") + " (" + why + ")");
		ApplyHidden(fade: true);
	}

	// While the island is slim under a maximized window or hidden until hover, a capsule shown by hovering the island may
	// stay as the user heads to it (CapsuleReveal); it never reveals itself from its own corner. Not while the island's
	// window is hidden (a fullscreen app, hidden by the user) or the game strip shows: hidden means hidden.
	public static bool HoldsAfterIslandHover(IslandMode mode, bool windowHidden)
	{
		if (windowHidden)
		{
			return false;
		}
		if (mode != IslandMode.Slim)
		{
			return mode == IslandMode.Hidden;
		}
		return true;
	}

	// The capsule follows the island's own state, never a detector of its own: shown while the island shows its pill
	// (resting, compact, a HUD or its card open), hidden while the island's window is hidden (a fullscreen app, hidden by
	// the user) or the island is slim under a maximized window, hidden until hover, or the game strip. A capsule as thin
	// as the slim island could not hold its icons, so slim means hidden; hovering the island brings both back.
	public static bool ShowsWithIsland(IslandMode mode, bool windowHidden)
	{
		if (windowHidden)
		{
			return false;
		}
		return mode switch
		{
			IslandMode.Slim => false,
			IslandMode.Hidden => false,
			IslandMode.Overlay => false,
			_ => true,
		};
	}

	private void ApplyHidden(bool fade)
	{
		bool hidden = _gameInFront || !_islandShown;
		if (hidden == _hidden)
		{
			return;
		}
		_hidden = hidden;
		float alpha = Alpha;
		_fadeFrom = alpha;
		_fadeTo = hidden ? 0f : 1f;
		_fadeStart = Environment.TickCount64;
		if (!fade)
		{
			_fadeFrom = _fadeTo;
		}
		if (!hidden)
		{
			_popup.Show(on: true);
		}
		else
		{
			ClearHover();
			_popup.Window.SetClickThrough(value: true);
			if (!fade)
			{
				_popup.Show(on: false);
			}
		}
		if (_glass != null)
		{
			_glass.Paused = hidden;
		}
		NeedsRedraw = true;
	}

	private const float FadeMs = 160f;

	private bool _islandShown = true;

	private float _fadeFrom = 1f;

	private float _fadeTo = 1f;

	private long _fadeStart;

	// How visible the capsule is, 0 to 1, while it fades with the island.
	private float Alpha
	{
		get
		{
			float t = (float)(Environment.TickCount64 - _fadeStart) / FadeMs;
			return _fadeFrom + (_fadeTo - _fadeFrom) * FlyoutMotion.Ease(t);
		}
	}

	public bool Animating
	{
		get
		{
			if (_popup.Created && _popup.Shown)
			{
				return (float)(Environment.TickCount64 - _fadeStart) < FadeMs + 16f && _fadeFrom != _fadeTo;
			}
			return false;
		}
	}

	public void SetGlass(bool on, double framesPerSecond)
	{
		if (!_popup.Created)
		{
			return;
		}
		if (on && _glass == null)
		{
			try
			{
				_glass = new DesktopBackdrop(_popup.X, _popup.Y, _popup.W, _popup.H)
				{
					FollowsLook = true,
					Paused = _hidden
				};
				_glass.FrameReady += delegate
				{
					NeedsRedraw = true;
					_popup.Window.Wake();
				};
				CapturePrivacy.SetGlass(_popup.Window.Handle, reading: true);
			}
			catch (Exception ex)
			{
				Log.Write("Taskbar: the status capsule keeps its plain tint, glass could not start: " + ex.Message);
				_glass = null;
			}
		}
		else if (!on && _glass != null)
		{
			_glass.Dispose();
			_glass = null;
			CapturePrivacy.SetGlass(_popup.Window.Handle, reading: false);
			NeedsRedraw = true;
		}
		if (_glass != null)
		{
			_glass.FramesPerSecond = framesPerSecond;
			_glass.SetShown(null);
		}
	}

	public bool Poll(double now, bool checkTop)
	{
		if (_hidden || !_popup.Created)
		{
			return false;
		}
		if (checkTop && _popup.Window.Buried())
		{
			_popup.Window.RestoreTopmost();
		}
		Win32.GetCursorPos(out POINT cursor);
		float x = (float)(cursor.X - _popup.X) / _scale;
		float y = (float)(cursor.Y - _popup.Y) / _scale;
		bool on = _body.Contains(x, y);
		_now = now;
		_popup.Window.SetClickThrough(!on && _pressed < 0);
		if (on && _pressed < 0)
		{
			SetHover(x);
		}
		if (!on && _pressed < 0 && _hover >= 0 && !_popup.Window.MouseInside)
		{
			ClearHover();
		}
		if (_hover >= 0 && !_labelShown && now - _hoverSince >= LabelDelaySeconds)
		{
			_labelShown = true;
			NeedsRedraw = true;
		}
		SKRectI near = BodyOnScreen;
		int margin = (int)(40f * _scale);
		return cursor.X >= near.Left - margin && cursor.X <= near.Right + margin && cursor.Y <= near.Bottom + margin;
	}

	private int HitIndex(float x)
	{
		return TaskbarLayout.HitIndex(_layout, x - _body.Left);
	}

	private void SetHover(float x)
	{
		int hit = HitIndex(x);
		if (hit != _hover)
		{
			_hover = hit;
			_hoverSince = _now;
			_labelShown = false;
			NeedsRedraw = true;
		}
	}

	private void ClearHover()
	{
		if (_hover >= 0 || _pressed >= 0)
		{
			if (_pressed >= 0)
			{
				CancelPress();
			}
			_hover = -1;
			_labelShown = false;
			NeedsRedraw = true;
		}
	}

	private void CancelPress()
	{
		_pressed = -1;
		_dragging = false;
		_pressDeferred = false;
		NeedsRedraw = true;
	}

	private (float X, float Y) CursorDip()
	{
		Win32.GetCursorPos(out POINT cursor);
		return ((float)(cursor.X - _popup.X) / _scale, (float)(cursor.Y - _popup.Y) / _scale);
	}

	private void OnMouseMoved()
	{
		var (x, y) = CursorDip();
		if (_pressed >= 0 && TrackDrag(x))
		{
			return;
		}
		if (_pressed < 0 && _body.Contains(x, y))
		{
			SetHover(x);
		}
	}

	private void OnMouseLeft()
	{
		if (_pressed < 0)
		{
			ClearHover();
		}
	}

	private bool Draggable(int index)
	{
		if (index < 0 || index >= _layout.Slots.Count)
		{
			return false;
		}
		TaskbarSlot slot = _layout.Slots[index].Slot;
		if (slot.Kind != TaskbarSlotKind.Tray || MoreIndex() < 0)
		{
			return false;
		}
		return CanDragTray?.Invoke(slot) ?? false;
	}

	private int MoreIndex()
	{
		for (int i = 0; i < _layout.Slots.Count; i++)
		{
			if (_layout.Slots[i].Slot.Kind == TaskbarSlotKind.TrayMore)
			{
				return i;
			}
		}
		return -1;
	}

	// A tray icon slides along the pill under the pointer; let go on the chevron or past it, it goes behind it.
	private bool TrackDrag(float x)
	{
		float content = x - _body.Left;
		if (!_dragging)
		{
			if (MathF.Abs(content - _pressX) < DragStartDip || !Draggable(_pressed))
			{
				return false;
			}
			_more = MoreIndex();
			_grab = _pressX - _layout.Slots[_pressed].X;
			_dragging = true;
			_pressDeferred = false;
			_labelShown = false;
		}
		float width = _layout.Slots[_pressed].Slot.Width;
		_dragX = Math.Clamp(content - _grab, 0f, MathF.Max(0f, _layout.Width - width));
		NeedsRedraw = true;
		return true;
	}

	private bool DropShows()
	{
		float width = _layout.Slots[_pressed].Slot.Width;
		return DockDrag.TrayDropShows(_layout, _more, _dragX + width / 2f);
	}

	private void OnLeftButton(bool down)
	{
		var (x, y) = CursorDip();
		if (down)
		{
			if (!_body.Contains(x, y))
			{
				return;
			}
			SetHover(x);
			if (_hover < 0)
			{
				return;
			}
			_pressed = _hover;
			_pressX = x - _body.Left;
			_dragging = false;
			_popup.Window.CaptureMouse();
			_pressDeferred = Draggable(_pressed);
			if (!_pressDeferred)
			{
				Raise(_pressed, TaskbarButton.Left, down: true);
			}
			NeedsRedraw = true;
			return;
		}
		int pressed = _pressed;
		bool dragging = _dragging;
		bool deferred = _pressDeferred;
		bool shows = dragging && pressed >= 0 && pressed < _layout.Slots.Count && DropShows();
		_pressed = -1;
		_dragging = false;
		_pressDeferred = false;
		OverlayWindow.ReleaseMouse();
		NeedsRedraw = true;
		_labelShown = false;
		_hoverSince = double.MaxValue;
		if (pressed < 0 || pressed >= _layout.Slots.Count)
		{
			return;
		}
		if (dragging)
		{
			if (!shows)
			{
				TrayDropped?.Invoke(_layout.Slots[pressed].Slot, arg2: false);
			}
			return;
		}
		if (HitIndex(x) == pressed && _body.Contains(x, y))
		{
			if (deferred)
			{
				Raise(pressed, TaskbarButton.Left, down: true);
			}
			Raise(pressed, TaskbarButton.Left, down: false);
		}
	}

	private void OnRightButton()
	{
		var (x, y) = CursorDip();
		if (!_body.Contains(x, y))
		{
			return;
		}
		int hit = HitIndex(x);
		if (hit >= 0)
		{
			Raise(hit, TaskbarButton.Right, down: true);
			Raise(hit, TaskbarButton.Right, down: false);
		}
	}

	private void Raise(int index, TaskbarButton button, bool down)
	{
		if (index >= 0 && index < _layout.Slots.Count)
		{
			Pressed?.Invoke(new TaskbarPress(_layout.Slots[index].Slot, button, down, SlotOnScreen(index)));
		}
	}

	public SKRectI SlotOnScreen(int index)
	{
		PlacedSlot placed = _layout.Slots[index];
		return ToScreen(new SKRect(_body.Left + placed.X, _body.Top, _body.Left + placed.X + placed.Slot.Width, _body.Bottom));
	}

	public SKRectI? SlotOnScreenOf(TaskbarSlotKind kind)
	{
		for (int i = 0; i < _layout.Slots.Count; i++)
		{
			if (_layout.Slots[i].Slot.Kind == kind)
			{
				return SlotOnScreen(i);
			}
		}
		return null;
	}

	private SKRectI ToScreen(SKRect dip)
	{
		return SKRectI.Round(new SKRect((float)_popup.X + dip.Left * _scale, (float)_popup.Y + dip.Top * _scale, (float)_popup.X + dip.Right * _scale, (float)_popup.Y + dip.Bottom * _scale));
	}

	public bool Render(TaskbarScene scene, string? label)
	{
		NeedsRedraw = false;
		if (!_popup.Created || !_popup.Shown || _layout.Slots.Count == 0)
		{
			return false;
		}
		float alpha = Alpha;
		if (_hidden && alpha <= 0.001f)
		{
			// Faded out with the island: one empty frame, so coming back does not flash the last one, then hidden.
			_popup.Render(delegate(SKCanvas canvas)
			{
				canvas.Clear(SKColors.Transparent);
			}, clearType: false);
			_popup.Show(on: false);
			return false;
		}
		using GlassLease lease = _glass?.Lease() ?? default(GlassLease);
		Renderer.GlassBackdrop = lease.Picture;
		Renderer.StageOnScreen = new SKPointI(_popup.X, _popup.Y);
		TaskbarPointer pointer = Pointer(label);
		SKSize stage = new SKSize((float)_popup.W / _scale, (float)_popup.H / _scale);
		try
		{
			bool drawn = _popup.Render(delegate(SKCanvas canvas)
			{
				Renderer.DrawCapsule(canvas, _scale, stage, _body, _radius, _layout, scene, pointer, alpha);
			}, Renderer.SolidUnderText);
			if (!drawn || Animating)
			{
				NeedsRedraw = true;
			}
			return drawn;
		}
		finally
		{
			Renderer.GlassBackdrop = null;
		}
	}

	private TaskbarPointer Pointer(string? label)
	{
		float labelX = 0f;
		if (_hover >= 0 && _hover < _layout.Slots.Count)
		{
			PlacedSlot placed = _layout.Slots[_hover];
			labelX = _body.Left + placed.X + placed.Slot.Width / 2f;
		}
		Dictionary<int, float>? moved = null;
		int dragged = -1;
		int dropOn = -1;
		if (_dragging && _pressed >= 0 && _pressed < _layout.Slots.Count)
		{
			dragged = _pressed;
			moved = new Dictionary<int, float> { [_pressed] = _dragX };
			if (!DropShows())
			{
				dropOn = _more;
			}
		}
		return new TaskbarPointer(_hover, _pressed, (_dragging || label == null) ? null : label, labelX)
		{
			Dragged = dragged,
			Moved = moved,
			DragLift = 0f,
			DropOn = dropOn
		};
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
		_glass?.Dispose();
		_glass = null;
		if (_popup.Created)
		{
			CapturePrivacy.Forget(_popup.Window.Handle);
		}
		Renderer.Dispose();
		_popup.Dispose();
	}
}
