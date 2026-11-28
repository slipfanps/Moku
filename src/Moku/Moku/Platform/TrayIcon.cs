using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Moku.Platform;

internal sealed class TrayIcon : IDisposable
{
	private const uint IconId = 1u;

	private static readonly Guid Identity = new Guid("7b0e5c1a-9d4e-4f7b-a2c3-1f6e8d5b3a90");

	private Win32.NOTIFYICONDATAW _data;

	private nint _icon;

	private bool _added;

	public static readonly uint TaskbarCreatedMessage = Win32.RegisterWindowMessageW("TaskbarCreated");

	private const uint SMTO_ABORTIFHUNG = 2u;

	private const uint SweepTimeoutMs = 50u;

	public void Add(nint hwnd, string tooltip, uint dpi)
	{
		_icon = CreateIcon(dpi);
		_data = new Win32.NOTIFYICONDATAW
		{
			cbSize = (uint)Marshal.SizeOf<Win32.NOTIFYICONDATAW>(),
			hWnd = hwnd,
			uID = 1u,
			uFlags = 39u,
			uCallbackMessage = 32770u,
			hIcon = _icon,
			szTip = tooltip,
			szInfo = string.Empty,
			szInfoTitle = string.Empty,
			guidItem = Identity
		};
		_added = AddWithPicture();
		if (!_added)
		{
			Win32.Shell_NotifyIconW(2u, ref _data);
			_added = AddWithPicture();
		}
		if (!_added)
		{
			_data.uFlags &= 4294967263u;
			_data.guidItem = Guid.Empty;
			_added = AddWithPicture();
		}
		SweepGhosts();
	}

	private bool AddWithPicture()
	{
		nint num = Win32.CopyIcon(_icon);
		_data.hIcon = ((num != 0) ? num : _icon);
		try
		{
			return Win32.Shell_NotifyIconW(0u, ref _data);
		}
		finally
		{
			_data.hIcon = _icon;
			if (num != 0)
			{
				Win32.DestroyIcon(num);
			}
		}
	}

	public static void SweepGhosts()
	{
		try
		{
			nint num = Win32.FindWindowExW(0, 0, "Shell_TrayWnd", null);
			nint num2 = ((num == 0) ? 0 : Win32.FindWindowExW(num, 0, "TrayNotifyWnd", null));
			nint num3 = ((num2 == 0) ? 0 : Win32.FindWindowExW(num2, 0, "SysPager", null));
			Sweep((num3 == 0) ? 0 : Win32.FindWindowExW(num3, 0, "ToolbarWindow32", null));
			nint num4 = Win32.FindWindowExW(0, 0, "NotifyIconOverflowWindow", null);
			Sweep((num4 == 0) ? 0 : Win32.FindWindowExW(num4, 0, "ToolbarWindow32", null));
		}
		catch (Exception ex)
		{
			Log.Write("Tray sweep failed: " + ex.Message);
		}
	}

	private static void Sweep(nint toolbar)
	{
		if (toolbar == 0 || !Win32.GetWindowRect(toolbar, out var lpRect))
		{
			return;
		}
		for (int i = 4; i < lpRect.Height; i += 8)
		{
			for (int j = 4; j < lpRect.Width; j += 8)
			{
				if (SendMessageTimeoutW(toolbar, 512u, 0, (i << 16) | (j & 0xFFFF), 2u, 50u, out var _) == 0)
				{
					return;
				}
			}
		}
	}

	[DllImport("user32.dll", SetLastError = true)]
	private static extern nint SendMessageTimeoutW(nint hWnd, uint msg, nint wParam, nint lParam, uint flags, uint timeoutMs, out nint result);

	public void Restore()
	{
		if (_icon != 0)
		{
			_added = AddWithPicture();
		}
	}

	public void SetTooltip(string tooltip)
	{
		if (_added)
		{
			_data.szTip = tooltip;
			uint num = ((_data.guidItem != Guid.Empty) ? 32u : 0u);
			uint uFlags = _data.uFlags;
			_data.uFlags = 4 | num;
			Win32.Shell_NotifyIconW(1u, ref _data);
			_data.uFlags = uFlags;
		}
	}

	public static int ShowMenu(nint hwnd, IReadOnlyList<TrayMenuItem> items)
	{
		nint num = Win32.CreatePopupMenu();
		if (num == 0)
		{
			return 0;
		}
		try
		{
			foreach (TrayMenuItem item in items)
			{
				if (item.IsSeparator)
				{
					Win32.AppendMenuW(num, 2048u, 0u, null);
					continue;
				}
				uint uFlags = (uint)(0 | (item.Checked ? 8 : 0)) | ((!item.Enabled) ? 1u : 0u);
				Win32.AppendMenuW(num, uFlags, (nuint)item.Id, item.Text);
			}
			Win32.GetCursorPos(out var lpPoint);
			Win32.SetForegroundWindow(hwnd);
			return Win32.TrackPopupMenu(num, 258u, lpPoint.X, lpPoint.Y, 0, hwnd, 0);
		}
		finally
		{
			Win32.DestroyMenu(num);
		}
	}

	private static nint FromExe(int size)
	{
		try
		{
			string processPath = Environment.ProcessPath;
			if (processPath == null)
			{
				return 0;
			}
			if (Win32.ExtractIconExW(processPath, 0, out var large, out var small, 1u) == 0)
			{
				return 0;
			}
			nint result = ((size > 20) ? large : small);
			nint num = ((size > 20) ? small : large);
			if (num != 0)
			{
				Win32.DestroyIcon(num);
			}
			return result;
		}
		catch (Exception ex)
		{
			Log.Write("Tray icon: " + ex.Message);
			return 0;
		}
	}

	private static nint CreateIcon(uint dpi)
	{
		nint num = FromExe(Math.Max(16, (int)MathF.Round((float)(16 * dpi) / 96f)));
		if (num == 0)
		{
			Log.Write("Tray icon: the exe has no icon to show");
		}
		return num;
	}

	public void Dispose()
	{
		if (_added)
		{
			Win32.Shell_NotifyIconW(2u, ref _data);
			_added = false;
		}
		if (_icon != 0)
		{
			Win32.DestroyIcon(_icon);
			_icon = 0;
		}
	}
}
