using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Moku.Platform;
using SkiaSharp;

namespace Moku.Rendering;

internal sealed class LiveWallpaper : IDisposable
{
	private sealed class Frame(nint memory, nint bitmap, nint bits, int width, int height)
	{
		public nint Memory { get; } = memory;

		public nint Bitmap { get; } = bitmap;

		public nint Bits { get; } = bits;

		public int Width { get; } = width;

		public int Height { get; } = height;
	}

	private struct BITMAPINFOHEADER
	{
		public uint biSize;

		public int biWidth;

		public int biHeight;

		public ushort biPlanes;

		public ushort biBitCount;

		public uint biCompression;

		public uint biSizeImage;

		public int biXPelsPerMeter;

		public int biYPelsPerMeter;

		public uint biClrUsed;

		public uint biClrImportant;
	}

	private delegate bool EnumProc(nint hwnd, nint lParam);

	public const float Scale = 0.5f;

	private const uint PW_RENDERFULLCONTENT = 2u;

	private const int MinSide = 400;

	private const float BlackFrame = 0.01f;

	private readonly Dictionary<nint, Frame> _frames = new Dictionary<nint, Frame>();

	public static IReadOnlyList<(nint Hwnd, RECT Rect)> Find()
	{
		List<(nint, RECT)> found = new List<(nint, RECT)>();
		uint own = (uint)Environment.ProcessId;
		nint num = FindWindow("Progman", null);
		if (num != 0)
		{
			Collect(num, own, found);
		}
		EnumWindows(delegate(nint hwnd, nint _)
		{
			if (ClassOf(hwnd) == "WorkerW" && FindWindowEx(hwnd, 0, "SHELLDLL_DefView", null) == 0)
			{
				Collect(hwnd, own, found);
			}
			return true;
		}, 0);
		return found;
	}

	private static void Collect(nint parent, uint own, List<(nint, RECT)> found)
	{
		EnumChildWindows(parent, delegate(nint hwnd, nint _)
		{
			if (GetParent(hwnd) != parent || !IsWindowVisible(hwnd))
			{
				return true;
			}
			string text = ClassOf(hwnd);
			if ((text == "SHELLDLL_DefView" || text == "WorkerW") ? true : false)
			{
				return true;
			}
			GetWindowThreadProcessId(hwnd, out var processId);
			if (processId == own || !GetWindowRect(hwnd, out var rect))
			{
				return true;
			}
			if (rect.Width >= 400 && rect.Height >= 400)
			{
				found.Add((hwnd, rect));
			}
			return true;
		}, 0);
	}

	public GlassBackdrop? Take(IReadOnlyList<(nint Hwnd, RECT Rect)> windows, GlassBackdrop? still, float sigma, float shrink = 1f)
	{
		List<(Frame, RECT)> list = new List<(Frame, RECT)>();
		foreach (var window in windows)
		{
			nint item = window.Hwnd;
			RECT item2 = window.Rect;
			Frame frame = FrameFor(item, item2.Width, item2.Height);
			if (frame != null)
			{
				nint obj = SelectObject(frame.Memory, frame.Bitmap);
				bool num = PrintWindow(item, frame.Memory, 2u);
				SelectObject(frame.Memory, obj);
				if (num && DesktopBackdrop.Duplication.Luminance(frame.Bits, frame.Width * 4, frame.Width, frame.Height) > 0.01f)
				{
					list.Add((frame, item2));
				}
			}
		}
		if (list.Count != 0)
		{
			return Compose(list, still, sigma, 0.5f * Math.Clamp(shrink, 0.05f, 1f));
		}
		return null;
	}

	public Dictionary<string, GlassBackdrop>? TakeRegions(IReadOnlyList<(nint Hwnd, RECT Rect)> windows, GlassBackdrop? still, IReadOnlyDictionary<string, RECT> regions, float sigma, float shrink, ref ulong lastHash)
	{
		List<(Frame, RECT)> list = new List<(Frame, RECT)>();
		ulong num = 1469598103934665603uL;
		foreach (var window in windows)
		{
			nint item = window.Hwnd;
			RECT item2 = window.Rect;
			Frame frame = FrameFor(item, item2.Width, item2.Height);
			if (frame != null)
			{
				nint obj = SelectObject(frame.Memory, frame.Bitmap);
				bool num2 = PrintWindow(item, frame.Memory, 2u);
				SelectObject(frame.Memory, obj);
				if (num2)
				{
					num = (num ^ DesktopBackdrop.Duplication.Fingerprint(frame.Bits, frame.Width * 4, frame.Width, frame.Height)) * 1099511628211L;
					list.Add((frame, item2));
				}
			}
		}
		if (list.Count == 0 || num == lastHash)
		{
			return null;
		}
		lastHash = num;
		Dictionary<string, GlassBackdrop> dictionary = new Dictionary<string, GlassBackdrop>(regions.Count, StringComparer.Ordinal);
		foreach (KeyValuePair<string, RECT> region2 in regions)
		{
			region2.Deconstruct(out var key, out var value);
			string key2 = key;
			RECT region = value;
			GlassBackdrop glassBackdrop = ComposeRegion(list, still, region, sigma, shrink);
			if ((object)glassBackdrop != null)
			{
				dictionary[key2] = glassBackdrop;
			}
		}
		return dictionary;
	}

