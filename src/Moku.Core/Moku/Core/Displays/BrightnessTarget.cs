using System;
using System.Collections.Generic;
using System.Linq;

namespace Moku.Core.Displays;

public readonly record struct BrightnessTarget(BrightnessWay Way, string? Screen)
{
	public static readonly BrightnessTarget Nothing = new BrightnessTarget(BrightnessWay.None, null);

	public static BrightnessTarget For(string? wanted, bool hasPanel, string? panelScreen, IReadOnlyCollection<string> monitorScreens)
	{
		if (string.IsNullOrEmpty(wanted))
		{
			if (hasPanel)
			{
				return new BrightnessTarget(BrightnessWay.Panel, panelScreen);
			}
			if (monitorScreens.Count <= 0)
			{
				return Nothing;
			}
			return new BrightnessTarget(BrightnessWay.Monitor, monitorScreens.First());
		}
		if (hasPanel && Same(wanted, panelScreen))
		{
			return new BrightnessTarget(BrightnessWay.Panel, panelScreen);
		}
		string text = monitorScreens.FirstOrDefault((string s) => Same(s, wanted));
		if (text != null)
		{
			return new BrightnessTarget(BrightnessWay.Monitor, text);
		}
		if (hasPanel && panelScreen == null)
		{
			return new BrightnessTarget(BrightnessWay.Panel, null);
		}
		return Nothing;
	}

	private static bool Same(string? a, string? b)
	{
		if (a != null && b != null)
		{
			return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
		}
		return false;
	}
}
