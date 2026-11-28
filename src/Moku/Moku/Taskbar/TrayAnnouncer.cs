using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Moku.Core.Taskbar;

namespace Moku.Taskbar;

internal static class TrayAnnouncer
{
	private delegate bool EnumProc(nint window, nint data);

	private static readonly uint TaskbarCreated = RegisterWindowMessage("TaskbarCreated");

	public static int To(IEnumerable<nint> windows)
	{
		int num = 0;
		foreach (nint item in windows.Distinct())
		{
			if (item != 0 && IsWindow(item) && SendNotifyMessage(item, TaskbarCreated, 0, 0))
			{
				num++;
			}
		}
		return num;
	}

	public static int ToAllButWallpapers()
	{
		List<nint> windows = new List<nint>();
		StringBuilder className = new StringBuilder(256);
		StringBuilder title = new StringBuilder(256);
		EnumWindows(delegate(nint window, nint _)
		{
			className.Clear();
			title.Clear();
			GetClassNameW(window, className, className.Capacity);
			GetWindowTextW(window, title, title.Capacity);
			if (!TrayAnnouncements.LeftOut(className.ToString(), title.ToString()))
			{
				windows.Add(window);
			}
			return true;
		}, 0);
		return To(windows);
	}

	[DllImport("user32.dll")]
	private static extern bool EnumWindows(EnumProc proc, nint data);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetClassNameW(nint window, StringBuilder name, int size);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetWindowTextW(nint window, StringBuilder text, int size);

	[DllImport("user32.dll")]
	private static extern bool IsWindow(nint window);

	[DllImport("user32.dll")]
	private static extern bool SendNotifyMessage(nint window, uint message, nint wParam, nint lParam);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern uint RegisterWindowMessage(string name);
}