	private static GlassBackdrop? ComposeRegion(List<(Frame Frame, RECT Rect)> read, GlassBackdrop? still, RECT region, float sigma, float shrink)
	{
		if (region.Width < 2 || region.Height < 2)
		{
			return null;
		}
		using SKSurface sKSurface = SKSurface.Create(new SKImageInfo(region.Width, region.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
		if (sKSurface == null)
		{
			return null;
		}
		SKCanvas canvas = sKSurface.Canvas;
		canvas.Clear(SKColors.Black);
		SKSamplingOptions sampling = new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None);
		if ((object)still != null)
		{
			canvas.DrawImage(still.Image, SKRect.Create(still.Origin.X - region.Left, still.Origin.Y - region.Top, (float)still.Image.Width / still.Scale, (float)still.Image.Height / still.Scale), sampling);
		}
		foreach (var (frame, rECT) in read)
		{
			using SKImage image = SKImage.FromPixels(new SKImageInfo(frame.Width, frame.Height, SKColorType.Bgra8888, SKAlphaType.Opaque), frame.Bits, frame.Width * 4);
			canvas.DrawImage(image, rECT.Left - region.Left, rECT.Top - region.Top);
		}
		using SKImage source = sKSurface.Snapshot();
		float luminance;
		using (SKPixmap sKPixmap = sKSurface.PeekPixels())
		{
			luminance = ((sKPixmap == null) ? 0.5f : DesktopBackdrop.Duplication.Luminance(sKPixmap.GetPixels(), sKPixmap.RowBytes, sKPixmap.Width, sKPixmap.Height));
		}
		return new GlassBackdrop(DesktopBackdrop.Duplication.Blur(source, sigma, Math.Clamp(shrink, 0.05f, 1f)), new SKPointI(region.Left, region.Top), luminance, DesktopBackdrop.Duplication.ScaleOf(source, Math.Clamp(shrink, 0.05f, 1f)));
	}

	public static string Signature(IReadOnlyList<(nint Hwnd, RECT Rect)> windows)
	{
		return string.Join(";", windows.Select(((nint Hwnd, RECT Rect) w) => $"{w.Hwnd}:{w.Rect.Left},{w.Rect.Top},{w.Rect.Right},{w.Rect.Bottom}:{TitleOf(w.Hwnd)}"));
	}

	private static string TitleOf(nint hwnd)
	{
		char[] array = new char[256];
		int windowText = GetWindowText(hwnd, array, array.Length);
		if (windowText <= 0)
		{
			return "";
		}
		return new string(array, 0, windowText);
	}

	private static GlassBackdrop? Compose(List<(Frame Frame, RECT Rect)> read, GlassBackdrop? still, float sigma, float scale)
	{
		int num = read.Min<(Frame, RECT)>(((Frame Frame, RECT Rect) r) => r.Rect.Left);
		int num2 = read.Min<(Frame, RECT)>(((Frame Frame, RECT Rect) r) => r.Rect.Top);
		int num3 = read.Max<(Frame, RECT)>(((Frame Frame, RECT Rect) r) => r.Rect.Right);
		int num4 = read.Max<(Frame, RECT)>(((Frame Frame, RECT Rect) r) => r.Rect.Bottom);
		if ((object)still != null)
		{
			num = Math.Min(num, still.Origin.X);
			num2 = Math.Min(num2, still.Origin.Y);
			num3 = Math.Max(num3, still.Origin.X + (int)((float)still.Image.Width / still.Scale));
			num4 = Math.Max(num4, still.Origin.Y + (int)((float)still.Image.Height / still.Scale));
		}
		SKImageInfo info = new SKImageInfo(Math.Max(1, (int)((float)(num3 - num) * scale)), Math.Max(1, (int)((float)(num4 - num2) * scale)), SKColorType.Bgra8888, SKAlphaType.Premul);
		using SKSurface sKSurface = SKSurface.Create(info);
		if (sKSurface == null)
		{
			return null;
		}
		SKCanvas canvas = sKSurface.Canvas;
		canvas.Clear(SKColors.Black);
		SKSamplingOptions sampling = new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None);
		if ((object)still != null)
		{
			canvas.DrawImage(still.Image, SKRect.Create((float)(still.Origin.X - num) * scale, (float)(still.Origin.Y - num2) * scale, (float)still.Image.Width / still.Scale * scale, (float)still.Image.Height / still.Scale * scale), sampling);
		}
		foreach (var (frame, rECT) in read)
		{
			using SKImage image = SKImage.FromPixels(new SKImageInfo(frame.Width, frame.Height, SKColorType.Bgra8888, SKAlphaType.Opaque), frame.Bits, frame.Width * 4);
			canvas.DrawImage(image, SKRect.Create((float)(rECT.Left - num) * scale, (float)(rECT.Top - num2) * scale, (float)rECT.Width * scale, (float)rECT.Height * scale), sampling);
		}
		using SKImage image2 = sKSurface.Snapshot();
		using SKSurface sKSurface2 = SKSurface.Create(info);
		if (sKSurface2 == null)
		{
			return null;
		}
		using (SKImageFilter filter = SKImageFilter.CreateBlur(sigma * scale, sigma * scale, SKShaderTileMode.Clamp))
		using (SKPaint paint = new SKPaint
		{
			ImageFilter = filter
		})
		{
			sKSurface2.Canvas.DrawImage(image2, 0f, 0f, paint);
		}
		using SKImage snap = sKSurface2.Snapshot();
		return new GlassBackdrop(snap.ToRasterImage(ensurePixelData: true), new SKPointI(num, num2), 0.5f, scale);
	}

