using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using Moku.Configuration;
using Moku.Platform;

namespace Moku.Services.Assistant;

/// <summary>
/// Moku's hands on the desktop: the app windows on screen, bringing one forward, closing it politely (or, on
/// an explicit «убей», ending its processes), a fixed list of key combinations and the clipboard image. Never
/// types text, never touches Windows' own processes, never anything from another user session.
/// </summary>
internal static class DesktopControl
{
	internal sealed record AppWindow(nint Handle, int Pid, string Process, string Title);

	private struct INPUT
	{
		public uint type;

		public InputUnion u;
	}

	[StructLayout(LayoutKind.Explicit)]
	private struct InputUnion
	{
		[FieldOffset(0)]
		public KEYBDINPUT ki;

		[FieldOffset(0)]
		public MOUSEINPUT mi;
	}

	private struct KEYBDINPUT
	{
		public ushort wVk;

		public ushort wScan;

		public uint dwFlags;

		public uint time;

		public nint dwExtraInfo;
	}

	private struct MOUSEINPUT
	{
		public int dx;

		public int dy;

		public uint mouseData;

		public uint dwFlags;

		public uint time;

		public nint dwExtraInfo;
	}

	private const uint WM_CLOSE = 16u;

	private const int SW_MAXIMIZE = 3;

	private const int SW_RESTORE = 9;

	private const int GW_OWNER = 4;

	private const int GWL_EXSTYLE = -20;

	private const int WS_EX_TOOLWINDOW = 128;

	private const int DWMWA_CLOAKED = 14;

	private const uint KEYEVENTF_EXTENDEDKEY = 1u;

	private const uint KEYEVENTF_KEYUP = 2u;

