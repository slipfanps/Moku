using System;
using System.Runtime.InteropServices;
using Moku.Core.Displays;

namespace Moku.Platform;

internal static class DisplayPaths
{
	private struct Luid
	{
		public uint Low;

		public int High;
	}

	private struct PathInfo
	{
		public Luid SourceAdapterId;

		public uint SourceId;

		public uint SourceModeInfoIdx;

		public uint SourceStatusFlags;

		public Luid TargetAdapterId;

		public uint TargetId;

		public uint TargetModeInfoIdx;

		public uint TargetOutputTechnology;

		public uint Rotation;

		public uint Scaling;

		public uint RefreshNumerator;

		public uint RefreshDenominator;

		public uint ScanLineOrdering;

		public int TargetAvailable;

		public uint TargetStatusFlags;

		public uint Flags;
	}

	[StructLayout(LayoutKind.Sequential, Size = 64)]
	private struct ModeInfo
	{
		public uint InfoType;

		public uint Id;

		public Luid AdapterId;
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct SourceDeviceName
	{
		public uint Type;

		public uint Size;

		public Luid AdapterId;

		public uint Id;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
		public string ViewGdiDeviceName;
	}

	private const uint QdcOnlyActivePaths = 2u;

	private const uint GetSourceName = 1u;

	public static string? BuiltInScreen()
	{
		try
		{
			if (GetDisplayConfigBufferSizes(2u, out var pathCount, out var modeCount) != 0 || pathCount == 0)
			{
				return null;
			}
			PathInfo[] array = new PathInfo[pathCount];
			ModeInfo[] modes = new ModeInfo[modeCount];
			if (QueryDisplayConfig(2u, ref pathCount, array, ref modeCount, modes, 0) != 0)
			{
				return null;
			}
			for (int i = 0; i < pathCount; i++)
			{
				if (ScreenKinds.IsBuiltIn(array[i].TargetOutputTechnology))
				{
					SourceDeviceName sourceDeviceName = default(SourceDeviceName);
					sourceDeviceName.Type = 1u;
					sourceDeviceName.Size = (uint)Marshal.SizeOf<SourceDeviceName>();
					sourceDeviceName.AdapterId = array[i].SourceAdapterId;
					sourceDeviceName.Id = array[i].SourceId;
					SourceDeviceName request = sourceDeviceName;
					if (DisplayConfigGetDeviceInfo(ref request) == 0 && !string.IsNullOrEmpty(request.ViewGdiDeviceName))
					{
						return request.ViewGdiDeviceName;
					}
				}
			}
		}
		catch (Exception ex)
		{
			Log.Write("Built-in screen: " + ex.Message);
		}
		return null;
	}

	[DllImport("user32.dll")]
	private static extern int GetDisplayConfigBufferSizes(uint flags, out uint pathCount, out uint modeCount);

	[DllImport("user32.dll")]
	private static extern int QueryDisplayConfig(uint flags, ref uint pathCount, [Out] PathInfo[] paths, ref uint modeCount, [Out] ModeInfo[] modes, nint topologyId);

	[DllImport("user32.dll")]
	private static extern int DisplayConfigGetDeviceInfo(ref SourceDeviceName request);
}
