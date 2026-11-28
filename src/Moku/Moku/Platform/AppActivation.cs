using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Moku.Core.Integrations;

namespace Moku.Platform;

internal static class AppActivation
{
	private enum ActivateOptions
	{
		None
	}

	[ComImport]
	[Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C")]
	private class ApplicationActivationManager
	{
	}

	[ComImport]
	[Guid("2e941141-7f97-4756-ba1d-9decde894a3d")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IApplicationActivationManager
	{
		[PreserveSig]
		int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string appUserModelId, [MarshalAs(UnmanagedType.LPWStr)] string? arguments, ActivateOptions options, out uint processId);

		[PreserveSig]
		int ActivateForFile([MarshalAs(UnmanagedType.LPWStr)] string appUserModelId, nint itemArray, [MarshalAs(UnmanagedType.LPWStr)] string verb, out uint processId);

		[PreserveSig]
		int ActivateForProtocol([MarshalAs(UnmanagedType.LPWStr)] string appUserModelId, nint itemArray, out uint processId);
	}

	private const int AnyProcess = -1;

	public static void Open(NoticeLaunch launch, string appName)
	{
		if (!launch.CanOpen)
		{
			return;
		}
		AllowSetForegroundWindow(-1);
		Log.Write("Opening " + appName + " from its notification");
		if (launch.Kind == NoticeLaunchKind.Packaged && TryActivate(launch.AppUserModelId))
		{
			return;
		}
		try
		{
			using (Process.Start(new ProcessStartInfo
			{
				FileName = launch.ShellPath,
				UseShellExecute = true
			}))
			{
			}
		}
		catch (Exception ex)
		{
			Log.Write("Open sender failed for " + appName + ": " + ex.Message);
		}
	}

	private static bool TryActivate(string appUserModelId)
	{
		try
		{
			IApplicationActivationManager applicationActivationManager = (IApplicationActivationManager)new ApplicationActivationManager();
			try
			{
				uint processId;
				int num = applicationActivationManager.ActivateApplication(appUserModelId, null, ActivateOptions.None, out processId);
				if (num >= 0)
				{
					return true;
				}
				Log.Write($"Activating {appUserModelId} failed (0x{num:X8}); trying the Apps folder.");
				return false;
			}
			finally
			{
				Marshal.ReleaseComObject(applicationActivationManager);
			}
		}
		catch (Exception ex)
		{
			Log.Write($"Activating {appUserModelId} failed: {ex.Message}; trying the Apps folder.");
			return false;
		}
	}

	[DllImport("user32.dll")]
	private static extern bool AllowSetForegroundWindow(int processId);
}
