using System;
using System.Runtime.InteropServices;

namespace Moku.Services;

internal static class FocusAssist
{
	[ComImport]
	[Guid("6bff4732-81ec-4ffb-ae67-b6c1bc29631f")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IQuietHoursSettings
	{
		[PreserveSig]
		int get_UserSelectedProfile([MarshalAs(UnmanagedType.LPWStr)] out string profileId);

		[PreserveSig]
		int put_UserSelectedProfile([MarshalAs(UnmanagedType.LPWStr)] string profileId);
	}

	public const string Off = "Microsoft.QuietHoursProfile.Unrestricted";

	public const string On = "Microsoft.QuietHoursProfile.PriorityOnly";

	private static readonly Guid QuietHoursSettingsClsid = new Guid("f53321fa-34f8-4b7f-b9a3-361877cb94cf");

	private const ulong ActiveProfileState = 973628810547108981uL;

	public static bool IsAvailable => State().HasValue;

	[DllImport("ntdll.dll")]
	private static extern int NtQueryWnfStateData(ref ulong stateName, nint typeId, nint explicitScope, out uint changeStamp, out int buffer, ref uint bufferSize);

	public static int? State()
	{
		ulong stateName = 973628810547108981uL;
		uint bufferSize = 4u;
		if (NtQueryWnfStateData(ref stateName, 0, 0, out var _, out var buffer, ref bufferSize) != 0 || bufferSize != 4 || buffer < 0 || buffer > 2)
		{
			return null;
		}
		return buffer;
	}

	public static bool IsOn()
	{
		int? num = State();
		if (num.HasValue)
		{
			return num.GetValueOrDefault() > 0;
		}
		return false;
	}

	public static bool? Toggle()
	{
		bool flag = !IsOn();
		try
		{
			Type typeFromCLSID = Type.GetTypeFromCLSID(QuietHoursSettingsClsid);
			if ((object)typeFromCLSID == null || !(Activator.CreateInstance(typeFromCLSID) is IQuietHoursSettings quietHoursSettings))
			{
				return null;
			}
			int num = quietHoursSettings.put_UserSelectedProfile(flag ? "Microsoft.QuietHoursProfile.PriorityOnly" : "Microsoft.QuietHoursProfile.Unrestricted");
			if (num < 0)
			{
				Log.Write($"Focus assist: put_UserSelectedProfile failed 0x{num:X8}");
				return null;
			}
			return flag;
		}
		catch (Exception ex) when (((ex is COMException || ex is InvalidCastException || ex is MissingMethodException) ? 1 : 0) != 0)
		{
			Log.Write("Focus assist: " + ex.Message);
			return null;
		}
	}
}
