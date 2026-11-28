using System;
using System.Buffers.Binary;

namespace Moku.Core.Integrations;

public static class CrxPackage
{
	public static int ZipOffset(ReadOnlySpan<byte> crx)
	{
		if (crx.Length >= 4 && crx[0] == 80 && crx[1] == 75)
		{
			return 0;
		}
		if (crx.Length < 16 || crx[0] != 67 || crx[1] != 114 || crx[2] != 50 || crx[3] != 52)
		{
			return -1;
		}
		long num = BinaryPrimitives.ReadUInt32LittleEndian(crx.Slice(4)) switch
		{
			2u => 16L + (long)BinaryPrimitives.ReadUInt32LittleEndian(crx.Slice(8)) + BinaryPrimitives.ReadUInt32LittleEndian(crx.Slice(12)), 
			3u => 12L + (long)BinaryPrimitives.ReadUInt32LittleEndian(crx.Slice(8)), 
			_ => -1L, 
		};
		if (num < 0 || num + 4 > crx.Length)
		{
			return -1;
		}
		if (crx[(int)num] != 80 || crx[(int)num + 1] != 75)
		{
			return -1;
		}
		return (int)num;
	}
}
