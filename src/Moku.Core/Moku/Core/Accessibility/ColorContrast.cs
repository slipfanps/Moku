using System;

namespace Moku.Core.Accessibility;

public static class ColorContrast
{
	public static double Luminance(Rgb c)
	{
		return 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);
	}

	public static double Ratio(Rgb a, Rgb b)
	{
		double num = Luminance(a) + 0.05;
		double num2 = Luminance(b) + 0.05;
		if (!(num > num2))
		{
			return num2 / num;
		}
		return num / num2;
	}

	public static Rgb Mix(Rgb from, Rgb to, double t)
	{
		return new Rgb((byte)Math.Round((double)(int)from.R + (double)(to.R - from.R) * t), (byte)Math.Round((double)(int)from.G + (double)(to.G - from.G) * t), (byte)Math.Round((double)(int)from.B + (double)(to.B - from.B) * t));
	}

	private static double Linear(byte channel)
	{
		double num = (double)(int)channel / 255.0;
		if (!(num <= 0.04045))
		{
			return Math.Pow((num + 0.055) / 1.055, 2.4);
		}
		return num / 12.92;
	}
}
