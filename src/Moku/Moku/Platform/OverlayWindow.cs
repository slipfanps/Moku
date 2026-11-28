using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using Moku.Core.Rules;
using Moku.Core.Taskbar;

namespace Moku.Platform;

internal sealed class OverlayWindow : IDisposable
{
	private const string ClassName = "Moku.Overlay";

	private const int ErrorClassAlreadyExists = 1410;

	private static readonly WndProcDelegate SharedProc = Dispatch;

	private static readonly Dictionary<nint, OverlayWindow> Living = new Dictionary<nint, OverlayWindow>();

	private static OverlayWindow? _creating;

	private static bool _classRegistered;

	private readonly nint _hInstance;

	private bool _trackingMouse;

	private bool _clickThrough = true;

	public Func<int, int, bool>? IsInteractive;

	private static readonly nint ArrowCursor = Win32.LoadCursorW(0, 32512);

	private static readonly nint HandCursor = Win32.LoadCursorW(0, 32649);

	private const uint WM_NCDESTROY = 130u;

	private const int MaxWindowsAbove = 64;

	private nint _raisedOver;

	private long _raisesSince;

	private int _raises;

	private const int MaxRaisesPerBar = 20;

	private const int RaiseWindowSeconds = 60;

	private const nint MK_LBUTTON = 1;

	private const nint SC_MINIMIZE = 61472;

	private const nint SIZE_MINIMIZED = 1;

	private sealed class PreciseTimerSlot
	{
		public nint Handle;

		~PreciseTimerSlot()
		{
			nint handle = Interlocked.Exchange(ref Handle, 0);
			if (handle != 0)
			{
				Win32.CloseHandle(handle);
			}
		}
	}

	private static readonly object PreciseTimerGate = new object();

	private static readonly List<PreciseTimerSlot> PreciseTimerSlots = new List<PreciseTimerSlot>();

	[ThreadStatic]
	private static PreciseTimerSlot? _preciseTimerSlot;

	[ThreadStatic]
	private static nint[]? _preciseTimerHandles;

	[ThreadStatic]
	private static bool _preciseTimerTried;

	public nint Handle { get; private set; }

	public int Width { get; private set; }

	public int Height { get; private set; }

	public uint Dpi { get; private set; } = 96u;

	public float Scale => (float)Dpi / 96f;

	public POINT CursorClient { get; private set; }

	public bool MouseInside { get; private set; }

	public bool ButtonHeld { get; private set; }

	public Action? CloseRequested { get; set; }

	public uint AppBarMessage { get; set; }

	public bool QuitOnDestroy { get; set; } = true;

	public Func<int, int, bool>? HitTest { get; set; }

	public bool IsClickThrough => _clickThrough;

	public event Action? MouseMoved;

	public event Action? MouseLeft;

	public event Action<bool>? MouseButton;

	public event Action<nint>? ActivatingFrom;

	public event Action? RightClicked;

	public event Action? CaptureLost;

	public event Action<int>? MouseWheel;

	public event Action<int>? MouseHWheel;

	public event Action? Closed;

	public event Action? DisplayChanged;

	public event Action? WallpaperChanged;

	public event Action<uint>? DpiChanged;

	public event Action<uint>? TrayMessage;

	public event Action? TaskbarCreated;

	public event Action? PowerChanged;

	public event Action? SessionEnding;

	public event Action? Woken;

	public event Action<int>? Hotkey;

	public event Action? ClipboardChanged;

	public event Action<int, nint>? AppBarNotified;

	public OverlayWindow()
	{
		_hInstance = Win32.GetModuleHandleW(null);
	}

	private static nint Dispatch(nint hWnd, uint msg, nint wParam, nint lParam)
	{
		if (!Living.TryGetValue(hWnd, out OverlayWindow value))
		{
			if (_creating == null)
			{
				return Win32.DefWindowProcW(hWnd, msg, wParam, lParam);
			}
			value = _creating;
			Living[hWnd] = value;
		}
		nint result = value.WindowProc(hWnd, msg, wParam, lParam);
		if (msg == 130)
		{
			Living.Remove(hWnd);
		}
		return result;
	}

