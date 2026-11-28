using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using Moku.Core.Widgets;

namespace Moku.Services;

internal sealed class ScreenTimeTracker
{
	private sealed record Saved(string Day, List<SavedEntry> Entries);

	private sealed record SavedEntry(string App, double Seconds, bool Game);

	private struct LastInput
	{
		public uint Size;

		public uint Time;
	}

	private static readonly TimeSpan AwayAfter = TimeSpan.FromMinutes(5L);

	private static readonly TimeSpan SaveEvery = TimeSpan.FromMinutes(1L);

	private static readonly TimeSpan CountEvery = TimeSpan.FromSeconds(1L);

	private static readonly TimeSpan LongestStep = TimeSpan.FromSeconds(30L);

	private readonly string _file;

	private readonly Dictionary<string, string> _names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	private AppTimeLog _log;

	private DateTime? _lastTick;

	private DateTime _savedAt = DateTime.MinValue;

	private bool _dirty;

	public AppTimeLog Today => _log.On(DateOnly.FromDateTime(DateTime.Now));

	public ScreenTimeTracker(string file)
	{
		_file = file;
		_log = Load(file) ?? AppTimeLog.Start(DateOnly.FromDateTime(DateTime.Now));
	}

	public void Tick(string process, int pid, bool game, bool mediaPlaying)
	{
		DateTime now = DateTime.Now;
		DateTime? lastTick = _lastTick;
		if (lastTick.HasValue)
		{
			DateTime valueOrDefault = lastTick.GetValueOrDefault();
			TimeSpan timeSpan = now - valueOrDefault;
			if (timeSpan < CountEvery)
			{
				return;
			}
			_lastTick = now;
			if (!(timeSpan > LongestStep) && process.Length != 0 && (game || mediaPlaying || !(IdleFor() > AwayAfter)))
			{
				_log = _log.Add(DateOnly.FromDateTime(now), NameOf(process, pid), timeSpan, game);
				_dirty = true;
				if (now - _savedAt >= SaveEvery)
				{
					Save();
				}
			}
		}
		else
		{
			_lastTick = now;
		}
	}

	public void Pause()
	{
		_lastTick = null;
	}

	public void Save()
	{
		_savedAt = DateTime.Now;
		if (!_dirty)
		{
			return;
		}
		try
		{
			File.WriteAllText(_file, JsonSerializer.Serialize(new Saved(_log.Day.ToString("yyyy-MM-dd"), _log.Entries.Select((AppTimeEntry e) => new SavedEntry(e.App, e.Time.TotalSeconds, e.Game)).ToList())));
			_dirty = false;
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			Log.Write("Screen time: save skipped: " + ex.Message);
		}
	}

	private static AppTimeLog? Load(string file)
	{
		try
		{
			if (!File.Exists(file))
			{
				return null;
			}
			Saved saved = JsonSerializer.Deserialize<Saved>(File.ReadAllText(file));
			if ((object)saved == null || !DateOnly.TryParseExact(saved.Day, "yyyy-MM-dd", out var result))
			{
				return null;
			}
			DateOnly day = result;
			List<AppTimeEntry> list = new List<AppTimeEntry>();
			list.AddRange(saved.Entries.Select((SavedEntry e) => new AppTimeEntry(e.App, TimeSpan.FromSeconds(e.Seconds), e.Game)));
			return new AppTimeLog(day, new global::_003C_003Ez__ReadOnlyList<AppTimeEntry>(list));
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException || ex is JsonException) ? 1 : 0) != 0)
		{
			Log.Write("Screen time: the saved day could not be read: " + ex.Message);
			return null;
		}
	}

	private string NameOf(string process, int pid)
	{
		if (_names.TryGetValue(process, out string value))
		{
			return value;
		}
		string text = process;
		try
		{
			using Process process2 = Process.GetProcessById(pid);
			string text2 = process2.MainModule?.FileVersionInfo.FileDescription?.Trim();
			if (!string.IsNullOrEmpty(text2) && text2.Length <= 40)
			{
				text = text2;
			}
		}
		catch (Exception ex) when (((ex is ArgumentException || ex is InvalidOperationException || ex is Win32Exception || ex is NotSupportedException) ? 1 : 0) != 0)
		{
		}
		if (text == process && text.Length > 0)
		{
			text = char.ToUpperInvariant(text[0]) + text.Substring(1);
		}
		_names[process] = text;
		return text;
	}

	private static TimeSpan IdleFor()
	{
		LastInput lastInput = default(LastInput);
		lastInput.Size = (uint)Marshal.SizeOf<LastInput>();
		LastInput info = lastInput;
		if (!GetLastInputInfo(ref info))
		{
			return TimeSpan.Zero;
		}
		return TimeSpan.FromMilliseconds((uint)(Environment.TickCount - (int)info.Time));
	}

	[DllImport("user32.dll")]
	private static extern bool GetLastInputInfo(ref LastInput info);
}
