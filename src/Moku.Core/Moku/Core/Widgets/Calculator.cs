using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Moku.Core.Widgets;

public static class Calculator
{
	private sealed class Parser(string text)
	{
		private int _at;

		public double Expression()
		{
			double num = Term();
			while (true)
			{
				if (Take('+'))
				{
					num += Term();
					continue;
				}
				if (!Take('-') && !Take('−'))
				{
					break;
				}
				num -= Term();
			}
			return num;
		}

		private double Term()
		{
			double num = Unary();
			while (true)
			{
				if (Take('*') || Take('×') || Take('x'))
				{
					num *= Unary();
					continue;
				}
				if (!Take('/') && !Take('÷'))
				{
					break;
				}
				double num2 = Unary();
				if (num2 == 0.0)
				{
					throw new FormatException("Can't divide by zero");
				}
				num /= num2;
			}
			return num;
		}

		private double Unary()
		{
			if (Take('-') || Take('−'))
			{
				return 0.0 - Unary();
			}
			if (Take('+'))
			{
				return Unary();
			}
			return Power();
		}

		private double Power()
		{
			double num = Postfix();
			if (!Take('^'))
			{
				return num;
			}
			return Math.Pow(num, Unary());
		}

		private double Postfix()
		{
			double num = Atom();
			if (!Take('%'))
			{
				return num;
			}
			return num / 100.0;
		}

		private double Atom()
		{
			if (Take('('))
			{
				double result = Expression();
				if (!Take(')'))
				{
					throw new FormatException("A bracket is not closed");
				}
				return result;
			}
			Skip();
			int at = _at;
			if (Word("pi"))
			{
				return Math.PI;
			}
			if (Word("sqrt"))
			{
				double num = Atom();
				if (!(num >= 0.0))
				{
					throw new FormatException("No square root of a negative number");
				}
				return Math.Sqrt(num);
			}
			while (_at < text.Length && (char.IsDigit(text[_at]) || text[_at] == '.' || (text[_at] == ',' && _at + 1 < text.Length && char.IsDigit(text[_at + 1]))))
			{
				_at++;
			}
			if (_at == at)
			{
				throw new FormatException((_at < text.Length) ? $"Unexpected \"{text[_at]}\"" : "Something is missing at the end");
			}
			string text3 = text;
			int num2 = at;
			string text2 = text3.Substring(num2, _at - num2).Replace(",", "");
			if (!double.TryParse(text2, NumberStyles.Float, CultureInfo.InvariantCulture, out var result2))
			{
				throw new FormatException("\"" + text2 + "\" is not a number");
			}
			return result2;
		}

		private bool Word(string word)
		{
			if (string.Compare(text, _at, word, 0, word.Length, StringComparison.OrdinalIgnoreCase) != 0)
			{
				return false;
			}
			_at += word.Length;
			return true;
		}

		private bool Take(char c)
		{
			Skip();
			if (_at >= text.Length || text[_at] != c)
			{
				return false;
			}
			_at++;
			return true;
		}

		private void Skip()
		{
			while (_at < text.Length && char.IsWhiteSpace(text[_at]))
			{
				_at++;
			}
		}

		public void End()
		{
			Skip();
			if (_at < text.Length)
			{
				throw new FormatException($"Unexpected \"{text[_at]}\"");
			}
		}
	}

	private static readonly Dictionary<string, (string Kind, double Factor)> Units = new Dictionary<string, (string, double)>(StringComparer.OrdinalIgnoreCase)
	{
		["mm"] = ("length", 0.001),
		["cm"] = ("length", 0.01),
		["m"] = ("length", 1.0),
		["km"] = ("length", 1000.0),
		["in"] = ("length", 0.0254),
		["inch"] = ("length", 0.0254),
		["ft"] = ("length", 0.3048),
		["yd"] = ("length", 0.9144),
		["mi"] = ("length", 1609.344),
		["g"] = ("mass", 1.0),
		["kg"] = ("mass", 1000.0),
		["mg"] = ("mass", 0.001),
		["lb"] = ("mass", 453.59237),
		["oz"] = ("mass", 28.349523125),
		["ml"] = ("volume", 0.001),
		["l"] = ("volume", 1.0),
		["gal"] = ("volume", 3.785411784),
		["cup"] = ("volume", 0.2365882365),
		["s"] = ("time", 1.0),
		["sec"] = ("time", 1.0),
		["min"] = ("time", 60.0),
		["h"] = ("time", 3600.0),
		["hr"] = ("time", 3600.0),
		["day"] = ("time", 86400.0),
		["days"] = ("time", 86400.0),
		["kb"] = ("data", 1000.0),
		["mb"] = ("data", 1000000.0),
		["gb"] = ("data", 1000000000.0),
		["tb"] = ("data", 1000000000000.0)
	};

