using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using Moku.Core.Activities;
using Moku.Core.Media;

namespace Moku.Services;

public sealed class MicrophoneService : IMMNotificationClient, IDisposable
{
	private sealed class SessionWatcher : IAudioSessionEventsHandler, IDisposable
	{
		private readonly AudioSessionControl _session;

		private readonly Action _changed;

		public SessionWatcher(AudioSessionControl session, Action changed)
		{
			_session = session;
			_changed = changed;
			try
			{
				_session.RegisterEventClient(this);
			}
			catch
			{
				AudioSessions.Release(_session, "Mic session release");
				throw;
			}
		}

		public void OnStateChanged(AudioSessionState state)
		{
			_changed();
		}

		public void OnSessionDisconnected(AudioSessionDisconnectReason reason)
		{
			_changed();
		}

		public void OnVolumeChanged(float volume, bool isMuted)
		{
		}

		public void OnDisplayNameChanged(string displayName)
		{
		}

		public void OnIconPathChanged(string iconPath)
		{
		}

		public void OnChannelVolumeChanged(uint channelCount, nint newVolumes, uint channelIndex)
		{
		}

		public void OnGroupingParamChanged(ref Guid groupingId)
		{
		}

		public void Dispose()
		{
			try
			{
				_session.UnRegisterEventClient(this);
			}
			catch
			{
			}
			AudioSessions.Release(_session, "Mic session release");
		}
	}

	private readonly object _gate = new object();

	private readonly List<SessionWatcher> _watchers = new List<SessionWatcher>();

	private readonly List<(MMDevice Device, AudioSessionManager Sessions)> _endpoints = new List<(MMDevice, AudioSessionManager)>();

	private MMDeviceEnumerator? _enumerator;

	private MMDevice? _device;

	private volatile bool _disposed;

	private int _dirty;

	private int _rescan;

	private MicMuteMemory _memory = MicMuteMemory.None;

	private bool _goneLogged;

	private IReadOnlyCollection<string> _ignored = (IReadOnlyCollection<string>)(object)Array.Empty<string>();

	private static readonly string[] Recorders = new string[23]
	{
		"obs64", "obs32", "audacity", "streamlabs obs", "xsplit.core", "vmix64", "medal", "sharex", "nvidia broadcast", "nvidia rtx voice",
		"voicemeeter", "voicemeeter_x64", "voicemeeterpro", "voicemeeterpro_x64", "voicemeeter8", "voicemeeter8x64", "wavelink", "elgato wave link", "sonarstudio", "steelseriessonar",
		"krisp", "gamebar", "gamebarftserver"
	};

	public MicSnapshot Snapshot { get; private set; } = MicSnapshot.None;

	public IReadOnlyList<string> Users { get; private set; } = Array.Empty<string>();

	public bool IsMuted => Snapshot.Muted;

	public event Action? Changed;

	public event Action? RefreshNeeded;

	public event Action? DefaultDeviceChanged;

	public event Action<MicMuteMemory>? MemoryChanged;

	public void Start(MicMuteMemory remembered)
	{
		_memory = remembered;
		try
		{
			_enumerator = new MMDeviceEnumerator();
			_enumerator.RegisterEndpointNotificationCallback(this);
			Bind();
		}
		catch (Exception ex)
		{
			Log.Write("MicrophoneService unavailable: " + ex.Message);
		}
	}

	public void Rebind()
	{
		if (!_disposed)
		{
			Bind();
		}
	}

	private void Bind()
	{
		lock (_gate)
		{
			if (_disposed)
			{
				return;
			}
			Unbind();
			_goneLogged = false;
			try
			{
				_device = _enumerator?.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications);
				if (_device == null)
				{
					Snapshot = MicSnapshot.None;
					return;
				}
				_device.AudioEndpointVolume.OnVolumeNotification += OnVolumeNotification;
				foreach (MMDevice item in _enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
				{
					try
					{
						AudioSessionManager audioSessionManager = item.AudioSessionManager;
						audioSessionManager.OnSessionCreated += OnSessionCreated;
						_endpoints.Add((item, audioSessionManager));
					}
					catch (Exception ex)
					{
						Log.Write("Mic " + item.FriendlyName + " not watched: " + ex.Message);
						item.Dispose();
					}
				}
				WatchSessions();
				SettleMics();
			}
			catch (Exception ex2)
			{
				Log.Write("Microphone bind failed: " + ex2.Message);
				Snapshot = MicSnapshot.None;
				return;
			}
		}
		Read();
	}

	private void WatchSessions()
	{
		foreach (SessionWatcher watcher in _watchers)
		{
			watcher.Dispose();
		}
		_watchers.Clear();
		foreach (var endpoint in _endpoints)
		{
			AudioSessionManager item = endpoint.Sessions;
			try
			{
				item.RefreshSessions();
				SessionCollection sessions = item.Sessions;
				for (int i = 0; i < sessions.Count; i++)
				{
					try
					{
						_watchers.Add(new SessionWatcher(sessions[i], Poke));
					}
					catch (Exception ex)
					{
						Log.Write("Mic session hook failed: " + ex.Message);
					}
				}
			}
			catch (Exception ex2)
			{
				NoteGone(ex2);
			}
		}
	}

