using System;
using System.Collections.Generic;

namespace Moku.Core.Rules;

public static class AppRules
{
	public static ReadOnlySpan<char> TrimProcessSpan(string? input)
	{
		if (string.IsNullOrWhiteSpace(input))
		{
			return default;
		}
		ReadOnlySpan<char> span = input.AsSpan().Trim();
		int num = span.LastIndexOfAny('\\', '/');
		if (num >= 0)
		{
			span = span.Slice(num + 1);
		}
		if (span.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
		{
			span = span.Slice(0, span.Length - 4);
		}
		return span;
	}

	public static string NormalizeProcess(string? input)
	{
		ReadOnlySpan<char> span = TrimProcessSpan(input);
		return span.IsEmpty ? "" : span.ToString().ToLowerInvariant();
	}

	public static RuleBehaviour? Match(IEnumerable<(string? Process, RuleBehaviour Behaviour)> rules, string process)
	{
		if (string.IsNullOrEmpty(process))
		{
			return null;
		}
		string text = NormalizeProcess(process);
		if (text.Length == 0)
		{
			return null;
		}
		foreach (var (input, value) in rules)
		{
			if (NormalizeProcess(input) == text)
			{
				return value;
			}
		}
		return null;
	}
}
