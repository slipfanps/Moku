using System;
using System.Collections.Generic;
using System.Globalization;

namespace Moku.Core.Widgets;

public sealed record PriceAlert(string Symbol, bool Above, double Level)
{
	public static (IReadOnlyList<PriceAlert> Alerts, string Symbols) Parse(string text)
	{
		List<PriceAlert> list = new List<PriceAlert>();
		List<string> list2 = new List<string>();
		string[] array = text.Split(new char[3] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		foreach (string text2 in array)
		{
			int num = text2.IndexOfAny(new char[2] { '>', '<' });
			if (num <= 0)
			{
				list2.Add(text2.ToUpperInvariant());
				continue;
			}
			string text3 = text2.Substring(0, num).ToUpperInvariant();
			list2.Add(text3);
			if (double.TryParse(text2.Substring(num + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out var result) && result > 0.0)
			{
				list.Add(new PriceAlert(text3, text2[num] == '>', result));
			}
		}
		return (Alerts: list, Symbols: string.Join(", ", list2));
	}

	public bool IsTriggered(Quote quote)
	{
		if (string.Equals(Key(quote.Symbol), Symbol, StringComparison.OrdinalIgnoreCase))
		{
			if (!Above)
			{
				return quote.Price <= Level;
			}
			return quote.Price >= Level;
		}
		return false;
	}

	public static string Key(string quoteSymbol)
	{
		if (!quoteSymbol.EndsWith("=X", StringComparison.Ordinal))
		{
			return quoteSymbol;
		}
		return quoteSymbol.Substring(0, quoteSymbol.Length - 2);
	}

	public string Describe(Quote quote)
	{
		return $"{Key(quote.Symbol)} is {(Above ? "above" : "below")} {Ticker.FormatPrice(Level)}: now {Ticker.FormatPrice(quote.Price)}";
	}
}
