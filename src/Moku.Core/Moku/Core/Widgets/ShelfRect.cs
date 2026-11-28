using System;

namespace Moku.Core.Widgets;

public readonly record struct ShelfRect(float Left, float Top, float Right, float Bottom)
{
	public float Width => Right - Left;

	public float Height => Bottom - Top;

	public float MidX => (Left + Right) / 2f;

	public float MidY => (Top + Bottom) / 2f;

	public bool Contains(float x, float y)
	{
		if (x >= Left && x < Right && y >= Top)
		{
			return y < Bottom;
		}
		return false;
	}

	public bool Contains(ShelfRect other)
	{
		if (other.Left >= Left && other.Top >= Top && other.Right <= Right)
		{
			return other.Bottom <= Bottom;
		}
		return false;
	}

	public ShelfRect Intersect(ShelfRect other)
	{
		return new ShelfRect(MathF.Max(Left, other.Left), MathF.Max(Top, other.Top), MathF.Min(Right, other.Right), MathF.Min(Bottom, other.Bottom));
	}
}
