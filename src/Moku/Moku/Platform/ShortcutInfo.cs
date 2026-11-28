using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Moku.Platform;

internal static class ShortcutInfo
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

		[PreserveSig]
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
	[Guid("000214F9-0000-0000-C000-000000000046")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IShellLinkW
	{
		void GetPath([Out][MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int size, nint findData, uint flags);
	}

	[ComImport]
	[Guid("00021401-0000-0000-C000-000000000046")]
	private class ShellLink
	{
	}

	private const int MaxPath = 1024;

	private const int PropVariantBytes = 32;

	private const short VtLpwstr = 31;

	private static readonly Guid AppUserModel = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3");

	private const uint AppIdProperty = 5u;

	public static (string Target, string AppId) Read(string shortcutPath)
	{
		object obj = null;
		try
		{
			obj = new ShellLink();
			((IPersistFile)obj).Load(shortcutPath, 0);
			StringBuilder stringBuilder = new StringBuilder(1024);
			((IShellLinkW)obj).GetPath(stringBuilder, stringBuilder.Capacity, 0, 0u);
			return (Target: Environment.ExpandEnvironmentVariables(stringBuilder.ToString()), AppId: AppIdOf((IPropertyStore)obj));
		}
		catch (Exception ex) when (((ex is COMException || ex is IOException || ex is UnauthorizedAccessException || ex is InvalidCastException) ? 1 : 0) != 0)
		{
			Log.Write("Shortcut " + Path.GetFileName(shortcutPath) + ": " + ex.Message);
			return (Target: "", AppId: "");
		}
		finally
		{
			if (obj != null)
			{
				Marshal.ReleaseComObject(obj);
			}
		}
	}

	private static string AppIdOf(IPropertyStore store)
	{
		PropertyKey propertyKey = default(PropertyKey);
		propertyKey.FormatId = AppUserModel;
		propertyKey.PropertyId = 5u;
		PropertyKey key = propertyKey;
		nint num = Marshal.AllocCoTaskMem(32);
		try
		{
			for (int i = 0; i < 32; i++)
			{
				Marshal.WriteByte(num, i, 0);
			}
			if (store.GetValue(ref key, num) != 0)
			{
				return "";
			}
			string result = ((Marshal.ReadInt16(num) == 31) ? (Marshal.PtrToStringUni(Marshal.ReadIntPtr(num, 8)) ?? "") : "");
			PropVariantClear(num);
			return result;
		}
		finally
		{
			Marshal.FreeCoTaskMem(num);
		}
	}

	[DllImport("ole32.dll")]
	private static extern int PropVariantClear(nint value);
}
