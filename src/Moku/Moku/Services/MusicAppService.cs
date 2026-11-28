using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using NAudio.CoreAudioApi;
using Moku.Core.Media;
using Moku.Platform;
using SkiaSharp;

namespace Moku.Services;

internal sealed class MusicAppService : IDisposable
{
	private sealed record Found(List<(AudioSessionControl Session, int Pid)> Sessions, List<MMDevice> Devices, SKImage? Icon)
	{
		public static readonly Found None = new Found(new List<(AudioSessionControl, int)>(), new List<MMDevice>(), null);

		[CompilerGenerated]
		private Found(Found original)
		{
			Sessions = original.Sessions;
			Devices = original.Devices;
			Icon = original.Icon;
		}
	}

	private const double RefreshSeconds = 5.0;

	private const double ReadSeconds = 0.1;

	private readonly object _gate = new object();

	private Found _found = Found.None;

	private readonly Dictionary<string, SKImage?> _icons = new Dictionary<string, SKImage>(StringComparer.OrdinalIgnoreCase);

	private Task? _finding;

	private volatile bool _lookAgain;

	private volatile bool _disposed;

	private volatile string _appId = "";

	private double _refreshedAt = double.NegativeInfinity;

	private double _readAt = double.NegativeInfinity;

	public bool Available { get; private set; }

	public float Level { get; private set; }

	public bool Muted { get; private set; }

	public SKImage? Icon { get; private set; }

	public void Sync(string appId, bool watching, double now)
	{
		bool flag = !string.Equals(appId, _appId, StringComparison.OrdinalIgnoreCase);
		if (flag || (watching && now - _refreshedAt >= 5.0))
		{
			_appId = appId;
			_refreshedAt = now;
			if (flag)
			{
				Take(Found.None);
			}
			Look(appId);
		}
		if (watching && now - _readAt >= 0.1)
		{
			Read();
			_readAt = now;
		}
	}

	public void SetLevel(float level)
	{
		level = Math.Clamp(level, 0f, 1f);
		lock (_gate)
		{
			foreach (var session in _found.Sessions)
			{
				AudioSessionControl item = session.Session;
				try
				{
					item.SimpleAudioVolume.Volume = level;
					if (level > 0f && item.SimpleAudioVolume.Mute)
					{
						item.SimpleAudioVolume.Mute = false;
					}
				}
				catch (Exception ex)
				{
					Log.Write("Music volume: " + ex.Message);
				}
			}
		}
		Read();
	}

	public void ToggleMute()
	{
		bool mute = !Muted;
		lock (_gate)
		{
			foreach (var session in _found.Sessions)
			{
				AudioSessionControl item = session.Session;
				try
				{
					item.SimpleAudioVolume.Mute = mute;
				}
				catch (Exception ex)
				{
					Log.Write("Music mute: " + ex.Message);
				}
			}
		}
		Read();
	}

	public void Activate()
	{
		int[] array;
		lock (_gate)
		{
			array = _found.Sessions.Select<(AudioSessionControl, int), int>(((AudioSessionControl Session, int Pid) s) => s.Pid).ToArray();
		}
		int[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			if (TerminalFinder.Focus(array2[i]))
			{
				return;
			}
		}
		if (!_appId.Contains('!'))
		{
			return;
		}
		try
		{
			using (Process.Start(new ProcessStartInfo
			{
				FileName = "shell:AppsFolder\\" + _appId,
				UseShellExecute = true
			}))
			{
			}
		}
		catch (Exception ex)
		{
			Log.Write("Music app: " + ex.Message);
		}
	}

	private void Look(string appId)
	{
		if (appId.Length == 0)
		{
			return;
		}
		Task finding = _finding;
		if (finding != null && !finding.IsCompleted)
		{
			_lookAgain = true;
			return;
		}
		_finding = Task.Run(delegate
		{
			Found found = Find(appId);
			if (_disposed || !string.Equals(appId, _appId, StringComparison.OrdinalIgnoreCase))
			{
				Release(found);
				if (!_disposed)
				{
					_lookAgain = true;
				}
			}
			else
			{
				Take(found);
			}
		}).ContinueWith(delegate
		{
			if (_lookAgain && !_disposed)
			{
				_lookAgain = false;
				Look(_appId);
			}
		}, TaskScheduler.Default);
	}

