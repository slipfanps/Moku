using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;
using Moku.Core.Activities;
using Moku.Platform;

namespace Moku.Services;

internal sealed class PrivacyService : IDisposable
{
	private sealed class RunningApps
	{
		private readonly Dictionary<string, bool> _executables = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

		private HashSet<string>? _runningNames;

		private int[]? _pids;

		private HashSet<string>? _packages;

		private bool _packagesUnknown;

		private const uint PROCESS_QUERY_LIMITED_INFORMATION = 4096u;

		private const int PACKAGE_FAMILY_NAME_MAX_LENGTH = 127;

		private void EnsureSnapshot()
		{
			if (_runningNames != null)
			{
				return;
			}
			HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			Process[] processes = Process.GetProcesses();
			int[] pids = new int[processes.Length];
			for (int i = 0; i < processes.Length; i++)
			{
				Process p = processes[i];
				using (p)
				{
					pids[i] = p.Id;
					try
					{
						string procName = p.ProcessName;
						if (!string.IsNullOrEmpty(procName))
						{
							names.Add(procName);
						}
					}
					catch
					{
					}
				}
			}
			_runningNames = names;
			_pids = pids;
		}

		public bool IsExecutableRunning(string keyName)
		{
			if (_executables.TryGetValue(keyName, out var value))
			{
				return value;
			}
			bool flag = Check(keyName);
			_executables[keyName] = flag;
			return flag;
		}

		private bool Check(string keyName)
		{
			string? text = SensorConsent.ExecutableName(keyName);
			if (text == null)
			{
				return true;
			}
			EnsureSnapshot();
			return _runningNames!.Contains(Path.GetFileNameWithoutExtension(text));
		}

		public bool? IsPackageRunning(string family)
		{
			if (_packages == null && !_packagesUnknown)
			{
				ReadPackages();
			}
			if (!_packagesUnknown)
			{
				return _packages!.Contains(family);
			}
			return null;
		}

		private void ReadPackages()
		{
			EnsureSnapshot();
			HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			try
			{
				char[] array = new char[128];
				int[] pids = _pids!;
				foreach (int pid in pids)
				{
					nint num = OpenProcess(4096u, inherit: false, (uint)pid);
					if (num == 0)
					{
						continue;
					}
					try
					{
						uint length = (uint)array.Length;
						if (GetPackageFamilyName(num, ref length, array) == 0 && length > 1)
						{
							hashSet.Add(new string(array, 0, (int)(length - 1)));
						}
					}
					finally
					{
						CloseHandle(num);
					}
				}
				_packages = hashSet;
			}
			catch (Exception ex) when (((ex is EntryPointNotFoundException || ex is DllNotFoundException) ? 1 : 0) != 0)
			{
				_packagesUnknown = true;
			}
		}

		[DllImport("kernel32.dll", SetLastError = true)]
		private static extern nint OpenProcess(uint access, bool inherit, uint processId);

		[DllImport("kernel32.dll")]
		private static extern bool CloseHandle(nint handle);

		[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
		private static extern int GetPackageFamilyName(nint process, ref uint length, char[] name);
	}

	private const string ConsentStore = "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\CapabilityAccessManager\\ConsentStore";

	private static readonly string[] ScreenCapabilities = new string[2] { "graphicsCaptureProgrammatic", "graphicsCaptureWithoutBorder" };

	private const int RecheckMilliseconds = 5000;

	private static readonly SensorConsent.Self Self = new SensorConsent.Self(Environment.ProcessPath ?? "", PackageIdentity.FamilyName);

	private readonly List<RegistryWatcher> _watchers = new List<RegistryWatcher>();

	private readonly Timer _recheck;

	private bool _micInUse;

	private bool _disposed;

	private readonly object _refreshGate = new object();

	private IReadOnlyList<string> _micUsers = Array.Empty<string>();

	private IReadOnlyCollection<string> _ignored = (IReadOnlyCollection<string>)(object)Array.Empty<string>();

	private long _reads;

	private readonly CallCaptures _callCaptures = new CallCaptures();

	private readonly CallStreams _callStreams = new CallStreams();

	private readonly GpuEncodeTime _encodeTime = new GpuEncodeTime();

	public PrivacySnapshot Snapshot { get; private set; } = PrivacySnapshot.Empty;

