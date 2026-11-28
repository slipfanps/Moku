using System;
using System.Collections.Generic;
using System.Linq;
using Moku.Core.Integrations;
using Moku.Core.Motion;
using Moku.Core.Taskbar;
using Moku.Localization;
using Moku.Platform;
using Moku.Rendering;
using SkiaSharp;

namespace Moku.Taskbar;

internal sealed class TaskbarHost : IDisposable
{
	private const double LabelDelaySeconds = 0.45;

	private readonly GpuCompositionHost _gpu = new GpuCompositionHost
	{
		PaceToDisplay = true,
		SkipWhenBehind = true
	};

	private readonly Spring _width = new Spring(SpringSpec.Snappy);

	private AppBar? _appBar;

	private DesktopBackdrop? _glass;

	private MONITORINFO _monitor;

	private int _stageX;

	private int _stageY;

	private int _stageW;

	private int _stageH;

	private int _barPx;

	private TaskbarArrangement _layout = TaskbarLayout.Arrange(Array.Empty<TaskbarSlot>());

	private int _hover = -1;

	private int _pressed = -1;

	private double _hoverSince = double.MaxValue;

	private bool _labelShown;

	private bool _gameInFront;

	private bool _hidden;

	private int _framesFailed;

	private const float DragStartDip = 8f;

	// Where the left button went down: across from the content's left, and down from the stage's top.
	private float _pressX;

	private float _pressY;

	// What was pressed, so a rearranged bar does not hand the press to another slot.
	private string? _pressKey;

	// A slot that can be dragged hears of its press only once letting go proves it a click.
	private bool _pressDeferred;

	private bool _dragging;

	private bool _dragTray;

	// The pointer while dragging, from the content's left and the stage's top.
	private float _dragX;

	private float _dragY;

	// The pointer's distance from the dragged slot's left edge, so the icon stays where it was taken hold of.
	private float _grab;

	private DockEntry[] _dock = Array.Empty<DockEntry>();

	private int _dockDragged = -1;

	private int _dockDivider = -1;

	private DockDrop _drop;

	private int _trayMore = -1;

	private bool _trayWasShown;

	private bool _trayShows;

	// Every slot's key, and a spring per key sliding its icon (in stage dip) toward where it belongs.
	private string[] _keys = Array.Empty<string>();

	private readonly Dictionary<string, Spring> _slide = new Dictionary<string, Spring>();

	// After a drop the icons hold the places the drag showed until the bar is rearranged to match, or a moment passes.
	private Dictionary<string, float>? _held;

	private string[]? _heldKeys;

	private long _heldUntil;

	private const long HoldMs = 700L;

	// A dropped icon settling back down from its lift; one removed from the bar is not drawn while it goes.
	private string? _settling;

	private readonly Spring _lift = new Spring(SpringSpec.Snappy);

	private readonly Spring _lifted = new Spring(SpringSpec.Snappy, 1f);

	private string? _vanishing;

	private SKPoint _poofAt;

	private long _poofStart = long.MinValue;

	private const long PoofMs = 340L;

	private const float GlassRestMarginDip = 40f;

	private const long GlassWholeHoldMs = 1000L;

	private long _glassWholeUntil;

	private string? _loggedSlots;

	private double _now;

	private nint _activatedFrom;

	private long _activatedAt;

	private const long ActivationToPressMs = 2000L;

	private long _nextRebuildAt;

	public string LastFrameReport => _gpu.LastFrameReport;

	public bool LastFrameSkipped => _gpu.LastFrameSkipped;

	/// <summary>Display refresh rate where the bar sits, read when it is built.</summary>
	public double RefreshHz { get; private set; } = 60.0;

	/// <summary>Resource saver: presents per frame (1 = every refresh, up to 4).</summary>
	public int SyncInterval
	{
		get => _gpu.SyncInterval;
		set => _gpu.SyncInterval = value;
	}

	/// <summary>Resource saver: hands the bar's GPU caches back.</summary>
	public void PurgeCaches()
	{
		_gpu.PurgeCaches();
	}

	public OverlayWindow Window { get; } = new OverlayWindow
	{
		QuitOnDestroy = false,
		Title = Loc.T("Moku taskbar")
	};

	public TaskbarRenderer Renderer { get; } = new TaskbarRenderer();

	public float Scale { get; private set; } = 1f;

	// The style the window was built for; it fixes the bar's height and whether it floats above the edge.
	public BarStyle Style { get; private set; }

	public float BarHeight => TaskbarRenderer.BarHeightFor(Style);

	public float FloatGap => TaskbarRenderer.FloatGapFor(Style);

	public bool NeedsRedraw { get; set; } = true;

