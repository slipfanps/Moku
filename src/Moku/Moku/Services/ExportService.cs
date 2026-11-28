using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Moku.Core.Activities;

namespace Moku.Services;

internal sealed class ExportService : IDisposable
{
	private const double MinSampleSeconds = 0.9;

	private readonly Stopwatch _clock;

	private readonly ExportTracker _tracker = new ExportTracker();

	private readonly List<FileSystemWatcher> _watchers = new List<FileSystemWatcher>();

	private readonly HashSet<string> _candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	private readonly object _gate = new object();

	private double _lastSampleAt = -10.0;

	private volatile bool _dirty;

	private Task<(string[] Paths, List<GrowingFile> Files)>? _scan;

	private double _scanAt;

	public IReadOnlyList<ExportProgress> Active => _tracker.Active;

	public bool Any => _tracker.Any;

	public bool NeedsSampling
	{
		get
		{
			if (!_dirty && !_tracker.Any && _scan == null)
			{
				return CandidateCount > 0;
			}
			return true;
		}
	}

	private int CandidateCount
	{
		get
		{
			lock (_gate)
			{
				return _candidates.Count;
			}
		}
	}

	public event Action? Changed;

	public event Action<ExportDone>? Completed;

	public ExportService(Stopwatch clock)
	{
		_clock = clock;
	}

	public void Configure(IEnumerable<string> folders)
	{
		Stop();
		foreach (string item in (from f in folders
			select f.Trim() into f
			where f.Length > 0
			select f).Distinct<string>(StringComparer.OrdinalIgnoreCase))
		{
			if (!Directory.Exists(item))
			{
				Log.Write("Export folder not found: " + item);
				continue;
			}
			try
			{
				FileSystemWatcher fileSystemWatcher = new FileSystemWatcher(item)
				{
					NotifyFilter = (NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.LastWrite),
					IncludeSubdirectories = true
				};
				fileSystemWatcher.Created += OnFileEvent;
				fileSystemWatcher.Changed += OnFileEvent;
				fileSystemWatcher.Renamed += OnFileEvent;
				fileSystemWatcher.Error += delegate(object _, ErrorEventArgs e)
				{
					Log.Write("Export watcher failed: " + e.GetException().Message);
				};
				fileSystemWatcher.EnableRaisingEvents = true;
				_watchers.Add(fileSystemWatcher);
			}
			catch (Exception ex)
			{
				Log.Write("Export watcher unavailable for " + item + ": " + ex.Message);
			}
		}
	}

	private void OnFileEvent(object sender, FileSystemEventArgs e)
	{
		if (ExportTracker.IsExportable(e.FullPath))
		{
			bool flag;
			lock (_gate)
			{
				flag = _candidates.Add(e.FullPath);
			}
			bool dirty = _dirty;
			_dirty = true;
			if (flag || !dirty)
			{
				this.Changed?.Invoke();
			}
		}
	}

	public void Sample()
	{
		Task<(string[], List<GrowingFile>)> scan = _scan;
		if (scan != null && scan.IsCompleted)
		{
			_scan = null;
			if (scan.IsCompletedSuccessfully)
			{
				Take(scan.Result.Item1, scan.Result.Item2, _scanAt);
			}
		}
		if (_scan != null || !NeedsSampling)
		{
			return;
		}
		double totalSeconds = _clock.Elapsed.TotalSeconds;
		if (!(totalSeconds - _lastSampleAt < 0.9))
		{
			_lastSampleAt = totalSeconds;
			_dirty = false;
			string[] paths;
			lock (_gate)
			{
				paths = _candidates.ToArray();
			}
			_scanAt = totalSeconds;
			_scan = Task.Run(() => (paths: paths, ReadSizes(paths)));
			_scan.ContinueWith(delegate
			{
				this.Changed?.Invoke();
			}, TaskScheduler.Default);
		}
	}

	private static List<GrowingFile> ReadSizes(string[] paths)
	{
		List<GrowingFile> list = new List<GrowingFile>(paths.Length);
		foreach (string text in paths)
		{
			try
			{
				FileInfo fileInfo = new FileInfo(text);
				if (fileInfo.Exists)
				{
					list.Add(new GrowingFile(text, fileInfo.Length));
				}
			}
			catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException) ? 1 : 0) != 0)
			{
			}
		}
		return list;
	}

	private void Take(string[] paths, List<GrowingFile> files, double at)
	{
		IReadOnlyList<ExportDone> readOnlyList = _tracker.Observe(files, at);
		HashSet<string> sampled = new HashSet<string>(paths, StringComparer.OrdinalIgnoreCase);
		lock (_gate)
		{
			_candidates.RemoveWhere((string p) => !_tracker.IsWatched(p) && sampled.Contains(p));
		}
		foreach (ExportDone item in readOnlyList)
		{
			this.Completed?.Invoke(item);
		}
	}

	private void Stop()
	{
		foreach (FileSystemWatcher watcher in _watchers)
		{
			try
			{
				watcher.EnableRaisingEvents = false;
				watcher.Dispose();
			}
			catch (Exception)
			{
			}
		}
		_watchers.Clear();
		lock (_gate)
		{
			_candidates.Clear();
		}
		_scan = null;
	}

	public void Dispose()
	{
		Stop();
	}
}
