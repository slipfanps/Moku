using System;
using System.Collections.Generic;
using SkiaSharp;

namespace Moku.Services;

internal sealed class NoticeLog
{
	public const int Capacity = 24;

	private readonly object _gate = new object();

	private readonly List<NoticeEntry> _entries = new List<NoticeEntry>();

	private readonly List<SKImage> _retired = new List<SKImage>();

	private IReadOnlyList<NoticeEntry> _snapshot = Array.Empty<NoticeEntry>();

	public IReadOnlyList<NoticeEntry> Entries => _snapshot;

	public event Action? Changed;

	public event Action? Added;

	public void Add(NotificationItem item, Action? action = null)
	{
		lock (_gate)
		{
			_entries.Insert(0, new NoticeEntry(item, DateTimeOffset.Now, action));
			while (_entries.Count > 24)
			{
				List<NoticeEntry> entries = _entries;
				Retire(entries[entries.Count - 1]);
				_entries.RemoveAt(_entries.Count - 1);
			}
			_snapshot = new global::_003C_003Ez__ReadOnlyArray<NoticeEntry>(_entries.ToArray());
		}
		this.Added?.Invoke();
		this.Changed?.Invoke();
	}

	public void Remove(NoticeEntry entry)
	{
		lock (_gate)
		{
			if (!_entries.Remove(entry))
			{
				return;
			}
			Retire(entry);
			_snapshot = new global::_003C_003Ez__ReadOnlyArray<NoticeEntry>(_entries.ToArray());
		}
		this.Changed?.Invoke();
	}

	public void Clear()
	{
		lock (_gate)
		{
			foreach (NoticeEntry entry in _entries)
			{
				Retire(entry);
			}
			_entries.Clear();
			_snapshot = Array.Empty<NoticeEntry>();
		}
		this.Changed?.Invoke();
	}

	private void Retire(NoticeEntry entry)
	{
		SKImage icon = entry.Item.Icon;
		if (icon != null)
		{
			_retired.Add(icon);
		}
	}

	public void ReleaseRetired(Func<SKImage, bool> stillShown)
	{
		lock (_gate)
		{
			if (_retired.Count == 0)
			{
				return;
			}
			for (int num = _retired.Count - 1; num >= 0; num--)
			{
				if (!stillShown(_retired[num]))
				{
					_retired[num].Dispose();
					_retired.RemoveAt(num);
				}
			}
		}
	}
}
