using System;

namespace Moku.Core.Motion;

public readonly record struct Vec2(float X, float Y)
{
	public float Length => MathF.Sqrt(X * X + Y * Y);

	public static readonly Vec2 Zero = new Vec2(0f, 0f);

	public static readonly Vec2 One = new Vec2(1f, 1f);

	public static Vec2 operator +(Vec2 a, Vec2 b)
	{
		return new Vec2(a.X + b.X, a.Y + b.Y);
	}

	public static Vec2 operator -(Vec2 a, Vec2 b)
	{
		return new Vec2(a.X - b.X, a.Y - b.Y);
	}

	public static Vec2 operator *(Vec2 a, Vec2 b)
	{
		return new Vec2(a.X * b.X, a.Y * b.Y);
	}

	public static Vec2 operator *(Vec2 a, float s)
	{
		return new Vec2(a.X * s, a.Y * s);
	}

	public static Vec2 operator *(float s, Vec2 a)
	{
		return new Vec2(a.X * s, a.Y * s);
	}

	public static Vec2 operator /(Vec2 a, float s)
	{
		return new Vec2(a.X / s, a.Y / s);
	}

	public static Vec2 Lerp(Vec2 a, Vec2 b, float t)
	{
		return new Vec2(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
	}

	public override string ToString()
	{
		return $"({X:0.##}, {Y:0.##})";
	}
}
