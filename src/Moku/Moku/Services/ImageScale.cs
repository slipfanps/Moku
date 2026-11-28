using System;
using SkiaSharp;

namespace Moku.Services;

internal static class ImageScale
{
	public const long MostPixels = 40000000L;

	private static readonly SKSamplingOptions Smooth = new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear);

	public static SKSizeI Fit(int width, int height, int longSide)
	{
		float num = Math.Min(1f, (float)longSide / (float)Math.Max(1, Math.Max(width, height)));
		return new SKSizeI(Math.Max(1, (int)MathF.Round((float)width * num)), Math.Max(1, (int)MathF.Round((float)height * num)));
	}

	public static SKSizeI Cover(int imageWidth, int imageHeight, int width, int height)
	{
		float num = Math.Min(1f, Math.Max((float)width / (float)Math.Max(1, imageWidth), (float)height / (float)Math.Max(1, imageHeight)));
		return new SKSizeI(Math.Max(1, (int)MathF.Ceiling((float)imageWidth * num)), Math.Max(1, (int)MathF.Ceiling((float)imageHeight * num)));
	}

	public static SKBitmap? Decode(SKCodec codec, int longSide)
	{
		SKImageInfo info = codec.Info;
		if (info.Width <= 0 || info.Height <= 0)
		{
			return null;
		}
		SKSizeI size = Fit(info.Width, info.Height, longSide);
		SKSizeI scaledDimensions = codec.GetScaledDimensions((float)size.Width / (float)info.Width);
		if ((long)scaledDimensions.Width * (long)scaledDimensions.Height > 40000000)
		{
			return null;
		}
		SKImageInfo info2 = new SKImageInfo(scaledDimensions.Width, scaledDimensions.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
		SKBitmap sKBitmap = new SKBitmap(info2);
		SKCodecResult pixels = codec.GetPixels(info2, sKBitmap.GetPixels());
		if ((uint)pixels > 1u)
		{
			sKBitmap.Dispose();
			if ((long)info.Width * (long)info.Height > 40000000)
			{
				return null;
			}
			sKBitmap = SKBitmap.Decode(codec);
			if (sKBitmap == null)
			{
				return null;
			}
		}
		return Shrink(sKBitmap, size);
	}

	public static SKBitmap Shrink(SKBitmap bitmap, SKSizeI size)
	{
		if (bitmap.Width <= size.Width && bitmap.Height <= size.Height)
		{
			return bitmap;
		}
		SKBitmap sKBitmap = bitmap.Resize(new SKImageInfo(size.Width, size.Height, SKColorType.Bgra8888, SKAlphaType.Premul), Smooth);
		if (sKBitmap == null)
		{
			return bitmap;
		}
		bitmap.Dispose();
		return sKBitmap;
	}
}
