using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Moku.Core.Widgets;
using Moku.Platform;

namespace Moku.Services;

internal sealed class ShelfService : IDisposable
{
	public const int Capacity = 12;

	private volatile ShelfItem[] _items = Array.Empty<ShelfItem>();

	private OleDragDrop? _target;

	public IReadOnlyList<ShelfItem> Items => _items;

	public bool IsDragOver { get; private set; }

	public bool Enabled { get; set; } = true;

	public event Action? Changed;

	public event Action<IReadOnlyList<ShelfItem>>? Added;

	public event Action<int>? Overflowed;

	public event Action<bool>? DragHover;

	public void Attach(nint window)
	{
		_target = new OleDragDrop(window);
		_target.DragHover += delegate(bool over)
		{
			if (Enabled)
			{
				IsDragOver = over;
				this.DragHover?.Invoke(over);
			}
		};
		_target.Dropped += delegate(IReadOnlyList<string> paths)
		{
			if (Enabled)
			{
				Add(paths);
			}
		};
	}

	public void Add(IReadOnlyList<string> paths)
	{
		List<ShelfItem> list = new List<ShelfItem>();
		foreach (string path in paths)
		{
			if (!string.IsNullOrWhiteSpace(path))
			{
				bool flag = Directory.Exists(path);
				if (flag || File.Exists(path))
				{
					string fileName = Path.GetFileName(path.TrimEnd('\\', '/'));
					string extension = (flag ? "" : Path.GetExtension(fileName).TrimStart('.').ToUpperInvariant());
					list.Add(new ShelfItem(path, fileName, extension, flag));
				}
			}
		}
		ShelfMerge.Result<ShelfItem> result = ShelfMerge.Merge(_items, list, (ShelfItem i) => i.Path, 12);
		_items = result.Items.ToArray();
		this.Changed?.Invoke();
		if (result.Added.Count > 0)
		{
			this.Added?.Invoke(result.Added);
		}
		if (result.Overflow > 0)
		{
			this.Overflowed?.Invoke(result.Overflow);
		}
	}

	public void RemoveAt(int index)
	{
		ShelfItem[] items = _items;
		if (index >= 0 && index < items.Length)
		{
			ShelfItem[] subArray = items[..index];
			ShelfItem[] subArray2 = items[(index + 1)..];
			int num = 0;
			ShelfItem[] array = new ShelfItem[subArray.Length + subArray2.Length];
			ReadOnlySpan<ShelfItem> readOnlySpan = new ReadOnlySpan<ShelfItem>(subArray);
			readOnlySpan.CopyTo(new Span<ShelfItem>(array).Slice(num, readOnlySpan.Length));
			num += readOnlySpan.Length;
			ReadOnlySpan<ShelfItem> readOnlySpan2 = new ReadOnlySpan<ShelfItem>(subArray2);
			readOnlySpan2.CopyTo(new Span<ShelfItem>(array).Slice(num, readOnlySpan2.Length));
			num += readOnlySpan2.Length;
			_items = array;
			this.Changed?.Invoke();
		}
	}

	public void Clear()
	{
		if (_items.Length != 0)
		{
			_items = Array.Empty<ShelfItem>();
			this.Changed?.Invoke();
		}
	}

	public void Remove(IReadOnlySet<string> paths)
	{
		ShelfItem[] items = _items;
		ShelfItem[] array = items.Where((ShelfItem i) => !paths.Contains(i.Path)).ToArray();
		if (array.Length != items.Length)
		{
			_items = array;
			this.Changed?.Invoke();
		}
	}

	public static void DragOut(IReadOnlyList<string> paths)
	{
		if (paths.Count != 0)
		{
			OleDragDrop.DragFiles(paths);
		}
	}

	public void Open(int index)
	{
		ShelfItem[] items = _items;
		if (index < 0 || index >= items.Length)
		{
			return;
		}
		try
		{
			Process.Start(new ProcessStartInfo(items[index].Path)
			{
				UseShellExecute = true
			});
		}
		catch (Exception ex)
		{
			Log.Write("Shelf open failed: " + ex.Message);
		}
	}

	public void Dispose()
	{
		_target?.Dispose();
	}
}
