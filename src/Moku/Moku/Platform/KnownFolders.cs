using System;
using System.Runtime.InteropServices;

namespace Moku.Platform;

internal static partial class KnownFolders
{
	private static readonly Guid Downloads = new Guid("374DE290-123F-4565-9164-39C4925E467B");

	[LibraryImport("shell32.dll")]
	private static partial int SHGetKnownFolderPath(in Guid id, uint flags, nint token, out nint path);

	public static string? DownloadsPath()
	{
		nint path = 0;
		try
		{
			if (SHGetKnownFolderPath(in Downloads, 0u, 0, out path) != 0)
			{
				return null;
			}
			return Marshal.PtrToStringUni(path);
		}
		catch (Exception ex)
		{
			Log.Write("Downloads folder could not be resolved: " + ex.Message);
			return null;
		}
		finally
		{
			if (path != 0)
			{
				Marshal.FreeCoTaskMem(path);
			}
		}
	}
}
