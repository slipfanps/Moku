using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32;

namespace Moku.Platform;

internal static class WindowsAccessibility
{
	private struct HIGHCONTRAST
	{
		public uint cbSize;

		public uint dwFlags;

		public nint lpszDefaultScheme;
	}

	private const uint SPI_GETHIGHCONTRAST = 66u;

	private const uint SPI_GETCLIENTAREAANIMATION = 4162u;

	private const uint HCF_HIGHCONTRASTON = 1u;

	[DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
	private static extern bool SystemParametersInfo(uint action, uint param, ref HIGHCONTRAST value, uint winIni);

	[DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
	private static extern bool SystemParametersInfo(uint action, uint param, out bool value, uint winIni);

	public static int TextScalePercent()
	{
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Accessibility");
			return (registryKey?.GetValue("TextScaleFactor") is int num && num >= 100 && num <= 225) ? num : 100;
		}
		catch (Exception ex) when (((ex is SecurityException || ex is UnauthorizedAccessException || ex is IOException) ? 1 : 0) != 0)
		{
			Log.Write("Accessibility: Windows text size unreadable: " + ex.Message);
			return 100;
		}
	}

	public static bool HighContrast()
	{
		HIGHCONTRAST hIGHCONTRAST = default(HIGHCONTRAST);
		hIGHCONTRAST.cbSize = (uint)Marshal.SizeOf<HIGHCONTRAST>();
		HIGHCONTRAST value = hIGHCONTRAST;
		if (SystemParametersInfo(66u, value.cbSize, ref value, 0u))
		{
			return (value.dwFlags & 1) != 0;
		}
		return false;
	}

	public static bool AnimationsOff()
	{
		if (SystemParametersInfo(4162u, 0u, out var value, 0u))
		{
			return !value;
		}
		return false;
	}
}