	public IReadOnlyList<SensorUse> Users { get; private set; } = Array.Empty<SensorUse>();

	public IReadOnlyList<SensorUse> Heeded { get; private set; } = Array.Empty<SensorUse>();

	public event Action? Changed;

	public PrivacyService()
	{
		_recheck = new Timer(delegate
		{
			Refresh();
		}, null, -1, -1);
	}

	public void Start()
	{
		Watch("webcam");
		string[] screenCapabilities = ScreenCapabilities;
		foreach (string capability in screenCapabilities)
		{
			Watch(capability);
		}
		Refresh();
	}

	private void Watch(string capability)
	{
		RegistryWatcher registryWatcher = new RegistryWatcher("SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\CapabilityAccessManager\\ConsentStore\\" + capability);
		if (!registryWatcher.IsWatching)
		{
			registryWatcher.Dispose();
			Log.Write("Privacy: no consent store for " + capability + " on this build.");
		}
		else
		{
			registryWatcher.Changed += Refresh;
			_watchers.Add(registryWatcher);
		}
	}

	public void SetMicrophone(bool inUse)
	{
		lock (_refreshGate)
		{
			if (_micInUse == inUse)
			{
				return;
			}
			_micInUse = inUse;
		}
		RefreshSoon();
	}

	public void SetMicrophone(bool inUse, IReadOnlyList<string> users)
	{
		lock (_refreshGate)
		{
			_callCaptures.ObserveMicrophone(users, DateTime.UtcNow.ToFileTimeUtc());
			if (_micInUse == inUse && _micUsers.SequenceEqual<string>(users, StringComparer.OrdinalIgnoreCase))
			{
				return;
			}
			_micInUse = inUse;
			_micUsers = users;
		}
		RefreshSoon();
	}

	public void SetIgnored(IReadOnlyCollection<string> ignored)
	{
		lock (_refreshGate)
		{
			if (_ignored.SequenceEqual<string>(ignored, StringComparer.OrdinalIgnoreCase))
			{
				return;
			}
			_ignored = ignored;
		}
		RefreshSoon();
	}

	private void RefreshSoon()
	{
		ThreadPool.QueueUserWorkItem(delegate
		{
			Refresh();
		});
	}

	private void Refresh()
	{
		long num;
		IReadOnlyCollection<string> ignored;
		IReadOnlyList<string> readOnlyList;
		bool flag;
		lock (_refreshGate)
		{
			if (_disposed)
			{
				return;
			}
			num = ++_reads;
			bool micInUse = _micInUse;
			IReadOnlyList<string> micUsers = _micUsers;
			ignored = _ignored;
			readOnlyList = micUsers;
			flag = micInUse;
		}
		// Moku itself (the voice assistant listening, the camera mirror) never lights the indicator: the
		// assistant shows its own state. When Moku is the only user, the microphone counts as idle.
		IReadOnlyList<string> others = readOnlyList.Where((string id) => !IsSelf(id)).ToArray();
		if (readOnlyList.Count > 0 && others.Count == 0)
		{
			flag = false;
		}
		readOnlyList = others;
		RunningApps processes = new RunningApps();
		IReadOnlyList<(SensorUse Use, long Start)> source = LiveApps("webcam", Sensor.Camera, processes);
		(SensorUse Use, long Start)[] source2 = ScreenCapabilities.SelectMany((string c) => LiveApps(c, Sensor.Screen, processes)).ToArray();
		bool flag2 = source.Count > 0;
		bool flag3 = source2.Length > 0;
		IReadOnlyList<string> readOnlyList2 = CallStreams.Watched(readOnlyList);
		IReadOnlyList<CallStreams.Sample> samples = EncodeSamples(readOnlyList2);
		long now = DateTime.UtcNow.ToFileTimeUtc();
		lock (_refreshGate)
		{
			if (_disposed || num != _reads)
			{
				return;
			}
			_callCaptures.Keep(source2.Select(((SensorUse Use, long Start) s) => (Id: s.Use.Id, Start: s.Start)));
			SensorUse[] captures = (from s in source2
				where _callCaptures.Counts(s.Use.Id, s.Start)
				select s.Use).ToArray();
			SensorUse[] array = (from app in _callStreams.Sending(samples, (IReadOnlyCollection<string>)(object)source.Select<(SensorUse, long), string>(((SensorUse Use, long Start) c) => c.Use.Id).ToArray(), now)
				where !captures.Any((SensorUse c) => SensorApps.Key(c.Id) == SensorApps.Key(app))
				select new SensorUse(Sensor.Screen, app)).ToArray();
			List<SensorUse> list = new List<SensorUse>();
			list.AddRange(readOnlyList.Select((string id) => new SensorUse(Sensor.Microphone, id)));
			list.AddRange(source.Select<(SensorUse, long), SensorUse>(((SensorUse Use, long Start) c) => c.Use));
			list.AddRange(captures);
			list.AddRange(array);
			list.RemoveAll((SensorUse u) => IsSelf(u.Id));
			IReadOnlyList<SensorUse> readOnlyList3 = new global::_003C_003Ez__ReadOnlyList<SensorUse>(list);
			IReadOnlyList<SensorUse> readOnlyList4 = SensorApps.Heeded(readOnlyList3, ignored);
			PrivacySnapshot privacySnapshot = new PrivacySnapshot(flag && (readOnlyList.Count == 0 || readOnlyList4.Any((SensorUse u) => u.Sensor == Sensor.Microphone)), flag2 && readOnlyList4.Any((SensorUse u) => u.Sensor == Sensor.Camera), (flag3 || array.Length != 0) && readOnlyList4.Any((SensorUse u) => u.Sensor == Sensor.Screen));
			_recheck.Change((flag2 || flag3 || readOnlyList2.Count > 0) ? 5000 : (-1), -1);
			bool flag4 = readOnlyList3.SequenceEqual(Users) && readOnlyList4.SequenceEqual(Heeded);
			if (privacySnapshot == Snapshot && flag4)
			{
				return;
			}
			Users = readOnlyList3;
			Heeded = readOnlyList4;
			Snapshot = privacySnapshot;
		}
		this.Changed?.Invoke();
	}

