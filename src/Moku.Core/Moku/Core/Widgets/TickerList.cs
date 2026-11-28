using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Moku.Core.Widgets;

public static partial class TickerList
{
	public const int MaxSymbols = 20;

	private static readonly char[] Separators = new char[6] { ',', ' ', ';', '\t', '\r', '\n' };

	[GeneratedRegex("^[A-Z0-9^][A-Z0-9.\\-=^]{0,11}([<>][0-9]+(\\.[0-9]+)?)?$")]
	private static partial Regex Token();

	public static IReadOnlyList<string> Split(string text)
	{
		List<string> list = new List<string>();
		string[] array = (text ?? "").Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		foreach (string text2 in array)
		{
			string token = text2.ToUpperInvariant();
			if (!list.Any((string t) => SameSymbol(t, token)))
			{
				list.Add(token);
			}
		}
		return list;
	}

	public static string Add(string text, string typed)
	{
		List<string> list = Split(text).ToList();
		string[] array = (typed ?? "").Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		foreach (string text2 in array)
		{
			if (list.Count >= 20)
			{
				break;
			}
			string token = text2.ToUpperInvariant();
			if (IsValid(token) && !list.Any((string t) => SameSymbol(t, token)))
			{
				list.Add(token);
			}
		}
		return Join(list);
	}

	public static string Remove(string text, string token)
	{
		return Join(from t in Split(text)
			where !string.Equals(t, token, StringComparison.OrdinalIgnoreCase)
			select t);
	}

	public static bool IsValid(string token)
	{
		return Token().IsMatch(token.ToUpperInvariant());
	}

	private static string Join(IEnumerable<string> tokens)
	{
		return string.Join(", ", tokens);
	}

	private static bool SameSymbol(string a, string b)
	{
		return string.Equals(SymbolOf(a), SymbolOf(b), StringComparison.OrdinalIgnoreCase);
	}

	private static string SymbolOf(string token)
	{
		int num = token.IndexOfAny(new char[2] { '<', '>' });
		if (num <= 0)
		{
			return token;
		}
		return token.Substring(0, num);
	}
}
