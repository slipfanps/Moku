using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace Moku.Core.Widgets;

public static class WatchLists
{
	public const int MaxCurrencies = 3;

	public const int MaxSites = 3;

	public const int MaxCities = 3;

	public static (string Base, IReadOnlyList<string> Targets) ParseCurrencies(string? text)
	{
		List<string> codes = (from c in Split(text?.Replace(':', ','))
			select c.ToUpperInvariant()).Where(IsCurrencyCode).ToList();
		if (codes.Count == 0)
		{
			return (Base: "USD", Targets: Array.Empty<string>());
		}
		string item = codes[0];
		List<string> list = new List<string>();
		list.AddRange((from c in codes.Skip(1)
			where c != codes[0]
			select c).Distinct().Take(3));
		return (Base: item, Targets: new _003C_003Ez__ReadOnlyList<string>(list));
	}

	public static string FormatCurrencies(string @base, IReadOnlyList<string> targets)
	{
		if (targets.Count != 0)
		{
			return @base + ": " + string.Join(", ", targets);
		}
		return @base;
	}

	private static bool IsCurrencyCode(string code)
	{
		if (code.Length == 3)
		{
			return code.All(char.IsAsciiLetter);
		}
		return false;
	}

	public static IReadOnlyList<Uri> ParseSites(string? text)
	{
		List<Uri> list = new List<Uri>();
		foreach (string item in Split(text))
		{
			if (Uri.TryCreate(item.Contains("://", StringComparison.Ordinal) ? item : ("https://" + item), UriKind.Absolute, out Uri uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) && uri.Host.Contains('.') && list.All((Uri s) => s != uri))
			{
				list.Add(uri);
			}
			if (list.Count == 3)
			{
				break;
			}
		}
		return list;
	}

	public static string ShortName(Uri site)
	{
		if (!site.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
		{
			return site.Host;
		}
		return site.Host.Substring(4);
	}

	public static IReadOnlyList<ClockCity> Cities(IEnumerable<string?> names, TimeSpan localOffset)
	{
		List<ClockCity> list = new List<ClockCity>();
		foreach (string name in names)
		{
			if (!string.IsNullOrWhiteSpace(name))
			{
				ClockCity clockCity = WorldClock.Cities.FirstOrDefault((ClockCity c) => string.Equals(c.City, name.Trim(), StringComparison.OrdinalIgnoreCase));
				if ((object)clockCity != null && !list.Contains(clockCity))
				{
					list.Add(clockCity);
				}
				if (list.Count == 3)
				{
					break;
				}
			}
		}
		if (list.Count <= 0)
		{
			int num = 1;
			List<ClockCity> list2 = new List<ClockCity>(num);
			CollectionsMarshal.SetCount(list2, num);
			CollectionsMarshal.AsSpan(list2)[0] = WorldClock.DefaultCity(localOffset);
			return list2;
		}
		return list;
	}

	private static IEnumerable<string> Split(string? text)
	{
		return (text ?? "").Split(new char[6] { ',', ';', ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
	}
}
