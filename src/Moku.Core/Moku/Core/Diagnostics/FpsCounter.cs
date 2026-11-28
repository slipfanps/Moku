using System;
using System.Collections.Generic;

namespace Moku.Core.Diagnostics;

public sealed class FpsCounter
{
	public const double SampleSeconds = 0.1;

	private const double Smoothing = 0.5;

	private const double JumpFraction = 0.25;

	private readonly long _ticksPerSecond;

	private readonly FrameRateMeter _meter;

	private volatile HashSet<int> _candidates = new HashSet<int>();

	private long _lastSampleAt;

	private long _runningSince;

	private bool _sampled;

	public FpsState State { get; private set; }

	public double? Fps { get; private set; }

	public int Source { get; private set; }

	public IReadOnlyCollection<int> Candidates => _candidates;

	public bool NeedsTrace
	{
		get
		{
			FpsState state = State;
			bool flag = ((state == FpsState.Running || state == FpsState.Unavailable) ? true : false);
			return !flag;
		}
	}

	public FpsCounter(long ticksPerSecond)
	{
		_ticksPerSecond = ticksPerSecond;
		_meter = new FrameRateMeter(ticksPerSecond);
	}

	public void SetCandidates(IEnumerable<int> pids)
	{
		HashSet<int> hashSet = new HashSet<int>();
		foreach (int pid in pids)
		{
			if (pid > 0)
			{
				hashSet.Add(pid);
			}
		}
		HashSet<int> candidates = _candidates;
		if (!hashSet.SetEquals(candidates))
		{
			_candidates = hashSet;
			if (!hashSet.Overlaps(candidates))
			{
				Fps = null;
				Source = 0;
				_sampled = false;
			}
		}
	}

	public bool Count(int pid, Guid provider, ushort eventId, ulong swapchain, long timestamp)
	{
		if (!PresentEvents.IsPresentStart(provider, eventId))
		{
			return false;
		}
		if (State != FpsState.Running || timestamp < _runningSince)
		{
			return false;
		}
		_meter.Record(pid, swapchain, timestamp);
		return true;
	}

	public void Sample(long now)
	{
		if (State != FpsState.Running || (_sampled && (double)(now - _lastSampleAt) < 0.1 * (double)_ticksPerSecond))
		{
			return;
		}
		_lastSampleAt = now;
		_sampled = true;
		FrameRate? frameRate = _meter.Measure(_candidates, now);
		FrameRate valueOrDefault;
		double value;
		if (frameRate.HasValue)
		{
			valueOrDefault = frameRate.GetValueOrDefault();
			double? fps = Fps;
			if (fps.HasValue)
			{
				double valueOrDefault2 = fps.GetValueOrDefault();
				if (valueOrDefault.Pid == Source)
				{
					value = Ease(valueOrDefault2, valueOrDefault.Fps);
					goto IL_00ba;
				}
			}
			value = valueOrDefault.Fps;
			goto IL_00ba;
		}
		Fps = null;
		Source = 0;
		return;
		IL_00ba:
		Fps = value;
		Source = valueOrDefault.Pid;
	}

	public static double Ease(double shown, double measured)
	{
		if (Math.Abs(measured - shown) > Math.Max(1.0, shown * 0.25))
		{
			return measured;
		}
		return shown + (measured - shown) * 0.5;
	}

	public void MarkRunning(long now)
	{
		_meter.Clear();
		_runningSince = now;
		_sampled = false;
		Fps = null;
		Source = 0;
		State = FpsState.Running;
	}

	public void MarkNoPermission()
	{
		State = FpsState.NeedsPermission;
	}

	public void MarkFailed(bool denied)
	{
		State = (denied ? FpsState.NeedsPermission : FpsState.Unavailable);
	}

	public void MarkStopped()
	{
		if (State != FpsState.Unavailable)
		{
			State = FpsState.Off;
		}
		_meter.Clear();
		Fps = null;
		Source = 0;
	}
}
