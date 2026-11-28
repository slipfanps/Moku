using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;

namespace Moku.Platform;

internal static class BreakawayProcess
{
	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct StartupInfo
	{
		public int cb;

		public string? lpReserved;

		public string? lpDesktop;

		public string? lpTitle;

		public int dwX;

		public int dwY;

		public int dwXSize;

		public int dwYSize;

		public int dwXCountChars;

		public int dwYCountChars;

		public int dwFillAttribute;

		public int dwFlags;

		public short wShowWindow;

		public short cbReserved2;

		public nint lpReserved2;

		public nint hStdInput;

		public nint hStdOutput;

		public nint hStdError;
	}

	private struct StartupInfoEx
	{
		public StartupInfo StartupInfo;

		public nint lpAttributeList;
	}

	private struct ProcessInformation
	{
		public nint hProcess;

		public nint hThread;

		public int dwProcessId;

		public int dwThreadId;
	}

	private const int AppModelErrorNoPackage = 15700;

	private const uint CreateNoWindow = 134217728u;

	private const uint ExtendedStartupInfoPresent = 524288u;

	private const nint ProcThreadAttributeDesktopAppPolicy = 131090;

	private const int DesktopAppBreakawayEnableProcessTree = 1;

	public static bool IsPackaged { get; } = HasPackageIdentity();

	public static int Start(string arguments)
	{
		string text = Environment.ProcessPath ?? throw new InvalidOperationException("no process path");
		nint num = 0;
		nint num2 = 0;
		try
		{
			nint size = 0;
			InitializeProcThreadAttributeList(0, 1, 0, ref size);
			num = Marshal.AllocHGlobal(size);
			if (!InitializeProcThreadAttributeList(num, 1, 0, ref size))
			{
				Marshal.FreeHGlobal(num);
				num = 0;
				throw new Win32Exception(Marshal.GetLastWin32Error());
			}
			num2 = Marshal.AllocHGlobal(4);
			Marshal.WriteInt32(num2, 1);
			if (!UpdateProcThreadAttribute(num, 0u, 131090, num2, 4, 0, 0))
			{
				throw new Win32Exception(Marshal.GetLastWin32Error());
			}
			StartupInfoEx startupInfoEx = default(StartupInfoEx);
			startupInfoEx.lpAttributeList = num;
			StartupInfoEx startupInfo = startupInfoEx;
			startupInfo.StartupInfo.cb = Marshal.SizeOf<StartupInfoEx>();
			if (!CreateProcessW(null, "\"" + text + "\" " + arguments, 0, 0, inheritHandles: false, 134742016u, 0, Path.GetDirectoryName(text), ref startupInfo, out var processInformation))
			{
				throw new Win32Exception(Marshal.GetLastWin32Error());
			}
			CloseHandle(processInformation.hThread);
			CloseHandle(processInformation.hProcess);
			return processInformation.dwProcessId;
		}
		finally
		{
			if (num != 0)
			{
				DeleteProcThreadAttributeList(num);
				Marshal.FreeHGlobal(num);
			}
			if (num2 != 0)
			{
				Marshal.FreeHGlobal(num2);
			}
		}
	}

	private static bool HasPackageIdentity()
	{
		try
		{
			int length = 0;
			return GetCurrentPackageFullName(ref length, null) != 15700;
		}
		catch (EntryPointNotFoundException)
		{
			return false;
		}
	}

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern bool CreateProcessW(string? applicationName, string commandLine, nint processAttributes, nint threadAttributes, bool inheritHandles, uint creationFlags, nint environment, string? currentDirectory, ref StartupInfoEx startupInfo, out ProcessInformation processInformation);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool InitializeProcThreadAttributeList(nint list, int count, int flags, ref nint size);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool UpdateProcThreadAttribute(nint list, uint flags, nint attribute, nint value, nint size, nint previousValue, nint returnSize);

	[DllImport("kernel32.dll")]
	private static extern void DeleteProcThreadAttributeList(nint list);

	[DllImport("kernel32.dll")]
	private static extern bool CloseHandle(nint handle);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetCurrentPackageFullName(ref int length, char[]? name);
}