	// The window's name, as assistive technology and Alt+Tab-style tools read it (WCAG 4.1.2): "Moku island",
	// "Moku taskbar", and so on, rather than one "Moku" for every surface. The text inside is drawn with
	// Skia and is not exposed further.
	public string Title { get; init; } = "Moku";

	public void Create(int x, int y, int width, int height)
	{
		Width = width;
		Height = height;
		if (!_classRegistered)
		{
			WNDCLASSEXW wNDCLASSEXW = default(WNDCLASSEXW);
			wNDCLASSEXW.cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>();
			wNDCLASSEXW.lpfnWndProc = Marshal.GetFunctionPointerForDelegate(SharedProc);
			wNDCLASSEXW.hInstance = _hInstance;
			wNDCLASSEXW.lpszClassName = "Moku.Overlay";
			wNDCLASSEXW.hCursor = ArrowCursor;
			WNDCLASSEXW lpwcx = wNDCLASSEXW;
			if (Win32.RegisterClassExW(ref lpwcx) == 0)
			{
				int lastWin32Error = Marshal.GetLastWin32Error();
				if (lastWin32Error != 1410)
				{
					throw new InvalidOperationException($"RegisterClassEx failed: {lastWin32Error}");
				}
			}
			_classRegistered = true;
		}
		_creating = this;
		try
		{
			Handle = Win32.CreateWindowExW(136839336u, "Moku.Overlay", Title, 2147483648u, x, y, width, height, 0, 0, _hInstance, 0);
		}
		finally
		{
			_creating = null;
		}
		if (Handle == 0)
		{
			throw new InvalidOperationException($"CreateWindowEx failed: {Marshal.GetLastWin32Error()}");
		}
		Living[Handle] = this;
		Win32.SetLayeredWindowAttributes(Handle, 0u, byte.MaxValue, 2u);
		int value = 1;
		Win32.DwmSetWindowAttribute(Handle, 33u, ref value, 4);
		Dpi = Win32.GetDpiForWindow(Handle);
		Win32.ApplyAppIcon(Handle);
		Win32.ShowWindow(Handle, 4);
	}

	public void SetBounds(int x, int y, int width, int height)
	{
		Width = width;
		Height = height;
		Win32.SetWindowPos(Handle, Win32.HWND_TOPMOST, x, y, width, height, 528u);
	}

	public void RestoreTopmost()
	{
		Win32.SetWindowPos(Handle, Win32.HWND_TOPMOST, 0, 0, 0, 0, 531u);
	}

	public bool Buried(int fullscreenAppPid = 0)
	{
		if (!Win32.GetWindowRect(Handle, out var lpRect))
		{
			return false;
		}
		nint window = Win32.GetWindow(Handle, 3u);
		int num = 0;
		while (window != 0 && num < 64)
		{
			if (Win32.IsWindowVisible(window))
			{
				num++;
				bool flag = (Win32.GetWindowLongPtrW(window, -20) & 8) != 0;
				bool flag2 = flag && IsTopBarOver(window, lpRect);
				bool fullscreenAppOverIsland = flag && !flag2 && IsAppWindowOver(window, lpRect, fullscreenAppPid);
				if (IslandOnTop.Buries(flag, flag2, fullscreenAppOverIsland) && (!flag || MayRaiseAbove(window)))
				{
					return true;
				}
			}
			window = Win32.GetWindow(window, 3u);
		}
		return false;
	}

	private static bool IsAppWindowOver(nint window, RECT mine, int pid)
	{
		if (pid == 0 || !Win32.GetWindowRect(window, out var lpRect))
		{
			return false;
		}
		if (lpRect.Right <= mine.Left || lpRect.Left >= mine.Right || lpRect.Bottom <= mine.Top || lpRect.Top >= mine.Bottom)
		{
			return false;
		}
		Win32.GetWindowThreadProcessId(window, out var processId);
		if (processId != (uint)pid || processId == (uint)Environment.ProcessId)
		{
			return false;
		}
		if (Win32.DwmGetWindowAttribute(window, 14u, out var value, 4) == 0)
		{
			return value == 0;
		}
		return true;
	}