	public bool Animating
	{
		get
		{
			if (_hidden)
			{
				return false;
			}
			if (!_width.IsSettled || _held != null || _settling != null || Poofing)
			{
				return true;
			}
			foreach (Spring value in _slide.Values)
			{
				if (!value.IsSettled)
				{
					return true;
				}
			}
			return false;
		}
	}

	private bool Poofing
	{
		get
		{
			if (_poofStart != long.MinValue)
			{
				return Environment.TickCount64 - _poofStart < PoofMs;
			}
			return false;
		}
	}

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

	public bool Hidden => _hidden;

	// An app slot as a drag sees it, or null when it cannot be dragged.
	public Func<TaskbarSlot, DockEntry?>? DragItem { get; set; }

	// Whether a tray icon can be dragged between the bar and the "•••".
	public Func<TaskbarSlot, bool>? CanDragTray { get; set; }

	// The slots' keys for an arrangement (TaskbarRenderer.SlotKeys with the scene that made it).
	public Func<TaskbarArrangement, string[]>? KeysOf { get; set; }

	private float StageWidthDip => (float)_stageW / Scale;

	private float StageHeightDip => (float)_stageH / Scale;

	public nint LastFront { get; private set; }

	public nint FrontAtPress { get; private set; }

	private float ContentLeft => TaskbarRenderer.ContentLeft(StageWidthDip, _layout, Scale);

	public SKRectI BarOnScreen => new SKRectI(_stageX, _stageY + _stageH - _barPx, _stageX + _stageW, _stageY + _stageH);

	// The screen the bar was built on (the main one).
	public MONITORINFO Monitor => _monitor;

	// The bar itself on screen (its drawn body, not the whole stage), where a tray icon dragged out of the flyout lands.
	public SKRectI BodyOnScreen
	{
		get
		{
			SKRect notch = Notch();
			return SKRectI.Round(new SKRect((float)_stageX + notch.Left * Scale, (float)_stageY + notch.Top * Scale, (float)_stageX + notch.Right * Scale, (float)_stageY + _stageH));
		}
	}

	// Where the first slot of a kind sits on screen (the chevron, the "•••" or the clock a flyout hangs from).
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

	public TaskbarSlot? LabelSlot
	{
		get
		{
			if (!_labelShown || _hover < 0 || _hover >= _layout.Slots.Count)
			{
				return null;
			}
			return _layout.Slots[_hover].Slot;
		}
	}

	public event Action<TaskbarPress>? Pressed;

	// An app let go somewhere that changes the bar: a new place among the pins, pinned, unpinned or removed.
	public event Action<TaskbarSlot, DockDrop>? AppDropped;

	// A tray icon dragged across the "•••": true to sit on the bar, false to wait behind the "•••".
	public event Action<TaskbarSlot, bool>? TrayDropped;

	public event Action? DisplayChanged;

	public bool OnMonitor(RECT screen)
	{
		RECT rcMonitor = _monitor.rcMonitor;
		if (screen.Left == rcMonitor.Left && screen.Top == rcMonitor.Top && screen.Right == rcMonitor.Right)
		{
			return screen.Bottom == rcMonitor.Bottom;
		}
		return false;
	}

	public void Create(MONITORINFO monitor, BarStyle style = BarStyle.Grouped)
	{
		_monitor = monitor;
		Scale = (float)Win32.DpiForMonitor(in monitor) / 96f;
		Style = style;
		Renderer.Frame = style;
		// Windows keep clear of the bar and, for a floating one, of the gap under it as well; the stage adds
		// room above for the label (and the floating bar's shadow).
		_barPx = (int)MathF.Round((BarHeight + FloatGap) * Scale);
		_stageW = monitor.rcMonitor.Width;
		_stageH = (int)MathF.Round((BarHeight + FloatGap + TaskbarRenderer.LabelRoom) * Scale);
		_stageX = monitor.rcMonitor.Left;
		_stageY = monitor.rcMonitor.Bottom - _stageH;
		Window.Create(_stageX, _stageY, _stageW, _stageH);
		Window.AllowActivation();
		Window.HitTest = (int x, int y) => OnNotch((float)x / Scale, (float)y / Scale);
		Window.MouseMoved += OnMouseMoved;
		Window.MouseLeft += OnMouseLeft;
		Window.CaptureLost += OnCaptureLost;
		Window.MouseButton += OnLeftButton;
		Window.ActivatingFrom += delegate(nint front)
		{
			if (!WindowSwitch.FrontOfAnotherApp(front))
			{
				front = LastFront;
			}
			nint activatedFrom = front;
			long tickCount = Environment.TickCount64;
			_activatedFrom = activatedFrom;
			_activatedAt = tickCount;
			if (WindowSwitch.Diagnose)
			{
				Log.Write($"Taskbar: the focus comes to the bar from {WindowSwitch.ProcessOf(front)} 0x{front:X}");
			}
		};
		Window.RightClicked += OnRightButton;
		Window.DisplayChanged += delegate
		{
			this.DisplayChanged?.Invoke();
		};
		_appBar = new AppBar(Window.Handle);
		Window.AppBarMessage = _appBar.CallbackMessage;
		Window.AppBarNotified += OnAppBar;
		Reserve();
		_gpu.Initialize(Window.Handle, _stageW, _stageH);
		RefreshHz = Win32.RefreshRateFor(Window.Handle);
	}

