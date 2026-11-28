using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;
using Moku.Configuration;
using Moku.Services;

namespace Moku.Platform;

internal sealed class TaskbarControl : IDisposable
{
	public enum Mode
	{
		Normal,
		AutoHide,
		Hidden
	}

	private delegate void WinEventProc(nint hook, uint eventType, nint hwnd, int idObject, int idChild, uint thread, uint time);

	private struct APPBARDATA
	{
		public uint cbSize;

		public nint hWnd;

		public uint uCallbackMessage;

		public uint uEdge;

		public RECT rc;

		public nint lParam;
	}

	private delegate bool EnumProc(nint hwnd, nint lParam);

	private const uint ABM_GETSTATE = 4u;

	private const uint ABM_SETSTATE = 10u;

	private const int ABS_AUTOHIDE = 1;

	private const int SW_HIDE = 0;

	private const int SW_SHOWNA = 8;

	private Mode _mode;

	private int? _stateBefore;

	private readonly HashSet<nint> _hidden = new HashSet<nint>();

	public const string GuardSwitch = "--taskbar-guard";

	private bool _guardStarted;

	private const string InstanceLock = "Local\\Moku.SingleInstance";

	private bool _raiseWanted;

	private static readonly nint HWND_TOPMOST = -1;

	private const uint SWP_NOSIZE = 1u;

	private const uint SWP_NOMOVE = 2u;

	private const uint SWP_NOACTIVATE = 16u;

	private const uint SWP_ASYNCWINDOWPOS = 16384u;

	private readonly HashSet<nint> _clipped = new HashSet<nint>();

	private nint _showHook;

	private uint _hookedExplorer;

	private WinEventProc? _onShow;

	private const uint EVENT_OBJECT_SHOW = 32770u;

	private const uint WINEVENT_OUTOFCONTEXT = 0u;

	private const int OBJID_WINDOW = 0;

	[ThreadStatic]
	private static char[]? _className;

	private static string Marker => Path.Combine(AppPaths.DataDirectory, "taskbar-before");

	public bool Hidden => _mode == Mode.Hidden;

	public void Apply(Mode mode, bool fullscreenActive)
	{
		try
		{
			if (mode != 0)
			{
				int? stateBefore = _stateBefore;
				if (!stateBefore.HasValue)
				{
					_stateBefore = GetState();
					File.WriteAllText(Marker, _stateBefore.Value.ToString(CultureInfo.InvariantCulture));
					StartGuard();
				}
			}
			if (mode != _mode)
			{
				Log.Write($"Taskbar: {_mode} -> {mode}");
			}
			if (_mode == Mode.Hidden && mode != Mode.Hidden)
			{
				_raiseWanted = true;
			}
			switch (mode)
			{
			case Mode.Hidden:
				SetAutoHide(on: true);
				HideBars();
				break;
			case Mode.AutoHide:
				ShowHiddenBars();
				SetAutoHide(on: true);
				break;
			default:
				if (_mode != 0)
				{
					PutBack();
				}
				break;
			}
			_mode = mode;
			if (mode == Mode.Hidden)
			{
				_raiseWanted = false;
			}
			else if (_raiseWanted && !fullscreenActive)
			{
				RaiseBars();
			}
		}
		catch (Exception ex)
		{
			Log.Write("Taskbar: " + ex.Message);
		}
	}

	public void Restore()
	{
		bool num = _raiseWanted || _mode == Mode.Hidden;
		PutBack();
		if (num)
		{
			RaiseBars();
		}
	}

	private void PutBack()
	{
		ShowHiddenBars();
		_mode = Mode.Normal;
		int? stateBefore = _stateBefore;
		if (!stateBefore.HasValue)
		{
			return;
		}
		SetState(_stateBefore.Value);
		_stateBefore = null;
		try
		{
			File.Delete(Marker);
		}
		catch (Exception ex)
		{
			Log.Write("Taskbar: marker not removed: " + ex.Message);
		}
	}

	public static void RecoverFromLastRun()
	{
		try
		{
			if (!File.Exists(Marker))
			{
				return;
			}
			string s = File.ReadAllText(Marker).Trim();
			foreach (nint item in Bars())
			{
				SetWindowRgn(item, 0, redraw: true);
				if (!IsWindowVisible(item) && (Class(item) == "Shell_TrayWnd" || SecondaryBarsWanted()))
				{
					ShowWindowAsync(item, 8);
				}
			}
			LiftBars();
			if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
			{
				SetState(result);
			}
			File.Delete(Marker);
			Log.Write("Taskbar: put back as it was after the last run ended without doing so");
		}
		catch (Exception ex)
		{
			Log.Write("Taskbar: recovery: " + ex.Message);
		}
	}