	private static bool IsTopBarOver(nint window, RECT mine)
	{
		if (!Win32.GetWindowRect(window, out var lpRect))
		{
			return false;
		}
		if (lpRect.Right <= mine.Left || lpRect.Left >= mine.Right || lpRect.Bottom <= mine.Top || lpRect.Top >= mine.Bottom)
		{
			return false;
		}
		Win32.GetWindowThreadProcessId(window, out var processId);
		if (processId == (uint)Environment.ProcessId)
		{
			return false;
		}
		if (Win32.DwmGetWindowAttribute(window, 14u, out var value, 4) == 0 && value != 0)
		{
			return false;
		}
		bool flag;
		switch (ClassOf(window))
		{
		case "tooltips_class32":
		case "#32768":
		case "Shell_TrayWnd":
		case "Shell_SecondaryTrayWnd":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return false;
		}
		MONITORINFO mONITORINFO = default(MONITORINFO);
		mONITORINFO.cbSize = (uint)Marshal.SizeOf<MONITORINFO>();
		MONITORINFO lpmi = mONITORINFO;
		if (!Win32.GetMonitorInfoW(Win32.MonitorFromWindow(window, 2u), ref lpmi))
		{
			return false;
		}
		return RivalBar.IsBar(lpRect.Width, lpRect.Height, lpmi.rcMonitor.Width, lpmi.rcMonitor.Height);
	}

	public bool HiddenFromCaptureBelow(RECT area)
	{
		nint window = Win32.GetWindow(Handle, 2u);
		int num = 0;
		while (window != 0 && num < 64)
		{
			if (Win32.IsWindowVisible(window) && Win32.GetWindowRect(window, out var lpRect) && lpRect.Right > area.Left && lpRect.Left < area.Right && lpRect.Bottom > area.Top && lpRect.Top < area.Bottom)
			{
				num++;
				Win32.GetWindowThreadProcessId(window, out var processId);
				if (processId != (uint)Environment.ProcessId && (Win32.DwmGetWindowAttribute(window, 14u, out var value, 4) != 0 || value == 0))
				{
					if (Win32.GetWindowDisplayAffinity(window, out var affinity))
					{
						return affinity != 0;
					}
					return false;
				}
			}
			window = Win32.GetWindow(window, 2u);
		}
		return false;
	}

	private static string ClassOf(nint window)
	{
		char[] array = new char[64];
		int classNameW = Win32.GetClassNameW(window, array, array.Length);
		if (classNameW <= 0)
		{
			return "";
		}
		return new string(array, 0, classNameW);
	}

	private bool MayRaiseAbove(nint bar)
	{
		long tickCount = Environment.TickCount64;
		if (bar != _raisedOver || tickCount - _raisesSince > 60000)
		{
			_raisedOver = bar;
			_raisesSince = tickCount;
			_raises = 0;
		}
		if (_raises >= 20)
		{
			return false;
		}
		if (++_raises == 20)
		{
			Log.Write("An always-on-top window (" + ClassOf(bar) + ") keeps coming back over the island; leaving it there for a while.");
		}
		return true;
	}

	public void Show(bool visible)
	{
		Win32.ShowWindow(Handle, visible ? 4 : 0);
	}

	public void Wake()
	{
		Win32.PostMessageW(Handle, 32769u, 0, 0);
	}

	public void SetClickThrough(bool value)
	{
		if (Handle != 0 && _clickThrough != value)
		{
			_clickThrough = value;
			nint windowLongPtrW = Win32.GetWindowLongPtrW(Handle, -20);
			nint dwNewLong = (value ? (windowLongPtrW | 0x20) : (windowLongPtrW & ~(nint)32));
			Win32.SetWindowLongPtrW(Handle, -20, dwNewLong);
		}
	}

	public void AllowActivation()
	{
		nint windowLongPtrW = Win32.GetWindowLongPtrW(Handle, -20);
		Win32.SetWindowLongPtrW(Handle, -20, windowLongPtrW & ~(nint)134217728);
	}

