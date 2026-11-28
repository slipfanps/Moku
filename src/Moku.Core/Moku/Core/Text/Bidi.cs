using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Moku.Core.Text;

public static class Bidi
{
	private enum Kind : byte
	{
		L,
		R,
		EN,
		AN,
		ES,
		ET,
		CS,
		NSM,
		WS,
		ON
	}

	public static bool HasRightToLeft(string text)
	{
		foreach (Rune item in text.EnumerateRunes())
		{
			if (KindOf(item) == Kind.R)
			{
				return true;
			}
		}
		return false;
	}

	public static IReadOnlyList<BidiRun> VisualRuns(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return Array.Empty<BidiRun>();
		}
		(List<int> Starts, Kind[] Kinds, bool[] Arabic) tuple = Classify(text);
		List<int> item = tuple.Starts;
		Kind[] item2 = tuple.Kinds;
		bool[] item3 = tuple.Arabic;
		bool paragraphRtl = item2.FirstOrDefault((Kind k) => k <= Kind.R) == Kind.R && MemoryExtensions.Contains(item2, Kind.R, null);
		int[] levels = Levels(item2, item3, paragraphRtl);
		return Runs(text, item, levels);
	}

	private static (List<int> Starts, Kind[] Kinds, bool[] Arabic) Classify(string text)
	{
		List<int> list = new List<int>();
		List<Kind> list2 = new List<Kind>();
		List<bool> list3 = new List<bool>();
		int num = 0;
		foreach (Rune item in text.EnumerateRunes())
		{
			list.Add(num);
			Kind kind = KindOf(item);
			list2.Add(kind);
			list3.Add(kind == Kind.R && IsArabicScript(item.Value));
			num += item.Utf16SequenceLength;
		}
		return (Starts: list, Kinds: list2.ToArray(), Arabic: list3.ToArray());
	}

	private static bool IsArabicScript(int v)
	{
		if (v >= 64336)
		{
			if (v >= 65136)
			{
				if (v <= 65279)
				{
					goto IL_0046;
				}
			}
			else if (v <= 65023)
			{
				goto IL_0046;
			}
		}
		else if (v >= 2144)
		{
			if (v <= 2303)
			{
				goto IL_0046;
			}
		}
		else if (v >= 1536 && v <= 1983)
		{
			goto IL_0046;
		}
		return false;
		IL_0046:
		return true;
	}

	private static Kind KindOf(Rune rune)
	{
		int value = rune.Value;
		bool flag;
		switch (value)
		{
		case 48:
		case 49:
		case 50:
		case 51:
		case 52:
		case 53:
		case 54:
		case 55:
		case 56:
		case 57:
		case 1776:
		case 1777:
		case 1778:
		case 1779:
		case 1780:
		case 1781:
		case 1782:
		case 1783:
		case 1784:
		case 1785:
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return Kind.EN;
		}
		switch (value)
		{
		case 1632:
		case 1633:
		case 1634:
		case 1635:
		case 1636:
		case 1637:
		case 1638:
		case 1639:
		case 1640:
		case 1641:
		case 1643:
		case 1644:
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return Kind.AN;
		}
		if ((value == 43 || value == 45 || value == 8722) ? true : false)
		{
			return Kind.ES;
		}
		switch (value)
		{
		case 35:
		case 36:
		case 37:
		case 162:
		case 163:
		case 165:
		case 176:
		case 1642:
		case 8240:
		case 8364:
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return Kind.ET;
		}
		switch (value)
		{
		case 44:
		case 46:
		case 47:
		case 58:
		case 160:
		case 1548:
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return Kind.CS;
		}
		if (value >= 67584)
		{
			if (value >= 124928)
			{
				if (value <= 126975)
				{
					goto IL_0154;
				}
			}
			else if (value <= 69631)
			{
				goto IL_0154;
			}
		}
		else if (value >= 64285)
		{
			if (value >= 65136)
			{
				if (value <= 65279)
				{
					goto IL_0154;
				}
			}
			else if (value <= 65023)
			{
				goto IL_0154;
			}
		}
		else if (value >= 1424 && value <= 2303)
		{
			goto IL_0154;
		}
		flag = false;
		goto IL_015a;
		IL_015a:
		if (flag)
		{
			UnicodeCategory unicodeCategory = Rune.GetUnicodeCategory(rune);
			if ((unicodeCategory != UnicodeCategory.NonSpacingMark && unicodeCategory != UnicodeCategory.EnclosingMark) || 1 == 0)
			{
				return Kind.R;
			}
			return Kind.NSM;
		}
		UnicodeCategory unicodeCategory2 = Rune.GetUnicodeCategory(rune);
		if ((unicodeCategory2 == UnicodeCategory.NonSpacingMark || unicodeCategory2 == UnicodeCategory.EnclosingMark) ? true : false)
		{
			return Kind.NSM;
		}
		if (Rune.IsWhiteSpace(rune))
		{
			return Kind.WS;
		}
		if (Rune.IsLetter(rune) || unicodeCategory2 == UnicodeCategory.SpacingCombiningMark)
		{
			return Kind.L;
		}
		return Kind.ON;
		IL_0154:
		flag = true;
		goto IL_015a;
	}

	private static int[] Levels(Kind[] input, bool[] arabic, bool paragraphRtl)
	{
		Kind[] array = (Kind[])input.Clone();
		int num = array.Length;
		Kind kind = (paragraphRtl ? Kind.R : Kind.L);
		for (int i = 0; i < num; i++)
		{
			if (array[i] == Kind.NSM)
			{
				array[i] = ((i == 0) ? kind : array[i - 1]);
			}
		}
		bool flag = false;
		for (int j = 0; j < num; j++)
		{
			Kind kind2 = array[j];
			if (kind2 <= Kind.R)
			{
				flag = arabic[j];
			}
			else if (array[j] == Kind.EN && flag)
			{
				array[j] = Kind.AN;
			}
		}
		for (int k = 1; k < num - 1; k++)
		{
			if (array[k] == Kind.ES && array[k - 1] == Kind.EN && array[k + 1] == Kind.EN)
			{
				array[k] = Kind.EN;
				continue;
			}
			bool flag2 = array[k] == Kind.CS && array[k - 1] == array[k + 1];
			if (flag2)
			{
				Kind kind2 = array[k - 1];
				bool flag3 = kind2 - 2 <= Kind.R;
				flag2 = flag3;
			}
			if (flag2)
			{
				array[k] = array[k - 1];
			}
		}
		for (int l = 0; l < num; l++)
		{
			if (array[l] != Kind.ET)
			{
				continue;
			}
			int m;
			for (m = l; m < num && array[m] == Kind.ET; m++)
			{
			}
			if ((l > 0 && array[l - 1] == Kind.EN) || (m < num && array[m] == Kind.EN))
			{
				for (int n = l; n < m; n++)
				{
					array[n] = Kind.EN;
				}
			}
			l = m - 1;
		}
		for (int num2 = 0; num2 < num; num2++)
		{
			Kind kind2 = array[num2];
			if (kind2 - 4 <= Kind.EN)
			{
				array[num2] = Kind.ON;
			}
		}
		Kind kind3 = kind;
		for (int num3 = 0; num3 < num; num3++)
		{
			Kind kind2 = array[num3];
			if (kind2 <= Kind.R)
			{
				kind3 = array[num3];
			}
			else if (array[num3] == Kind.EN && kind3 == Kind.L)
			{
				array[num3] = Kind.L;
			}
		}
		for (int num4 = 0; num4 < num; num4++)
		{
			Kind kind2 = array[num4];
			if (kind2 - 8 > Kind.R)
			{
				continue;
			}
			int num5 = num4;
			while (true)
			{
				bool flag2 = num5 < num;
				if (flag2)
				{
					kind2 = array[num5];
					bool flag3 = kind2 - 8 <= Kind.R;
					flag2 = flag3;
				}
				if (!flag2)
				{
					break;
				}
				num5++;
			}
			Kind kind4 = ((num4 == 0) ? kind : Direction(array[num4 - 1]));
			Kind kind5 = ((num5 == num) ? kind : Direction(array[num5]));
			Kind kind6 = ((kind4 == kind5) ? kind4 : kind);
			for (int num6 = num4; num6 < num5; num6++)
			{
				array[num6] = kind6;
			}
			num4 = num5 - 1;
		}
		int num7 = (paragraphRtl ? 1 : 0);
		int[] array2 = new int[num];
		int[] array3;
		int num9;
		int num11;
		for (int num8 = 0; num8 < num; array3[num9] = num11, num8++)
		{
			array3 = array2;
			num9 = num8;
			int num10 = num7 % 2;
			Kind kind2 = array[num8];
			switch (num10)
			{
			case 0:
				switch (kind2)
				{
				case Kind.R:
					num11 = 1;
					continue;
				case Kind.EN:
				case Kind.AN:
					num11 = 2;
					continue;
				}
				break;
			case 1:
				if (kind2 != 0 && kind2 - 2 > Kind.R)
				{
					break;
				}
				num11 = 2;
				continue;
			}
			num11 = num7;
		}
		int num12 = num - 1;
		while (num12 >= 0 && input[num12] == Kind.WS)
		{
			array2[num12] = num7;
			num12--;
		}
		return array2;
	}

	private static Kind Direction(Kind kind)
	{
		if (kind != 0)
		{
			return Kind.R;
		}
		return Kind.L;
	}

	private static List<BidiRun> Runs(string text, List<int> starts, int[] levels)
	{
		int num = levels.Length;
		int[] array = Enumerable.Range(0, num).ToArray();
		int num2 = levels.Where((int l) => l % 2 == 1).DefaultIfEmpty(int.MaxValue).Min();
		int num3 = levels.Max();
		while (num3 >= num2 && num3 > 0)
		{
			for (int i = 0; i < num; i++)
			{
				if (levels[array[i]] >= num3)
				{
					int j;
					for (j = i; j < num && levels[array[j]] >= num3; j++)
					{
					}
					Array.Reverse(array, i, j - i);
					i = j;
				}
			}
			num3--;
		}
		List<BidiRun> list = new List<BidiRun>();
		int num4 = 0;
		for (int k = 1; k <= num; k++)
		{
			bool flag = levels[array[num4]] % 2 == 1;
			if (k >= num || levels[array[k]] != levels[array[num4]] || array[k] != array[k - 1] + ((!flag) ? 1 : (-1)))
			{
				int index = (flag ? array[k - 1] : array[num4]);
				int num5 = (flag ? array[num4] : array[k - 1]);
				int num6 = starts[index];
				int num7 = ((num5 + 1 < num) ? starts[num5 + 1] : text.Length);
				list.Add(new BidiRun(num6, num7 - num6, flag));
				num4 = k;
			}
		}
		return list;
	}
}
