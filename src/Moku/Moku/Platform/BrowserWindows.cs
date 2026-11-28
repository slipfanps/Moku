using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Moku.Platform;

internal static class BrowserWindows
{
	private static readonly string[] BrowserExes = new string[9] { "chrome.exe", "msedge.exe", "firefox.exe", "brave.exe", "opera.exe", "vivaldi.exe", "arc.exe", "zen.exe", "browser.exe" };

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetWindowTextW(nint hWnd, StringBuilder text, int maxCount);

	public static IReadOnlyList<string> Titles()
	{
		List<string> titles = new List<string>();
		try
		{
			StringBuilder text = new StringBuilder(512);
			Win32.EnumWindows(delegate(nint window, nint _)
			{
				if (!Win32.IsWindowVisible(window))
				{
					return true;
				}
				text.Clear();
				if (GetWindowTextW(window, text, text.Capacity) <= 0)
				{
					return true;
				}
				Win32.GetWindowThreadProcessId(window, out var processId);
				string fileName = Path.GetFileName(GameDetector.QueryPath((int)processId));
				if (((ReadOnlySpan<string>)BrowserExes).Contains(fileName, (IEqualityComparer<string>?)StringComparer.OrdinalIgnoreCase))
				{
					titles.Add(text.ToString());
				}
				return true;
			}, 0);
		}
		catch (Exception ex)
		{
			Log.Write("Browser windows: " + ex.Message);
		}
		return titles;
	}
}
