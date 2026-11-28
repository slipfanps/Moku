using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Moku.Platform;

internal sealed class GpuEncodeTime
{
	private struct AdapterInfo
	{
		public uint Handle;

		public uint LuidLow;

		public int LuidHigh;

		public uint NumOfSources;

		public int PrecisePresentRegionsPreferred;
	}

	private struct EnumAdapters2
	{
		public uint Count;

		public unsafe AdapterInfo* Adapters;
	}

	private struct CloseAdapter
	{
		public uint Handle;
	}

	private struct QueryAdapterInfo
	{
		public uint Adapter;

		public int Type;

		public nint PrivateData;

		public uint PrivateDataSize;
	}

	private static readonly TimeSpan Relist = TimeSpan.FromMinutes(1L);

	private readonly object _gate = new object();

	private (uint Low, int High, uint[] Nodes)[] _encoders = Array.Empty<(uint, int, uint[])>();

	private DateTime _listedAt = DateTime.MinValue;

	private const int StatisticsSize = 808;

	private const int ResultOffset = 24;

	private const int QueryOffset = 800;

	private const int QUERYSTATISTICS_ADAPTER = 0;

	private const int QUERYSTATISTICS_PROCESS_NODE = 6;

	private const int KMTQAITYPE_NODEMETADATA = 25;

	private const int NodeMetadataSize = 78;

	private const int DXGK_ENGINE_TYPE_VIDEO_ENCODE = 3;

	private const uint PROCESS_QUERY_INFORMATION = 1024u;

	public long Of(int processId)
	{
		(uint, int, uint[])[] array = Encoders();
		if (array.Length == 0)
		{
			return 0L;
		}
		nint num = OpenProcess(1024u, inherit: false, (uint)processId);
		if (num == 0)
		{
			return -1L;
		}
		try
		{
			long num2 = 0L;
			bool flag = false;
			(uint, int, uint[])[] array2 = array;
			for (int i = 0; i < array2.Length; i++)
			{
				(uint, int, uint[]) tuple = array2[i];
				uint item = tuple.Item1;
				int item2 = tuple.Item2;
				uint[] item3 = tuple.Item3;
				foreach (uint node in item3)
				{
					long? num3 = QueryProcessNode(num, item, item2, node);
					if (num3.HasValue)
					{
						long valueOrDefault = num3.GetValueOrDefault();
						num2 += valueOrDefault;
						flag = true;
					}
				}
			}
			return flag ? num2 : 0;
		}
		finally
		{
			CloseHandle(num);
		}
	}

	private (uint Low, int High, uint[] Nodes)[] Encoders()
	{
		lock (_gate)
		{
			if (DateTime.UtcNow - _listedAt < Relist)
			{
				return _encoders;
			}
			_listedAt = DateTime.UtcNow;
			try
			{
				_encoders = ListEncoders();
			}
			catch (Exception ex) when (((ex is EntryPointNotFoundException || ex is DllNotFoundException) ? 1 : 0) != 0)
			{
				Log.Write("GPU encode time unavailable: " + ex.Message);
				_encoders = Array.Empty<(uint, int, uint[])>();
			}
			return _encoders;
		}
	}

	private unsafe static (uint Low, int High, uint[] Nodes)[] ListEncoders()
	{
		EnumAdapters2 enumerate = default(EnumAdapters2);
		if (D3DKMTEnumAdapters2(ref enumerate) != 0 || enumerate.Count == 0)
		{
			return Array.Empty<(uint, int, uint[])>();
		}
		AdapterInfo[] array = new AdapterInfo[enumerate.Count];
		fixed (AdapterInfo* adapters = array)
		{
			enumerate.Adapters = adapters;
			if (D3DKMTEnumAdapters2(ref enumerate) != 0)
			{
				return Array.Empty<(uint, int, uint[])>();
			}
		}
		List<(uint, int, uint[])> list = new List<(uint, int, uint[])>();
		Span<AdapterInfo> span = array.AsSpan(0, (int)enumerate.Count);
		for (int i = 0; i < span.Length; i++)
		{
			AdapterInfo adapter = span[i];
			try
			{
				List<uint> list2 = new List<uint>();
				uint num = NodeCount(adapter);
				for (uint num2 = 0u; num2 < num; num2++)
				{
					if (EngineType(adapter.Handle, num2) == 3)
					{
						list2.Add(num2);
					}
				}
				if (list2.Count > 0)
				{
					list.Add((adapter.LuidLow, adapter.LuidHigh, list2.ToArray()));
				}
			}
			finally
			{
				CloseAdapter closeAdapter = default(CloseAdapter);
				closeAdapter.Handle = adapter.Handle;
				CloseAdapter close = closeAdapter;
				D3DKMTCloseAdapter(ref close);
			}
		}
		return list.ToArray();
	}

	private unsafe static uint NodeCount(AdapterInfo adapter)
	{
		byte* ptr = stackalloc byte[808];
		new Span<byte>(ptr, 808).Clear();
		*(int*)ptr = 0;
		*(uint*)(ptr + 4) = adapter.LuidLow;
		*(int*)(ptr + 8) = adapter.LuidHigh;
		if (D3DKMTQueryStatistics(ptr) != 0)
		{
			return 0u;
		}
		return *(uint*)(ptr + 24 + 4);
	}

	private unsafe static long? QueryProcessNode(nint process, uint luidLow, int luidHigh, uint node)
	{
		byte* ptr = stackalloc byte[808];
		new Span<byte>(ptr, 808).Clear();
		*(int*)ptr = 6;
		*(uint*)(ptr + 4) = luidLow;
		*(int*)(ptr + 8) = luidHigh;
		*(nint*)(ptr + 16) = process;
		*(uint*)(ptr + 800) = node;
		if (D3DKMTQueryStatistics(ptr) != 0)
		{
			return null;
		}
		return *(long*)(ptr + 24);
	}

	private unsafe static int EngineType(uint adapter, uint node)
	{
		byte* ptr = stackalloc byte[78];
		new Span<byte>(ptr, 78).Clear();
		*(uint*)ptr = node;
		QueryAdapterInfo queryAdapterInfo = default(QueryAdapterInfo);
		queryAdapterInfo.Adapter = adapter;
		queryAdapterInfo.Type = 25;
		queryAdapterInfo.PrivateData = (nint)ptr;
		queryAdapterInfo.PrivateDataSize = 78u;
		QueryAdapterInfo query = queryAdapterInfo;
		if (D3DKMTQueryAdapterInfo(ref query) != 0)
		{
			return -1;
		}
		return *(int*)(ptr + 4);
	}

	[DllImport("gdi32.dll")]
	private static extern int D3DKMTEnumAdapters2(ref EnumAdapters2 enumerate);

	[DllImport("gdi32.dll")]
	private static extern int D3DKMTCloseAdapter(ref CloseAdapter close);

	[DllImport("gdi32.dll")]
	private static extern int D3DKMTQueryAdapterInfo(ref QueryAdapterInfo query);

	[DllImport("gdi32.dll")]
	private unsafe static extern int D3DKMTQueryStatistics(byte* query);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern nint OpenProcess(uint access, bool inherit, uint processId);

	[DllImport("kernel32.dll")]
	private static extern bool CloseHandle(nint handle);
}
