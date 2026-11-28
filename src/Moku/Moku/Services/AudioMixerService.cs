using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using Moku.Core.Media;
using Moku.Platform;
using SkiaSharp;

namespace Moku.Services;

internal sealed class AudioMixerService : IDisposable
{
	private const int PollIntervalMs = 100;

	private const int MaxIcons = 48;

	private const int MaxRetiredIcons = 64;

	private sealed class IconEntry(string key, SKImage? image)
	{
		public readonly string Key = key;

		public readonly SKImage? Image = image;

		public LinkedListNode<IconEntry>? Node;
	}

	private readonly object _sessionGate = new object();

	private readonly object _timerGate = new object();

	private readonly object _iconGate = new object();

	private Dictionary<string, List<AudioSessionControl>> _sessions = new Dictionary<string, List<AudioSessionControl>>(StringComparer.Ordinal);

	private MMDevice? _device;

	private IReadOnlyList<AudioMixerEntry> _entries = Array.Empty<AudioMixerEntry>();

	private Timer? _timer;

	private bool _watching;

	private int _demoMode;

	private int _disposedFlag;

	private int _refreshInFlight;

	private int _refreshQueued;

	private int _rebindRequested;

	private long _mutationEpoch;

	private readonly Dictionary<string, string> _exePaths = new Dictionary<string, string>(StringComparer.Ordinal);

	private readonly Dictionary<string, IconEntry> _icons = new Dictionary<string, IconEntry>(StringComparer.Ordinal);

	private readonly LinkedList<IconEntry> _iconLru = new LinkedList<IconEntry>();

	private readonly HashSet<string> _pendingIcons = new HashSet<string>(StringComparer.Ordinal);

	private readonly List<SKImage> _retiredIcons = new List<SKImage>();

	public IReadOnlyList<AudioMixerEntry> Entries => Volatile.Read(ref _entries);

	public bool IsWatching => Volatile.Read(ref _watching);

	public event Action? Changed;

	public void SetWatching(bool watching)
	{
		bool startRefresh = false;
		lock (_timerGate)
		{
			if (Volatile.Read(ref _disposedFlag) != 0)
			{
				Volatile.Write(ref _watching, false);
				return;
			}
			bool active = watching && Volatile.Read(ref _demoMode) == 0;
			if (active == _watching)
			{
				return;
			}
			Volatile.Write(ref _watching, active);
			if (active)
			{
				if (_timer == null)
				{
					_timer = new Timer(OnTimerTick, null, PollIntervalMs, PollIntervalMs);
				}
				else
				{
					_timer.Change(PollIntervalMs, PollIntervalMs);
				}
				startRefresh = true;
			}
			else
			{
				_timer?.Change(Timeout.Infinite, Timeout.Infinite);
			}
		}
		if (startRefresh)
		{
			Refresh();
		}
	}

	public void Refresh()
	{
		if (Volatile.Read(ref _disposedFlag) != 0 || Volatile.Read(ref _demoMode) != 0)
		{
			return;
		}
		Volatile.Write(ref _refreshQueued, 1);
		if (Interlocked.CompareExchange(ref _refreshInFlight, 1, 0) == 0)
		{
			Task.Run(RefreshLoopAsync);
		}
	}

	public void Rebind()
	{
		if (Volatile.Read(ref _disposedFlag) != 0 || Volatile.Read(ref _demoMode) != 0)
		{
			return;
		}
		Volatile.Write(ref _rebindRequested, 1);
		bool hasSessions;
		lock (_sessionGate)
		{
			hasSessions = _sessions.Count > 0 || _device != null;
		}
		if (IsWatching || hasSessions)
		{
			Refresh();
		}
	}

