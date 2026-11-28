using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using Moku.Core.Diagnostics;
using Moku.Platform;

namespace Moku.Services;

internal sealed class FpsService : IDisposable
{
	private sealed record Family(int[] Roots, IReadOnlyList<int> Pids);

	private const string SessionName = "Moku.Fps";

	private readonly Etw.EventRecordCallback _callback;

	private readonly Stopwatch _clock = Stopwatch.StartNew();

	private readonly FpsCounter _counter = new FpsCounter(Stopwatch.Frequency);

	private ulong _session;

	private ulong _trace = ulong.MaxValue;

	private nint _properties;

	private Thread? _pump;

	private int _seen;

	private int _presentsSeen;

	private int _diagnosed;

	private double _startedAt;

	private (uint Dxgi, uint D3D9) _enabled;

	private const double DiagnoseAfterSeconds = 10.0;

	private static readonly object GroupGate = new object();

	private static Task<bool>? _groupCheck;

	private static readonly SecurityIdentifier GroupSid = new SecurityIdentifier(WellKnownSidType.BuiltinPerformanceLoggingUsersSid, null);

	private const uint MAX_PREFERRED_LENGTH = uint.MaxValue;

	private const double FamilyRefreshSeconds = 3.0;

	private const double RetrySeconds = 5.0;

	private double _familyRefreshedAt = double.NegativeInfinity;

	private int[] _roots = Array.Empty<int>();

	private IReadOnlyList<int> _family = Array.Empty<int>();

	private volatile Family? _freshFamily;

	private int _familyReading;

	private double _retryAt;

	private static readonly bool DebugLog = Environment.GetEnvironmentVariable("MOKU_FPS_DEBUG") == "1";

	private double _debugAt;

	public FpsState State => _counter.State;

	public float? Fps
	{
		get
		{
			double? fps = _counter.Fps;
			if (fps.HasValue)
			{
				double valueOrDefault = fps.GetValueOrDefault();
				return (float)valueOrDefault;
			}
			return null;
		}
	}

	public FpsService()
	{
		_callback = OnRecord;
	}

	public static bool HasPermission()
	{
		try
		{
			using WindowsIdentity ntIdentity = WindowsIdentity.GetCurrent();
			WindowsPrincipal windowsPrincipal = new WindowsPrincipal(ntIdentity);
			return windowsPrincipal.IsInRole(WindowsBuiltInRole.Administrator) || windowsPrincipal.IsInRole(new SecurityIdentifier(WellKnownSidType.BuiltinPerformanceLoggingUsersSid, null));
		}
		catch
		{
			return false;
		}
	}

	private static string GroupName()
	{
		try
		{
			string value = ((NTAccount)GroupSid.Translate(typeof(NTAccount))).Value;
			int num = value.LastIndexOf('\\');
			return (num >= 0) ? value.Substring(num + 1) : value;
		}
		catch (Exception ex)
		{
			Log.Write("FPS group name not resolved, trying the English one: " + ex.Message);
			return "Performance Log Users";
		}
	}

	public static void CheckGroupInBackground()
	{
		lock (GroupGate)
		{
			if (_groupCheck == null)
			{
				_groupCheck = Task.Run((Func<bool>)ReadGroupMembership);
			}
		}
	}

	public static bool IsGroupMemberKnown()
	{
		CheckGroupInBackground();
		Task<bool> groupCheck;
		lock (GroupGate)
		{
			groupCheck = _groupCheck;
		}
		if (groupCheck.IsCompletedSuccessfully)
		{
			return groupCheck.Result;
		}
		return false;
	}

	public static bool IsGroupMember()
	{
		bool result = ReadGroupMembership();
		lock (GroupGate)
		{
			_groupCheck = Task.FromResult(result);
			return result;
		}
	}

