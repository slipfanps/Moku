using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Moku.Platform;

internal static class ProcessTree
{
	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct PROCESSENTRY32W
	{
		public uint dwSize;

		public uint cntUsage;

		public uint th32ProcessID;

		public nuint th32DefaultHeapID;

		public uint th32ModuleID;

		public uint cntThreads;

		public uint th32ParentProcessID;

		public int pcPriClassBase;

		public uint dwFlags;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
		public string szExeFile;
	}

	private const uint TH32CS_SNAPPROCESS = 2u;

	private const int MaxFamily = 64;

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern nint CreateToolhelp32Snapshot(uint flags, uint pid);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	private static extern bool Process32FirstW(nint snapshot, ref PROCESSENTRY32W entry);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	private static extern bool Process32NextW(nint snapshot, ref PROCESSENTRY32W entry);

	[DllImport("kernel32.dll")]
	private static extern bool CloseHandle(nint handle);

	public static Dictionary<int, (int Parent, string Exe)> Snapshot()
	{
		Dictionary<int, (int, string)> dictionary = new Dictionary<int, (int, string)>();
		nint num = CreateToolhelp32Snapshot(2u, 0u);
		if (num == 0 || num == -1)
		{
			return dictionary;
		}
		try
		{
			PROCESSENTRY32W pROCESSENTRY32W = default(PROCESSENTRY32W);
			pROCESSENTRY32W.dwSize = (uint)Marshal.SizeOf<PROCESSENTRY32W>();
			PROCESSENTRY32W entry = pROCESSENTRY32W;
			if (Process32FirstW(num, ref entry))
			{
				do
				{
					dictionary[(int)entry.th32ProcessID] = ((int)entry.th32ParentProcessID, entry.szExeFile);
				}
				while (Process32NextW(num, ref entry));
			}
		}
		finally
		{
			CloseHandle(num);
		}
		return dictionary;
	}

	public static IReadOnlyList<int> Descendants(int root)
	{
		List<int> list = new List<int> { root };
		if (root <= 0)
		{
			return list;
		}
		nint num = CreateToolhelp32Snapshot(2u, 0u);
		if (num == 0 || num == -1)
		{
			return list;
		}
		try
		{
			List<(int, int)> list2 = new List<(int, int)>();
			PROCESSENTRY32W pROCESSENTRY32W = default(PROCESSENTRY32W);
			pROCESSENTRY32W.dwSize = (uint)Marshal.SizeOf<PROCESSENTRY32W>();
			PROCESSENTRY32W entry = pROCESSENTRY32W;
			if (Process32FirstW(num, ref entry))
			{
				do
				{
					list2.Add(((int)entry.th32ParentProcessID, (int)entry.th32ProcessID));
				}
				while (Process32NextW(num, ref entry));
			}
			for (int i = 0; i < list.Count; i++)
			{
				if (list.Count >= 64)
				{
					break;
				}
				int num2 = list[i];
				foreach (var (num3, num4) in list2)
				{
					if (num3 == num2 && num4 != num2 && !list.Contains(num4))
					{
						list.Add(num4);
					}
				}
			}
		}
		finally
		{
			CloseHandle(num);
		}
		return list;
	}
}