	private Frame? FrameFor(nint hwnd, int width, int height)
	{
		if (_frames.TryGetValue(hwnd, out Frame value) && value.Width == width && value.Height == height)
		{
			return value;
		}
		Free(hwnd);
		nint dC = GetDC(0);
		try
		{
			nint num = CreateCompatibleDC(dC);
			BITMAPINFOHEADER bITMAPINFOHEADER = default(BITMAPINFOHEADER);
			bITMAPINFOHEADER.biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>();
			bITMAPINFOHEADER.biWidth = width;
			bITMAPINFOHEADER.biHeight = -height;
			bITMAPINFOHEADER.biPlanes = 1;
			bITMAPINFOHEADER.biBitCount = 32;
			BITMAPINFOHEADER info = bITMAPINFOHEADER;
			nint bits;
			nint num2 = CreateDIBSection(num, ref info, 0u, out bits, 0, 0u);
			if (num2 == 0 || bits == 0)
			{
				DeleteDC(num);
				return null;
			}
			return _frames[hwnd] = new Frame(num, num2, bits, width, height);
		}
		finally
		{
			ReleaseDC(0, dC);
		}
	}

	private void Free(nint hwnd)
	{
		if (_frames.Remove(hwnd, out Frame value))
		{
			DeleteObject(value.Bitmap);
			DeleteDC(value.Memory);
		}
	}

	public void Release()
	{
		foreach (nint item in _frames.Keys.ToList())
		{
			Free(item);
		}
	}

	public void Dispose()
	{
		Release();
	}

	private static string ClassOf(nint hwnd)
	{
		char[] array = new char[64];
		int className = GetClassName(hwnd, array, array.Length);
		if (className <= 0)
		{
			return "";
		}
		return new string(array, 0, className);
	}

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern nint FindWindow(string className, string? title);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern nint FindWindowEx(nint parent, nint after, string className, string? title);

	[DllImport("user32.dll")]
	private static extern bool EnumWindows(EnumProc proc, nint lParam);

	[DllImport("user32.dll")]
	private static extern bool EnumChildWindows(nint parent, EnumProc proc, nint lParam);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetClassName(nint hwnd, char[] name, int count);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetWindowText(nint hwnd, char[] text, int count);

	[DllImport("user32.dll")]
	private static extern nint GetParent(nint hwnd);

	[DllImport("user32.dll")]
	private static extern bool IsWindowVisible(nint hwnd);

	[DllImport("user32.dll")]
	private static extern bool GetWindowRect(nint hwnd, out RECT rect);

	[DllImport("user32.dll")]
	private static extern uint GetWindowThreadProcessId(nint hwnd, out uint processId);

	[DllImport("user32.dll")]
	private static extern bool PrintWindow(nint hwnd, nint dc, uint flags);

	[DllImport("user32.dll")]
	private static extern nint GetDC(nint hwnd);

	[DllImport("user32.dll")]
	private static extern int ReleaseDC(nint hwnd, nint dc);

	[DllImport("gdi32.dll")]
	private static extern nint CreateCompatibleDC(nint dc);

	[DllImport("gdi32.dll")]
	private static extern bool DeleteDC(nint dc);

	[DllImport("gdi32.dll")]
	private static extern nint SelectObject(nint dc, nint obj);

	[DllImport("gdi32.dll")]
	private static extern bool DeleteObject(nint obj);

	[DllImport("gdi32.dll")]
	private static extern nint CreateDIBSection(nint dc, ref BITMAPINFOHEADER info, uint usage, out nint bits, nint section, uint offset);
}
