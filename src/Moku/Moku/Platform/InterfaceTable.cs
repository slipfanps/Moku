using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Moku.Core.Integrations;

namespace Moku.Platform;

internal static class InterfaceTable
{
	private const int RowSize = 1352;

	private const int TableHeader = 8;

	private const int TypeOffset = 1128;

	private const int FlagsOffset = 1152;

	private const int OperStatusOffset = 1156;

	private const int InOctetsOffset = 1208;

	private const int OutOctetsOffset = 1280;

	private static bool _failureLogged;

	public unsafe static IReadOnlyList<InterfaceCounters> Read()
	{
		nint table;
		int ifTable = GetIfTable2(out table);
		if (ifTable != 0)
		{
			if (!_failureLogged)
			{
				Log.Write($"Network stats: GetIfTable2 returned {ifTable}");
			}
			_failureLogged = true;
			return Array.Empty<InterfaceCounters>();
		}
		try
		{
			uint num = *(uint*)table;
			InterfaceCounters[] array = new InterfaceCounters[num];
			for (int i = 0; i < num; i++)
			{
				byte* ptr = (byte*)(table + 8 + (nint)((long)i * 1352L));
				byte b = ptr[1152];
				array[i] = new InterfaceCounters(*(ulong*)ptr, *(uint*)(ptr + 1128), (b & 1) != 0, (b & 2) != 0, *(int*)(ptr + 1156) == 1, *(ulong*)(ptr + 1208), *(ulong*)(ptr + 1280));
			}
			return array;
		}
		finally
		{
			FreeMibTable(table);
		}
	}

	[DllImport("iphlpapi.dll")]
	private static extern int GetIfTable2(out nint table);

	[DllImport("iphlpapi.dll")]
	private static extern void FreeMibTable(nint memory);
}
