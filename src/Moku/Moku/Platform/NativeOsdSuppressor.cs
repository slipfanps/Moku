using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace Moku.Platform;

internal sealed class NativeOsdSuppressor : IDisposable
{
	private const int SW_HIDE = 0;

	private const int SW_MINIMIZE = 6;

	private const int SW_RESTORE = 9;

	private const byte VK_VOLUME_UP = 175;

	private const byte VK_VOLUME_DOWN = 174;

	private const uint KEYEVENTF_KEYUP = 2u;

	private const int GWL_EXSTYLE = -20;

	private const int WS_EX_TOPMOST = 8;

	private const int WS_EX_NOACTIVATE = 134217728;

	private const uint ZBID_ABOVELOCK_UX = 18u;

	private const int PillMaxWidth = 1200;

	private const int PillMaxHeight = 400;

	private const double SearchSeconds = 2.0;

	private readonly object _gate = new object();

	private readonly List<(nint Window, bool Xaml)> _held = new List<(nint, bool)>();

	private bool _wanted;

	private long _searchedAt;

	private bool _missingReported;

	private volatile bool _isHeld;

	private volatile bool _isProbing;

	private static bool _noBandCall;

	public bool IsProbing => _isProbing;

	public bool IsHeld => _isHeld;

	public bool Apply()
	{
		lock (_gate)
		{
			_wanted = true;
		}
		List<(nint, bool)> list = Find();
		if (list.Count == 0)
		{
			_isProbing = true;
			try
			{
				keybd_event(175, 0, 0u, 0u);
				keybd_event(175, 0, 2u, 0u);
				keybd_event(174, 0, 0u, 0u);
				keybd_event(174, 0, 2u, 0u);
				Thread.Sleep(150);
			}
			finally
			{
				_isProbing = false;
			}
			list = Find();
		}
		lock (_gate)
		{
			if (!_wanted)
			{
				return false;
			}
			_searchedAt = Environment.TickCount64;
			Hold(list);
			if (list.Count == 0)
			{
				_missingReported = false;
				Log.Write($"Native volume flyout window not found on build {Environment.OSVersion.Version.Build}; looking again when the volume next changes.");
				return false;
			}
		}
		Log.Write("Native volume flyout hidden: " + Describe(list));
		return true;
	}

	public void EnsureHeld()
	{
		bool flag = false;
		lock (_gate)
		{
			if (!_wanted)
			{
				return;
			}
			foreach (var item2 in _held)
			{
				nint item = item2.Window;
				if (!IsWindow(item))
				{
					flag = true;
				}
				else if (!IsIconic(item))
				{
					ShowWindowAsync(item, 6);
				}
			}
			if (_held.Count > 0 && !flag && _held.Any(((nint Window, bool Xaml) h) => h.Xaml))
			{
				return;
			}
			long tickCount = Environment.TickCount64;
			if ((double)(tickCount - _searchedAt) < 2000.0)
			{
				return;
			}
			_searchedAt = tickCount;
		}
		List<(nint, bool)> list = Find();
		lock (_gate)
		{
			if (!_wanted)
			{
				return;
			}
			bool flag2 = list.Any<(nint, bool)>(((nint Window, bool Xaml) f) => !_held.Any(((nint Window, bool Xaml) h) => h.Window == f.Window));
			if (list.Count > 0 || flag)
			{
				Hold(list);
			}
			if (list.Count == 0)
			{
				if (!_missingReported)
				{
					Log.Write($"Native volume flyout still not found on build {Environment.OSVersion.Version.Build}; Windows' own pop-up may show beside the island.");
				}
				_missingReported = true;
			}
			else if (flag2)
			{
				Log.Write("Native volume flyout found and hidden: " + Describe(list));
				_missingReported = false;
			}
		}
	}

	public void Restore()
	{
		lock (_gate)
		{
			_wanted = false;
			foreach (var (hWnd, flag) in _held)
			{
				if (IsWindow(hWnd))
				{
					ShowWindowAsync(hWnd, 9);
					if (flag)
					{
						ShowWindowAsync(hWnd, 0);
					}
				}
			}
			_held.Clear();
			_isHeld = false;
		}
	}

