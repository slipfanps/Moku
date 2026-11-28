using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Moku.Services.Assistant;

/// <summary>
/// Spoken numbers, durations and clock times, as recognisers write them ("двадцать пять", "полчаса",
/// "в шесть тридцать вечера", "через полтора часа"), in Russian with every case form, and in English.
/// Digits are accepted too, for typed text.
/// </summary>
public static class SpokenNumbers
{
	private enum Order
	{
		Unit,
		Teen,
		Ten,
		Hundred,
		Thousand
	}

	private static readonly Dictionary<string, (int Value, Order Order)> Words = Build();

	private static Dictionary<string, (int, Order)> Build()
	{
		Dictionary<string, (int, Order)> d = new Dictionary<string, (int, Order)>(StringComparer.Ordinal);
		void Add(int value, Order order, params string[] forms)
		{
			foreach (string key in forms)
			{
				d[key] = (value, order);
			}
		}
		Add(0, Order.Unit, "ноль", "нуль", "ноля", "нуля", "zero", "oh");
		Add(1, Order.Unit, "один", "одна", "одну", "одно", "одного", "одной", "одному", "одном", "одним", "одною", "one");
		Add(2, Order.Unit, "два", "две", "двух", "двум", "двумя", "пару", "пара", "two");
		Add(3, Order.Unit, "три", "трех", "трем", "тремя", "three");
		Add(4, Order.Unit, "четыре", "четырех", "четырем", "четырьмя", "four");
		Add(5, Order.Unit, "пять", "пяти", "пятью", "five");
		Add(6, Order.Unit, "шесть", "шести", "шестью", "six");
		Add(7, Order.Unit, "семь", "семи", "семью", "seven");
		Add(8, Order.Unit, "восемь", "восьми", "восемью", "восьмью", "eight");
		Add(9, Order.Unit, "девять", "девяти", "девятью", "nine");
		Add(10, Order.Teen, "десять", "десяти", "десятью", "ten");
		Add(11, Order.Teen, "одиннадцать", "одиннадцати", "eleven");
		Add(12, Order.Teen, "двенадцать", "двенадцати", "twelve");
		Add(13, Order.Teen, "тринадцать", "тринадцати", "thirteen");
		Add(14, Order.Teen, "четырнадцать", "четырнадцати", "fourteen");
		Add(15, Order.Teen, "пятнадцать", "пятнадцати", "fifteen");
		Add(16, Order.Teen, "шестнадцать", "шестнадцати", "sixteen");
		Add(17, Order.Teen, "семнадцать", "семнадцати", "seventeen");
		Add(18, Order.Teen, "восемнадцать", "восемнадцати", "eighteen");
		Add(19, Order.Teen, "девятнадцать", "девятнадцати", "nineteen");
		Add(20, Order.Ten, "двадцать", "двадцати", "двадцатью", "twenty");
		Add(30, Order.Ten, "тридцать", "тридцати", "тридцатью", "thirty");
		Add(40, Order.Ten, "сорок", "сорока", "forty", "fourty");
		Add(50, Order.Ten, "пятьдесят", "пятидесяти", "fifty");
		Add(60, Order.Ten, "шестьдесят", "шестидесяти", "sixty");
		Add(70, Order.Ten, "семьдесят", "семидесяти", "seventy");
		Add(80, Order.Ten, "восемьдесят", "восьмидесяти", "eighty");
		Add(90, Order.Ten, "девяносто", "девяноста", "ninety");
		Add(100, Order.Hundred, "сто", "ста", "сотню", "hundred");
		Add(200, Order.Hundred, "двести", "двухсот");
		Add(300, Order.Hundred, "триста", "трехсот");
		Add(400, Order.Hundred, "четыреста", "четырехсот");
		Add(500, Order.Hundred, "пятьсот", "пятисот");
		Add(600, Order.Hundred, "шестьсот", "шестисот");
		Add(700, Order.Hundred, "семьсот", "семисот");
		Add(800, Order.Hundred, "восемьсот", "восьмисот");
		Add(900, Order.Hundred, "девятьсот", "девятисот");
		Add(1000, Order.Thousand, "тысяча", "тысячи", "тысячу", "тысяч", "thousand");
		return d;
	}

