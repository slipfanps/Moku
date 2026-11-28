using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Moku.Core.Integrations;
using Moku.Platform;
using Moku.Rendering;
using SkiaSharp;

namespace Moku.Configuration;

internal sealed class GlassSurface
{
	private sealed record Picture(byte[] Pixels, int Width, int Height, PixelRect Read, float Scale, int Generation);

	private const double FramesPerSecond = 12.0;

	private const double IdleFramesPerSecond = 3.0;

	private const float Blur = 16f;

	private const float Scale = 0.25f;

	private const float ClearBlur = 3.5f;

	private const float ClearScale = 0.5f;

	private static readonly ConditionalWeakTable<Window, GlassSurface> Attached = new ConditionalWeakTable<Window, GlassSurface>();

	private readonly Window _window;

	private readonly Border _surface;

	private readonly double _inset;

	private readonly Color _tint;

	private readonly WindowGlass _glass;

	private readonly bool _clear;

	private WriteableBitmap? _bitmap;

	private ImageBrush? _brush;

	private SolidColorBrush? _plain;

	private PixelRect _picture;

	private float _pictureScale = 1f;

	private nint _hwnd;

	private int _pending;

	private Picture? _next;

	private byte[]? _spare;

	private volatile int _generation;

	private bool _failed;

	private GlassSurface(Window window, Border surface, double inset, Color tint, bool clear)
	{
		_window = window;
		_surface = surface;
		_inset = inset;
		_tint = tint;
		_clear = clear;
		_glass = new WindowGlass(0, 3.0, clear ? 3.5f : 16f, wholeScreens: true, clear ? 0.5f : 0.25f);
	}

	public static void Attach(Window window, Border surface, double insetDip, Color tint, bool glass, bool clear = false)
	{
		if (!glass)
		{
			return;
		}
		try
		{
			GlassSurface glassSurface = new GlassSurface(window, surface, insetDip, tint, clear);
			Attached.AddOrUpdate(window, glassSurface);
			window.SourceInitialized += delegate
			{
				glassSurface._hwnd = new WindowInteropHelper(window).Handle;
			};
			window.IsVisibleChanged += delegate
			{
				glassSurface.Sync();
			};
			window.LocationChanged += delegate
			{
				glassSurface.Slide();
			};
			window.SizeChanged += delegate
			{
				glassSurface.Slide();
			};
			window.Closed += delegate
			{
				glassSurface._failed = true;
				glassSurface._glass.Dispose();
			};
		}
		catch (Exception ex)
		{
			Log.Write("Window glass could not start, the card keeps the plain tint: " + ex.Message);
		}
	}

	private void Sync()
	{
		if (_failed)
		{
			return;
		}
		try
		{
			if (_hwnd == 0)
			{
				_hwnd = new WindowInteropHelper(_window).Handle;
			}
			if (_hwnd != 0)
			{
				if (!_window.IsVisible)
				{
					_generation++;
					_picture = default(PixelRect);
					Slide();
				}
				_glass.Sync(_hwnd, _window.IsVisible, 12.0, OnFrame);
			}
		}
		catch (Exception ex)
		{
			Fail(ex);
		}
	}

	private void Fail(Exception ex)
	{
		_failed = true;
		Log.Write("Window glass failed, the card keeps the plain tint: " + ex.Message);
		try
		{
			_glass.Dispose();
			if (_plain == null)
			{
				_plain = Frozen(new SolidColorBrush(_tint));
			}
			_surface.Background = _plain;
		}
		catch (Exception ex2)
		{
			Log.Write("Window glass: " + ex2.Message);
		}
	}

