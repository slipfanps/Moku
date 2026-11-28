using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Moku.Core.Activities;

public sealed class DownloadTracker
{
	private sealed record Entry(long Bytes, double At, double Rate, double GrewAt);

	public static readonly IReadOnlyList<string> PartialExtensions = new _003C_003Ez__ReadOnlyArray<string>(new string[5] { ".crdownload", ".part", ".download", ".partial", ".opdownload" });

	private readonly Dictionary<string, Entry> _seen = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);

	private readonly List<DownloadProgress> _active = new List<DownloadProgress>();

	private readonly List<string> _completed = new List<string>();

	private readonly HashSet<string> _present = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	private readonly List<string> _gone = new List<string>();

	private int _dormant;

	public const double DormantSeconds = 30.0;

	private const double StallSeconds = 5.0;

	public IReadOnlyList<DownloadProgress> Active => _active;

	public bool Any => _active.Count > 0;

	public bool HasDormant => _dormant > 0;

	public IReadOnlyList<string> Observe(IReadOnlyList<PartialFile> files, double now)
	{
		_completed.Clear();
		_active.Clear();
		_present.Clear();
		_dormant = 0;
		foreach (PartialFile file in files)
		{
			_present.Add(file.Path);
			double num = 0.0;
			double num2 = now;
			if (_seen.TryGetValue(file.Path, out Entry value))
			{
				double num3 = now - value.At;
				if (file.Bytes > value.Bytes && num3 > 0.0)
				{
					num = (double)(file.Bytes - value.Bytes) / num3;
				}
				else
				{
					num2 = value.GrewAt;
					num = ((now - num2 < 5.0) ? value.Rate : 0.0);
				}
			}
			_seen[file.Path] = new Entry(file.Bytes, now, num, num2);
			if (now - num2 >= 30.0)
			{
				_dormant++;
			}
			else
			{
				_active.Add(new DownloadProgress(FinalName(file.Path), file.Bytes, num));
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
			_completed.Add(FinalName(item));
		}
		_active.Sort((DownloadProgress a, DownloadProgress b) => b.Bytes.CompareTo(a.Bytes));
		return _completed;
	}

	public static string FinalName(string path)
	{
		string fileName = Path.GetFileName(path);
		foreach (string partialExtension in PartialExtensions)
		{
			if (fileName.EndsWith(partialExtension, StringComparison.OrdinalIgnoreCase))
			{
				string text = fileName;
				int length = partialExtension.Length;
				return text.Substring(0, text.Length - length);
			}
		}
		return fileName;
	}

	public static bool IsPartial(string path)
	{
		return PartialExtensions.Any((string e) => path.EndsWith(e, StringComparison.OrdinalIgnoreCase));
	}

	public static string FormatSize(long bytes)
	{
		if (bytes >= 1048576)
		{
			if (bytes >= 1073741824)
			{
				return $"{(double)bytes / 1073741824.0:0.0} GB";
			}
			return $"{(double)bytes / 1048576.0:0.0} MB";
		}
		if (bytes >= 1024)
		{
			return $"{(double)bytes / 1024.0:0} KB";
		}
		return $"{bytes} B";
	}
}
