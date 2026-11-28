using System.Runtime.InteropServices;
using SkiaSharp;

namespace Moku.Rendering;

internal static class TextPixels
{
	private static volatile int _geometry = -1;

	private const uint SPI_GETFONTSMOOTHING = 74u;

	private const uint SPI_GETFONTSMOOTHINGTYPE = 8202u;

	private const uint SPI_GETFONTSMOOTHINGORIENTATION = 8210u;

	private const uint FE_FONTSMOOTHINGCLEARTYPE = 2u;

	private const uint FE_FONTSMOOTHINGORIENTATIONBGR = 0u;

	private const uint FE_FONTSMOOTHINGORIENTATIONRGB = 1u;

	public static SKPixelGeometry Geometry
	{
		get
		{
			int num = _geometry;
			if (num < 0)
			{
				num = (_geometry = (int)Read());
			}
			return (SKPixelGeometry)num;
		}
	}

	public static void Refresh()
	{
		_geometry = -1;
	}

	private static SKPixelGeometry Read()
	{
		uint value = 0u;
		uint value2 = 0u;
		uint value3 = 1u;
		if (!SystemParametersInfoW(74u, 0u, ref value, 0u) || value == 0)
		{
			return SKPixelGeometry.Unknown;
		}
		if (!SystemParametersInfoW(8202u, 0u, ref value2, 0u) || value2 != 2)
		{
			return SKPixelGeometry.Unknown;
		}
		SystemParametersInfoW(8210u, 0u, ref value3, 0u);
		if (value3 != 0)
		{
			return SKPixelGeometry.RgbHorizontal;
		}
		return SKPixelGeometry.BgrHorizontal;
	}

	[DllImport("user32.dll")]
	private static extern bool SystemParametersInfoW(uint action, uint param, ref uint value, uint update);
}
