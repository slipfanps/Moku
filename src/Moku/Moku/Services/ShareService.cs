using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using WinRT;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

namespace Moku.Services;

internal sealed class ShareService
{
	[ComImport]
	[Guid("3A3DCD6C-3EAB-43DC-BCDE-45671CE800C8")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IDataTransferManagerInterop
	{
		void GetForWindow(nint window, in Guid riid, out nint manager);

		void ShowShareUIForWindow(nint window);
	}

	private static readonly Guid DataTransferManagerIid = new Guid("A5CAEE9B-8708-49D1-8D36-67D25A8DA00C");

	private DataTransferManager? _manager;

	private IDataTransferManagerInterop? _interop;

	private IReadOnlyList<string> _pending = Array.Empty<string>();

	private nint _window;

	public bool IsAvailable { get; private set; }

	public void Attach(nint window)
	{
		_window = window;
		try
		{
			_interop = DataTransferManager.As<IDataTransferManagerInterop>();
			_interop.GetForWindow(window, in DataTransferManagerIid, out var manager);
			_manager = MarshalInterface<DataTransferManager>.FromAbi(manager);
			Marshal.Release(manager);
			_manager.DataRequested += OnDataRequested;
			IsAvailable = true;
		}
		catch (Exception ex)
		{
			Log.Write("Share sheet unavailable: " + ex.Message);
			IsAvailable = false;
		}
	}

	public void Share(IReadOnlyList<string> paths)
	{
		if (!IsAvailable || _interop == null || paths.Count == 0)
		{
			return;
		}
		_pending = paths;
		try
		{
			_interop.ShowShareUIForWindow(_window);
		}
		catch (Exception ex)
		{
			Log.Write("Share sheet would not open: " + ex.Message);
		}
	}

	private void OnDataRequested(DataTransferManager sender, DataRequestedEventArgs args)
	{
		IReadOnlyList<string> pending = _pending;
		if (pending.Count != 0)
		{
			DataRequestDeferral deferral = args.Request.GetDeferral();
			FillAsync(args.Request, pending, deferral);
		}
	}

	private static async Task FillAsync(DataRequest request, IReadOnlyList<string> paths, DataRequestDeferral deferral)
	{
		_ = 1;
		try
		{
			List<IStorageItem> files = new List<IStorageItem>();
			foreach (string path in paths)
			{
				try
				{
					if (Directory.Exists(path))
					{
						List<IStorageItem> list = files;
						list.Add(await StorageFolder.GetFolderFromPathAsync(path));
					}
					else if (File.Exists(path))
					{
						List<IStorageItem> list = files;
						list.Add(await StorageFile.GetFileFromPathAsync(path));
					}
				}
				catch (Exception ex)
				{
					Log.Write("Share skipped " + path + ": " + ex.Message);
				}
			}
			if (files.Count == 0)
			{
				request.FailWithDisplayText("Those files are no longer there.");
				return;
			}
			request.Data.Properties.Title = ((files.Count == 1) ? files[0].Name : $"{files.Count} items");
			request.Data.SetStorageItems(files);
		}
		catch (Exception ex2)
		{
			Log.Write("Share payload failed: " + ex2.Message);
			request.FailWithDisplayText("Those files could not be shared.");
		}
		finally
		{
			deferral.Complete();
		}
	}
}
