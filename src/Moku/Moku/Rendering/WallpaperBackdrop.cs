using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using Moku.Core.Integrations;
using Moku.Platform;
using SkiaSharp;

namespace Moku.Rendering;

internal static class WallpaperBackdrop
{
	private sealed record Monitor(string Id, RECT Rect, string Path);

	private enum Position
	{
		Center,
		Tile,
		Stretch,
		Fit,
		Fill,
		Span
	}

	[ComImport]
	[Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")]
	private class DesktopWallpaperClass
	{
	}

	[ComImport]
	[Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IDesktopWallpaper
	{
		void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitorId, [MarshalAs(UnmanagedType.LPWStr)] string wallpaper);

		[return: MarshalAs(UnmanagedType.LPWStr)]
		string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitorId);

		[return: MarshalAs(UnmanagedType.LPWStr)]
		string GetMonitorDevicePathAt(uint monitorIndex);

		uint GetMonitorDevicePathCount();

		RECT GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitorId);

		void SetBackgroundColor(uint color);

		uint GetBackgroundColor();

		void SetPosition(Position position);

		Position GetPosition();
	}

	internal sealed class Lease : IDisposable
	{
		private GlassBackdrop? _picture;

		private int _disposed;

		internal Lease(GlassBackdrop picture)
		{
			_picture = picture;
		}

		public GlassBackdrop? Picture => Volatile.Read(ref _picture);

		public void Dispose()
		{
			if (Interlocked.Exchange(ref _disposed, 1) == 0)
			{
				GlassBackdrop? picture = Interlocked.Exchange(ref _picture, null);
				Release(picture);
			}
		}
	}

	private readonly record struct UnderKey(GlassBackdrop Wall, SKRectI Rect);

	private sealed class UnderKeyComparer : IEqualityComparer<UnderKey>
	{
		public static readonly UnderKeyComparer Instance = new UnderKeyComparer();

		public bool Equals(UnderKey x, UnderKey y)
		{
			return ReferenceEquals(x.Wall, y.Wall) && x.Rect.Equals(y.Rect);
		}

		public int GetHashCode(UnderKey obj)
		{
			return HashCode.Combine(RuntimeHelpers.GetHashCode(obj.Wall), obj.Rect);
		}
	}

	private const double CheckSeconds = 60.0;

	private const int LookMs = 5000;

	private const int SettleMs = 2500;

	private const int SettleReads = 2;

	private const int WantedForMs = 25000;

	private const float BlurSigma = 4f;

	private const int RebuildDelayMs = 700;

	private const int ChangedDelayMs = 400;

	private const int MaxUnderCache = 32;

	private static volatile GlassBlurLook _look = GlassBlur.For(50, 4f);

	private static GlassBlurLook? _builtLook;

	private static volatile GlassBackdrop? _current;

	private static volatile GlassBackdrop? _still;

	private static string _signature = "";

	private static long _stillAt = -4611686018427387904L;

	private static long _shownStamp;

	private static long _wantedAt;

	private static Timer? _timer;

	private static volatile bool _shutdown;

	private static string _liveSignature = "";

	private static int _settleReads;

	private static readonly LiveWallpaper Live = new LiveWallpaper();

	private static readonly object Gate = new object();

	private static readonly object LeaseGate = new object();

	private static readonly object TimerGate = new object();

	private static readonly object StaGate = new object();

	private static readonly object UnderGate = new object();

	private static readonly Dictionary<GlassBackdrop, int> Leases = new Dictionary<GlassBackdrop, int>(ReferenceEqualityComparer.Instance);

	private static readonly Dictionary<UnderKey, GlassBackdrop> UnderCache = new Dictionary<UnderKey, GlassBackdrop>(UnderKeyComparer.Instance);

	private static readonly Queue<UnderKey> UnderOrder = new Queue<UnderKey>();

	private static Thread? _staThread;

	private static AutoResetEvent? _staWake;

	private static GlassBlurLook _staLook = _look;

	private static ManualResetEventSlim? _staDone;

	private static bool _staHasWork;

	private static bool _staStop;

	private static volatile bool _isLive;

	public static bool IsLive => _isLive;

	public static GlassBackdrop? Still => _still;

	public static GlassBlurLook BlurLook => _look;

	public static Action? Changed { get; set; }

	public static GlassBackdrop? Current(double seconds)
	{
		WakeTimer();
		return _current;
	}

	public static Lease? LeaseCurrent(double seconds)
	{
		WakeTimer();
		lock (LeaseGate)
		{
			GlassBackdrop? current = _current;
			if ((object?)current == null)
			{
				return null;
			}
			Leases[current] = Leases.GetValueOrDefault(current) + 1;
			return new Lease(current);
		}
	}

	public static Lease? LeaseStill()
	{
		lock (LeaseGate)
		{
			GlassBackdrop? still = _still;
			if ((object?)still == null)
			{
				return null;
			}
			Leases[still] = Leases.GetValueOrDefault(still) + 1;
			return new Lease(still);
		}
	}

	private static void WakeTimer()
	{
		long tickCount = Environment.TickCount64;
		bool flag = tickCount - Interlocked.Exchange(ref _wantedAt, tickCount) > 25000;
		lock (TimerGate)
		{
			_shutdown = false;
			if (_timer == null)
			{
				_timer = new Timer(delegate
				{
					Tick();
				}, null, 0, -1);
				return;
			}
			if (flag)
			{
				_timer.Change(0, -1);
			}
		}
	}

	public static void Invalidate()
	{
		Interlocked.Exchange(ref _stillAt, -4611686018427387904L);
		lock (TimerGate)
		{
			if (!_shutdown)
			{
				_timer?.Change(400, -1);
			}
		}
	}

	public static void Rest()
	{
		Interlocked.Exchange(ref _wantedAt, -4611686018427387904L);
	}

	public static void SetStrength(int percent)
	{
		_look = GlassBlur.For(percent, 4f);
		lock (TimerGate)
		{
			if (!_shutdown)
			{
				_timer?.Change(700, -1);
			}
		}
	}

	private static void Tick()
	{
		int dueTime = 5000;
		lock (Gate)
		{
			if (!_shutdown)
			{
				try
				{
					long tickCount = Environment.TickCount64;
					if (tickCount - Interlocked.Read(in _wantedAt) <= 25000)
					{
						GlassBlurLook look = _look;
						long num = Stamp(TranscodedWallpaper());
						if ((double)(tickCount - Interlocked.Read(in _stillAt)) >= 60000.0 || (object)look != _builtLook || num != _shownStamp)
						{
							Interlocked.Exchange(ref _stillAt, tickCount);
							_builtLook = look;
							_shownStamp = num;
							RefreshStill(look);
							if (_shutdown)
							{
								return;
							}
						}
						if (_shutdown)
						{
							return;
						}
						dueTime = Look();
					}
				}
				catch (Exception ex)
				{
					Log.Write("Wallpaper glass: " + ex.Message);
				}
			}
		}
		lock (TimerGate)
		{
			if (!_shutdown)
			{
				_timer?.Change(dueTime, -1);
			}
		}
	}

	private static int Look()
	{
		IReadOnlyList<(nint, RECT)> readOnlyList = LiveWallpaper.Find();
		_isLive = readOnlyList.Count > 0;
		if (readOnlyList.Count == 0)
		{
			if (_liveSignature.Length > 0)
			{
				Log.Write("Wallpaper glass: live wallpaper gone");
			}
			_liveSignature = "";
			using Lease? stillLeaseOnly = LeaseStill();
			Show(stillLeaseOnly?.Picture);
			return 5000;
		}
		GlassBackdrop? stillSnap;
		using (Lease? sigLease = LeaseStill())
		{
			stillSnap = sigLease?.Picture;
		}
		string text = LiveWallpaper.Signature(readOnlyList) + "|" + RuntimeHelpers.GetHashCode(stillSnap);
		if (text != _liveSignature)
		{
			_liveSignature = text;
			_settleReads = 2;
			return 2500;
		}
		if (_settleReads == 0)
		{
			return 5000;
		}
		GlassBlurLook glassBlurLook = _builtLook ?? _look;
		using Lease? stillLease = LeaseStill();
		GlassBackdrop glassBackdrop = Live.Take(readOnlyList, stillLease?.Picture, glassBlurLook.Sigma, glassBlurLook.Scale);
		if ((object)glassBackdrop != null)
		{
			if (_shutdown)
			{
				glassBackdrop.Image.Dispose();
				Live.Release();
				return 5000;
			}
			_settleReads--;
			Show(glassBackdrop);
			if (_settleReads == 0)
			{
				Log.Write($"Wallpaper glass: live wallpaper, {readOnlyList.Count} window(s), frame kept");
			}
		}
		Live.Release();
		if (_settleReads <= 0)
		{
			return 5000;
		}
		return 2500;
	}

	private static SKImage? TryReclaimLocked(GlassBackdrop? candidate, out GlassBackdrop? reclaimed)
	{
		reclaimed = null;
		if ((object?)candidate == null || ReferenceEquals(candidate, _current) || ReferenceEquals(candidate, _still))
		{
			return null;
		}
		if (Leases.TryGetValue(candidate, out int count) && count > 0)
		{
			return null;
		}
		reclaimed = candidate;
		return candidate.Image;
	}

	private static void Release(GlassBackdrop? picture)
	{
		if ((object?)picture == null)
		{
			return;
		}
		SKImage? toDispose = null;
		GlassBackdrop? reclaimed = null;
		lock (LeaseGate)
		{
			if (!Leases.TryGetValue(picture, out int count))
			{
				return;
			}
			if (count > 1)
			{
				Leases[picture] = count - 1;
				return;
			}
			Leases.Remove(picture);
			toDispose = TryReclaimLocked(picture, out reclaimed);
		}
		if ((object?)reclaimed != null)
		{
			EvictUnderCache(reclaimed);
		}
		toDispose?.Dispose();
	}

	private static void Show(GlassBackdrop? picture)
	{
		SKImage? toDispose = null;
		GlassBackdrop? reclaimed = null;
		bool changed = false;
		lock (LeaseGate)
		{
			if (_shutdown)
			{
				toDispose = TryReclaimLocked(picture, out reclaimed);
			}
			else
			{
				GlassBackdrop? previous = _current;
				if (!ReferenceEquals(picture, previous))
				{
					_current = picture;
					changed = true;
					toDispose = TryReclaimLocked(previous, out reclaimed);
				}
			}
		}
		if ((object?)reclaimed != null)
		{
			EvictUnderCache(reclaimed);
		}
		toDispose?.Dispose();
		if (changed)
		{
			Changed?.Invoke();
		}
	}

	private static void RefreshStill(GlassBlurLook look)
	{
		ManualResetEventSlim done = new ManualResetEventSlim(initialState: false);
		AutoResetEvent? wake;
		lock (StaGate)
		{
			if (_shutdown)
			{
				done.Dispose();
				return;
			}
			if (_staThread == null || !_staThread.IsAlive)
			{
				_staStop = false;
				_staWake?.Dispose();
				_staWake = new AutoResetEvent(initialState: false);
				_staThread = new Thread(StaWorkerLoop)
				{
					IsBackground = true,
					Name = "Wallpaper glass"
				};
				_staThread.SetApartmentState(ApartmentState.STA);
				_staThread.Start();
			}
			_staLook = look;
			_staDone = done;
			_staHasWork = true;
			wake = _staWake;
		}
		wake?.Set();
		try
		{
			done.Wait();
		}
		finally
		{
			done.Dispose();
		}
	}

	private static void StaWorkerLoop()
	{
		while (true)
		{
			AutoResetEvent? wake;
			GlassBlurLook look;
			ManualResetEventSlim? done;
			bool hasWork;
			lock (StaGate)
			{
				if (_staStop)
				{
					return;
				}
				wake = _staWake;
				hasWork = _staHasWork;
				look = _staLook;
				done = _staDone;
				if (hasWork)
				{
					_staHasWork = false;
					_staDone = null;
				}
			}
			if (!hasWork)
			{
				if (wake == null)
				{
					return;
				}
				wake.WaitOne();
				continue;
			}
			try
			{
				Refresh(look);
			}
			catch (Exception ex)
			{
				Log.Write("Wallpaper glass: " + ex.Message);
			}
			finally
			{
				try
				{
					done?.Set();
				}
				catch (ObjectDisposedException)
				{
				}
			}
		}
	}

	public static void Shutdown()
	{
		Timer? timer;
		lock (TimerGate)
		{
			_shutdown = true;
			timer = _timer;
			_timer = null;
		}
		timer?.Dispose();
		Thread? staThread;
		AutoResetEvent? staWake;
		ManualResetEventSlim? staDone;
		lock (StaGate)
		{
			_staStop = true;
			_staHasWork = false;
			staThread = _staThread;
			staWake = _staWake;
			staDone = _staDone;
			_staThread = null;
			_staWake = null;
			_staDone = null;
		}
		staWake?.Set();
		try
		{
			staDone?.Set();
		}
		catch (ObjectDisposedException)
		{
		}
		if (staThread != null && staThread.ManagedThreadId != Environment.CurrentManagedThreadId)
		{
			if (staThread.Join(500))
			{
				staWake?.Dispose();
			}
		}
		else
		{
			staWake?.Dispose();
		}
		Changed = null;
		SKImage? img1;
		SKImage? img2 = null;
		GlassBackdrop? rec1;
		GlassBackdrop? rec2 = null;
		lock (LeaseGate)
		{
			GlassBackdrop? oldCurrent = _current;
			GlassBackdrop? oldStill = _still;
			_current = null;
			_still = null;
			img1 = TryReclaimLocked(oldCurrent, out rec1);
			if (!ReferenceEquals(oldStill, oldCurrent))
			{
				img2 = TryReclaimLocked(oldStill, out rec2);
			}
		}
		if ((object?)rec1 != null)
		{
			EvictUnderCache(rec1);
		}
		if ((object?)rec2 != null)
		{
			EvictUnderCache(rec2);
		}
		img1?.Dispose();
		img2?.Dispose();
		lock (UnderGate)
		{
			UnderCache.Clear();
			UnderOrder.Clear();
		}
	}

	private static void EvictUnderCache(GlassBackdrop? wall)
	{
		if ((object?)wall == null)
		{
			return;
		}
		lock (UnderGate)
		{
			if (UnderCache.Count == 0)
			{
				return;
			}
			List<UnderKey>? remove = null;
			foreach (UnderKey key in UnderCache.Keys)
			{
				if (ReferenceEquals(key.Wall, wall))
				{
					remove ??= new List<UnderKey>();
					remove.Add(key);
				}
			}
			if (remove == null)
			{
				return;
			}
			foreach (UnderKey key in remove)
			{
				UnderCache.Remove(key);
			}
			int remaining = UnderOrder.Count;
			while (remaining-- > 0)
			{
				UnderKey k = UnderOrder.Dequeue();
				if (UnderCache.ContainsKey(k))
				{
					UnderOrder.Enqueue(k);
				}
			}
		}
	}

	public static GlassBackdrop Under(GlassBackdrop wall, SKRectI screenRect)
	{
		if (wall == null || wall.Image == null || wall.Image.Handle == 0)
		{
			return wall!;
		}
		UnderKey key = new UnderKey(wall, screenRect);
		lock (UnderGate)
		{
			if (UnderCache.TryGetValue(key, out GlassBackdrop? cached))
			{
				return cached;
			}
		}
		using SKPixmap sKPixmap = wall.Image.PeekPixels();
		if (sKPixmap == null)
		{
			return wall;
		}
		float scale = wall.Scale;
		int num = Math.Clamp((int)((float)(screenRect.Left - wall.Origin.X) * scale), 0, wall.Image.Width - 1);
		int num2 = Math.Clamp((int)((float)(screenRect.Top - wall.Origin.Y) * scale), 0, wall.Image.Height - 1);
		int num3 = Math.Clamp((int)((float)(screenRect.Right - wall.Origin.X) * scale), num + 1, wall.Image.Width);
		int num4 = Math.Clamp((int)((float)(screenRect.Bottom - wall.Origin.Y) * scale), num2 + 1, wall.Image.Height);
		double num5 = 0.0;
		int num6 = 0;
		int num7 = Math.Max(1, (num3 - num) / 16);
		int num8 = Math.Max(1, (num4 - num2) / 16);
		for (int i = num2; i < num4; i += num8)
		{
			for (int j = num; j < num3; j += num7)
			{
				SKColor pixelColor = sKPixmap.GetPixelColor(j, i);
				num5 += (0.2126 * (double)(int)pixelColor.Red + 0.7152 * (double)(int)pixelColor.Green + 0.0722 * (double)(int)pixelColor.Blue) / 255.0;
				num6++;
			}
		}
		GlassBackdrop result = wall with
		{
			Luminance = ((num6 == 0) ? wall.Luminance : ((float)(num5 / (double)num6)))
		};
		lock (UnderGate)
		{
			if (UnderCache.TryGetValue(key, out GlassBackdrop? existing))
			{
				return existing;
			}
			while (UnderCache.Count >= MaxUnderCache && UnderOrder.Count > 0)
			{
				UnderKey oldest = UnderOrder.Dequeue();
				UnderCache.Remove(oldest);
			}
			UnderCache[key] = result;
			UnderOrder.Enqueue(key);
			return result;
		}
	}

	private static void Refresh(GlassBlurLook look)
	{
		IDesktopWallpaper desktopWallpaper = (IDesktopWallpaper)new DesktopWallpaperClass();
		try
		{
			List<Monitor> list = new List<Monitor>();
			for (uint num = 0u; num < desktopWallpaper.GetMonitorDevicePathCount(); num++)
			{
				string monitorDevicePathAt = desktopWallpaper.GetMonitorDevicePathAt(num);
				RECT monitorRECT;
				try
				{
					monitorRECT = desktopWallpaper.GetMonitorRECT(monitorDevicePathAt);
				}
				catch (COMException)
				{
					continue;
				}
				if (monitorRECT.Width > 0 && monitorRECT.Height > 0)
				{
					string text;
					try
					{
						text = desktopWallpaper.GetWallpaper(monitorDevicePathAt) ?? "";
					}
					catch (COMException)
					{
						text = "";
					}
					if (text.Length == 0 || !File.Exists(text))
					{
						text = TranscodedWallpaper();
					}
					list.Add(new Monitor(monitorDevicePathAt, monitorRECT, text));
				}
			}
			if (list.Count != 0)
			{
				Position position = desktopWallpaper.GetPosition();
				uint backgroundColor = desktopWallpaper.GetBackgroundColor();
				string text2 = string.Join("|", list.Select((Monitor m) => $"{m.Rect.Left},{m.Rect.Top},{m.Rect.Right},{m.Rect.Bottom}:{m.Path}:{Stamp(m.Path)}")) + $"|{position}|{backgroundColor}|{look.Sigma}";
				bool stillMissing;
				lock (LeaseGate)
				{
					if (_shutdown)
					{
						return;
					}
					stillMissing = (object?)_still == null;
				}
				if (!(text2 == _signature) || stillMissing)
				{
					GlassBackdrop? nextStill = Compose(list, position, backgroundColor, look);
					SKImage? toDispose = null;
					GlassBackdrop? reclaimed = null;
					bool shutDown;
					lock (LeaseGate)
					{
						shutDown = _shutdown;
						if (shutDown)
						{
							toDispose = TryReclaimLocked(nextStill, out reclaimed);
						}
						else
						{
							_signature = text2;
							GlassBackdrop? previousStill = _still;
							_still = nextStill;
							toDispose = TryReclaimLocked(previousStill, out reclaimed);
						}
					}
					if ((object?)reclaimed != null)
					{
						EvictUnderCache(reclaimed);
					}
					toDispose?.Dispose();
					if (!shutDown)
					{
						Log.Write($"Wallpaper glass: {list.Count} monitor(s), {position}");
					}
				}
			}
		}
		finally
		{
			Marshal.ReleaseComObject(desktopWallpaper);
		}
	}

	private static string TranscodedWallpaper()
	{
		string text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft\\Windows\\Themes\\TranscodedWallpaper");
		if (!File.Exists(text))
		{
			return "";
		}
		return text;
	}

	private static long Stamp(string path)
	{
		try
		{
			return (path.Length > 0) ? File.GetLastWriteTimeUtc(path).Ticks : 0;
		}
		catch (IOException)
		{
			return 0L;
		}
	}

	private static GlassBackdrop? Compose(IReadOnlyList<Monitor> monitors, Position position, uint background, GlassBlurLook look)
	{
		int num = monitors.Min((Monitor m) => m.Rect.Left);
		int num2 = monitors.Min((Monitor m) => m.Rect.Top);
		int num3 = monitors.Max((Monitor m) => m.Rect.Right) - num;
		int num4 = monitors.Max((Monitor m) => m.Rect.Bottom) - num2;
		using SKSurface sKSurface = SKSurface.Create(new SKImageInfo(num3, num4, SKColorType.Bgra8888, SKAlphaType.Premul));
		if (sKSurface == null)
		{
			return null;
		}
		SKCanvas canvas = sKSurface.Canvas;
		canvas.Clear(new SKColor((byte)(background & 0xFF), (byte)((background >> 8) & 0xFF), (byte)((background >> 16) & 0xFF)));
		using SKPaint paint = new SKPaint
		{
			IsAntialias = true
		};
		SKSamplingOptions sampling = new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear);
		Dictionary<string, SKImage?> images = new Dictionary<string, SKImage>(StringComparer.OrdinalIgnoreCase);
		try
		{
			if (position == Position.Span)
			{
				SKImage sKImage = Load(monitors[0].Path);
				if (sKImage != null)
				{
					canvas.DrawImage(sKImage, Placed(sKImage, SKRect.Create(0f, 0f, num3, num4), Position.Fill), sampling, paint);
				}
			}
			else
			{
				foreach (Monitor monitor in monitors)
				{
					SKImage sKImage2 = Load(monitor.Path);
					if (sKImage2 == null)
					{
						continue;
					}
					SKRect sKRect = SKRect.Create(monitor.Rect.Left - num, monitor.Rect.Top - num2, monitor.Rect.Width, monitor.Rect.Height);
					canvas.Save();
					canvas.ClipRect(sKRect);
					if (position == Position.Tile)
					{
						for (float num5 = sKRect.Top; num5 < sKRect.Bottom; num5 += (float)sKImage2.Height)
						{
							for (float num6 = sKRect.Left; num6 < sKRect.Right; num6 += (float)sKImage2.Width)
							{
								canvas.DrawImage(sKImage2, num6, num5, sampling, paint);
							}
						}
					}
					else
					{
						canvas.DrawImage(sKImage2, Placed(sKImage2, sKRect, position), sampling, paint);
					}
					canvas.Restore();
				}
			}
		}
		finally
		{
			foreach (SKImage value2 in images.Values)
			{
				value2?.Dispose();
			}
		}
		using (SKImage source = sKSurface.Snapshot())
		{
			return new GlassBackdrop(DesktopBackdrop.Duplication.Blur(source, look.Sigma, look.Scale), new SKPointI(num, num2), 0.5f, DesktopBackdrop.Duplication.ScaleOf(source, look.Scale));
		}
		SKImage? Load(string path)
		{
			if (images.TryGetValue(path, out SKImage value))
			{
				return value;
			}
			SKImage sKImage3 = null;
			try
			{
				if (path.Length > 0)
				{
					sKImage3 = SKImage.FromEncodedData(path);
				}
			}
			catch (Exception ex)
			{
				Log.Write("Wallpaper glass: " + Path.GetFileName(path) + ": " + ex.Message);
			}
			images[path] = sKImage3;
			return sKImage3;
		}
	}

	private static SKRect Placed(SKImage image, SKRect area, Position position)
	{
		float num = image.Width;
		float num2 = image.Height;
		switch (position)
		{
		case Position.Center:
			return SKRect.Create(area.MidX - num / 2f, area.MidY - num2 / 2f, num, num2);
		case Position.Stretch:
			return area;
		case Position.Fit:
		{
			float num4 = Math.Min(area.Width / num, area.Height / num2);
			return SKRect.Create(area.MidX - num * num4 / 2f, area.MidY - num2 * num4 / 2f, num * num4, num2 * num4);
		}
		default:
		{
			float num3 = Math.Max(area.Width / num, area.Height / num2);
			return SKRect.Create(area.MidX - num * num3 / 2f, area.MidY - num2 * num3 / 2f, num * num3, num2 * num3);
		}
		}
	}
}