	private static bool ReadGroupMembership()
	{
		nint buffer = 0;
		try
		{
			using WindowsIdentity windowsIdentity = WindowsIdentity.GetCurrent();
			SecurityIdentifier user = windowsIdentity.User;
			if ((object)user == null)
			{
				return false;
			}
			uint entriesRead;
			uint totalEntries;
			uint num = NetLocalGroupGetMembers(null, GroupName(), 0u, out buffer, uint.MaxValue, out entriesRead, out totalEntries, 0);
			if (num != 0)
			{
				Log.Write($"FPS group check failed: NetLocalGroupGetMembers {num}");
				return false;
			}
			for (int i = 0; i < entriesRead; i++)
			{
				nint num2 = Marshal.ReadIntPtr(buffer, i * IntPtr.Size);
				if (num2 != 0 && new SecurityIdentifier(num2) == user)
				{
					return true;
				}
			}
			return false;
		}
		catch (Exception ex)
		{
			Log.Write("FPS group check failed: " + ex.Message);
			return false;
		}
		finally
		{
			if (buffer != 0)
			{
				NetApiBufferFree(buffer);
			}
		}
	}

	[DllImport("netapi32.dll", CharSet = CharSet.Unicode)]
	private static extern uint NetLocalGroupGetMembers(string? server, string group, uint level, out nint buffer, uint maxLength, out uint entriesRead, out uint totalEntries, nint resumeHandle);

	[DllImport("netapi32.dll")]
	private static extern uint NetApiBufferFree(nint buffer);

	public static bool GrantPermission()
	{
		if (IsGroupMember())
		{
			return true;
		}
		try
		{
			string value;
			using (WindowsIdentity windowsIdentity = WindowsIdentity.GetCurrent())
			{
				value = windowsIdentity.Name.Replace("\"", "");
			}
			string text = GroupName().Replace("\"", "");
			Log.Write("FPS permission: adding the account to \"" + text + "\"");
			using Process process = Process.Start(new ProcessStartInfo("net.exe", $"localgroup \"{text}\" \"{value}\" /add")
			{
				UseShellExecute = true,
				Verb = "runas",
				WindowStyle = ProcessWindowStyle.Hidden
			});
			process?.WaitForExit(30000);
		}
		catch (Exception ex)
		{
			Log.Write("FPS permission not granted: " + ex.Message);
			return false;
		}
		return IsGroupMember();
	}

	public void SetTargets(int occluding, int fullscreen, int foregroundGame)
	{
		double totalSeconds = _clock.Elapsed.TotalSeconds;
		Span<int> span = stackalloc int[3];
		int length = 0;
		ReadOnlySpan<int> readOnlySpan = [occluding, fullscreen, foregroundGame];
		for (int i = 0; i < readOnlySpan.Length; i++)
		{
			int num = readOnlySpan[i];
			if (num > 0 && num != Environment.ProcessId && !((ReadOnlySpan<int>)span.Slice(0, length)).Contains(num))
			{
				span[length++] = num;
			}
		}
		span = span.Slice(0, length);
		span.Sort();
		bool flag = !((ReadOnlySpan<int>)span).SequenceEqual((ReadOnlySpan<int>)_roots);
		int[] roots = _roots;
		if (flag)
		{
			_roots = (roots = span.ToArray());
			_family = roots;
			_counter.SetCandidates(roots);
		}
		Family family = Interlocked.Exchange(ref _freshFamily, null);
		if ((object)family != null && ((ReadOnlySpan<int>)family.Roots.AsSpan()).SequenceEqual((ReadOnlySpan<int>)_roots))
		{
			_family = family.Pids;
			_counter.SetCandidates(family.Pids);
		}
		if (roots.Length == 0 || (!flag && totalSeconds - _familyRefreshedAt < 3.0) || Interlocked.CompareExchange(ref _familyReading, 1, 0) != 0)
		{
			return;
		}
		_familyRefreshedAt = totalSeconds;
		Task.Run(delegate
		{
			try
			{
				List<int> list = new List<int>();
				int[] array = roots;
				for (int j = 0; j < array.Length; j++)
				{
					foreach (int item in ProcessTree.Descendants(array[j]))
					{
						if (!list.Contains(item))
						{
							list.Add(item);
						}
					}
				}
				_freshFamily = new Family(roots, list);
			}
			catch (Exception ex)
			{
				Log.Write("FPS process tree: " + ex.Message);
			}
			finally
			{
				Volatile.Write(ref _familyReading, 0);
			}
		});
	}

