using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using Moku.Core.Performance;

namespace Moku.Platform;

/// <summary>
/// GPU engine use straight from the kernel graphics driver (D3DKMTQueryStatistics), as System Informer
/// reads it: the running time of every node (engine) of every adapter, for the whole adapter and for
/// this process. A reading costs two system calls per engine, far less than the "GPU Engine" performance
/// counters, which enumerate every process's every engine. Only 3D and compute engines count: video
/// decode, copy and the like do not make a game stutter.
/// </summary>
internal sealed class GpuUsage : IDisposable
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

	private sealed class Node(uint luidLow, int luidHigh, uint id, int engineType, string name)
	{
		public readonly uint LuidLow = luidLow;

		public readonly int LuidHigh = luidHigh;

		public readonly uint Id = id;

		public readonly int EngineType = engineType;

		public readonly string Name = name;

		public readonly bool Rendering = ResourceMath.CountsAsRendering(engineType, name);

		public long Global = -1;

		public long Own = -1;
	}

	private const int StatisticsSize = 808;

	private const int ResultOffset = 24;

	private const int QueryOffset = 800;

	private const int QUERYSTATISTICS_ADAPTER = 0;

	private const int QUERYSTATISTICS_NODE = 5;

	private const int QUERYSTATISTICS_PROCESS_NODE = 6;

	private const int KMTQAITYPE_NODEMETADATA = 25;

	private const int NodeMetadataSize = 78;

	private const int DXGK_ENGINE_TYPE_OTHER = 0;

	private const int DXGK_ENGINE_TYPE_3D = 1;

	private static readonly TimeSpan Relist = TimeSpan.FromMinutes(2.0);

	private Node[] _nodes = Array.Empty<Node>();

	private long _listedAt = long.MinValue;

	private long _lastAt;

	private nint _self;

	private bool _unavailable;

	private bool _reported;

	/// <summary>Adapters and engines seen at the last listing, for the log.</summary>
	public string Describe { get; private set; } = "";

	/// <summary>
	/// Others' and Moku's busiest 3D/compute engine (percent) and Moku's GPU time over all engines
	/// (ms per second) since the previous call; null on the first call or when the driver says nothing.
	/// </summary>
	public (double Others, double Own, double OwnMsPerSecond)? Sample()
	{
		if (_unavailable)
		{
			return null;
		}
		try
		{
			return Read();
		}
		catch (Exception ex) when (ex is EntryPointNotFoundException || ex is DllNotFoundException)
		{
			_unavailable = true;
			Log.Write("Resource saver: GPU statistics unavailable (" + ex.Message + "); GPU load is not watched");
			return null;
		}
	}

	private unsafe (double Others, double Own, double OwnMsPerSecond)? Read()
	{
		long now = Stopwatch.GetTimestamp();
		if (_nodes.Length == 0 || Stopwatch.GetElapsedTime(_listedAt, now) >= Relist)
		{
			List();
		}
		if (_self == 0)
		{
			_self = OpenProcess(0x1000u /* PROCESS_QUERY_LIMITED_INFORMATION */ | 0x400u /* PROCESS_QUERY_INFORMATION */, inherit: false, (uint)Environment.ProcessId);
		}
		double wall = _lastAt == 0 ? 0.0 : (double)(now - _lastAt) / Stopwatch.Frequency;
		_lastAt = now;
		bool any = false;
		double others = 0.0;
		double own = 0.0;
		double ownMs = 0.0;
		byte* buffer = stackalloc byte[StatisticsSize];
		foreach (Node node in _nodes)
		{
			long? global = Query(buffer, QUERYSTATISTICS_NODE, node, 0);
			long? mine = _self != 0 ? Query(buffer, QUERYSTATISTICS_PROCESS_NODE, node, _self) : 0L;
			if (!global.HasValue)
			{
				continue;
			}
			long ownNow = mine ?? node.Own;
			if (node.Global >= 0 && wall > 0.0)
			{
				(double o, double m) = ResourceMath.EngineBusy(node.Global, global.Value, Math.Max(0L, node.Own), Math.Max(0L, ownNow), wall);
				if (ownNow >= node.Own && node.Own >= 0)
				{
					ownMs += (ownNow - node.Own) / 1e4 / wall;
				}
				if (node.Rendering)
				{
					others = Math.Max(others, o);
					own = Math.Max(own, m);
					any = true;
				}
			}
			node.Global = global.Value;
			node.Own = ownNow;
		}
		if (!any)
		{
			return null;
		}
		return (others, own, ownMs);
	}

	private static unsafe long? Query(byte* buffer, int type, Node node, nint process)
	{
		new Span<byte>(buffer, StatisticsSize).Clear();
		*(int*)buffer = type;
		*(uint*)(buffer + 4) = node.LuidLow;
		*(int*)(buffer + 8) = node.LuidHigh;
		*(nint*)(buffer + 16) = process;
		*(uint*)(buffer + QueryOffset) = node.Id;
		if (D3DKMTQueryStatistics(buffer) != 0)
		{
			return null;
		}
		// D3DKMT_QUERYSTATISTICS_NODE_INFORMATION.GlobalInformation.RunningTime and
		// D3DKMT_QUERYSTATISTICS_PROCESS_NODE_INFORMATION.RunningTime both sit first in the result, in 100 ns.
		return *(long*)(buffer + ResultOffset);
	}

	private unsafe void List()
	{
		_listedAt = Stopwatch.GetTimestamp();
		EnumAdapters2 enumerate = default;
		if (D3DKMTEnumAdapters2(ref enumerate) != 0 || enumerate.Count == 0)
		{
			_nodes = Array.Empty<Node>();
			return;
		}
		AdapterInfo[] adapters = new AdapterInfo[enumerate.Count];
		fixed (AdapterInfo* pointer = adapters)
		{
			enumerate.Adapters = pointer;
			if (D3DKMTEnumAdapters2(ref enumerate) != 0)
			{
				_nodes = Array.Empty<Node>();
				return;
			}
		}
		Dictionary<(uint, int, uint), Node> previous = new Dictionary<(uint, int, uint), Node>();
		foreach (Node node in _nodes)
		{
			previous[(node.LuidLow, node.LuidHigh, node.Id)] = node;
		}
		List<Node> nodes = new List<Node>();
		List<string> described = new List<string>();
		for (int i = 0; i < (int)enumerate.Count; i++)
		{
			AdapterInfo adapter = adapters[i];
			try
			{
				uint count = NodeCount(adapter);
				List<string> counted = new List<string>();
				for (uint id = 0; id < count; id++)
				{
					(int type, string name) = EngineType(adapter.Handle, id);
					Node node = (previous.TryGetValue((adapter.LuidLow, adapter.LuidHigh, id), out Node? kept) && kept.EngineType == type && kept.Name == name) ? kept : new Node(adapter.LuidLow, adapter.LuidHigh, id, type, name);
					nodes.Add(node);
					if (node.Rendering)
					{
						counted.Add(name.Length > 0 ? name : (type == DXGK_ENGINE_TYPE_3D ? "3D" : $"engine {id}"));
					}
				}
				described.Add($"0x{adapter.LuidHigh:X}_{adapter.LuidLow:X8}: {count} engines, counted {string.Join(", ", counted.Distinct())}");
			}
			finally
			{
				CloseAdapter close = new CloseAdapter { Handle = adapter.Handle };
				D3DKMTCloseAdapter(ref close);
			}
		}
		_nodes = nodes.ToArray();
		string text = string.Join("; ", described);
		if (!_reported || text != Describe)
		{
			_reported = true;
			Describe = text;
			Log.Write("Resource saver: watching GPU engines " + text);
		}
	}

	private static unsafe uint NodeCount(AdapterInfo adapter)
	{
		byte* buffer = stackalloc byte[StatisticsSize];
		new Span<byte>(buffer, StatisticsSize).Clear();
		*(int*)buffer = QUERYSTATISTICS_ADAPTER;
		*(uint*)(buffer + 4) = adapter.LuidLow;
		*(int*)(buffer + 8) = adapter.LuidHigh;
		if (D3DKMTQueryStatistics(buffer) != 0)
		{
			return 0u;
		}
		// D3DKMT_QUERYSTATISTICS_ADAPTER_INFORMATION: NbSegments, then NodeCount.
		return Math.Min(*(uint*)(buffer + ResultOffset + 4), 64u);
	}

	private static unsafe (int Type, string Name) EngineType(uint adapter, uint node)
	{
		byte* data = stackalloc byte[NodeMetadataSize];
		new Span<byte>(data, NodeMetadataSize).Clear();
		*(uint*)data = node;
		QueryAdapterInfo query = new QueryAdapterInfo
		{
			Adapter = adapter,
			Type = KMTQAITYPE_NODEMETADATA,
			PrivateData = (nint)data,
			PrivateDataSize = NodeMetadataSize
		};
		if (D3DKMTQueryAdapterInfo(ref query) != 0)
		{
			return (-1, "");
		}
		// D3DKMT_NODEMETADATA: NodeOrdinalAndAdapterIndex, then DXGK_NODEMETADATA { EngineType; WCHAR FriendlyName[32]; ... }.
		ReadOnlySpan<char> name = new ReadOnlySpan<char>(data + 8, 32);
		int end = name.IndexOf('\0');
		return (*(int*)(data + 4), (end >= 0 ? name.Slice(0, end) : name).ToString().Trim());
	}

	public void Dispose()
	{
		if (_self != 0)
		{
			CloseHandle(_self);
			_self = 0;
		}
	}

	[DllImport("gdi32.dll")]
	private static extern int D3DKMTEnumAdapters2(ref EnumAdapters2 enumerate);

	[DllImport("gdi32.dll")]
	private static extern int D3DKMTCloseAdapter(ref CloseAdapter close);

	[DllImport("gdi32.dll")]
	private static extern int D3DKMTQueryAdapterInfo(ref QueryAdapterInfo query);

	[DllImport("gdi32.dll")]
	private static extern unsafe int D3DKMTQueryStatistics(byte* query);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern nint OpenProcess(uint access, bool inherit, uint processId);

	[DllImport("kernel32.dll")]
	private static extern bool CloseHandle(nint handle);
}
