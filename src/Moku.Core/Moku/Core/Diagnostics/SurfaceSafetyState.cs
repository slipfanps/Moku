using System;
using System.Collections.Generic;

namespace Moku.Core.Diagnostics;

public sealed record SurfaceSafetyState
{
	public string TrialSurface { get; set; } = "";

	public DateTimeOffset? TrialStartedAt { get; set; }

	public DateTimeOffset? RunningSince { get; set; }

	public DateTimeOffset? LastAliveAt { get; set; }

	public IReadOnlyList<DateTimeOffset> Crashes { get; set; } = Array.Empty<DateTimeOffset>();

	public string RevertedFrom { get; set; } = "";
}
