using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices.ComTypes;
using System.Windows;

namespace Moku.Platform;

internal sealed class OleDragDrop : IDropTarget, IDisposable
{
	private sealed class DropSource : IDropSource
	{
		public int QueryContinueDrag(bool escapePressed, uint keyState)
		{
			if (escapePressed)
			{
				return 262401;
			}
			if ((keyState & 1) != 0)
			{
				return 0;
			}
			return 262400;
		}

		public int GiveFeedback(uint effect)
		{
			return 262402;
		}
	}

	private const uint DropEffectNone = 0u;

	private const uint DropEffectCopy = 1u;

	private const uint DropEffectLink = 4u;

	private const int DragDropSOk = 0;

	private const int DragDropSDrop = 262400;

	private const int DragDropSCancel = 262401;

	private const int DragDropSUseDefaultCursors = 262402;

	private const uint MkLButton = 1u;

	private readonly nint _window;

	private bool _registered;

	private bool _oleInitialized;

	private bool _dragHasFiles;

	public event Action<bool>? DragHover;

	public event Action<IReadOnlyList<string>>? Dropped;

	public OleDragDrop(nint window)
	{
		_window = window;
		int num = Win32.OleInitialize(0);
		if (num < 0)
		{
			Log.Write($"OleInitialize failed: 0x{num:X8}");
			return;
		}
		_oleInitialized = true;
		num = Win32.RegisterDragDrop(window, this);
		_registered = num == 0;
		if (!_registered)
		{
			Log.Write($"RegisterDragDrop failed: 0x{num:X8}");
		}
	}

	int IDropTarget.DragEnter(System.Runtime.InteropServices.ComTypes.IDataObject dataObject, uint keyState, POINTL point, ref uint effect)
	{
		_dragHasFiles = ExtractFiles(dataObject).Count > 0;
		effect = (_dragHasFiles ? 1u : 0u);
		if (_dragHasFiles)
		{
			this.DragHover?.Invoke(obj: true);
		}
		return 0;
	}

	int IDropTarget.DragOver(uint keyState, POINTL point, ref uint effect)
	{
		effect = (_dragHasFiles ? 1u : 0u);
		return 0;
	}

	int IDropTarget.DragLeave()
	{
		if (_dragHasFiles)
		{
			this.DragHover?.Invoke(obj: false);
		}
		_dragHasFiles = false;
		return 0;
	}

	int IDropTarget.Drop(System.Runtime.InteropServices.ComTypes.IDataObject dataObject, uint keyState, POINTL point, ref uint effect)
	{
		IReadOnlyList<string> readOnlyList = ExtractFiles(dataObject);
		Log.Write($"Drop: {readOnlyList.Count} path(s)");
		effect = ((readOnlyList.Count > 0) ? 1u : 0u);
		_dragHasFiles = false;
		this.DragHover?.Invoke(obj: false);
		if (readOnlyList.Count > 0)
		{
			this.Dropped?.Invoke(readOnlyList);
		}
		return 0;
	}

	private static IReadOnlyList<string> ExtractFiles(System.Runtime.InteropServices.ComTypes.IDataObject dataObject)
	{
		try
		{
			DataObject dataObject2 = new DataObject(dataObject);
			if (dataObject2.GetDataPresent(DataFormats.FileDrop) && dataObject2.GetData(DataFormats.FileDrop) is string[] source)
			{
				return source.Where((string p) => !string.IsNullOrWhiteSpace(p)).ToArray();
			}
		}
		catch (Exception ex)
		{
			Log.Write("Drop data unreadable: " + ex.Message);
		}
		return Array.Empty<string>();
	}

	public static bool DragFiles(IReadOnlyList<string> paths)
	{
		if (paths.Count == 0)
		{
			return false;
		}
		try
		{
			uint effect;
			return Win32.DoDragDrop(new DataObject(DataFormats.FileDrop, paths.ToArray()), new DropSource(), 5u, out effect) == 262400 && effect != 0;
		}
		catch (Exception ex)
		{
			Log.Write("Drag out failed: " + ex.Message);
			return false;
		}
	}

	public void Dispose()
	{
		if (_registered)
		{
			Win32.RevokeDragDrop(_window);
		}
		_registered = false;
		if (_oleInitialized)
		{
			Win32.OleUninitialize();
		}
		_oleInitialized = false;
	}
}