	private void Take(Found found)
	{
		Found found2;
		lock (_gate)
		{
			found2 = _found;
			_found = found;
			Available = found.Sessions.Count > 0;
			Icon = found.Icon;
		}
		if ((object)found2 != found)
		{
			Release(found2);
		}
		Read();
	}

	private Found Find(string appId)
	{
		List<(AudioSessionControl, int)> list = new List<(AudioSessionControl, int)>();
		List<MMDevice> list2 = new List<MMDevice>();
		Dictionary<int, (string, string)> dictionary = new Dictionary<int, (string, string)>();
		try
		{
			using MMDeviceEnumerator mMDeviceEnumerator = new MMDeviceEnumerator();
			foreach (MMDevice item in mMDeviceEnumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
			{
				list2.Add(item);
				AudioSessionManager audioSessionManager = item.AudioSessionManager;
				audioSessionManager.RefreshSessions();
				SessionCollection sessions = audioSessionManager.Sessions;
				for (int i = 0; i < sessions.Count; i++)
				{
					AudioSessionControl audioSessionControl = sessions[i];
					if (Belongs(appId, audioSessionControl, dictionary, out var pid))
					{
						list.Add((audioSessionControl, pid));
					}
					else
					{
						AudioSessions.Release(audioSessionControl, "Music app release");
					}
				}
			}
		}
		catch (Exception ex)
		{
			Log.Write("Music app sessions: " + ex.Message);
		}
		(string, string) value;
		SKImage icon = ((list.Count > 0 && dictionary.TryGetValue(list[0].Item2, out value)) ? IconOf(value.Item2) : null);
		return new Found(list, list2, icon);
	}

	private static bool Belongs(string appId, AudioSessionControl session, Dictionary<int, (string Name, string Path)> processes, out int pid)
	{
		pid = 0;
		try
		{
			if (session.IsSystemSoundsSession)
			{
				return false;
			}
			pid = (int)session.GetProcessID;
			if (pid <= 0)
			{
				return false;
			}
			if (!processes.TryGetValue(pid, out (string, string) value))
			{
				string text = GameDetector.QueryPath(pid);
				value = (Path.GetFileNameWithoutExtension(text), text);
				processes[pid] = value;
			}
			return AudioSessionMatch.Matches(appId, value.Item1, session.GetSessionIdentifier ?? "");
		}
		catch (Exception ex) when (((ex is ArgumentException || ex is InvalidOperationException || ex is COMException) ? 1 : 0) != 0)
		{
			return false;
		}
	}

	private SKImage? IconOf(string path)
	{
		if (path.Length == 0)
		{
			return null;
		}
		lock (_gate)
		{
			if (_icons.TryGetValue(path, out SKImage value))
			{
				return value;
			}
		}
		SKImage sKImage = LaunchSlots.IconFor(path);
		lock (_gate)
		{
			if (_icons.TryGetValue(path, out SKImage value2))
			{
				sKImage?.Dispose();
				return value2;
			}
			_icons[path] = sKImage;
			return sKImage;
		}
	}

	private void Read()
	{
		float num = 0f;
		bool flag;
		lock (_gate)
		{
			flag = _found.Sessions.Count > 0;
			foreach (var session in _found.Sessions)
			{
				AudioSessionControl item = session.Session;
				try
				{
					num = Math.Max(num, item.SimpleAudioVolume.Volume);
					flag &= item.SimpleAudioVolume.Mute;
				}
				catch (Exception ex) when (((ex is COMException || ex is InvalidOperationException) ? 1 : 0) != 0)
				{
				}
			}
		}
		Level = num;
		Muted = flag;
	}

	private void Release(Found found)
	{
		lock (_gate)
		{
			foreach (var session in found.Sessions)
			{
				AudioSessions.Release(session.Session, "Music app release");
			}
			foreach (MMDevice device in found.Devices)
			{
				DisposeQuietly(device);
			}
		}
	}

	private static void DisposeQuietly(IDisposable item)
	{
		try
		{
			item.Dispose();
		}
		catch (Exception ex)
		{
			Log.Write("Music app release: " + ex.Message);
		}
	}

	public void Dispose()
	{
		_disposed = true;
		try
		{
			_finding?.Wait(2000);
		}
		catch (AggregateException)
		{
		}
		Take(Found.None);
		lock (_gate)
		{
			foreach (SKImage value in _icons.Values)
			{
				value?.Dispose();
			}
			_icons.Clear();
		}
	}
}
