using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace Moku.Platform;

internal static class Win32
{
	public struct CURSORINFO
	{
		public uint cbSize;

		public uint flags;

		public nint hCursor;

		public POINT ptScreenPos;
	}

	public delegate bool MonitorEnumProc(nint hMonitor, nint hdc, ref RECT clip, nint data);

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	public struct NOTIFYICONDATAW
	{
		public uint cbSize;

		public nint hWnd;

		public uint uID;

		public uint uFlags;

		public uint uCallbackMessage;

		public nint hIcon;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
		public string szTip;

		public uint dwState;

		public uint dwStateMask;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
		public string szInfo;

		public uint uVersion;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
		public string szInfoTitle;

		public uint dwInfoFlags;

		public Guid guidItem;

		public nint hBalloonIcon;
	}

	public struct ICONINFO
	{
		public bool fIcon;

		public uint xHotspot;

		public uint yHotspot;

		public nint hbmMask;

		public nint hbmColor;
	}

	public struct BITMAPINFOHEADER
	{
		public uint biSize;

		public int biWidth;

		public int biHeight;

		public ushort biPlanes;

		public ushort biBitCount;

		public uint biCompression;

		public uint biSizeImage;

		public int biXPelsPerMeter;

		public int biYPelsPerMeter;

		public uint biClrUsed;

		public uint biClrImportant;
	}

