using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Moku.Core.Deck;

namespace Moku.Platform;

internal static class DeckFullScreen
{
	private sealed record Framed(long Style, RECT Rect, bool Maximized);

	private record struct RECT(int Left, int Top, int Right, int Bottom);

	private struct POINT
	{
		public int X;

		public int Y;
	}

	private struct MONITORINFO
	{
		public int cbSize;

		public RECT rcMonitor;

		public RECT rcWork;

		public uint dwFlags;
	}

	private const int TryWaitMs = 700;

	private const int TryStepMs = 50;

	private const int GWL_STYLE = -16;

	private const int SW_RESTORE = 9;

	private const int SW_MAXIMIZE = 3;

	private const long WS_CAPTION = 12582912L;

	private const long WS_THICKFRAME = 262144L;

	private const uint SWP_NOZORDER = 4u;

	private const uint SWP_FRAMECHANGED = 32u;

	private const uint SWP_SHOWWINDOW = 64u;

	private const uint MONITOR_DEFAULTTONEAREST = 2u;

	private const ushort Esc = 27;

	private static readonly HashSet<string> NotApps = new HashSet<string>(StringComparer.Ordinal) { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd" };

	private static readonly object Gate = new object();

	private static readonly Dictionary<nint, Framed> MadeFull = new Dictionary<nint, Framed>();

	public static string ForegroundProcess()
	{
		nint foregroundWindow = GetForegroundWindow();
		if (foregroundWindow == 0)
		{
			return "";
		}
		GetWindowThreadProcessId(foregroundWindow, out var pid);
		try
		{
			using Process process = Process.GetProcessById((int)pid);
			return process.ProcessName;
		}
		catch (ArgumentException)
		{
			return "";
		}
	}

	public static void Toggle()
	{
		DeckInput.ThrowIfBlocked();
		nint foregroundWindow = GetForegroundWindow();
		if (!IsApp(foregroundWindow))
		{
			return;
		}
		lock (Gate)
		{
			if (MadeFull.Remove(foregroundWindow, out Framed value))
			{
				GiveBack(foregroundWindow, value);
				return;
			}
			foreach (ushort[] item in DeckPlayers.FullScreenKeys(ForegroundProcess()))
			{
				GetWindowRect(foregroundWindow, out var rect);
				ShellKeys.Press(item);
				if (Answered(foregroundWindow, rect))
				{
					return;
				}
			}
			if (FillsScreen(foregroundWindow))
			{
				ShellKeys.Press(27);
			}
			else
			{
				MakeFull(foregroundWindow);
			}
		}
	}

	private static bool IsApp(nint window)
	{
		if (window == 0)
		{
			return false;
		}
		GetWindowThreadProcessId(window, out var pid);
		if (pid == Environment.ProcessId)
		{
			return false;
		}
		char[] array = new char[64];
		int className = GetClassName(window, array, array.Length);
		return !NotApps.Contains(new string(array, 0, Math.Max(className, 0)));
	}

	private static bool Answered(nint window, RECT before)
	{
		for (int i = 0; i < 700; i += 50)
		{
			Thread.Sleep(50);
			if (GetForegroundWindow() != window || !GetWindowRect(window, out var rect) || !rect.Equals(before))
			{
				return true;
			}
		}
		return false;
	}

	private static bool FillsScreen(nint window)
	{
		if (IsZoomed(window) || !GetWindowRect(window, out var rect) || !Monitor(window, out var screen))
		{
			return false;
		}
		if (rect.Left <= screen.Left && rect.Top <= screen.Top && rect.Right >= screen.Right)
		{
			return rect.Bottom >= screen.Bottom;
		}
		return false;
	}

	private static bool Monitor(nint window, out RECT screen)
	{
		screen = default(RECT);
		MONITORINFO mONITORINFO = default(MONITORINFO);
		mONITORINFO.cbSize = Marshal.SizeOf<MONITORINFO>();
		MONITORINFO info = mONITORINFO;
		if (!GetMonitorInfo(MonitorFromWindow(window, 2u), ref info))
		{
			return false;
		}
		screen = info.rcMonitor;
		return true;
	}

	private static void MakeFull(nint window)
	{
		if (Monitor(window, out var screen) && GetWindowRect(window, out var rect))
		{
			bool flag = IsZoomed(window);
			if (flag)
			{
				ShowWindow(window, 9);
				GetWindowRect(window, out rect);
			}
			long windowLongPtr = GetWindowLongPtr(window, -16);
			MadeFull[window] = new Framed(windowLongPtr, rect, flag);
			SetWindowLongPtr(window, -16, windowLongPtr & -12845057);
			SetWindowPos(window, 0, screen.Left, screen.Top, screen.Right - screen.Left, screen.Bottom - screen.Top, 100u);
			PushFrameOffScreen(window, screen);
		}
	}

	private static void PushFrameOffScreen(nint window, RECT screen)
	{
		if (!GetClientRect(window, out var rect))
		{
			return;
		}
		POINT point = default(POINT);
		if (ClientToScreen(window, ref point))
		{
			int num = Math.Max(Math.Max(point.X - screen.Left, point.Y - screen.Top), Math.Max(screen.Right - (point.X + rect.Right), screen.Bottom - (point.Y + rect.Bottom)));
			if (num > 0)
			{
				SetWindowPos(window, 0, screen.Left - num, screen.Top - num, screen.Right - screen.Left + num * 2, screen.Bottom - screen.Top + num * 2, 100u);
			}
		}
	}

	private static void GiveBack(nint window, Framed framed)
	{
		SetWindowLongPtr(window, -16, framed.Style);
		RECT rect = framed.Rect;
		SetWindowPos(window, 0, rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top, 100u);
		if (framed.Maximized)
		{
			ShowWindow(window, 3);
		}
	}

	[DllImport("user32.dll")]
	private static extern nint GetForegroundWindow();

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetClassName(nint window, [Out] char[] name, int capacity);

	[DllImport("user32.dll")]
	private static extern uint GetWindowThreadProcessId(nint window, out uint pid);

	[DllImport("user32.dll")]
	private static extern bool GetWindowRect(nint window, out RECT rect);

	[DllImport("user32.dll")]
	private static extern bool GetClientRect(nint window, out RECT rect);

	[DllImport("user32.dll")]
	private static extern bool ClientToScreen(nint window, ref POINT point);

	[DllImport("user32.dll")]
	private static extern bool IsZoomed(nint window);

	[DllImport("user32.dll")]
	private static extern bool ShowWindow(nint window, int command);

	[DllImport("user32.dll")]
	private static extern nint MonitorFromWindow(nint window, uint flags);

	[DllImport("user32.dll")]
	private static extern bool GetMonitorInfo(nint monitor, ref MONITORINFO info);

	[DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
	private static extern long GetWindowLongPtr(nint window, int index);

	[DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
	private static extern long SetWindowLongPtr(nint window, int index, long value);

	[DllImport("user32.dll")]
	private static extern bool SetWindowPos(nint window, nint after, int x, int y, int cx, int cy, uint flags);
}
