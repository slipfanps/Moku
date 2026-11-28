using System.Collections.Generic;

namespace Moku.Platform;

internal static class CapturePrivacy
{
	private static readonly object Gate = new object();

	private static readonly HashSet<nint> GlassWindows = new HashSet<nint>();

	private static volatile bool _hidden;

	public static bool Hidden => _hidden;

	public static bool SetHidden(bool hidden)
	{
		if (_hidden == hidden)
		{
			return false;
		}
		_hidden = hidden;
		return true;
	}

	public static void SetGlass(nint hwnd, bool reading)
	{
		if (hwnd == 0)
		{
			return;
		}
		lock (Gate)
		{
			if (reading)
			{
				GlassWindows.Add(hwnd);
			}
			else
			{
				GlassWindows.Remove(hwnd);
			}
		}
		Apply(hwnd);
	}

	public static void Apply(nint hwnd)
	{
		if (hwnd != 0)
		{
			bool flag;
			lock (Gate)
			{
				flag = GlassWindows.Contains(hwnd);
			}
			Win32.SetWindowDisplayAffinity(hwnd, (_hidden || flag) ? 17u : 0u);
		}
	}

	public static void Forget(nint hwnd)
	{
		lock (Gate)
		{
			GlassWindows.Remove(hwnd);
		}
	}
}
