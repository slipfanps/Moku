using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using Moku.Core.Activities;
using Moku.Platform;

namespace Moku.Services;

internal sealed class DownloadService : IDisposable
{
	private const double MinSampleSeconds = 0.9;

	private const double DormantCheckSeconds = 30.0;

	private readonly DownloadTracker _tracker = new DownloadTracker();

	private readonly Stopwatch _clock = Stopwatch.StartNew();

	private FileSystemWatcher? _watcher;

	private string? _folder;

	private volatile bool _dirty;

	private volatile bool _hasDormant;

	private double _lastSampleAt = -10.0;

	private Task<List<PartialFile>?>? _scan;

	private double _scanAt;

	public IReadOnlyList<DownloadProgress> Active => _tracker.Active;

	public bool Any => _tracker.Any;

	public bool NeedsSampling
	{
		get
		{
			if (!_dirty && !_tracker.Any)
			{
				return _scan != null;
			}
			return true;
		}
	}

	public event Action? Changed;

	public event Action<string>? Completed;

	public void Start()
	{
		_folder = KnownFolders.DownloadsPath();
		if (_folder == null || !Directory.Exists(_folder))
		{
			Log.Write("Downloads folder not found; download activity is off.");
			return;
		}
		try
		{
			_watcher = new FileSystemWatcher(_folder)
			{
				NotifyFilter = (NotifyFilters.FileName | NotifyFilters.Size),
				IncludeSubdirectories = false
			};
			_watcher.Created += OnFileEvent;
			_watcher.Deleted += OnFileEvent;
			_watcher.Renamed += OnFileEvent;
			_watcher.Changed += OnSizeChanged;
			_watcher.Error += delegate(object _, ErrorEventArgs e)
			{
				Log.Write("Download watcher failed: " + e.GetException().Message);
			};
			_watcher.EnableRaisingEvents = true;
			_dirty = true;
		}
		catch (Exception ex)
		{
			Log.Write("Download watcher unavailable: " + ex.Message);
		}
	}

	private void OnFileEvent(object sender, FileSystemEventArgs e)
	{
		if (DownloadTracker.IsPartial(e.FullPath) || IsCompletedPartial(e))
		{
			_dirty = true;
			this.Changed?.Invoke();
		}
	}

	private void OnSizeChanged(object sender, FileSystemEventArgs e)
	{
		if (_hasDormant && !_dirty && DownloadTracker.IsPartial(e.FullPath))
		{
			_dirty = true;
		}
	}

	private static bool IsCompletedPartial(FileSystemEventArgs e)
	{
		if (e is RenamedEventArgs renamedEventArgs)
		{
			return DownloadTracker.IsPartial(renamedEventArgs.OldFullPath);
		}
		return false;
	}

	public void Sample()
	{
		if (_folder == null)
		{
			return;
		}
		Task<List<PartialFile>> scan = _scan;
		if (scan != null && scan.IsCompleted)
		{
			_scan = null;
			List<PartialFile> result = scan.Result;
			if (result != null)
			{
				foreach (string item in _tracker.Observe(result, _scanAt))
				{
					this.Completed?.Invoke(item);
				}
			}
			_hasDormant = _tracker.HasDormant;
		}
		if (_scan != null)
		{
			return;
		}
		double totalSeconds = _clock.Elapsed.TotalSeconds;
		bool flag = _tracker.HasDormant && totalSeconds - _lastSampleAt >= 30.0;
		if ((_dirty || _tracker.Any || flag) && !(totalSeconds - _lastSampleAt < 0.9))
		{
			_lastSampleAt = totalSeconds;
			_dirty = false;
			_scanAt = totalSeconds;
			string folder = _folder;
			_scan = Task.Run(() => ListPartials(folder));
			_scan.ContinueWith(delegate
			{
				this.Changed?.Invoke();
			}, TaskScheduler.Default);
		}
	}

	private static List<PartialFile>? ListPartials(string folder)
	{
		List<PartialFile> list = new List<PartialFile>();
		try
		{
			foreach (string item in Directory.EnumerateFiles(folder))
			{
				if (DownloadTracker.IsPartial(item))
				{
					try
					{
						list.Add(new PartialFile(item, new FileInfo(item).Length));
					}
					catch (IOException)
					{
					}
					catch (UnauthorizedAccessException)
					{
					}
				}
			}
			return list;
		}
		catch (Exception ex3)
		{
			Log.Write("Downloads folder could not be read: " + ex3.Message);
			return null;
		}
	}

	public void Dispose()
	{
		try
		{
			if (_watcher != null)
			{
				_watcher.EnableRaisingEvents = false;
				_watcher.Dispose();
			}
		}
		catch
		{
		}
		_watcher = null;
	}
}
