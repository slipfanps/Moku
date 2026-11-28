using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Moku.Platform;

namespace Moku.Services;

internal sealed class DdcMonitors : IDisposable
{
	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct PhysicalMonitor
	{
		public nint Handle;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
		public string Description;
	}

	private struct Rect
	{
		public int Left;

		public int Top;

		public int Right;

		public int Bottom;
	}

	private delegate bool MonitorEnumProc(nint monitor, nint hdc, ref Rect rect, nint data);

	private readonly List<(string Screen, nint Handle, uint Min, uint Max)> _monitors = new List<(string, nint, uint, uint)>();

	private readonly object _gate = new object();

	private bool _disposed;

	public int Count
	{
		get
		{
			lock (_gate)
			{
				return _monitors.Count;
			}
		}
	}

	public IReadOnlyList<string> Screens
	{
		get
		{
			lock (_gate)
			{
				List<string> list = new List<string>();
				list.AddRange(_monitors.Select<(string, nint, uint, uint), string>(((string Screen, nint Handle, uint Min, uint Max) m) => m.Screen).Distinct<string>(StringComparer.OrdinalIgnoreCase));
				return new global::_003C_003Ez__ReadOnlyList<string>(list);
			}
		}
	}

	public static DdcMonitors Open()
	{
		DdcMonitors ddcMonitors = new DdcMonitors();
		List<nint> screens = new List<nint>();
		try
		{
			EnumDisplayMonitors(0, 0, delegate(nint monitor, nint _, ref Rect _, nint _)
			{
				screens.Add(monitor);
				return true;
			}, 0);
			foreach (nint item2 in screens)
			{
				if (!GetNumberOfPhysicalMonitorsFromHMONITOR(item2, out var count) || count == 0)
				{
					continue;
				}
				PhysicalMonitor[] array = new PhysicalMonitor[count];
				if (!GetPhysicalMonitorsFromHMONITOR(item2, count, array))
				{
					continue;
				}
				string item = Win32.MonitorDevice(item2);
				PhysicalMonitor[] array2 = array;
				for (int i = 0; i < array2.Length; i++)
				{
					PhysicalMonitor physicalMonitor = array2[i];
					if (GetMonitorBrightness(physicalMonitor.Handle, out var min, out var _, out var max) && max > min)
					{
						ddcMonitors._monitors.Add((item, physicalMonitor.Handle, min, max));
					}
					else
					{
						DestroyPhysicalMonitor(physicalMonitor.Handle);
					}
				}
			}
		}
		catch (Exception ex)
		{
			Log.Write("DDC/CI scan failed: " + ex.Message);
		}
		Log.Write($"DDC/CI monitors with brightness: {ddcMonitors._monitors.Count} ({string.Join(", ", ddcMonitors.Screens)})");
		return ddcMonitors;
	}

	public int? Read(string screen)
	{
		lock (_gate)
		{
			if (_disposed)
			{
				return null;
			}
			foreach (var (a, monitor, num, num2) in _monitors)
			{
				if (SameScreen(a, screen))
				{
					if (!GetMonitorBrightness(monitor, out var _, out var current, out var _))
					{
						return null;
					}
					return (int)Math.Round((double)(current - num) * 100.0 / (double)(num2 - num));
				}
			}
			return null;
		}
	}

	public void Set(string screen, int percent)
	{
		lock (_gate)
		{
			if (_disposed)
			{
				return;
			}
			foreach (var (a, monitor, num, num2) in _monitors)
			{
				if (SameScreen(a, screen) && !SetMonitorBrightness(monitor, num + (uint)Math.Round((double)((num2 - num) * Math.Clamp(percent, 0, 100)) / 100.0)))
				{
					Log.Write("DDC/CI brightness not set on " + screen);
				}
			}
		}
	}

	private static bool SameScreen(string a, string b)
	{
		return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
	}

	public void Dispose()
	{
		lock (_gate)
		{
			if (_disposed)
			{
				return;
			}
			_disposed = true;
			foreach (var monitor in _monitors)
			{
				DestroyPhysicalMonitor(monitor.Handle);
			}
			_monitors.Clear();
		}
	}

	[DllImport("user32.dll")]
	private static extern bool EnumDisplayMonitors(nint hdc, nint clip, MonitorEnumProc proc, nint data);

	[DllImport("dxva2.dll", SetLastError = true)]
	private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(nint monitor, out uint count);

	[DllImport("dxva2.dll", SetLastError = true)]
	private static extern bool GetPhysicalMonitorsFromHMONITOR(nint monitor, uint count, [Out] PhysicalMonitor[] monitors);

	[DllImport("dxva2.dll", SetLastError = true)]
	private static extern bool DestroyPhysicalMonitor(nint monitor);

	[DllImport("dxva2.dll", SetLastError = true)]
	private static extern bool GetMonitorBrightness(nint monitor, out uint min, out uint current, out uint max);

	[DllImport("dxva2.dll", SetLastError = true)]
	private static extern bool SetMonitorBrightness(nint monitor, uint brightness);
}