	private void Hold(List<(nint Window, bool Xaml)> found)
	{
		foreach (var item2 in found)
		{
			nint item = item2.Window;
			if (!IsIconic(item))
			{
				ShowWindowAsync(item, 6);
			}
		}
		_held.Clear();
		_held.AddRange(found);
		_isHeld = found.Count > 0;
	}

	private static string Describe(List<(nint Window, bool Xaml)> found)
	{
		return string.Join(", ", found.Select(((nint Window, bool Xaml) f) => (!f.Xaml) ? "the classic box" : "the XAML pill above the taskbar"));
	}

	private static List<(nint Window, bool Xaml)> Find()
	{
		List<(nint, bool)> list = new List<(nint, bool)>();
		nint num = 0;
		while ((num = FindWindowExW(0, num, "NativeHWNDHost", "")) != 0)
		{
			if (FindWindowExW(num, 0, "DirectUIHWND", "") != 0)
			{
				list.Add((num, false));
				break;
			}
		}
		nint num2 = FindXamlFlyout();
		if (num2 != 0)
		{
			list.Add((num2, true));
		}
		return list;
	}

	private static nint FindXamlFlyout()
	{
		GetWindowThreadProcessId(GetShellWindow(), out var processId);
		nint num = 0;
		while ((num = FindWindowExW(0, num, "XamlExplorerHostIslandWindow", null)) != 0)
		{
			GetWindowThreadProcessId(num, out var processId2);
			if (processId != 0 && processId2 != processId)
			{
				continue;
			}
			int windowLongW = GetWindowLongW(num, -20);
			if ((windowLongW & 8) == 0 || (windowLongW & 0x8000000) == 0)
			{
				continue;
			}
			uint? num2 = BandOf(num);
			if (num2.HasValue)
			{
				uint valueOrDefault = num2.GetValueOrDefault();
				if (valueOrDefault != 18)
				{
					continue;
				}
			}
			else
			{
				RECT rect;
				bool flag = !GetWindowRect(num, out rect);
				if (!flag)
				{
					int num3 = rect.Right - rect.Left;
					bool flag2 = ((num3 <= 0 || num3 > 1200) ? true : false);
					flag = flag2;
				}
				bool flag3 = flag;
				if (!flag3)
				{
					int num3 = rect.Bottom - rect.Top;
					bool flag2 = ((num3 <= 0 || num3 > 400) ? true : false);
					flag3 = flag2;
				}
				if (flag3)
				{
					continue;
				}
			}
			return num;
		}
		return 0;
	}

	private static uint? BandOf(nint window)
	{
		if (_noBandCall)
		{
			return null;
		}
		try
		{
			uint band;
			return GetWindowBand(window, out band) ? new uint?(band) : ((uint?)null);
		}
		catch (EntryPointNotFoundException)
		{
			_noBandCall = true;
			return null;
		}
	}

	public void Dispose()
	{
		Restore();
	}

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern nint FindWindowExW(nint parent, nint after, string? className, string? windowName);

	[DllImport("user32.dll")]
	private static extern bool ShowWindowAsync(nint hWnd, int nCmdShow);

	[DllImport("user32.dll")]
	private static extern bool IsWindow(nint hWnd);

	[DllImport("user32.dll")]
	private static extern bool IsIconic(nint hWnd);

	[DllImport("user32.dll")]
	private static extern int GetWindowLongW(nint hWnd, int index);

	[DllImport("user32.dll")]
	private static extern nint GetShellWindow();

	[DllImport("user32.dll")]
	private static extern bool GetWindowRect(nint hWnd, out RECT rect);

	[DllImport("user32.dll")]
	private static extern uint GetWindowThreadProcessId(nint hWnd, out uint processId);

	[DllImport("user32.dll")]
	private static extern bool GetWindowBand(nint hWnd, out uint band);

	[DllImport("user32.dll")]
	private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, nuint dwExtraInfo);
}