	/// <summary>Number words plus units and time words, so the closed command grammar can hear "громкость тридцать процентов".</summary>
	public static IEnumerable<string> GrammarWords
	{
		get
		{
			foreach (string key in Words.Keys)
			{
				if (key.Length > 0 && key[0] >= 'а' && key[0] <= 'я')
				{
					yield return key;
				}
			}
			string[] array = new string[33]
			{
				"процент", "процента", "процентов", "минута", "минуту", "минуты", "минут", "час", "часа", "часов", "секунд", "секунды", "секунду", "полчаса", "полтора", "полторы", "четверть", "через", "в", "на", "завтра", "послезавтра", "утра", "дня", "вечера", "ночи", "полдень", "полночь", "и", "ноль", "мне", "напомни", "будильник"
			};
			for (int i = 0; i < array.Length; i++)
			{
				yield return array[i];
			}
		}
	}

	public static bool IsNumberWord(string word)
	{
		if (!Words.ContainsKey(word) && word != "a" && word != "an")
		{
			return IsDigits(word);
		}
		return true;
	}

	private static bool IsDigits(string word)
	{
		if (word.Length == 0)
		{
			return false;
		}
		foreach (char c in word)
		{
			if (!char.IsAsciiDigit(c) && c != ':' && c != '.' && c != '%')
			{
				return false;
			}
		}
		return char.IsAsciiDigit(word[0]);
	}

