namespace Moku.Core.Taskbar;

public static class RivalBar
{
	public const double MaxHeightShare = 0.25;

	public const double MinWidthShare = 1.0 / 3.0;

	public static bool IsBar(int width, int height, int screenWidth, int screenHeight)
	{
		if ((double)height <= (double)screenHeight * 0.25)
		{
			return (double)width >= (double)screenWidth * (1.0 / 3.0);
		}
		return false;
	}
}
