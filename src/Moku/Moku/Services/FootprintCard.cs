using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using Moku.Localization;
using Moku.Scene;
using SkiaSharp;

namespace Moku.Services;

internal static class FootprintCard
{
	private const float Width = 360f;

	private const float Height = 196f;

	private const float Scale = 2f;

	private static readonly SKColor Background = new SKColor(11, 11, 12);

	private static readonly SKColor Surface = new SKColor(24, 24, 27);

	private static readonly SKColor Edge = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 26);

	private static readonly SKColor Primary = new SKColor(245, 245, 247);

	private static readonly SKColor Muted = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 153);

	public static byte[] Render(string version, FootprintSample sample)
	{
		using SKSurface sKSurface = SKSurface.Create(new SKImageInfo(720, 392, SKColorType.Bgra8888, SKAlphaType.Premul));
		SKCanvas canvas = sKSurface.Canvas;
		canvas.Clear(Background);
		canvas.Scale(2f);
		using SKPaint sKPaint = new SKPaint
		{
			IsAntialias = true
		};
		using SKPaint paint = new SKPaint
		{
			IsAntialias = true,
			Style = SKPaintStyle.Stroke,
			StrokeWidth = 1f,
			Color = Edge
		};
		using SKRoundRect rect = new SKRoundRect(new SKRect(12f, 12f, 348f, 184f), 20f);
		sKPaint.Color = Surface;
		canvas.DrawRoundRect(rect, sKPaint);
		canvas.DrawRoundRect(rect, paint);
		SKImage sKImage = Logo();
		if (sKImage != null)
		{
			using (sKImage)
			{
				canvas.DrawImage(sKImage, SKRect.Create(32f, 32f, 40f, 40f), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
			}
		}
		SKTypeface typeface = Face(SKFontStyleWeight.SemiBold);
		SKTypeface typeface2 = Face(SKFontStyleWeight.Normal);
		using SKFont font = new SKFont(typeface, 19f)
		{
			Subpixel = true
		};
		using SKFont font3 = new SKFont(typeface, 30f)
		{
			Subpixel = true
		};
		using SKFont font2 = new SKFont(typeface2, 12.5f)
		{
			Subpixel = true
		};
		using FallbackText fallbackText = new FallbackText();
		sKPaint.Color = Primary;
		fallbackText.Draw(canvas, "Moku " + version, 84f, 50f, SKTextAlign.Left, font, sKPaint);
		sKPaint.Color = Muted;
		fallbackText.Draw(canvas, Loc.T("Right now, on this PC"), 84f, 68f, SKTextAlign.Left, font2, sKPaint);
		sKPaint.Color = Primary;
		fallbackText.Draw(canvas, Number(sample.MegaBytes) + " MB", 32f, 128f, SKTextAlign.Left, font3, sKPaint);
		fallbackText.Draw(canvas, Number(sample.CpuPercent) + "%", 196f, 128f, SKTextAlign.Left, font3, sKPaint);
		sKPaint.Color = Muted;
		fallbackText.Draw(canvas, Loc.T("Memory"), 32f, 148f, SKTextAlign.Left, font2, sKPaint);
		fallbackText.Draw(canvas, Loc.T("CPU"), 196f, 148f, SKTextAlign.Left, font2, sKPaint);
		fallbackText.Draw(canvas, "moku.com/footprint", 32f, 172f, SKTextAlign.Left, font2, sKPaint);
		using SKImage sKImage3 = sKSurface.Snapshot();
		using SKData sKData = sKImage3.Encode(SKEncodedImageFormat.Png, 100);
		return sKData.ToArray();
	}

	public static bool Copy(byte[] png)
	{
		try
		{
			BitmapFrame image = BitmapFrame.Create(new MemoryStream(png), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
			DataObject dataObject = new DataObject();
			dataObject.SetData("PNG", new MemoryStream(png));
			dataObject.SetImage(image);
			Clipboard.SetDataObject(dataObject, copy: true);
			return true;
		}
		catch (Exception ex)
		{
			Log.Write("Footprint card not copied: " + ex.Message);
			return false;
		}
	}

	public static string Number(double value)
	{
		return value.ToString("0.0", CultureInfo.CurrentCulture);
	}

	private static SKImage? Logo()
	{
		try
		{
			using Stream stream = typeof(FootprintCard).Assembly.GetManifestResourceStream("Moku.Assets.logo-128.png");
			if (stream == null)
			{
				return null;
			}
			using SKData data = SKData.Create(stream);
			return SKImage.FromEncodedData(data);
		}
		catch (Exception ex)
		{
			Log.Write("Footprint logo: " + ex.Message);
			return null;
		}
	}

	private static SKTypeface Face(SKFontStyleWeight weight)
	{
		SKTypeface sKTypeface = BrandFonts.ForUi(weight);
		if (sKTypeface != null)
		{
			return sKTypeface;
		}
		if (Loc.SampleCodepoint != 65)
		{
			SKTypeface sKTypeface2 = SKFontManager.Default.MatchCharacter("Segoe UI", weight, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright, null, Loc.SampleCodepoint);
			if (sKTypeface2 != null)
			{
				return sKTypeface2;
			}
		}
		return SKTypeface.FromFamilyName("Segoe UI", weight, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright) ?? SKTypeface.Default;
	}
}
