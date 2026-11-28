using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Moku.Core.Widgets;

public sealed record ShelfSelection(bool Active, ImmutableHashSet<string> Paths)
{
	private static readonly ImmutableHashSet<string> Empty = ImmutableHashSet.Create((IEqualityComparer<string>?)StringComparer.OrdinalIgnoreCase);

	public static ShelfSelection None { get; } = new ShelfSelection(Active: false, Empty);

	public ShelfSelection Start()
	{
		if (!Active)
		{
			return this with
			{
				Active = true
			};
		}
		return this;
	}

	public ShelfSelection Stop()
	{
		return None;
	}

	public bool IsSelected(string path)
	{
		return Paths.Contains(path);
	}

	public ShelfSelection Toggle(string path)
	{
		return new ShelfSelection(Active: true, Paths.Contains(path) ? Paths.Remove(path) : Paths.Add(path));
	}

	public ShelfSelection All(IEnumerable<string> shelf)
	{
		return new ShelfSelection(Active: true, Empty.Union(shelf));
	}

	public ShelfSelection Clear()
	{
		return this with
		{
			Paths = Empty
		};
	}

	public bool AllSelected(IReadOnlyList<string> shelf)
	{
		if (shelf.Count > 0)
		{
			return shelf.All(Paths.Contains);
		}
		return false;
	}

	public ShelfSelection Keep(IReadOnlyList<string> shelf)
	{
		if (shelf.Count == 0)
		{
			if (!Active && Paths.IsEmpty)
			{
				return this;
			}
			return None;
		}
		ImmutableHashSet<string> immutableHashSet = Paths.Intersect(shelf);
		if (immutableHashSet.Count != Paths.Count)
		{
			return this with
			{
				Paths = immutableHashSet
			};
		}
		return this;
	}

	public IReadOnlyList<string> ToDrag(IReadOnlyList<string> shelf, string pressed)
	{
		if (!Active)
		{
			return new _003C_003Ez__ReadOnlySingleElementList<string>(pressed);
		}
		ImmutableHashSet<string> immutableHashSet = Paths.Add(pressed);
		List<string> list = new List<string>();
		list.AddRange(shelf.Where(immutableHashSet.Contains));
		return new _003C_003Ez__ReadOnlyList<string>(list);
	}

	[CompilerGenerated]
	private ShelfSelection(ShelfSelection original)
	{
		Active = original.Active;
		Paths = original.Paths;
	}
}
