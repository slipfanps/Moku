namespace Moku.Core.Accessibility;

public readonly record struct AccentPalette(Rgb Fill, Rgb Text, Rgb HoverFill, Rgb HoverText, Rgb AsText)
{
	public static readonly Rgb DarkText = new Rgb(0, 0, 0);

	public static readonly Rgb LightText = new Rgb(byte.MaxValue, byte.MaxValue, byte.MaxValue);

	private const double HoverShift = 0.18;

	private const double Readable = 4.5;

	public static AccentPalette For(Rgb accent, Rgb surface)
	{
		Rgb rgb = TextOn(accent);
		Rgb rgb2 = ColorContrast.Mix(accent, (rgb == DarkText) ? LightText : DarkText, 0.18);
		if (rgb2 == accent)
		{
			rgb2 = ColorContrast.Mix(accent, rgb, 0.18);
		}
		return new AccentPalette(accent, rgb, rgb2, TextOn(rgb2), AsTextOn(accent, surface));
	}

	public static Rgb TextOn(Rgb fill)
	{
		if (!(ColorContrast.Ratio(fill, DarkText) >= ColorContrast.Ratio(fill, LightText)))
		{
			return LightText;
		}
		return DarkText;
	}

	private static Rgb AsTextOn(Rgb accent, Rgb surface)
	{
		Rgb rgb = accent;
		int num = 1;
		while (ColorContrast.Ratio(rgb, surface) < 4.5 && num <= 20)
		{
			rgb = ColorContrast.Mix(accent, LightText, (double)num * 0.05);
			num++;
		}
		return rgb;
	}
}
