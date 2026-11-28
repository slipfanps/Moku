using System;
using System.Collections.Generic;

namespace Moku.Core.Media;

public static class AudioSessionMatch
{
	private static readonly (string Id, string Process)[] Aliases = new(string, string)[3]
	{
		("308046b0af4a39cb", "firefox"),
		("microsoft.microsoftedge", "msedge"),
		("thebrowsercompany.arc", "arc")
	};

	public static bool Matches(string appId, string processName, string sessionIdentifier)
	{
		string text = Bare(processName);
		if (text.Length == 0)
		{
			return false;
		}
		string identifier = sessionIdentifier.ToLowerInvariant();
		foreach (string item in ProcessNames(appId))
		{
			if (item == text)
			{
				return true;
			}
		}
		string text2 = PackageFamily(appId);
		if (text2 != null)
		{
			return InPackage(identifier, text2);
		}
		return false;
	}

	private static bool InPackage(string identifier, string family)
	{
		if (identifier.Contains(family, StringComparison.Ordinal))
		{
			return true;
		}
		int num = family.LastIndexOf('_');
		string text = family.Substring(0, num);
		string text2 = family.Substring(num + 1);
		if (text2.Length > 0 && identifier.Contains(text + "_", StringComparison.Ordinal))
		{
			return identifier.Contains("__" + text2, StringComparison.Ordinal);
		}
		return false;
	}

	public static IReadOnlyList<string> ProcessNames(string appId)
	{
		string text = appId.Trim().ToLowerInvariant();
		if (text.Length == 0)
		{
			return Array.Empty<string>();
		}
		List<string> list = new List<string>();
		(string, string)[] aliases = Aliases;
		for (int i = 0; i < aliases.Length; i++)
		{
			var (value, item) = aliases[i];
			if (text.StartsWith(value, StringComparison.Ordinal))
			{
				list.Add(item);
			}
		}
		int num = text.IndexOf('!');
		if (num >= 0)
		{
			list.Add(Bare(text.Substring(num + 1)));
			return list;
		}
		int num2 = text.IndexOf("._crx_", StringComparison.Ordinal);
		if (num2 > 0)
		{
			list.Add(Bare(text.Substring(0, num2)));
			return list;
		}
		list.Add(Bare(text));
		return list;
	}

	public static string? PackageFamily(string appId)
	{
		string text = appId.Trim().ToLowerInvariant();
		int num = text.IndexOf('!');
		if (num <= 0)
		{
			return null;
		}
		string text2 = text.Substring(0, num);
		if (!text2.Contains('_'))
		{
			return null;
		}
		return text2;
	}

	private static string Bare(string name)
	{
		string text = name.Trim().ToLowerInvariant();
		int num = text.LastIndexOfAny(new char[2] { '\\', '/' });
		if (num >= 0)
		{
			text = text.Substring(num + 1);
		}
		if (text.EndsWith(".exe", StringComparison.Ordinal))
		{
			string text2 = text;
			text = text2.Substring(0, text2.Length - 4);
		}
		return text;
	}
}