	/// <summary>Never closed, never killed: Windows itself, the shell, security, Moku.</summary>
	private static readonly HashSet<string> Protected = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"System", "Idle", "Registry", "smss", "csrss", "wininit", "winlogon", "services", "lsass", "LsaIso", "svchost", "fontdrvhost", "dwm",
		"explorer", "sihost", "ctfmon", "taskhostw", "RuntimeBroker", "SearchHost", "SearchApp", "SearchUI", "StartMenuExperienceHost",
		"ShellExperienceHost", "ShellHost", "TextInputHost", "ApplicationFrameHost", "conhost", "OpenConsole", "spoolsv", "audiodg", "MsMpEng",
		"NisSrv", "SecurityHealthService", "SecurityHealthSystray", "smartscreen", "WUDFHost", "dllhost", "Memory Compression", "LockApp",
		"LogonUI", "userinit", "SystemSettingsBroker", "WmiPrvSE", "MoUsoCoreWorker", "TrustedInstaller", "consent", "Moku", "Widgets",
		"WidgetService", "PhoneExperienceHost", "CrossDeviceService"
	};

	/// <summary>Also left open by «закрой всё»: the console hosts, editors and the Claude app the owner works in.</summary>
	private static readonly HashSet<string> KeepOnCloseAll = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"claude", "Claude", "WindowsTerminal", "powershell", "pwsh", "cmd", "Code", "Taskmgr"
	};

	private static readonly HashSet<string> ShellClasses = new HashSet<string>(StringComparer.Ordinal)
	{
		"Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "NotifyIconOverflowWindow", "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow"
	};

	/// <summary>Key combinations Moku (and the AI) may press. Nothing that deletes, nothing that types.</summary>
	public static readonly IReadOnlyList<string> KeyNames = new string[]
	{
		"ctrl+c", "ctrl+v", "ctrl+x", "ctrl+a", "ctrl+z", "ctrl+y", "ctrl+s", "ctrl+f", "ctrl+t", "ctrl+w", "ctrl+shift+t", "ctrl+n",
		"ctrl+tab", "ctrl+shift+tab", "ctrl+plus", "ctrl+minus", "ctrl+0", "ctrl+home", "ctrl+end", "alt+tab", "alt+left", "alt+right",
		"win+d", "win+m", "win+shift+m", "win+tab", "win+v", "win+e", "win+space", "win+up", "win+down", "win+shift+s",
		"enter", "esc", "tab", "shift+tab", "space", "up", "down", "left", "right", "pageup", "pagedown", "home", "end", "f5", "f11"
	};

	private static readonly HashSet<string> Allowed = new HashSet<string>(KeyNames, StringComparer.Ordinal);

	/// <summary>«Ctrl + C», «control+c», «Escape» → the canonical «ctrl+c» / «esc» (modifiers in the order win, ctrl, alt, shift).</summary>
	public static string Canonical(string combo)
	{
		List<string> list = new List<string>();
		string text = "";
		foreach (string item in combo.ToLowerInvariant().Replace(" ", "").Split('+', StringSplitOptions.RemoveEmptyEntries))
		{
			string text2 = item switch
			{
				"control" or "ctl" or "strg" => "ctrl",
				"windows" or "meta" or "super" or "cmd" or "lwin" => "win",
				"escape" => "esc",
				"return" => "enter",
				"pgdn" or "pagedn" => "pagedown",
				"pgup" => "pageup",
				"spacebar" => "space",
				"equals" or "=" or "plus" => "plus",
				"-" or "minus" => "minus",
				_ => item,
			};
			if (text2 == "ctrl" || text2 == "alt" || text2 == "shift" || text2 == "win")
			{
				if (!list.Contains(text2))
				{
					list.Add(text2);
				}
			}
			else
			{
				text = text2;
			}
		}
		if (combo.TrimEnd().EndsWith("++", StringComparison.Ordinal))
		{
			text = "plus";
		}
		string[] order = new string[4] { "win", "ctrl", "alt", "shift" };
		IEnumerable<string> values = order.Where(list.Contains).Append(text).Where((string s) => s.Length > 0);
		return string.Join("+", values);
	}

	public static bool IsAllowed(string combo)
	{
		return Allowed.Contains(Canonical(combo));
	}

	/// <summary>Presses an allowed combination in the window in front; false when it isn't allowed or Windows refused it.</summary>
	public static bool Press(string combo)
	{
		string text = Canonical(combo);
		if (!Allowed.Contains(text))
		{
			Log.Write("Assistant: key " + combo + " is not on the allowed list");
			return false;
		}
		List<ushort> list = new List<ushort>();
		foreach (string item in text.Split('+'))
		{
			ushort num = Vk(item);
			if (num == 0)
			{
				return false;
			}
			list.Add(num);
		}
		return Send(list.ToArray());
	}

	private static ushort Vk(string key)
	{
		switch (key)
		{
		case "ctrl":
			return 17;
		case "shift":
			return 16;
		case "alt":
			return 18;
		case "win":
			return 91;
		case "enter":
			return 13;
		case "esc":
			return 27;
		case "tab":
			return 9;
		case "space":
			return 32;
		case "left":
			return 37;
		case "up":
			return 38;
		case "right":
			return 39;
		case "down":
			return 40;
		case "pageup":
			return 33;
		case "pagedown":
			return 34;
		case "end":
			return 35;
		case "home":
			return 36;
		case "plus":
			return 187;
		case "minus":
			return 189;
		default:
			if (key.Length == 1 && ((key[0] >= 'a' && key[0] <= 'z') || (key[0] >= '0' && key[0] <= '9')))
			{
				return char.ToUpperInvariant(key[0]);
			}
			if (key.Length >= 2 && key[0] == 'f' && int.TryParse(key.AsSpan(1), out var result) && result >= 1 && result <= 12)
			{
				return (ushort)(111 + result);
			}
			return 0;
		}
	}

	private static bool Extended(ushort vk)
	{
		if ((vk < 33 || vk > 46) && vk != 91 && vk != 92)
		{
			if (vk >= 166)
			{
				return vk <= 183;
			}
			return false;
		}
		return true;
	}

	/// <summary>Presses the keys in order and releases them in reverse (a chord), with scan codes for apps that read them.</summary>
	internal static bool Send(params ushort[] keys)
	{
		INPUT[] array = new INPUT[keys.Length * 2];
		for (int i = 0; i < keys.Length; i++)
		{
			array[i] = Input(keys[i], up: false);
			array[keys.Length * 2 - 1 - i] = Input(keys[i], up: true);
		}
		uint num = SendInput((uint)array.Length, array, Marshal.SizeOf<INPUT>());
		if (num != array.Length)
		{
			Log.Write($"Assistant: SendInput sent {num} of {array.Length} key events ({Marshal.GetLastWin32Error()})");
			return false;
		}
		return true;
	}

	private static INPUT Input(ushort vk, bool up)
	{
		uint num = (up ? KEYEVENTF_KEYUP : 0u) | (Extended(vk) ? KEYEVENTF_EXTENDEDKEY : 0u);
		INPUT result = default(INPUT);
		result.type = 1u;
		result.u.ki = new KEYBDINPUT
		{
			wVk = vk,
			wScan = (ushort)MapVirtualKey(vk, 0u),
			dwFlags = num
		};
		return result;
	}

	/// <summary>Top-level app windows of other processes, front to back, as Alt+Tab would list them.</summary>
	public static List<AppWindow> Windows()
	{
		List<AppWindow> list = new List<AppWindow>();
		int own = Environment.ProcessId;
		Dictionary<int, string> names = new Dictionary<int, string>();
		EnumWindows(delegate(nint hwnd, nint _)
		{
			try
			{
				if (!IsWindowVisible(hwnd) || GetWindow(hwnd, GW_OWNER) != 0 || (GetWindowLongPtr(hwnd, GWL_EXSTYLE) & WS_EX_TOOLWINDOW) != 0 || Cloaked(hwnd) || GetWindowTextLength(hwnd) == 0 || ShellClasses.Contains(ClassOf(hwnd)))
				{
					return true;
				}
				GetWindowThreadProcessId(hwnd, out var processId);
				int num = RealPid(hwnd, (int)processId, names);
				if (num == own || num == 0)
				{
					return true;
				}
				list.Add(new AppWindow(hwnd, num, NameOf(num, names), TitleOf(hwnd)));
			}
			catch (Exception)
			{
			}
			return true;
		}, 0);
		return list;
	}

	/// <summary>The windows of a catalog app (by its process names and path hint); for the Explorer only its folder windows.</summary>
	public static List<AppWindow> WindowsOf(CatalogApp app)
	{
		if (app.Id == "explorer")
		{
			return Windows().Where((AppWindow w) => w.Process.Equals("explorer", StringComparison.OrdinalIgnoreCase) && ClassOf(w.Handle) == "CabinetWClass").ToList();
		}
		return Windows().Where((AppWindow w) => app.Processes.Contains(w.Process, StringComparer.OrdinalIgnoreCase) && PathFits(app, w.Pid)).ToList();
	}

	public static List<AppWindow> WindowsOf(IReadOnlyCollection<string> processes)
	{
		return Windows().Where((AppWindow w) => processes.Contains(w.Process, StringComparer.OrdinalIgnoreCase)).ToList();
	}

	/// <summary>Windows of an app that isn't in the catalog: process name, file description or title close to what was said.</summary>
	public static List<AppWindow> WindowsLike(string spoken)
	{
		string text = IntentParser.Normalize(spoken);
		if (text.Length < 3)
		{
			return new List<AppWindow>();
		}
		string latin = AppFinder.Translit(text);
		List<(AppWindow, int)> list = new List<(AppWindow, int)>();
		foreach (AppWindow item in Windows())
		{
			if (!Protected.Contains(item.Process))
			{
				int num = Math.Min(AppFinder.Score(latin, text, item.Process), AppFinder.Score(latin, text, Describe(item.Pid, item.Process)));
				if (text.Length >= 4 && item.Title.Contains(spoken.Trim(), StringComparison.OrdinalIgnoreCase))
				{
					num = Math.Min(num, 2);
				}
				if (num <= 2)
				{
					list.Add((item, num));
				}
			}
		}
		if (list.Count == 0)
		{
			return new List<AppWindow>();
		}
		int best = list.Min<(AppWindow, int)>(((AppWindow, int) x) => x.Item2);
		string process = list.First<(AppWindow, int)>(((AppWindow, int) x) => x.Item2 == best).Item1.Process;
		return (from x in list
			where x.Item1.Process.Equals(process, StringComparison.OrdinalIgnoreCase)
			select x.Item1).ToList();
	}

	/// <summary>Browser windows whose title (the tab in front) names the site: «YouTube», «ВКонтакте».</summary>
	public static List<AppWindow> SiteTabs(CatalogApp site)
	{
		if (site.Titles.Length == 0)
		{
			return new List<AppWindow>();
		}
		HashSet<string> browsers = new HashSet<string>(from a in AppCatalog.All
			where a.Is(AppTraits.Browser)
			from p in a.Processes
			select p, StringComparer.OrdinalIgnoreCase);
		return Windows().Where((AppWindow w) => browsers.Contains(w.Process) && site.Titles.Any((string t) => w.Title.Contains(t, StringComparison.OrdinalIgnoreCase))).ToList();
	}

	/// <summary>The running processes of a catalog app in this session (not Windows' own).</summary>
	public static List<Process> ProcessesOf(CatalogApp app)
	{
		List<Process> list = new List<Process>();
		int sessionId = Process.GetCurrentProcess().SessionId;
		foreach (string process in app.Processes)
		{
			if (Protected.Contains(process))
			{
				continue;
			}
			foreach (Process item in Process.GetProcessesByName(process))
			{
				if (item.Id != Environment.ProcessId && SessionOf(item) == sessionId && PathFits(app, item.Id))
				{
					list.Add(item);
				}
				else
				{
					item.Dispose();
				}
			}
		}
		return list;
	}

	public static bool IsRunning(CatalogApp app)
	{
		List<Process> list = ProcessesOf(app);
		bool result = list.Count > 0;
		foreach (Process item in list)
		{
			item.Dispose();
		}
		return result;
	}

	public static bool IsProtected(string process)
	{
		return Protected.Contains(process);
	}

	/// <summary>Asks windows to close (WM_CLOSE, what the ✕ does): apps may ask to save. Never the shell's own windows.</summary>
	public static int CloseWindows(IEnumerable<AppWindow> windows)
	{
		int num = 0;
		foreach (AppWindow window in windows)
		{
			if (!Protected.Contains(window.Process) || (window.Process.Equals("explorer", StringComparison.OrdinalIgnoreCase) && ClassOf(window.Handle) == "CabinetWClass"))
			{
				if (PostMessage(window.Handle, WM_CLOSE, 0, 0))
				{
					num++;
				}
			}
		}
		return num;
	}

	/// <summary>«выключай шарманку»: every user app window is asked to close; how many apps were asked.</summary>
	public static int CloseAllApps()
	{
		List<AppWindow> list = (from w in Windows()
			where !Protected.Contains(w.Process) && !KeepOnCloseAll.Contains(w.Process)
			select w).ToList();
		CloseWindows(list);
		return list.Select((AppWindow w) => w.Process.ToLowerInvariant()).Distinct().Count();
	}

	/// <summary>Ends processes on an explicit «убей»/«принудительно»; Windows' own and Moku are refused.</summary>
	public static int Kill(IEnumerable<Process> processes)
	{
		int num = 0;
		int sessionId = Process.GetCurrentProcess().SessionId;
		foreach (Process process in processes)
		{
			try
			{
				if (process.Id != Environment.ProcessId && !Protected.Contains(process.ProcessName) && SessionOf(process) == sessionId && !process.HasExited)
				{
					process.Kill(entireProcessTree: true);
					num++;
				}
			}
			catch (Exception ex) when (ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception || ex is NotSupportedException || ex is AggregateException)
			{
				Log.Write("Assistant: could not end " + SafeName(process) + ": " + ex.Message);
			}
		}
		return num;
	}

	/// <summary>Only on an explicit «перезапусти проводник»: ends this session's Explorer and starts it again if Windows doesn't.</summary>
	public static async Task<bool> RestartExplorer()
	{
		int sessionId = Process.GetCurrentProcess().SessionId;
		int num = 0;
		foreach (Process item in Process.GetProcessesByName("explorer"))
		{
			using (item)
			{
				try
				{
					if (SessionOf(item) == sessionId)
					{
						item.Kill();
						num++;
					}
				}
				catch (Exception ex) when (ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception)
				{
					Log.Write("Assistant: explorer restart: " + ex.Message);
				}
			}
		}
		await Task.Delay(2500).ConfigureAwait(continueOnCapturedContext: false);
		Process[] processesByName = Process.GetProcessesByName("explorer");
		bool flag = processesByName.Any((Process p) => SessionOf(p) == sessionId);
		Process[] array = processesByName;
		foreach (Process process in array)
		{
			process.Dispose();
		}
		if (!flag)
		{
			try
			{
				Process.Start(new ProcessStartInfo("explorer.exe")
				{
					UseShellExecute = true
				})?.Dispose();
			}
			catch (Exception ex2)
			{
				Log.Write("Assistant: explorer did not start: " + ex2.Message);
				return false;
			}
		}
		return num > 0;
	}

	/// <summary>Brings a window to the front (restoring it when minimized); true when it ended up in front.</summary>
	public static bool Activate(nint window)
	{
		WindowSwitch.LetClickedAppTakeFocus();
		WindowSwitch.Activate(window);
		return WindowSwitch.IsInFront(window, GetForegroundWindow());
	}

	public static nint Foreground()
	{
		return WindowSwitch.FrontOfAnotherApp();
	}

	public static void Minimize(nint window)
	{
		WindowSwitch.Minimize(window);
	}

	public static void Maximize(nint window)
	{
		ShowWindowAsync(window, SW_MAXIMIZE);
	}

	public static void Restore(nint window)
	{
		ShowWindowAsync(window, SW_RESTORE);
	}

	/// <summary>The desktop, the taskbar and the like: no «закрой окно» for them.</summary>
	public static bool IsShell(nint window)
	{
		if (window != 0)
		{
			return ShellClasses.Contains(ClassOf(window));
		}
		return true;
	}

	/// <summary>The friendly names of the apps on screen («Telegram, Google Chrome»), at most fifteen.</summary>
	public static IReadOnlyList<string> OpenAppNames(bool russian)
	{
		List<string> list = new List<string>();
		foreach (IGrouping<string, AppWindow> item in from w in Windows()
			group w by w.Process.ToLowerInvariant())
		{
			AppWindow appWindow = item.First();
			CatalogApp? catalogApp = AppCatalog.All.FirstOrDefault((CatalogApp a) => a.Processes.Contains(appWindow.Process, StringComparer.OrdinalIgnoreCase) && PathFits(a, appWindow.Pid));
			string text = catalogApp?.Label(russian) ?? Describe(appWindow.Pid, appWindow.Process);
			if (!list.Contains(text))
			{
				list.Add(text);
			}
			if (list.Count >= 15)
			{
				break;
			}
		}
		return list;
	}

	public static string ScreenshotFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");

	/// <summary>The newest picture in Pictures\Screenshots written at or after <paramref name="notBefore"/> (Moku's, Win+PrtScn's, the Snipping Tool's).</summary>
	public static string? NewestScreenshot(DateTime notBefore)
	{
		try
		{
			DirectoryInfo directoryInfo = new DirectoryInfo(ScreenshotFolder);
			if (!directoryInfo.Exists)
			{
				return null;
			}
			FileInfo? fileInfo = null;
			foreach (FileInfo item in directoryInfo.EnumerateFiles("*.png"))
			{
				if (item.LastWriteTime >= notBefore && (fileInfo == null || item.LastWriteTime > fileInfo.LastWriteTime))
				{
					fileInfo = item;
				}
			}
			return fileInfo?.FullName;
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException)
		{
			return null;
		}
	}

	/// <summary>Waits for a screenshot newer than <paramref name="since"/> that can be read (fully written).</summary>
	public static async Task<string?> WaitForScreenshot(DateTime since, TimeSpan timeout)
	{
		DateTime until = DateTime.UtcNow + timeout;
		while (DateTime.UtcNow < until)
		{
			string? text = NewestScreenshot(since);
			if (text != null)
			{
				try
				{
					using (new FileStream(text, FileMode.Open, FileAccess.Read, FileShare.Read))
					{
					}
					return text;
				}
				catch (IOException)
				{
				}
			}
			await Task.Delay(150).ConfigureAwait(continueOnCapturedContext: false);
		}
		return null;
	}

	/// <summary>Puts a picture on the clipboard (as an image and as a file, so chats and Explorer both take it).</summary>
	public static async Task<bool> CopyImage(string path)
	{
		TaskCompletionSource<bool> done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
		UiThread.Post(delegate
		{
			try
			{
				BitmapImage bitmapImage = new BitmapImage();
				bitmapImage.BeginInit();
				bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
				bitmapImage.UriSource = new Uri(path);
				bitmapImage.EndInit();
				bitmapImage.Freeze();
				DataObject dataObject = new DataObject();
				dataObject.SetImage(bitmapImage);
				dataObject.SetFileDropList(new StringCollection { path });
				for (int i = 0; ; i++)
				{
					try
					{
						Clipboard.SetDataObject(dataObject, copy: true);
						break;
					}
					catch (COMException) when (i < 3)
					{
						Thread.Sleep(80);
					}
				}
				done.TrySetResult(result: true);
			}
			catch (Exception ex) when (ex is COMException || ex is IOException || ex is NotSupportedException || ex is UriFormatException || ex is ExternalException)
			{
				Log.Write("Assistant: image copy failed: " + ex.Message);
				done.TrySetResult(result: false);
			}
		});
		try
		{
			return await done.Task.WaitAsync(TimeSpan.FromSeconds(5.0)).ConfigureAwait(continueOnCapturedContext: false);
		}
		catch (TimeoutException)
		{
			return false;
		}
	}

	private static bool PathFits(CatalogApp app, int pid)
	{
		if (app.PathHint == null)
		{
			return true;
		}
		string text = GameDetector.QueryPath(pid);
		if (app.PathHint.StartsWith('!'))
		{
			return !text.Contains(app.PathHint.Substring(1), StringComparison.OrdinalIgnoreCase);
		}
		return text.Contains(app.PathHint, StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>A Store app's frame belongs to ApplicationFrameHost; its content window to the real app.</summary>
	private static int RealPid(nint hwnd, int pid, Dictionary<int, string> names)
	{
		if (!NameOf(pid, names).Equals("ApplicationFrameHost", StringComparison.OrdinalIgnoreCase))
		{
			return pid;
		}
		int real = pid;
		EnumChildWindows(hwnd, delegate(nint child, nint _)
		{
			GetWindowThreadProcessId(child, out var processId);
			if (processId != 0 && processId != pid)
			{
				real = (int)processId;
				return false;
			}
			return true;
		}, 0);
		return real;
	}

	private static string NameOf(int pid, Dictionary<int, string> names)
	{
		if (names.TryGetValue(pid, out string? value))
		{
			return value;
		}
		string text;
		try
		{
			using Process process = Process.GetProcessById(pid);
			text = process.ProcessName;
		}
		catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException)
		{
			text = "";
		}
		names[pid] = text;
		return text;
	}

	private static string Describe(int pid, string fallback)
	{
		try
		{
			string text = GameDetector.QueryPath(pid);
			if (text.Length > 0)
			{
				string? fileDescription = FileVersionInfo.GetVersionInfo(text).FileDescription;
				if (!string.IsNullOrWhiteSpace(fileDescription))
				{
					return fileDescription.Trim();
				}
			}
		}
		catch (Exception ex) when (ex is FileNotFoundException || ex is IOException || ex is ArgumentException)
		{
		}
		return fallback;
	}

	private static int SessionOf(Process p)
	{
		try
		{
			return p.SessionId;
		}
		catch (Exception ex) when (ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception)
		{
			return -1;
		}
	}

	private static string SafeName(Process p)
	{
		try
		{
			return p.ProcessName;
		}
		catch (InvalidOperationException)
		{
			return "?";
		}
	}

	private static bool Cloaked(nint hwnd)
	{
		if (DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out var value, 4) == 0)
		{
			return value != 0;
		}
		return false;
	}

	private static string ClassOf(nint hwnd)
	{
		StringBuilder stringBuilder = new StringBuilder(256);
		if (GetClassName(hwnd, stringBuilder, stringBuilder.Capacity) <= 0)
		{
			return "";
		}
		return stringBuilder.ToString();
	}

	private static string TitleOf(nint hwnd)
	{
		int windowTextLength = GetWindowTextLength(hwnd);
		if (windowTextLength <= 0)
		{
			return "";
		}
		StringBuilder stringBuilder = new StringBuilder(windowTextLength + 1);
		GetWindowText(hwnd, stringBuilder, stringBuilder.Capacity);
		return stringBuilder.ToString();
	}

	private delegate bool EnumProc(nint hwnd, nint lParam);

	[DllImport("user32.dll")]
	private static extern bool EnumWindows(EnumProc proc, nint lParam);

	[DllImport("user32.dll")]
	private static extern bool EnumChildWindows(nint parent, EnumProc proc, nint lParam);

	[DllImport("user32.dll")]
	private static extern bool IsWindowVisible(nint hwnd);

	[DllImport("user32.dll")]
	private static extern nint GetWindow(nint hwnd, int cmd);

	[DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
	private static extern nint GetWindowLongPtr(nint hwnd, int index);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetWindowTextLength(nint hwnd);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetWindowText(nint hwnd, StringBuilder text, int max);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetClassName(nint hwnd, StringBuilder name, int max);

	[DllImport("user32.dll")]
	private static extern uint GetWindowThreadProcessId(nint hwnd, out uint processId);

	[DllImport("user32.dll")]
	private static extern nint GetForegroundWindow();

	[DllImport("user32.dll", EntryPoint = "PostMessageW")]
	private static extern bool PostMessage(nint hwnd, uint msg, nint wParam, nint lParam);

	[DllImport("user32.dll")]
	private static extern bool ShowWindowAsync(nint hwnd, int cmd);

	[DllImport("dwmapi.dll")]
	private static extern int DwmGetWindowAttribute(nint hwnd, int attribute, out int value, int size);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern uint SendInput(uint count, INPUT[] inputs, int size);

	[DllImport("user32.dll")]
	private static extern uint MapVirtualKey(uint code, uint mapType);
}