	public void SetVolume(string key, float volume)
	{
		if (Volatile.Read(ref _disposedFlag) != 0 || string.IsNullOrWhiteSpace(key))
		{
			return;
		}
		string normalizedKey = NormalizeEntryKey(key);
		if (normalizedKey.Length == 0)
		{
			return;
		}
		float clamped = AudioMixerLogic.ClampVolume(volume);
		bool updated = false;
		lock (_sessionGate)
		{
			if (Volatile.Read(ref _disposedFlag) != 0)
			{
				return;
			}
			Interlocked.Increment(ref _mutationEpoch);
			if (Volatile.Read(ref _demoMode) == 0 && _sessions.TryGetValue(normalizedKey, out List<AudioSessionControl>? list))
			{
				foreach (AudioSessionControl session in list)
				{
					try
					{
						SimpleAudioVolume vol = session.SimpleAudioVolume;
						vol.Volume = clamped;
						if (clamped > 0f && vol.Mute)
						{
							vol.Mute = false;
						}
					}
					catch (Exception ex) when (ex is COMException || ex is InvalidOperationException)
					{
					}
				}
			}
			IReadOnlyList<AudioMixerEntry> current = _entries;
			for (int i = 0; i < current.Count; i++)
			{
				if (string.Equals(current[i].Key, normalizedKey, StringComparison.Ordinal))
				{
					AudioMixerEntry[] next = new AudioMixerEntry[current.Count];
					for (int j = 0; j < current.Count; j++)
					{
						AudioMixerEntry item = current[j];
						next[j] = (j == i)
							? item with { Volume = clamped, Muted = clamped > 0f ? false : item.Muted }
							: item;
					}
					Volatile.Write(ref _entries, next);
					updated = true;
					break;
				}
			}
		}
		if (updated && Volatile.Read(ref _disposedFlag) == 0)
		{
			Changed?.Invoke();
		}
	}

	public void ToggleMute(string key)
	{
		if (Volatile.Read(ref _disposedFlag) != 0 || string.IsNullOrWhiteSpace(key))
		{
			return;
		}
		string normalizedKey = NormalizeEntryKey(key);
		if (normalizedKey.Length == 0)
		{
			return;
		}
		bool updated = false;
		lock (_sessionGate)
		{
			if (Volatile.Read(ref _disposedFlag) != 0)
			{
				return;
			}
			IReadOnlyList<AudioMixerEntry> current = _entries;
			int targetIndex = -1;
			bool nextMuted = false;
			for (int i = 0; i < current.Count; i++)
			{
				if (string.Equals(current[i].Key, normalizedKey, StringComparison.Ordinal))
				{
					targetIndex = i;
					nextMuted = !current[i].Muted;
					break;
				}
			}
			if (targetIndex < 0)
			{
				return;
			}
			Interlocked.Increment(ref _mutationEpoch);
			if (Volatile.Read(ref _demoMode) == 0 && _sessions.TryGetValue(normalizedKey, out List<AudioSessionControl>? list))
			{
				foreach (AudioSessionControl session in list)
				{
					try
					{
						session.SimpleAudioVolume.Mute = nextMuted;
					}
					catch (Exception ex) when (ex is COMException || ex is InvalidOperationException)
					{
					}
				}
			}
			AudioMixerEntry[] next = new AudioMixerEntry[current.Count];
			for (int j = 0; j < current.Count; j++)
			{
				AudioMixerEntry item = current[j];
				next[j] = (j == targetIndex) ? (item with { Muted = nextMuted }) : item;
			}
			Volatile.Write(ref _entries, next);
			updated = true;
		}
		if (updated && Volatile.Read(ref _disposedFlag) == 0)
		{
			Changed?.Invoke();
		}
	}

	public SKImage? IconFor(string key)
	{
		if (Volatile.Read(ref _disposedFlag) != 0 || string.IsNullOrWhiteSpace(key) || string.Equals(key, AudioMixerLogic.SystemSoundsKey, StringComparison.Ordinal))
		{
			return null;
		}
		string? pathToLoad = null;
		lock (_iconGate)
		{
			if (Volatile.Read(ref _disposedFlag) != 0)
			{
				return null;
			}
			if (_icons.TryGetValue(key, out IconEntry? existing))
			{
				if (existing.Node != null && existing.Node.List == _iconLru && !object.ReferenceEquals(_iconLru.First, existing.Node))
				{
					_iconLru.Remove(existing.Node);
					_iconLru.AddFirst(existing.Node);
				}
				return existing.Image;
			}
			if (!_pendingIcons.Contains(key) && _exePaths.TryGetValue(key, out string? exePath) && !string.IsNullOrWhiteSpace(exePath))
			{
				_pendingIcons.Add(key);
				pathToLoad = exePath;
			}
		}
		if (pathToLoad != null)
		{
			Task.Run(() => LoadIconAsync(key, pathToLoad));
		}
		return null;
	}

