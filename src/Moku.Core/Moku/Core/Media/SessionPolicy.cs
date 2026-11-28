using System;
using System.Collections.Generic;

namespace Moku.Core.Media;

public static class SessionPolicy
{
	public static int Choose(IReadOnlyList<SessionFacts> sessions, string currentId, string lastPlayingId)
	{
		if (sessions.Count == 0)
		{
			return -1;
		}
		int num = IndexOfBest(sessions, currentId, (SessionFacts s) => s.State == PlaybackState.Playing);
		if (num >= 0)
		{
			return num;
		}
		for (int i = 0; i < sessions.Count; i++)
		{
			if (sessions[i].Id == lastPlayingId && !sessions[i].IsFinished)
			{
				return i;
			}
		}
		int num2 = -1;
		for (int j = 0; j < sessions.Count; j++)
		{
			if (!sessions[j].IsFinished && (num2 < 0 || sessions[j].Weight > sessions[num2].Weight))
			{
				num2 = j;
			}
		}
		if (num2 >= 0)
		{
			return num2;
		}
		int num3 = IndexOfBest(sessions, currentId, (SessionFacts _) => true);
		if (num3 < 0)
		{
			return 0;
		}
		return num3;
	}

	private static int IndexOfBest(IReadOnlyList<SessionFacts> sessions, string currentId, Func<SessionFacts, bool> fits)
	{
		int num = -1;
		for (int i = 0; i < sessions.Count; i++)
		{
			if (fits(sessions[i]))
			{
				if (sessions[i].Id == currentId)
				{
					return i;
				}
				if (num < 0)
				{
					num = i;
				}
			}
		}
		return num;
	}
}
