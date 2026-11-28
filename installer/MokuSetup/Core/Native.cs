using System.Runtime.InteropServices;
using System.Text;

namespace MokuSetup.Core;

/// <summary>The Win32 calls the installer needs. Nothing here needs administrator rights.</summary>
internal static class Native
{
	// --- DWM: dark caption buttons and the Mica backdrop ---

	public const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
	public const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
	public const int DWMWA_BORDER_COLOR = 34;
	public const int DWMWA_CAPTION_COLOR = 35;
	public const int DWMWA_SYSTEMBACKDROP_TYPE = 38;
	public const int DWMWA_MICA_EFFECT = 1029;
	public const int DWMSBT_MAINWINDOW = 2;

	[StructLayout(LayoutKind.Sequential)]
	public struct MARGINS
	{
		public int Left, Right, Top, Bottom;
	}

	[DllImport("dwmapi.dll")]
	public static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);

	[DllImport("dwmapi.dll")]
	public static extern int DwmExtendFrameIntoClientArea(nint hwnd, ref MARGINS margins);

	// --- Windows of a process ---

	public const uint WM_CLOSE = 0x0010;

	public delegate bool EnumWindowsProc(nint hwnd, nint lParam);

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool EnumWindows(EnumWindowsProc callback, nint lParam);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	public static extern int GetClassNameW(nint hwnd, StringBuilder name, int max);

	[DllImport("user32.dll")]
	public static extern uint GetWindowThreadProcessId(nint hwnd, out uint processId);

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool PostMessageW(nint hwnd, uint msg, nint wParam, nint lParam);

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool SetForegroundWindow(nint hwnd);

	// --- Process image path without PROCESS_VM_READ ---

	private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern nint OpenProcess(uint access, bool inherit, uint processId);

	[DllImport("kernel32.dll")]
	private static extern bool CloseHandle(nint handle);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern bool QueryFullProcessImageNameW(nint process, uint flags, StringBuilder name, ref uint size);

	/// <summary>The full path of a process's exe, or null when it cannot be read.</summary>
	public static string? ProcessPath(int processId)
	{
		nint handle = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)processId);
		if (handle == 0)
		{
			return null;
		}
		try
		{
			StringBuilder name = new StringBuilder(1024);
			uint size = (uint)name.Capacity;
			return QueryFullProcessImageNameW(handle, 0, name, ref size) ? name.ToString(0, (int)size) : null;
		}
		finally
		{
			CloseHandle(handle);
		}
	}

	// --- Shell ---

	[DllImport("shell32.dll")]
	public static extern void SHChangeNotify(int eventId, uint flags, nint item1, nint item2);

	public const int SHCNE_ASSOCCHANGED = 0x08000000;

	// --- Authenticode (WinVerifyTrust) ---

	private static readonly Guid WintrustActionGenericVerifyV2 = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct WINTRUST_FILE_INFO
	{
		public uint cbStruct;
		public string pcwszFilePath;
		public nint hFile;
		public nint pgKnownSubject;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct WINTRUST_DATA
	{
		public uint cbStruct;
		public nint pPolicyCallbackData;
		public nint pSIPClientData;
		public uint dwUIChoice;
		public uint fdwRevocationChecks;
		public uint dwUnionChoice;
		public nint pFile;
		public uint dwStateAction;
		public nint hWVTStateData;
		public nint pwszURLReference;
		public uint dwProvFlags;
		public uint dwUIContext;
		public nint pSignatureSettings;
	}

	[DllImport("wintrust.dll", CharSet = CharSet.Unicode)]
	private static extern int WinVerifyTrust(nint hwnd, ref Guid action, ref WINTRUST_DATA data);

	/// <summary>True when the file carries a valid Authenticode signature that chains to a trusted root.</summary>
	public static bool HasValidSignature(string path)
	{
		WINTRUST_FILE_INFO file = new WINTRUST_FILE_INFO
		{
			cbStruct = (uint)Marshal.SizeOf<WINTRUST_FILE_INFO>(),
			pcwszFilePath = path
		};
		nint filePtr = Marshal.AllocHGlobal(Marshal.SizeOf<WINTRUST_FILE_INFO>());
		try
		{
			Marshal.StructureToPtr(file, filePtr, false);
			WINTRUST_DATA data = new WINTRUST_DATA
			{
				cbStruct = (uint)Marshal.SizeOf<WINTRUST_DATA>(),
				dwUIChoice = 2, // WTD_UI_NONE
				fdwRevocationChecks = 0, // WTD_REVOKE_NONE
				dwUnionChoice = 1, // WTD_CHOICE_FILE
				pFile = filePtr,
				dwStateAction = 0,
				dwProvFlags = 0x00000080 // WTD_CACHE_ONLY_URL_RETRIEVAL
			};
			Guid action = WintrustActionGenericVerifyV2;
			return WinVerifyTrust(-1, ref action, ref data) == 0;
		}
		finally
		{
			Marshal.DestroyStructure<WINTRUST_FILE_INFO>(filePtr);
			Marshal.FreeHGlobal(filePtr);
		}
	}
}
