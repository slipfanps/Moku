using System;

namespace Moku.Core.Integrations;

public static class GlassPart
{
	public static (int X, int Y, int W, int H) Around((int Left, int Top, int Right, int Bottom) shape, (int X, int Y, int W, int H) stage, int sideways, int upAndDown)
	{
		int num = Math.Max(stage.X, shape.Left - sideways);
		int num2 = Math.Max(stage.Y, shape.Top - upAndDown);
		int num3 = Math.Min(stage.X + stage.W, shape.Right + sideways);
		int num4 = Math.Min(stage.Y + stage.H, shape.Bottom + upAndDown);
		return (X: num, Y: num2, W: Math.Max(0, num3 - num), H: Math.Max(0, num4 - num2));
	}
}
