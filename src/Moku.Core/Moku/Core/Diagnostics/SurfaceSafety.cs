using System;
using System.Collections.Generic;
using System.Linq;

namespace Moku.Core.Diagnostics;

public static class SurfaceSafety
{
	public sealed record StartResult(string Surface, SurfaceSafetyState State, bool Reverted);

	public const string SafeSurface = "black";

	public static readonly TimeSpan TrialLength = TimeSpan.FromSeconds(20L);

	public static readonly TimeSpan CrashWindow = TimeSpan.FromMinutes(5L);

	public const int CrashesBeforeRevert = 2;

	public static readonly TimeSpan HealthyRun = TimeSpan.FromMinutes(3L);

	public static readonly TimeSpan StampEvery = TimeSpan.FromMinutes(1L);

	public static bool IsSeeThrough(string surface)
	{
		switch (surface)
		{
		case "glass":
		case "candyglass":
		case "acrylic":
			return true;
		default:
			return false;
		}
	}

	public static StartResult Start(SurfaceSafetyState state, string surface, DateTimeOffset now)
	{
		if (!IsSeeThrough(surface))
		{
			return new StartResult(surface, state with
			{
				TrialSurface = "",
				TrialStartedAt = null,
				RunningSince = null,
				LastAliveAt = null,
				Crashes = Array.Empty<DateTimeOffset>()
			}, Reverted: false);
		}
		bool num = state.TrialSurface.Length > 0;
		bool flag = DiedYoung(state);
		List<DateTimeOffset> list = state.Crashes.Where((DateTimeOffset t) => t <= now && now - t <= CrashWindow).ToList();
		if (num || flag)
		{
			list.Add(now);
		}
		if (num || list.Count >= 2)
		{
			return new StartResult("black", new SurfaceSafetyState
			{
				RevertedFrom = surface
			}, Reverted: true);
		}
		return new StartResult(surface, state with
		{
			TrialSurface = "",
			TrialStartedAt = null,
			RunningSince = now,
			LastAliveAt = null,
			Crashes = list
		}, Reverted: false);
	}

	public static SurfaceSafetyState BeginTrial(SurfaceSafetyState state, string surface, DateTimeOffset now)
	{
		if (!IsSeeThrough(surface))
		{
			return state with
			{
				TrialSurface = "",
				TrialStartedAt = null,
				RunningSince = null,
				LastAliveAt = null,
				Crashes = Array.Empty<DateTimeOffset>()
			};
		}
		return state with
		{
			TrialSurface = surface,
			TrialStartedAt = now,
			RunningSince = (state.RunningSince ?? now),
			RevertedFrom = ""
		};
	}

	public static SurfaceSafetyState Tick(SurfaceSafetyState state, DateTimeOffset now)
	{
		if (state.TrialSurface.Length == 0)
		{
			return state;
		}
		DateTimeOffset? trialStartedAt = state.TrialStartedAt;
		if (trialStartedAt.HasValue)
		{
			DateTimeOffset valueOrDefault = trialStartedAt.GetValueOrDefault();
			if (now >= valueOrDefault && now - valueOrDefault < TrialLength)
			{
				return state;
			}
		}
		return state with
		{
			TrialSurface = "",
			TrialStartedAt = null
		};
	}

	public static SurfaceSafetyState Alive(SurfaceSafetyState state, DateTimeOffset now)
	{
		if (!state.RunningSince.HasValue)
		{
			return state;
		}
		DateTimeOffset? lastAliveAt = state.LastAliveAt;
		if (lastAliveAt.HasValue)
		{
			DateTimeOffset valueOrDefault = lastAliveAt.GetValueOrDefault();
			if (now >= valueOrDefault && now - valueOrDefault < StampEvery)
			{
				return state;
			}
		}
		return state with
		{
			LastAliveAt = now
		};
	}

	private static bool DiedYoung(SurfaceSafetyState state)
	{
		DateTimeOffset? runningSince = state.RunningSince;
		if (runningSince.HasValue)
		{
			DateTimeOffset valueOrDefault = runningSince.GetValueOrDefault();
			return (state.LastAliveAt ?? valueOrDefault) - valueOrDefault < HealthyRun;
		}
		return false;
	}

	public static SurfaceSafetyState CleanExit(SurfaceSafetyState state)
	{
		return state with
		{
			TrialSurface = "",
			TrialStartedAt = null,
			RunningSince = null,
			LastAliveAt = null
		};
	}

	public static SurfaceSafetyState NoticeShown(SurfaceSafetyState state)
	{
		if (state.RevertedFrom.Length != 0)
		{
			return state with
			{
				RevertedFrom = ""
			};
		}
		return state;
	}
}
