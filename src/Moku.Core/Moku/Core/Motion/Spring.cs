using System;

namespace Moku.Core.Motion;

public sealed class Spring
{
	private const float MaxFrameSeconds = 0.25f;

	private const float PositionEpsilon = 0.05f;

	private const float VelocityEpsilon = 1f;

	private const float CriticalBand = 0.001f;

	private SpringSpec _spec;

	private float _omega0;

	private float _zeta;

	private float _omegaD;

	private float _target;

	public SpringSpec Spec
	{
		get => _spec;
		set
		{
			if (_spec != value)
			{
				_spec = value;
				_omega0 = MathF.Sqrt(value.Stiffness / value.Mass);
				_zeta = value.Damping / (2f * MathF.Sqrt(value.Stiffness * value.Mass));
				_omegaD = (_zeta < 0.999f) ? (_omega0 * MathF.Sqrt(1f - _zeta * _zeta)) : ((_zeta > 1.001f) ? (_omega0 * MathF.Sqrt(_zeta * _zeta - 1f)) : 0f);
			}
		}
	}

	public float Value { get; private set; }

	public float Velocity { get; private set; }

	public bool IsSettled { get; private set; }

	public float Target
	{
		get
		{
			return _target;
		}
		set
		{
			if (float.IsFinite(value) && _target != value)
			{
				_target = value;
				IsSettled = false;
			}
		}
	}

	public Spring(SpringSpec spec, float initialValue = 0f)
	{
		Spec = spec;
		float safe = float.IsFinite(initialValue) ? initialValue : 0f;
		Value = safe;
		_target = safe;
		IsSettled = true;
	}

	public void Snap(float value)
	{
		if (!float.IsFinite(value))
		{
			return;
		}
		Value = value;
		_target = value;
		Velocity = 0f;
		IsSettled = true;
	}

	public float Update(float dt)
	{
		if (!float.IsFinite(dt) || dt <= 0f || IsSettled)
		{
			return Value;
		}
		if (dt > MaxFrameSeconds)
		{
			Snap(_target);
			return Value;
		}
		float num = _omega0;
		float dampingRatio = _zeta;
		float num2 = Value - _target;
		float velocity = Velocity;
		float num9;
		float num10;
		if (dampingRatio < 1f - CriticalBand)
		{
			float num3 = _omegaD;
			float num4 = MathF.Exp((0f - dampingRatio) * num * dt);
			(float num6, float num5) = MathF.SinCos(num3 * dt);
			float num7 = num2;
			float num8 = (velocity + dampingRatio * num * num2) / num3;
			num9 = num4 * (num7 * num5 + num8 * num6);
			num10 = num4 * (((0f - dampingRatio) * num * num7 + num3 * num8) * num5 + ((0f - dampingRatio) * num * num8 - num3 * num7) * num6);
		}
		else if (dampingRatio <= 1f + CriticalBand)
		{
			float num11 = MathF.Exp((0f - num) * dt);
			float num12 = num2;
			float num13 = velocity + num * num2;
			num9 = num11 * (num12 + num13 * dt);
			num10 = num11 * (num13 - num * (num12 + num13 * dt));
		}
		else
		{
			float num14 = _omegaD;
			float num15 = (0f - dampingRatio) * num + num14;
			float num16 = (0f - dampingRatio) * num - num14;
			float num17 = (velocity - num16 * num2) / (num15 - num16);
			float num18 = num2 - num17;
			float num19 = MathF.Exp(num15 * dt);
			float num20 = MathF.Exp(num16 * dt);
			num9 = num17 * num19 + num18 * num20;
			num10 = num17 * num15 * num19 + num18 * num16 * num20;
		}
		if (!float.IsFinite(num9) || !float.IsFinite(num10))
		{
			Snap(_target);
			return Value;
		}
		Value = _target + num9;
		Velocity = num10;
		if (MathF.Abs(num9) < PositionEpsilon && MathF.Abs(num10) < VelocityEpsilon)
		{
			Value = _target;
			Velocity = 0f;
			IsSettled = true;
		}
		return Value;
	}
}
