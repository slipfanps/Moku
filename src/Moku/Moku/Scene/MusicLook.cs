using System;
using Moku.Core.Accessibility;
using Moku.Core.Media;
using SkiaSharp;

namespace Moku.Scene;

internal sealed class MusicLook : IDisposable
{
	public const int StripColumns = 6;

	public const int StripRows = 60;

	public const float GlowSpan = 260f;

	public const float GlowFor = 74f;

	private const float AmbientWidth = 245f;

	private const float AmbientHeight = 95f;

	private const float GlowPixels = 130f;

	public SKImage? Ambient { get; private init; }

	public SKImage? Glow { get; private init; }

	public AlbumTint? Tint { get; private init; }

	public static SKImage? Copy(SKImage art)
	{
		try
		{
			using SKSurface sKSurface = SKSurface.Create(new SKImageInfo(160, 160, SKColorType.Rgba8888, SKAlphaType.Premul));
			sKSurface.Canvas.DrawImage(art, new SKRect(0f, 0f, 160f, 160f), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
			return sKSurface.Snapshot();
		}
		catch (Exception ex)
		{
			Log.Write("Music card look: " + ex.Message);
			return null;
		}
	}

	public static MusicLook Build(SKImage art)
	{
		SKImage sKImage = null;
		try
		{
			sKImage = BakeAmbient(art);
			return new MusicLook
			{
				Ambient = sKImage,
				Glow = BakeGlow(art),
				Tint = TintOf(art)
			};
		}
		catch (Exception ex)
		{
			Log.Write("Music card look: " + ex.Message);
			sKImage?.Dispose();
			return new MusicLook();
		}
	}

	private static SKImage BakeAmbient(SKImage art)
	{
		using SKBitmap bitmap = new SKBitmap(6, 60, SKColorType.Rgba8888, SKAlphaType.Premul);
		using (SKCanvas sKCanvas = new SKCanvas(bitmap))
		{
			SKRect source = new SKRect((float)art.Width * 0.125f, 0f, (float)art.Width * 0.875f, art.Height);
			sKCanvas.DrawImage(art, source, new SKRect(0f, 0f, 6f, 60f), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
		}
		using SKImage image = SKImage.FromBitmap(bitmap);
		using SKSurface sKSurface = SKSurface.Create(new SKImageInfo(245, 95, SKColorType.Rgba8888, SKAlphaType.Premul));
		using SKColorFilter colorFilter = SKColorFilter.CreateColorMatrix(Saturate(1.7f, 1.05f));
		using SKImageFilter imageFilter = SKImageFilter.CreateBlur(1.5f, 1.5f, SKShaderTileMode.Clamp);
		using SKPaint paint = new SKPaint
		{
			IsAntialias = true,
			ColorFilter = colorFilter,
			ImageFilter = imageFilter
		};
		sKSurface.Canvas.DrawImage(image, new SKRect(0f, 0f, 245f, 95f), new SKSamplingOptions(SKFilterMode.Linear), paint);
		return sKSurface.Snapshot();
	}

	private static SKImage BakeGlow(SKImage art)
	{
		using SKSurface sKSurface = SKSurface.Create(new SKImageInfo(130, 130, SKColorType.Rgba8888, SKAlphaType.Premul));
		SKCanvas canvas = sKSurface.Canvas;
		canvas.Clear(SKColors.Transparent);
		using SKColorFilter colorFilter = SKColorFilter.CreateColorMatrix(Saturate(1.6f, 1f));
		using SKImageFilter imageFilter = SKImageFilter.CreateBlur(11f, 11f, SKShaderTileMode.Decal);
		using SKPaint paint = new SKPaint
		{
			IsAntialias = true,
			ColorFilter = colorFilter,
			ImageFilter = imageFilter
		};
		float num = 21.5f;
		canvas.Translate(65f, 65f);
		canvas.RotateDegrees(92f);
		canvas.Scale(1.35f, 1.45f);
		canvas.DrawImage(art, new SKRect(0f - num, 0f - num, num, num), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear), paint);
		return sKSurface.Snapshot();
	}

	private static AlbumTint? TintOf(SKImage art)
	{
		using SKBitmap sKBitmap = new SKBitmap(24, 24, SKColorType.Rgba8888, SKAlphaType.Premul);
		using (SKCanvas sKCanvas = new SKCanvas(sKBitmap))
		{
			sKCanvas.DrawImage(art, new SKRect(0f, 0f, 24f, 24f), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
		}
		Rgb[] array = new Rgb[576];
		for (int i = 0; i < 24; i++)
		{
			for (int j = 0; j < 24; j++)
			{
				SKColor pixel = sKBitmap.GetPixel(j, i);
				array[i * 24 + j] = new Rgb(pixel.Red, pixel.Green, pixel.Blue);
			}
		}
		return AlbumTint.From(array);
	}

	private static float[] Saturate(float s, float brightness)
	{
		return new float[20]
		{
			(0.2126f + 0.7874f * s) * brightness,
			(0.7152f - 0.7152f * s) * brightness,
			(0.0722f - 0.0722f * s) * brightness,
			0f,
			0f,
			(0.2126f - 0.2126f * s) * brightness,
			(0.7152f + 0.2848f * s) * brightness,
			(0.0722f - 0.0722f * s) * brightness,
			0f,
			0f,
			(0.2126f - 0.2126f * s) * brightness,
			(0.7152f - 0.7152f * s) * brightness,
			(0.0722f + 0.9278f * s) * brightness,
			0f,
			0f,
			0f,
			0f,
			0f,
			1f,
			0f
		};
	}

	public void Dispose()
	{
		Ambient?.Dispose();
		Glow?.Dispose();
	}
}