	private unsafe void OnFrame()
	{
		if (_failed)
		{
			return;
		}
		GlassBackdrop latest = _glass.Latest;
		if ((object)latest == null)
		{
			return;
		}
		SKImage image = latest.Image;
		SKImageInfo info = new SKImageInfo(image.Width, image.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
		byte[] array = Interlocked.Exchange(ref _spare, null);
		byte[] array2 = ((array != null && array.Length == info.BytesSize) ? array : new byte[info.BytesSize]);
		fixed (byte* pixels = array2)
		{
			using SKSurface sKSurface = SKSurface.Create(info, (nint)pixels, info.RowBytes);
			if (sKSurface == null)
			{
				return;
			}
			sKSurface.Canvas.DrawImage(image, 0f, 0f);
			float num = LuminanceBehind(image, latest);
			float num2 = (_clear ? Math.Clamp(0.36f + 0.34f * num, 0.36f, 0.7f) : Math.Clamp(0.58f + 0.32f * num, 0.58f, 0.9f));
			sKSurface.Canvas.DrawColor(new SKColor(_tint.R, _tint.G, _tint.B, (byte)(255f * num2)), SKBlendMode.SrcOver);
			sKSurface.Canvas.Flush();
		}
		float scale = latest.Scale;
		PixelRect read = new PixelRect(latest.Origin.X, latest.Origin.Y, (int)Math.Round((float)image.Width / scale), (int)Math.Round((float)image.Height / scale));
		Picture picture = Interlocked.Exchange(ref _next, new Picture(array2, info.Width, info.Height, read, scale, _generation));
		if ((object)picture != null)
		{
			Interlocked.CompareExchange(ref _spare, picture.Pixels, null);
		}
		if (Interlocked.Exchange(ref _pending, 1) == 1)
		{
			return;
		}
		_window.Dispatcher.BeginInvoke(DispatcherPriority.Render, (Action)delegate
		{
			Interlocked.Exchange(ref _pending, 0);
			Picture picture2 = Interlocked.Exchange(ref _next, null);
			if ((object)picture2 != null)
			{
				if (picture2.Generation == _generation)
				{
					Show(picture2.Pixels, picture2.Width, picture2.Height, picture2.Read, picture2.Scale);
				}
				Interlocked.CompareExchange(ref _spare, picture2.Pixels, null);
			}
		});
	}

	private float LuminanceBehind(SKImage image, GlassBackdrop backdrop)
	{
		if (_hwnd == 0 || !Win32.GetWindowRect(_hwnd, out var lpRect))
		{
			return backdrop.Luminance;
		}
		float scale = backdrop.Scale;
		int num = Math.Clamp((int)((float)(lpRect.Left - backdrop.Origin.X) * scale), 0, image.Width - 1);
		int num2 = Math.Clamp((int)((float)(lpRect.Top - backdrop.Origin.Y) * scale), 0, image.Height - 1);
		int num3 = Math.Clamp((int)((float)(lpRect.Right - backdrop.Origin.X) * scale), num + 1, image.Width);
		int num4 = Math.Clamp((int)((float)(lpRect.Bottom - backdrop.Origin.Y) * scale), num2 + 1, image.Height);
		using SKPixmap sKPixmap = image.PeekPixels();
		if (sKPixmap == null)
		{
			return backdrop.Luminance;
		}
		double num5 = 0.0;
		int num6 = 0;
		int num7 = Math.Max(1, (num3 - num) / 24);
		int num8 = Math.Max(1, (num4 - num2) / 16);
		for (int i = num2; i < num4; i += num8)
		{
			for (int j = num; j < num3; j += num7)
			{
				SKColor pixelColor = sKPixmap.GetPixelColor(j, i);
				num5 += (0.0722 * (double)(int)pixelColor.Blue + 0.7152 * (double)(int)pixelColor.Green + 0.2126 * (double)(int)pixelColor.Red) / 255.0;
				num6++;
			}
		}
		return (num6 == 0) ? backdrop.Luminance : ((float)(num5 / (double)num6));
	}

	private void Show(byte[] pixels, int width, int height, PixelRect read, float scale)
	{
		if (_window.IsVisible)
		{
			if (_bitmap == null || _bitmap.PixelWidth != width || _bitmap.PixelHeight != height)
			{
				_bitmap = new WriteableBitmap(width, height, 96.0, 96.0, PixelFormats.Pbgra32, null);
				_brush = new ImageBrush(_bitmap)
				{
					Stretch = Stretch.Fill,
					ViewboxUnits = BrushMappingMode.Absolute
				};
				RenderOptions.SetBitmapScalingMode(_brush, BitmapScalingMode.LowQuality);
			}
			_bitmap.WritePixels(new Int32Rect(0, 0, width, height), pixels, width * 4, 0);
			_picture = read;
			_pictureScale = scale;
			Slide();
			if (WindowGlass.Frozen)
			{
				_glass.Sync(_hwnd, on: false, 12.0, OnFrame);
			}
		}
	}

	private void Slide()
	{
		if (_failed || _hwnd == 0 || !Win32.GetWindowRect(_hwnd, out var lpRect))
		{
			return;
		}
		int num = (int)Math.Round(_inset * (double)Win32.GetDpiForWindow(_hwnd) / 96.0);
		PixelRect card = new PixelRect(lpRect.Left + num, lpRect.Top + num, lpRect.Right - lpRect.Left - num * 2, lpRect.Bottom - lpRect.Top - num * 2);
		if (card.Width <= 0 || card.Height <= 0)
		{
			return;
		}
		if (_brush == null || GlassGeometry.Covered(card, _picture) < 0.5)
		{
			if (_plain == null)
			{
				_plain = Frozen(new SolidColorBrush(_tint));
			}
			if (_surface.Background != _plain)
			{
				_surface.Background = _plain;
			}
		}
		else
		{
			PixelRect pixelRect = GlassGeometry.SourceFor(card, _picture);
			float pictureScale = _pictureScale;
			_brush.Viewbox = new Rect((float)pixelRect.Left * pictureScale, (float)pixelRect.Top * pictureScale, (float)pixelRect.Width * pictureScale, (float)pixelRect.Height * pictureScale);
			if (_surface.Background != _brush)
			{
				_surface.Background = _brush;
			}
		}
	}

	private static SolidColorBrush Frozen(SolidColorBrush brush)
	{
		brush.Freeze();
		return brush;
	}
}