	public void ReleaseRoom()
	{
		_appBar?.Dispose();
	}

	public void Reserve()
	{
		_stageY = _appBar.ReserveBottom(_monitor.rcMonitor, _barPx).Bottom - _stageH;
		Window.SetBounds(_stageX, _stageY, _stageW, _stageH);
		_glass?.SetRegion(_stageX, _stageY, _stageW, _stageH);
	}

	private void OnAppBar(int code, nint lParam)
	{
		if (code == 1)
		{
			Reserve();
		}
	}

	public void SetGameInFront(bool inFront)
	{
		if (_gameInFront != inFront)
		{
			_gameInFront = inFront;
			ApplyHidden();
		}
	}

	private void ApplyHidden()
	{
		bool gameInFront = _gameInFront;
		if (gameInFront != _hidden)
		{
			Log.Write(gameInFront ? "Taskbar: a game or a fullscreen app is in front; the bar steps aside" : "Taskbar: back");
			_hidden = gameInFront;
			Window.Show(!gameInFront);
			if (_glass != null)
			{
				_glass.Paused = gameInFront;
			}
			if (gameInFront)
			{
				ClearHover();
			}
			NeedsRedraw = true;
		}
	}

	public void SetGlass(bool on, double framesPerSecond)
	{
		if (on && _glass == null)
		{
			_glass = new DesktopBackdrop(_stageX, _stageY, _stageW, _stageH)
			{
				FollowsLook = true,
				Paused = _hidden
			};
			_glass.FrameReady += delegate
			{
				NeedsRedraw = true;
				Window.Wake();
			};
			CapturePrivacy.SetGlass(Window.Handle, reading: true);
		}
		else if (!on && _glass != null)
		{
			_glass.Dispose();
			_glass = null;
			CapturePrivacy.SetGlass(Window.Handle, reading: false);
			NeedsRedraw = true;
		}
		if (_glass != null)
		{
			_glass.FramesPerSecond = framesPerSecond;
			_glass.SetShown(GlassShown());
		}
	}

	private (int X, int Y, int W, int H)? GlassShown()
	{
		long tickCount = Environment.TickCount64;
		if (!_width.IsSettled)
		{
			_glassWholeUntil = tickCount + 1000;
		}
		if (tickCount < _glassWholeUntil)
		{
			return null;
		}
		SKRect sKRect = Notch();
		int num = (int)MathF.Ceiling(3f * GlassLook.Screen.Sigma);
		return GlassPart.Around((Left: _stageX + (int)(sKRect.Left * Scale), Top: _stageY + (int)(sKRect.Top * Scale), Right: _stageX + (int)MathF.Ceiling(sKRect.Right * Scale), Bottom: _stageY + _stageH), (X: _stageX, Y: _stageY, W: _stageW, H: _stageH), (int)MathF.Ceiling(40f * Scale) + num, num + 2);
	}

	public void SetLayout(TaskbarArrangement layout)
	{
		bool num = _layout.Slots.Count == 0;
		_layout = layout;
		string[] keys = KeysOf?.Invoke(layout) ?? TaskbarRenderer.SlotKeys(layout, null);
		if (keys.Length != layout.Slots.Count)
		{
			keys = TaskbarRenderer.SlotKeys(layout, null);
		}
		_keys = keys;
		_slidesAtRest = false;
		_width.Target = layout.Width;
		if (num)
		{
			_width.Snap(layout.Width);
		}
		if (_hover >= layout.Slots.Count)
		{
			_hover = -1;
			_labelShown = false;
		}
		FollowRearrangement();
		NeedsRedraw = true;
		if (WindowSwitch.Diagnose && layout.Slots.Count > 0)
		{
			string text = string.Join(", ", from i in Enumerable.Range(0, layout.Slots.Count)
				select $"{layout.Slots[i].Slot.Kind}{layout.Slots[i].Slot.Index}={SlotOnScreen(i)}");
			if (text != _loggedSlots)
			{
				Log.Write("Taskbar: slots on screen: " + (_loggedSlots = text));
			}
		}
	}

