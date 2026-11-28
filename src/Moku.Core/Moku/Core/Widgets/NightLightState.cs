using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Moku.Core.Widgets;

public static class NightLightState
{
	private const string StateRecord = "windows.data.bluelightreduction.bluelightreductionstate";

	private const string PerDeviceRecord = "windows.data.bluelightreduction.bluelightreductionstateperdevice";

	private static ReadOnlySpan<byte> Header => new byte[4] { 67, 66, 1, 0 };

	private static ReadOnlySpan<byte> Version => new byte[4] { 10, 2, 1, 0 };

	private static ReadOnlySpan<byte> TimeTag => new byte[2] { 42, 6 };

	private static ReadOnlySpan<byte> PayloadTag => new byte[3] { 42, 43, 14 };

	private static ReadOnlySpan<byte> OnField => new byte[2] { 16, 0 };

	public static NightLightRecord? Parse(ReadOnlySpan<byte> data)
	{
		int at = 0;
		if (!Expect(data, ref at, Header) || !Expect(data, ref at, Version))
		{
			return null;
		}
		if (Expect(data, ref at, TimeTag))
		{
			long? num = ReadVarint(data, ref at);
			if (num.HasValue)
			{
				long valueOrDefault = num.GetValueOrDefault();
				if (Expect(data, ref at, PayloadTag))
				{
					num = ReadVarint(data, ref at);
					if (num.HasValue)
					{
						long valueOrDefault2 = num.GetValueOrDefault();
						if (valueOrDefault2 > data.Length - at)
						{
							return null;
						}
						ReadOnlySpan<byte> span = data.Slice(at, (int)valueOrDefault2);
						if (!span.StartsWith(Header))
						{
							return null;
						}
						return new NightLightRecord(span.Slice(Header.Length).StartsWith(OnField), valueOrDefault);
					}
				}
				return null;
			}
		}
		return null;
	}

	public static NightLightRecord? Newest(IEnumerable<byte[]?> records)
	{
		NightLightRecord? result = null;
		foreach (byte[] record in records)
		{
			if (record == null)
			{
				continue;
			}
			NightLightRecord? nightLightRecord = Parse(record);
			if (!nightLightRecord.HasValue)
			{
				continue;
			}
			NightLightRecord valueOrDefault = nightLightRecord.GetValueOrDefault();
			if (result.HasValue)
			{
				NightLightRecord valueOrDefault2 = result.GetValueOrDefault();
				if (valueOrDefault.WrittenAt <= valueOrDefault2.WrittenAt)
				{
					continue;
				}
			}
			result = valueOrDefault;
		}
		return result;
	}

	public static string[] RecordPaths(IEnumerable<string> subKeys)
	{
		List<string> list = new List<string>();
		List<string> list2 = new List<string>();
		foreach (string subKey in subKeys)
		{
			int num = subKey.IndexOf('$');
			if (num >= 0)
			{
				string text = subKey.Substring(num + 1);
				if (text.Equals("windows.data.bluelightreduction.bluelightreductionstateperdevice", StringComparison.OrdinalIgnoreCase))
				{
					list.Add(subKey + "\\" + text);
				}
				else if (text.Equals("windows.data.bluelightreduction.bluelightreductionstate", StringComparison.OrdinalIgnoreCase))
				{
					list2.Add(subKey + "\\" + text);
				}
			}
		}
		List<string> list3 = list2;
		int num2 = 0;
		string[] array = new string[list.Count + list3.Count];
		Span<string> span = CollectionsMarshal.AsSpan(list);
		span.CopyTo(new Span<string>(array).Slice(num2, span.Length));
		num2 += span.Length;
		Span<string> span2 = CollectionsMarshal.AsSpan(list3);
		span2.CopyTo(new Span<string>(array).Slice(num2, span2.Length));
		num2 += span2.Length;
		return array;
	}

	private static bool Expect(ReadOnlySpan<byte> data, ref int at, ReadOnlySpan<byte> bytes)
	{
		if (!data.Slice(at).StartsWith(bytes))
		{
			return false;
		}
		at += bytes.Length;
		return true;
	}

	private static long? ReadVarint(ReadOnlySpan<byte> data, ref int at)
	{
		long num = 0L;
		for (int i = 0; i < 9; i++)
		{
			if (at >= data.Length)
			{
				break;
			}
			byte b = data[at++];
			num |= (long)(b & 0x7F) << 7 * i;
			if ((b & 0x80) == 0)
			{
				return num;
			}
		}
		return null;
	}
}