	public void CaptureMouse()
	{
		Win32.SetCapture(Handle);
	}

	public static void ReleaseMouse()
	{
		Win32.ReleaseCapture();
	}

	private nint WindowProc(nint hWnd, uint msg, nint wParam, nint lParam)
	{
		try
		{
			return HandleMessage(hWnd, msg, wParam, lParam);
		}
		catch (Exception value)
		{
			Log.Write($"Island window message 0x{msg:X4}: {value}");
			if (msg == 33)
			{
				return 3;
			}
			return Win32.DefWindowProcW(hWnd, msg, wParam, lParam);
		}
	}

	private nint HandleMessage(nint hWnd, uint msg, nint wParam, nint lParam)
	{
		switch (msg)
		{
		case 132u:
		{
			if (HitTest == null)
			{
				return 1;
			}
			POINT pOINT = default(POINT);
			pOINT.X = (short)(lParam & 0xFFFF);
			pOINT.Y = (short)((lParam >> 16) & 0xFFFF);
			POINT lpPoint = pOINT;
			Win32.ScreenToClient(hWnd, ref lpPoint);
			return HitTest(lpPoint.X, lpPoint.Y) ? 1 : (-1);
		}
		case 32u:
		{
			POINT cursorClient = CursorClient;
			Func<int, int, bool>? isInteractive = IsInteractive;
			Win32.SetCursor((isInteractive != null && isInteractive(cursorClient.X, cursorClient.Y)) ? HandCursor : ArrowCursor);
			return 1;
		}
		case 512u:
			CursorClient = new POINT
			{
				X = (short)(lParam & 0xFFFF),
				Y = (short)((lParam >> 16) & 0xFFFF)
			};
			ButtonHeld = (wParam & 1) != 0;
			MouseInside = true;
			if (!_trackingMouse)
			{
				TRACKMOUSEEVENT tRACKMOUSEEVENT = default(TRACKMOUSEEVENT);
				tRACKMOUSEEVENT.cbSize = (uint)Marshal.SizeOf<TRACKMOUSEEVENT>();
				tRACKMOUSEEVENT.dwFlags = 2u;
				tRACKMOUSEEVENT.hwndTrack = hWnd;
				TRACKMOUSEEVENT lpEventTrack = tRACKMOUSEEVENT;
				Win32.TrackMouseEvent(ref lpEventTrack);
				_trackingMouse = true;
			}
			this.MouseMoved?.Invoke();
			return 0;
		case 675u:
			_trackingMouse = false;
			MouseInside = false;
			this.MouseLeft?.Invoke();
			return 0;
		case 533u:
			this.CaptureLost?.Invoke();
			return 0;
		case 33u:
			this.ActivatingFrom?.Invoke(Win32.GetForegroundWindow());
			return Win32.DefWindowProcW(hWnd, msg, wParam, lParam);
		case 513u:
			this.MouseButton?.Invoke(obj: true);
			return 0;
		case 514u:
			this.MouseButton?.Invoke(obj: false);
			return 0;
		case 517u:
			this.RightClicked?.Invoke();
			return 0;
		case 522u:
			this.MouseWheel?.Invoke((short)((wParam >> 16) & 0xFFFF));
			return 0;
		case 526u:
			this.MouseHWheel?.Invoke((short)((wParam >> 16) & 0xFFFF));
			return 0;
		case 32769u:
			this.Woken?.Invoke();
			return 0;
		case 32770u:
			this.TrayMessage?.Invoke((uint)(lParam & 0xFFFF));
			return 0;
		case 274u:
			if ((wParam & 0xFFF0) == 61472)
			{
				return 0;
			}
			break;
		case 5u:
			if (wParam == 1)
			{
				Win32.ShowWindowAsync(hWnd, 4);
				return 0;
			}
			break;
		case 736u:
			Dpi = (uint)(wParam & 0xFFFF);
			this.DpiChanged?.Invoke(Dpi);
			return 0;
		case 126u:
			this.DisplayChanged?.Invoke();
			return 0;
		case 26u:
			if ((long)wParam == 20)
			{
				this.WallpaperChanged?.Invoke();
			}
			break;
		case 536u:
			this.PowerChanged?.Invoke();
			return 1;
		case 22u:
			if (wParam != 0)
			{
				this.SessionEnding?.Invoke();
			}
			return 0;
		case 16u:
		{
			Action closeRequested = CloseRequested;
			if (closeRequested != null)
			{
				closeRequested();
			}
			else
			{
				Win32.DestroyWindow(hWnd);
			}
			return 0;
		}
		case 786u:
			this.Hotkey?.Invoke((int)wParam);
			return 0;
		case 797u:
			this.ClipboardChanged?.Invoke();
			return 0;
		case 2u:
			this.Closed?.Invoke();
			if (QuitOnDestroy)
			{
				Win32.PostQuitMessage(0);
			}
			return 0;
		}
		if (msg == TrayIcon.TaskbarCreatedMessage)
		{
			this.TaskbarCreated?.Invoke();
			return 0;
		}
		if (AppBarMessage != 0 && msg == AppBarMessage)
		{
			this.AppBarNotified?.Invoke((int)wParam, lParam);
			return 0;
		}
		return Win32.DefWindowProcW(hWnd, msg, wParam, lParam);
	}

