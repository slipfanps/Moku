using System;

namespace Moku.Core.Motion;

public readonly record struct SpringSpec(float Stiffness, float Damping, float Mass = 1f)
{
	public float DampingRatio => Damping / (2f * MathF.Sqrt(Stiffness * Mass));

	public float Response => (float)Math.PI * 2f / MathF.Sqrt(Stiffness / Mass);

	public static readonly SpringSpec Open = FromApple(0.42f, 0.8f);

	public static readonly SpringSpec Close = FromApple(0.45f, 1f);

	public static readonly SpringSpec Interactive = FromApple(0.38f, 0.8f);

	public static readonly SpringSpec Bouncy = FromApple(0.4f, 0.7f);

	public static readonly SpringSpec Snappy = FromApple(0.4f, 0.85f);

	public static readonly SpringSpec Smooth = FromApple(0.4f, 1f);

	public static readonly SpringSpec Default = FromApple(0.55f, 0.825f);

	public static readonly SpringSpec Fade = FromApple(0.3f, 1f);

	public static SpringSpec FromApple(float response, float dampingFraction, float mass = 1f)
	{
		ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(response, 0f, "response");
		ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(dampingFraction, 0f, "dampingFraction");
		ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(mass, 0f, "mass");
		float num = (float)Math.PI * 2f / response;
		return new SpringSpec(mass * num * num, 2f * mass * num * dampingFraction, mass);
	}
}
