using System;
using System.Collections.Generic;
using System.Linq;
using Moku.Core.Accessibility;

namespace Moku.Core.Media;

public readonly record struct ArtPalette(Rgb Background, Rgb Accent)
{
	public static readonly ArtPalette Default = new ArtPalette(new Rgb(22, 22, 26), new Rgb(245, 245, 247));

	private const int HueBins = 12;

	private const double MinVividSaturation = 0.25;

	private const double MaxBackgroundValue = 0.18;

	public static ArtPalette From(IReadOnlyList<Rgb> pixels)
	{
		if (pixels.Count == 0)
		{
			return Default;
		}
		double[] array = new double[12];
		double[] array2 = new double[12];
		double[] array3 = new double[12];
		double[] array4 = new double[12];
		double num = 0.0;
		double num2 = 0.0;
		double num3 = 0.0;
		foreach (Rgb pixel in pixels)
		{
			num += (double)(int)pixel.R;
			num2 += (double)(int)pixel.G;
			num3 += (double)(int)pixel.B;
			var (num4, num5, num6) = ToHsv(pixel);
			if (!(num5 < 0.25) && !(num6 < 0.2))
			{
				double num7 = num5 * num5 * num6;
				int num8 = (int)(num4 / 360.0 * 12.0) % 12;
				array[num8] += num7;
				array2[num8] += (double)(int)pixel.R * num7;
				array3[num8] += (double)(int)pixel.G * num7;
				array4[num8] += (double)(int)pixel.B * num7;
			}
		}
		int count = pixels.Count;
		Rgb rgb = new Rgb((byte)(num / (double)count), (byte)(num2 / (double)count), (byte)(num3 / (double)count));
		int num9 = Array.IndexOf(array, array.Max());
		bool num10 = array[num9] > (double)count * 0.02;
		Rgb rgb2 = (num10 ? new Rgb((byte)(array2[num9] / array[num9]), (byte)(array3[num9] / array[num9]), (byte)(array4[num9] / array[num9])) : new Rgb(232, 232, 236));
		Rgb c = (num10 ? Mix(rgb, rgb2, 0.35) : rgb);
		return new ArtPalette(Scale(c, 0.18 / Math.Max(Value(c), 0.18)), Brighten(rgb2, 0.72));
	}

	private static (double H, double S, double V) ToHsv(Rgb c)
	{
		double num = (double)(int)c.R / 255.0;
		double num2 = (double)(int)c.G / 255.0;
		double num3 = (double)(int)c.B / 255.0;
		double num4 = Math.Max(num, Math.Max(num2, num3));
		double num5 = Math.Min(num, Math.Min(num2, num3));
		double num6 = num4 - num5;
		double item = ((num4 <= 0.0) ? 0.0 : (num6 / num4));
		double num7 = 0.0;
		if (num6 > 0.0)
		{
			num7 = ((num4 == num) ? (60.0 * ((num2 - num3) / num6 % 6.0)) : ((num4 != num2) ? (60.0 * ((num - num2) / num6 + 4.0)) : (60.0 * ((num3 - num) / num6 + 2.0))));
		}
		if (num7 < 0.0)
		{
			num7 += 360.0;
		}
		return (H: num7, S: item, V: num4);
	}

	private static double Value(Rgb c)
	{
		return (double)(int)Math.Max(c.R, Math.Max(c.G, c.B)) / 255.0;
	}

	private static Rgb Scale(Rgb c, double k)
	{
		return new Rgb((byte)Math.Clamp((double)(int)c.R * k, 0.0, 255.0), (byte)Math.Clamp((double)(int)c.G * k, 0.0, 255.0), (byte)Math.Clamp((double)(int)c.B * k, 0.0, 255.0));
	}

	private static Rgb Mix(Rgb a, Rgb b, double t)
	{
		return new Rgb((byte)((double)(int)a.R + (double)(b.R - a.R) * t), (byte)((double)(int)a.G + (double)(b.G - a.G) * t), (byte)((double)(int)a.B + (double)(b.B - a.B) * t));
	}

	private static Rgb Brighten(Rgb c, double minValue)
	{
		double num = Value(c);
		if (num >= minValue)
		{
			return c;
		}
		if (num <= 0.0)
		{
			return new Rgb((byte)(minValue * 255.0), (byte)(minValue * 255.0), (byte)(minValue * 255.0));
		}
		return Mix(Scale(c, minValue / num), new Rgb(byte.MaxValue, byte.MaxValue, byte.MaxValue), 0.25);
	}
}