	public bool PumpMessages()
	{
		MSG lpMsg;
		while (Win32.PeekMessageW(out lpMsg, 0, 0u, 0u, 1u))
		{
			if (lpMsg.message == 18)
			{
				return false;
			}
			Win32.TranslateMessage(ref lpMsg);
			Win32.DispatchMessageW(ref lpMsg);
		}
		return true;
	}

	public static uint WaitForInputOrHandles(nint[] handles, uint timeoutMs)
	{
		return Win32.MsgWaitForMultipleObjectsEx((uint)handles.Length, handles, timeoutMs, 1279u, 0u);
	}

	public static uint WaitForInputOrTime(double milliseconds)
	{
		if (milliseconds <= 0.5)
		{
			return WaitForInputOrHandles(Array.Empty<nint>(), 0u);
		}
		PreciseTimerSlot? slot = _preciseTimerSlot;
		if (!_preciseTimerTried)
		{
			_preciseTimerTried = true;
			nint created = Win32.CreateWaitableTimerExW(0, 0, 2u, 2031619u);
			if (created != 0)
			{
				slot = new PreciseTimerSlot
				{
					Handle = created
				};
				_preciseTimerSlot = slot;
				lock (PreciseTimerGate)
				{
					PreciseTimerSlots.Add(slot);
				}
			}
		}
		nint timer = ((slot != null) ? Volatile.Read(ref slot.Handle) : 0);
		uint num = (uint)Math.Ceiling(milliseconds);
		if (timer == 0)
		{
			return WaitForInputOrHandles(Array.Empty<nint>(), num);
		}
		long lpDueTime = -(long)(milliseconds * 10000.0);
		if (!Win32.SetWaitableTimer(timer, ref lpDueTime, 0, 0, 0, fResume: false))
		{
			return WaitForInputOrHandles(Array.Empty<nint>(), num);
		}
		nint[] handles = _preciseTimerHandles ?? (_preciseTimerHandles = new nint[1]);
		handles[0] = timer;
		return WaitForInputOrHandles(handles, num + 50);
	}

	public static void ReleasePreciseTimers()
	{
		lock (PreciseTimerGate)
		{
			foreach (PreciseTimerSlot slot in PreciseTimerSlots)
			{
				nint handle = Interlocked.Exchange(ref slot.Handle, 0);
				if (handle != 0)
				{
					Win32.CloseHandle(handle);
				}
				GC.SuppressFinalize(slot);
			}
			PreciseTimerSlots.Clear();
		}
	}

	public void Dispose()
	{
		if (Handle != 0)
		{
			nint handle = Handle;
			Win32.DestroyWindow(handle);
			if (Living.TryGetValue(handle, out OverlayWindow value) && value == this)
			{
				Living.Remove(handle);
			}
			Handle = 0;
		}
	}
}
