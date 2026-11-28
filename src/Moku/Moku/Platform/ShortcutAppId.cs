using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Moku.Platform;

internal static class ShortcutAppId
{
	private struct PropertyKey
	{
		public Guid FormatId;

		public uint PropertyId;
	}

	[ComImport]
	[Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IPropertyStore
	{
		int GetCount(out uint count);

		int GetAt(uint index, out PropertyKey key);

		int GetValue(ref PropertyKey key, nint value);

		int SetValue(ref PropertyKey key, nint value);

		int Commit();
	}

	[ComImport]
	[Guid("0000010b-0000-0000-C000-000000000046")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IPersistFile
	{
		void GetClassID(out Guid classId);

		[PreserveSig]
		int IsDirty();

		void Load([MarshalAs(UnmanagedType.LPWStr)] string file, int mode);

		void Save([MarshalAs(UnmanagedType.LPWStr)] string file, [MarshalAs(UnmanagedType.Bool)] bool remember);

		void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string file);

		void GetCurFile([MarshalAs(UnmanagedType.LPWStr)] out string file);
	}

	[ComImport]
	[Guid("00021401-0000-0000-C000-000000000046")]
	private class ShellLink
	{
	}

	[CompilerGenerated]
	private sealed class _003CShortcuts_003Ed__8 : IEnumerable<string>, IEnumerable, IEnumerator<string>, IEnumerator, IDisposable
	{
		private int _003C_003E1__state;

		private string _003C_003E2__current;

		private int _003C_003El__initialThreadId;

		private string _003Croaming_003E5__2;

		string IEnumerator<string>.Current
		{
			[DebuggerHidden]
			get
			{
				return _003C_003E2__current;
			}
		}

		object IEnumerator.Current
		{
			[DebuggerHidden]
			get
			{
				return _003C_003E2__current;
			}
		}

		[DebuggerHidden]
		public _003CShortcuts_003Ed__8(int _003C_003E1__state)
		{
			this._003C_003E1__state = _003C_003E1__state;
			_003C_003El__initialThreadId = Environment.CurrentManagedThreadId;
		}

		[DebuggerHidden]
		void IDisposable.Dispose()
		{
			_003Croaming_003E5__2 = null;
			_003C_003E1__state = -2;
		}

		private bool MoveNext()
		{
			switch (_003C_003E1__state)
			{
			default:
				return false;
			case 0:
				_003C_003E1__state = -1;
				_003Croaming_003E5__2 = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
				_003C_003E2__current = Path.Combine(_003Croaming_003E5__2, "Microsoft\\Windows\\Start Menu\\Programs\\Moku\\Moku.lnk");
				_003C_003E1__state = 1;
				return true;
			case 1:
				_003C_003E1__state = -1;
				_003C_003E2__current = Path.Combine(_003Croaming_003E5__2, "Microsoft\\Internet Explorer\\Quick Launch\\User Pinned\\TaskBar\\Moku.lnk");
				_003C_003E1__state = 2;
				return true;
			case 2:
				_003C_003E1__state = -1;
				_003C_003E2__current = Path.Combine(_003Croaming_003E5__2, "Microsoft\\Windows\\Start Menu\\Programs\\Startup\\Moku.lnk");
				_003C_003E1__state = 3;
				return true;
			case 3:
				_003C_003E1__state = -1;
				_003C_003E2__current = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "Moku.lnk");
				_003C_003E1__state = 4;
				return true;
			case 4:
				_003C_003E1__state = -1;
				return false;
			}
		}

		bool IEnumerator.MoveNext()
		{
			//ILSpy generated this explicit interface implementation from .override directive in MoveNext
			return this.MoveNext();
		}

		[DebuggerHidden]
		void IEnumerator.Reset()
		{
			throw new NotSupportedException();
		}

		[DebuggerHidden]
		IEnumerator<string> IEnumerable<string>.GetEnumerator()
		{
			if (_003C_003E1__state == -2 && _003C_003El__initialThreadId == Environment.CurrentManagedThreadId)
			{
				_003C_003E1__state = 0;
				return this;
			}
			return new _003CShortcuts_003Ed__8(0);
		}

		[DebuggerHidden]
		IEnumerator IEnumerable.GetEnumerator()
		{
			return ((IEnumerable<string>)this).GetEnumerator();
		}
	}

	private static readonly Guid AppUserModel = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3");

	private const uint AppIdProperty = 5u;

	private const int PropVariantBytes = 32;

	private const int ReadWrite = 2;

	[IteratorStateMachine(typeof(_003CShortcuts_003Ed__8))]
	private static IEnumerable<string> Shortcuts()
	{
		//yield-return decompiler failed: Unexpected instruction in Iterator.Dispose()
		return new _003CShortcuts_003Ed__8(-2);
	}

	public static void StripAll()
	{
		foreach (string item in Shortcuts())
		{
			if (File.Exists(item))
			{
				try
				{
					Strip(item);
				}
				catch (Exception ex)
				{
					Log.Write("Shortcut app id (" + Path.GetFileName(item) + "): " + ex.Message);
				}
			}
		}
	}

	private static void Strip(string path)
	{
		object obj = new ShellLink();
		nint num = IntPtr.Zero;
		try
		{
			((IPersistFile)obj).Load(path, 2);
			IPropertyStore propertyStore = (IPropertyStore)obj;
			num = Marshal.AllocCoTaskMem(32);
			for (int i = 0; i < 32; i++)
			{
				Marshal.WriteByte(num, i, 0);
			}
			PropertyKey propertyKey = default(PropertyKey);
			propertyKey.FormatId = AppUserModel;
			propertyKey.PropertyId = 5u;
			PropertyKey key = propertyKey;
			if (propertyStore.SetValue(ref key, num) == 0 && propertyStore.Commit() == 0)
			{
				((IPersistFile)obj).Save(path, remember: true);
			}
		}
		finally
		{
			if (num != IntPtr.Zero)
			{
				Marshal.FreeCoTaskMem(num);
			}
			Marshal.ReleaseComObject(obj);
		}
	}
}
