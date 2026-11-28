using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Media;
using System.Threading;
using System.Threading.Tasks;

namespace Moku.Services;

// One sound offered for reminders and the end of the focus timer. Label is English, shown through Loc.T.
// File lives in Assets\Sounds (Moku's own) or, when FromWindows, in C:\Windows\Media.
internal sealed record AlertTone(string Key, string Label, string File, bool FromWindows);

internal static class Alarm
{
	public const string UntilAnswered = "repeat";

	public const string Once = "once";

	public const string Silent = "off";

	public const string DefaultReminderTone = "chime";

	public const string DefaultTimerTone = "cascade";

	// The timer's "None". Reminders go quiet with ReminderSound = "off" instead, so they do not offer it.
	public const string NoTone = "none";

	private static readonly TimeSpan Gap = TimeSpan.FromSeconds(15L);

	private const int MostChimes = 5;

	// Moku's own tones: Kenney's "Interface Sounds" (CC0, see THIRD_PARTY_NOTICES.md), trimmed and levelled
	// to about -18 LUFS, the loudness of Windows 11's own notification sounds. 16-bit PCM, as SoundPlayer needs.
	public static readonly IReadOnlyList<AlertTone> BuiltIn = new AlertTone[10]
	{
		new AlertTone("chime", "Chime", "Chime.wav", FromWindows: false),
		new AlertTone("glass", "Glass", "Glass.wav", FromWindows: false),
		new AlertTone("rise", "Rise", "Rise.wav", FromWindows: false),
		new AlertTone("sparkle", "Sparkle", "Sparkle.wav", FromWindows: false),
		new AlertTone("cascade", "Cascade", "Cascade.wav", FromWindows: false),
		new AlertTone("dingdong", "Ding-dong", "DingDong.wav", FromWindows: false),
		new AlertTone("bubble", "Bubble", "Bubble.wav", FromWindows: false),
		new AlertTone("pluck", "Pluck", "Pluck.wav", FromWindows: false),
		new AlertTone("pebble", "Pebble", "Pebble.wav", FromWindows: false),
		new AlertTone("knock", "Soft knock", "SoftKnock.wav", FromWindows: false)
	};

	// The Windows sounds Moku used before it had its own; offered only where the file exists, since
	// C:\Windows\Media differs between editions and some installs strip it.
	public static readonly IReadOnlyList<AlertTone> WindowsTones = new AlertTone[5]
	{
		new AlertTone("windows-alarm1", "Windows: Alarm 1", "Alarm01.wav", FromWindows: true),
		new AlertTone("windows-alarm2", "Windows: Alarm 2", "Alarm02.wav", FromWindows: true),
		new AlertTone("windows-ring", "Windows: Ring", "Ring01.wav", FromWindows: true),
		new AlertTone("windows-notify", "Windows: Notify", "Notify.wav", FromWindows: true),
		new AlertTone("windows-notification", "Windows: Notification", "Windows Notify System Generic.wav", FromWindows: true)
	};

	private static readonly object Gate = new object();

	private static CancellationTokenSource? _ringing;

	private static SoundPlayer? _player;

	private static SoundPlayer? _oneShot;

	public static string SoundsFolder => Path.Combine(AppContext.BaseDirectory, "Assets", "Sounds");

	private static string WindowsMedia => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media");

	// What the Sound pop-ups list: Moku's tones, then the Windows ones this PC has.
	public static IReadOnlyList<AlertTone> Tones()
	{
		List<AlertTone> list = new List<AlertTone>(BuiltIn);
		foreach (AlertTone tone in WindowsTones)
		{
			try
			{
				if (File.Exists(PathOf(tone)))
				{
					list.Add(tone);
				}
			}
			catch (Exception ex)
			{
				Log.Write("Alarm tone: " + ex.Message);
			}
		}
		return list;
	}

	public static string PathOf(AlertTone tone)
	{
		return Path.Combine(tone.FromWindows ? WindowsMedia : SoundsFolder, tone.File);
	}

