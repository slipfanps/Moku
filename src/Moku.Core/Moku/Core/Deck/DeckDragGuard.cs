using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Moku.Core.Deck;

public sealed class DeckDragGuard(Action<string> release, Func<TimeSpan, Action, IDisposable> schedule)
{
	public static readonly TimeSpan MaxIdle = TimeSpan.FromSeconds(20L);

	private readonly object _gate = new object();

	private readonly HashSet<string> _held = new HashSet<string>(StringComparer.Ordinal);

	private IDisposable? _timer;

	private int _generation;

	private long _lastActivityTicks;

	public void Pressed(string button)
	{
		lock (_gate)
		{
			_held.Add(button);
			_lastActivityTicks = Stopwatch.GetTimestamp();
			if (_timer == null)
			{
				ArmTimer(MaxIdle);
			}
		}
	}

	public void Released(string button)
	{
		lock (_gate)
		{
			_held.Remove(button);
			if (_held.Count == 0)
			{
				StopTimer();
			}
		}
	}

	public void Moved()
	{
		lock (_gate)
		{
			if (_held.Count > 0)
			{
				_lastActivityTicks = Stopwatch.GetTimestamp();
			}
		}
	}

	public void ReleaseAll()
	{
		string[] held;
		lock (_gate)
		{
			if (_held.Count == 0)
			{
				StopTimer();
				return;
			}
			held = new string[_held.Count];
			_held.CopyTo(held);
			_held.Clear();
			StopTimer();
		}
		foreach (string item in held)
		{
			release(item);
		}
	}

	private void StopTimer()
	{
		_generation++;
		_timer?.Dispose();
		_timer = null;
	}

	private void ArmTimer(TimeSpan delay)
	{
		StopTimer();
		int generation = _generation;
		_timer = schedule(delay, delegate
		{
			Expire(generation);
		});
	}

	private void Expire(int generation)
	{
		lock (_gate)
		{
			if (generation != _generation)
			{
				return;
			}
			TimeSpan elapsed = Stopwatch.GetElapsedTime(_lastActivityTicks);
			if (elapsed < MaxIdle)
			{
				ArmTimer(MaxIdle - elapsed);
				return;
			}
		}
		ReleaseAll();
	}
}
