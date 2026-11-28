using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Moku.Services;

public sealed record RatesSnapshot(string Base, IReadOnlyList<RateLine> Lines, DateOnly? Day, string Note = "")
{
	public static readonly RatesSnapshot Empty = new RatesSnapshot("USD", Array.Empty<RateLine>(), null);

	public double? Rate(string from, string to)
	{
		if (from == to)
		{
			return 1.0;
		}
		double? num = Against(from);
		if (num.HasValue)
		{
			double valueOrDefault = num.GetValueOrDefault();
			num = Against(to);
			if (num.HasValue)
			{
				double valueOrDefault2 = num.GetValueOrDefault();
				if (valueOrDefault > 0.0)
				{
					return valueOrDefault2 / valueOrDefault;
				}
			}
		}
		return null;
		double? Against(string code)
		{
			if (!(code == Base))
			{
				return Lines.FirstOrDefault((RateLine l) => l.Code == code)?.Rate;
			}
			return 1.0;
		}
	}

	[CompilerGenerated]
	private RatesSnapshot(RatesSnapshot original)
	{
		Base = original.Base;
		Lines = original.Lines;
		Day = original.Day;
		Note = original.Note;
	}
}
