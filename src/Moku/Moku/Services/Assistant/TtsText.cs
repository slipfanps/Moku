using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Moku.Services.Assistant;

/// <summary>
/// Text as the neural voices should read it. Silero and Supertonic do not expand digits, so answers like
/// «Громкость 30%», «Сейчас 05:14» or «−3°» are spelled out first («тридцать процентов», «пять часов
/// четырнадцать минут», «минус три градуса»). Windows voices read digits themselves and skip this.
/// </summary>
public static class TtsText
{
	private static readonly string[] Units = new string[20] { "ноль", "один", "два", "три", "четыре", "пять", "шесть", "семь", "восемь", "девять", "десять", "одиннадцать", "двенадцать", "тринадцать", "четырнадцать", "пятнадцать", "шестнадцать", "семнадцать", "восемнадцать", "девятнадцать" };

	private static readonly string[] Tens = new string[10] { "", "", "двадцать", "тридцать", "сорок", "пятьдесят", "шестьдесят", "семьдесят", "восемьдесят", "девяносто" };

	private static readonly string[] Hundreds = new string[10] { "", "сто", "двести", "триста", "четыреста", "пятьсот", "шестьсот", "семьсот", "восемьсот", "девятьсот" };

	/// <summary>A whole number in words. <paramref name="feminine"/> gives «одна/две» (минута, тысяча).</summary>
	public static string Number(long n, bool feminine = false)
	{
		if (n < 0)
		{
			return "минус " + Number(-n, feminine);
		}
		if (n == 0)
		{
			return "ноль";
		}
		StringBuilder stringBuilder = new StringBuilder();
		long num = n / 1000000000;
		long num2 = n / 1000000 % 1000;
		long num3 = n / 1000 % 1000;
		long num4 = n % 1000;
		if (num > 0)
		{
			Append(stringBuilder, Triple((int)Math.Min(num, 999L), feminine: false));
			Append(stringBuilder, SpokenNumbers.Plural((int)num, "миллиард", "миллиарда", "миллиардов"));
		}
		if (num2 > 0)
		{
			Append(stringBuilder, Triple((int)num2, feminine: false));
			Append(stringBuilder, SpokenNumbers.Plural((int)num2, "миллион", "миллиона", "миллионов"));
		}
		if (num3 > 0)
		{
			Append(stringBuilder, Triple((int)num3, feminine: true));
			Append(stringBuilder, SpokenNumbers.Plural((int)num3, "тысяча", "тысячи", "тысяч"));
		}
		if (num4 > 0)
		{
			Append(stringBuilder, Triple((int)num4, feminine));
		}
		return stringBuilder.ToString();
	}

	private static void Append(StringBuilder sb, string word)
	{
		if (word.Length != 0)
		{
			if (sb.Length > 0)
			{
				sb.Append(' ');
			}
			sb.Append(word);
		}
	}

	private static string Triple(int n, bool feminine)
	{
		StringBuilder stringBuilder = new StringBuilder();
		Append(stringBuilder, Hundreds[n / 100]);
		int num = n % 100;
		if (num >= 20)
		{
			Append(stringBuilder, Tens[num / 10]);
			num %= 10;
		}
		if (num > 0 || (n == 0 && stringBuilder.Length == 0))
		{
			string word = ((feminine && num == 1) ? "одна" : ((feminine && num == 2) ? "две" : Units[num]));
			Append(stringBuilder, word);
		}
		return stringBuilder.ToString();
	}

	/// <summary>Spells out numbers, times, percentages, degrees and currencies for a Russian voice.</summary>
	public static string ForVoice(string text, string language)
	{
		if (language == "en" || text.Length == 0)
		{
			return text;
		}
		string input = text.Replace('−', '-').Replace('–', '-').Replace(" ", " ").Replace(" ", " ");
		input = Regex.Replace(input, @"\b([01]?\d|2[0-3]):([0-5]\d)\b", delegate(Match m)
		{
			int num = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
			int num2 = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
			string text2 = Number(num) + " " + SpokenNumbers.Plural(num, "час", "часа", "часов");
			return (num2 == 0) ? text2 : (text2 + " " + Number(num2, feminine: true) + " " + SpokenNumbers.Plural(num2, "минута", "минуты", "минут"));
		});
		input = Regex.Replace(input, @"(-?\d+)[.,](\d{1,2})(?!\d)\s*(₽|руб\.?|\$|€|%)?", (Match m) => Decimal(m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value));
		input = Regex.Replace(input, @"(-?\d+)\s*(%|°|₽|\$|€|руб\.?)", (Match m) => Unit(long.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), m.Groups[2].Value));
		input = Regex.Replace(input, @"(?<![\w])-?\d{1,12}(?![\w])", (Match m) => Number(long.Parse(m.Value, CultureInfo.InvariantCulture)));
		return Regex.Replace(input, @"\s{2,}", " ").Trim();
	}

	private static string Unit(long n, string unit)
	{
		long num = Math.Abs(n);
		int n2 = (int)(num % 1000);
		return unit switch
		{
			"%" => Number(n) + " " + SpokenNumbers.Plural(n2, "процент", "процента", "процентов"),
			"°" => Number(n) + " " + SpokenNumbers.Plural(n2, "градус", "градуса", "градусов"),
			"₽" or "руб" or "руб." => Number(n) + " " + SpokenNumbers.Plural(n2, "рубль", "рубля", "рублей"),
			"$" => Number(n) + " " + SpokenNumbers.Plural(n2, "доллар", "доллара", "долларов"),
			"€" => Number(n) + " евро",
			_ => Number(n),
		};
	}

	private static string Decimal(string whole, string fraction, string unit)
	{
		long n = long.Parse(whole, CultureInfo.InvariantCulture);
		int num = int.Parse(fraction, CultureInfo.InvariantCulture);
		switch (unit)
		{
		case "₽":
		case "руб":
		case "руб.":
		{
			int n2 = ((fraction.Length == 1) ? (num * 10) : num);
			return Unit(n, "₽") + " " + Number(n2, feminine: true) + " " + SpokenNumbers.Plural(n2, "копейка", "копейки", "копеек");
		}
		case "$":
		{
			int n3 = ((fraction.Length == 1) ? (num * 10) : num);
			return Unit(n, "$") + " " + Number(n3) + " " + SpokenNumbers.Plural(n3, "цент", "цента", "центов");
		}
		default:
		{
			string text = Number(n, feminine: true) + " " + SpokenNumbers.Plural((int)(Math.Abs(n) % 1000), "целая", "целых", "целых") + " " + Number(num, feminine: true) + " " + ((fraction.Length == 1) ? SpokenNumbers.Plural(num, "десятая", "десятых", "десятых") : SpokenNumbers.Plural(num, "сотая", "сотых", "сотых"));
			return unit switch
			{
				"%" => text + " процента",
				"€" => text + " евро",
				_ => text,
			};
		}
		}
	}

	/// <summary>SSML for Silero: speed as a prosody rate, the text escaped.</summary>
	public static string SileroSsml(string text, int rate)
	{
		string text2 = rate switch
		{
			< 75 => "x-slow",
			< 92 => "slow",
			<= 110 => "",
			<= 140 => "fast",
			_ => "x-fast",
		};
		string text3 = System.Security.SecurityElement.Escape(text) ?? "";
		if (text2.Length != 0)
		{
			return "<speak><prosody rate=\"" + text2 + "\">" + text3 + "</prosody></speak>";
		}
		return "<speak>" + text3 + "</speak>";
	}
}
