using System;
using System.Collections.Generic;

namespace Moku.Core.Recording;

public sealed class StereoResampler
{
	private readonly int _inChannels;

	private readonly double _step;

	private double _position;

	private float _lastLeft;

	private float _lastRight;

	private bool _hasLast;

	public StereoResampler(int inRate, int inChannels, int outRate)
	{
		if (inRate <= 0 || outRate <= 0)
		{
			throw new ArgumentOutOfRangeException("inRate");
		}
		if (inChannels <= 0)
		{
			throw new ArgumentOutOfRangeException("inChannels");
		}
		_inChannels = inChannels;
		_step = (double)inRate / (double)outRate;
	}

	public float[] Process(ReadOnlySpan<float> input)
	{
		int num = input.Length / _inChannels;
		if (num == 0)
		{
			return Array.Empty<float>();
		}
		List<float> list = new List<float>((int)((double)num / _step + 2.0) * 2);
		while (true)
		{
			int num2 = (int)Math.Floor(_position);
			float num3 = (float)(_position - (double)num2);
			if (num2 > num - 1 || (num2 == num - 1 && num3 > 1E-06f))
			{
				break;
			}
			if (num2 < 0 && !_hasLast)
			{
				_position = 0.0;
				continue;
			}
			float num4;
			float num5;
			if (num2 >= 0)
			{
				(num4, num5) = Frame(input, num2);
			}
			else
			{
				float lastLeft = _lastLeft;
				float lastRight = _lastRight;
				num5 = lastRight;
				num4 = lastLeft;
			}
			float num6;
			float num7;
			if (num3 > 1E-06f)
			{
				(num6, num7) = Frame(input, num2 + 1);
			}
			else
			{
				float num8 = num4;
				float lastRight = num5;
				num7 = lastRight;
				num6 = num8;
			}
			list.Add(num4 + (num6 - num4) * num3);
			list.Add(num5 + (num7 - num5) * num3);
			_position += _step;
		}
		(float, float) tuple3 = Frame(input, num - 1);
		_lastLeft = tuple3.Item1;
		_lastRight = tuple3.Item2;
		_hasLast = true;
		_position -= num;
		return list.ToArray();
	}

	private (float Left, float Right) Frame(ReadOnlySpan<float> input, int frame)
	{
		int num = frame * _inChannels;
		if (_inChannels != 1)
		{
			return (Left: input[num], Right: input[num + 1]);
		}
		return (Left: input[num], Right: input[num]);
	}
}
