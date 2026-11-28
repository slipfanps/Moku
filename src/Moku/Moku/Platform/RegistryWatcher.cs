using System;
using System.CodeDom.Compiler;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Threading;

namespace Moku.Platform;

internal sealed partial class RegistryWatcher : IDisposable
{
	private const uint HKEY_CURRENT_USER = 2147483649u;

	private const uint KEY_NOTIFY = 16u;

	private const uint KEY_READ = 131097u;

	private const uint REG_NOTIFY_CHANGE_NAME = 1u;

	private const uint REG_NOTIFY_CHANGE_LAST_SET = 4u;

	private const uint REG_NOTIFY_THREAD_AGNOSTIC = 268435456u;

	private const uint INFINITE = uint.MaxValue;

	private readonly nint _key;

	private readonly nint _changed;

	private readonly nint _stop;

	private readonly Thread? _thread;

	private volatile bool _disposed;

	public bool IsWatching => _key != 0;

	public event Action? Changed;

	[LibraryImport("advapi32.dll", EntryPoint = "RegOpenKeyExW", StringMarshalling = StringMarshalling.Utf16)]
	private static partial int RegOpenKeyEx(uint key, string subKey, uint options, uint desired, out nint result);

	[LibraryImport("advapi32.dll", EntryPoint = "RegNotifyChangeKeyValue")]
	private static partial int RegNotifyChangeKeyValue(nint key, [MarshalAs(UnmanagedType.Bool)] bool watchSubtree, uint filter, nint eventHandle, [MarshalAs(UnmanagedType.Bool)] bool asynchronous);

	[LibraryImport("advapi32.dll", EntryPoint = "RegCloseKey")]
	private static partial int RegCloseKey(nint key);

	[LibraryImport("kernel32.dll", EntryPoint = "CreateEventW", StringMarshalling = StringMarshalling.Utf16)]
	private static partial nint CreateEvent(nint attributes, [MarshalAs(UnmanagedType.Bool)] bool manualReset, [MarshalAs(UnmanagedType.Bool)] bool initialState, string? name);

	[LibraryImport("kernel32.dll", EntryPoint = "SetEvent")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static partial bool SetEvent(nint handle);

	[LibraryImport("kernel32.dll", EntryPoint = "CloseHandle")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static partial bool CloseHandle(nint handle);

	[LibraryImport("kernel32.dll", EntryPoint = "WaitForMultipleObjects")]
	private static partial uint WaitForMultipleObjects(uint count, nint[] handles, [MarshalAs(UnmanagedType.Bool)] bool waitAll, uint milliseconds);

	public RegistryWatcher(string subKeyUnderCurrentUser)
	{
		if (RegOpenKeyEx(2147483649u, subKeyUnderCurrentUser, 0u, 131097u, out _key) != 0)
		{
			_key = 0;
			return;
		}
		_changed = CreateEvent(0, manualReset: false, initialState: false, null);
		_stop = CreateEvent(0, manualReset: true, initialState: false, null);
		_thread = new Thread(Watch)
		{
			IsBackground = true,
			Name = "Moku registry watch"
		};
		_thread.Start();
	}

	private void Watch()
	{
		nint[] handles = new nint[2] { _changed, _stop };
		while (!_disposed && RegNotifyChangeKeyValue(_key, watchSubtree: true, 268435461u, _changed, asynchronous: true) == 0)
		{
			uint num = WaitForMultipleObjects(2u, handles, waitAll: false, uint.MaxValue);
			if (_disposed || num != 0)
			{
				break;
			}
			try
			{
				this.Changed?.Invoke();
			}
			catch (Exception ex)
			{
				Log.Write("Registry watch: " + ex);
			}
		}
	}

	public void Dispose()
	{
		if (!_disposed)
		{
			_disposed = true;
			if (_stop != 0)
			{
				SetEvent(_stop);
			}
			_thread?.Join(1000);
			if (_key != 0)
			{
				RegCloseKey(_key);
			}
			if (_changed != 0)
			{
				CloseHandle(_changed);
			}
			if (_stop != 0)
			{
				CloseHandle(_stop);
			}
		}
	}
}
