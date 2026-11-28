using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Moku.Core.Integrations;
using Moku.Platform;
using SkiaSharp;
using Windows.Foundation;
using Windows.Storage.Streams;
using Windows.UI.Notifications;

namespace Moku.Services;

internal sealed class SenderIcons : IDisposable
{
	private const int Pixels = 96;

	private const int MaxEntries = 50;

	private sealed class Entry(string key)
	{
		public readonly string Key = key;

		public readonly TaskCompletionSource<SKImage?> Ready = new TaskCompletionSource<SKImage?>(TaskCreationOptions.RunContinuationsAsynchronously);

		public LinkedListNode<Entry>? Node;

		public SKImage? Image;

		public int PinCount;

		public bool Retired;
	}

	private readonly object _gate = new object();

	private readonly Dictionary<string, Entry> _icons = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);

	private readonly LinkedList<Entry> _lru = new LinkedList<Entry>();

	private bool _disposed;

	public async Task<SKImage?> ForAsync(UserNotification notification, string appId, string appName)
	{
		string key = ((appId.Length > 0) ? appId : ("name:" + appName));
		Entry entry;
		bool isLoader = false;
		List<SKImage>? evictedImages = null;
		lock (_gate)
		{
			if (_disposed)
			{
				return null;
			}
			if (_icons.TryGetValue(key, out Entry? existing))
			{
				entry = existing;
				if (entry.Node != null && entry.Node.List == _lru && !object.ReferenceEquals(_lru.First, entry.Node))
				{
					_lru.Remove(entry.Node);
					_lru.AddFirst(entry.Node);
				}
				entry.PinCount++;
			}
			else
			{
				entry = new Entry(key);
				entry.Node = _lru.AddFirst(entry);
				entry.PinCount = 1;
				_icons.Add(key, entry);
				isLoader = true;
				while (_lru.Count > MaxEntries)
				{
					LinkedListNode<Entry>? tail = _lru.Last;
					if (tail == null)
					{
						break;
					}
					Entry victim = tail.Value;
					_lru.RemoveLast();
					_icons.Remove(victim.Key);
					victim.Node = null;
					victim.Retired = true;
					if (victim.PinCount == 0 && victim.Image != null)
					{
						evictedImages ??= new List<SKImage>();
						evictedImages.Add(victim.Image);
						victim.Image = null;
					}
				}
			}
		}
		if (evictedImages != null)
		{
			foreach (SKImage evicted in evictedImages)
			{
				evicted.Dispose();
			}
		}
		try
		{
			SKImage? sKImage;
			if (isLoader)
			{
				SKImage? produced;
				try
				{
					produced = await FindAsync(notification, appId, appName).ConfigureAwait(false);
				}
				catch (Exception ex)
				{
					Log.Write("Notifications: icon for " + appName + " failed: " + ex.Message);
					lock (_gate)
					{
						if (_icons.TryGetValue(key, out Entry? current) && object.ReferenceEquals(current, entry))
						{
							_icons.Remove(key);
							if (entry.Node != null && entry.Node.List == _lru)
							{
								_lru.Remove(entry.Node);
							}
							entry.Node = null;
						}
						entry.Retired = true;
					}
					entry.Ready.TrySetResult(null);
					return null;
				}
				SKImage? disposeNow = null;
				bool disposedNow;
				lock (_gate)
				{
					disposedNow = _disposed;
					if (disposedNow)
					{
						disposeNow = produced;
						entry.Retired = true;
					}
					else
					{
						entry.Image = produced;
					}
				}
				if (disposedNow)
				{
					entry.Ready.TrySetResult(null);
					disposeNow?.Dispose();
					return null;
				}
				entry.Ready.TrySetResult(produced);
				sKImage = produced;
			}
			else
			{
				sKImage = await entry.Ready.Task.ConfigureAwait(false);
			}
			bool shouldCopy;
			lock (_gate)
			{
				shouldCopy = !_disposed && sKImage != null;
			}
			return shouldCopy ? Copy(sKImage!) : null;
		}
		catch (Exception ex2)
		{
			Log.Write("Notifications: icon for " + appName + " failed: " + ex2.Message);
			return null;
		}
		finally
		{
			Unpin(entry);
		}
	}

	private void Unpin(Entry entry)
	{
		SKImage? toDispose = null;
		lock (_gate)
		{
			entry.PinCount--;
			if (entry.Retired && entry.PinCount == 0 && entry.Image != null)
			{
				toDispose = entry.Image;
				entry.Image = null;
			}
		}
		toDispose?.Dispose();
	}

	public void Dispose()
	{
		List<SKImage>? toDispose = null;
		lock (_gate)
		{
			if (_disposed)
			{
				return;
			}
			_disposed = true;
			foreach (Entry entry in _icons.Values)
			{
				entry.Node = null;
				entry.Retired = true;
				if (entry.PinCount == 0 && entry.Image != null)
				{
					toDispose ??= new List<SKImage>();
					toDispose.Add(entry.Image);
					entry.Image = null;
				}
			}
			_icons.Clear();
			_lru.Clear();
		}
		if (toDispose != null)
		{
			foreach (SKImage image in toDispose)
			{
				image.Dispose();
			}
		}
	}

	private static async Task<SKImage?> FindAsync(UserNotification notification, string appId, string appName)
	{
		List<string> misses = new List<string>(3);
		SKImage sKImage = await FromPackageLogoAsync(notification, misses);
		string text = "";
		if (sKImage == null && appId.Length > 0)
		{
			sKImage = await OnSta(() => FromShell("shell:AppsFolder\\" + appId, "Start", misses));
			text = "its Start menu entry";
		}
		if (sKImage == null)
		{
			string exe = ExeOf(appId);
			if (exe != null)
			{
				sKImage = await OnSta(() => FromShell(exe, "exe", misses));
				text = "its exe";
			}
		}
		if (sKImage == null)
		{
			Log.Write($"Notifications: no icon for {appName} ({appId}): {string.Join("; ", misses)}. Its notices show its initial.");
		}
		else if (text.Length > 0)
		{
			Log.Write($"Notifications: {appName}'s icon comes from {text}.");
		}
		return sKImage;
	}

	private static async Task<SKImage?> FromPackageLogoAsync(UserNotification notification, List<string> misses)
	{
		_ = 1;
		try
		{
			using IRandomAccessStreamWithContentType stream = await notification.AppInfo.DisplayInfo.GetLogo(new Size(96f, 96f)).OpenReadAsync();
			using Stream net = stream.AsStreamForRead();
			using MemoryStream buffer = new MemoryStream();
			await net.CopyToAsync(buffer);
			if (buffer.Length == 0L)
			{
				misses.Add("logo: empty");
				return null;
			}
			using SKData data = SKData.CreateCopy(buffer.ToArray());
			using SKBitmap sKBitmap = SKBitmap.Decode(data);
			if (sKBitmap == null)
			{
				misses.Add("logo: not a picture");
				return null;
			}
			if (IsBlank(sKBitmap))
			{
				misses.Add("logo: blank");
				return null;
			}
			return SKImage.FromBitmap(sKBitmap);
		}
		catch (Exception ex)
		{
			misses.Add("logo: " + ex.Message);
			return null;
		}
	}

	private static SKImage? FromShell(string path, string label, List<string> misses)
	{
		try
		{
			SKImage? obj = ShellThumbnail.Load(path, 96) ?? (InstalledApps.IsShellPath(path) ? LaunchSlots.IconFor(path) : null);
			if (obj == null)
			{
				misses.Add(label + ": none");
			}
			return obj;
		}
		catch (Exception ex)
		{
			misses.Add(label + ": " + ex.Message);
			return null;
		}
	}

	private static string? ExeOf(string appId)
	{
		string text = appId;
		if (ToastSender.TrySplitKnownFolder(appId, out Guid folder, out string rest))
		{
			string text2 = KnownFolder(folder);
			text = ((text2 != null) ? Path.Combine(text2, rest) : "");
		}
		if (!ToastSender.IsExePath(text) || !File.Exists(text))
		{
			return null;
		}
		return text;
	}

	private static string? KnownFolder(Guid folder)
	{
		if (SHGetKnownFolderPath(folder, 0u, 0, out var path) != 0)
		{
			return null;
		}
		try
		{
			return Marshal.PtrToStringUni(path);
		}
		finally
		{
			Marshal.FreeCoTaskMem(path);
		}
	}

	private static Task<SKImage?> OnSta(Func<SKImage?> work)
	{
		TaskCompletionSource<SKImage?> done = new TaskCompletionSource<SKImage>(TaskCreationOptions.RunContinuationsAsynchronously);
		Thread thread = new Thread((ThreadStart)delegate
		{
			try
			{
				done.SetResult(work());
			}
			catch (Exception exception)
			{
				done.SetException(exception);
			}
		});
		thread.IsBackground = true;
		thread.Name = "Moku sender icon";
		thread.SetApartmentState(ApartmentState.STA);
		thread.Start();
		return done.Task;
	}

	private static bool IsBlank(SKBitmap bitmap)
	{
		for (int i = 0; i < bitmap.Height; i += 2)
		{
			for (int j = 0; j < bitmap.Width; j += 2)
			{
				if (bitmap.GetPixel(j, i).Alpha > 8)
				{
					return false;
				}
			}
		}
		return true;
	}

	private static SKImage? Copy(SKImage image)
	{
		using SKPixmap sKPixmap = image.PeekPixels();
		return (sKPixmap == null) ? null : SKImage.FromPixelCopy(sKPixmap);
	}

	[DllImport("shell32.dll")]
	private static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, nint token, out nint path);
}
