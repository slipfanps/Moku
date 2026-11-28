using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace MokuSetup.Core;

/// <summary>
/// .lnk files through the shell's own ShellLink object. No AppUserModelID is set, like the shortcuts the app
/// itself expects (see ShortcutAppId in the app).
/// </summary>
internal static class Shortcuts
{
	[ComImport]
	[Guid("00021401-0000-0000-C000-000000000046")]
	private class ShellLink
	{
	}

	[ComImport]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	[Guid("000214F9-0000-0000-C000-000000000046")]
	private interface IShellLinkW
	{
		void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int max, nint findData, uint flags);
		void GetIDList(out nint idl);
		void SetIDList(nint idl);
		void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder name, int max);
		void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
		void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder dir, int max);
		void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string dir);
		void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder args, int max);
		void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
		void GetHotkey(out short hotkey);
		void SetHotkey(short hotkey);
		void GetShowCmd(out int showCmd);
		void SetShowCmd(int showCmd);
		void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int max, out int icon);
		void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int icon);
		void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
		void Resolve(nint hwnd, uint flags);
		void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
	}

	public const string Name = Brand.DisplayName + ".lnk";

	public static string StartMenuPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Name);

	public static string DesktopPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Name);

	public static void Create(string linkPath, string target, string description)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(linkPath)!);
		object link = new ShellLink();
		try
		{
			IShellLinkW shell = (IShellLinkW)link;
			shell.SetPath(target);
			shell.SetWorkingDirectory(Path.GetDirectoryName(target)!);
			shell.SetIconLocation(target, 0);
			shell.SetDescription(description);
			((IPersistFile)link).Save(linkPath, true);
		}
		finally
		{
			Marshal.FinalReleaseComObject(link);
		}
	}

	/// <summary>The target of a .lnk, or null when it cannot be read.</summary>
	public static string? TargetOf(string linkPath)
	{
		if (!File.Exists(linkPath))
		{
			return null;
		}
		object link = new ShellLink();
		try
		{
			((IPersistFile)link).Load(linkPath, 0);
			StringBuilder path = new StringBuilder(1024);
			((IShellLinkW)link).GetPath(path, path.Capacity, 0, 0x4 /* SLGP_RAWPATH */);
			return Environment.ExpandEnvironmentVariables(path.ToString());
		}
		catch (Exception)
		{
			return null;
		}
		finally
		{
			Marshal.FinalReleaseComObject(link);
		}
	}

	/// <summary>Deletes a shortcut only when it points into <paramref name="installDir"/>.</summary>
	public static bool DeleteIfOurs(string linkPath, string installDir)
	{
		string? target = TargetOf(linkPath);
		if (target == null || !Paths.IsInside(target, installDir))
		{
			return false;
		}
		File.Delete(linkPath);
		return true;
	}
}