	public void Update(float dt)
	{
		if (!_width.IsSettled)
		{
			_width.Update(dt);
			NeedsRedraw = true;
		}
		Slide(dt);
	}

	// A new arrangement: the press and the drag follow their slot by key; held places let go once the bar matches the
	// drop; springs of slots that left are dropped.
	private void FollowRearrangement()
	{
		if (_pressed >= 0)
		{
			int num = ((_pressKey != null) ? Array.IndexOf(_keys, _pressKey) : (-1));
			if (num < 0)
			{
				// The pressed slot left the bar (its app closed): the press ends with nothing to settle.
				_pressed = -1;
				CancelPress();
			}
			else
			{
				_pressed = num;
				if (_dragging)
				{
					if (!StartDragModel())
					{
						CancelPress();
					}
					else
					{
						AimDrop();
					}
				}
			}
		}
		if (_heldKeys != null && !_heldKeys.SequenceEqual(_keys))
		{
			ReleaseHold();
		}
		if (_slide.Count > 0)
		{
			HashSet<string> hashSet = new HashSet<string>(_keys);
			foreach (string item in _slide.Keys.Where((string k) => !hashSet.Contains(k)).ToList())
			{
				_slide.Remove(item);
			}
		}
		if (_settling != null && Array.IndexOf(_keys, _settling) < 0)
		{
			_settling = null;
		}
	}

	private void ReleaseHold()
	{
		_held = null;
		_heldKeys = null;
		_vanishing = null;
		_slidesAtRest = false;
		NeedsRedraw = true;
	}

	// Steps every slot's spring toward its place: the arranged one, the drag's preview, or the place held after a drop.
	// The dragged icon itself sticks to the pointer.
	private void Slide(float dt)
	{
		long tickCount = Environment.TickCount64;
		if (_held != null && tickCount > _heldUntil)
		{
			ReleaseHold();
		}
		if (_poofStart != long.MinValue)
		{
			NeedsRedraw = true;
			if (!Poofing)
			{
				_poofStart = long.MinValue;
			}
		}
		if (_settling != null)
		{
			_lift.Update(dt);
			_lifted.Update(dt);
			NeedsRedraw = true;
			if (_lift.IsSettled && _lifted.IsSettled && SettledSlide(_settling))
			{
				_settling = null;
			}
		}
		int count = _layout.Slots.Count;
		if (count == 0 || _keys.Length != count || (_slidesAtRest && !_dragging && _held == null))
		{
			return;
		}
		float[] array = Targets();
		float contentLeft = ContentLeft;
		bool atRest = true;
		for (int i = 0; i < count; i++)
		{
			string key = _keys[i];
			if (!_slide.TryGetValue(key, out var value))
			{
				_slide[key] = new Spring(SpringSpec.Snappy, array[i]);
				continue;
			}
			if (_dragging && i == _pressed)
			{
				value.Snap(contentLeft + _dragX - _grab);
				continue;
			}
			value.Target = array[i];
			if (!value.IsSettled)
			{
				value.Update(dt);
				NeedsRedraw = true;
				atRest &= value.IsSettled;
			}
		}
		_slidesAtRest = atRest;
	}

	// Nothing slides and nothing will until the bar is rearranged or a drag starts: the springs need no stepping.
	private bool _slidesAtRest;

	private bool SettledSlide(string key)
	{
		if (_slide.TryGetValue(key, out var value))
		{
			return value.IsSettled;
		}
		return true;
	}

	// Where each slot belongs right now, in stage dip.
	private float[] Targets()
	{
		int count = _layout.Slots.Count;
		float[] array = new float[count];
		float contentLeft = ContentLeft;
		Dictionary<int, float> dictionary = DragPreview();
		for (int i = 0; i < count; i++)
		{
			float value = _layout.Slots[i].X;
			if (dictionary != null && dictionary.TryGetValue(i, out var value2))
			{
				value = value2;
			}
			array[i] = contentLeft + value;
			if (_held != null && i < _keys.Length && _held.TryGetValue(_keys[i], out var value3))
			{
				array[i] = value3;
			}
		}
		return array;
	}

	private Dictionary<int, float>? DragPreview()
	{
		if (!_dragging || _dragTray || _dockDragged < 0 || _dockDragged >= _dock.Length)
		{
			return null;
		}
		return DockDrag.Positions(_layout, _dock, _dockDivider, _dockDragged, _drop);
	}