	public void SeedDemoEntries()
	{
		if (Volatile.Read(ref _disposedFlag) != 0)
		{
			return;
		}
		Volatile.Write(ref _demoMode, 1);
		lock (_timerGate)
		{
			Volatile.Write(ref _watching, false);
			_timer?.Change(Timeout.Infinite, Timeout.Infinite);
		}
		Dictionary<string, List<AudioSessionControl>> oldSessions;
		MMDevice? oldDevice;
		IReadOnlyList<AudioMixerEntry> seeded = AudioMixerLogic.SortEntries(new AudioMixerEntry[]
		{
			new AudioMixerEntry("spotify", "Spotify", 0.78f, Muted: false, Peak: 0.46f, IsActive: true, IsSystemSounds: false),
			new AudioMixerEntry("discord", "Discord", 0.64f, Muted: false, Peak: 0.22f, IsActive: true, IsSystemSounds: false),
			new AudioMixerEntry("chrome", "Google Chrome", 0.50f, Muted: false, Peak: 0.12f, IsActive: true, IsSystemSounds: false),
			new AudioMixerEntry("vlc", "VLC", 0.35f, Muted: true, Peak: 0.00f, IsActive: false, IsSystemSounds: false),
			new AudioMixerEntry(AudioMixerLogic.SystemSoundsKey, "System Sounds", 0.40f, Muted: false, Peak: 0.00f, IsActive: false, IsSystemSounds: true)
		});
		lock (_sessionGate)
		{
			if (Volatile.Read(ref _disposedFlag) != 0)
			{
				return;
			}
			Interlocked.Increment(ref _mutationEpoch);
			oldSessions = _sessions;
			oldDevice = _device;
			_sessions = new Dictionary<string, List<AudioSessionControl>>(StringComparer.Ordinal);
			_device = null;
			Volatile.Write(ref _entries, seeded);
		}
		ReleaseSessions(oldSessions, oldDevice);
		// The demo's apps show their real icons where they are installed on this PC.
		lock (_iconGate)
		{
			foreach (AudioMixerEntry entry in seeded)
			{
				string? exe = entry.IsSystemSounds ? null : InstalledExe(entry.Key);
				if (exe != null)
				{
					_exePaths[entry.Key] = exe;
				}
			}
		}
		if (Volatile.Read(ref _disposedFlag) == 0)
		{
			Changed?.Invoke();
		}
	}

