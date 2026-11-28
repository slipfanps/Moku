using System;

namespace Moku.Core.Media;

public readonly record struct TimelineReport(TimeSpan Position, TimeSpan Duration, DateTimeOffset? Stamp, bool IsPlaying, double Rate = 1.0)
{
	public bool SamePlaceAs(TimelineReport other)
	{
		if (Position == other.Position && Duration == other.Duration)
		{
			DateTimeOffset? stamp = Stamp;
			DateTimeOffset? stamp2 = other.Stamp;
			if (stamp.HasValue != stamp2.HasValue)
			{
				return false;
			}
			if (!stamp.HasValue)
			{
				return true;
			}
			return stamp.GetValueOrDefault() == stamp2.GetValueOrDefault();
		}
		return false;
	}
}
