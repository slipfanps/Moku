using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32;
using WinRT;
using Windows.Foundation;

namespace Moku.Platform;

internal sealed class SystemSettingSwitch(string id)
{
	private enum Readiness
	{
		Unusable,
		Settling,
		Ready
	}

	private readonly ref struct HString
	{
		public nint Handle { get; }

		public HString(string text)
		{
			Marshal.ThrowExceptionForHR(WindowsCreateString(text, text.Length, out var handle));
			Handle = handle;
		}

		public void Dispose()
		{
			WindowsDeleteString(Handle);
		}
	}

	private static readonly Guid SettingItemIid = new Guid("40C037CC-D8BF-489E-8697-D66BAA3221BF");

	private const int BooleanType = 3;

	private const long SettleMs = 2000L;

	private const long RetryLoadMs = 30000L;

	private const int SlotType = 7;

	private const int SlotIsEnabled = 9;

	private const int SlotIsApplicable = 10;

	private const int SlotIsUpdating = 12;

	private const int SlotGetValue = 13;

	private const int SlotSetValue = 14;

	private nint _item;

	private long _loadedAt;

	private long _nextLoadAt;

	private bool? _last;

	private bool _loadFailureLogged;

	private bool _unusableLogged;

	private bool _errorLogged;

	public bool? Read()
	{
		try
		{
			return State() switch
			{
				Readiness.Ready => _last = ReadValue() ?? _last, 
				Readiness.Settling => _last, 
				_ => _last = null, 
			};
		}
		catch (Exception ex) when (((ex is COMException || ex is InvalidCastException || ex is ArgumentException || ex is OutOfMemoryException) ? 1 : 0) != 0)
		{
			LogError(ex);
			return _last = null;
		}
	}

	public unsafe bool Write(bool on)
	{
		try
		{
			if (State() != Readiness.Ready)
			{
				return false;
			}
			using HString hString = new HString("Value");
			nint num = MarshalInspectable<object>.FromManaged(PropertyValue.CreateBoolean(on));
			try
			{
				int num2 = ((delegate* unmanaged[Stdcall]<nint, nint, nint, int>)Slot(14))(_item, hString.Handle, num);
				if (num2 < 0)
				{
					Log.Write($"{id}: Windows refused the change (0x{num2:X8})");
					return false;
				}
				_last = on;
				return true;
			}
			finally
			{
				Marshal.Release(num);
			}
		}
		catch (Exception ex) when (((ex is COMException || ex is InvalidCastException || ex is ArgumentException || ex is OutOfMemoryException) ? 1 : 0) != 0)
		{
			LogError(ex);
			return false;
		}
	}

	private unsafe bool? ReadValue()
	{
		using HString hString = new HString("Value");
		nint num = default(nint);
		if (((delegate* unmanaged[Stdcall]<nint, nint, nint*, int>)Slot(13))(_item, hString.Handle, &num) < 0 || num == 0)
		{
			return null;
		}
		try
		{
			return MarshalInspectable<object>.FromAbi(num) as bool?;
		}
		finally
		{
			Marshal.Release(num);
		}
	}

	private Readiness State()
	{
		long tickCount = Environment.TickCount64;
		if (_item == 0)
		{
			if (tickCount < _nextLoadAt)
			{
				return Readiness.Unusable;
			}
			_item = Load();
			_loadedAt = tickCount;
			if (_item == 0)
			{
				_nextLoadAt = tickCount + 30000;
				return Readiness.Unusable;
			}
		}
		if (Flag(12))
		{
			return Readiness.Settling;
		}
		if (Flag(9) && Flag(10))
		{
			return Readiness.Ready;
		}
		if (tickCount - _loadedAt <= 2000)
		{
			return Readiness.Settling;
		}
		if (!_unusableLogged)
		{
			Log.Write($"{id}: Windows says this PC cannot use it (enabled {Flag(9)}, applicable {Flag(10)})");
		}
		_unusableLogged = true;
		return Readiness.Unusable;
	}

	private void LogError(Exception ex)
	{
		if (!_errorLogged)
		{
			Log.Write($"{id}: {ex.GetType().Name} {ex.Message}");
		}
		_errorLogged = true;
	}

	private unsafe nint Load()
	{
		try
		{
			using RegistryKey registryKey = Registry.LocalMachine.OpenSubKey("SOFTWARE\\Microsoft\\SystemSettings\\SettingId\\" + id);
			string text = registryKey?.GetValue("DllPath") as string;
			if (text == null || !string.Equals(Path.GetDirectoryName(text), Environment.SystemDirectory, StringComparison.OrdinalIgnoreCase))
			{
				return Unusable("no handler registered" + ((text == null) ? "" : " in System32"));
			}
			if (!NativeLibrary.TryGetExport(NativeLibrary.Load(text), "GetSetting", out var address))
			{
				return Unusable("the handler has no GetSetting");
			}
			delegate* unmanaged[Stdcall]<nint, nint*, uint, int> delegate_002A = (delegate* unmanaged[Stdcall]<nint, nint*, uint, int>)address;
			nint num = default(nint);
			using (HString hString = new HString(id))
			{
				int num2 = delegate_002A(hString.Handle, &num, 0u);
				if (num2 < 0 || num == 0)
				{
					return Unusable($"GetSetting failed (0x{num2:X8})");
				}
			}
			Guid iid = SettingItemIid;
			nint ppv;
			int num3 = Marshal.QueryInterface(num, in iid, out ppv);
			Marshal.Release(num);
			if (num3 < 0)
			{
				return Unusable("not the ISettingItem this build knows");
			}
			int num4 = default(int);
			if (((delegate* unmanaged[Stdcall]<nint, int*, int>)(*(IntPtr*)((nint)(*(IntPtr*)ppv) + (nint)7 * (nint)sizeof(nint))))(ppv, &num4) < 0 || num4 != 3)
			{
				Marshal.Release(ppv);
				return Unusable($"not an on/off setting (type {num4})");
			}
			return ppv;
		}
		catch (Exception ex) when (((ex is DllNotFoundException || ex is BadImageFormatException || ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException || ex is COMException || ex is ArgumentException || ex is OutOfMemoryException) ? 1 : 0) != 0)
		{
			return Unusable(ex.Message);
		}
	}

	private nint Unusable(string why)
	{
		if (!_loadFailureLogged)
		{
			Log.Write(id + ": unavailable, " + why);
		}
		_loadFailureLogged = true;
		return 0;
	}

	private unsafe nint Slot(int index)
	{
		return *(nint*)((nint)(*(IntPtr*)_item) + (nint)index * (nint)sizeof(nint));
	}

	private unsafe bool Flag(int slot)
	{
		byte b = 0;
		if (((delegate* unmanaged[Stdcall]<nint, byte*, int>)Slot(slot))(_item, &b) >= 0)
		{
			return b != 0;
		}
		return false;
	}

	[DllImport("combase.dll", CharSet = CharSet.Unicode)]
	private static extern int WindowsCreateString(string text, int length, out nint handle);

	[DllImport("combase.dll")]
	private static extern int WindowsDeleteString(nint handle);
}