	// An app's exe from the shell's "App Paths" registration, for sessions whose process file could not
	// be read (and for the demo).
	internal static string? InstalledExe(string key)
	{
		if (string.IsNullOrWhiteSpace(key) || key.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
		{
			return null;
		}
		string sub = "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\App Paths\\" + key + ".exe";
		foreach (Microsoft.Win32.RegistryKey hive in new[] { Microsoft.Win32.Registry.CurrentUser, Microsoft.Win32.Registry.LocalMachine })
		{
			try
			{
				using Microsoft.Win32.RegistryKey? found = hive.OpenSubKey(sub);
				if (found?.GetValue(null) is string path)
				{
					path = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
					if (File.Exists(path))
					{
						return path;
					}
				}
			}
			catch (Exception ex) when (ex is System.Security.SecurityException || ex is UnauthorizedAccessException || ex is IOException)
			{
			}
		}
		return null;
	}

	public void Dispose()
	{
		if (Interlocked.Exchange(ref _disposedFlag, 1) != 0)
		{
			return;
		}
		lock (_timerGate)
		{
			Volatile.Write(ref _watching, false);
			_timer?.Dispose();
			_timer = null;
		}
		Dictionary<string, List<AudioSessionControl>> oldSessions;
		MMDevice? oldDevice;
		lock (_sessionGate)
		{
			oldSessions = _sessions;
			oldDevice = _device;
			_sessions = new Dictionary<string, List<AudioSessionControl>>(StringComparer.Ordinal);
			_device = null;
		}
		ReleaseSessions(oldSessions, oldDevice);
		List<SKImage>? imagesToDispose = null;
		lock (_iconGate)
		{
			_pendingIcons.Clear();
			_exePaths.Clear();
			foreach (IconEntry entry in _iconLru)
			{
				entry.Node = null;
				if (entry.Image != null)
				{
					imagesToDispose ??= new List<SKImage>();
					imagesToDispose.Add(entry.Image);
				}
			}
			_iconLru.Clear();
			_icons.Clear();
			if (_retiredIcons.Count > 0)
			{
				imagesToDispose ??= new List<SKImage>(_retiredIcons.Count);
				imagesToDispose.AddRange(_retiredIcons);
				_retiredIcons.Clear();
			}
		}
		if (imagesToDispose != null)
		{
			foreach (SKImage img in imagesToDispose)
			{
				img.Dispose();
			}
		}
	}

	private void OnTimerTick(object? state)
	{
		if (Volatile.Read(ref _disposedFlag) == 0 && IsWatching && Volatile.Read(ref _demoMode) == 0)
		{
			Refresh();
		}
	}

	private void RefreshLoopAsync()
	{
		try
		{
			while (Volatile.Read(ref _disposedFlag) == 0 && Volatile.Read(ref _demoMode) == 0)
			{
				if (Interlocked.Exchange(ref _refreshQueued, 0) == 0)
				{
					break;
				}
				Interlocked.Exchange(ref _rebindRequested, 0);
				RefreshCore();
			}
		}
		finally
		{
			Interlocked.Exchange(ref _refreshInFlight, 0);
			if (Volatile.Read(ref _refreshQueued) != 0 && Volatile.Read(ref _disposedFlag) == 0 && Volatile.Read(ref _demoMode) == 0)
			{
				if (Interlocked.CompareExchange(ref _refreshInFlight, 1, 0) == 0)
				{
					Task.Run(RefreshLoopAsync);
				}
			}
		}
	}

	private void RefreshCore()
	{
		if (Volatile.Read(ref _disposedFlag) != 0 || Volatile.Read(ref _demoMode) != 0)
		{
			return;
		}
		long startEpoch = Volatile.Read(ref _mutationEpoch);
		MMDevice? newDevice = null;
		Dictionary<string, List<AudioSessionControl>> newSessions = new Dictionary<string, List<AudioSessionControl>>(StringComparer.Ordinal);
		List<AudioMixerEntry> samples = new List<AudioMixerEntry>();
		Dictionary<string, string> discoveredPaths = new Dictionary<string, string>(StringComparer.Ordinal);
		Dictionary<int, (string Name, string Path)> procCache = new Dictionary<int, (string, string)>();
		try
		{
			using MMDeviceEnumerator enumerator = new MMDeviceEnumerator();
			try
			{
				newDevice = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
			}
			catch (COMException)
			{
				newDevice = null;
			}
			catch (InvalidOperationException)
			{
				newDevice = null;
			}
			if (newDevice != null && Volatile.Read(ref _disposedFlag) == 0 && Volatile.Read(ref _demoMode) == 0)
			{
				AudioSessionManager manager = newDevice.AudioSessionManager;
				manager.RefreshSessions();
				SessionCollection sessions = manager.Sessions;
				for (int i = 0; i < sessions.Count; i++)
				{
					if (Volatile.Read(ref _disposedFlag) != 0 || Volatile.Read(ref _demoMode) != 0)
					{
						break;
					}
					AudioSessionControl session = sessions[i];
					try
					{
						AudioSessionState state = session.State;
						if (state == AudioSessionState.AudioSessionStateExpired)
						{
							AudioSessions.Release(session, "AudioMixer expired");
							continue;
						}
						bool isSystem = session.IsSystemSoundsSession;
						string key;
						string name;
						if (isSystem)
						{
							key = AudioMixerLogic.SystemSoundsKey;
							name = "System Sounds";
						}
						else
						{
							int pid = (int)session.GetProcessID;
							if (pid <= 0)
							{
								AudioSessions.Release(session, "AudioMixer pid<=0");
								continue;
							}
							if (!procCache.TryGetValue(pid, out (string Name, string Path) proc))
							{
								string exePath = GameDetector.QueryPath(pid);
								string procName = exePath.Length > 0
									? Path.GetFileNameWithoutExtension(exePath)
									: TryGetProcessName(pid);
								proc = (procName, exePath);
								procCache[pid] = proc;
							}
							key = AudioMixerLogic.NormalizeProcessKey(proc.Name);
							if (key.Length == 0)
							{
								AudioSessions.Release(session, "AudioMixer empty key");
								continue;
							}
							string rawDisplay = SafeDisplayName(session);
							string friendly = MediaSources.Name(key);
							name = !string.IsNullOrWhiteSpace(rawDisplay)
								? rawDisplay
								: (friendly.Length > 0 ? friendly : key);
							if (proc.Path.Length > 0 && !discoveredPaths.ContainsKey(key))
							{
								discoveredPaths[key] = proc.Path;
							}
						}
						float volume = AudioMixerLogic.ClampVolume(session.SimpleAudioVolume.Volume);
						bool muted = session.SimpleAudioVolume.Mute;
						bool isActive = state == AudioSessionState.AudioSessionStateActive;
						float peak = isActive ? AudioMixerLogic.ClampVolume(session.AudioMeterInformation.MasterPeakValue) : 0f;
						samples.Add(new AudioMixerEntry(key, name, volume, muted, peak, isActive, isSystem));
						if (!newSessions.TryGetValue(key, out List<AudioSessionControl>? list))
						{
							list = new List<AudioSessionControl>(2);
							newSessions[key] = list;
						}
						list.Add(session);
					}
					catch (Exception ex) when (ex is COMException || ex is InvalidOperationException || ex is ArgumentException)
					{
						AudioSessions.Release(session, "AudioMixer session read");
					}
				}
			}
		}
		catch (Exception ex) when (ex is COMException || ex is InvalidOperationException)
		{
			Log.Write("AudioMixer refresh failed: " + ex.Message);
		}
		if (Volatile.Read(ref _disposedFlag) != 0 || Volatile.Read(ref _demoMode) != 0)
		{
			ReleaseSessions(newSessions, newDevice);
			return;
		}
		if (discoveredPaths.Count > 0)
		{
			lock (_iconGate)
			{
				if (Volatile.Read(ref _disposedFlag) == 0)
				{
					foreach (KeyValuePair<string, string> pair in discoveredPaths)
					{
						_exePaths[pair.Key] = pair.Value;
					}
				}
			}
		}
		IReadOnlyList<AudioMixerEntry> next = AudioMixerLogic.GroupSessions(samples);
		Dictionary<string, List<AudioSessionControl>> oldSessions;
		MMDevice? oldDevice;
		bool changed;
		bool aborted = false;
		lock (_sessionGate)
		{
			if (Volatile.Read(ref _disposedFlag) != 0 || Volatile.Read(ref _demoMode) != 0)
			{
				aborted = true;
				oldSessions = newSessions;
				oldDevice = newDevice;
				changed = false;
			}
			else
			{
				oldSessions = _sessions;
				oldDevice = _device;
				_sessions = newSessions;
				_device = newDevice;
				if (Volatile.Read(ref _mutationEpoch) == startEpoch)
				{
					changed = EntriesChanged(_entries, next);
					if (changed)
					{
						Volatile.Write(ref _entries, next);
					}
				}
				else
				{
					changed = false;
					Volatile.Write(ref _refreshQueued, 1);
				}
			}
		}
		ReleaseSessions(oldSessions, oldDevice);
		if (!aborted && changed && Volatile.Read(ref _disposedFlag) == 0)
		{
			Changed?.Invoke();
		}
	}

	private void LoadIconAsync(string key, string exePath)
	{
		SKImage? loaded = null;
		try
		{
			if (Volatile.Read(ref _disposedFlag) == 0)
			{
				loaded = LaunchSlots.IconFor(exePath);
			}
		}
		catch (Exception ex)
		{
			Log.Write("AudioMixer icon load failed: " + ex.Message);
		}
		List<SKImage>? disposeNow = null;
		bool notify = false;
		lock (_iconGate)
		{
			_pendingIcons.Remove(key);
			if (Volatile.Read(ref _disposedFlag) != 0 || _icons.ContainsKey(key))
			{
				if (loaded != null)
				{
					disposeNow = new List<SKImage>(1) { loaded };
				}
			}
			else
			{
				IconEntry entry = new IconEntry(key, loaded);
				entry.Node = _iconLru.AddFirst(entry);
				_icons[key] = entry;
				notify = loaded != null;
				while (_iconLru.Count > MaxIcons)
				{
					LinkedListNode<IconEntry>? tail = _iconLru.Last;
					if (tail == null)
					{
						break;
					}
					IconEntry victim = tail.Value;
					_iconLru.RemoveLast();
					_icons.Remove(victim.Key);
					victim.Node = null;
					if (victim.Image != null)
					{
						_retiredIcons.Add(victim.Image);
					}
				}
				if (_retiredIcons.Count > MaxRetiredIcons)
				{
					int excess = _retiredIcons.Count - MaxRetiredIcons;
					disposeNow ??= new List<SKImage>(excess);
					for (int i = 0; i < excess; i++)
					{
						disposeNow.Add(_retiredIcons[i]);
					}
					_retiredIcons.RemoveRange(0, excess);
				}
			}
		}
		if (disposeNow != null)
		{
			foreach (SKImage img in disposeNow)
			{
				img.Dispose();
			}
		}
		if (notify && Volatile.Read(ref _disposedFlag) == 0)
		{
			Changed?.Invoke();
		}
	}

	private static string NormalizeEntryKey(string key)
	{
		bool isSystem = string.Equals(key.Trim(), AudioMixerLogic.SystemSoundsKey, StringComparison.OrdinalIgnoreCase);
		return AudioMixerLogic.NormalizeProcessKey(key, isSystem);
	}

	private static string SafeDisplayName(AudioSessionControl session)
	{
		try
		{
			string display = session.DisplayName ?? "";
			string trimmed = display.Trim();
			if (trimmed.Length == 0 || trimmed.StartsWith("@", StringComparison.Ordinal))
			{
				return "";
			}
			return trimmed;
		}
		catch (Exception ex) when (ex is COMException || ex is InvalidOperationException)
		{
			return "";
		}
	}

	private static string TryGetProcessName(int pid)
	{
		try
		{
			using Process p = Process.GetProcessById(pid);
			return p.ProcessName;
		}
		catch
		{
			return "";
		}
	}

	private static bool EntriesChanged(IReadOnlyList<AudioMixerEntry> prev, IReadOnlyList<AudioMixerEntry> next)
	{
		if (prev.Count != next.Count)
		{
			return true;
		}
		for (int i = 0; i < prev.Count; i++)
		{
			AudioMixerEntry a = prev[i];
			AudioMixerEntry b = next[i];
			if (!string.Equals(a.Key, b.Key, StringComparison.Ordinal) ||
				!string.Equals(a.Name, b.Name, StringComparison.Ordinal) ||
				a.Muted != b.Muted ||
				a.IsActive != b.IsActive ||
				a.IsSystemSounds != b.IsSystemSounds ||
				MathF.Abs(a.Volume - b.Volume) > 0.004f ||
				MathF.Abs(a.Peak - b.Peak) > 0.01f ||
				(a.Peak > 0.005f) != (b.Peak > 0.005f))
			{
				return true;
			}
		}
		return false;
	}

	private static void ReleaseSessions(Dictionary<string, List<AudioSessionControl>> sessions, MMDevice? device)
	{
		foreach (List<AudioSessionControl> list in sessions.Values)
		{
			foreach (AudioSessionControl session in list)
			{
				AudioSessions.Release(session, "AudioMixer release");
			}
		}
		if (device != null)
		{
			try
			{
				device.Dispose();
			}
			catch (Exception ex)
			{
				Log.Write("AudioMixer device dispose: " + ex.Message);
			}
		}
	}
}
