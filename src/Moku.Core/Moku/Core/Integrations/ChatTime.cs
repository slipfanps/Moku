using System;

namespace Moku.Core.Integrations;

public static class ChatTime
{
	private static readonly long MinMs = DateTimeOffset.MinValue.ToUnixTimeMilliseconds();

	private static readonly long MaxMs = DateTimeOffset.MaxValue.ToUnixTimeMilliseconds();

	public static DateTimeOffset FromUnixMilliseconds(long ms, DateTimeOffset fallback)
	{
		if (ms >= MinMs && ms <= MaxMs)
		{
			return DateTimeOffset.FromUnixTimeMilliseconds(ms);
		}
		return fallback;
	}
}
