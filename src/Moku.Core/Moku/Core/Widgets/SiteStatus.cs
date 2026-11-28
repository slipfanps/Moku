using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Moku.Core.Widgets;

public sealed record SiteStatus(Uri Site, IReadOnlyList<SiteCheck> Checks)
{
	public SiteCheck? Last
	{
		get
		{
			if (Checks.Count <= 0)
			{
				return null;
			}
			IReadOnlyList<SiteCheck> checks = Checks;
			return checks[checks.Count - 1];
		}
	}

	public double? Uptime
	{
		get
		{
			if (Checks.Count != 0)
			{
				return 100.0 * (double)Checks.Count((SiteCheck c) => c.Up) / (double)Checks.Count;
			}
			return null;
		}
	}

	public const int Window = 60;

	public SiteStatus Add(SiteCheck check)
	{
		return this with
		{
			Checks = [.. Checks.Skip(Math.Max(0, Checks.Count + 1 - 60)), check]
		};
	}
}
