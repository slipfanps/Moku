using System;
using System.Collections.Generic;
using Moku.Core.Accessibility;

namespace Moku.Core.Media;

public readonly record struct AlbumTint(Rgb Text, Rgb Strong)
{
	public const double TextLightness = 0.72;

	public const double StrongLightness = 0.66;

	private const double MinSaturation = 0.12;

	public static AlbumTint? From(IReadOnlyList<Rgb> pixels)
	{
		double num = 0.0;
		double num2 = 0.0;
		double num3 = 0.0;
		double num4 = 0.0;
		foreach (Rgb pixel in pixels)
		{
			(double H, double S, double L) tuple = ToHsl((int)pixel.R, (int)pixel.G, (int)pixel.B);
			double item = tuple.S;
			double item2 = tuple.L;
			double num5 = item * item * (1.0 - Math.Abs(item2 - 0.55) * 1.6);
			if (!(num5 <= 0.0))
			{
				num += (double)(int)pixel.R * num5;
				num2 += (double)(int)pixel.G * num5;
				num3 += (double)(int)pixel.B * num5;
				num4 += num5;
			}
		}
		if (num4 <= 0.0)
		{
			return null;
		}
		var (h, num6, _) = ToHsl(num / num4, num2 / num4, num3 / num4);
		if (num6 < 0.12)
		{
			return null;
		}
		return new AlbumTint(FromHsl(h, Math.Min(1.0, num6 * 1.1), 0.72), FromHsl(h, Math.Min(1.0, num6 * 1.2), 0.66));
	}

	public static (double H, double S, double L) ToHsl(double r, double g, double b)
	{
		r /= 255.0;
		g /= 255.0;
		b /= 255.0;
		double num = Math.Max(r, Math.Max(g, b));
		double num2 = Math.Min(r, Math.Min(g, b));
		double num3 = (num + num2) / 2.0;
		if (num - num2 < 1E-09)
		{
			return (H: 0.0, S: 0.0, L: num3);
		}
		double num4 = num - num2;
		double item = ((num3 > 0.5) ? (num4 / (2.0 - num - num2)) : (num4 / (num + num2)));
		double num5 = ((num == r) ? ((g - b) / num4 + (double)((g < b) ? 6 : 0)) : ((num != g) ? ((r - g) / num4 + 4.0) : ((b - r) / num4 + 2.0)));
		return (H: num5 * 60.0, S: item, L: num3);
	}

	public static Rgb FromHsl(double h, double s, double l)
	{
		double num = (1.0 - Math.Abs(2.0 * l - 1.0)) * s;
		double num2 = (h % 360.0 + 360.0) % 360.0 / 60.0;
		double num3 = num * (1.0 - Math.Abs(num2 % 2.0 - 1.0));
		(double, double, double) tuple = ((num2 < 1.0) ? (num, num3, 0.0) : ((num2 < 2.0) ? (num3, num, 0.0) : ((num2 < 3.0) ? (0.0, num, num3) : ((num2 < 4.0) ? (0.0, num3, num) : ((!(num2 < 5.0)) ? (num, 0.0, num3) : (num3, 0.0, num))))));
		(double, double, double) tuple2 = tuple;
		double item = tuple2.Item1;
		double item2 = tuple2.Item2;
		double item3 = tuple2.Item3;
		double num4 = l - num / 2.0;
		return new Rgb(Byte(item + num4), Byte(item2 + num4), Byte(item3 + num4));
	}

	private static byte Byte(double v)
	{
		return (byte)Math.Clamp(Math.Round(v * 255.0), 0.0, 255.0);
	}
}
