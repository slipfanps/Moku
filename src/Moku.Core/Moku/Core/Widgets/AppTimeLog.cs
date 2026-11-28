using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace Moku.Core.Widgets;

public sealed record AppTimeLog(DateOnly Day, IReadOnlyList<AppTimeEntry> Entries)
{
	public TimeSpan Total => Entries.Aggregate(TimeSpan.Zero, (TimeSpan sum, AppTimeEntry e) => sum + e.Time);

	public TimeSpan GameTotal => Entries.Where((AppTimeEntry e) => e.Game).Aggregate(TimeSpan.Zero, (TimeSpan sum, AppTimeEntry e) => sum + e.Time);

	public static AppTimeLog Start(DateOnly day)
	{
		return new AppTimeLog(day, Array.Empty<AppTimeEntry>());
	}

	public AppTimeLog Add(DateOnly day, string app, TimeSpan time, bool game)
	{
		if (string.IsNullOrWhiteSpace(app) || time <= TimeSpan.Zero)
		{
			if (!(day > Day))
			{
				return this;
			}
			return Start(day);
		}
		if (day < Day)
		{
			return this;
		}
		IReadOnlyList<AppTimeEntry> readOnlyList;
		if (!(day > Day))
		{
			readOnlyList = Entries;
		}
		else
		{
			IReadOnlyList<AppTimeEntry> readOnlyList2 = Array.Empty<AppTimeEntry>();
			readOnlyList = readOnlyList2;
		}
		IReadOnlyList<AppTimeEntry> readOnlyList3 = readOnlyList;
		AppTimeEntry known = readOnlyList3.FirstOrDefault((AppTimeEntry e) => string.Equals(e.App, app, StringComparison.OrdinalIgnoreCase));
		List<AppTimeEntry> list2;
		if ((object)known == null)
		{
			IReadOnlyList<AppTimeEntry> readOnlyList2 = readOnlyList3;
			int num = 1 + readOnlyList2.Count;
			List<AppTimeEntry> list = new List<AppTimeEntry>(num);
			CollectionsMarshal.SetCount(list, num);
			Span<AppTimeEntry> span = CollectionsMarshal.AsSpan(list);
			int num2 = 0;
			foreach (AppTimeEntry item in readOnlyList2)
			{
				span[num2] = item;
				num2++;
			}
			span[num2] = new AppTimeEntry(app, time, game);
			list2 = list;
		}
		else
		{
			list2 = readOnlyList3.Select((AppTimeEntry e) => ((object)e != known) ? e : e with
			{
				Time = e.Time + time,
				Game = (e.Game || game)
			}).ToList();
		}
		List<AppTimeEntry> entries = list2;
		return new AppTimeLog(day, entries);
	}

	public AppTimeLog On(DateOnly today)
	{
		if (!(today > Day))
		{
			return this;
		}
		return Start(today);
	}

	public IReadOnlyList<AppTimeEntry> Top(int count)
	{
		List<AppTimeEntry> list = new List<AppTimeEntry>();
		list.AddRange(Entries.OrderByDescending((AppTimeEntry e) => e.Time).Take(count));
		return new _003C_003Ez__ReadOnlyList<AppTimeEntry>(list);
	}

	public IReadOnlyList<AppTimeEntry> TopGames(int count)
	{
		List<AppTimeEntry> list = new List<AppTimeEntry>();
		list.AddRange((from e in Entries
			where e.Game
			orderby e.Time descending
			select e).Take(count));
		return new _003C_003Ez__ReadOnlyList<AppTimeEntry>(list);
	}

	public static string Format(TimeSpan time)
	{
		if (time.TotalHours >= 1.0)
		{
			return $"{(int)time.TotalHours}h {time.Minutes:00}m";
		}
		return $"{(int)time.TotalMinutes}m";
	}
}