	private void NoteGone(Exception ex)
	{
		if (!_goneLogged)
		{
			_goneLogged = true;
			Log.Write("A microphone is going away: " + ex.Message);
		}
	}

	private List<MicState> ReadMics()
	{
		List<MicState> list = new List<MicState>();
		if (_enumerator == null)
		{
			return list;
		}
		foreach (MMDevice item in _enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
		{
			using (item)
			{
				try
				{
					list.Add(new MicState(item.ID, item.AudioEndpointVolume.Mute));
				}
				catch (Exception ex)
				{
					NoteGone(ex);
				}
			}
		}
		return list;
	}

	private void Remember(MicMuteMemory memory)
	{
		if ((object)memory != _memory)
		{
			_memory = memory;
			this.MemoryChanged?.Invoke(memory);
		}
	}

	private void Apply(MicMutePlan plan)
	{
		if (_enumerator != null && (plan.Mute.Count > 0 || plan.Unmute.Count > 0))
		{
			foreach (MMDevice item in _enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
			{
				using (item)
				{
					try
					{
						if (plan.Mute.Contains<string>(item.ID, StringComparer.OrdinalIgnoreCase))
						{
							item.AudioEndpointVolume.Mute = true;
						}
						else if (plan.Unmute.Contains<string>(item.ID, StringComparer.OrdinalIgnoreCase))
						{
							item.AudioEndpointVolume.Mute = false;
						}
					}
					catch (Exception ex)
					{
						Log.Write("Mute " + item.FriendlyName + " failed: " + ex.Message);
					}
				}
			}
		}
		Remember(plan.Memory);
	}

	private void SettleMics()
	{
		if (_device != null)
		{
			try
			{
				Remember(_memory.NoticeDefault(_device.ID, _device.AudioEndpointVolume.Mute));
			}
			catch (Exception ex)
			{
				NoteGone(ex);
			}
		}
		MicMutePlan micMutePlan = _memory.Settle(ReadMics());
		foreach (string item in micMutePlan.Unmute)
		{
			Log.Write("Microphone " + item + " back: unmuted, as the switch last asked");
		}
		foreach (string item2 in micMutePlan.Mute)
		{
			Log.Write("Microphone " + item2 + " arrived: muted, as the switch is on");
		}
		Apply(micMutePlan);
	}

	public void Refresh()
	{
		if (_disposed || Interlocked.Exchange(ref _dirty, 0) == 0)
		{
			return;
		}
		if (Interlocked.Exchange(ref _rescan, 0) == 1)
		{
			lock (_gate)
			{
				try
				{
					WatchSessions();
				}
				catch (Exception ex)
				{
					Log.Write("Mic session rescan failed: " + ex.Message);
				}
			}
		}
		Read();
	}

	public void SetIgnored(IReadOnlyCollection<string> ignored)
	{
		if (!_ignored.SequenceEqual<string>(ignored, StringComparer.OrdinalIgnoreCase))
		{
			_ignored = ignored;
			Interlocked.Exchange(ref _dirty, 1);
			Refresh();
		}
	}

	private void Read()
	{
		List<string> list = new List<string>();
		MicSnapshot micSnapshot;
		lock (_gate)
		{
			if (_disposed || _device == null)
			{
				return;
			}
			try
			{
				List<string> list2 = new List<string>();
				foreach (var endpoint in _endpoints)
				{
					AudioSessionManager item = endpoint.Sessions;
					ReadUsers(item, list, list2);
				}
				int num = SensorApps.FirstHeeded(list, _ignored);
				bool flag;
				try
				{
					flag = _device.AudioEndpointVolume.Mute;
					Remember(_memory.NoticeDefault(_device.ID, flag));
				}
				catch (Exception ex)
				{
					NoteGone(ex);
					flag = _memory.Muted;
				}
				micSnapshot = new MicSnapshot(num >= 0, flag, Available: true, (num >= 0) ? FriendlyApp(list2[num]) : "");
			}
			catch (Exception ex2)
			{
				Log.Write("Microphone refresh failed: " + ex2.Message);
				return;
			}
		}
		bool flag2 = !list.SequenceEqual<string>(Users, StringComparer.OrdinalIgnoreCase);
		if (!(micSnapshot == Snapshot) || flag2)
		{
			Snapshot = micSnapshot;
			if (flag2)
			{
				Users = list;
			}
			this.Changed?.Invoke();
		}
	}

	private void ReadUsers(AudioSessionManager manager, List<string> users, List<string> processes)
	{
		try
		{
			manager.RefreshSessions();
			SessionCollection sessions = manager.Sessions;
			for (int i = 0; i < sessions.Count; i++)
			{
				using AudioSessionControl audioSessionControl = sessions[i];
				if (audioSessionControl.State != AudioSessionState.AudioSessionStateActive || audioSessionControl.GetProcessID == (uint)Environment.ProcessId)
				{
					continue;
				}
				string text = ProcessOf(audioSessionControl);
				if (!((ReadOnlySpan<string>)Recorders).Contains(text, (IEqualityComparer<string>?)StringComparer.OrdinalIgnoreCase))
				{
					string id = SensorAppNames.IdOf((int)audioSessionControl.GetProcessID, text);
					if (!users.Any((string u) => SensorApps.Key(u) == SensorApps.Key(id)))
					{
						users.Add(id);
						processes.Add(text);
					}
				}
			}
		}
		catch (Exception ex)
		{
			NoteGone(ex);
		}
	}

	private static string ProcessOf(AudioSessionControl session)
	{
		try
		{
			int getProcessID = (int)session.GetProcessID;
			if (getProcessID == 0)
			{
				return "";
			}
			using Process process = Process.GetProcessById(getProcessID);
			return process.ProcessName;
		}
		catch (Exception)
		{
			return "";
		}
	}

	private static string FriendlyApp(string process)
	{
		switch (process.ToLowerInvariant())
		{
		case "":
			return "";
		case "discord":
		case "discordcanary":
		case "discordptb":
			return "Discord";
		case "ms-teams":
		case "teams":
			return "Teams";
		case "cpthost":
		case "zoom":
			return "Zoom";
		case "slack":
			return "Slack";
		case "skype":
			return "Skype";
		case "whatsapp.root":
		case "whatsapp":
			return "WhatsApp";
		case "telegram":
			return "Telegram";
		case "signal":
			return "Signal";
		case "firefox":
		case "vivaldi":
		case "opera":
		case "brave":
		case "chrome":
		case "msedge":
			return "your browser";
		default:
			return char.ToUpperInvariant(process[0]) + process.Substring(1);
		}
	}

	public bool ToggleMute()
	{
		bool result;
		lock (_gate)
		{
			try
			{
				if (_device == null || _enumerator == null)
				{
					return false;
				}
				bool flag = _memory.Muted;
				string defaultId = "";
				try
				{
					defaultId = _device.ID;
					flag = _device.AudioEndpointVolume.Mute;
				}
				catch (Exception ex)
				{
					NoteGone(ex);
				}
				result = !flag;
				Apply(_memory.Toggle(flag, defaultId, ReadMics()));
			}
			catch (Exception ex2)
			{
				Log.Write("Toggle mic mute failed: " + ex2.Message);
				return false;
			}
		}
		Interlocked.Exchange(ref _dirty, 1);
		Read();
		return result;
	}

	public float Peak()
	{
		lock (_gate)
		{
			if (_disposed || _device == null)
			{
				return 0f;
			}
			try
			{
				return _device.AudioMeterInformation.MasterPeakValue;
			}
			catch (Exception)
			{
				return 0f;
			}
		}
	}

	private void Poke()
	{
		if (!_disposed)
		{
			Interlocked.Exchange(ref _dirty, 1);
			this.RefreshNeeded?.Invoke();
		}
	}

	private void OnVolumeNotification(AudioVolumeNotificationData data)
	{
		if (data.Muted != Snapshot.Muted)
		{
			Poke();
		}
	}

	private void OnSessionCreated(object? sender, IAudioSessionControl newSession)
	{
		if (newSession != null && System.Runtime.InteropServices.Marshal.IsComObject(newSession))
		{
			try
			{
				System.Runtime.InteropServices.Marshal.ReleaseComObject(newSession);
			}
			catch
			{
			}
		}
		Interlocked.Exchange(ref _rescan, 1);
		Poke();
	}

	public void OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId)
	{
		if (flow == DataFlow.Capture && role == Role.Communications && !_disposed)
		{
			this.DefaultDeviceChanged?.Invoke();
		}
	}

	public void OnDeviceStateChanged(string deviceId, DeviceState newState)
	{
		if (!_disposed)
		{
			this.DefaultDeviceChanged?.Invoke();
		}
	}

	public void OnDeviceAdded(string pwstrDeviceId)
	{
		if (!_disposed)
		{
			this.DefaultDeviceChanged?.Invoke();
		}
	}

	public void OnDeviceRemoved(string deviceId)
	{
		if (!_disposed)
		{
			this.DefaultDeviceChanged?.Invoke();
		}
	}

	public void OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key)
	{
	}

	private void Unbind()
	{
		foreach (SessionWatcher watcher in _watchers)
		{
			watcher.Dispose();
		}
		_watchers.Clear();
		foreach (var (mMDevice, audioSessionManager) in _endpoints)
		{
			try
			{
				audioSessionManager.OnSessionCreated -= OnSessionCreated;
				mMDevice.Dispose();
			}
			catch
			{
			}
		}
		_endpoints.Clear();
		try
		{
			if (_device != null)
			{
				_device.AudioEndpointVolume.OnVolumeNotification -= OnVolumeNotification;
				_device.Dispose();
			}
		}
		catch
		{
		}
		_device = null;
	}

	public void Dispose()
	{
		if (_disposed)
		{
			return;
		}
		_disposed = true;
		lock (_gate)
		{
			try
			{
				Unbind();
				_enumerator?.UnregisterEndpointNotificationCallback(this);
				_enumerator?.Dispose();
			}
			catch
			{
			}
			_enumerator = null;
		}
	}
}