	public void Start()
	{
		if (!_counter.NeedsTrace)
		{
			return;
		}
		double totalSeconds = _clock.Elapsed.TotalSeconds;
		if (totalSeconds < _retryAt)
		{
			return;
		}
		_retryAt = totalSeconds + 5.0;
		if (!HasPermission())
		{
			_counter.MarkNoPermission();
			return;
		}
		_properties = Etw.AllocProperties();
		Etw.ControlTraceW(0uL, "Moku.Fps", _properties, 1u);
		Marshal.FreeHGlobal(_properties);
		_properties = Etw.AllocProperties();
		uint num = Etw.StartTraceW(out _session, "Moku.Fps", _properties);
		if (num == 87)
		{
			Log.Write("FPS trace: no millisecond flush here; handing frames over once a second");
			Marshal.FreeHGlobal(_properties);
			_properties = Etw.AllocProperties(fastFlush: false);
			num = Etw.StartTraceW(out _session, "Moku.Fps", _properties);
		}
		if (num != 0)
		{
			Log.Write($"FPS trace could not start: {num}");
			Cleanup();
			_counter.MarkFailed(num == 5);
			return;
		}
		_enabled = (Dxgi: Enable(PresentEvents.Dxgi, 42), D3D9: Enable(PresentEvents.D3D9, 1));
		(uint, uint) enabled = _enabled;
		if (enabled.Item1 != 0 || enabled.Item2 != 0)
		{
			Log.Write($"FPS trace: enabling the providers returned DXGI {_enabled.Dxgi}, D3D9 {_enabled.D3D9}");
		}
		if (_enabled.Dxgi != 0 && _enabled.D3D9 != 0)
		{
			Cleanup();
			_counter.MarkFailed(_enabled.Dxgi == 5 || _enabled.D3D9 == 5);
			return;
		}
		nint num2 = Marshal.StringToHGlobalUni("Moku.Fps");
		Etw.EVENT_TRACE_LOGFILEW eVENT_TRACE_LOGFILEW = default(Etw.EVENT_TRACE_LOGFILEW);
		eVENT_TRACE_LOGFILEW.LoggerName = num2;
		eVENT_TRACE_LOGFILEW.ProcessTraceMode = 268439808u;
		eVENT_TRACE_LOGFILEW.EventRecordCallback = Marshal.GetFunctionPointerForDelegate(_callback);
		Etw.EVENT_TRACE_LOGFILEW logfile = eVENT_TRACE_LOGFILEW;
		_trace = Etw.OpenTraceW(ref logfile);
		Marshal.FreeHGlobal(num2);
		if (_trace == ulong.MaxValue)
		{
			Log.Write($"FPS trace could not be opened: {Marshal.GetLastWin32Error()}");
			Cleanup();
			_counter.MarkFailed(denied: false);
			return;
		}
		_startedAt = _clock.Elapsed.TotalSeconds;
		_counter.MarkRunning(Stopwatch.GetTimestamp());
		_retryAt = 0.0;
		_seen = 0;
		_presentsSeen = 0;
		_diagnosed = 0;
		ulong handle = _trace;
		_pump = new Thread((ThreadStart)delegate
		{
			Etw.ProcessTrace(new ulong[1] { handle }, 1u, 0, 0);
		})
		{
			IsBackground = true,
			Name = "Moku FPS"
		};
		_pump.Start();
	}

	private uint Enable(Guid provider, ushort presentStart)
	{
		ulong session = _session;
		Guid provider2 = provider;
		ushort reference = presentStart;
		uint num = Etw.EnableEvents(session, provider2, 4, new ReadOnlySpan<ushort>(in reference));
		if (num == 0)
		{
			return num;
		}
		Log.Write($"FPS trace: the event filter for {provider} returned {num}; enabling the whole provider");
		return Etw.EnableTraceEx2(_session, ref provider, 1u, 4, 0uL, 0uL, 0u, 0);
	}

	private unsafe void OnRecord(nint record)
	{
		Interlocked.Increment(ref _seen);
		int pid = Marshal.ReadInt32(record, 12);
		long timestamp = Marshal.ReadInt64(record, 16);
		ushort eventId = (ushort)Marshal.ReadInt16(record, 40);
		Guid provider = *(Guid*)(record + 24);
		ulong swapchain = 0uL;
		bool flag = ((ushort)Marshal.ReadInt16(record, 4) & 0x20) != 0;
		int num = (flag ? 4 : 8);
		if ((ushort)Marshal.ReadInt16(record, 86) >= num)
		{
			nint num2 = Marshal.ReadIntPtr(record, 96);
			if (num2 != 0)
			{
				swapchain = (ulong)(flag ? ((uint)Marshal.ReadInt32(num2)) : Marshal.ReadInt64(num2));
			}
		}
		if (PresentEvents.IsPresentStart(provider, eventId))
		{
			Interlocked.Increment(ref _presentsSeen);
		}
		_counter.Count(pid, provider, eventId, swapchain, timestamp);
	}

