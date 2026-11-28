using System;
using System.Collections.Frozen;
using System.Collections.Generic;

namespace Moku.Core.Rules;

public sealed class RuleSet
{
	public static readonly RuleSet Empty = new RuleSet(Array.Empty<(string?, RuleBehaviour)>());

	private readonly FrozenDictionary<string, RuleBehaviour> _byName;

	private readonly FrozenDictionary<string, RuleBehaviour>.AlternateLookup<ReadOnlySpan<char>> _lookup;

	public int Count => _byName.Count;

	public RuleSet(IEnumerable<(string? Process, RuleBehaviour Behaviour)> rules)
	{
		Dictionary<string, RuleBehaviour> dict = new Dictionary<string, RuleBehaviour>(StringComparer.OrdinalIgnoreCase);
		foreach (var rule in rules)
		{
			string text = AppRules.NormalizeProcess(rule.Process);
			if (text.Length > 0)
			{
				dict.TryAdd(text, rule.Behaviour);
			}
		}
		_byName = dict.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
		_lookup = _byName.GetAlternateLookup<ReadOnlySpan<char>>();
	}

	public RuleBehaviour? Match(string? process)
	{
		if (string.IsNullOrEmpty(process) || _byName.Count == 0)
		{
			return null;
		}
		ReadOnlySpan<char> key = AppRules.TrimProcessSpan(process);
		if (key.IsEmpty)
		{
			return null;
		}
		return _lookup.TryGetValue(key, out var value) ? value : null;
	}
}