	public void Dispose()
	{
		Restore();
	}

	private void StartGuard()
	{
		if (_guardStarted)
		{
			return;
		}
		string processPath = Environment.ProcessPath;
		if (processPath == null)
		{
			return;
		}
		_guardStarted = true;
		try
		{
			Process.Start(new ProcessStartInfo(processPath, $"{"--taskbar-guard"} {Environment.ProcessId}")
			{
				UseShellExecute = false,
				CreateNoWindow = true
			})?.Dispose();
		}
		catch (Exception ex) when (((ex is Win32Exception || ex is InvalidOperationException) ? 1 : 0) != 0)
		{
			Log.Write("Taskbar: the guard did not start: " + ex.Message);
		}
	}

	public static int RunGuard(string[] args)
	{
		if (args.Length < 2 || !int.TryParse(args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
		{
			return 2;
		}
		int? num = null;
		try
		{
			using Process process = Process.GetProcessById(result);
			try
			{
				_ = process.Handle;
			}
			catch (Win32Exception)
			{
			}
			Win32.EmptyWorkingSet(Win32.GetCurrentProcess());
			process.WaitForExit();
			try
			{
				num = process.ExitCode;
			}
			catch (Exception ex2) when (((ex2 is InvalidOperationException || ex2 is Win32Exception) ? 1 : 0) != 0)
			{
				Log.Write("Taskbar guard: Moku's exit code could not be read: " + ex2.Message);
			}
		}
		catch (ArgumentException)
		{
		}
		if (num.HasValue)
		{
			int valueOrDefault = num.GetValueOrDefault();
			if (valueOrDefault != 0 && CrashTrail.EndedWithoutClosing(result))
			{
				Log.Write($"Fatal (seen by the taskbar guard): Moku {result} ended without closing, exit code {CrashCapture.Describe(valueOrDefault)}");
			}
		}
		if (Mutex.TryOpenExisting("Local\\Moku.SingleInstance", out Mutex result2))
		{
			result2.Dispose();
			return 0;
		}
		RecoverFromLastRun();
		return 0;
	}

	private static void SetAutoHide(bool on)
	{
		int state = GetState();
		int num = (on ? (state | 1) : (state & -2));
		if (num != state)
		{
			SetState(num);
		}
	}

	private static int GetState()
	{
		APPBARDATA aPPBARDATA = default(APPBARDATA);
		aPPBARDATA.cbSize = (uint)Marshal.SizeOf<APPBARDATA>();
		aPPBARDATA.hWnd = ExplorerBar();
		APPBARDATA data = aPPBARDATA;
		return (int)SHAppBarMessage(4u, ref data);
	}

	private static void SetState(int state)
	{
		APPBARDATA aPPBARDATA = default(APPBARDATA);
		aPPBARDATA.cbSize = (uint)Marshal.SizeOf<APPBARDATA>();
		aPPBARDATA.hWnd = ExplorerBar();
		aPPBARDATA.lParam = state;
		APPBARDATA data = aPPBARDATA;
		SHAppBarMessage(10u, ref data);
	}

	private static nint ExplorerBar()
	{
		return Bars().FirstOrDefault((nint bar) => Class(bar) == "Shell_TrayWnd");
	}

	public static nint ExplorerTaskbar()
	{
		return ExplorerBar();
	}

	private void HideBars()
	{
		foreach (nint item in Bars())
		{
			if (_clipped.Add(item))
			{
				Clip(item);
			}
			if (IsWindowVisible(item))
			{
				ShowWindowAsync(item, 0);
				_hidden.Add(item);
			}
		}
		WatchExplorer();
	}

	private void ShowHiddenBars()
	{
		StopWatchingExplorer();
		foreach (nint item in _clipped)
		{
			if (IsWindow(item))
			{
				SetWindowRgn(item, 0, redraw: true);
			}
		}
		_clipped.Clear();
		foreach (nint item2 in _hidden)
		{
			if (IsWindow(item2) && !IsWindowVisible(item2))
			{
				ShowWindowAsync(item2, 8);
			}
		}
		_hidden.Clear();
	}

	private void RaiseBars()
	{
		_raiseWanted = false;
		LiftBars();
	}

	private static void LiftBars()
	{
		foreach (nint item in Bars())
		{
			SetWindowPos(item, HWND_TOPMOST, 0, 0, 0, 0, 16403u);
		}
		Log.Write("Taskbar: Windows' taskbar is back on top of the windows");
	}

	private static void Clip(nint bar)
	{
		nint num = CreateRectRgn(0, 0, 0, 0);
		if (SetWindowRgn(bar, num, redraw: true) == 0)
		{
			DeleteObject(num);
			Log.Write("Taskbar: Windows refused to clip its taskbar; it is hidden only");
		}
	}

	private void WatchExplorer()
	{
		nint num = ExplorerBar();
		if (num != 0 && GetWindowThreadProcessId(num, out var processId) != 0 && (processId != _hookedExplorer || _showHook == 0))
		{
			StopWatchingExplorer();
			_onShow = OnExplorerShow;
			_showHook = SetWinEventHook(32770u, 32770u, 0, _onShow, processId, 0u, 0u);
			_hookedExplorer = ((_showHook != 0) ? processId : 0u);
		}
	}

	private void StopWatchingExplorer()
	{
		if (_showHook != 0)
		{
			UnhookWinEvent(_showHook);
		}
		_showHook = 0;
		_hookedExplorer = 0u;
	}

	private void OnExplorerShow(nint hook, uint eventType, nint hwnd, int idObject, int idChild, uint thread, uint time)
	{
		try
		{
			if (idObject == 0 && _mode == Mode.Hidden && _clipped.Contains(hwnd))
			{
				ShowWindowAsync(hwnd, 0);
				_hidden.Add(hwnd);
			}
		}
		catch (Exception ex)
		{
			Log.Write("Taskbar: hiding it again: " + ex.Message);
		}
	}

	private static List<nint> Bars()
	{
		List<nint> bars = new List<nint>();
		uint self = (uint)Environment.ProcessId;
		EnumWindows(delegate(nint hwnd, nint _)
		{
			string text = Class(hwnd);
			bool flag = ((text == "Shell_TrayWnd" || text == "Shell_SecondaryTrayWnd") ? true : false);
			if (flag && GetWindowThreadProcessId(hwnd, out var processId) != 0 && processId != self)
			{
				bars.Add(hwnd);
			}
			return true;
		}, 0);
		return bars;
	}

	private static string Class(nint hwnd)
	{
		char[] array = _className ?? (_className = new char[32]);
		int classNameW = GetClassNameW(hwnd, array, array.Length);
		Span<char> span = array.AsSpan(0, Math.Max(0, classNameW));
		if (!((ReadOnlySpan<char>)span).SequenceEqual("Shell_TrayWnd".AsSpan()))
		{
			if (!((ReadOnlySpan<char>)span).SequenceEqual("Shell_SecondaryTrayWnd".AsSpan()))
			{
				return "";
			}
			return "Shell_SecondaryTrayWnd";
		}
		return "Shell_TrayWnd";
	}

	private static bool SecondaryBarsWanted()
	{
		using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced");
		return registryKey?.GetValue("MMTaskbarEnabled") is int num && num != 0;
	}

	[DllImport("shell32.dll")]
	private static extern nuint SHAppBarMessage(uint message, ref APPBARDATA data);

	[DllImport("user32.dll")]
	private static extern bool EnumWindows(EnumProc proc, nint lParam);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetClassNameW(nint hwnd, char[] name, int count);

	[DllImport("user32.dll")]
	private static extern bool IsWindowVisible(nint hwnd);

	[DllImport("user32.dll")]
	private static extern bool IsWindow(nint hwnd);

	[DllImport("user32.dll")]
	private static extern bool ShowWindowAsync(nint hwnd, int command);

	[DllImport("user32.dll")]
	private static extern uint GetWindowThreadProcessId(nint hwnd, out uint processId);

	[DllImport("user32.dll")]
	private static extern int SetWindowRgn(nint hwnd, nint region, bool redraw);

	[DllImport("user32.dll")]
	private static extern bool SetWindowPos(nint hwnd, nint insertAfter, int x, int y, int cx, int cy, uint flags);

	[DllImport("gdi32.dll")]
	private static extern nint CreateRectRgn(int left, int top, int right, int bottom);

	[DllImport("gdi32.dll")]
	private static extern bool DeleteObject(nint handle);

	[DllImport("user32.dll")]
	private static extern nint SetWinEventHook(uint eventMin, uint eventMax, nint module, WinEventProc proc, uint processId, uint threadId, uint flags);

	[DllImport("user32.dll")]
	private static extern bool UnhookWinEvent(nint hook);
}
