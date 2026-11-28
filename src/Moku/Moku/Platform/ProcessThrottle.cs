using System;
using System.Runtime.InteropServices;

namespace Moku.Platform;

/// <summary>
/// Moku's own claim on the machine: CPU priority class, EcoQoS (Windows 11 runs an EcoQoS process on
/// efficient cores and low clocks) and the GPU scheduler's priority for its work. Each switch is applied
/// only when it changes, from any thread; failures are logged once and otherwise ignored.
/// </summary>
internal static class ProcessThrottle
{
	private struct PowerThrottlingState
	{
		public uint Version;

		public uint ControlMask;

		public uint StateMask;
	}

	private const uint NORMAL_PRIORITY_CLASS = 0x20u;

	private const uint BELOW_NORMAL_PRIORITY_CLASS = 0x4000u;

	private const int ProcessPowerThrottling = 4;

	private const uint PROCESS_POWER_THROTTLING_CURRENT_VERSION = 1u;

	private const uint PROCESS_POWER_THROTTLING_EXECUTION_SPEED = 1u;

	private const int D3DKMT_SCHEDULINGPRIORITYCLASS_BELOW_NORMAL = 1;

	private const int D3DKMT_SCHEDULINGPRIORITYCLASS_NORMAL = 2;

	private static readonly object Gate = new object();

	private static uint? _startClass;

	private static (bool Below, bool Eco, bool LowGpu)? _applied;

	private static bool _gpuFailed;

	private static bool _ecoFailed;

	public static (bool Below, bool Eco, bool LowGpu) Current => _applied ?? (false, false, false);

	public static void Apply(bool belowNormal, bool ecoQos, bool lowGpu)
	{
		lock (Gate)
		{
			(bool, bool, bool) wanted = (belowNormal, ecoQos, lowGpu);
			if (_applied == wanted)
			{
				return;
			}
			(bool Below, bool Eco, bool LowGpu) was = _applied ?? (false, false, false);
			_applied = wanted;
			nint self = GetCurrentProcess();
			if (was.Below != belowNormal || !_startClass.HasValue)
			{
				_startClass ??= GetPriorityClass(self) is var c and not 0 ? c : NORMAL_PRIORITY_CLASS;
				uint target = belowNormal ? BELOW_NORMAL_PRIORITY_CLASS : _startClass.Value;
				if (!SetPriorityClass(self, target))
				{
					Log.Write($"Resource saver: priority class 0x{target:X} refused ({Marshal.GetLastWin32Error()})");
				}
			}
			if (was.Eco != ecoQos && !_ecoFailed)
			{
				// On: execution speed throttled (EcoQoS). Off: hand the decision back to Windows.
				PowerThrottlingState state = new PowerThrottlingState
				{
					Version = PROCESS_POWER_THROTTLING_CURRENT_VERSION,
					ControlMask = ecoQos ? PROCESS_POWER_THROTTLING_EXECUTION_SPEED : 0u,
					StateMask = ecoQos ? PROCESS_POWER_THROTTLING_EXECUTION_SPEED : 0u
				};
				try
				{
					if (!SetProcessInformation(self, ProcessPowerThrottling, ref state, (uint)Marshal.SizeOf<PowerThrottlingState>()))
					{
						Log.Write($"Resource saver: EcoQoS refused ({Marshal.GetLastWin32Error()})");
					}
				}
				catch (EntryPointNotFoundException)
				{
					_ecoFailed = true;
				}
			}
			if (was.LowGpu != lowGpu && !_gpuFailed)
			{
				try
				{
					int status = D3DKMTSetProcessSchedulingPriorityClass(self, lowGpu ? D3DKMT_SCHEDULINGPRIORITYCLASS_BELOW_NORMAL : D3DKMT_SCHEDULINGPRIORITYCLASS_NORMAL);
					if (status != 0)
					{
						Log.Write($"Resource saver: GPU priority refused (0x{status:X8})");
					}
				}
				catch (Exception ex) when (ex is EntryPointNotFoundException || ex is DllNotFoundException)
				{
					_gpuFailed = true;
				}
			}
		}
	}

	/// <summary>Back to how the process started (used on exit and when the feature is turned off).</summary>
	public static void Restore()
	{
		Apply(belowNormal: false, ecoQos: false, lowGpu: false);
	}

	[DllImport("kernel32.dll")]
	private static extern nint GetCurrentProcess();

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern uint GetPriorityClass(nint process);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool SetPriorityClass(nint process, uint priorityClass);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool SetProcessInformation(nint process, int informationClass, ref PowerThrottlingState information, uint size);

	[DllImport("gdi32.dll")]
	private static extern int D3DKMTSetProcessSchedulingPriorityClass(nint process, int priority);
}
