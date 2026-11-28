using System;

namespace Moku.Core.Motion;

public sealed class FramePacer
{
	private const double SlowShare = 0.7;

	private const double FastShare = 0.3;

	private const int Window = 12;

	private const int SlowNeeded = 9;

	private const int FastFrames = 90;

	private readonly bool[] _over = new bool[12];

	private int _next;

	private int _seen;

	private int _overCount;

	private int _fast;

	public int ExtraInterval { get; private set; }

	public bool Slowed => ExtraInterval > 0;

	public void Frame(double workMs, double refreshHz, int baseInterval)
	{
		if (workMs < 0.0 || refreshHz <= 0.0 || double.IsNaN(workMs) || double.IsNaN(refreshHz))
		{
			return;
		}
		double num = 1000.0 / refreshHz * (double)Math.Max(1, baseInterval);
		bool flag = workMs > num * 0.7;
		if (_seen == 12)
		{
			if (_over[_next])
			{
				_overCount--;
			}
		}
		else
		{
			_seen++;
		}
		_over[_next] = flag;
		if (flag)
		{
			_overCount++;
		}
		_next = (_next + 1) % 12;
		_fast = ((workMs < num * 0.3) ? (_fast + 1) : 0);
		if (ExtraInterval == 0 && _seen == 12 && _overCount >= 9)
		{
			ExtraInterval = 1;
			Reset();
		}
		else if (ExtraInterval > 0 && _fast >= 90)
		{
			ExtraInterval = 0;
			Reset();
		}
	}

	private void Reset()
	{
		Array.Clear(_over);
		_next = (_seen = (_overCount = (_fast = 0)));
	}

	public int Interval(int baseInterval)
	{
		return Math.Clamp(Math.Max(1, baseInterval) * (1 + ExtraInterval), 1, 4);
	}
}
