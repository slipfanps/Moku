using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Moku.Core.Integrations;
using SkiaSharp;

namespace Moku.Services;

internal sealed class CaptureGallery : IDisposable
{
	private const int MaxPerKind = 60;

	private const int ThumbnailWidth = 360;

	private const int ThumbnailHeight = 202;

	private const int SettleMs = 400;

	private const int KeepThumbnails = 24;

	private const long OnScreenMs = 2000L;

	private readonly object _gate = new object();

	private readonly Dictionary<string, (SKImage? Image, DateTime Written)> _thumbnails = new Dictionary<string, (SKImage, DateTime)>(StringComparer.OrdinalIgnoreCase);

	private readonly Dictionary<string, long> _drawnAt = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

	private readonly List<SKImage> _retired = new List<SKImage>();

	private readonly Queue<string> _wanted = new Queue<string>();

	private readonly HashSet<string> _queued = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	private readonly List<FileSystemWatcher> _watchers = new List<FileSystemWatcher>();

	private IReadOnlyDictionary<CaptureKind, IReadOnlyList<CaptureItem>> _items = new Dictionary<CaptureKind, IReadOnlyList<CaptureItem>>();

	private Dictionary<string, DateTime> _written = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

	private Thread? _worker;

	private Timer? _rescan;

	private bool _disposed;

	private const long ForgetMs = 60000L;

	private const long ForgetCheckMs = 5000L;

	private long _forgetCheckedAt;

	public static string ScreenshotFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");

	public static string RecordingFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Moku");

	public event Action? Changed;

	public event Action? ItemsChanged;