	public static AlertTone? Find(string? key)
	{
		if (string.IsNullOrWhiteSpace(key))
		{
			return null;
		}
		return BuiltIn.Concat(WindowsTones).FirstOrDefault((AlertTone t) => string.Equals(t.Key, key.Trim(), StringComparison.OrdinalIgnoreCase));
	}

	// The file to play for a saved key: that tone, else the default, else the first Windows alarm there is
	// (Moku's own folder missing from a broken install). Null leaves only the system beep.
	public static string? Resolve(string? key, string fallbackKey)
	{
		try
		{
			foreach (AlertTone? tone in new AlertTone?[2] { Find(key), Find(fallbackKey) })
			{
				if ((object?)tone != null && File.Exists(PathOf(tone)))
				{
					return PathOf(tone);
				}
			}
			foreach (AlertTone tone2 in WindowsTones)
			{
				string path = PathOf(tone2);
				if (File.Exists(path))
				{
					return path;
				}
			}
		}
		catch (Exception ex)
		{
			Log.Write("Alarm tone: " + ex.Message);
		}
		return null;
	}

	public static void Start(string mode, string? tone = null)
	{
		Stop();
		if (mode == "off")
		{
			return;
		}
		int chimes = ((mode == "once") ? 1 : 5);
		CancellationTokenSource cancellationTokenSource = new CancellationTokenSource();
		CancellationToken answered = cancellationTokenSource.Token;
		lock (Gate)
		{
			_ringing = cancellationTokenSource;
		}
		string? path = Resolve(tone, DefaultReminderTone);
		Task.Run(async delegate
		{
			try
			{
				for (int i = 0; i < chimes; i++)
				{
					if (answered.IsCancellationRequested)
					{
						break;
					}
					Chime(path, answered);
					if (i < chimes - 1)
					{
						await Task.Delay(Gap, answered);
					}
				}
			}
			catch (OperationCanceledException)
			{
			}
			catch (Exception ex2)
			{
				Log.Write("Alarm: " + ex2.Message);
			}
		});
	}

	// One chime, no repeats: the end of a focus or break, and the settings' Play button. A reminder that is
	// ringing keeps its schedule; Windows plays one sound per app at a time, so this one cuts in.
	public static void PlayOnce(string? tone, string fallbackKey)
	{
		if (string.Equals(tone?.Trim(), NoTone, StringComparison.OrdinalIgnoreCase))
		{
			return;
		}
		string? path = Resolve(tone, fallbackKey);
		Task.Run(delegate
		{
			try
			{
				if (path == null)
				{
					SystemSounds.Asterisk.Play();
					return;
				}
				SoundPlayer soundPlayer = new SoundPlayer(path);
				soundPlayer.Load();
				lock (Gate)
				{
					_oneShot?.Dispose();
					_oneShot = soundPlayer;
					soundPlayer.Play();
				}
			}
			catch (Exception ex)
			{
				Log.Write("Alarm tone: " + ex.Message);
				try
				{
					SystemSounds.Asterisk.Play();
				}
				catch
				{
				}
			}
		});
	}

	public static void Stop()
	{
		lock (Gate)
		{
			_ringing?.Cancel();
			_ringing?.Dispose();
			_ringing = null;
			try
			{
				_player?.Stop();
			}
			catch (Exception ex)
			{
				Log.Write("Alarm stop: " + ex.Message);
			}
			_player?.Dispose();
			_player = null;
		}
	}

	private static void Chime(string? path, CancellationToken answered)
	{
		try
		{
			if (path == null)
			{
				SystemSounds.Exclamation.Play();
				return;
			}
			SoundPlayer soundPlayer = new SoundPlayer(path);
			soundPlayer.Load();
			lock (Gate)
			{
				if (answered.IsCancellationRequested)
				{
					soundPlayer.Dispose();
					return;
				}
				_player?.Dispose();
				_player = soundPlayer;
				soundPlayer.Play();
			}
		}
		catch (Exception ex)
		{
			Log.Write("Alarm tone: " + ex.Message);
			try
			{
				SystemSounds.Exclamation.Play();
			}
			catch
			{
			}
		}
	}
}
