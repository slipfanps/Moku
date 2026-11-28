using System;

namespace Moku.Core.Widgets;

public sealed class PetLife
{
	public const float StepsPerSecond = 8f;

	public const float StepLength = 0.016f;

	private const double LongGapSeconds = 120.0;

	private readonly Random _random;

	private PetAction _action;

	private double _started;

	private double _until;

	private float _x = 0.5f;

	private float _target;

	private bool _right = true;

	private double _last = double.NaN;

	public PetLife(int seed = 1)
	{
		_random = new Random(seed);
	}

	public PetPose At(double seconds)
	{
		if (double.IsNaN(_last))
		{
			Begin(PetAction.Sit, seconds, 2.0, 4.0);
		}
		else if (seconds - _last > 120.0)
		{
			Begin(PetAction.Sleep, seconds, 20.0, 50.0);
		}
		_last = seconds;
		for (int i = 0; i < 16; i++)
		{
			if (!(seconds >= _until))
			{
				break;
			}
			Next(_until);
		}
		return Pose(seconds);
	}

	private PetPose Pose(double seconds)
	{
		double num = seconds - _started;
		int num2 = (int)(num * 8.0);
		return _action switch
		{
			PetAction.Walk => new PetPose(WalkedTo(num2), _right, PetAction.Walk, num2 % 4), 
			PetAction.Sleep => new PetPose(_x, _right, PetAction.Sleep, (int)(num / 0.8) % 3), 
			_ => new PetPose(_x, _right, _action, (num2 % 23 == 11) ? 1 : 0), 
		};
	}

	private float WalkedTo(int steps)
	{
		float num = Math.Min((float)steps * 0.016f, Math.Abs(_target - _x));
		if (!_right)
		{
			return _x - num;
		}
		return _x + num;
	}

	private void Next(double at)
	{
		if (_action == PetAction.Walk)
		{
			_x = _target;
		}
		double num = _random.NextDouble();
		switch (_action)
		{
		case PetAction.Sleep:
			Begin(PetAction.Sit, at, 2.0, 4.0);
			return;
		case PetAction.Walk:
			Begin((num < 0.5) ? PetAction.Look : PetAction.Sit, at, 2.0, 5.0);
			return;
		}
		if (num < 0.55)
		{
			StartWalk(at);
		}
		else if (num < 0.7)
		{
			Begin(PetAction.Look, at, 2.0, 4.0);
		}
		else if (num < 0.86)
		{
			Begin(PetAction.Sit, at, 3.0, 6.0);
		}
		else
		{
			Begin(PetAction.Sleep, at, 20.0, 50.0);
		}
	}

	private void Begin(PetAction action, double at, double shortest, double longest)
	{
		_action = action;
		_started = at;
		_until = at + shortest + _random.NextDouble() * (longest - shortest);
		if (action == PetAction.Look && _random.NextDouble() < 0.5)
		{
			_right = !_right;
		}
	}

	private void StartWalk(double at)
	{
		float num;
		do
		{
			num = (float)_random.NextDouble();
		}
		while (Math.Abs(num - _x) < 0.25f);
		_target = num;
		_right = num > _x;
		_action = PetAction.Walk;
		_started = at;
		double num2 = Math.Ceiling(Math.Abs(num - _x) / 0.016f);
		_until = at + num2 / 8.0;
	}
}
