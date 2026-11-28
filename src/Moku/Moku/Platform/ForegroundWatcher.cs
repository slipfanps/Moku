using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Moku.Core.Taskbar;

namespace Moku.Platform;

public readonly record struct ForegroundSnapshot(
	Occlusion State,
	bool ExclusiveFullscreen,
	string OccludingProcess,
	int OccludingPid,
	string ForegroundProcess,
	int ForegroundPid,
	bool ForegroundIsGame,
	int FullscreenPid)
{
	public static readonly ForegroundSnapshot Empty = new(Occlusion.Clear, false, "", 0, "", 0, false, 0);

	public bool FullscreenActive => GameFocus.IsActive(ForegroundIsGame, ForegroundPid, OccludingPid, FullscreenPid);
}

internal sealed class ForegroundWatcher : IDisposable
{
	private const int FirstSettleMs = 140;

	private const int SecondSettleMs = 380;

	private const int TopEdgeToleranceDip = 8;

	private static readonly string[] ShellClasses = new string[4] { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd" };

	private static readonly string[] OverlayClasses = new string[3] { "CEF-OSC-WIDGET", "DiscordOverlay", "XboxGameBarOverlay" };

	private static readonly string[] ShellProcesses = new string[6] { "startmenuexperiencehost", "searchhost", "searchui", "searchapp", "shellexperiencehost", "textinputhost" };

	private readonly Win32.WinEventProc _proc;

	private string _occupantDetail = "";

	private readonly nint[] _hooks;

	private readonly Lock _gate = new Lock();

	private readonly Timer _settle;

	private int _settlePassesLeft;

	private RECT _islandScreenRect;

	private nint _islandMonitor;

	private nint _selfWindow;

	private long _lastEvaluateTicks;

	private static readonly long ThrottleTicks = Stopwatch.Frequency / 20;

	private long _lastPollTicks;

	private static readonly long PollTicks = Stopwatch.Frequency / 8;

	private long _lastHiddenRecheckTicks;

	private static readonly long HiddenRecheckTicks = Stopwatch.Frequency;

	private nint _seenForeground;

	private RECT _seenRect;

	private int _seenNotifyState;

	private nint _lastProcessWindow;

	private string _lastProcessName = "";

	private const uint EVENT_SYSTEM_MOVESIZEEND = 11u;

	private const uint EVENT_SYSTEM_MINIMIZESTART = 22u;

	private const int MonitorSlack = 2;

	private Occlusion _state;
	private bool _exclusiveFullscreen;
	private string _occludingProcess = "";
	private int _occludingPid;
	private string _foregroundProcess = "";
	private int _foregroundPid;
	private bool _foregroundIsGame;
	private int _fullscreenPid;

	private sealed class SnapshotBox(ForegroundSnapshot value)
	{
		public readonly ForegroundSnapshot Value = value;
	}

	private volatile SnapshotBox _snapshot = new(ForegroundSnapshot.Empty);

	private int _disposed;

	public ForegroundSnapshot Current => _snapshot.Value;

	public ForegroundSnapshot ReadSnapshot() => _snapshot.Value;

	public Occlusion State => _snapshot.Value.State;
	public bool ExclusiveFullscreen => _snapshot.Value.ExclusiveFullscreen;
	public string OccludingProcess => _snapshot.Value.OccludingProcess;
	public int OccludingPid => _snapshot.Value.OccludingPid;
	public string ForegroundProcess => _snapshot.Value.ForegroundProcess;
	public int ForegroundPid => _snapshot.Value.ForegroundPid;
	public bool ForegroundIsGame => _snapshot.Value.ForegroundIsGame;
	public bool FullscreenActive => _snapshot.Value.FullscreenActive;
	public int FullscreenPid => _snapshot.Value.FullscreenPid;

	public event Action<Occlusion>? StateChanged;

	public ForegroundWatcher()
	{
		_proc = OnWinEvent;
		_settle = new Timer(OnSettle, null, -1, -1);
		_hooks = new nint[3]
		{
			Hook(3u, 3u),
			Hook(11u, 11u),
			Hook(22u, 23u)
		};
	}

	private nint Hook(uint first, uint last)
	{
		return Win32.SetWinEventHook(first, last, 0, _proc, 0u, 0u, 2u);
	}

	private static bool Watched(uint eventType)
	{
		if (eventType == 3 || eventType == 11 || eventType - 22 <= 1)
		{
			return true;
		}
		return false;
	}

	public void SetIslandRect(RECT screenRect, nint selfWindow)
	{
		if (Volatile.Read(ref _disposed) != 0)
		{
			return;
		}
		using (_gate.EnterScope())
		{
			if (Volatile.Read(ref _disposed) != 0)
			{
				return;
			}
			_islandScreenRect = screenRect;
			_selfWindow = selfWindow;
			_islandMonitor = Win32.MonitorFromPoint(new POINT
			{
				X = (screenRect.Left + screenRect.Right) / 2,
				Y = (screenRect.Top + screenRect.Bottom) / 2
			}, 2u);
		}
		Reevaluate(force: true);
	}

	private void OnWinEvent(nint hook, uint eventType, nint hwnd, int idObject, int idChild, uint thread, uint time)
	{
		if (Volatile.Read(ref _disposed) != 0 || idObject != 0 || !Watched(eventType))
		{
			return;
		}
		try
		{
			Reevaluate();
			ArmSettle();
		}
		catch (Exception value)
		{
			Log.Write($"Foreground watch, event 0x{eventType:X4}: {value}");
		}
	}

	private void ArmSettle()
	{
		if (Volatile.Read(ref _disposed) != 0)
		{
			return;
		}
		Volatile.Write(ref _settlePassesLeft, 2);
		try
		{
			_settle.Change(140, -1);
		}
		catch (ObjectDisposedException)
		{
		}
	}

	private void OnSettle(object? _)
	{
		if (Volatile.Read(ref _disposed) != 0)
		{
			return;
		}
		try
		{
			Reevaluate(force: true);
		}
		catch (Exception ex)
		{
			Log.Write("Foreground watch, settle pass: " + ex);
		}
		if (Volatile.Read(ref _disposed) == 0 && Interlocked.Decrement(ref _settlePassesLeft) > 0)
		{
			try
			{
				_settle.Change(380, -1);
			}
			catch (ObjectDisposedException)
			{
			}
		}
	}

	public void Poll()
	{
		if (Volatile.Read(ref _disposed) != 0)
		{
			return;
		}
		long timestamp = Stopwatch.GetTimestamp();
		if (timestamp - _lastPollTicks < PollTicks)
		{
			return;
		}
		_lastPollTicks = timestamp;
		nint foregroundWindow = Win32.GetForegroundWindow();
		Win32.GetWindowRect(foregroundWindow, out var lpRect);
		bool flag;
		bool flag2;
		int seenNotifyState;
		using (_gate.EnterScope())
		{
			flag = foregroundWindow != _seenForeground || !Same(in lpRect, in _seenRect);
			flag2 = _state == Occlusion.Fullscreen;
			seenNotifyState = _seenNotifyState;
		}
		if (!flag)
		{
			if (!flag2 || (QueryNotifyState() == seenNotifyState && timestamp - _lastHiddenRecheckTicks < HiddenRecheckTicks))
			{
				return;
			}
			_lastHiddenRecheckTicks = timestamp;
		}
		Reevaluate(force: true);
	}

	public void Reevaluate(bool force = false)
	{
		if (Volatile.Read(ref _disposed) != 0)
		{
			return;
		}
		string? text = null;
		Occlusion occlusion;
		bool notifyStateChanged;
		using (_gate.EnterScope())
		{
			if (Volatile.Read(ref _disposed) != 0)
			{
				return;
			}
			long timestamp = Stopwatch.GetTimestamp();
			if (!force && timestamp - _lastEvaluateTicks < ThrottleTicks)
			{
				return;
			}
			_lastEvaluateTicks = timestamp;
			ForegroundSnapshot prev = _snapshot.Value;
			occlusion = Evaluate();
			ForegroundSnapshot next = new(
				occlusion,
				_exclusiveFullscreen,
				_occludingProcess,
				_occludingPid,
				_foregroundProcess,
				_foregroundPid,
				_foregroundIsGame,
				_fullscreenPid);
			if (next == prev)
			{
				return;
			}
			notifyStateChanged = next.State != prev.State
				|| next.OccludingProcess != prev.OccludingProcess
				|| next.ForegroundProcess != prev.ForegroundProcess;
			if (notifyStateChanged && next.State != prev.State && next.State != Occlusion.Clear)
			{
				text = _occupantDetail;
			}
			_state = occlusion;
			_snapshot = new SnapshotBox(next);
		}
		if (text != null)
		{
			Log.Write($"Island {occlusion}: {text}");
		}
		if (notifyStateChanged && Volatile.Read(ref _disposed) == 0)
		{
			this.StateChanged?.Invoke(_snapshot.Value.State);
		}
	}

	private Occlusion Evaluate()
	{
		nint foregroundWindow = Win32.GetForegroundWindow();
		Win32.GetWindowRect(foregroundWindow, out var lpRect);
		_seenForeground = foregroundWindow;
		_seenRect = lpRect;
		_seenNotifyState = QueryNotifyState();
		_exclusiveFullscreen = _seenNotifyState == 3 && OnIslandMonitor(foregroundWindow);
		_foregroundProcess = ProcessNameOf(foregroundWindow);
		Win32.GetWindowThreadProcessId(foregroundWindow, out var processId);
		_foregroundPid = (int)processId;
		_foregroundIsGame = !Win32.IsIconic(foregroundWindow) && OnIslandMonitor(foregroundWindow) && GameDetector.IsGame(_foregroundPid, _foregroundProcess, foregroundWindow);
		var (num, rect) = FindOccupant();
		if (num == 0)
		{
			_occludingProcess = "";
			_occludingPid = 0;
			return Occlusion.Clear;
		}
		(Occlusion State, string Process) tuple2 = Classify(num, in rect);
		var (result, _) = tuple2;
		string process = (_occludingProcess = tuple2.Process);
		_occupantDetail = Describe(num, in rect, process);
		Win32.GetWindowThreadProcessId(num, out var processId2);
		_occludingPid = (int)processId2;
		if (processId2 == (uint)Environment.ProcessId)
		{
			return Occlusion.Clear;
		}
		bool flag = OnIslandMonitor(foregroundWindow);
		if (flag)
		{
			int seenNotifyState = _seenNotifyState;
			bool flag2 = (uint)(seenNotifyState - 3) <= 1u;
			flag = flag2;
		}
		if (flag)
		{
			return Occlusion.Fullscreen;
		}
		if (_seenNotifyState == 2 && OnIslandMonitor(num) && MatchesMonitor(num, in rect))
		{
			return Occlusion.Fullscreen;
		}
		return result;
	}

	private static bool MatchesMonitor(nint window, in RECT rect)
	{
		nint hMonitor = Win32.MonitorFromWindow(window, 2u);
		MONITORINFO lpmi = new MONITORINFO
		{
			cbSize = (uint)Marshal.SizeOf<MONITORINFO>()
		};
		if (Win32.GetMonitorInfoW(hMonitor, ref lpmi) && Math.Abs(rect.Left - lpmi.rcMonitor.Left) <= 2 && Math.Abs(rect.Top - lpmi.rcMonitor.Top) <= 2 && Math.Abs(rect.Right - lpmi.rcMonitor.Right) <= 2)
		{
			return Math.Abs(rect.Bottom - lpmi.rcMonitor.Bottom) <= 2;
		}
		return false;
	}

	private static bool CaptionAboveMonitor(nint window, in RECT rect)
	{
		nint hMonitor = Win32.MonitorFromWindow(window, 2u);
		MONITORINFO lpmi = new MONITORINFO
		{
			cbSize = (uint)Marshal.SizeOf<MONITORINFO>()
		};
		if (!Win32.GetMonitorInfoW(hMonitor, ref lpmi))
		{
			return false;
		}
		int num = lpmi.rcMonitor.Top - rect.Top;
		int num2 = Math.Max(lpmi.rcMonitor.Left - rect.Left, rect.Right - lpmi.rcMonitor.Right);
		return num > num2 + 2;
	}

	private static bool HasSizingFrame(nint window)
	{
		return ((ulong)Win32.GetWindowLongPtrW(window, -16) & 0x40000uL) != 0;
	}

	private static bool CoversMonitor(nint window, in RECT rect)
	{
		nint hMonitor = Win32.MonitorFromWindow(window, 2u);
		MONITORINFO lpmi = new MONITORINFO
		{
			cbSize = (uint)Marshal.SizeOf<MONITORINFO>()
		};
		if (Win32.GetMonitorInfoW(hMonitor, ref lpmi) && rect.Left <= lpmi.rcMonitor.Left && rect.Top <= lpmi.rcMonitor.Top && rect.Right >= lpmi.rcMonitor.Right)
		{
			return rect.Bottom >= lpmi.rcMonitor.Bottom;
		}
		return false;
	}

	private static int QueryNotifyState()
	{
		if (Win32.SHQueryUserNotificationState(out var state) != 0)
		{
			return 0;
		}
		return state;
	}

	private (nint Window, RECT Rect) FindOccupant()
	{
		nint found = 0;
		RECT foundRect = default(RECT);
		nint fullscreen = 0;
		Win32.EnumWindows(delegate(nint window, nint _)
		{
			if (window == _selfWindow)
			{
				return true;
			}
			if (!Win32.IsWindowVisible(window) || Win32.IsIconic(window))
			{
				return true;
			}
			if (!Win32.GetWindowRect(window, out var lpRect))
			{
				return true;
			}
			if (lpRect.Width <= 0 || lpRect.Height <= 0)
			{
				return true;
			}
			if (!Intersects(in lpRect, in _islandScreenRect))
			{
				return true;
			}
			if (IsShellSurface(window) || IsCloaked(window) || IsOverlay(window))
			{
				return true;
			}
			if (((ulong)Win32.GetWindowLongPtrW(window, -20) & 0x20uL) != 0L)
			{
				return true;
			}
			if (found == 0)
			{
				found = window;
				foundRect = lpRect;
			}
			if (OnIslandMonitor(window) && CoversMonitor(window, in lpRect) && (!Win32.IsZoomed(window) || MatchesMonitor(window, in lpRect)))
			{
				fullscreen = window;
				return false;
			}
			return true;
		}, 0);
		uint processId = 0u;
		if (fullscreen != 0)
		{
			Win32.GetWindowThreadProcessId(fullscreen, out processId);
		}
		_fullscreenPid = (int)processId;
		return (Window: found, Rect: foundRect);
	}

	private (Occlusion State, string Process) Classify(nint window, in RECT rect)
	{
		if (window == 0 || window == _selfWindow)
		{
			return (State: Occlusion.Clear, Process: "");
		}
		if (IsShellSurface(window))
		{
			return (State: Occlusion.Clear, Process: "");
		}
		Win32.GetWindowThreadProcessId(window, out var processId);
		if (processId == (uint)Environment.ProcessId)
		{
			return (State: Occlusion.Clear, Process: "");
		}
		string text = ProcessNameOf(window);
		if (Array.IndexOf(ShellProcesses, text) >= 0)
		{
			return (State: Occlusion.Clear, Process: "");
		}
		if (Win32.IsIconic(window) || !Win32.IsWindowVisible(window) || IsCloaked(window))
		{
			return (State: Occlusion.Clear, Process: text);
		}
		if (!Win32.IsZoomed(window) && OnIslandMonitor(window) && CoversMonitor(window, in rect) && (MatchesMonitor(window, in rect) || !HasSizingFrame(window) || CaptionAboveMonitor(window, in rect)))
		{
			return (State: Occlusion.Fullscreen, Process: text);
		}
		return (State: ((Win32.IsZoomed(window) || rect.Top <= _islandScreenRect.Top + 8) && Intersects(in rect, in _islandScreenRect)) ? Occlusion.Covered : Occlusion.Clear, Process: text);
	}

	private string ProcessNameOf(nint window)
	{
		if (window == _lastProcessWindow)
		{
			return _lastProcessName;
		}
		_lastProcessWindow = window;
		_lastProcessName = "";
		try
		{
			Win32.GetWindowThreadProcessId(window, out var processId);
			if (processId != 0)
			{
				string text = GameDetector.QueryPath((int)processId);
				if (text.Length > 0)
				{
					_lastProcessName = Path.GetFileNameWithoutExtension(text).ToLowerInvariant();
				}
				else
				{
					using Process process = Process.GetProcessById((int)processId);
					_lastProcessName = process.ProcessName.ToLowerInvariant();
				}
			}
		}
		catch
		{
		}
		return _lastProcessName;
	}

	private bool OnIslandMonitor(nint window)
	{
		if (_islandMonitor != 0)
		{
			return Win32.MonitorFromWindow(window, 2u) == _islandMonitor;
		}
		return true;
	}

	private static bool IsCloaked(nint window)
	{
		if (Win32.DwmGetWindowAttribute(window, 14u, out var value, 4) == 0)
		{
			return value != 0;
		}
		return false;
	}

	[DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetClassNameW")]
	private static extern unsafe int GetClassNameW(nint hWnd, char* lpClassName, int nMaxCount);

	private static unsafe bool IsOverlay(nint window)
	{
		char* array = stackalloc char[64];
		int classNameW = GetClassNameW(window, array, 64);
		if (classNameW > 0 && classNameW < 64)
		{
			ReadOnlySpan<char> span = new ReadOnlySpan<char>(array, classNameW);
			foreach (var c in OverlayClasses)
			{
				if (span.SequenceEqual(c.AsSpan())) return true;
			}
		}
		ulong num = (ulong)Win32.GetWindowLongPtrW(window, -20);
		if ((num & 0x80080) != 524416)
		{
			return (num & 0x88) == 136;
		}
		return true;
	}

	private string Describe(nint window, in RECT rect, string process)
	{
		char[] array = new char[128];
		int classNameW = Win32.GetClassNameW(window, array, array.Length);
		char[] array2 = new char[128];
		int windowTextW = Win32.GetWindowTextW(window, array2, array2.Length);
		return $"{process} '{new string(array2, 0, Math.Max(0, windowTextW))}' class {new string(array, 0, Math.Max(0, classNameW))} at ({rect.Left},{rect.Top})-({rect.Right},{rect.Bottom}){(Win32.IsZoomed(window) ? " maximized" : "")}, island at ({_islandScreenRect.Left},{_islandScreenRect.Top})-({_islandScreenRect.Right},{_islandScreenRect.Bottom}), shell state {_seenNotifyState}";
	}

	private static unsafe bool IsShellSurface(nint window)
	{
		char* array = stackalloc char[64];
		int classNameW = GetClassNameW(window, array, 64);
		if (classNameW > 0 && classNameW < 64)
		{
			ReadOnlySpan<char> span = new ReadOnlySpan<char>(array, classNameW);
			foreach (var c in ShellClasses)
			{
				if (span.SequenceEqual(c.AsSpan())) return true;
			}
		}
		return false;
	}

	private static bool Intersects(in RECT a, in RECT b)
	{
		if (a.Left < b.Right && a.Right > b.Left && a.Top < b.Bottom)
		{
			return a.Bottom > b.Top;
		}
		return false;
	}

	private static bool Same(in RECT a, in RECT b)
	{
		if (a.Left == b.Left && a.Top == b.Top && a.Right == b.Right)
		{
			return a.Bottom == b.Bottom;
		}
		return false;
	}

	public void Dispose()
	{
		if (Interlocked.Exchange(ref _disposed, 1) != 0)
		{
			return;
		}
		StateChanged = null;
		nint[] hooks = _hooks;
		foreach (nint num in hooks)
		{
			if (num != 0)
			{
				Win32.UnhookWinEvent(num);
			}
		}
		_settle.Dispose();
		GC.KeepAlive(_proc);
	}
}
