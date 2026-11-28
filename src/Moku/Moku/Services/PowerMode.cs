using System;
using System.Linq;
using System.Runtime.InteropServices;

namespace Moku.Services;

internal static class PowerMode
{
	private static readonly Guid Balanced = Guid.Empty;

	private static readonly Guid BetterBattery = new Guid("961cc777-2547-f6f2-7d9d-e2a3f5ca9b56");

	private static readonly Guid BetterPerformance = new Guid("3af9b8d9-7c97-431d-ad78-34a8bfea439f");

	private static readonly Guid BestPerformance = new Guid("ded574b5-45a0-4f42-8737-46345c09c238");

	private static readonly (Guid Id, string Name)[] Modes = new(Guid, string)[4]
	{
		(BetterBattery, "Best power efficiency"),
		(Balanced, "Balanced"),
		(BetterPerformance, "Better performance"),
		(BestPerformance, "Best performance")
	};

	public static readonly (string Name, string Label)[] Chips = new(string, string)[3]
	{
		("Best power efficiency", "Battery"),
		("Balanced", "Balanced"),
		("Best performance", "Performance")
	};

	public static string? Current()
	{
		try
		{
			if (PowerGetActualOverlayScheme(out var id) != 0)
			{
				return null;
			}
			return Modes.FirstOrDefault(((Guid Id, string Name) m) => m.Id == id).Name ?? "Balanced";
		}
		catch (Exception ex) when (((ex is DllNotFoundException || ex is EntryPointNotFoundException) ? 1 : 0) != 0)
		{
			return null;
		}
	}

	public static string? Cycle()
	{
		try
		{
			if (PowerGetActualOverlayScheme(out var id) != 0)
			{
				return null;
			}
			int val = Array.FindIndex(Modes, ((Guid Id, string Name) m) => m.Id == id);
			for (int i = 1; i <= Modes.Length; i++)
			{
				(Guid, string) tuple = Modes[(Math.Max(val, 0) + i) % Modes.Length];
				var (scheme, _) = tuple;
				if (PowerSetActiveOverlayScheme(ref scheme) == 0)
				{
					return tuple.Item2;
				}
			}
			return null;
		}
		catch (Exception ex) when (((ex is DllNotFoundException || ex is EntryPointNotFoundException) ? 1 : 0) != 0)
		{
			return null;
		}
	}

	public static bool Set(string name)
	{
		try
		{
			(Guid, string) tuple = Modes.FirstOrDefault(((Guid Id, string Name) m) => m.Name == name);
			if (tuple.Item2 == null)
			{
				return false;
			}
			var (scheme, _) = tuple;
			return PowerSetActiveOverlayScheme(ref scheme) == 0;
		}
		catch (Exception ex) when (((ex is DllNotFoundException || ex is EntryPointNotFoundException) ? 1 : 0) != 0)
		{
			return false;
		}
	}

	[DllImport("powrprof.dll")]
	private static extern uint PowerGetActualOverlayScheme(out Guid scheme);

	[DllImport("powrprof.dll")]
	private static extern uint PowerSetActiveOverlayScheme(ref Guid scheme);
}
