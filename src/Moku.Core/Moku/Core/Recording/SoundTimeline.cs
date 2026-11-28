using System;

namespace Moku.Core.Recording;

public sealed class SoundTimeline
{
	private readonly int _channels;

	private readonly int _capacity;

	private readonly float[] _ring;

	private long _base;

	public SoundTimeline(int channels, int capacityFrames)
	{
		if (channels <= 0)
		{
			throw new ArgumentOutOfRangeException("channels");
		}
		if (capacityFrames <= 0)
		{
			throw new ArgumentOutOfRangeException("capacityFrames");
		}
		_channels = channels;
		_capacity = capacityFrames;
		_ring = new float[channels * capacityFrames];
	}

	public void Add(long startFrame, ReadOnlySpan<float> interleaved)
	{
		int num = interleaved.Length / _channels;
		for (int i = 0; i < num; i++)
		{
			long num2 = startFrame + i;
			if (num2 >= _base)
			{
				if (num2 >= _base + _capacity)
				{
					break;
				}
				int num3 = Slot(num2);
				for (int j = 0; j < _channels; j++)
				{
					_ring[num3 + j] += interleaved[i * _channels + j];
				}
			}
		}
	}

	public float[] Take(long from, int frames)
	{
		float[] array = new float[frames * _channels];
		for (int i = 0; i < frames; i++)
		{
			long num = from + i;
			if (num >= _base && num < _base + _capacity)
			{
				int num2 = Slot(num);
				for (int j = 0; j < _channels; j++)
				{
					array[i * _channels + j] = Math.Clamp(_ring[num2 + j], -1f, 1f);
				}
			}
		}
		Release(from + frames);
		return array;
	}

	private void Release(long upTo)
	{
		if (upTo > _base)
		{
			long num = Math.Min(upTo - _base, _capacity);
			for (long num2 = 0L; num2 < num; num2++)
			{
				Array.Clear(_ring, Slot(_base + num2), _channels);
			}
			_base = upTo;
		}
	}

	private int Slot(long frame)
	{
		return (int)(frame % _capacity) * _channels;
	}
}
