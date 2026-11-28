using System;

namespace Moku.Core.Performance;

/// <summary>One reading of the machine: what others ask of it and what Moku itself takes.</summary>
/// <param name="OthersGpu">Busiest 3D/compute engine across adapters, Moku's own time taken out, in percent.</param>
/// <param name="OwnGpu">Moku's busiest engine, in percent of that engine.</param>
/// <param name="OthersCpu">Whole-machine CPU used by other processes, in percent.</param>
/// <param name="OwnCpuCores">Moku's CPU time per second of wall time, in percent of one core.</param>
/// <param name="OwnGpuMsPerSecond">Moku's GPU time over all engines, in milliseconds per second.</param>
public readonly record struct LoadSample(
	double? OthersGpu,
	double OwnGpu,
	double? OthersCpu,
	double OwnCpuCores,
	double OwnGpuMsPerSecond,
	bool OnBattery,
	bool BatterySaver,
	int BatteryPercent)
{
	public static readonly LoadSample Unknown = new LoadSample(null, 0.0, null, 0.0, 0.0, OnBattery: false, BatterySaver: false, 100);
}

public static class ResourceMath
{
	/// <summary>DXGK_ENGINE_TYPE_OTHER: drivers put compute, but also video, audio and timer engines here.</summary>
	public const int EngineOther = 0;

	/// <summary>DXGK_ENGINE_TYPE_3D.</summary>
	public const int Engine3D = 1;

	private static readonly string[] NotRendering = new string[10] { "video", "audio", "timer", "security", "copy", "jpeg", "codec", "crypto", "decode", "encode" };

	/// <summary>
	/// Whether an engine's load is a game's kind of load: 3D engines, and "other" engines whose driver name
	/// says compute or 3D (AMD reports Video Codec, True Audio, Timer and Security as "other" too). Video,
	/// copy and the like are left out: a film or a stream encoder does not make a game stutter.
	/// </summary>
	public static bool CountsAsRendering(int engineType, string? friendlyName)
	{
		if (engineType == Engine3D)
		{
			return true;
		}
		if (engineType != EngineOther)
		{
			return false;
		}
		string name = friendlyName ?? "";
		foreach (string word in NotRendering)
		{
			if (name.Contains(word, StringComparison.OrdinalIgnoreCase))
			{
				return false;
			}
		}
		return true;
	}

	/// <summary>
	/// Percent busy of one GPU engine from two readings of its running time (100 ns units), for the whole
	/// adapter and for this process. Others = whole − own, never below zero.
	/// </summary>
	public static (double Others, double Own) EngineBusy(long globalBefore, long globalNow, long ownBefore, long ownNow, double wallSeconds)
	{
		if (!(wallSeconds > 0.0) || globalNow < globalBefore)
		{
			return (0.0, 0.0);
		}
		double span = wallSeconds * 1e7;
		double global = Math.Clamp((globalNow - globalBefore) / span * 100.0, 0.0, 100.0);
		double own = ownNow >= ownBefore ? Math.Clamp((ownNow - ownBefore) / span * 100.0, 0.0, 100.0) : 0.0;
		return (Math.Max(0.0, global - own), Math.Min(own, global > 0.0 ? global : own));
	}

	/// <summary>
	/// CPU use from GetSystemTimes deltas (kernel time includes idle) and this process's kernel+user delta,
	/// all in 100 ns units. Returns other processes' share of the machine and Moku's share of one core.
	/// </summary>
	public static (double? Others, double OwnCores) CpuShare(long idleDelta, long kernelDelta, long userDelta, long ownDelta, double wallSeconds)
	{
		long total = kernelDelta + userDelta;
		double ownCores = wallSeconds > 0.0 && ownDelta > 0 ? ownDelta / (wallSeconds * 1e7) * 100.0 : 0.0;
		if (total <= 0 || idleDelta < 0 || idleDelta > total)
		{
			return (null, ownCores);
		}
		double busy = total - idleDelta;
		double others = Math.Clamp((busy - Math.Max(0L, ownDelta)) / total * 100.0, 0.0, 100.0);
		return (others, ownCores);
	}
}

/// <summary>
/// Adds up what Moku spent at each level, for the log line written when the level changes and for the
/// measurement run: average CPU (percent of one core) and GPU (busiest engine, percent; and ms per second).
/// </summary>
public sealed class UsageMeter
{
	private readonly double[] _seconds = new double[3];

	private readonly double[] _cpu = new double[3];

	private readonly double[] _gpu = new double[3];

	private readonly double[] _gpuMs = new double[3];

	private readonly double[] _othersGpu = new double[3];

	private readonly double[] _othersCpu = new double[3];

	private readonly double[] _knownSeconds = new double[3];

	public void Add(ResourceLevel level, double seconds, in LoadSample sample)
	{
		if (!(seconds > 0.0) || seconds > 30.0)
		{
			return;
		}
		int i = (int)level;
		_seconds[i] += seconds;
		_cpu[i] += sample.OwnCpuCores * seconds;
		_gpu[i] += sample.OwnGpu * seconds;
		_gpuMs[i] += sample.OwnGpuMsPerSecond * seconds;
		if (sample.OthersGpu.HasValue && sample.OthersCpu.HasValue)
		{
			_knownSeconds[i] += seconds;
			_othersGpu[i] += sample.OthersGpu.Value * seconds;
			_othersCpu[i] += sample.OthersCpu.Value * seconds;
		}
	}

	public UsageSummary Summary(ResourceLevel level)
	{
		int i = (int)level;
		double s = _seconds[i];
		if (s <= 0.0)
		{
			return new UsageSummary(level, 0.0, 0.0, 0.0, 0.0, null, null);
		}
		double k = _knownSeconds[i];
		return new UsageSummary(level, s, _cpu[i] / s, _gpu[i] / s, _gpuMs[i] / s, k > 0.0 ? _othersGpu[i] / k : null, k > 0.0 ? _othersCpu[i] / k : null);
	}

	public void Clear(ResourceLevel level)
	{
		int i = (int)level;
		_seconds[i] = _cpu[i] = _gpu[i] = _gpuMs[i] = _othersGpu[i] = _othersCpu[i] = _knownSeconds[i] = 0.0;
	}

	public void ClearAll()
	{
		Clear(ResourceLevel.Normal);
		Clear(ResourceLevel.Saver);
		Clear(ResourceLevel.Minimal);
	}
}

public readonly record struct UsageSummary(ResourceLevel Level, double Seconds, double OwnCpuCores, double OwnGpu, double OwnGpuMsPerSecond, double? OthersGpu, double? OthersCpu)
{
	public string Describe()
	{
		string others = OthersGpu.HasValue ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"; others GPU {OthersGpu.Value:0}%, CPU {OthersCpu.GetValueOrDefault():0}%") : "";
		return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{Seconds:0} s, Moku CPU {OwnCpuCores:0.00}% of a core, GPU {OwnGpu:0.00}% ({OwnGpuMsPerSecond:0.00} ms/s){others}");
	}
}
