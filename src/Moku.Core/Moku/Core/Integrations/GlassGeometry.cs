using System;
using System.Collections.Generic;
using System.Linq;

namespace Moku.Core.Integrations;

public static class GlassGeometry
{
	public static PixelRect SourceFor(PixelRect card, PixelRect picture)
	{
		return new PixelRect(card.Left - picture.Left, card.Top - picture.Top, card.Width, card.Height);
	}

	public static PixelRect ScreensUnder(PixelRect window, IReadOnlyList<PixelRect> screens)
	{
		PixelRect? pixelRect = null;
		foreach (PixelRect screen in screens)
		{
			if (!(Covered(window, screen) <= 0.0))
			{
				PixelRect value;
				if (pixelRect.HasValue)
				{
					PixelRect valueOrDefault = pixelRect.GetValueOrDefault();
					value = Union(valueOrDefault, screen);
				}
				else
				{
					value = screen;
				}
				pixelRect = value;
			}
		}
		if (pixelRect.HasValue)
		{
			return pixelRect.GetValueOrDefault();
		}
		if (screens.Count != 0)
		{
			return screens.MinBy((PixelRect s) => Gap(window, s));
		}
		return window;
	}

	private static PixelRect Union(PixelRect a, PixelRect b)
	{
		int num = Math.Min(a.Left, b.Left);
		int num2 = Math.Min(a.Top, b.Top);
		return new PixelRect(num, num2, Math.Max(a.Right, b.Right) - num, Math.Max(a.Bottom, b.Bottom) - num2);
	}

	private static double Gap(PixelRect a, PixelRect b)
	{
		double num = Math.Max(0, Math.Max(b.Left - a.Right, a.Left - b.Right));
		double num2 = Math.Max(0, Math.Max(b.Top - a.Bottom, a.Top - b.Bottom));
		return num * num + num2 * num2;
	}

	public static double Covered(PixelRect card, PixelRect picture)
	{
		if (card.Width <= 0 || card.Height <= 0)
		{
			return 0.0;
		}
		int num = Math.Max(0, Math.Min(card.Right, picture.Right) - Math.Max(card.Left, picture.Left));
		int num2 = Math.Max(0, Math.Min(card.Bottom, picture.Bottom) - Math.Max(card.Top, picture.Top));
		return (double)num * (double)num2 / ((double)card.Width * (double)card.Height);
	}
}
