using System;
using System.Collections.Generic;
using System.Linq;
using Moku.Core.Performance;
using Moku.Core.Rules;

namespace Moku;

/// <summary>
/// The automatic resource saver ("Auto mode for games"): on by default. When a game or anything else
/// keeps the GPU or CPU busy, Moku steps down to Saver or Minimal by itself and comes back afterwards.
/// </summary>
public sealed record ResourceSaverSettings
{
	public static readonly ResourceSaverSettings Default = new ResourceSaverSettings();

	public bool Auto { get; set; } = true;

	/// <summary>"gentle", "balanced" or "aggressive" (see <see cref="SaverKeys"/>).</summary>
	public string Aggressiveness { get; set; } = SaverKeys.Balanced;

	/// <summary>Also save on battery (Saver unplugged, Minimal on a low battery or with Energy saver on).</summary>
	public bool SaveOnBattery { get; set; } = true;

	/// <summary>Process names that never trigger saving while they are in front.</summary>
	public IReadOnlyList<string> Exceptions { get; set; } = Array.Empty<string>();

	public ResourceSaverSettings Normalized()
	{
		return this with
		{
			Aggressiveness = SaverKeys.KeyOf(SaverKeys.Parse(Aggressiveness)),
			Exceptions = (Exceptions ?? Array.Empty<string>())
				.Select(AppRules.NormalizeProcess)
				.Where(e => e.Length > 0)
				.Distinct(StringComparer.OrdinalIgnoreCase)
				.ToArray()
		};
	}
}
