using System;
using System.Runtime.CompilerServices;
using System.Text;

namespace Moku.Core.Media;

public readonly record struct MediaTimeline(TimeSpan Position, TimeSpan Duration, DateTimeOffset LastUpdated, bool IsPlaying, double Rate = 1.0)
{
	public bool HasDuration => Duration > TimeSpan.Zero;

	private double SaneRate
	{
		get
		{
			if (!double.IsFinite(Rate) || !(Rate >= 0.0))
			{
				return 1.0;
			}
			return Rate;
		}
	}

	public static readonly MediaTimeline Empty = new MediaTimeline(TimeSpan.Zero, TimeSpan.Zero, DateTimeOffset.MinValue, IsPlaying: false);

	public TimeSpan PositionAt(DateTimeOffset now)
	{
		TimeSpan timeSpan = Position;
		if (IsPlaying)
		{
			TimeSpan timeSpan2 = now - LastUpdated;
			if (timeSpan2 > TimeSpan.Zero)
			{
				timeSpan += timeSpan2 * SaneRate;
			}
		}
		if (HasDuration && timeSpan > Duration)
		{
			timeSpan = Duration;
		}
		if (timeSpan < TimeSpan.Zero)
		{
			timeSpan = TimeSpan.Zero;
		}
		return timeSpan;
	}

	public static MediaTimeline Follow(MediaTimeline shown, TimelineReport? last, TimelineReport report, DateTimeOffset now)
	{
		if (last.HasValue)
		{
			TimelineReport valueOrDefault = last.GetValueOrDefault();
			if (report.SamePlaceAs(valueOrDefault))
			{
				if (shown.IsPlaying == report.IsPlaying && shown.Rate.Equals(report.Rate))
				{
					return shown;
				}
				return new MediaTimeline(shown.PositionAt(now), report.Duration, now, report.IsPlaying, report.Rate);
			}
		}
		return new MediaTimeline(report.Position, report.Duration, report.Stamp ?? now, report.IsPlaying, report.Rate);
	}

	public double ProgressAt(DateTimeOffset now)
	{
		if (!HasDuration)
		{
			return 0.0;
		}
		return Math.Clamp(PositionAt(now) / Duration, 0.0, 1.0);
	}

	public static string FormatClock(TimeSpan time)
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

	[CompilerGenerated]
	private bool PrintMembers(StringBuilder builder)
	{
		builder.Append("Position = ");
		builder.Append(Position.ToString());
		builder.Append(", Duration = ");
		builder.Append(Duration.ToString());
		builder.Append(", LastUpdated = ");
		builder.Append(LastUpdated.ToString());
		builder.Append(", IsPlaying = ");
		builder.Append(IsPlaying.ToString());
		builder.Append(", Rate = ");
		builder.Append(Rate.ToString());
		builder.Append(", HasDuration = ");
		builder.Append(HasDuration.ToString());
		return true;
	}
}
