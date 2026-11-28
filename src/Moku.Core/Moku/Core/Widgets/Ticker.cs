using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace Moku.Core.Widgets;

public static class Ticker
{
	public readonly record struct FetchPlan(IReadOnlyList<string> Crypto, IReadOnlyList<string> Yahoo);

	private static readonly Dictionary<string, string> CoinIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
	{
		["BTC"] = "bitcoin",
		["ETH"] = "ethereum",
		["SOL"] = "solana",
		["BNB"] = "binancecoin",
		["XRP"] = "ripple",
		["ADA"] = "cardano",
		["DOGE"] = "dogecoin",
		["LTC"] = "litecoin",
		["DOT"] = "polkadot",
		["AVAX"] = "avalanche-2",
		["LINK"] = "chainlink",
		["MATIC"] = "matic-network",
		["TON"] = "the-open-network",
		["TRX"] = "tron",
		["USDT"] = "tether"
	};

	public static FetchPlan Plan(string symbols)
	{
		List<string> list = new List<string>();
		List<string> list2 = new List<string>();
		string[] array = symbols.Split(new char[3] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		for (int i = 0; i < array.Length; i++)
		{
			string text = array[i].ToUpperInvariant();
			if (CoinIds.ContainsKey(text))
			{
				if (!list.Contains(text))
				{
					list.Add(text);
				}
				continue;
			}
			if (text.Length == 6 && text.All(char.IsLetter))
			{
				text += "=X";
			}
			if (!list2.Contains(text))
			{
				list2.Add(text);
			}
		}
		return new FetchPlan(list, list2);
	}

	public static string CoinId(string symbol)
	{
		return CoinIds[symbol];
	}

	public static Quote? ParseYahoo(string json)
	{
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(json);
			JsonElement property = jsonDocument.RootElement.GetProperty("chart").GetProperty("result")[0].GetProperty("meta");
			if (!property.TryGetProperty("regularMarketPrice", out var value) || !Number(value, out var value2))
			{
				return null;
			}
			string text = property.GetProperty("symbol").GetString() ?? "";
			if (text.EndsWith("=X", StringComparison.Ordinal))
			{
				string text2 = text;
				text = text2.Substring(0, text2.Length - 2);
			}
			JsonElement value3;
			double value4;
			JsonElement value5;
			double value6;
			return new Quote(ChangePercent: (property.TryGetProperty("regularMarketChangePercent", out value3) && Number(value3, out value4)) ? value4 : ((!property.TryGetProperty("chartPreviousClose", out value5) || !Number(value5, out value6) || !(value6 > 0.0)) ? 0.0 : ((value2 - value6) / value6 * 100.0)), Symbol: text, Price: value2);
		}
		catch (Exception ex) when (((ex is JsonException || ex is KeyNotFoundException || ex is IndexOutOfRangeException || ex is InvalidOperationException || ex is FormatException) ? 1 : 0) != 0)
		{
			return null;
		}
	}

	public static IReadOnlyList<Quote> ParseCoinGecko(string json, IReadOnlyList<string> symbols)
	{
		List<Quote> list = new List<Quote>();
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(json);
			if (jsonDocument.RootElement.ValueKind != JsonValueKind.Object)
			{
				return list;
			}
			foreach (string symbol in symbols)
			{
				if (CoinIds.TryGetValue(symbol, out string value) && jsonDocument.RootElement.TryGetProperty(value, out var value2) && value2.ValueKind == JsonValueKind.Object && value2.TryGetProperty("usd", out var value3) && Number(value3, out var value4))
				{
					JsonElement value5;
					double value6;
					double changePercent = ((value2.TryGetProperty("usd_24h_change", out value5) && Number(value5, out value6)) ? value6 : 0.0);
					list.Add(new Quote(symbol.ToUpperInvariant(), value4, changePercent));
				}
			}
		}
		catch (Exception ex) when (((ex is JsonException || ex is InvalidOperationException) ? 1 : 0) != 0)
		{
		}
		return list;
	}

	private static bool Number(JsonElement element, out double value)
	{
		value = 0.0;
		if (element.ValueKind == JsonValueKind.Number && element.TryGetDouble(out value))
		{
			return double.IsFinite(value);
		}
		return false;
	}

	public static string FormatPrice(double price)
	{
		double num = Math.Abs(price);
		string text = ((num >= 1000.0) ? "N0" : ((num >= 10.0) ? "N2" : "0.0000"));
		return price.ToString(text, CultureInfo.InvariantCulture);
	}
}
