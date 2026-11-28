using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace Moku.Platform;

internal static class TerminalFinder
{
	private delegate bool EnumWindowsProc(nint hwnd, nint lParam);

	private const int MaxDepth = 12;

	private const uint GW_OWNER = 4u;

	private const int SW_RESTORE = 9;

	[DllImport("user32.dll")]
	private static extern bool EnumWindows(EnumWindowsProc proc, nint lParam);

	[DllImport("user32.dll")]
	private static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);

	[DllImport("user32.dll")]
	private static extern bool IsWindowVisible(nint hwnd);

	[DllImport("user32.dll")]
	private static extern nint GetWindow(nint hwnd, uint cmd);

	[DllImport("user32.dll")]
	private static extern bool IsIconic(nint hwnd);

	[DllImport("user32.dll")]
	private static extern bool ShowWindow(nint hwnd, int cmd);

	[DllImport("user32.dll")]
	private static extern bool SetForegroundWindow(nint hwnd);

	public static bool Focus(int pid)
	{
		try
		{
			nint num = Find(pid);
			if (num == 0)
			{
				return false;
			}
			if (IsIconic(num))
			{
				ShowWindow(num, 9);
			}
			return SetForegroundWindow(num);
		}
		catch (Exception ex)
		{
			Log.Write("Agent terminal: " + ex.Message);
			return false;
		}
	}

	public static string HostAppName(int pid)
	{
		try
		{
			nint num = Find(pid);
			if (num == 0)
			{
				return "";
			}
			GetWindowThreadProcessId(num, out var pid2);
			using Process process = Process.GetProcessById((int)pid2);
			if (process.ProcessName.Equals("conhost", StringComparison.OrdinalIgnoreCase))
			{
				return "";
			}
			string text = process.MainModule?.FileName;
			FileVersionInfo fileVersionInfo = ((text == null) ? null : FileVersionInfo.GetVersionInfo(text));
			string text2 = fileVersionInfo?.FileDescription;
			object obj;
			if (text2 == null || text2.Length <= 0)
			{
				string text3 = fileVersionInfo?.ProductName;
				obj = ((text3 != null && text3.Length > 0) ? text3 : process.ProcessName);
			}
			else
			{
				obj = text2;
			}
			return ((string)obj).Trim();
		}
		catch (Exception ex) when (((ex is ArgumentException || ex is InvalidOperationException || ex is Win32Exception || ex is IOException) ? 1 : 0) != 0)
		{
			Log.Write("Agent app: " + ex.Message);
			return "";
		}
	}

	private static nint Find(int pid)
	{
		Dictionary<int, (int, string)> dictionary = ProcessTree.Snapshot();
		Dictionary<int, nint> dictionary2 = TopLevelWindows();
		int num = pid;
		for (int i = 0; i < 12; i++)
		{
			if (num <= 4)
			{
				break;
			}
			if (dictionary2.TryGetValue(num, out var value))
			{
				return value;
			}
			foreach (var (key, tuple2) in dictionary)
			{
				if (tuple2.Item1 == num && tuple2.Item2.Equals("conhost.exe", StringComparison.OrdinalIgnoreCase) && dictionary2.TryGetValue(key, out var value2))
				{
					return value2;
				}
			}
			if (!dictionary.TryGetValue(num, out var value3) || value3.Item1 == num)
			{
				break;
			}
			num = value3.Item1;
		}
		return 0;
	}

	private static Dictionary<int, nint> TopLevelWindows()
	{
		Dictionary<int, nint> map = new Dictionary<int, nint>();
		EnumWindows(delegate(nint hwnd, nint _)
		{
			if (!IsWindowVisible(hwnd) || GetWindow(hwnd, 4u) != 0)
			{
				return true;
			}
			GetWindowThreadProcessId(hwnd, out var pid);
			map.TryAdd((int)pid, hwnd);
			return true;
		}, 0);
		return map;
	}
}
