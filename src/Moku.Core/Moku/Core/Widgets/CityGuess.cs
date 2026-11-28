using System;
using System.Collections.Generic;
using System.Linq;

namespace Moku.Core.Widgets;

public static class CityGuess
{
	private static readonly Dictionary<string, string> Renamed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
	{
		["Calcutta"] = "Kolkata",
		["Saigon"] = "Ho Chi Minh City",
		["Katmandu"] = "Kathmandu",
		["Rangoon"] = "Yangon",
		["Kiev"] = "Kyiv",
		["Ulan Bator"] = "Ulaanbaatar",
		["Godthab"] = "Nuuk",
		["Asmera"] = "Asmara",
		["Dacca"] = "Dhaka"
	};

	public static string? FromTimeZone(string ianaId, string country)
	{
		if (string.IsNullOrWhiteSpace(ianaId))
		{
			return null;
		}
		string[] array = ianaId.Split('/');
		bool flag = array.Length < 2;
		if (!flag)
		{
			bool flag2;
			switch (array[0])
			{
			case "Brazil":
			case "Canada":
			case "Mexico":
			case "Etc":
			case "SystemV":
			case "US":
			case "Chile":
				flag2 = true;
				break;
			default:
				flag2 = false;
				break;
			}
			flag = flag2;
		}
		if (flag)
		{
			return null;
		}
		string text = array[^1].Replace('_', ' ').Trim();
		if (text.Length == 0 || text.Any(char.IsDigit))
		{
			return null;
		}
		text = Renamed.GetValueOrDefault(text, text);
		if (!string.IsNullOrWhiteSpace(country))
		{
			return text + ", " + country.Trim();
		}
		return text;
	}
}
