using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Moku.Core.Activities;

public sealed class ExportTracker
{
	private sealed record Entry(long FirstBytes, long Bytes, double FirstAt, double At, double Rate, double GrewAt, bool Grew);

	public static readonly IReadOnlyList<string> Extensions = new _003C_003Ez__ReadOnlyArray<string>(new string[30]
	{
		".mp4", ".mov", ".mkv", ".avi", ".webm", ".m4v", ".mxf", ".prores", ".mpg", ".mpeg",
		".wmv", ".png", ".jpg", ".jpeg", ".tif", ".tiff", ".psd", ".psb", ".dng", ".exr",
		".webp", ".heic", ".gif", ".wav", ".mp3", ".flac", ".aac", ".m4a", ".aiff", ".ogg"
	});

	public const double DoneSeconds = 6.0;

	private const double NeverGrewSeconds = 3.0;

	private readonly Dictionary<string, Entry> _seen = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);

	private readonly List<ExportProgress> _active = new List<ExportProgress>();

	private readonly List<ExportDone> _done = new List<ExportDone>();

	private readonly HashSet<string> _present = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	private readonly List<string> _gone = new List<string>();

	public IReadOnlyList<ExportProgress> Active => _active;

	public bool Any => _active.Count > 0;

	public IReadOnlyList<string> Watched => _seen.Keys.ToList();

	public static bool IsExportable(string path)
	{
		return Extensions.Any((string e) => path.EndsWith(e, StringComparison.OrdinalIgnoreCase));
	}

	public IReadOnlyList<ExportDone> Observe(IReadOnlyList<GrowingFile> files, double now)
	{
		_done.Clear();
		_active.Clear();
		_present.Clear();
		foreach (GrowingFile file in files)
		{
			_present.Add(file.Path);
			if (!_seen.TryGetValue(file.Path, out Entry value))
			{
				_seen[file.Path] = new Entry(file.Bytes, file.Bytes, now, now, 0.0, now, Grew: false);
				continue;
			}
			double num = now - value.At;
			bool flag = file.Bytes > value.Bytes;
			double num2 = ((flag && num > 0.0) ? ((double)(file.Bytes - value.Bytes) / num) : ((now - value.GrewAt < 6.0) ? value.Rate : 0.0));
			Entry entry = value with
			{
				Bytes = file.Bytes,
				At = now,
				Rate = num2,
				GrewAt = (flag ? now : value.GrewAt),
				Grew = (value.Grew || flag)
			};
			_seen[file.Path] = entry;
			if (!entry.Grew)
			{
				if (now - entry.FirstAt > 3.0)
				{
					_seen.Remove(file.Path);
				}
			}
			else if (now - entry.GrewAt >= 6.0)
			{
				_seen.Remove(file.Path);
				_done.Add(new ExportDone(Path.GetFileName(file.Path), file.Bytes, entry.GrewAt - entry.FirstAt));
			}
			else
			{
				_active.Add(new ExportProgress(Path.GetFileName(file.Path), file.Bytes, num2, now - entry.FirstAt));
			}
		}
		_gone.Clear();
		foreach (string key in _seen.Keys)
		{
			if (!_present.Contains(key))
			{
				_gone.Add(key);
			}
		}
		foreach (string item in _gone)
		{
			_seen.Remove(item);
		}
		_active.Sort((ExportProgress a, ExportProgress b) => b.Bytes.CompareTo(a.Bytes));
		return _done;
	}

	public bool IsWatched(string path)
	{
		return _seen.ContainsKey(path);
	}

	public static string FormatElapsed(double seconds)
	{
		TimeSpan timeSpan = TimeSpan.FromSeconds(Math.Max(0.0, seconds));
		if (timeSpan.TotalHours >= 1.0)
		{
			return $"{(int)timeSpan.TotalHours}:{timeSpan.Minutes:00}:{timeSpan.Seconds:00}";
		}
		return $"{timeSpan.Minutes}:{timeSpan.Seconds:00}";
	}
}
