using System;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Moku.Core.Widgets;

public static class ColourWheel
{
	public readonly record struct Hsv(double Hue, double Saturation, double Value);

	public static string Hex(Hsv colour)
	{
		(byte R, byte G, byte B) tuple = Rgb(colour);
		byte item = tuple.R;
		byte item2 = tuple.G;
		byte item3 = tuple.B;
		IFormatProvider invariantCulture = CultureInfo.InvariantCulture;
		DefaultInterpolatedStringHandler handler = new DefaultInterpolatedStringHandler(1, 3, invariantCulture);
		handler.AppendLiteral("#");
		handler.AppendFormatted(item, "X2");
		handler.AppendFormatted(item2, "X2");
		handler.AppendFormatted(item3, "X2");
		return string.Create(invariantCulture, ref handler);
	}

	public static (byte R, byte G, byte B) Rgb(Hsv colour)
	{
		double num = (colour.Hue % 360.0 + 360.0) % 360.0 / 60.0;
		double num2 = Math.Clamp(colour.Saturation, 0.0, 1.0);
		double num3 = Math.Clamp(colour.Value, 0.0, 1.0);
		double num4 = num3 * num2;
		double num5 = num4 * (1.0 - Math.Abs(num % 2.0 - 1.0));
		(double item, double item2, double item3) = (int)num switch
		{
			0 => (num4, num5, 0.0),
			1 => (num5, num4, 0.0),
			2 => (0.0, num4, num5),
			3 => (0.0, num5, num4),
			4 => (num5, 0.0, num4),
			_ => (num4, 0.0, num5),
		};
		double num6 = num3 - num4;
		return (R: Byte(item + num6), G: Byte(item2 + num6), B: Byte(item3 + num6));
	}

	public static Hsv FromHex(string? hex)
	{
		string text = hex?.Trim().TrimStart('#') ?? "";
		if (text.Length != 6 || !int.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var result))
		{
			return new Hsv(0.0, 0.0, 1.0);
		}
		double num = (double)((result >> 16) & 0xFF) / 255.0;
		double num2 = (double)((result >> 8) & 0xFF) / 255.0;
		double num3 = (double)(result & 0xFF) / 255.0;
		double num4 = Math.Max(num, Math.Max(num2, num3));
		double num5 = num4 - Math.Min(num, Math.Min(num2, num3));
		return new Hsv((num5 == 0.0) ? 0.0 : ((num4 == num) ? (60.0 * (((num2 - num3) / num5 + 6.0) % 6.0)) : ((num4 == num2) ? (60.0 * ((num3 - num) / num5 + 2.0)) : (60.0 * ((num - num2) / num5 + 4.0)))), (num4 == 0.0) ? 0.0 : (num5 / num4), num4);
	}

	public static (double Hue, double Saturation) At(double dx, double dy, double radius)
	{
		double num = Math.Atan2(dy, dx) * 180.0 / Math.PI;
		return (Hue: (num < 0.0) ? (num + 360.0) : num, Saturation: Math.Min(1.0, Math.Sqrt(dx * dx + dy * dy) / radius));
	}

	public static (double X, double Y) Position(double hue, double saturation, double radius)
	{
		double num = hue * Math.PI / 180.0;
		return (X: Math.Cos(num) * saturation * radius, Y: Math.Sin(num) * saturation * radius);
	}

	private static byte Byte(double channel)
	{
		return (byte)Math.Round(Math.Clamp(channel, 0.0, 1.0) * 255.0);
	}
}
