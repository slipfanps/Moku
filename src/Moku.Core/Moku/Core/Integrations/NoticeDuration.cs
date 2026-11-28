using System;

namespace Moku.Core.Integrations;

public static class NoticeDuration
{
	public const int MinSeconds = 2;

	public const int MaxSeconds = 15;

	public const int DefaultSeconds = 7;

	// The default before the reading-time rule; a settings file that still holds it moves to the new
	// default once (see Migrate).
	public const int OldDefaultSeconds = 5;

	// Settings.NotificationTimeRule after Migrate: the Notification time setting is the shortest hold.
	public const int Rule = 1;

	// Reading time, as on the assistant's answer card: a short start, then a little per character
	// (0.06 s is about 17 characters a second, an unhurried reading pace).
	public const float ReadStartSeconds = 1.5f;

	public const float ReadSecondsPerChar = 0.06f;

	// After the pointer leaves a notice it stays at least this long, so it never vanishes the moment
	// the pointer moves off.
	public const float LeaveGraceSeconds = 1.5f;

	public static int Clamp(int seconds)
	{
		return Math.Clamp(seconds, 2, 15);
	}

	public static int Migrate(int seconds, int rule)
	{
		return Clamp((rule < Rule && seconds == OldDefaultSeconds) ? DefaultSeconds : seconds);
	}

	// How long a notice stays (before Keep notices longer): time to read its title and body, never
	// less than floor (the Notification time setting) and never more than 15 s unless floor is.
	public static float ForText(string? title, string? body, float floor)
	{
		return ForChars(ReadableLength(title) + ReadableLength(body), floor);
	}

	public static float ForChars(int chars, float floor)
	{
		float low = (float.IsFinite(floor) ? Math.Max(0f, floor) : DefaultSeconds);
		float read = ReadStartSeconds + ReadSecondsPerChar * (float)Math.Max(0, chars);
		return Math.Clamp(read, low, Math.Max(low, MaxSeconds));
	}

	// Characters a reader goes through: a run of spaces or line breaks counts once, the ends not at all.
	public static int ReadableLength(string? text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return 0;
		}
		int count = 0;
		bool gap = false;
		foreach (char c in text)
		{
			if (char.IsWhiteSpace(c))
			{
				gap = count > 0;
				continue;
			}
			if (gap)
			{
				count++;
				gap = false;
			}
			count++;
		}
		return count;
	}
}
