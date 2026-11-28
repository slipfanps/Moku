using System;

namespace Moku.Core.Store;

public readonly record struct UsageDays(int Count, DateOnly? LastDay)
{
	public static readonly UsageDays Empty = new UsageDays(0, null);

	public UsageDays Record(DateOnly today)
	{
		DateOnly? lastDay = LastDay;
		if (lastDay.HasValue)
		{
			DateOnly valueOrDefault = lastDay.GetValueOrDefault();
			if (today <= valueOrDefault)
			{
				return this;
			}
		}
		return new UsageDays(Math.Max(0, Count) + 1, today);
	}

	public UsageDays Record(DateTimeOffset now)
	{
		return Record(DateOnly.FromDateTime(now.DateTime));
	}
}
