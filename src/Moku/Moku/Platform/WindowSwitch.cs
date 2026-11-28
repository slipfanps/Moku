using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Moku.Platform;

internal static class WindowSwitch
{
	private const int SW_RESTORE = 9;

	private const uint WM_SYSCOMMAND = 274u;

	private const nint SC_MINIMIZE = 61472;

	private const nint SC_RESTORE = 61728;

	private const int SW_MINIMIZE = 6;

	private const int AnyProcess = -1;

	private const uint GA_ROOTOWNER = 3u;

	public static bool Diagnose { get; } = Environment.GetEnvironmentVariable("MOKU_LOOP_DEBUG") == "1";

	public static void Activate(nint window)
	{
		bool flag = IsIconic(window);
		nint foregroundWindow = GetForegroundWindow();
		if (flag && !PostMessageW(window, 274u, 61728, 0))
		{
			ShowWindowAsync(window, 9);
		}
		nint lastActivePopup = GetLastActivePopup(window);
		nint num = ((lastActivePopup != 0 && IsWindowVisible(lastActivePopup)) ? lastActivePopup : window);
		bool flag2 = SetForegroundWindow(num);
		if (!flag2)
		{
			SwitchToThisWindow(num, altTab: true);
		}
		if (Diagnose)
		{
			Log.Write($"Taskbar: activate {ProcessOf(window)} 0x{window:X}{((num != window) ? $" (its pop-up 0x{num:X})" : "")}, minimized={flag}, front before={ProcessOf(foregroundWindow)} 0x{foregroundWindow:X}{((foregroundWindow != 0 && GetWindowThreadProcessId(foregroundWindow, out var processId) != 0 && processId == (uint)Environment.ProcessId) ? " (ours)" : "")}, granted={flag2}, front now={ProcessOf(GetForegroundWindow())}, still minimized={IsIconic(window)}");
		}
		if (!flag2 && GetForegroundWindow() != num)
		{
			Log.Write("Taskbar: Windows kept the window behind");
		}
	}

	public static bool IsInFront(nint window, nint front)
	{
		if (front != 0)
		{
			if (front != window)
			{
				return GetAncestor(front, 3u) == window;
			}
			return true;
		}
		return false;
	}

	public static bool IsStartMenu(nint window)
	{
		string text = ProcessOf(window);
		if (!text.Equals("StartMenuExperienceHost", StringComparison.OrdinalIgnoreCase))
		{
			return text.Equals("SearchHost", StringComparison.OrdinalIgnoreCase);
		}
		return true;
	}

	public static string ProcessOf(nint window)
	{
		if (window == 0 || GetWindowThreadProcessId(window, out var processId) == 0)
		{
			return "";
		}
		return Path.GetFileNameWithoutExtension(GameDetector.QueryPath((int)processId));
	}

	public static bool IsMinimized(nint window)
	{
		return IsIconic(window);
	}

	public static nint FrontOfAnotherApp()
	{
		nint foregroundWindow = GetForegroundWindow();
		if (foregroundWindow == 0 || GetWindowThreadProcessId(foregroundWindow, out var processId) == 0 || processId == (uint)Environment.ProcessId)
		{
			return 0;
		}
		return foregroundWindow;
	}

	public static bool FrontOfAnotherApp(nint window)
	{
		if (window != 0 && GetWindowThreadProcessId(window, out var processId) != 0)
		{
			return processId != (uint)Environment.ProcessId;
		}
		return false;
	}

	public static void Minimize(nint window)
	{
		if (!PostMessageW(window, 274u, 61472, 0))
		{
			ShowWindowAsync(window, 6);
		}
	}

	public static void LetClickedAppTakeFocus()
	{
		AllowSetForegroundWindow(-1);
	}

	[DllImport("user32.dll")]
	private static extern bool IsIconic(nint window);

	[DllImport("user32.dll")]
	private static extern nint GetForegroundWindow();

	[DllImport("user32.dll")]
	private static extern nint GetAncestor(nint window, uint flags);

	[DllImport("user32.dll")]
	private static extern bool IsWindowVisible(nint window);

	[DllImport("user32.dll")]
	private static extern bool ShowWindowAsync(nint window, int command);

	[DllImport("user32.dll")]
	private static extern nint GetLastActivePopup(nint window);

	[DllImport("user32.dll")]
	private static extern bool SetForegroundWindow(nint window);

	[DllImport("user32.dll")]
	private static extern void SwitchToThisWindow(nint window, bool altTab);

	[DllImport("user32.dll")]
	private static extern bool AllowSetForegroundWindow(int processId);

	[DllImport("user32.dll")]
	private static extern uint GetWindowThreadProcessId(nint window, out uint processId);

	[DllImport("user32.dll")]
	private static extern bool PostMessageW(nint window, uint message, nint wParam, nint lParam);
}
