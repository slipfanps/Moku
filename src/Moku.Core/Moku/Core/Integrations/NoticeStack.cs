using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Moku.Core.Integrations;

public sealed record NoticeStack<T>(IReadOnlyList<T> Items, int Index) where T : class
{
	public int Count => Items.Count;

	public bool IsStacked => Items.Count > 1;

	public T? Current
	{
		get
		{
			if (Items.Count != 0)
			{
				return Items[Math.Clamp(Index, 0, Items.Count - 1)];
			}
			return null;
		}
	}

	public string Position
	{
		get
		{
			if (Items.Count != 0)
			{
				return $"{Math.Clamp(Index, 0, Items.Count - 1) + 1}/{Items.Count}";
			}
			return "";
		}
	}

	public const int MaxItems = 9;

	public static readonly NoticeStack<T> Empty;

	public static NoticeStack<T> Of(T item)
	{
		return new NoticeStack<T>(new _003C_003Ez__ReadOnlySingleElementList<T>(item), 0);
	}

	public NoticeStack<T> Push(T item)
	{
		List<T> list = new List<T>(Math.Min(Items.Count + 1, 9)) { item };
		for (int i = 0; i < Items.Count; i++)
		{
			if (list.Count >= 9)
			{
				break;
			}
			list.Add(Items[i]);
		}
		return new NoticeStack<T>(list, 0);
	}

	public bool CanFlip(int direction)
	{
		if (direction != 0)
		{
			return Math.Clamp(Index + Math.Sign(direction), 0, Math.Max(0, Items.Count - 1)) != Index;
		}
		return false;
	}

	public NoticeStack<T> Flip(int steps)
	{
		if (Items.Count == 0)
		{
			return this;
		}
		int num = Math.Clamp(Index + steps, 0, Items.Count - 1);
		if (num != Index)
		{
			return this with
			{
				Index = num
			};
		}
		return this;
	}

	public NoticeStack<T> Replace(T old, T replacement)
	{
		int num = -1;
		for (int i = 0; i < Items.Count; i++)
		{
			if (Items[i] == old)
			{
				num = i;
				break;
			}
		}
		if (num < 0)
		{
			return this;
		}
		T[] array = Items.ToArray();
		array[num] = replacement;
		return this with
		{
			Items = array
		};
	}

	[CompilerGenerated]
	private NoticeStack(NoticeStack<T> original)
	{
		Items = original.Items;
		Index = original.Index;
	}

	static NoticeStack()
	{
		Empty = new NoticeStack<T>(Array.Empty<T>(), 0);
	}
}
