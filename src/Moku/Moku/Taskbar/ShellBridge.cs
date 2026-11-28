using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ManagedShell.AppBar;
using ManagedShell.Interop;
using ManagedShell.WindowsTasks;
using ManagedShell.WindowsTray;
using Moku.Configuration;
using Moku.Core.Taskbar;
using Moku.Services;
using SkiaSharp;

namespace Moku.Taskbar;

internal sealed class ShellBridge : IDisposable
{
	private static readonly object SharedGate = new object();

	private static Dispatcher? _shared;

	private static Tasks? _tasks;

	private readonly Dispatcher _dispatcher;

	private readonly int _iconPixels;

	private NotificationArea? _tray;

	private AppBarManager? _appBars;

	private bool _disposed;

	private volatile ShellState _state = ShellState.Empty;

	private volatile IReadOnlyList<PinnedApp> _pins = Array.Empty<PinnedApp>();

	private volatile bool _pinsKnown;

	private static readonly object AnnounceGate = new object();

	private static double? _announcedAt;

	private static bool _announceRead;

	private TrayService? _trayService;

	private DispatcherTimer? _trayLater;

	private SKRectI? _barRect;

	private bool _parked;

	private static readonly Dictionary<string, string> UnclickablePages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["SecurityHealthSystray.exe"] = "windowsdefender:" };

	private bool _disposeAsked;

	private static readonly TimeSpan CloseWait = TimeSpan.FromSeconds(3L);

	private static readonly HashSet<Guid> QuickSettingsIcons = new HashSet<Guid>
	{
		new Guid("7820ae74-23e3-4229-82c1-e41cb67d5b9c"),
		new Guid("7820ae73-23e3-4229-82c1-e41cb67d5b9c"),
		new Guid("7820ae75-23e3-4229-82c1-e41cb67d5b9c")
	};

	private const double PollSeconds = 0.25;

	private readonly Dictionary<string, SKImage?> _appIcons = new Dictionary<string, SKImage>();

	private readonly IconQueue _toLoad = new IconQueue();

	private readonly IconQueue _toCheck = new IconQueue();

	private readonly HashSet<string> _checked = new HashSet<string>();

	private int _iconsVersion;

	private int _publishedIconsVersion = -1;

	private readonly long _madeAt = Stopwatch.GetTimestamp();

	private int _fromCache;

	private int _fromWindows;

	private bool _iconsReported;

	private bool _loadPosted;

	private readonly ConditionalWeakTable<ImageSource, SKImage> _trayIcons = new ConditionalWeakTable<ImageSource, SKImage>();

	private DispatcherTimer? _poll;

	private IReadOnlyList<PinnedApp>? _published;

	private HashSet<string> _promoted = TrayPromotion.Read();

	private DateTime _promotedReadAt = DateTime.UtcNow;

	private const double IconBudgetMs = 12.0;

	private const string FileExplorerAppId = "Microsoft.Windows.Explorer";

	private static readonly string ExplorerPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");

	private readonly Dictionary<(uint Pid, long Creation), string?> _packaged = new Dictionary<(uint, long), string?>();

	private const int MaxRetiredIcons = 30;

	private const long RetiredGraceMs = 200L;

	private readonly record struct RetiredIcon(SKImage Image, long StateGeneration);

	private readonly Queue<RetiredIcon> _retiredIcons = new Queue<RetiredIcon>();

	private long _stateGeneration;

	private long _statePublishedAtMs;

	private const uint ProcessQueryLimitedInformation = 4096u;

	public ShellState State => _state;

	public int IconPixels => _iconPixels;

	private static string AnnounceFile => Path.Combine(AppPaths.DataDirectory, "tray-announced");

	private static double NowSeconds => (double)DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;

	public static double SecondsToAnnounce
	{
		get
		{
			lock (AnnounceGate)
			{
				if (!_announceRead)
				{
					_announceRead = true;
					try
					{
						if (File.Exists(AnnounceFile) && double.TryParse(File.ReadAllText(AnnounceFile), NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
						{
							_announcedAt = result;
						}
					}
					catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
					{
						Log.Write("Taskbar: " + ex.Message);
					}
				}
				return TrayAnnouncements.SecondsToWait(NowSeconds, _announcedAt);
			}
		}
	}

	public event Action? Changed;

	public ShellBridge(int iconPixels)
	{
		_iconPixels = iconPixels;
		_dispatcher = SharedDispatcher();
		_dispatcher.BeginInvoke(new Action(Start));
	}

	private static Dispatcher SharedDispatcher()
	{
		lock (SharedGate)
		{
			if (_shared != null)
			{
				return _shared;
			}
			ManualResetEventSlim ready = new ManualResetEventSlim();
			Thread thread = new Thread((ThreadStart)delegate
			{
				_shared = Dispatcher.CurrentDispatcher;
				_shared.UnhandledException += delegate(object _, DispatcherUnhandledExceptionEventArgs e)
				{
					Log.Write("Shell thread: " + e.Exception);
					e.Handled = true;
				};
				ready.Set();
				Dispatcher.Run();
			});
			thread.IsBackground = true;
			thread.Name = "Moku shell";
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			ready.Wait();
			return _shared;
		}
	}

	private void Start()
	{
		if (_disposed)
		{
			return;
		}
		Refresh();
		try
		{
			_dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(StartWindowList));
		}
		catch (InvalidOperationException)
		{
		}
	}

	private void StartWindowList()
	{
		if (_disposed)
		{
			return;
		}
		try
		{
			if (_tasks == null)
			{
				_tasks = MakeWindowList();
			}
			_tasks.GroupedWindows.CollectionChanged += OnListChanged;
			StartPolling();
			Refresh();
		}
		catch (Exception ex)
		{
			Log.Write("Taskbar: ManagedShell would not start: " + ex);
			return;
		}
		StartTrayWhenAllowed();
	}

	private static void Announced()
	{
		double nowSeconds = NowSeconds;
		lock (AnnounceGate)
		{
			_announcedAt = nowSeconds;
			_announceRead = true;
		}
		try
		{
			File.WriteAllText(AnnounceFile, nowSeconds.ToString("R", CultureInfo.InvariantCulture));
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			Log.Write("Taskbar: " + ex.Message);
		}
	}

	private void StartTrayWhenAllowed()
	{
		if (_disposed || _tray != null || _trayLater != null)
		{
			return;
		}
		double secondsToAnnounce = SecondsToAnnounce;
		if (secondsToAnnounce <= 0.0)
		{
			StartTray();
			return;
		}
		Log.Write($"Taskbar: the tray starts in {secondsToAnnounce:0} s, so that apps such as Lively Wallpaper do not take it for Explorer crashing");
		_trayLater = new DispatcherTimer(DispatcherPriority.Background)
		{
			Interval = TimeSpan.FromSeconds(secondsToAnnounce)
		};
		_trayLater.Tick += delegate
		{
			_trayLater?.Stop();
			_trayLater = null;
			if (!_disposed && !_parked)
			{
				StartTray();
			}
		};
		_trayLater.Start();
	}

	private void StartTray()
	{
		try
		{
			_trayService = new TrayService();
			_tray = new NotificationArea(Array.Empty<string>(), _trayService, new ExplorerTrayService())
			{
				TrayIcons = new ObservableCollection<NotifyIcon>()
			};
			_appBars = new AppBarManager(new ExplorerHelper(_tray));
			_tray.Initialize();
			Announced();
			if (_tray.IsFailed)
			{
				Log.Write("Taskbar: the notification area could not start; tray icons will not show");
			}
			_tray.TrayIcons.CollectionChanged += OnListChanged;
			SKRectI? barRect = _barRect;
			if (barRect.HasValue)
			{
				SKRectI valueOrDefault = barRect.GetValueOrDefault();
				PlaceTray(valueOrDefault);
			}
			Refresh();
		}
		catch (Exception ex)
		{
			Log.Write("Taskbar: the notification area would not start: " + ex);
		}
	}

	public void Park()
	{
		Post(delegate
		{
			_parked = true;
			_poll?.Stop();
			TrayStep("Suspend");
			if (_tray != null)
			{
				Log.Write($"Taskbar: tray paused; {TrayAnnouncer.To(IconOwners())} apps told to show their icons in Windows' tray");
			}
		});
	}

	public void Unpark()
	{
		Post(delegate
		{
			if (!_disposed)
			{
				_parked = false;
				_poll?.Start();
				if (_tray == null)
				{
					StartTrayWhenAllowed();
				}
				else
				{
					TrayStep("Resume");
					Log.Write($"Taskbar: tray back; {TrayAnnouncer.ToAllButWallpapers()} windows told");
				}
				Refresh();
			}
		});
	}

	private IEnumerable<nint> IconOwners()
	{
		return _tray?.TrayIcons.Select((NotifyIcon icon) => icon.HWnd).ToArray() ?? Array.Empty<nint>();
	}

	private void TrayStep(string name)
	{
		if (_trayService == null)
		{
			return;
		}
		try
		{
			typeof(TrayService).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(_trayService, null);
		}
		catch (Exception ex)
		{
			Log.Write("Taskbar: tray " + name + ": " + ex.Message);
		}
	}

	private static Tasks MakeWindowList()
	{
		Tasks tasks = new Tasks(new TasksService());
		tasks.Initialize();
		return tasks;
	}

	private void OnListChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		Refresh();
	}

	public void SetPinsOnce(IReadOnlyList<PinnedApp> pins)
	{
		if (pins != _pins)
		{
			_pins = pins;
			_pinsKnown = true;
			Post(Refresh);
		}
	}

	public void Close(nint handle)
	{
		Post(delegate
		{
			Find(handle)?.Close();
		});
	}

	public static void Launch(string path)
	{
		try
		{
			Process.Start(path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) ? new ProcessStartInfo("explorer.exe", path) : new ProcessStartInfo(path)
			{
				UseShellExecute = true
			})?.Dispose();
		}
		catch (Exception ex) when (((ex is Win32Exception || ex is InvalidOperationException || ex is FileNotFoundException) ? 1 : 0) != 0)
		{
			Log.Write("Taskbar: could not start " + Path.GetFileName(path) + ": " + ex.Message);
		}
	}

	public void TrayClick(string id, MouseButton button, bool down, SKRectI slot)
	{
		Post(delegate
		{
			NotifyIcon notifyIcon = FindTray(id);
			if (notifyIcon != null)
			{
				if (notifyIcon.CallbackMessage == 0)
				{
					if (!down)
					{
						OpenUnclickable(notifyIcon);
					}
				}
				else
				{
					Place(notifyIcon, slot);
					uint mouse = Pack(slot.MidX, slot.MidY);
					if (down)
					{
						notifyIcon.IconMouseDown(button, mouse, (int)GetDoubleClickTime());
					}
					else
					{
						notifyIcon.IconMouseUp(button, mouse, (int)GetDoubleClickTime());
					}
				}
			}
		});
	}

	public void SetBarRect(SKRectI bar)
	{
		Post(delegate
		{
			_barRect = bar;
			PlaceTray(bar);
		});
	}

	private void PlaceTray(SKRectI bar)
	{
		_tray?.SetTrayHostSizeData(new TrayHostSizeData
		{
			edge = NativeMethods.ABEdge.ABE_BOTTOM,
			rc = new NativeMethods.Rect
			{
				Left = bar.Left,
				Top = bar.Top,
				Right = bar.Right,
				Bottom = bar.Bottom
			}
		});
	}

	private static void OpenUnclickable(NotifyIcon icon)
	{
		if (UnclickablePages.TryGetValue(Path.GetFileName(icon.Path ?? ""), out string value))
		{
			Launch(value);
		}
		else
		{
			Log.Write("Taskbar: the tray icon \"" + icon.Title + "\" cannot be clicked from Moku's taskbar");
		}
	}

	private static void Place(NotifyIcon icon, SKRectI slot)
	{
		icon.Placement = new NativeMethods.Rect
		{
			Left = slot.Left,
			Top = slot.Top,
			Right = slot.Right,
			Bottom = slot.Bottom
		};
	}

	private static uint Pack(int x, int y)
	{
		return (uint)(((y & 0xFFFF) << 16) | (x & 0xFFFF));
	}

	private ApplicationWindow? Find(nint handle)
	{
		if (!_disposed)
		{
			return _tasks?.GroupedWindows.Cast<ApplicationWindow>().FirstOrDefault((ApplicationWindow w) => w.Handle == handle);
		}
		return null;
	}

	private NotifyIcon? FindTray(string id)
	{
		return _tray?.TrayIcons.FirstOrDefault((NotifyIcon i) => i.Identifier == id);
	}

	private void Post(Action action)
	{
		try
		{
			_dispatcher.BeginInvoke(action);
		}
		catch (InvalidOperationException)
		{
		}
	}

	public void Dispose()
	{
		if (_disposeAsked)
		{
			return;
		}
		_disposeAsked = true;
		try
		{
			if (_dispatcher.InvokeAsync(Stop).Wait(CloseWait) != DispatcherOperationStatus.Completed)
			{
				Log.Write("Taskbar: the shell thread did not let the tray go in time");
			}
		}
		catch (Exception ex)
		{
			Log.Write("Taskbar: letting the tray go: " + ex.Message);
		}
	}

	private void Stop()
	{
		_disposed = true;
		_poll?.Stop();
		_trayLater?.Stop();
		_trayLater = null;
		if (_tasks != null)
		{
			_tasks.GroupedWindows.CollectionChanged -= OnListChanged;
		}
		if (_tray != null)
		{
			_tray.TrayIcons.CollectionChanged -= OnListChanged;
		}
		_appBars?.Dispose();
		if (_tray != null)
		{
			LetTrayGo();
		}
		_appBars = null;
		_tray = null;
		_trayService = null;
		foreach (SKImage? value in _appIcons.Values)
		{
			value?.Dispose();
		}
		_appIcons.Clear();
		while (_retiredIcons.Count > 0)
		{
			_retiredIcons.Dequeue().Image.Dispose();
		}
	}

	private void LetTrayGo()
	{
		TrayStep("Suspend");
		int value = TrayAnnouncer.To(IconOwners());
		try
		{
			FieldInfo field = typeof(NotificationArea).GetField("shellServiceObject", BindingFlags.Instance | BindingFlags.NonPublic);
			MethodInfo method = typeof(TrayService).GetMethod("DestroyWindows", BindingFlags.Instance | BindingFlags.NonPublic);
			if ((object)field != null && (object)method != null && _trayService != null)
			{
				(field.GetValue(_tray) as IDisposable)?.Dispose();
				method.Invoke(_trayService, null);
				Log.Write($"Taskbar: tray let go; {value} apps told to show their icons in Windows' tray");
				return;
			}
		}
		catch (Exception ex)
		{
			Log.Write("Taskbar: letting the tray go quietly: " + ex.Message);
		}
		_tray.Dispose();
		Announced();
	}

	[DllImport("user32.dll")]
	private static extern uint GetDoubleClickTime();

	private void StartPolling()
	{
		_poll = new DispatcherTimer(DispatcherPriority.Background)
		{
			Interval = TimeSpan.FromSeconds(0.25)
		};
		_poll.Tick += delegate
		{
			Refresh();
		};
		_poll.Start();
	}

	private void Refresh()
	{
		if (_disposed)
		{
			return;
		}
		DrainRetiredIcons();
		if (DateTime.UtcNow - _promotedReadAt > TimeSpan.FromSeconds(5L))
		{
			_promoted = TrayPromotion.Read();
			_promotedReadAt = DateTime.UtcNow;
		}
		List<TaskWindow> list = ((_tasks == null) ? new List<TaskWindow>() : Windows());
		List<TrayIconState> list2 = ((_tray == null) ? new List<TrayIconState>() : Tray());
		AskForIcons();
		ShellState state = _state;
		if (!state.Windows.SequenceEqual(list) || !state.Tray.SequenceEqual(list2) || _publishedIconsVersion != _iconsVersion || _published != _pins || state.AllIconsLoading != !_pinsKnown || state.IconsLoading.Count != _toLoad.Count)
		{
			_published = _pins;
			_publishedIconsVersion = _iconsVersion;
			Dictionary<string, SKImage> appIcons = LoadedIcons();
			object running = ((_tasks == null) ? ((object)new Dictionary<string, RunningApp>()) : ((object)Running()));
			IReadOnlySet<string> iconsLoading;
			if (_toLoad.Count != 0)
			{
				IReadOnlySet<string> readOnlySet = _toLoad.Keys.ToHashSet();
				iconsLoading = readOnlySet;
			}
			else
			{
				iconsLoading = ShellState.NoneLoading;
			}
			_state = new ShellState(list, list2, appIcons, (IReadOnlyDictionary<string, RunningApp>)running, iconsLoading, !_pinsKnown);
			_stateGeneration++;
			_statePublishedAtMs = Environment.TickCount64;
			this.Changed?.Invoke();
		}
		if (_toLoad.Count > 0)
		{
			LoadIconsSoon();
			return;
		}
		ReportIcons();
		if (_toCheck.Count > 0 && !_parked)
		{
			CheckIcons();
		}
	}

	private void DrainRetiredIcons()
	{
		long now = Environment.TickCount64;
		while (_retiredIcons.Count > 0)
		{
			RetiredIcon head = _retiredIcons.Peek();
			if (head.StateGeneration >= _stateGeneration || now - _statePublishedAtMs < RetiredGraceMs)
			{
				break;
			}
			_retiredIcons.Dequeue().Image.Dispose();
		}
	}

	private void ReportIcons()
	{
		if (!_iconsReported && _tasks != null && _pinsKnown)
		{
			_iconsReported = true;
			Log.Write($"Taskbar: every icon in {Stopwatch.GetElapsedTime(_madeAt).TotalMilliseconds:0} ms after the bar was made ({_fromCache} from the disk cache, {_fromWindows} asked of Windows)");
		}
	}

	private Dictionary<string, RunningApp> Running()
	{
		Dictionary<string, RunningApp> dictionary = new Dictionary<string, RunningApp>();
		foreach (ApplicationWindow groupedWindow in _tasks.GroupedWindows)
		{
			string key = KeyOf(groupedWindow);
			if (!dictionary.ContainsKey(key))
			{
				string text = IconSource(groupedWindow);
				if (text != null && text.Length > 0)
				{
					dictionary[key] = new RunningApp(text, NameOf(groupedWindow));
				}
			}
		}
		return dictionary;
	}

	private List<TaskWindow> Windows()
	{
		List<TaskWindow> list = new List<TaskWindow>();
		foreach (ApplicationWindow groupedWindow in _tasks.GroupedWindows)
		{
			list.Add(new TaskWindow(groupedWindow.Handle, KeyOf(groupedWindow), groupedWindow.Title ?? "", groupedWindow.State == ApplicationWindow.WindowState.Active, groupedWindow.IsMinimized, groupedWindow.State == ApplicationWindow.WindowState.Flashing, TaskProgress.From((int)groupedWindow.ProgressState, groupedWindow.ProgressValue)));
		}
		return list;
	}

	private List<TrayIconState> Tray()
	{
		List<TrayIconState> list = new List<TrayIconState>();
		foreach (NotifyIcon trayIcon in _tray.TrayIcons)
		{
			if (!trayIcon.IsHidden && !QuickSettingsIcons.Contains(trayIcon.GUID))
			{
				string key = Path.GetFileName(trayIcon.Path ?? "").ToLowerInvariant();
				bool shown = _promoted.Contains(key);
				list.Add(new TrayIconState(trayIcon.Identifier, trayIcon.Title ?? "", TrayImage(trayIcon.Icon), shown)
				{
					Key = key
				});
			}
		}
		return list;
	}

	private void AskForIcons()
	{
		foreach (PinnedApp pin in _pins)
		{
			Want(pin.AppKey, pin.LaunchPath);
		}
		if (_tasks == null)
		{
			return;
		}
		foreach (ApplicationWindow groupedWindow in _tasks.GroupedWindows)
		{
			string key = TaskbarApps.KeyFor(KeyOf(groupedWindow), null);
			if (!_appIcons.ContainsKey(key) && !_toLoad.Contains(key))
			{
				Want(key, IconSource(groupedWindow));
			}
		}
	}

	private void Want(string key, string? source)
	{
		key = TaskbarApps.KeyFor(key, null);
		if (_appIcons.ContainsKey(key) || _toLoad.Contains(key))
		{
			return;
		}
		if (string.IsNullOrEmpty(source))
		{
			Loaded(key, null);
			return;
		}
		SKImage sKImage = IconCache.Read(source, _iconPixels);
		if (sKImage != null)
		{
			_fromCache++;
			Loaded(key, sKImage);
			if (!_checked.Contains(source))
			{
				_toCheck.Add(key, source);
			}
		}
		else
		{
			_toLoad.Add(key, source);
		}
	}

	private void Loaded(string key, SKImage? image)
	{
		if (_appIcons.TryGetValue(key, out SKImage? old) && old != null && !object.ReferenceEquals(old, image))
		{
			_retiredIcons.Enqueue(new RetiredIcon(old, _stateGeneration));
			while (_retiredIcons.Count > MaxRetiredIcons)
			{
				_retiredIcons.Dequeue().Image.Dispose();
			}
		}
		_appIcons[key] = image;
		_iconsVersion++;
	}

	private Dictionary<string, SKImage> LoadedIcons()
	{
		Dictionary<string, SKImage> dictionary = new Dictionary<string, SKImage>();
		foreach (var (key, sKImage2) in _appIcons)
		{
			if (sKImage2 != null)
			{
				dictionary[key] = sKImage2;
			}
		}
		return dictionary;
	}

	private void LoadIconsSoon()
	{
		if (_loadPosted)
		{
			return;
		}
		_loadPosted = true;
		try
		{
			_dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(LoadIcons));
		}
		catch (InvalidOperationException)
		{
			_loadPosted = false;
		}
	}

	private void LoadIcons()
	{
		_loadPosted = false;
		if (_disposed)
		{
			return;
		}
		long started = Stopwatch.GetTimestamp();
		_toLoad.Drain(delegate(string key, string source)
		{
			SKImage sKImage = ShellThumbnail.LoadIcon(source, _iconPixels);
			_fromWindows++;
			_checked.Add(source);
			if (sKImage != null)
			{
				IconCache.Write(source, _iconPixels, sKImage);
			}
			Loaded(key, sKImage);
		}, () => Stopwatch.GetElapsedTime(started).TotalMilliseconds, 12.0);
		Refresh();
	}

	private void CheckIcons()
	{
		long started = Stopwatch.GetTimestamp();
		IconCache.Prune();
		_toCheck.Drain(delegate(string key, string source)
		{
			_checked.Add(source);
			SKImage? sKImage = ShellThumbnail.LoadIcon(source, _iconPixels);
			if (sKImage != null)
			{
				if (IconCache.Write(source, _iconPixels, sKImage))
				{
					Loaded(key, sKImage);
				}
				else
				{
					sKImage.Dispose();
				}
			}
		}, () => Stopwatch.GetElapsedTime(started).TotalMilliseconds, 12.0);
	}

	private string KeyOf(ApplicationWindow w)
	{
		return TaskbarApps.KeyFor(AppIdOf(w), w.WinFileName);
	}

	private string? AppIdOf(ApplicationWindow w)
	{
		if (string.IsNullOrWhiteSpace(w.AppUserModelID))
		{
			if (!IsFileExplorer(w.WinFileName))
			{
				return PackagedAppId(w.ProcId);
			}
			return "Microsoft.Windows.Explorer";
		}
		return w.AppUserModelID;
	}

	private static bool IsFileExplorer(string? program)
	{
		return string.Equals(program, ExplorerPath, StringComparison.OrdinalIgnoreCase);
	}

	private string? IconSource(ApplicationWindow w)
	{
		return TaskbarApps.IconSource(PackagedAppId(w.ProcId), w.AppUserModelID, w.WinFileName);
	}

	private static string NameOf(ApplicationWindow w)
	{
		if (TaskbarApps.IsFrameHost(w.WinFileName) && !string.IsNullOrWhiteSpace(w.Title))
		{
			return w.Title;
		}
		if (string.IsNullOrWhiteSpace(w.WinFileDescription))
		{
			return Path.GetFileNameWithoutExtension(w.WinFileName ?? "");
		}
		return w.WinFileDescription;
	}

	private string? PackagedAppId(uint? processId)
	{
		if (processId.HasValue)
		{
			uint valueOrDefault = processId.GetValueOrDefault();
			nint num = OpenProcess(4096u, inherit: false, valueOrDefault);
			if (num == 0)
			{
				return null;
			}
			try
			{
				long creation = 0L;
				GetProcessTimes(num, out creation, out _, out _, out _);
				var key = (valueOrDefault, creation);
				if (_packaged.TryGetValue(key, out string? value))
				{
					return value;
				}
				if (_packaged.Count > 512)
				{
					_packaged.Clear();
				}
				uint length = 256u;
				char[] array = new char[length];
				string? text = ((GetApplicationUserModelId(num, ref length, array) == 0) ? new string(array, 0, (int)(length - 1)) : null);
				_packaged[key] = text;
				return text;
			}
			finally
			{
				CloseHandle(num);
			}
		}
		return null;
	}

	private SKImage? TrayImage(ImageSource? source)
	{
		if (!(source is BitmapSource source2))
		{
			return null;
		}
		if (_trayIcons.TryGetValue(source, out SKImage value))
		{
			return value;
		}
		FormatConvertedBitmap formatConvertedBitmap = new FormatConvertedBitmap(source2, PixelFormats.Pbgra32, null, 0.0);
		int pixelWidth = formatConvertedBitmap.PixelWidth;
		int pixelHeight = formatConvertedBitmap.PixelHeight;
		int num = pixelWidth;
		if (num <= 0 || pixelHeight <= 0)
		{
			return null;
		}
		byte[] array = new byte[num * pixelHeight * 4];
		formatConvertedBitmap.CopyPixels(array, num * 4, 0);
		GCHandle gCHandle = GCHandle.Alloc(array, GCHandleType.Pinned);
		try
		{
			SKImage sKImage = SKImage.FromPixelCopy(new SKImageInfo(num, pixelHeight, SKColorType.Bgra8888, SKAlphaType.Premul), gCHandle.AddrOfPinnedObject(), num * 4);
			if (sKImage != null)
			{
				_trayIcons.AddOrUpdate(source, sKImage);
			}
			return sKImage;
		}
		finally
		{
			gCHandle.Free();
		}
	}

	[DllImport("kernel32.dll")]
	private static extern nint OpenProcess(uint access, bool inherit, uint processId);

	[DllImport("kernel32.dll")]
	private static extern bool CloseHandle(nint handle);

	[DllImport("kernel32.dll")]
	private static extern bool GetProcessTimes(nint hProcess, out long lpCreationTime, out long lpExitTime, out long lpKernelTime, out long lpUserTime);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetApplicationUserModelId(nint process, ref uint length, [Out] char[] id);
}