	public bool Poll(double now, bool checkTop)
	{
		if (_hidden)
		{
			return false;
		}
		if (checkTop && Window.Buried())
		{
			Window.RestoreTopmost();
		}
		nint num = WindowSwitch.FrontOfAnotherApp();
		if (num != 0)
		{
			LastFront = num;
		}
		Win32.GetCursorPos(out var lpPoint);
		float x = (float)(lpPoint.X - _stageX) / Scale;
		float y = (float)(lpPoint.Y - _stageY) / Scale;
		bool flag = OnNotch(x, y);
		_now = now;
		Window.SetClickThrough(!flag && _pressed < 0);
		if (flag && _pressed < 0)
		{
			SetHover(x, y);
		}
		if (!flag && _pressed < 0 && _hover >= 0 && !Window.MouseInside)
		{
			ClearHover();
		}
		if (_hover >= 0 && !_labelShown && now - _hoverSince >= 0.45)
		{
			_labelShown = true;
			NeedsRedraw = true;
		}
		if (lpPoint.Y >= _stageY - 40 && lpPoint.X >= _stageX)
		{
			return lpPoint.X < _stageX + _stageW;
		}
		return false;
	}

	private void HoverAtCursor()
	{
		Win32.GetCursorPos(out var lpPoint);
		SetHover((float)(lpPoint.X - _stageX) / Scale, (float)(lpPoint.Y - _stageY) / Scale);
	}

	private SKRect Notch()
	{
		return TaskbarRenderer.NotchRect(StageWidthDip, StageHeightDip, _width.Value, Scale, BarHeight, FloatGap);
	}

	private bool OnNotch(float x, float y)
	{
		if (_hidden)
		{
			return false;
		}
		// The gap under a floating bar counts as the bar, so the pointer pushed against the screen's edge still
		// lands on the icon above it.
		SKRect sKRect = Notch();
		if (y >= sKRect.Top && y <= StageHeightDip && x >= sKRect.Left)
		{
			return x <= sKRect.Right;
		}
		return false;
	}

