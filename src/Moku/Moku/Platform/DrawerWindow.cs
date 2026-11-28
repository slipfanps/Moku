using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Moku.Platform;

internal sealed class DrawerWindow : IDisposable
{
	private const string ClassName = "MokuDrawer";

	private const int ErrorClassAlreadyExists = 1410;

	private readonly nint _hInstance;

	private static readonly nint ArrowCursor = Win32.LoadCursorW(0, 32512);

	private static readonly WndProcDelegate SharedProc = Dispatch;

	private static readonly Dictionary<nint, DrawerWindow> Living = new Dictionary<nint, DrawerWindow>();

	private static DrawerWindow? _creating;

	private static bool _classRegistered;

	private const uint WM_MOVE = 3u;

	public Func<POINT, nint>? CursorFor;

	private bool _noActivate;

	private bool _clickThrough;

	public POINT MinSize = new POINT
	{
		X = 200,
		Y = 120
	};

	private bool _tracking;

	public nint Handle { get; private set; }

	public int Width { get; private set; }

	public int Height { get; private set; }

	public uint Dpi { get; private set; } = 96u;

	public bool Visible { get; private set; }

	public POINT Cursor { get; private set; }

	public bool NoActivate
	{
		get
		{
			return _noActivate;
		}
		set
		{
			if (_noActivate != value)
			{
				_noActivate = value;
				if (Handle != 0)
				{
					long num = Win32.GetWindowLongPtrW(Handle, -20);
					num = (value ? (num | 0x8000000) : (num & -134217729));
					Win32.SetWindowLongPtrW(Handle, -20, (nint)num);
				}
			}
		}
	}

	public event Action? Paint;

	public event Action<int, int>? Resized;

	public event Action? Moved;

	public event Action<POINT, uint>? MouseMoved;

	public event Action<POINT, bool>? MouseButton;

	public event Action<POINT, int>? MouseWheel;

	public event Action<POINT>? DoubleClicked;

	public event Action? MouseLeft;

	public event Action<int>? KeyDown;

	public event Action<char>? CharTyped;

	public event Action? Closed;

	public DrawerWindow()
	{
		_hInstance = Win32.GetModuleHandleW(null);
	}

	private static nint Dispatch(nint hWnd, uint msg, nint wParam, nint lParam)
	{
		if (!Living.TryGetValue(hWnd, out DrawerWindow value))
		{
			if (_creating == null)
			{
				return Win32.DefWindowProcW(hWnd, msg, wParam, lParam);
			}
			value = _creating;
			Living[hWnd] = value;
		}
		return value.WindowProc(hWnd, msg, wParam, lParam);
	}

	public void Activate()
	{
		if (Handle != 0)
		{
			Win32.SetForegroundWindow(Handle);
		}
	}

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
			wNDCLASSEXW.lpszClassName = "MokuDrawer";
			wNDCLASSEXW.style = 8u;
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
		uint dwExStyle = (uint)(0x280088 | (NoActivate ? 134217728 : 0));
		_creating = this;
		try
		{
			Handle = Win32.CreateWindowExW(dwExStyle, "MokuDrawer", "Moku player", 2147745792u, x, y, width, height, 0, 0, _hInstance, 0);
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
	}

	public void SetClickThrough(bool value)
	{
		if (Handle != 0 && _clickThrough != value)
		{
			_clickThrough = value;
			nint windowLongPtrW = Win32.GetWindowLongPtrW(Handle, -20);
			Win32.SetWindowLongPtrW(Handle, -20, value ? (windowLongPtrW | 0x20) : (windowLongPtrW & ~(nint)32));
		}
	}

	public void SetBounds(int x, int y, int width, int height)
	{
		Width = width;
		Height = height;
		Win32.SetWindowPos(Handle, Win32.HWND_TOPMOST, x, y, width, height, 512u);
	}

	public void Show(bool visible, bool activate = true)
	{
		Visible = visible;
		if (visible)
		{
			CapturePrivacy.Apply(Handle);
		}
		activate &= !NoActivate;
		Win32.ShowWindow(Handle, visible ? (activate ? 5 : 4) : 0);
		if (visible && activate)
		{
			Win32.SetForegroundWindow(Handle);
		}
	}

	public void BeginSystemMove()
	{
		Win32.ReleaseCapture();
		Win32.SendMessageW(Handle, 161u, 2, 0);
	}

