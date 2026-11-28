using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Vortice.DXGI;

namespace Moku.Platform;

internal sealed class GpuThermal : IDisposable
{
	private struct Luid
	{
		public uint Low;

		public int High;
	}

	private struct OpenAdapterFromLuid
	{
		public Luid Luid;

		public uint Adapter;
	}

	private struct CloseAdapter
	{
		public uint Adapter;
	}

	private struct QueryAdapterInfo
	{
		public uint Adapter;

		public int Type;

		public nint PrivateData;

		public uint PrivateDataSize;
	}

	private struct AdapterPerfDataInfo
	{
		public uint PhysicalAdapterIndex;

		public ulong MemoryFrequency;

		public ulong MaxMemoryFrequency;

		public ulong MaxMemoryFrequencyOC;

		public ulong MemoryBandwidth;

		public ulong PCIEBandwidth;

		public uint FanRPM;

		public uint Power;

		public uint Temperature;

		public byte PowerStateOverride;
	}

	private const int AdapterPerfData = 62;

	private readonly List<(uint Handle, long Luid)> _adapters = new List<(uint, long)>();

	private bool _opened;

	private readonly HashSet<uint> _described = new HashSet<uint>();

	public ulong Read(long? luid = null)
	{
		if (!_opened)
		{
			Open();
		}
		if (luid.HasValue)
		{
			long wanted = luid.GetValueOrDefault();
			if (_adapters.Exists(((uint Handle, long Luid) a) => a.Luid == wanted))
			{
				return ReadOne(_adapters.Find(((uint Handle, long Luid) a) => a.Luid == wanted).Handle);
			}
		}
		ulong num = 0uL;
		foreach (var adapter in _adapters)
		{
			uint item = adapter.Handle;
			num = Math.Max(num, ReadOne(item));
		}
		return num;
	}

	private ulong ReadOne(uint adapter)
	{
		AdapterPerfDataInfo structure = default(AdapterPerfDataInfo);
		int num = Marshal.SizeOf<AdapterPerfDataInfo>();
		nint num2 = Marshal.AllocHGlobal(num);
		try
		{
			Marshal.StructureToPtr(structure, num2, fDeleteOld: false);
			QueryAdapterInfo queryAdapterInfo = default(QueryAdapterInfo);
			queryAdapterInfo.Adapter = adapter;
			queryAdapterInfo.Type = 62;
			queryAdapterInfo.PrivateData = num2;
			queryAdapterInfo.PrivateDataSize = (uint)num;
			QueryAdapterInfo query = queryAdapterInfo;
			int num3 = D3DKMTQueryAdapterInfo(ref query);
			if (num3 == 0)
			{
				structure = Marshal.PtrToStructure<AdapterPerfDataInfo>(num2);
			}
			if (_described.Add(adapter))
			{
				Log.Write($"GPU temperature: adapter {adapter} (LUID 0x{_adapters.Find(((uint Handle, long Luid) a) => a.Handle == adapter).Luid:X}) answers 0x{num3:X8}, {(double)structure.Temperature / 10.0:0.0} °C, fan {structure.FanRPM} rpm");
			}
			return (num3 == 0) ? structure.Temperature : 0u;
		}
		finally
		{
			Marshal.FreeHGlobal(num2);
		}
	}

	private void Open()
	{
		_opened = true;
		try
		{
			using IDXGIFactory1 iDXGIFactory = DXGI.CreateDXGIFactory1<IDXGIFactory1>();
			IDXGIAdapter1 adapterOut;
			for (uint num = 0u; iDXGIFactory.EnumAdapters1(num, out adapterOut).Success; num++)
			{
				using (adapterOut)
				{
					AdapterDescription1 description = adapterOut.Description1;
					if ((description.Flags & AdapterFlags.Software) == 0)
					{
						OpenAdapterFromLuid openAdapterFromLuid = default(OpenAdapterFromLuid);
						openAdapterFromLuid.Luid = new Luid
						{
							Low = description.Luid.LowPart,
							High = description.Luid.HighPart
						};
						OpenAdapterFromLuid open = openAdapterFromLuid;
						long item = (long)(((ulong)(uint)description.Luid.HighPart << 32) | description.Luid.LowPart);
						if (D3DKMTOpenAdapterFromLuid(ref open) == 0)
						{
							_adapters.Add((open.Adapter, item));
						}
					}
				}
			}
		}
		catch (Exception ex)
		{
			Log.Write("GPU temperature unavailable: " + ex.Message);
		}
	}

	public void Dispose()
	{
		foreach (var adapter in _adapters)
		{
			uint item = adapter.Handle;
			CloseAdapter closeAdapter = default(CloseAdapter);
			closeAdapter.Adapter = item;
			CloseAdapter close = closeAdapter;
			D3DKMTCloseAdapter(ref close);
		}
		_adapters.Clear();
	}

	[DllImport("gdi32.dll")]
	private static extern int D3DKMTOpenAdapterFromLuid(ref OpenAdapterFromLuid open);

	[DllImport("gdi32.dll")]
	private static extern int D3DKMTCloseAdapter(ref CloseAdapter close);

	[DllImport("gdi32.dll")]
	private static extern int D3DKMTQueryAdapterInfo(ref QueryAdapterInfo query);
}
