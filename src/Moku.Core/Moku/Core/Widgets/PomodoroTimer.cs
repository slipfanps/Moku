using System;

namespace Moku.Core.Widgets;

public sealed class PomodoroTimer
{
	private double _endsAt;

	private double _remainingWhenPaused;

	public const int MinMinutes = 1;

	public const int MaxMinutes = 180;

	public TimerPhase Phase { get; private set; }

	public bool IsPaused { get; private set; }

	public int FocusSeconds { get; set; } = 1500;

	public int BreakSeconds { get; set; } = 300;

	public int CompletedFocusSessions { get; private set; }

	public bool IsRunning
	{
		get
		{
			if (Phase != 0)
			{
				return !IsPaused;
			}
			return false;
		}
	}

	public bool IsActive => Phase != TimerPhase.Idle;

	public int PhaseSeconds
	{
		get
		{
			if (Phase != TimerPhase.Break)
			{
				return FocusSeconds;
			}
			return BreakSeconds;
		}
	}

	public void Start(double now, TimerPhase phase = TimerPhase.Focus)
	{
		Phase = phase;
		IsPaused = false;
		_endsAt = now + (double)PhaseSeconds;
	}

	public void Pause(double now)
	{
		if (IsRunning)
		{
			_remainingWhenPaused = Math.Max(0.0, _endsAt - now);
			IsPaused = true;
		}
	}

	public void Resume(double now)
	{
		if (Phase != 0 && IsPaused)
		{
			IsPaused = false;
			_endsAt = now + _remainingWhenPaused;
		}
	}

	public void Toggle(double now)
	{
		if (Phase == TimerPhase.Idle)
		{
			Start(now);
		}
		else if (IsPaused)
		{
			Resume(now);
		}
		else
		{
			Pause(now);
		}
	}

	public void Reset()
	{
		Phase = TimerPhase.Idle;
		IsPaused = false;
		CompletedFocusSessions = 0;
	}

	public double Remaining(double now)
	{
		if (Phase == TimerPhase.Idle)
		{
			return FocusSeconds;
		}
		if (IsPaused)
		{
			return _remainingWhenPaused;
		}
		return Math.Max(0.0, _endsAt - now);
	}

	public float Progress(double now)
	{
		if (PhaseSeconds > 0)
		{
			return 1f - (float)(Remaining(now) / (double)PhaseSeconds);
		}
		return 1f;
	}

	public TimerPhase? Tick(double now)
	{
		if (!IsRunning || now < _endsAt)
		{
			return null;
		}
		TimerPhase phase = Phase;
		if (phase == TimerPhase.Focus)
		{
			CompletedFocusSessions++;
			Start(now, TimerPhase.Break);
		}
		else
		{
			Phase = TimerPhase.Idle;
		}
		return phase;
	}

	public static int StepMinutes(int minutes, bool longer)
	{
		minutes = Math.Clamp(minutes, 1, 180);
		if (longer)
		{
			int num = ((minutes < 10) ? 1 : ((minutes < 60) ? 5 : 15));
			return Math.Min(180, (minutes / num + 1) * num);
		}
		int num2 = ((minutes <= 10) ? 1 : ((minutes <= 60) ? 5 : 15));
		int val = ((minutes % num2 == 0) ? (minutes - num2) : (minutes - minutes % num2));
		return Math.Max(1, val);
	}

	public static string Format(double seconds)
	{
		int num = (int)Math.Ceiling(Math.Max(0.0, seconds));
		return $"{num / 60:00}:{num % 60:00}";
	}
}
