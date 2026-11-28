using System;

namespace Moku;

public sealed record RatingMemory
{
	public int DaysOfUse { get; set; }

	public DateOnly? LastDayOfUse { get; set; }

	public int FilesSentToPhone { get; set; }

	public int IslandOpens { get; set; }

	public string LastPromptedVersion { get; set; } = "";

	public DateTimeOffset? LastPromptedAt { get; set; }

	public bool HasRated { get; set; }
}