	public delegate void WinEventProc(nint hWinEventHook, uint eventType, nint hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

	public delegate bool EnumWindowsProc(nint hWnd, nint lParam);

	public const uint WS_POPUP = 2147483648u;

	public const uint WS_EX_TOPMOST = 8u;

	public const uint WS_EX_TRANSPARENT = 32u;

	public const uint WS_EX_TOOLWINDOW = 128u;

	public const uint WS_EX_NOACTIVATE = 134217728u;

	public const uint WS_EX_LAYERED = 524288u;

	public const uint WS_EX_NOREDIRECTIONBITMAP = 2097152u;

	public const uint WM_DESTROY = 2u;

	public const uint WM_SIZE = 5u;

	public const uint WM_SETFOCUS = 7u;

	public const uint WM_KILLFOCUS = 8u;

	public const uint WM_PAINT = 15u;

	public const uint WM_KEYDOWN = 256u;

	public const uint WM_KEYUP = 257u;

	public const uint WM_CHAR = 258u;

	public const uint WM_SYSKEYDOWN = 260u;

	public const uint WM_SYSKEYUP = 261u;

	public const uint WM_CLOSE = 16u;

	public const uint WM_ENDSESSION = 22u;

	public const uint WM_SETICON = 128u;

	public const nint ICON_SMALL = 0;

	public const nint ICON_BIG = 1;

	public const uint WM_QUIT = 18u;

	public const uint WM_SETTINGCHANGE = 26u;

	public const uint SPI_SETDESKWALLPAPER = 20u;

	public const uint WM_DISPLAYCHANGE = 126u;

	public const uint WM_NCHITTEST = 132u;

	public const uint WM_SETCURSOR = 32u;

	public const uint WM_MOUSEMOVE = 512u;

	public const int IDC_ARROW = 32512;

	public const int IDC_HAND = 32649;

	public const int IDC_IBEAM = 32513;

	public const int IDC_SIZENWSE = 32642;

	public const int IDC_SIZENESW = 32643;

	public const int IDC_SIZEWE = 32644;

	public const int IDC_SIZENS = 32645;

	public const int IDC_SIZEALL = 32646;

	public const uint WM_LBUTTONDOWN = 513u;

	public const uint WM_LBUTTONDBLCLK = 515u;

	public const uint WM_LBUTTONUP = 514u;

	public const uint WM_RBUTTONUP = 517u;

	public const uint WM_MOUSEWHEEL = 522u;

	public const uint WM_MOUSEHWHEEL = 526u;

	public const uint WM_CAPTURECHANGED = 533u;

	public const uint WM_MOUSELEAVE = 675u;

	public const uint WM_DPICHANGED = 736u;

	public const uint WM_POWERBROADCAST = 536u;

	public const uint WM_HOTKEY = 786u;

	public const uint WM_APP_WAKE = 32769u;

	public const uint WM_APP_TRAY = 32770u;

	public const uint WM_NCCALCSIZE = 131u;

	public const uint WM_GETMINMAXINFO = 36u;

	public const uint WM_NCLBUTTONDOWN = 161u;

	public const int HTTRANSPARENT = -1;

	public const int HTCAPTION = 2;

	public const int HTCLIENT = 1;

	public const uint TME_LEAVE = 2u;

	public const int SW_HIDE = 0;

	public const int SW_SHOW = 5;

	public const int SW_SHOWNOACTIVATE = 4;

	public static readonly nint HWND_TOPMOST = -1;

	public const uint SWP_NOSIZE = 1u;

	public const uint SWP_NOMOVE = 2u;

	public const uint SWP_NOACTIVATE = 16u;

	public const uint SWP_NOZORDER = 4u;

	public const uint SWP_FRAMECHANGED = 32u;

	public const uint SWP_NOOWNERZORDER = 512u;

	public const uint MONITOR_DEFAULTTOPRIMARY = 1u;

	public const uint MONITOR_DEFAULTTONEAREST = 2u;

	public const uint MONITORINFOF_PRIMARY = 1u;

	public static readonly nint DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = -4;

	public const uint QS_ALLINPUT = 1279u;

	public const uint INFINITE = uint.MaxValue;

	public const uint PM_REMOVE = 1u;

	public const int GWL_EXSTYLE = -20;

	public const int GWL_STYLE = -16;

	public const uint WS_SIZEBOX = 262144u;

	public const uint WM_SYSCOMMAND = 274u;

	public const int SC_MAXIMIZE = 61488;

	public const uint CS_DBLCLKS = 8u;

	public const int MDT_EFFECTIVE_DPI = 0;

	public const uint DWMWA_WINDOW_CORNER_PREFERENCE = 33u;

	public const int DWMWCP_DONOTROUND = 1;

	public const uint LWA_ALPHA = 2u;

	public const uint WAIT_OBJECT_0 = 0u;

	public const uint WM_CANCELMODE = 31u;

	public const uint WM_MOUSEACTIVATE = 33u;

	public const int MA_NOACTIVATE = 3;

	public const uint CURSOR_SHOWING = 1u;

	public const uint WDA_EXCLUDEFROMCAPTURE = 17u;

	public const int VK_LBUTTON = 1;

	public const int VK_CAPITAL = 20;

	public const int VK_NUMLOCK = 144;

	public const int VK_SCROLL = 145;

	public const uint GA_ROOT = 2u;

	public const uint CREATE_WAITABLE_TIMER_HIGH_RESOLUTION = 2u;

	public const uint TIMER_ALL_ACCESS = 2031619u;

	public const uint PROCESS_QUERY_LIMITED_INFORMATION = 4096u;

	public const uint NIM_ADD = 0u;

	public const uint NIM_MODIFY = 1u;

	public const uint NIM_DELETE = 2u;

	public const uint NIF_MESSAGE = 1u;

	public const uint NIF_ICON = 2u;

	public const uint NIF_TIP = 4u;

	public const uint NIF_GUID = 32u;

	public const uint MF_STRING = 0u;

	public const uint MF_SEPARATOR = 2048u;

	public const uint MF_CHECKED = 8u;

	public const uint MF_GRAYED = 1u;

	public const uint TPM_RIGHTBUTTON = 2u;

	public const uint TPM_RETURNCMD = 256u;

	public const uint WM_LBUTTONUP_TRAY = 514u;

	public const uint WM_RBUTTONUP_TRAY = 517u;

	public const uint WM_CONTEXTMENU = 123u;

	private static nint _appIconLarge;

	private static nint _appIconSmall;

	public const uint EVENT_SYSTEM_FOREGROUND = 3u;

	public const uint EVENT_SYSTEM_MINIMIZEEND = 23u;

	public const uint WINEVENT_OUTOFCONTEXT = 0u;

	public const uint WINEVENT_SKIPOWNPROCESS = 2u;

	public const uint DWMWA_CLOAKED = 14u;

	public const int QUNS_NOT_PRESENT = 1;

	public const int QUNS_BUSY = 2;

	public const int QUNS_RUNNING_D3D_FULL_SCREEN = 3;

	public const int QUNS_PRESENTATION_MODE = 4;

	public const int QUNS_ACCEPTS_NOTIFICATIONS = 5;

	public const int QUNS_QUIET_TIME = 6;

	public const int QUNS_APP = 7;

	public const uint GW_HWNDPREV = 3u;

	public const uint GW_HWNDNEXT = 2u;

	private const int ENUM_CURRENT_SETTINGS = -1;

	public const uint WM_CLIPBOARDUPDATE = 797u;

	public const uint MOD_NOREPEAT = 16384u;

	public const uint CF_UNICODETEXT = 13u;

	public const uint CF_DIB = 8u;

	public const uint CF_HDROP = 15u;

	public const uint CF_DIBV5 = 17u;

	public const uint PDH_FMT_DOUBLE = 512u;

	public const uint PDH_MORE_DATA = 2147485650u;

	private const uint PDH_CSTATUS_VALID_DATA = 0u;

	private const uint PDH_CSTATUS_NEW_DATA = 1u;

	[DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	public static extern ushort RegisterClassExW(ref WNDCLASSEXW lpwcx);

	[DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	public static extern nint CreateWindowExW(uint dwExStyle, [MarshalAs(UnmanagedType.LPWStr)] string lpClassName, [MarshalAs(UnmanagedType.LPWStr)] string? lpWindowName, uint dwStyle, int x, int y, int nWidth, int nHeight, nint hWndParent, nint hMenu, nint hInstance, nint lpParam);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	public static extern nint DefWindowProcW(nint hWnd, uint msg, nint wParam, nint lParam);

	[DllImport("user32.dll")]
	public static extern bool DestroyWindow(nint hWnd);

	[DllImport("user32.dll")]
	public static extern bool ShowWindow(nint hWnd, int nCmdShow);

	[DllImport("user32.dll")]
	public static extern bool SetWindowPos(nint hWnd, nint hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

	[DllImport("user32.dll")]
	public static extern bool SetLayeredWindowAttributes(nint hWnd, uint crKey, byte bAlpha, uint dwFlags);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	public static extern bool PeekMessageW(out MSG lpMsg, nint hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);

	[DllImport("user32.dll")]
	public static extern bool TranslateMessage(ref MSG lpMsg);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	public static extern nint DispatchMessageW(ref MSG lpMsg);

	[DllImport("user32.dll")]
	public static extern void PostQuitMessage(int nExitCode);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	public static extern bool PostMessageW(nint hWnd, uint msg, nint wParam, nint lParam);

	[DllImport("kernel32.dll", SetLastError = true)]
	public static extern uint WaitForSingleObject(nint hHandle, uint dwMilliseconds);

	[DllImport("user32.dll")]
	public static extern bool GetCursorPos(out POINT lpPoint);

	[DllImport("user32.dll")]
	public static extern bool GetClipCursor(out RECT lpRect);

	[DllImport("user32.dll", SetLastError = true)]
	public static extern bool GetCursorInfo(ref CURSORINFO pci);

	public static bool CursorShowing()
	{
		CURSORINFO cURSORINFO = default(CURSORINFO);
		cURSORINFO.cbSize = (uint)Marshal.SizeOf<CURSORINFO>();
		CURSORINFO pci = cURSORINFO;
		if (!GetCursorInfo(ref pci))
		{
			return true;
		}
		if ((pci.flags & 1) != 0)
		{
			return pci.hCursor != 0;
		}
		return false;
	}

	[DllImport("user32.dll", SetLastError = true)]
	public static extern nint LoadCursorW(nint hInstance, nint lpCursorName);

	[DllImport("user32.dll")]
	public static extern nint SetCursor(nint hCursor);

	[DllImport("user32.dll")]
	public static extern bool ValidateRect(nint hWnd, nint lpRect);

	[DllImport("user32.dll")]
	public static extern nint SetFocus(nint hWnd);

	[DllImport("user32.dll")]
	public static extern nint GetFocus();

	[DllImport("user32.dll", SetLastError = true)]
	public static extern bool SetWindowDisplayAffinity(nint hWnd, uint affinity);

	[DllImport("user32.dll")]
	public static extern bool ShowWindowAsync(nint hWnd, int nCmdShow);

	[DllImport("user32.dll")]
	public static extern short GetAsyncKeyState(int vKey);

	[DllImport("user32.dll")]
	public static extern short GetKeyState(int vKey);

	[DllImport("user32.dll")]
	public static extern bool ScreenToClient(nint hWnd, ref POINT lpPoint);

	[DllImport("user32.dll")]
	public static extern bool TrackMouseEvent(ref TRACKMOUSEEVENT lpEventTrack);

	[DllImport("user32.dll")]
	public static extern nint MonitorFromPoint(POINT pt, uint dwFlags);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	public static extern bool GetMonitorInfoW(nint hMonitor, ref MONITORINFO lpmi);

	[DllImport("user32.dll")]
	public static extern bool EnumDisplayMonitors(nint hdc, nint clip, MonitorEnumProc proc, nint data);

	[DllImport("user32.dll")]
	public static extern bool SetProcessDpiAwarenessContext(nint value);

	[DllImport("user32.dll")]
	public static extern nint WindowFromPoint(POINT point);

	[DllImport("user32.dll")]
	public static extern nint GetAncestor(nint hwnd, uint flags);

	[DllImport("user32.dll")]
	public static extern uint GetDpiForWindow(nint hwnd);

	[DllImport("shcore.dll")]
	public static extern int GetDpiForMonitor(nint monitor, int dpiType, out uint dpiX, out uint dpiY);

	[DllImport("user32.dll", SetLastError = true)]
	public static extern nint GetWindowLongPtrW(nint hWnd, int nIndex);

	[DllImport("user32.dll", SetLastError = true)]
	public static extern nint SetWindowLongPtrW(nint hWnd, int nIndex, nint dwNewLong);

	[DllImport("user32.dll")]
	public static extern nint SetCapture(nint hWnd);

	[DllImport("user32.dll")]
	public static extern bool ReleaseCapture();

	[DllImport("user32.dll")]
	public static extern uint MsgWaitForMultipleObjectsEx(uint nCount, nint[] pHandles, uint dwMilliseconds, uint dwWakeMask, uint dwFlags);

	[DllImport("kernel32.dll", SetLastError = true)]
	public static extern nint CreateWaitableTimerExW(nint lpTimerAttributes, nint lpTimerName, uint dwFlags, uint dwDesiredAccess);

	[DllImport("kernel32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool SetWaitableTimer(nint hTimer, ref long lpDueTime, int lPeriod, nint pfnCompletionRoutine, nint lpArgToCompletionRoutine, [MarshalAs(UnmanagedType.Bool)] bool fResume);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	public static extern nint GetModuleHandleW(string? lpModuleName);

	[DllImport("kernel32.dll", SetLastError = true)]
	public static extern bool CloseHandle(nint hObject);

	[DllImport("kernel32.dll", SetLastError = true)]
	public static extern nint OpenProcess(uint access, bool inheritHandle, uint processId);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	public static extern bool QueryFullProcessImageNameW(nint process, uint flags, [Out] char[] exeName, ref uint size);

	[DllImport("kernel32.dll")]
	public static extern nint GetCurrentProcess();

	[DllImport("kernel32.dll")]
	public static extern bool TerminateProcess(nint process, uint exitCode);

	[DllImport("psapi.dll")]
	public static extern bool EmptyWorkingSet(nint hProcess);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	public static extern int MessageBoxW(nint hWnd, [MarshalAs(UnmanagedType.LPWStr)] string text, [MarshalAs(UnmanagedType.LPWStr)] string caption, uint type);

	[DllImport("dcomp.dll", ExactSpelling = true)]
	public static extern int DCompositionCreateDevice2(nint renderingDevice, in Guid iid, out nint compositionDevice);

	[DllImport("dwmapi.dll")]
	public static extern int DwmSetWindowAttribute(nint hWnd, uint attribute, ref int value, int size);

	public static List<MONITORINFO> GetMonitors()
	{
		List<MONITORINFO> list = new List<MONITORINFO>();
		EnumDisplayMonitors(0, 0, delegate(nint handle, nint _, ref RECT _, nint _)
		{
			MONITORINFO mONITORINFO = default(MONITORINFO);
			mONITORINFO.cbSize = (uint)Marshal.SizeOf<MONITORINFO>();
			MONITORINFO lpmi = mONITORINFO;
			if (GetMonitorInfoW(handle, ref lpmi))
			{
				list.Add(lpmi);
			}
			return true;
		}, 0);
		list.Sort((MONITORINFO a, MONITORINFO b) => a.rcMonitor.Left.CompareTo(b.rcMonitor.Left));
		return list;
	}

	public static nint MonitorFromInfo(in MONITORINFO info)
	{
		POINT pt = default(POINT);
		pt.X = info.rcMonitor.Left + info.rcMonitor.Width / 2;
		pt.Y = info.rcMonitor.Top + info.rcMonitor.Height / 2;
		return MonitorFromPoint(pt, 2u);
	}

	public static uint DpiForMonitor(in MONITORINFO info, uint fallback = 96u)
	{
		nint num = MonitorFromInfo(in info);
		if (num != 0 && GetDpiForMonitor(num, 0, out var dpiX, out var _) == 0 && dpiX != 0)
		{
			return dpiX;
		}
		return fallback;
	}

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	public static extern nint FindWindowExW(nint parent, nint after, string? className, string? windowName);

	[DllImport("user32.dll")]
	public static extern nint SendMessageW(nint hWnd, uint msg, nint wParam, nint lParam);

	[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
	public static extern bool Shell_NotifyIconW(uint dwMessage, ref NOTIFYICONDATAW lpData);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	public static extern uint RegisterWindowMessageW(string lpString);

	[DllImport("user32.dll")]
	public static extern nint CreatePopupMenu();

	[DllImport("user32.dll")]
	public static extern bool DestroyMenu(nint hMenu);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	public static extern bool AppendMenuW(nint hMenu, uint uFlags, nuint uIDNewItem, [MarshalAs(UnmanagedType.LPWStr)] string? lpNewItem);

	[DllImport("user32.dll")]
	public static extern int TrackPopupMenu(nint hMenu, uint uFlags, int x, int y, int nReserved, nint hWnd, nint prcRect);

	[DllImport("user32.dll")]
	public static extern bool SetForegroundWindow(nint hWnd);

	[DllImport("user32.dll")]
	public static extern nint CreateIconIndirect(ref ICONINFO piconinfo);

	[DllImport("user32.dll")]
	public static extern bool DestroyIcon(nint hIcon);

	[DllImport("user32.dll")]
	public static extern nint CopyIcon(nint hIcon);

	[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
	public static extern uint ExtractIconExW(string file, int index, out nint large, out nint small, uint count);

	public static void ApplyAppIcon(nint hwnd)
	{
		if (hwnd == 0)
		{
			return;
		}
		try
		{
			if (_appIconLarge == 0 && _appIconSmall == 0)
			{
				string processPath = Environment.ProcessPath;
				if (processPath == null || ExtractIconExW(processPath, 0, out _appIconLarge, out _appIconSmall, 1u) == 0)
				{
					return;
				}
			}
			if (_appIconLarge != 0)
			{
				SendMessageW(hwnd, 128u, 1, _appIconLarge);
			}
			if (_appIconSmall != 0)
			{
				SendMessageW(hwnd, 128u, 0, _appIconSmall);
			}
		}
		catch (Exception ex)
		{
			Log.Write("Window icon: " + ex.Message);
		}
	}

	[DllImport("gdi32.dll")]
	public static extern nint CreateDIBSection(nint hdc, ref BITMAPINFOHEADER pbmi, uint usage, out nint ppvBits, nint hSection, uint offset);

	[DllImport("gdi32.dll")]
	public static extern nint CreateBitmap(int nWidth, int nHeight, uint nPlanes, uint nBitCount, nint lpBits);

	[DllImport("gdi32.dll")]
	public static extern bool DeleteObject(nint hObject);

	[DllImport("user32.dll")]
	public static extern nint SetWinEventHook(uint eventMin, uint eventMax, nint hmodWinEventProc, WinEventProc lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

	[DllImport("user32.dll")]
	public static extern bool UnhookWinEvent(nint hWinEventHook);

	[DllImport("user32.dll")]
	public static extern bool EnumWindows(EnumWindowsProc proc, nint lParam);

	[DllImport("user32.dll")]
	public static extern nint GetForegroundWindow();

	[DllImport("user32.dll")]
	public static extern bool GetWindowRect(nint hWnd, out RECT lpRect);

	[DllImport("user32.dll")]
	public static extern int GetSystemMetrics(int index);

	[DllImport("user32.dll")]
	public static extern bool IsWindowVisible(nint hWnd);

	[DllImport("user32.dll")]
	public static extern bool GetWindowDisplayAffinity(nint hWnd, out uint affinity);

	[DllImport("user32.dll")]
	public static extern nint GetWindow(nint hWnd, uint uCmd);

	[DllImport("user32.dll")]
	public static extern bool IsIconic(nint hWnd);

	[DllImport("user32.dll")]
	public static extern bool IsZoomed(nint hWnd);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	public static extern int GetClassNameW(nint hWnd, [Out] char[] lpClassName, int nMaxCount);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	public static extern int GetWindowTextW(nint hWnd, [Out] char[] lpString, int nMaxCount);

	[DllImport("user32.dll")]
	public static extern uint GetWindowThreadProcessId(nint hWnd, out uint processId);

	[DllImport("user32.dll")]
	public static extern nint MonitorFromWindow(nint hwnd, uint dwFlags);

	[DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetMonitorInfoW")]
	private static extern bool GetMonitorInfoEx(nint hMonitor, ref MONITORINFOEXW lpmi);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern bool EnumDisplaySettingsW(string? deviceName, int modeNum, ref DEVMODEW devMode);

	public static (string Device, RECT Bounds)? ScreenAt(int x, int y)
	{
		MONITORINFOEXW mONITORINFOEXW = default(MONITORINFOEXW);
		mONITORINFOEXW.cbSize = (uint)Marshal.SizeOf<MONITORINFOEXW>();
		MONITORINFOEXW lpmi = mONITORINFOEXW;
		POINT pt = default(POINT);
		pt.X = x;
		pt.Y = y;
		nint num = MonitorFromPoint(pt, 2u);
		if (num == 0 || !GetMonitorInfoEx(num, ref lpmi))
		{
			return null;
		}
		return (lpmi.szDevice, lpmi.rcMonitor);
	}

	public static string MonitorDevice(in MONITORINFO monitor)
	{
		return MonitorDevice(MonitorFromInfo(in monitor));
	}

	public static string MonitorDevice(nint monitor)
	{
		MONITORINFOEXW mONITORINFOEXW = default(MONITORINFOEXW);
		mONITORINFOEXW.cbSize = (uint)Marshal.SizeOf<MONITORINFOEXW>();
		MONITORINFOEXW lpmi = mONITORINFOEXW;
		if (monitor == 0 || !GetMonitorInfoEx(monitor, ref lpmi))
		{
			return "";
		}
		return lpmi.szDevice ?? "";
	}

	public static int MainIslandMonitor(List<MONITORINFO> monitors, string? device)
	{
		if (!string.IsNullOrEmpty(device))
		{
			for (int i = 0; i < monitors.Count; i++)
			{
				if (string.Equals(MonitorDevice(monitors[i]), device, StringComparison.OrdinalIgnoreCase))
				{
					return i;
				}
			}
		}
		return Math.Max(0, monitors.FindIndex((MONITORINFO m) => (m.dwFlags & 1) != 0));
	}

	public static double RefreshRateFor(nint hwnd)
	{
		try
		{
			MONITORINFOEXW mONITORINFOEXW = default(MONITORINFOEXW);
			mONITORINFOEXW.cbSize = (uint)Marshal.SizeOf<MONITORINFOEXW>();
			MONITORINFOEXW lpmi = mONITORINFOEXW;
			nint num = MonitorFromWindow(hwnd, 2u);
			string deviceName = ((num != 0 && GetMonitorInfoEx(num, ref lpmi)) ? lpmi.szDevice : null);
			DEVMODEW devMode = new DEVMODEW
			{
				dmSize = (ushort)Marshal.SizeOf<DEVMODEW>()
			};
			if (EnumDisplaySettingsW(deviceName, -1, ref devMode) && devMode.dmDisplayFrequency > 1)
			{
				return devMode.dmDisplayFrequency;
			}
		}
		catch (Exception ex)
		{
			Log.Write("Refresh rate: " + ex.Message);
		}
		return 60.0;
	}

	[DllImport("dwmapi.dll")]
	public static extern int DwmGetWindowAttribute(nint hWnd, uint attribute, out int value, int size);

	[DllImport("shell32.dll")]
	public static extern int SHQueryUserNotificationState(out int state);

	[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
	public static extern uint DragQueryFileW(nint drop, uint index, char[]? file, uint size);

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool OpenClipboard(nint hWndNewOwner);

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool CloseClipboard();

	[DllImport("user32.dll")]
	public static extern nint GetClipboardData(uint uFormat);

	[DllImport("kernel32.dll")]
	public static extern nint GlobalLock(nint hMem);

	[DllImport("kernel32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool GlobalUnlock(nint hMem);

	[DllImport("kernel32.dll")]
	public static extern nuint GlobalSize(nint hMem);

	[DllImport("user32.dll", SetLastError = true)]
	public static extern bool RegisterHotKey(nint hWnd, int id, uint fsModifiers, uint vk);

	[DllImport("user32.dll")]
	public static extern bool UnregisterHotKey(nint hWnd, int id);

	[DllImport("user32.dll", SetLastError = true)]
	public static extern bool AddClipboardFormatListener(nint hwnd);

	[DllImport("user32.dll")]
	public static extern bool RemoveClipboardFormatListener(nint hwnd);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	public static extern uint RegisterClipboardFormatW(string lpszFormat);

	[DllImport("user32.dll")]
	public static extern bool IsClipboardFormatAvailable(uint format);

	[DllImport("kernel32.dll")]
	public static extern bool GetSystemTimes(out FILETIME64 idle, out FILETIME64 kernel, out FILETIME64 user);

	[DllImport("kernel32.dll")]
	public static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX buffer);

	[DllImport("psapi.dll", SetLastError = true)]
	public static extern bool GetProcessMemoryInfo(nint process, ref PROCESS_MEMORY_COUNTERS_EX2 counters, uint size);

	[DllImport("pdh.dll")]
	public static extern uint PdhOpenQueryW(nint szDataSource, nint dwUserData, out nint phQuery);

	[DllImport("pdh.dll", CharSet = CharSet.Unicode)]
	public static extern uint PdhAddEnglishCounterW(nint hQuery, string szFullCounterPath, nint dwUserData, out nint phCounter);

	[DllImport("pdh.dll")]
	public static extern uint PdhCollectQueryData(nint hQuery);

	[DllImport("pdh.dll")]
	public static extern uint PdhGetFormattedCounterArrayW(nint hCounter, uint dwFormat, ref uint lpdwBufferSize, out uint lpdwItemCount, nint itemBuffer);

	[DllImport("pdh.dll")]
	public static extern uint PdhCloseQuery(nint hQuery);

	[DllImport("ole32.dll")]
	public static extern int OleInitialize(nint reserved);

	[DllImport("ole32.dll")]
	public static extern void OleUninitialize();

	[DllImport("ole32.dll")]
	public static extern int RegisterDragDrop(nint hwnd, IDropTarget target);

	[DllImport("ole32.dll")]
	public static extern int RevokeDragDrop(nint hwnd);

	[DllImport("ole32.dll")]
	public static extern int DoDragDrop(IDataObject dataObject, IDropSource dropSource, uint okEffects, out uint effect);

	public static List<(string Name, double Value)> ReadCounterItems(nint counter)
	{
		List<(string, double)> list = new List<(string, double)>();
		uint lpdwBufferSize = 0u;
		if (PdhGetFormattedCounterArrayW(counter, 512u, ref lpdwBufferSize, out var lpdwItemCount, 0) != 2147485650u || lpdwBufferSize == 0)
		{
			return list;
		}
		nint num = Marshal.AllocHGlobal((int)lpdwBufferSize);
		try
		{
			if (PdhGetFormattedCounterArrayW(counter, 512u, ref lpdwBufferSize, out var lpdwItemCount2, num) != 0)
			{
				return list;
			}
			int num2 = Marshal.SizeOf<PDH_FMT_COUNTERVALUE_ITEM>();
			for (int i = 0; i < lpdwItemCount2; i++)
			{
				PDH_FMT_COUNTERVALUE_ITEM pDH_FMT_COUNTERVALUE_ITEM = Marshal.PtrToStructure<PDH_FMT_COUNTERVALUE_ITEM>(num + i * num2);
				lpdwItemCount = pDH_FMT_COUNTERVALUE_ITEM.FmtValue.CStatus;
				if (lpdwItemCount <= 1)
				{
					list.Add((Marshal.PtrToStringUni(pDH_FMT_COUNTERVALUE_ITEM.szName) ?? "", pDH_FMT_COUNTERVALUE_ITEM.FmtValue.DoubleValue));
				}
			}
			return list;
		}
		finally
		{
			Marshal.FreeHGlobal(num);
		}
	}
}
