namespace Moku.Core.Diagnostics;

public sealed class StripTemperatureRoom
{
	public const int ReadingsToGiveUp = 3;

	private int _readings;

	private bool _cpuSeen;

	private bool _gpuSeen;

	public bool Cpu
	{
		get
		{
			if (!_cpuSeen)
			{
				return _readings < 3;
			}
			return true;
		}
	}

	public bool Gpu
	{
		get
		{
			if (!_gpuSeen)
			{
				return _readings < 3;
			}
			return true;
		}
	}

	public void Observe(bool cpuTemperature, bool gpuTemperature)
	{
		_cpuSeen |= cpuTemperature;
		_gpuSeen |= gpuTemperature;
		if (_readings < 3)
		{
			_readings++;
		}
	}
}