	/// <summary>Splits words into consecutive numbers: "восемнадцать тридцать" → 18, 30; "сто двадцать пять" → 125.</summary>
	public static List<int> Sequence(IReadOnlyList<string> words)
	{
		List<int> list = new List<int>();
		int current = -1;
		Order? last = null;
		foreach (string w in words)
		{
			string word = w.TrimEnd('%');
			if (word.Length > 0 && char.IsAsciiDigit(word[0]))
			{
				if (current >= 0)
				{
					list.Add(current);
				}
				current = -1;
				last = null;
				foreach (string part in word.Split(':', '.'))
				{
					if (int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var result))
					{
						list.Add(result);
					}
				}
				continue;
			}
			if (!Words.TryGetValue(word, out var value))
			{
				if (current >= 0)
				{
					list.Add(current);
				}
				current = -1;
				last = null;
				continue;
			}
			if (current < 0)
			{
				current = value.Value;
				last = value.Order;
				continue;
			}
			bool fits = last switch
			{
				Order.Thousand => value.Order != Order.Thousand,
				Order.Hundred => value.Order <= Order.Ten,
				Order.Ten => value.Order == Order.Unit && value.Value > 0,
				_ => value.Order == Order.Thousand || (value.Order == Order.Hundred && value.Value == 100 && current < 10),
			};
			if (fits)
			{
				if (value.Order == Order.Thousand)
				{
					current = Math.Max(1, current) * 1000;
				}
				else if (value.Order == Order.Hundred && value.Value == 100 && last == Order.Unit)
				{
					current *= 100;
				}
				else
				{
					current += value.Value;
				}
				last = value.Order;
			}
			else
			{
				list.Add(current);
				current = value.Value;
				last = value.Order;
			}
		}
		if (current >= 0)
		{
			list.Add(current);
		}
		return list;
	}

	public static int? Parse(string text)
	{
		string[] array = Words2(text);
		if (array.Length == 0)
		{
			return null;
		}
		foreach (string word in array)
		{
			if (!IsNumberWord(word) && !Filler(word))
			{
				return null;
			}
		}
		List<int> list = Sequence(array);
		if (list.Count != 1)
		{
			return null;
		}
		return list[0];
	}

	private static bool Filler(string word)
	{
		switch (word)
		{
		case "процентов":
		case "процента":
		case "процент":
		case "percent":
		case "and":
		case "и":
			return true;
		default:
			return false;
		}
	}

	internal static string[] Words2(string text)
	{
		return text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
	}

	private static double? UnitSeconds(string word)
	{
		if (word.StartsWith("минут", StringComparison.Ordinal) || word == "мин" || word.StartsWith("minute", StringComparison.Ordinal) || word == "min" || word == "mins")
		{
			return 60.0;
		}
		if (word.StartsWith("час", StringComparison.Ordinal) && word.Length <= 5 && word != "часть" && word != "часик")
		{
			return 3600.0;
		}
		if (word == "часик" || word == "часика" || word.StartsWith("hour", StringComparison.Ordinal))
		{
			return 3600.0;
		}
		if (word.StartsWith("секунд", StringComparison.Ordinal) || word == "сек" || word.StartsWith("second", StringComparison.Ordinal))
		{
			return 1.0;
		}
		return null;
	}

	/// <summary>
	/// A duration at the very start of <paramref name="words"/> ("двадцать пять минут", "полчаса", "час двадцать",
	/// "полтора часа", "1 час 15 минут"). Returns the words used, 0 when there is none.
	/// </summary>
	public static int TakeDuration(IReadOnlyList<string> words, int start, out TimeSpan duration)
	{
		duration = TimeSpan.Zero;
		int i = start;
		double total = 0.0;
		bool any = false;
		while (i < words.Count)
		{
			string w = words[i];
			if (w == "и" || w == "and")
			{
				if (any && i + 1 < words.Count && (IsNumberWord(words[i + 1]) || UnitSeconds(words[i + 1]).HasValue || words[i + 1].StartsWith("пол", StringComparison.Ordinal)))
				{
					i++;
					continue;
				}
				break;
			}
			switch (w)
			{
			case "полчаса":
			case "получаса":
				total += 1800.0;
				any = true;
				i++;
				continue;
			case "полминуты":
				total += 30.0;
				any = true;
				i++;
				continue;
			case "четверть":
				if (i + 1 < words.Count && words[i + 1].StartsWith("час", StringComparison.Ordinal))
				{
					total += 900.0;
					any = true;
					i += 2;
					continue;
				}
				break;
			case "полтора":
			case "полторы":
			{
				double? num = ((i + 1 < words.Count) ? UnitSeconds(words[i + 1]) : null);
				if (num.HasValue)
				{
					total += 1.5 * num.Value;
					any = true;
					i += 2;
					continue;
				}
				break;
			}
			case "half":
				if (i + 2 < words.Count && (words[i + 1] == "an" || words[i + 1] == "a") && words[i + 2].StartsWith("hour", StringComparison.Ordinal))
				{
					total += 1800.0;
					any = true;
					i += 3;
					continue;
				}
				break;
			}
			int j = i;
			List<string> list = new List<string>();
			while (j < words.Count && IsNumberWord(words[j]) && words[j] != "раз")
			{
				list.Add((words[j] == "a" || words[j] == "an") ? "one" : words[j]);
				j++;
			}
			if (j < words.Count)
			{
				double? num2 = UnitSeconds(words[j]);
				if (num2.HasValue)
				{
					List<int> list2 = Sequence(list);
					double num3 = ((list2.Count == 0) ? 1.0 : ((double)list2[list2.Count - 1]));
					if (list2.Count > 1)
					{
						break;
					}
					total += num3 * num2.Value;
					any = true;
					i = j + 1;
					if (num2.Value == 3600.0 && i < words.Count && IsNumberWord(words[i]) && words[i] != "a" && words[i] != "an")
					{
						int k = i;
						List<string> list3 = new List<string>();
						while (k < words.Count && IsNumberWord(words[k]))
						{
							list3.Add(words[k]);
							k++;
						}
						if (k >= words.Count || !UnitSeconds(words[k]).HasValue)
						{
							List<int> list4 = Sequence(list3);
							if (list4.Count == 1 && list4[0] < 60)
							{
								total += (double)list4[0] * 60.0;
								i = k;
							}
						}
					}
					continue;
				}
			}
			break;
		}
		if (!any)
		{
			return 0;
		}
		duration = TimeSpan.FromSeconds(total);
		return i - start;
	}

	public static TimeSpan? ParseDuration(string text)
	{
		string[] array = Words2(text);
		TimeSpan duration;
		int num = TakeDuration(array, 0, out duration);
		if (num == 0 || num != array.Length)
		{
			return null;
		}
		return duration;
	}

	/// <summary>
	/// A clock time at <paramref name="start"/> ("восемнадцать ноль ноль", "шесть тридцать вечера", "7 утра",
	/// "18:30", "полдень", "девять часов пятнадцать минут"). Returns the words used, 0 when there is none.
	/// </summary>
	public static int TakeClock(IReadOnlyList<string> words, int start, out int hour, out int minute)
	{
		hour = 0;
		minute = 0;
		if (start >= words.Count)
		{
			return 0;
		}
		string text = words[start];
		if (text == "полдень" || text == "noon" || text == "midday")
		{
			hour = 12;
			return 1;
		}
		if (text == "полночь" || text == "midnight")
		{
			hour = 0;
			return 1;
		}
		int i = start;
		List<string> list = new List<string>();
		while (i < words.Count && (IsNumberWord(words[i]) || words[i].StartsWith("час", StringComparison.Ordinal) || words[i].StartsWith("минут", StringComparison.Ordinal)) && words[i] != "a" && words[i] != "an")
		{
			if (words[i].StartsWith("час", StringComparison.Ordinal) && words[i].Length > 5)
			{
				break;
			}
			list.Add(words[i]);
			i++;
		}
		if (list.Count == 0)
		{
			return 0;
		}
		List<string> list2 = new List<string>();
		List<int> list3 = new List<int>();
		foreach (string item in list)
		{
			if (item.StartsWith("час", StringComparison.Ordinal) || item.StartsWith("минут", StringComparison.Ordinal))
			{
				list3.AddRange(Sequence(list2));
				list2.Clear();
			}
			else
			{
				list2.Add(item);
			}
		}
		list3.AddRange(Sequence(list2));
		List<int> list4 = new List<int>();
		for (int j = 0; j < list3.Count; j++)
		{
			if (j + 1 < list3.Count && list3[j] == 0 && list3[j + 1] < 10 && list4.Count == 1)
			{
				list4.Add(list3[j + 1]);
				j++;
			}
			else
			{
				list4.Add(list3[j]);
			}
		}
		if (list4.Count == 0 || list4[0] > 24)
		{
			return 0;
		}
		hour = list4[0] % 24;
		minute = ((list4.Count > 1) ? list4[1] : 0);
		if (minute >= 60 || list4.Count > 2)
		{
			return 0;
		}
		if (i < words.Count)
		{
			switch (words[i])
			{
			case "утра":
			case "am":
			case "a.m.":
				if (hour == 12)
				{
					hour = 0;
				}
				i++;
				break;
			case "дня":
			case "вечера":
			case "pm":
			case "p.m.":
				if (hour < 12)
				{
					hour += 12;
				}
				i++;
				break;
			case "ночи":
				if (hour == 12)
				{
					hour = 0;
				}
				else if (hour >= 9 && hour < 12)
				{
					hour += 12;
				}
				i++;
				break;
			}
		}
		return i - start;
	}

	public static string Spell(int number)
	{
		return number.ToString(CultureInfo.InvariantCulture);
	}

	/// <summary>Russian plural: 1 минута, 2 минуты, 5 минут.</summary>
	public static string Plural(int n, string one, string few, string many)
	{
		int num = Math.Abs(n) % 100;
		int num2 = num % 10;
		if (num > 10 && num < 20)
		{
			return many;
		}
		if (num2 == 1)
		{
			return one;
		}
		if (num2 >= 2 && num2 <= 4)
		{
			return few;
		}
		return many;
	}

	public static string SayDuration(TimeSpan span, bool russian)
	{
		int num = (int)Math.Round(span.TotalMinutes);
		StringBuilder stringBuilder = new StringBuilder();
		if (num <= 0)
		{
			int num2 = (int)Math.Round(span.TotalSeconds);
			if (!russian)
			{
				return num2 + ((num2 == 1) ? " second" : " seconds");
			}
			return num2 + " " + Plural(num2, "секунда", "секунды", "секунд");
		}
		int num3 = num / 60;
		int num4 = num % 60;
		if (num3 > 0)
		{
			stringBuilder.Append(num3).Append(' ').Append(russian ? Plural(num3, "час", "часа", "часов") : ((num3 == 1) ? "hour" : "hours"));
		}
		if (num4 > 0)
		{
			if (stringBuilder.Length > 0)
			{
				stringBuilder.Append(' ');
			}
			stringBuilder.Append(num4).Append(' ').Append(russian ? Plural(num4, "минута", "минуты", "минут") : ((num4 == 1) ? "minute" : "minutes"));
		}
		return stringBuilder.ToString();
	}
}
