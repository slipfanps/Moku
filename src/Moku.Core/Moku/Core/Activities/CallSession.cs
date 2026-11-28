using System;

namespace Moku.Core.Activities;

public sealed class CallSession
{
	private const double DropGraceSeconds = 3.0;

	private double _startedAt;

	private double _lastLiveAt;

	private bool _live;

	public bool InCall { get; private set; }

	public bool MicLive => _live;

	public TimeSpan? LastDuration { get; private set; }

	public void Observe(bool micInUse, double now)
	{
		_live = micInUse;
		if (micInUse)
		{
			if (!InCall)
			{
				InCall = true;
				_startedAt = now;
				LastDuration = null;
			}
			_lastLiveAt = now;
		}
		else if (InCall && !(now - _lastLiveAt < 3.0))
		{
			InCall = false;
			LastDuration = TimeSpan.FromSeconds(Math.Max(0.0, _lastLiveAt - _startedAt));
		}
	}

	public TimeSpan Elapsed(double now)
	{
		if (!InCall)
		{
			return TimeSpan.Zero;
		}
		return TimeSpan.FromSeconds(Math.Max(0.0, now - _startedAt));
	}

	public static string Format(TimeSpan time)
	{
		if (time < TimeSpan.Zero)
		{
			time = TimeSpan.Zero;
		}
		if (time.TotalHours >= 1.0)
		{
			return $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}";
		}
		return $"{time.Minutes}:{time.Seconds:00}";
	}
}
