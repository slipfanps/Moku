using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Moku.Configuration;

internal static class GlassChrome
{
	private struct AccentPolicy
	{
		public int State;

		public int Flags;

		public uint GradientColor;

		public int AnimationId;
	}

	private struct CompositionAttribute
	{
		public int Attribute;

		public nint Data;

		public int SizeOfData;
	}

	private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

	private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;

	private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;

	private const int DWMWCP_ROUND = 2;

	private const int DWMSBT_TRANSIENTWINDOW = 3;

	private const int ACCENT_ENABLE_ACRYLICBLURBEHIND = 4;

	private const int WCA_ACCENT_POLICY = 19;

	public static bool IsWindows11 => Environment.OSVersion.Version.Build >= 22000;

	private static bool HasSystemBackdrop => Environment.OSVersion.Version.Build >= 22621;

	[DllImport("dwmapi.dll")]
	private static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);

	[DllImport("user32.dll")]
	private static extern int SetWindowCompositionAttribute(nint hwnd, ref CompositionAttribute data);

	public static bool Apply(Window window, uint tintAbgr)
	{
		if (!(PresentationSource.FromVisual(window) is HwndSource hwndSource))
		{
			return false;
		}
		hwndSource.CompositionTarget.BackgroundColor = Colors.Transparent;
		nint handle = hwndSource.Handle;
		int value = 1;
		DwmSetWindowAttribute(handle, 20, ref value, 4);
		if (IsWindows11)
		{
			int value2 = 2;
			DwmSetWindowAttribute(handle, 33, ref value2, 4);
		}
		if (HasSystemBackdrop)
		{
			int value3 = 3;
			if (DwmSetWindowAttribute(handle, 38, ref value3, 4) == 0)
			{
				return true;
			}
		}
		AccentPolicy accentPolicy = default(AccentPolicy);
		accentPolicy.State = 4;
		accentPolicy.Flags = 2;
		accentPolicy.GradientColor = tintAbgr;
		AccentPolicy structure = accentPolicy;
		int num = Marshal.SizeOf<AccentPolicy>();
		nint num2 = Marshal.AllocHGlobal(num);
		try
		{
			Marshal.StructureToPtr(structure, num2, fDeleteOld: false);
			CompositionAttribute compositionAttribute = default(CompositionAttribute);
			compositionAttribute.Attribute = 19;
			compositionAttribute.Data = num2;
			compositionAttribute.SizeOfData = num;
			CompositionAttribute data = compositionAttribute;
			return SetWindowCompositionAttribute(handle, ref data) != 0;
		}
		finally
		{
			Marshal.FreeHGlobal(num2);
		}
	}
}
