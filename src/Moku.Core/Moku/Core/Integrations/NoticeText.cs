using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Moku.Core.Integrations;

public sealed record NoticeText(string Title, IReadOnlyList<string> Lines)
{
	public string Body => string.Join("  ", Lines);

	public const int MaxLines = 24;

	public const int MaxLineLength = 1000;

	public const string Separator = "  ";

	public static readonly NoticeText Empty = new NoticeText("", Array.Empty<string>());

	private static readonly char[] LineBreaks = new char[4] { '\r', '\n', '\u2028', '\u2029' };

	private static readonly char[] TitleBreaks;

	public static NoticeText FromToast(IEnumerable<string?> elements, string fallbackTitle)
	{
		string text = "";
		List<string> list = new List<string>();
		foreach (string item in elements ?? Array.Empty<string>())
		{
			if (string.IsNullOrWhiteSpace(item))
			{
				continue;
			}
			if (text.Length == 0)
			{
				text = OneLine(item);
				continue;
			}
			foreach (string item2 in SplitLines(item))
			{
				if (list.Count == 24)
				{
					break;
				}
				list.Add(item2);
			}
		}
		return new NoticeText((text.Length > 0) ? text : (fallbackTitle ?? "").Trim(), list);
	}

	public static IReadOnlyList<string> SplitLines(string? body)
	{
		if (string.IsNullOrWhiteSpace(body))
		{
			return Array.Empty<string>();
		}
		List<string> list = new List<string>();
		string[] array = body.Split(LineBreaks, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		foreach (string line in array)
		{
			if (list.Count == 24)
			{
				break;
			}
			list.Add(Cut(line));
		}
		return list;
	}

	private static string OneLine(string text)
	{
		return Cut(string.Join(' ', text.Split(TitleBreaks, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)));
	}

	private static string Cut(string line)
	{
		if (line.Length <= 1000)
		{
			return line;
		}
		return line[..(char.IsHighSurrogate(line[999]) ? 999 : 1000)].TrimEnd() + "…";
	}

	[CompilerGenerated]
	private NoticeText(NoticeText original)
	{
		Title = original.Title;
		Lines = original.Lines;
	}

	static NoticeText()
	{
		char[] lineBreaks = LineBreaks;
		int num = 0;
		char[] array = new char[1 + lineBreaks.Length];
		ReadOnlySpan<char> readOnlySpan = new ReadOnlySpan<char>(lineBreaks);
		readOnlySpan.CopyTo(new Span<char>(array).Slice(num, readOnlySpan.Length));
		num += readOnlySpan.Length;
		array[num] = '\t';
		TitleBreaks = array;
	}
}
