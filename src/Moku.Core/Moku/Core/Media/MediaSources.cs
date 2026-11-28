using System;
using System.Collections.Generic;
using System.Linq;

namespace Moku.Core.Media;

public static class MediaSources
{
	public const string All = "all";

	public const string Only = "only";

	public const string Except = "except";

	private static readonly Dictionary<string, string> KnownNames = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		["chrome"] = "Google Chrome",
		["msedge"] = "Microsoft Edge",
		["308046b0af4a39cb"] = "Firefox",
		["opera"] = "Opera",
		["brave"] = "Brave",
		["vlc"] = "VLC",
		["foobar2000"] = "foobar2000",
		["microsoft.zunemusic"] = "Media Player",
		["microsoft.zunevideo"] = "Movies & TV",
		["applemusic"] = "Apple Music"
	};

	public static string Mode(string? value)
	{
		if ((!(value == "only") && !(value == "except")) || 1 == 0)
		{
			return "all";
		}
		return value;
	}

	public static bool Allows(string mode, IReadOnlyCollection<string> apps, string appId)
	{
		bool flag = apps.Any((string a) => Key(a) == Key(appId));
		string text = Mode(mode);
		if (!(text == "only"))
		{
			if (text == "except")
			{
				return !flag;
			}
			return true;
		}
		return apps.Count == 0 || flag;
	}

	public static string Key(string appId)
	{
		string text = appId.Trim().ToLowerInvariant();
		if (!text.EndsWith(".exe", StringComparison.Ordinal))
		{
			return text;
		}
		string text2 = text;
		return text2.Substring(0, text2.Length - 4);
	}

	public static string Name(string appId)
	{
		string text = Key(appId);
		if (text.Length == 0)
		{
			return "";
		}
		string key = text.Split('!')[0].Split('_')[0];
		if (KnownNames.TryGetValue(text, out string value) || KnownNames.TryGetValue(key, out value))
		{
			return value;
		}
		string text2 = appId.Trim().Split('!')[0].Split('_')[0];
		if (text2.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
		{
			string text3 = text2;
			return Capitalize(text3.Substring(0, text3.Length - 4));
		}
		int num = text2.LastIndexOf('.');
		return Capitalize((num >= 0 && num < text2.Length - 1) ? text2.Substring(num + 1) : text2);
	}

	private static string Capitalize(string name)
	{
		if (name.Length != 0)
		{
			return char.ToUpperInvariant(name[0]) + name.Substring(1);
		}
		return name;
	}
}
