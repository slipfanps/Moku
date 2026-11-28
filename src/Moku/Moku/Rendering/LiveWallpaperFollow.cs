using System;
using System.Collections.Generic;
using System.Threading;
using Moku.Platform;

namespace Moku.Rendering;

internal static class LiveWallpaperFollow
{
	private const int FrameMs = 83;

	private const int WantedForMs = 1000;

	private const int FindEveryMs = 2000;

	private const int IdleMs = 500;

	private static readonly object Gate = new object();

	private static IReadOnlyDictionary<string, RECT> _regions = new Dictionary<string, RECT>();

	private static long _wantedAt = -4611686018427387904L;

	private static Thread? _thread;

	private static Dictionary<string, GlassBackdrop>? _pending;

	private static volatile bool _shutdown;

	public static Action? Changed { get; set; }

	public static void Want(IReadOnlyDictionary<string, RECT> regions)
	{
		lock (Gate)
		{
			_shutdown = false;
			_regions = regions;
			Interlocked.Exchange(ref _wantedAt, Environment.TickCount64);
			if (_thread == null)
			{
				_thread = new Thread(Run)
				{
					IsBackground = true,
					Name = "Live wallpaper glass",
					Priority = ThreadPriority.BelowNormal
				};
				_thread.Start();
			}
		}
	}

	public static Dictionary<string, GlassBackdrop>? TakeNew()
	{
		return Interlocked.Exchange(ref _pending, null);
	}

	private static void Run()
	{
		using LiveWallpaper liveWallpaper = new LiveWallpaper();
		IReadOnlyList<(nint, RECT)> readOnlyList = Array.Empty<(nint, RECT)>();
		long num = -4611686018427387904L;
		ulong lastHash = 0uL;
		try
		{
			while (true)
			{
				long tickCount = Environment.TickCount64;
				IReadOnlyDictionary<string, RECT> regions;
				lock (Gate)
				{
					if (_shutdown || tickCount - Interlocked.Read(in _wantedAt) > 1000)
					{
						_thread = null;
						break;
					}
					regions = _regions;
				}
				if (tickCount - num >= 2000)
				{
					readOnlyList = LiveWallpaper.Find();
					num = tickCount;
				}
				if (readOnlyList.Count == 0 || regions.Count == 0)
				{
					liveWallpaper.Release();
					lastHash = 0uL;
					Thread.Sleep(500);
					continue;
				}
				try
				{
					using WallpaperBackdrop.Lease? stillLease = WallpaperBackdrop.LeaseStill();
					Publish(liveWallpaper.TakeRegions(readOnlyList, stillLease?.Picture, regions, WallpaperBackdrop.BlurLook.Sigma, WallpaperBackdrop.BlurLook.Scale, ref lastHash));
				}
				catch (Exception ex)
				{
					Log.Write("Live wallpaper glass: " + ex.Message);
					num = -4611686018427387904L;
					Thread.Sleep(500);
				}
				int num2 = (int)(Environment.TickCount64 - tickCount);
				Thread.Sleep(Math.Max(10, 83 - num2));
			}
		}
		catch (Exception ex2)
		{
			Log.Write("Live wallpaper glass stopped: " + ex2.Message);
			lock (Gate)
			{
				_thread = null;
			}
		}
	}

	private static void Publish(Dictionary<string, GlassBackdrop>? pictures)
	{
		if (pictures == null || pictures.Count == 0)
		{
			return;
		}
		Dictionary<string, GlassBackdrop>? dictionary = null;
		bool shutDown;
		lock (Gate)
		{
			shutDown = _shutdown;
			if (!shutDown)
			{
				dictionary = Interlocked.Exchange(ref _pending, pictures);
			}
		}
		if (shutDown)
		{
			foreach (GlassBackdrop value in pictures.Values)
			{
				value.Image.Dispose();
			}
			return;
		}
		if (dictionary != null)
		{
			foreach (GlassBackdrop value in dictionary.Values)
			{
				value.Image.Dispose();
			}
		}
		Changed?.Invoke();
	}

	public static void Shutdown()
	{
		Changed = null;
		lock (Gate)
		{
			_shutdown = true;
			Interlocked.Exchange(ref _wantedAt, -4611686018427387904L);
		}
		Dictionary<string, GlassBackdrop>? pending = TakeNew();
		if (pending != null)
		{
			foreach (GlassBackdrop value in pending.Values)
			{
				value.Image.Dispose();
			}
		}
	}
}
