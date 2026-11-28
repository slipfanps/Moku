using System;
using System.Collections.Generic;

namespace Moku.Scene;

public sealed record TilePicture(byte[] Pixels, int Width, int Height, double WidthDip, double HeightDip, IReadOnlyList<TileHit>? Hits = null)
{
	public Hit HitAt(double xDip, double yDip)
	{
		IReadOnlyList<TileHit> readOnlyList = Hits ?? Array.Empty<TileHit>();
		for (int num = readOnlyList.Count - 1; num >= 0; num--)
		{
			if (readOnlyList[num].Rect.Contains((float)xDip, (float)yDip))
			{
				return readOnlyList[num].Hit;
			}
		}
		return Hit.None;
	}
}