	private void SetHover(float x, float y)
	{
		float num = TaskbarRenderer.ContentLeft(StageWidthDip, _layout, Scale);
		int num2 = (OnNotch(x, y) ? TaskbarLayout.HitIndex(_layout, x - num) : (-1));
		if (num2 != _hover)
		{
			_hover = num2;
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

	// The pointer left the window. A held button keeps the press (and any drag) going: the pointer is captured, and an
	// icon pulled up off the bar leaves the window on its way to being removed.
	private void OnMouseLeft()
	{
		if (_pressed >= 0)
		{
			_labelShown = false;
			NeedsRedraw = true;
			return;
		}
		ClearHover();
	}

	// Something else took the pointer (a menu, a window switch): the press ends, a drag goes back where it started.
	private void OnCaptureLost()
	{
		if (_pressed >= 0)
		{
			CancelPress();
		}
	}

	private void CancelPress()
	{
		int pressed = _pressed;
		bool dragging = _dragging;
		_pressed = -1;
		_dragging = false;
		_pressDeferred = false;
		_pressKey = null;
		_slidesAtRest = false;
		if (dragging)
		{
			Settle(pressed);
		}
		NeedsRedraw = true;
	}

	private void OnMouseMoved()
	{
		float num = (float)Window.CursorClient.X / Scale;
		float num2 = (float)Window.CursorClient.Y / Scale;
		if (_pressed < 0 || !TrackDrag(num - ContentLeft, num2))
		{
			SetHover(num, num2);
		}
	}

	// Whether the slot under a press can be picked up: an app the bar knows how to place, or a tray icon that can go
	// behind the "•••" and come back.
	private bool Draggable(int index)
	{
		if (index < 0 || index >= _layout.Slots.Count)
		{
			return false;
		}
		TaskbarSlot slot = _layout.Slots[index].Slot;
		return slot.Kind switch
		{
			TaskbarSlotKind.App => DragItem?.Invoke(slot).HasValue ?? false,
			TaskbarSlotKind.Tray => CanDragTray?.Invoke(slot) ?? false,
			_ => false,
		};
	}

	private bool TrackDrag(float x, float y)
	{
		if (!_dragging)
		{
			float num = x - _pressX;
			float num2 = y - _pressY;
			if (num * num + num2 * num2 < DragStartDip * DragStartDip || !Draggable(_pressed))
			{
				return false;
			}
			_dragTray = _layout.Slots[_pressed].Slot.Kind == TaskbarSlotKind.Tray;
			if (!StartDragModel())
			{
				return false;
			}
			_grab = _pressX - _layout.Slots[_pressed].X;
			_dragging = true;
			_pressDeferred = false;
			_labelShown = false;
			_hoverSince = double.MaxValue;
			_settling = null;
			_lift.Snap(0f);
			_lifted.Snap(TaskbarRenderer.LiftScale);
			if (_held != null)
			{
				ReleaseHold();
			}
		}
		_dragX = x;
		_dragY = y;
		AimDrop();
		NeedsRedraw = true;
		return true;
	}

	// What the drag works with: for an app, every app on the bar and the divider between the pinned and running ones;
	// for a tray icon, the "•••" it crosses and which side it started on.
	private bool StartDragModel()
	{
		if (_pressed < 0 || _pressed >= _layout.Slots.Count)
		{
			return false;
		}
		if (_dragTray)
		{
			_trayMore = -1;
			for (int i = 0; i < _layout.Slots.Count; i++)
			{
				if (_layout.Slots[i].Slot.Kind == TaskbarSlotKind.TrayMore)
				{
					_trayMore = i;
					break;
				}
			}
			if (_trayMore < 0)
			{
				return false;
			}
			_trayWasShown = _pressed < _trayMore;
			_trayShows = _trayWasShown;
			return true;
		}
		Func<TaskbarSlot, DockEntry?> dragItem = DragItem;
		if (dragItem == null)
		{
			return false;
		}
		List<DockEntry> list = new List<DockEntry>();
		_dockDragged = -1;
		_dockDivider = -1;
		for (int j = 0; j < _layout.Slots.Count; j++)
		{
			TaskbarSlot slot = _layout.Slots[j].Slot;
			if (slot.Kind == TaskbarSlotKind.Divider && slot.Index == TaskbarRenderer.AppsDividerIndex)
			{
				_dockDivider = j;
			}
			else if (slot.Kind == TaskbarSlotKind.App)
			{
				DockEntry? dockEntry = dragItem(slot);
				if (dockEntry.HasValue)
				{
					if (j == _pressed)
					{
						_dockDragged = list.Count;
					}
					list.Add(dockEntry.GetValueOrDefault() with
					{
						Slot = j
					});
				}
				else if (j == _pressed)
				{
					return false;
				}
			}
		}
		_dock = list.ToArray();
		if (_dockDragged >= 0)
		{
			return list.Count > 0;
		}
		return false;
	}

	// Where the held icon would land, judged by its middle rather than the pointer, and how far it is pulled up.
	private void AimDrop()
	{
		float width = _layout.Slots[_pressed].Slot.Width;
		float num = _dragX - _grab + width / 2f;
		if (_dragTray)
		{
			_trayShows = DockDrag.TrayDropShows(_layout, _trayMore, num);
		}
		else
		{
			_drop = DockDrag.Drop(_layout, _dock, _dockDivider, _dockDragged, num, Lift);
		}
	}

	private float Lift => _pressY - _dragY;

	private bool DropRemoves
	{
		get
		{
			if (!_dragging || _dragTray)
			{
				return false;
			}
			if (_drop.Kind != DockDropKind.Remove)
			{
				if (_drop.Kind == DockDropKind.Unpin)
				{
					return Lift > DockDrag.RemoveLift;
				}
				return false;
			}
			return true;
		}
	}

	// Letting go of a drag: the change is handed on, and the icons hold the places the drag showed until the bar is
	// rearranged to match; a removed icon goes up in a puff.
	private void FinishDrag(int pressed)
	{
		if (pressed < 0 || pressed >= _layout.Slots.Count)
		{
			return;
		}
		TaskbarSlot slot = _layout.Slots[pressed].Slot;
		string text = ((pressed < _keys.Length) ? _keys[pressed] : null);
		float contentLeft = ContentLeft;
		if (_dragTray)
		{
			if (_trayShows != _trayWasShown)
			{
				Hold(new Dictionary<string, float> { [text ?? ""] = contentLeft + _dragX - _grab });
				Settle(pressed);
				this.TrayDropped?.Invoke(slot, _trayShows);
			}
			else
			{
				Settle(pressed);
			}
			return;
		}
		DockDrop drop = _drop;
		if (!drop.Changes)
		{
			Settle(pressed);
			return;
		}
		Dictionary<int, float> dictionary = DockDrag.Positions(_layout, _dock, _dockDivider, _dockDragged, drop);
		Dictionary<string, float> dictionary2 = new Dictionary<string, float>(dictionary.Count);
		foreach (KeyValuePair<int, float> item in dictionary)
		{
			if (item.Key < _keys.Length)
			{
				dictionary2[_keys[item.Key]] = contentLeft + item.Value;
			}
		}
		if (drop.Kind == DockDropKind.Remove && text != null)
		{
			dictionary2.Remove(text);
			_vanishing = text;
			SKRect sKRect = Notch();
			float num = slot.Width / 2f;
			_poofAt = new SKPoint(contentLeft + _dragX - _grab + num, MathF.Max(sKRect.MidY - MathF.Max(0f, Lift), 20f));
			_poofStart = Environment.TickCount64;
			_settling = null;
		}
		else
		{
			Settle(pressed);
		}
		Hold(dictionary2);
		this.AppDropped?.Invoke(slot, drop);
	}

	private void Hold(Dictionary<string, float> places)
	{
		_held = places;
		_heldKeys = _keys;
		_heldUntil = Environment.TickCount64 + HoldMs;
	}

	// The let-go icon eases back down to the bar and to its normal size while it slides to its place.
	private void Settle(int index)
	{
		if (index < 0 || index >= _keys.Length)
		{
			return;
		}
		_settling = _keys[index];
		_lift.Snap(MathF.Max(-4f, Lift));
		_lift.Target = 0f;
		_lifted.Snap(TaskbarRenderer.LiftScale);
		_lifted.Target = 1f;
	}

	private void OnLeftButton(bool down)
	{
		if (down)
		{
			HoverAtCursor();
			if (_hover < 0)
			{
				return;
			}
			bool flag = _activatedAt != 0L && Environment.TickCount64 - _activatedAt <= 2000;
			FrontAtPress = ((flag && WindowSwitch.FrontOfAnotherApp(_activatedFrom)) ? _activatedFrom : 0);
			if (WindowSwitch.Diagnose)
			{
				nint foregroundWindow = Win32.GetForegroundWindow();
				Log.Write($"Taskbar: button down on slot {_hover}, focus news {((_activatedAt == 0L) ? "none" : $"{Environment.TickCount64 - _activatedAt} ms old")}, front now={WindowSwitch.ProcessOf(foregroundWindow)} 0x{foregroundWindow:X}, last polled front={WindowSwitch.ProcessOf(LastFront)} 0x{LastFront:X}");
			}
			_activatedAt = 0L;
			_pressed = _hover;
			_pressKey = ((_pressed < _keys.Length) ? _keys[_pressed] : null);
			_dragging = false;
			Win32.GetCursorPos(out var lpPoint);
			_pressX = (float)(lpPoint.X - _stageX) / Scale - ContentLeft;
			_pressY = (float)(lpPoint.Y - _stageY) / Scale;
			Window.CaptureMouse();
			// A tray icon is told of a press at once unless it could be dragged; then it hears of it with the release.
			_pressDeferred = Draggable(_pressed);
			if (!_pressDeferred)
			{
				Raise(_pressed, TaskbarButton.Left, down: true);
			}
		}
		else
		{
			int pressed = _pressed;
			bool dragging = _dragging;
			bool pressDeferred = _pressDeferred;
			_pressed = -1;
			_dragging = false;
			_pressDeferred = false;
			_pressKey = null;
			_slidesAtRest = false;
			OverlayWindow.ReleaseMouse();
			if (dragging)
			{
				FinishDrag(pressed);
				HoverAtCursor();
			}
			else if (pressed >= 0 && pressed == _hover)
			{
				if (pressDeferred)
				{
					Raise(pressed, TaskbarButton.Left, down: true);
				}
				Raise(pressed, TaskbarButton.Left, down: false);
			}
		}
		_labelShown = false;
		_hoverSince = double.MaxValue;
		NeedsRedraw = true;
	}

	private void OnRightButton()
	{
		HoverAtCursor();
		if (_hover >= 0)
		{
			Raise(_hover, TaskbarButton.Right, down: true);
			Raise(_hover, TaskbarButton.Right, down: false);
		}
	}

	private void Raise(int index, TaskbarButton button, bool down)
	{
		if (index >= 0 && index < _layout.Slots.Count)
		{
			this.Pressed?.Invoke(new TaskbarPress(_layout.Slots[index].Slot, button, down, SlotOnScreen(index)));
		}
	}

	public SKRectI SlotOnScreen(int index)
	{
		PlacedSlot placedSlot = _layout.Slots[index];
		SKRect sKRect = Notch();
		float num = TaskbarRenderer.ContentLeft(StageWidthDip, _layout, Scale) + placedSlot.X;
		return SKRectI.Round(new SKRect((float)_stageX + num * Scale, (float)_stageY + sKRect.Top * Scale, (float)_stageX + (num + placedSlot.Slot.Width) * Scale, (float)_stageY + sKRect.Bottom * Scale));
	}

	public void Render(TaskbarScene scene, string? label)
	{
		NeedsRedraw = false;
		if (_hidden)
		{
			return;
		}
		using GlassLease glassLease = _glass?.Lease() ?? default(GlassLease);
		Renderer.GlassBackdrop = glassLease.Picture;
		Renderer.StageOnScreen = new SKPointI(_stageX, _stageY);
		TaskbarPointer pointer = Pointer(label);
		_gpu.ClearTypeText = Renderer.SolidUnderText;
		try
		{
			_gpu.RenderFrame(delegate(SKCanvas canvas)
			{
				Renderer.Draw(canvas, Scale, StageWidthDip, StageHeightDip, scene, _layout, _width.Value, pointer);
			});
			_framesFailed = 0;
			if (_gpu.LastFrameSkipped)
			{
				NeedsRedraw = true;
			}
		}
		catch (Exception ex)
		{
			NeedsRedraw = true;
			if (_gpu.DeviceLost)
			{
				RebuildDevice();
			}
			else if (++_framesFailed == 1)
			{
				Log.Write("Taskbar frame failed, recovering: " + ex.Message);
			}
		}
		finally
		{
			Renderer.GlassBackdrop = null;
		}
	}

	// What the renderer needs of the pointer this frame: hover and press, the held icon lifted under the pointer (or
	// settling back down), every slot still sliding, what a drop would do, and a removed icon's puff.
	private TaskbarPointer Pointer(string? label)
	{
		int count = _layout.Slots.Count;
		int num = -1;
		float dragLift = 0f;
		float dragScale = 1f;
		if (_dragging && _pressed >= 0 && _pressed < count)
		{
			num = _pressed;
			dragLift = Lift;
			dragScale = TaskbarRenderer.LiftScale;
		}
		else if (_vanishing != null)
		{
			num = Array.IndexOf(_keys, _vanishing);
		}
		else if (_settling != null)
		{
			num = Array.IndexOf(_keys, _settling);
			dragLift = _lift.Value;
			dragScale = _lifted.Value;
		}
		Dictionary<int, float> dictionary = null;
		if (count > 0 && _keys.Length == count)
		{
			float contentLeft = ContentLeft;
			for (int i = 0; i < count; i++)
			{
				if (_slide.TryGetValue(_keys[i], out var value))
				{
					float num2 = value.Value - contentLeft;
					if (MathF.Abs(num2 - _layout.Slots[i].X) > 0.01f || i == num)
					{
						(dictionary ?? (dictionary = new Dictionary<int, float>()))[i] = num2;
					}
				}
			}
			if (_dragging && num >= 0)
			{
				(dictionary ?? (dictionary = new Dictionary<int, float>()))[num] = _dragX - _grab;
			}
			if (_vanishing != null && num >= 0)
			{
				dictionary?.Remove(num);
			}
			if (num >= 0 && !_dragging && _vanishing == null && (dictionary == null || !dictionary.ContainsKey(num)))
			{
				(dictionary ?? (dictionary = new Dictionary<int, float>()))[num] = _layout.Slots[num].X;
			}
		}
		bool dropRemoves = DropRemoves;
		long num3 = (Poofing ? (Environment.TickCount64 - _poofStart) : 0);
		return new TaskbarPointer(_hover, _pressed, (_dragging || _settling != null) ? null : label, LabelX())
		{
			Dragged = num,
			Moved = dictionary,
			DragLift = dragLift,
			DragScale = dragScale,
			DragRemoves = dropRemoves,
			DragHint = (dropRemoves ? Loc.T("Remove") : null),
			DropOn = ((_dragging && _dragTray && _trayWasShown && !_trayShows) ? _trayMore : (-1)),
			PoofAt = _poofAt,
			Poof = (Poofing ? MathF.Max(0.001f, (float)num3 / (float)PoofMs) : (-1f))
		};
	}

	private float LabelX()
	{
		if (_hover < 0 || _hover >= _layout.Slots.Count)
		{
			return 0f;
		}
		PlacedSlot placedSlot = _layout.Slots[_hover];
		return TaskbarRenderer.ContentLeft(StageWidthDip, _layout, Scale) + placedSlot.X + placedSlot.Slot.Width / 2f;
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
			_gpu.Recreate();
			Log.Write("Taskbar: graphics device back");
		}
		catch (Exception ex)
		{
			Log.Write("Taskbar graphics device not back yet: " + ex.Message);
		}
	}

	public void SimulateDeviceLoss()
	{
		_gpu.SimulateDeviceLoss();
	}

	public bool CheckDevice()
	{
		if (!_gpu.DeviceLost)
		{
			return false;
		}
		RebuildDevice();
		NeedsRedraw = true;
		return true;
	}

	public void Dispose()
	{
		_appBar?.Dispose();
		_glass?.Dispose();
		CapturePrivacy.Forget(Window.Handle);
		Renderer.Dispose();
		_gpu.Dispose();
		Window.Dispose();
	}
}