	public static CalcResult Evaluate(string? line, Func<string, string, double?>? rate = null)
	{
		if (string.IsNullOrWhiteSpace(line))
		{
			return CalcResult.Fail("");
		}
		string text = line.Trim();
		if (TrySplitConversion(text, out string amount, out string from, out string to))
		{
			return Convert(amount, from, to, rate);
		}
		try
		{
			Parser parser = new Parser(text);
			double num = parser.Expression();
			parser.End();
			return double.IsFinite(num) ? new CalcResult(Ok: true, num, Show(num)) : CalcResult.Fail("Not a number");
		}
		catch (FormatException ex)
		{
			return CalcResult.Fail(ex.Message);
		}
	}

	public static string Show(double value)
	{
		if (value == Math.Floor(value) && Math.Abs(value) < 1000000000000000.0)
		{
			return value.ToString("#,0", CultureInfo.InvariantCulture);
		}
		double num = double.Parse(value.ToString("G10", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
		if (!(Math.Abs(num) >= 1000000000000000.0) && (!(Math.Abs(num) < 1E-06) || num == 0.0))
		{
			return num.ToString("#,0.##########", CultureInfo.InvariantCulture);
		}
		return num.ToString("G6", CultureInfo.InvariantCulture);
	}

	private static bool TrySplitConversion(string text, out string amount, out string from, out string to)
	{
		amount = (from = (to = ""));
		string[] array = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		int num = Array.FindLastIndex(array, (string w) => w.Equals("in", StringComparison.OrdinalIgnoreCase) || w.Equals("to", StringComparison.OrdinalIgnoreCase));
		if (num < 1 || num != array.Length - 2)
		{
			return false;
		}
		to = array[^1];
		string text2 = string.Join(' ', array[..num]);
		int num2 = text2.Length;
		while (num2 > 0 && char.IsLetter(text2[num2 - 1]))
		{
			num2--;
		}
		from = text2.Substring(num2);
		amount = text2.Substring(0, num2).Trim();
		if (from.Length > 0 && amount.Length > 0 && IsUnit(from))
		{
			return IsUnit(to);
		}
		return false;
	}

	private static bool IsUnit(string word)
	{
		bool flag = Units.ContainsKey(word);
		if (!flag)
		{
			bool flag2;
			switch (word)
			{
			case "c":
			case "C":
			case "f":
			case "F":
				flag2 = true;
				break;
			default:
				flag2 = false;
				break;
			}
			flag = flag2;
		}
		if (!flag)
		{
			if (word.Length == 3)
			{
				return word.All(char.IsLetter);
			}
			return false;
		}
		return true;
	}

	private static CalcResult Convert(string amountText, string from, string to, Func<string, string, double?>? rate)
	{
		CalcResult result = Evaluate(amountText, rate);
		if (!result.Ok)
		{
			return result;
		}
		double value = result.Value;
		if (IsTemperature(from) && IsTemperature(to))
		{
			double num = ((char.ToLowerInvariant(from[0]) == 'f') ? ((value - 32.0) * 5.0 / 9.0) : value);
			double value2 = ((char.ToLowerInvariant(to[0]) == 'f') ? (num * 9.0 / 5.0 + 32.0) : num);
			return new CalcResult(Ok: true, value2, $"{Show(value2)} °{char.ToUpperInvariant(to[0])}");
		}
		if (Units.TryGetValue(from, out (string, double) value3) && Units.TryGetValue(to, out (string, double) value4))
		{
			if (value3.Item1 != value4.Item1)
			{
				return CalcResult.Fail("Can't turn " + from + " into " + to);
			}
			double value5 = value * value3.Item2 / value4.Item2;
			return new CalcResult(Ok: true, value5, Show(value5) + " " + to);
		}
		if (from.Length == 3 && to.Length == 3)
		{
			double? num2 = rate?.Invoke(from.ToUpperInvariant(), to.ToUpperInvariant());
			if (num2.HasValue)
			{
				double valueOrDefault = num2.GetValueOrDefault();
				double value6 = value * valueOrDefault;
				return new CalcResult(Ok: true, value6, value6.ToString("#,0.00", CultureInfo.InvariantCulture) + " " + to.ToUpperInvariant());
			}
			return CalcResult.Fail("No rate for that pair yet");
		}
		return CalcResult.Fail("Can't turn " + from + " into " + to);
	}

	private static bool IsTemperature(string unit)
	{
		switch (unit)
		{
		case "c":
		case "C":
		case "f":
		case "F":
			return true;
		default:
			return false;
		}
	}
}
