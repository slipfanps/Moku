using System;

namespace Moku.Core.Store;

public static class RatingPromptPolicy
{
	public const int MinDaysOfUse = 5;

	public const int FilesSentForWin = 5;

	public const int IslandOpensForWin = 20;

	public static readonly TimeSpan MinGap = TimeSpan.FromDays(90);

	public static bool ShouldPrompt(RatingPromptFacts facts, DateTimeOffset now)
	{
		return Decide(facts, now) == RatingPromptDecision.Show;
	}

	public static RatingPromptDecision Decide(RatingPromptFacts facts, DateTimeOffset now)
	{
		if (facts.HasRated)
		{
			return RatingPromptDecision.AlreadyRated;
		}
		if (string.IsNullOrWhiteSpace(facts.AppVersion))
		{
			return RatingPromptDecision.UnknownVersion;
		}
		if (IsSameVersion(facts.AppVersion, facts.LastPromptedVersion))
		{
			return RatingPromptDecision.SameVersion;
		}
		DateTimeOffset? lastPromptedAt = facts.LastPromptedAt;
		if (lastPromptedAt.HasValue)
		{
			DateTimeOffset valueOrDefault = lastPromptedAt.GetValueOrDefault();
			if (now - valueOrDefault < MinGap)
			{
				return RatingPromptDecision.TooSoon;
			}
		}
		if (facts.DaysOfUse < 5)
		{
			return RatingPromptDecision.TooFewDays;
		}
		if (facts.Win == RatingWin.None)
		{
			return RatingPromptDecision.NoWin;
		}
		if (!facts.IsIdle)
		{
			return RatingPromptDecision.Busy;
		}
		return RatingPromptDecision.Show;
	}

	public static RatingWin FileSent(int totalSent)
	{
		if (totalSent < 5)
		{
			return RatingWin.None;
		}
		return RatingWin.FilesSentToPhone;
	}

	public static RatingWin IslandOpened(int totalOpens)
	{
		if (totalOpens < 20)
		{
			return RatingWin.None;
		}
		return RatingWin.IslandOpens;
	}

	private static bool IsSameVersion(string current, string? last)
	{
		if (string.IsNullOrWhiteSpace(last))
		{
			return false;
		}
		string text = current.Trim();
		string text2 = last.Trim();
		if (Version.TryParse(text, out Version result) && Version.TryParse(text2, out Version result2))
		{
			return Normal(result) == Normal(result2);
		}
		return string.Equals(text, text2, StringComparison.OrdinalIgnoreCase);
	}

	private static Version Normal(Version v)
	{
		return new Version(v.Major, v.Minor, Math.Max(0, v.Build), Math.Max(0, v.Revision));
	}
}
