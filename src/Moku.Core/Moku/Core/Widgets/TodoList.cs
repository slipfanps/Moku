using System;
using System.Collections.Generic;
using System.Linq;

namespace Moku.Core.Widgets;

public static class TodoList
{
	public const int MaxItems = 30;

	private const int MaxLength = 200;

	public static IReadOnlyList<TodoItem> Add(IReadOnlyList<TodoItem> items, string text)
	{
		return Add(items, text, NewId());
	}

	public static string NewId()
	{
		return Guid.NewGuid().ToString("n").Substring(0, 8);
	}

	public static IReadOnlyList<TodoItem> Add(IReadOnlyList<TodoItem> items, string text, string id)
	{
		if (items.Any((TodoItem i) => i.Id == id))
		{
			return items;
		}
		string text2 = text.Trim();
		if (text2.Length == 0)
		{
			return items;
		}
		if (items.Count >= 30)
		{
			TodoItem todoItem = items.FirstOrDefault((TodoItem i) => i.Done);
			if ((object)todoItem == null)
			{
				return items;
			}
			items = Remove(items, todoItem.Id);
		}
		if (text2.Length > 200)
		{
			text2 = text2.Substring(0, 200);
		}
		IReadOnlyList<TodoItem> readOnlyList = items;
		int num = 0;
		TodoItem[] array = new TodoItem[1 + readOnlyList.Count];
		foreach (TodoItem item in readOnlyList)
		{
			array[num] = item;
			num++;
		}
		array[num] = new TodoItem(id, text2);
		return new _003C_003Ez__ReadOnlyArray<TodoItem>(array);
	}

	public static IReadOnlyList<TodoItem> Toggle(IReadOnlyList<TodoItem> items, string id)
	{
		if (!items.Any((TodoItem i) => i.Id == id))
		{
			return items;
		}
		List<TodoItem> list = new List<TodoItem>();
		list.AddRange(items.Select((TodoItem i) => (!(i.Id == id)) ? i : i with
		{
			Done = !i.Done
		}));
		return new _003C_003Ez__ReadOnlyList<TodoItem>(list);
	}

	public static IReadOnlyList<TodoItem> Remove(IReadOnlyList<TodoItem> items, string id)
	{
		List<TodoItem> list = new List<TodoItem>();
		list.AddRange(items.Where((TodoItem i) => i.Id != id));
		return new _003C_003Ez__ReadOnlyList<TodoItem>(list);
	}

	public static IReadOnlyList<TodoItem> ClearDone(IReadOnlyList<TodoItem> items)
	{
		List<TodoItem> list = new List<TodoItem>();
		list.AddRange(items.Where((TodoItem i) => !i.Done));
		return new _003C_003Ez__ReadOnlyList<TodoItem>(list);
	}

	public static IReadOnlyList<TodoItem> ForDisplay(IReadOnlyList<TodoItem> items)
	{
		List<TodoItem> list = new List<TodoItem>();
		list.AddRange(items.Where((TodoItem i) => !i.Done));
		list.AddRange(items.Where((TodoItem i) => i.Done));
		return new _003C_003Ez__ReadOnlyList<TodoItem>(list);
	}
}
