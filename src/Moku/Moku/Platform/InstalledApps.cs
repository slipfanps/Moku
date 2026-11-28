using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace Moku.Platform;

internal static class InstalledApps
{
	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct SHFILEINFO
	{
		public nint hIcon;

		public int iIcon;

		public uint dwAttributes;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
		public string szDisplayName;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
		public string szTypeName;
	}

	public const string Prefix = "shell:AppsFolder\\";

	private const uint SHGFI_ICON = 256u;

	private const uint SHGFI_LARGEICON = 0u;

	private const uint SHGFI_DISPLAYNAME = 512u;

	private const uint SHGFI_PIDL = 8u;

	public static bool IsShellPath(string path)
	{
		return path.StartsWith("shell:AppsFolder\\", StringComparison.OrdinalIgnoreCase);
	}

	public static IReadOnlyList<InstalledApp> List()
	{
		List<InstalledApp> list = new List<InstalledApp>();
		object obj = null;
		object obj2 = null;
		try
		{
			Type typeFromProgID = Type.GetTypeFromProgID("Shell.Application");
			if ((object)typeFromProgID == null)
			{
				return list;
			}
			dynamic val = (obj = Activator.CreateInstance(typeFromProgID));
			dynamic val2 = (obj2 = val.NameSpace("shell:AppsFolder"));
			foreach (dynamic item in val2.Items())
			{
				string text = item.Name;
				string text2 = item.Path;
				if (!string.IsNullOrWhiteSpace(text) && !string.IsNullOrWhiteSpace(text2))
				{
					string text3 = text.ToLowerInvariant();
					if (!text3.Contains("uninstall") && !text3.EndsWith(" help") && !text3.Contains("readme") && !text3.EndsWith(" documentation"))
					{
						list.Add(new InstalledApp(text, "shell:AppsFolder\\" + text2));
					}
				}
			}
		}
		catch (Exception ex)
		{
			Log.Write("Installed apps unavailable: " + ex.Message);
		}
		finally
		{
			if (obj2 != null && Marshal.IsComObject(obj2))
			{
				Marshal.FinalReleaseComObject(obj2);
			}
			if (obj != null && Marshal.IsComObject(obj))
			{
				Marshal.FinalReleaseComObject(obj);
			}
		}
		return (from g in list.GroupBy<InstalledApp, string>((InstalledApp a) => a.Name, StringComparer.CurrentCultureIgnoreCase)
			select g.First()).OrderBy<InstalledApp, string>((InstalledApp a) => a.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
	}

	public static string? DisplayName(string shellPath)
	{
		SHFILEINFO info = default(SHFILEINFO);
		nint num = Parse(shellPath);
		if (num == 0)
		{
			return null;
		}
		try
		{
			return (SHGetFileInfo(num, 0u, ref info, (uint)Marshal.SizeOf<SHFILEINFO>(), 520u) != 0) ? info.szDisplayName : null;
		}
		finally
		{
			Marshal.FreeCoTaskMem(num);
		}
	}

	public static nint IconHandle(string shellPath)
	{
		SHFILEINFO info = default(SHFILEINFO);
		nint num = Parse(shellPath);
		if (num == 0)
		{
			return 0;
		}
		try
		{
			return (SHGetFileInfo(num, 0u, ref info, (uint)Marshal.SizeOf<SHFILEINFO>(), 264u) != 0) ? info.hIcon : 0;
		}
		finally
		{
			Marshal.FreeCoTaskMem(num);
		}
	}

	private static nint Parse(string shellPath)
	{
		try
		{
			nint pidl;
			uint sfgaoOut;
			return (SHParseDisplayName(shellPath, 0, out pidl, 0u, out sfgaoOut) == 0) ? pidl : 0;
		}
		catch (Exception)
		{
			return 0;
		}
	}

	[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
	private static extern int SHParseDisplayName(string name, nint bindingContext, out nint pidl, uint sfgaoIn, out uint sfgaoOut);

	[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
	private static extern nint SHGetFileInfo(nint pidl, uint attributes, ref SHFILEINFO info, uint size, uint flags);
}