	public void Start()
	{
		string recordingFolder = RecordingFolder;
		string[] array = new string[2] { ScreenshotFolder, recordingFolder };
		foreach (string text in array)
		{
			try
			{
				Directory.CreateDirectory(text);
				bool isRecordingDir = string.Equals(text, recordingFolder, StringComparison.OrdinalIgnoreCase);
				FileSystemWatcher fileSystemWatcher = new FileSystemWatcher(text)
				{
					IncludeSubdirectories = false,
					NotifyFilter = (isRecordingDir ? NotifyFilters.FileName : (NotifyFilters.FileName | NotifyFilters.LastWrite))
				};
				fileSystemWatcher.Created += delegate
				{
					ScanSoon();
				};
				fileSystemWatcher.Deleted += delegate
				{
					ScanSoon();
				};
				fileSystemWatcher.Renamed += delegate
				{
					ScanSoon();
				};
				if (!isRecordingDir)
				{
					fileSystemWatcher.Changed += delegate
					{
						ScanSoon();
					};
				}
				fileSystemWatcher.EnableRaisingEvents = true;
				_watchers.Add(fileSystemWatcher);
			}
			catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException) ? 1 : 0) != 0)
			{
				Log.Write("Captures: cannot watch " + text + ": " + ex.Message);
			}
		}
		System.Threading.Tasks.Task.Run((Action)ScanGuarded);
	}

	public IReadOnlyList<CaptureItem> Items(CaptureKind kind)
	{
		lock (_gate)
		{
			return _items.GetValueOrDefault(kind) ?? Array.Empty<CaptureItem>();
		}
	}

	public SKImage? Thumbnail(string path)
	{
		lock (_gate)
		{
			if (_disposed)
			{
				return null;
			}
			if (_thumbnails.TryGetValue(path, out (SKImage, DateTime) value))
			{
				if (value.Item1 != null)
				{
					_drawnAt[path] = Environment.TickCount64;
				}
				return value.Item1;
			}
			if (_queued.Add(path))
			{
				_wanted.Enqueue(path);
			}
			if (_worker == null)
			{
				_worker = new Thread(LoadThumbnails)
				{
					IsBackground = true,
					Name = "Moku thumbnails",
					Priority = ThreadPriority.BelowNormal
				};
				_worker.SetApartmentState(ApartmentState.STA);
				_worker.Start();
			}
			else
			{
				Monitor.PulseAll(_gate);
			}
			return null;
		}
	}

	private void ScanSoon()
	{
		lock (_gate)
		{
			if (_disposed)
			{
				return;
			}
			if (_rescan == null)
			{
				_rescan = new Timer(delegate
				{
					ScanGuarded();
				}, null, 400, -1);
			}
			else
			{
				_rescan.Change(400, -1);
			}
		}
	}

	private void ScanGuarded()
	{
		try
		{
			Scan();
		}
		catch (Exception ex)
		{
			Log.Write("Captures: rescan failed: " + ex.Message);
		}
	}

	private void Scan()
	{
		List<(string, DateTime)> files = Files(ScreenshotFolder);
		List<(string, DateTime)> files2 = Files(RecordingFolder);
		Dictionary<CaptureKind, IReadOnlyList<CaptureItem>> dictionary = new Dictionary<CaptureKind, IReadOnlyList<CaptureItem>>
		{
			[CaptureKind.Screenshot] = CaptureFiles.Of(CaptureKind.Screenshot, files, 60),
			[CaptureKind.Snip] = CaptureFiles.Of(CaptureKind.Snip, files, 60),
			[CaptureKind.Recording] = CaptureFiles.Of(CaptureKind.Recording, files2, 60)
		};
		Dictionary<string, DateTime> dictionary2 = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
		foreach (CaptureItem item in dictionary.Values.SelectMany((IReadOnlyList<CaptureItem> l) => l))
		{
			dictionary2.TryAdd(item.Path, item.Taken);
		}
		bool flag;
		lock (_gate)
		{
			if (_disposed)
			{
				return;
			}
			flag = !dictionary2.Keys.ToHashSet<string>(StringComparer.OrdinalIgnoreCase).SetEquals(_written.Keys);
			_items = dictionary;
			_written = dictionary2;
			foreach (var (text2, tuple2) in _thumbnails.ToList())
			{
				if (!dictionary2.TryGetValue(text2, out var value) || !(value == tuple2.Item2) || tuple2.Item1 == null)
				{
					var (sKImage, _) = tuple2;
					if (sKImage != null)
					{
						_retired.Add(sKImage);
					}
					_thumbnails.Remove(text2);
					_drawnAt.Remove(text2);
					_queued.Remove(text2);
				}
			}
		}
		if (flag)
		{
			this.ItemsChanged?.Invoke();
		}
		this.Changed?.Invoke();
	}

	private void Evict()
	{
		int num = _thumbnails.Count<KeyValuePair<string, (SKImage, DateTime)>>((KeyValuePair<string, (SKImage Image, DateTime Written)> t) => t.Value.Image != null);
		long tickCount = Environment.TickCount64;
		while (num > 24)
		{
			string text = null;
			long num2 = long.MaxValue;
			foreach (KeyValuePair<string, (SKImage, DateTime)> thumbnail in _thumbnails)
			{
				thumbnail.Deconstruct(out var key, out var value);
				string text2 = key;
				if (value.Item1 != null)
				{
					long valueOrDefault = _drawnAt.GetValueOrDefault(text2);
					if (valueOrDefault < num2)
					{
						text = text2;
						num2 = valueOrDefault;
					}
				}
			}
			if (text == null || tickCount - num2 < 2000)
			{
				break;
			}
			_retired.Add(_thumbnails[text].Image);
			_thumbnails.Remove(text);
			_drawnAt.Remove(text);
			_queued.Remove(text);
			num--;
		}
	}

	private static List<(string Path, DateTime Written)> Files(string folder)
	{
		try
		{
			if (!Directory.Exists(folder))
			{
				return new List<(string, DateTime)>();
			}
			return (from f in new DirectoryInfo(folder).EnumerateFiles()
				select (FullName: f.FullName, LastWriteTime: f.LastWriteTime)).ToList();
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			Log.Write("Captures: cannot list " + folder + ": " + ex.Message);
			return new List<(string, DateTime)>();
		}
	}

	private void LoadThumbnails()
	{
		while (true)
		{
			string text;
			DateTime valueOrDefault;
			lock (_gate)
			{
				while (_wanted.Count == 0 && !_disposed)
				{
					Monitor.Wait(_gate);
				}
				if (_disposed)
				{
					break;
				}
				text = _wanted.Dequeue();
				valueOrDefault = _written.GetValueOrDefault(text);
			}
			SKImage sKImage = null;
			try
			{
				sKImage = ShellThumbnail.Load(text, 360, 202);
			}
			catch (Exception ex)
			{
				Log.Write("Thumbnail: " + ex.Message);
			}
			lock (_gate)
			{
				if (_disposed)
				{
					sKImage?.Dispose();
					break;
				}
				if (_thumbnails.TryGetValue(text, out (SKImage, DateTime) value) && value.Item1 != null)
				{
					_retired.Add(value.Item1);
				}
				_thumbnails[text] = (sKImage, valueOrDefault);
				if (sKImage != null)
				{
					_drawnAt[text] = Environment.TickCount64;
					Evict();
				}
			}
			try
			{
				this.Changed?.Invoke();
			}
			catch (Exception ex2)
			{
				Log.Write("Thumbnail handler: " + ex2.Message);
			}
		}
	}

	public void Sweep()
	{
		lock (_gate)
		{
			long tickCount = Environment.TickCount64;
			if (_drawnAt.Count > 0 && tickCount - _forgetCheckedAt >= 5000)
			{
				_forgetCheckedAt = tickCount;
				foreach (var (text2, num2) in _drawnAt.ToList())
				{
					if (tickCount - num2 >= 60000)
					{
						if (_thumbnails.Remove(text2, out (SKImage, DateTime) value) && value.Item1 != null)
						{
							_retired.Add(value.Item1);
						}
						_drawnAt.Remove(text2);
						_queued.Remove(text2);
					}
				}
			}
			foreach (SKImage item in _retired)
			{
				item.Dispose();
			}
			_retired.Clear();
		}
	}

	public void Dispose()
	{
		lock (_gate)
		{
			_disposed = true;
			_rescan?.Dispose();
			_rescan = null;
			Monitor.PulseAll(_gate);
			foreach (var value in _thumbnails.Values)
			{
				value.Image?.Dispose();
			}
			foreach (SKImage item in _retired)
			{
				item.Dispose();
			}
			_thumbnails.Clear();
			_drawnAt.Clear();
			_retired.Clear();
		}
		foreach (FileSystemWatcher watcher in _watchers)
		{
			watcher.Dispose();
		}
	}
}
