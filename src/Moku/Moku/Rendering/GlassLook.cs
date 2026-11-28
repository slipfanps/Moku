using Moku.Core.Integrations;

namespace Moku.Rendering;

internal static class GlassLook
{
	private static volatile GlassBlurLook _screen = GlassBlur.For(50, 2.2f);

	private static int _percent = 50;

	public static GlassBlurLook Screen => _screen;

	public static void Apply(int percent)
	{
		percent = GlassBlur.Clamp(percent);
		if (percent != _percent)
		{
			_percent = percent;
			_screen = GlassBlur.For(percent, 2.2f);
			WallpaperBackdrop.SetStrength(percent);
		}
	}
}
