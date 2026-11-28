using System;
using System.Runtime.InteropServices;

namespace Moku.Platform;

internal static class Etw
{
	[StructLayout(LayoutKind.Explicit, Size = 448)]
	public struct EVENT_TRACE_LOGFILEW
	{
		[FieldOffset(0)]
		public nint LogFileName;

		[FieldOffset(8)]
		public nint LoggerName;

		[FieldOffset(28)]
		public uint ProcessTraceMode;

		[FieldOffset(424)]
		public nint EventRecordCallback;

		[FieldOffset(440)]
		public nint Context;
	}

	[UnmanagedFunctionPointer(CallingConvention.Winapi)]
	public delegate void EventRecordCallback(nint record);

	private struct EVENT_FILTER_DESCRIPTOR
	{
		public ulong Ptr;

		public uint Size;

		public uint Type;
	}

	private struct ENABLE_TRACE_PARAMETERS
	{
		public uint Version;

		public uint EnableProperty;

		public uint ControlFlags;

		public Guid SourceId;

		public nint EnableFilterDesc;

		public uint FilterDescCount;
	}

	public const uint ERROR_SUCCESS = 0u;

	public const uint ERROR_ACCESS_DENIED = 5u;

	public const uint ERROR_INVALID_PARAMETER = 87u;

	public const uint ERROR_ALREADY_EXISTS = 183u;

	public const uint ERROR_WMI_INSTANCE_NOT_FOUND = 4201u;

	public const uint WNODE_FLAG_TRACED_GUID = 131072u;

	public const uint EVENT_TRACE_REAL_TIME_MODE = 256u;

	public const uint EVENT_TRACE_CONTROL_STOP = 1u;

	public const uint EVENT_CONTROL_CODE_ENABLE_PROVIDER = 1u;

	public const byte TRACE_LEVEL_INFORMATION = 4;

	public const uint PROCESS_TRACE_MODE_REAL_TIME = 256u;

	public const uint PROCESS_TRACE_MODE_EVENT_RECORD = 268435456u;

	public const uint PROCESS_TRACE_MODE_RAW_TIMESTAMP = 4096u;

	private const uint EVENT_FILTER_TYPE_EVENT_ID = 2147484160u;

	private const uint ENABLE_TRACE_PARAMETERS_VERSION_2 = 2u;

	public const ulong INVALID_PROCESSTRACE_HANDLE = ulong.MaxValue;

	private const int PropertiesSize = 120;

	private const int NameSlot = 2048;

	private const int OffWnodeBufferSize = 0;

	private const int OffWnodeClientContext = 40;

	private const int OffWnodeFlags = 44;

	private const int OffBufferSize = 48;

	private const int OffMinimumBuffers = 52;

	private const int OffMaximumBuffers = 56;

	private const int OffLogFileMode = 64;

	private const int OffFlushTimer = 68;

	private const int OffLogFileNameOffset = 112;

	private const int OffLoggerNameOffset = 116;

	public const int FlushMs = 100;

	private const uint EVENT_TRACE_USE_MS_FLUSH_TIMER = 16u;

	public const int OffProcessId = 12;

	public const int OffTimeStamp = 16;

	public const int OffProviderId = 24;

	public const int OffEventId = 40;

	public const int OffHeaderFlags = 4;

	public const ushort EVENT_HEADER_FLAG_32_BIT_HEADER = 32;

	public const int OffUserDataLength = 86;

	public const int OffUserData = 96;

	public static nint AllocProperties(bool fastFlush = true)
	{
		int num = 4216;
		nint num2 = Marshal.AllocHGlobal(num);
		for (int i = 0; i < num; i += 8)
		{
			Marshal.WriteInt64(num2, i, 0L);
		}
		Marshal.WriteInt32(num2, 0, num);
		Marshal.WriteInt32(num2, 40, 1);
		Marshal.WriteInt32(num2, 44, 131072);
		Marshal.WriteInt32(num2, 48, 64);
		Marshal.WriteInt32(num2, 52, 8);
		Marshal.WriteInt32(num2, 56, 32);
		Marshal.WriteInt32(num2, 64, 0x100 | (fastFlush ? 16 : 0));
		Marshal.WriteInt32(num2, 68, (!fastFlush) ? 1 : 100);
		Marshal.WriteInt32(num2, 116, 120);
		Marshal.WriteInt32(num2, 112, 2168);
		return num2;
	}

	[DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
	public static extern uint StartTraceW(out ulong sessionHandle, string sessionName, nint properties);

	[DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
	public static extern uint ControlTraceW(ulong sessionHandle, string? sessionName, nint properties, uint controlCode);

	[DllImport("advapi32.dll")]
	public static extern uint EnableTraceEx2(ulong sessionHandle, ref Guid providerId, uint controlCode, byte level, ulong matchAnyKeyword, ulong matchAllKeyword, uint timeout, nint enableParameters);

	public static uint EnableEvents(ulong session, Guid provider, byte level, ReadOnlySpan<ushort> eventIds)
	{
		int num = 4 + 2 * eventIds.Length;
		nint num2 = Marshal.AllocHGlobal(num);
		nint num3 = Marshal.AllocHGlobal(Marshal.SizeOf<EVENT_FILTER_DESCRIPTOR>());
		nint num4 = Marshal.AllocHGlobal(Marshal.SizeOf<ENABLE_TRACE_PARAMETERS>());
		try
		{
			Marshal.WriteByte(num2, 0, 1);
			Marshal.WriteByte(num2, 1, 0);
			Marshal.WriteInt16(num2, 2, (short)eventIds.Length);
			for (int i = 0; i < eventIds.Length; i++)
			{
				Marshal.WriteInt16(num2, 4 + 2 * i, (short)eventIds[i]);
			}
			EVENT_FILTER_DESCRIPTOR structure = default(EVENT_FILTER_DESCRIPTOR);
			structure.Ptr = (ulong)num2;
			structure.Size = (uint)num;
			structure.Type = 2147484160u;
			Marshal.StructureToPtr(structure, num3, fDeleteOld: false);
			ENABLE_TRACE_PARAMETERS structure2 = default(ENABLE_TRACE_PARAMETERS);
			structure2.Version = 2u;
			structure2.EnableFilterDesc = num3;
			structure2.FilterDescCount = 1u;
			Marshal.StructureToPtr(structure2, num4, fDeleteOld: false);
			return EnableTraceEx2(session, ref provider, 1u, level, 0uL, 0uL, 0u, num4);
		}
		finally
		{
			Marshal.FreeHGlobal(num4);
			Marshal.FreeHGlobal(num3);
			Marshal.FreeHGlobal(num2);
		}
	}

	[DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	public static extern ulong OpenTraceW(ref EVENT_TRACE_LOGFILEW logfile);

	[DllImport("advapi32.dll")]
	public static extern uint ProcessTrace(ulong[] handles, uint handleCount, nint startTime, nint endTime);

	[DllImport("advapi32.dll")]
	public static extern uint CloseTrace(ulong traceHandle);
}
