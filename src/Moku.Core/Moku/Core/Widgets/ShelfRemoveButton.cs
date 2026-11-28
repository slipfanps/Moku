using System;

namespace Moku.Core.Widgets;

public static class ShelfRemoveButton
{
	public const float Diameter = 19f;

	public const float HitSize = 28f;

	public const float Lift = 3f;

	private const float Inset = 12f;

	private const float Above = 7f;

	public static ShelfRect Disc(float faceRight, float faceTop, float hover)
	{
		float num = faceRight - 12f;
		float num2 = faceTop - 7f - 3f * Math.Clamp(hover, 0f, 1f);
		return new ShelfRect(num, num2, num + 19f, num2 + 19f);
	}

	public static ShelfRect Hit(float faceRight, float faceTop, ShelfRect bounds)
	{
		ShelfRect shelfRect = Disc(faceRight, faceTop, 0f);
		ShelfRect shelfRect2 = Disc(faceRight, faceTop, 1f);
		return new ShelfRect(shelfRect.Left - 4.5f, shelfRect2.Top - 4.5f, shelfRect.Right + 4.5f, shelfRect.Bottom + 4.5f).Intersect(bounds);
	}
}