	private static readonly string SelfKey = SensorApps.Key(Environment.ProcessPath ?? "Moku.exe");

	internal static bool IsSelf(string id)
	{
		if (string.IsNullOrWhiteSpace(id))
		{
			return false;
		}
		string key = SensorApps.Key(id);
		if (key.Length > 0 && (key == SelfKey || key == "moku"))
		{
			return true;
		}
		string family = PackageIdentity.FamilyName ?? "";
		if (family.Length > 0)
		{
			return id.Contains(family, StringComparison.OrdinalIgnoreCase);
		}
		return false;
	}

	private static IReadOnlyList<(SensorUse Use, long Start)> LiveApps(string capability, Sensor sensor, RunningApps processes)
	{
		List<(SensorUse, long)> list = new List<(SensorUse, long)>();
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\CapabilityAccessManager\\ConsentStore\\" + capability);
			if (registryKey == null)
			{
				return list;
			}
			string[] subKeyNames = registryKey.GetSubKeyNames();
			foreach (string text in subKeyNames)
			{
				using RegistryKey registryKey2 = registryKey.OpenSubKey(text);
				if (registryKey2 == null)
				{
					continue;
				}
				if (IsLive(registryKey2, text, nonPackaged: false, processes))
				{
					list.Add((new SensorUse(sensor, text), StartOf(registryKey2)));
				}
				string[] subKeyNames2 = registryKey2.GetSubKeyNames();
				foreach (string text2 in subKeyNames2)
				{
					using RegistryKey registryKey3 = registryKey2.OpenSubKey(text2);
					if (registryKey3 != null && IsLive(registryKey3, text2, nonPackaged: true, processes))
					{
						list.Add((new SensorUse(sensor, SensorApps.FromConsentKey(text2)), StartOf(registryKey3)));
					}
				}
			}
		}
		catch (Exception ex)
		{
			Log.Write("Privacy apps for " + capability + ": " + ex.Message);
		}
		return list;
	}

	private static bool IsLive(RegistryKey usage, string name, bool nonPackaged, RunningApps processes)
	{
		return SensorConsent.IsLive(new SensorConsent.Entry(name, nonPackaged, usage.GetValue("LastUsedTimeStart") as long?, usage.GetValue("LastUsedTimeStop") as long?), Self, processes.IsExecutableRunning, processes.IsPackageRunning);
	}

