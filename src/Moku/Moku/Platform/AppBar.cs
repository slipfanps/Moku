using System;
using System.Runtime.InteropServices;

namespace Moku.Platform;

internal sealed class AppBar : IDisposable
{
	private struct APPBARDATA
	{
		public uint cbSize;

		public nint hWnd;

		public uint uCallbackMessage;

		public uint uEdge;

		public RECT rc;

		public nint lParam;
	}

	private const uint ABM_NEW = 0u;

	private const uint ABM_REMOVE = 1u;

	private const uint ABM_QUERYPOS = 2u;

	private const uint ABM_SETPOS = 3u;

	private const uint ABE_BOTTOM = 3u;

	public const int ABN_POSCHANGED = 1;

	private readonly nint _hwnd;

	private bool _registered;

	public uint CallbackMessage { get; } = Win32.RegisterWindowMessageW("Moku.TaskbarAppBar");

	public AppBar(nint hwnd)
	{
		_hwnd = hwnd;
	}

	public RECT ReserveBottom(RECT monitor, int height)
	{
		if (!_registered)
		{
			APPBARDATA data = Data();
			data.uCallbackMessage = CallbackMessage;
			_registered = SHAppBarMessage(0u, ref data) != 0;
			if (!_registered)
			{
				Log.Write("Taskbar: Windows refused the app bar");
			}
		}
		APPBARDATA data2 = Data();
		data2.uEdge = 3u;
		RECT rc = monitor;
		rc.Top = monitor.Bottom - height;
		data2.rc = rc;
		SHAppBarMessage(2u, ref data2);
		data2.rc.Top = data2.rc.Bottom - height;
		SHAppBarMessage(3u, ref data2);
		return data2.rc;
	}

	public void Dispose()
	{
		if (_registered)
		{
			APPBARDATA data = Data();
			SHAppBarMessage(1u, ref data);
			_registered = false;
		}
	}

	private APPBARDATA Data()
	{
		APPBARDATA result = default(APPBARDATA);
		result.cbSize = (uint)Marshal.SizeOf<APPBARDATA>();
		result.hWnd = _hwnd;
		return result;
	}

	[DllImport("shell32.dll")]
	private static extern nuint SHAppBarMessage(uint message, ref APPBARDATA data);
}
