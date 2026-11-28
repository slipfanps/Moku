using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;

namespace Moku.Services;

internal static class AudioDevices
{
	[ComImport]
	[Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
	private class PolicyConfigClient
	{
	}

	[ComImport]
	[Guid("f8679f50-850a-41cf-9c72-430f290290c8")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IPolicyConfig
	{
		[PreserveSig]
		int GetMixFormat([MarshalAs(UnmanagedType.LPWStr)] string deviceName, nint format);

		[PreserveSig]
		int GetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string deviceName, bool isDefault, nint format);

		[PreserveSig]
		int ResetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string deviceName);

		[PreserveSig]
		int SetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string deviceName, nint endpointFormat, nint mixFormat);

		[PreserveSig]
		int GetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string deviceName, bool isDefault, nint defaultPeriod, nint minimumPeriod);

		[PreserveSig]
		int SetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string deviceName, nint period);

		[PreserveSig]
		int GetShareMode([MarshalAs(UnmanagedType.LPWStr)] string deviceName, nint mode);

		[PreserveSig]
		int SetShareMode([MarshalAs(UnmanagedType.LPWStr)] string deviceName, nint mode);

		[PreserveSig]
		int GetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string deviceName, bool fxStore, nint key, nint value);

		[PreserveSig]
		int SetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string deviceName, bool fxStore, nint key, nint value);

		[PreserveSig]
		int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string deviceName, int role);

		[PreserveSig]
		int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string deviceName, bool visible);
	}

	private const int RoleConsole = 0;

	private const int RoleMultimedia = 1;

	private const int RoleCommunications = 2;

	public static IReadOnlyList<AudioOutput> Outputs()
	{
		return Devices(DataFlow.Render, Role.Multimedia);
	}

	public static IReadOnlyList<AudioOutput> Inputs()
	{
		return Devices(DataFlow.Capture, Role.Communications);
	}

	private static IReadOnlyList<AudioOutput> Devices(DataFlow flow, Role role)
	{
		try
		{
			using MMDeviceEnumerator mMDeviceEnumerator = new MMDeviceEnumerator();
			string text = "";
			try
			{
				using MMDevice mMDevice = mMDeviceEnumerator.GetDefaultAudioEndpoint(flow, role);
				text = mMDevice.ID;
			}
			catch (COMException)
			{
			}
			List<AudioOutput> list = new List<AudioOutput>();
			foreach (MMDevice item in mMDeviceEnumerator.EnumerateAudioEndPoints(flow, DeviceState.Active))
			{
				using (item)
				{
					list.Add(new AudioOutput(item.ID, ShortName(item.FriendlyName), item.ID == text, item.FriendlyName));
				}
			}
			return list.OrderBy<AudioOutput, string>((AudioOutput d) => d.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
		}
		catch (Exception ex2)
		{
			Log.Write($"Audio {flow} devices unavailable: " + ex2.Message);
			return Array.Empty<AudioOutput>();
		}
	}

	public static bool SetDefault(string id)
	{
		try
		{
			IPolicyConfig policyConfig = (IPolicyConfig)new PolicyConfigClient();
			return (policyConfig.SetDefaultEndpoint(id, 0) == 0) & (policyConfig.SetDefaultEndpoint(id, 1) == 0) & (policyConfig.SetDefaultEndpoint(id, 2) == 0);
		}
		catch (Exception ex)
		{
			Log.Write("Default output not set: " + ex.Message);
			return false;
		}
	}

	public static string? CycleDefault()
	{
		IReadOnlyList<AudioOutput> readOnlyList = Outputs();
		if (readOnlyList.Count < 2)
		{
			return null;
		}
		int num = readOnlyList.ToList().FindIndex((AudioOutput o) => o.IsDefault);
		AudioOutput audioOutput = readOnlyList[(num + 1) % readOnlyList.Count];
		if (!SetDefault(audioOutput.Id))
		{
			return null;
		}
		return audioOutput.Name;
	}

	private static string ShortName(string friendly)
	{
		int num = friendly.IndexOf(" (", StringComparison.Ordinal);
		if (num <= 0 || friendly.Length <= 28)
		{
			return friendly;
		}
		return friendly.Substring(0, num);
	}
}
