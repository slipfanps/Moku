using System;
using System.Collections.Generic;
using System.Threading;
using SkiaSharp;

namespace Moku.Services;

internal sealed class ThumbnailCache : IDisposable
{
	private const int Pixels = 192;

	private const int Keep = 32;

	private readonly object _gate = new object();

	private readonly Dictionary<string, SKImage?> _images = new Dictionary<string, SKImage>(StringComparer.OrdinalIgnoreCase);

	private readonly LinkedList<string> _order = new LinkedList<string>();

	private readonly Queue<string> _wanted = new Queue<string>();

	private readonly HashSet<string> _queued = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	private readonly List<SKImage> _retired = new List<SKImage>();

	private readonly Dictionary<string, DateTime> _failed = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

	private const double RetrySeconds = 10.0;

	private Thread? _worker;

	private bool _disposed;

	public event Action? Changed;

	public SKImage? Thumbnail(string path)
	{
		lock (_gate)
		{
			if (_disposed)
			{
				return null;
			}
			if (_images.TryGetValue(path, out SKImage value))
			{
				return value;
			}
			if (_failed.TryGetValue(path, out var value2) && (DateTime.UtcNow - value2).TotalSeconds < 10.0)
			{
				return null;
			}
			_failed.Remove(path);
			if (_queued.Add(path))
			{
				_wanted.Enqueue(path);
			}
			if (_worker == null)
			{
				_worker = new Thread(Load)
				{
					IsBackground = true,
					Name = "Moku shelf thumbnails",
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

	private void Load()
	{
		while (true)
		{
			string text;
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
			}
			SKImage sKImage = null;
			try
			{
				sKImage = ShellThumbnail.Load(text, 192, previewOnly: true);
			}
			catch (Exception ex)
			{
				Log.Write("Shelf thumbnail: " + ex.Message);
			}
			lock (_gate)
			{
				if (_disposed)
				{
					sKImage?.Dispose();
					break;
				}
				_queued.Remove(text);
				if (sKImage == null)
				{
					_failed[text] = DateTime.UtcNow;
					continue;
				}
				_images[text] = sKImage;
				_order.AddLast(text);
				while (_order.Count > 32)
				{
					string value = _order.First.Value;
					_order.RemoveFirst();
					if (_images.Remove(value, out SKImage value2) && value2 != null)
					{
						_retired.Add(value2);
					}
				}
			}
			try
			{
				this.Changed?.Invoke();
			}
			catch (Exception ex2)
			{
				Log.Write("Shelf thumbnail handler: " + ex2.Message);
			}
		}
	}

	public void Sweep()
	{
		lock (_gate)
		{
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
			Monitor.PulseAll(_gate);
			foreach (SKImage value in _images.Values)
			{
				value?.Dispose();
			}
			_images.Clear();
			Sweep();
		}
	}
}