	public void BeginSystemResize(int edge)
	{
		Win32.ReleaseCapture();
		Win32.SendMessageW(Handle, 161u, edge, 0);
	}

	private nint WindowProc(nint hWnd, uint msg, nint wParam, nint lParam)
	{
		try
		{
			return HandleMessage(hWnd, msg, wParam, lParam);
		}
		catch (Exception value)
		{
			Log.Write($"Drawer window message 0x{msg:X4}: {value}");
			if (msg == 33 && _noActivate)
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
		case 131u:
			if (wParam != 0)
			{
				return 0;
			}
			break;
		case 33u:
			if (NoActivate)
			{
				return 3;
			}
			break;
		case 36u:
		{
			MINMAXINFO structure = Marshal.PtrToStructure<MINMAXINFO>(lParam);
			structure.ptMinTrackSize = MinSize;
			Marshal.StructureToPtr(structure, lParam, fDeleteOld: false);
			return 0;
		}
		case 274u:
			if ((wParam & 0xFFF0) == 61488)
			{
				return 0;
			}
			break;
		case 15u:
			this.Paint?.Invoke();
			Win32.ValidateRect(hWnd, 0);
			return 0;
		case 3u:
			this.Moved?.Invoke();
			return 0;
		case 5u:
			Width = (short)(lParam & 0xFFFF);
			Height = (short)((lParam >> 16) & 0xFFFF);
			if (Width > 0 && Height > 0)
			{
				this.Resized?.Invoke(Width, Height);
			}
			return 0;
		case 32u:
		{
			nint num = CursorFor?.Invoke(Cursor) ?? 0;
			Win32.SetCursor((num == 0) ? ArrowCursor : num);
			return 1;
		}
		case 512u:
			Cursor = Point(lParam);
			if (!_tracking)
			{
				TRACKMOUSEEVENT tRACKMOUSEEVENT = default(TRACKMOUSEEVENT);
				tRACKMOUSEEVENT.cbSize = (uint)Marshal.SizeOf<TRACKMOUSEEVENT>();
				tRACKMOUSEEVENT.dwFlags = 2u;
				tRACKMOUSEEVENT.hwndTrack = hWnd;
				TRACKMOUSEEVENT lpEventTrack = tRACKMOUSEEVENT;
				Win32.TrackMouseEvent(ref lpEventTrack);
				_tracking = true;
			}
			this.MouseMoved?.Invoke(Cursor, (uint)wParam);
			return 0;
		case 675u:
			_tracking = false;
			this.MouseLeft?.Invoke();
			return 0;
		case 515u:
			Cursor = Point(lParam);
			this.DoubleClicked?.Invoke(Cursor);
			return 0;
		case 513u:
			Cursor = Point(lParam);
			this.MouseButton?.Invoke(Cursor, arg2: true);
			return 0;
		case 514u:
			Cursor = Point(lParam);
			this.MouseButton?.Invoke(Cursor, arg2: false);
			return 0;
		case 522u:
		{
			POINT lpPoint = Point(lParam);
			Win32.ScreenToClient(hWnd, ref lpPoint);
			this.MouseWheel?.Invoke(lpPoint, (short)((wParam >> 16) & 0xFFFF));
			return 0;
		}
		case 256u:
		case 260u:
			this.KeyDown?.Invoke((int)wParam);
			return 0;
		case 258u:
			this.CharTyped?.Invoke((char)wParam);
			return 0;
		case 16u:
			this.Closed?.Invoke();
			return 0;
		case 736u:
		{
			Dpi = (uint)(wParam & 0xFFFF);
			RECT rECT = Marshal.PtrToStructure<RECT>(lParam);
			Win32.SetWindowPos(hWnd, 0, rECT.Left, rECT.Top, rECT.Width, rECT.Height, 20u);
			return 0;
		}
		}
		return Win32.DefWindowProcW(hWnd, msg, wParam, lParam);
	}

	private static POINT Point(nint lParam)
	{
		POINT result = default(POINT);
		result.X = (short)(lParam & 0xFFFF);
		result.Y = (short)((lParam >> 16) & 0xFFFF);
		return result;
	}

	public void Dispose()
	{
		if (Handle != 0)
		{
			Living.Remove(Handle);
			CapturePrivacy.Forget(Handle);
			Win32.DestroyWindow(Handle);
		}
		Handle = 0;
	}

	public static void ApplyCapturePrivacy()
	{
		foreach (nint key in Living.Keys)
		{
			CapturePrivacy.Apply(key);
		}
	}
}