	public void Sample()
	{
		double totalSeconds = _clock.Elapsed.TotalSeconds;
		_counter.Sample(Stopwatch.GetTimestamp());
		if (_counter.State == FpsState.Running && totalSeconds - _startedAt >= 10.0 && Interlocked.Exchange(ref _diagnosed, 1) == 0)
		{
			int num = Volatile.Read(in _presentsSeen);
			object message;
			if (num != 0)
			{
				DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(70, 4);
				defaultInterpolatedStringHandler.AppendLiteral("FPS trace: ");
				defaultInterpolatedStringHandler.AppendFormatted(num);
				defaultInterpolatedStringHandler.AppendLiteral(" presents from all processes in ");
				defaultInterpolatedStringHandler.AppendFormatted(10.0, "F0");
				defaultInterpolatedStringHandler.AppendLiteral(" s, candidates [");
				defaultInterpolatedStringHandler.AppendFormatted(string.Join(",", _family));
				defaultInterpolatedStringHandler.AppendLiteral("], reading ");
				double? fps = _counter.Fps;
				object value;
				if (fps.HasValue)
				{
					double valueOrDefault = fps.GetValueOrDefault();
					value = $"{valueOrDefault:F0} from pid {_counter.Source}";
				}
				else
				{
					value = "none";
				}
				defaultInterpolatedStringHandler.AppendFormatted((string?)value);
				message = defaultInterpolatedStringHandler.ToStringAndClear();
			}
			else
			{
				message = $"FPS trace: no Present events in {10.0:F0} s with a game in front ({Volatile.Read(in _seen)} events of any kind; candidates [{string.Join(",", _family)}]; providers enabled DXGI {_enabled.Dxgi}, D3D9 {_enabled.D3D9})";
			}
			Log.Write((string)message);
		}
		if (DebugLog && totalSeconds - _debugAt >= 1.0)
		{
			_debugAt = totalSeconds;
			DefaultInterpolatedStringHandler defaultInterpolatedStringHandler2 = new DefaultInterpolatedStringHandler(41, 3);
			defaultInterpolatedStringHandler2.AppendLiteral("FPS debug: seen ");
			defaultInterpolatedStringHandler2.AppendFormatted(_seen);
			defaultInterpolatedStringHandler2.AppendLiteral(", candidates [");
			defaultInterpolatedStringHandler2.AppendFormatted(string.Join(",", _family));
			defaultInterpolatedStringHandler2.AppendLiteral("], reading ");
			double? fps = _counter.Fps;
			object value2;
			if (fps.HasValue)
			{
				double valueOrDefault2 = fps.GetValueOrDefault();
				value2 = $"{valueOrDefault2:F1} from pid {_counter.Source}";
			}
			else
			{
				value2 = "none";
			}
			defaultInterpolatedStringHandler2.AppendFormatted((string?)value2);
			Log.Write(defaultInterpolatedStringHandler2.ToStringAndClear());
		}
	}

	public void Stop()
	{
		if (_counter.State == FpsState.Running)
		{
			Cleanup(waitForPump: false);
		}
		_counter.MarkStopped();
		_retryAt = 0.0;
	}

	private void Cleanup(bool waitForPump = true)
	{
		if (_trace != ulong.MaxValue)
		{
			Etw.CloseTrace(_trace);
			_trace = ulong.MaxValue;
		}
		if (_session != 0L)
		{
			Etw.ControlTraceW(_session, null, _properties, 1u);
			_session = 0uL;
		}
		Thread pump = _pump;
		_pump = null;
		if (pump != null && waitForPump)
		{
			pump.Join(2000);
		}
		if (_properties != 0)
		{
			Marshal.FreeHGlobal(_properties);
		}
		_properties = 0;
	}

	public void Dispose()
	{
		Cleanup();
		GC.KeepAlive(_callback);
	}
}
