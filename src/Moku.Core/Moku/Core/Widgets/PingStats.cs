using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;

namespace Moku.Core.Widgets;

public sealed record PingStats(IReadOnlyList<double?> Samples)
{
	public bool HasData => Samples.Count > 0;

	public double? Last
	{
		get
		{
			if (Samples.Count <= 0)
			{
				return null;
			}
			IReadOnlyList<double?> samples = Samples;
			return samples[samples.Count - 1];
		}
	}

	private IEnumerable<double> Answered => from s in Samples
		where s.HasValue
		select s.Value;

	public double? Average
	{
		get
		{
			if (!Answered.Any())
			{
				return null;
			}
			return Answered.Average();
		}
	}

	public double? Jitter
	{
		get
		{
			double[] array = Answered.ToArray();
			if (array.Length < 2)
			{
				return null;
			}
			double num = 0.0;
			for (int i = 1; i < array.Length; i++)
			{
				num += Math.Abs(array[i] - array[i - 1]);
			}
			return num / (double)(array.Length - 1);
		}
	}

	public double Loss
	{
		get
		{
			if (Samples.Count != 0)
			{
				return 100.0 * (double)Samples.Count((double? s) => !s.HasValue) / (double)Samples.Count;
			}
			return 0.0;
		}
	}

	public PingQuality Quality
	{
		get
		{
			double? last = Last;
			if (last.HasValue)
			{
				double valueOrDefault = last.GetValueOrDefault();
				if (!(Loss >= 5.0) && !(valueOrDefault >= 100.0))
				{
					if (!(valueOrDefault >= 50.0))
					{
						return PingQuality.Good;
					}
					return PingQuality.Fair;
				}
				return PingQuality.Bad;
			}
			return PingQuality.Lost;
		}
	}

	public const int Window = 30;

	public static readonly PingStats Empty = new PingStats(Array.Empty<double?>());

	public PingStats Add(double? milliseconds)
	{
		List<double?> list = new List<double?>();
		list.AddRange(Samples.Skip(Math.Max(0, Samples.Count + 1 - 30)));
		list.Add(milliseconds);
		return new PingStats(new _003C_003Ez__ReadOnlyList<double?>(list));
	}

	[CompilerGenerated]
	private bool PrintMembers(StringBuilder builder)
	{
		RuntimeHelpers.EnsureSufficientExecutionStack();
		builder.Append("Samples = ");
		builder.Append(Samples);
		builder.Append(", HasData = ");
		builder.Append(HasData.ToString());
		builder.Append(", Last = ");
		builder.Append(Last.ToString());
		builder.Append(", Average = ");
		builder.Append(Average.ToString());
		builder.Append(", Jitter = ");
		builder.Append(Jitter.ToString());
		builder.Append(", Loss = ");
		builder.Append(Loss.ToString());
		builder.Append(", Quality = ");
		builder.Append(Quality.ToString());
		return true;
	}

	[CompilerGenerated]
	private PingStats(PingStats original)
	{
		Samples = original.Samples;
	}
}