	private static long StartOf(RegistryKey usage)
	{
		return (usage.GetValue("LastUsedTimeStart") as long?).GetValueOrDefault();
	}

	private IReadOnlyList<CallStreams.Sample> EncodeSamples(IReadOnlyList<string> watched)
	{
		if (watched.Count == 0)
		{
			return Array.Empty<CallStreams.Sample>();
		}
		List<CallStreams.Sample> list = new List<CallStreams.Sample>();
		foreach (string item in watched)
		{
			try
			{
				Process[] processesByName = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(item));
				foreach (Process process in processesByName)
				{
					using (process)
					{
						list.Add(new CallStreams.Sample(item, process.Id, _encodeTime.Of(process.Id)));
					}
				}
			}
			catch (Exception ex)
			{
				Log.Write("Privacy encode time for " + SensorApps.Key(item) + ": " + ex.Message);
			}
		}
		return list;
	}

	public static IReadOnlyList<string> RecentApps()
	{
		List<string> list = new List<string>();
		DateTimeOffset now = DateTimeOffset.Now;
		string text = "microphone";
		string text2 = "webcam";
		string[] screenCapabilities = ScreenCapabilities;
		int num = 0;
		string[] array = new string[2 + screenCapabilities.Length];
		array[num] = text;
		num++;
		array[num] = text2;
		num++;
		ReadOnlySpan<string> readOnlySpan = new ReadOnlySpan<string>(screenCapabilities);
		readOnlySpan.CopyTo(new Span<string>(array).Slice(num, readOnlySpan.Length));
		num += readOnlySpan.Length;
		string[] array2 = array;
		foreach (string text3 in array2)
		{
			try
			{
				using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\CapabilityAccessManager\\ConsentStore\\" + text3);
				if (registryKey == null)
				{
					continue;
				}
				array = registryKey.GetSubKeyNames();
				foreach (string text4 in array)
				{
					using RegistryKey registryKey2 = registryKey.OpenSubKey(text4);
					if (registryKey2 == null)
					{
						continue;
					}
					if (IsRecent(registryKey2, now))
					{
						list.Add(text4);
					}
					screenCapabilities = registryKey2.GetSubKeyNames();
					foreach (string text5 in screenCapabilities)
					{
						using RegistryKey registryKey3 = registryKey2.OpenSubKey(text5);
						if (registryKey3 != null && IsRecent(registryKey3, now))
						{
							list.Add(SensorApps.FromConsentKey(text5));
						}
					}
				}
			}
			catch (Exception ex)
			{
				Log.Write("Privacy recent apps for " + text3 + ": " + ex.Message);
			}
		}
		return SensorApps.Distinct(list);
	}

	private static bool IsRecent(RegistryKey usage, DateTimeOffset now)
	{
		if (usage.GetValue("LastUsedTimeStart") != null && usage.GetValue("LastUsedTimeStop") is long lastStop)
		{
			return SensorApps.IsRecent(lastStop, now);
		}
		return false;
	}

	private static bool IsCapabilityInUse(string capability, RunningApps processes)
	{
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\CapabilityAccessManager\\ConsentStore\\" + capability);
			return registryKey != null && IsAnyChildInUse(registryKey, nonPackaged: false, processes);
		}
		catch (Exception ex)
		{
			Log.Write("Privacy read for " + capability + " failed: " + ex.Message);
			return false;
		}
	}

	private static bool IsAnyChildInUse(RegistryKey key, bool nonPackaged, RunningApps processes)
	{
		string[] subKeyNames = key.GetSubKeyNames();
		foreach (string name in subKeyNames)
		{
			using RegistryKey registryKey = key.OpenSubKey(name);
			if (registryKey != null)
			{
				if (IsLive(registryKey, name, nonPackaged, processes))
				{
					return true;
				}
				if (!nonPackaged && IsAnyChildInUse(registryKey, nonPackaged: true, processes))
				{
					return true;
				}
			}
		}
		return false;
	}

	public void Dispose()
	{
		lock (_refreshGate)
		{
			_disposed = true;
		}
		_recheck.Dispose();
		foreach (RegistryWatcher watcher in _watchers)
		{
			watcher.Dispose();
		}
		_watchers.Clear();
	}
}
