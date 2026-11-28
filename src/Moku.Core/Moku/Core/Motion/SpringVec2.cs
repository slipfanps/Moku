namespace Moku.Core.Motion;

public sealed class SpringVec2
{
	private readonly Spring _x;

	private readonly Spring _y;

	public SpringSpec Spec
	{
		get
		{
			return _x.Spec;
		}
		set
		{
			_x.Spec = value;
			_y.Spec = value;
		}
	}

	public Vec2 Value => new Vec2(_x.Value, _y.Value);

	public Vec2 Velocity => new Vec2(_x.Velocity, _y.Velocity);

	public bool IsSettled
	{
		get
		{
			if (_x.IsSettled)
			{
				return _y.IsSettled;
			}
			return false;
		}
	}

	public Vec2 Target
	{
		get
		{
			return new Vec2(_x.Target, _y.Target);
		}
		set
		{
			_x.Target = value.X;
			_y.Target = value.Y;
		}
	}

	public SpringVec2(SpringSpec spec, Vec2 initialValue)
	{
		_x = new Spring(spec, initialValue.X);
		_y = new Spring(spec, initialValue.Y);
	}

	public void Snap(Vec2 value)
	{
		_x.Snap(value.X);
		_y.Snap(value.Y);
	}

	public Vec2 Update(float dt)
	{
		_x.Update(dt);
		_y.Update(dt);
		return Value;
	}
}
