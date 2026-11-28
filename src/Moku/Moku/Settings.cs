using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using Moku.Configuration;
using Moku.Core.Agents;
using Moku.Core.Diagnostics;
using Moku.Core.Integrations;
using Moku.Core.Media;
using Moku.Core.Widgets;

namespace Moku;

public sealed record Settings
{
	private static string FilePath => AppPaths.SettingsFile;

	public bool SlimWhenCovered { get; set; } = true;

	public bool HideInFullscreen { get; set; }

	public bool HideFromCaptures { get; set; }

	public bool ReplaceVolumeFlyout { get; set; } = true;

	public bool ShowVolumeHud { get; set; } = true;

	public bool ShowBrightnessHud { get; set; } = true;

	public bool ShowBatteryHud { get; set; } = true;

	public bool ShowBluetoothHud { get; set; } = true;

	public bool ShowLockKeysHud { get; set; } = true;

	public bool MirrorNotifications { get; set; } = true;

	/// <summary>The shortest time a notice stays; longer text stays longer (NoticeDuration.ForText).</summary>
	public int NotificationSeconds { get; set; } = NoticeDuration.DefaultSeconds;

	/// <summary>NoticeDuration.Rule once an older file's untouched 5 s has moved to the new default (NoticeDuration.Migrate).</summary>
	public int NotificationTimeRule { get; set; }

	public bool HasSeenWelcome { get; set; }

	public bool HasSeenTour { get; set; }

	/// <summary>Tips the island has already shown once (see App.Tips.cs).</summary>
	public IReadOnlyList<string>? SeenTips { get; set; }

	public string MuteKeyAnnounced { get; set; } = "";

	public bool HasSeenExclusiveHint { get; set; }

	public string Surface { get; set; } = "black";

	public string Accent { get; set; } = "white";

	public int GlassBlur { get; set; } = 50;

	public IslandPosition Position { get; set; }

	public IslandShape Shape { get; set; }

	public int CornerRoundness { get; set; } = 100;

	public int Size { get; set; } = 100;

	public int OpenSize { get; set; } = 100;

	public string Motion { get; set; } = "balanced";

	public string Visualizer { get; set; } = "pixels";

	public string MusicBackground { get; set; } = "album";

	public string ProgressBar { get; set; } = "wave";

	public string AnimationSpeed { get; set; } = "normal";

	public bool NetworkInBits { get; set; }

	public bool? StatsFahrenheit { get; set; }

	public bool AgentsEnabled { get; set; }

	/// <summary>The Moku voice assistant (off by default); see Services/Assistant/AssistantSettings.cs.</summary>
	public Moku.Services.Assistant.AssistantSettings? Assistant { get; set; } = new Moku.Services.Assistant.AssistantSettings();

	/// <summary>Auto mode for games: steps Moku down when a game or a busy app needs the PC; see ResourceSaverSettings.cs.</summary>
	public ResourceSaverSettings? ResourceSaver { get; set; } = new ResourceSaverSettings();

	public bool AgentsNotifyDone { get; set; } = true;

	public IReadOnlyList<string> CustomAgents { get; set; } = Array.Empty<string>();

	public float OpenScale => (float)Math.Clamp(OpenSize, 80, 130) / 100f;

	public double WindowTextSize { get; set; }

	public bool? HigherContrast { get; set; }

	public bool? ReduceMotion { get; set; }

	public bool LongerNotices { get; set; }

	public int EdgeMargin { get; set; } = 24;

	public int TopGap { get; set; } = 6;

	public float TopGapDip => Math.Clamp(TopGap, 0, 60);

	public int SidePosition { get; set; } = 50;

	public int SidePositionPercent => Math.Clamp(SidePosition, 0, 100);

	public bool AllMonitors { get; set; }

	public bool HideTaskbar { get; set; }

	public bool AutoHideTaskbarOnSide { get; set; }

	public bool CustomTaskbar { get; set; }

	public IReadOnlyList<TaskbarPin>? TaskbarPins { get; set; }

	public bool TaskbarAllTrayIcons { get; set; }

	public string TaskbarStyle { get; set; } = "grouped";

	public IReadOnlyList<string>? TaskbarWindowsPins { get; set; }

	// The tray icons (by program file name) kept on Moku's taskbar since the user first dragged one across the "•••";
	// null follows Windows' own choice.
	public IReadOnlyList<string>? TaskbarTrayShown { get; set; }

	// The bar's sides curve out into the screen's edge, as the island's notch does; off, they go straight down to it.
	public bool TaskbarFlare { get; set; }

	// Where Moku's taskbar keeps the tray, the quick settings and the clock: "bar" (on the bottom bar) or "top" (a small
	// capsule at the top-right corner of the main screen, level with the island, as macOS keeps its menu extras; the
	// bar then holds only the apps). See Moku.Core.Taskbar.TrayPlacements.
	public string TrayPlacement { get; set; } = "bar";

	public string Monitor { get; set; } = "";

	public int HoverDelayMs { get; set; } = 150;

	public bool HiddenUntilHover { get; set; }

	public bool ReverseIslandScroll { get; set; }

	public bool ShowLyrics { get; set; }

	public bool TitleInPill { get; set; }

	public string IdleShows { get; set; } = "empty";

	public string IdlePet { get; set; } = "cat";

	public string MediaSourceMode { get; set; } = "all";

	public IReadOnlyList<string> MediaSourceApps { get; set; } = Array.Empty<string>();

	public string OpenOn { get; set; } = "last";

	public string LastPanel { get; set; } = "Media";

	public bool ShelfEnabled { get; set; } = true;

	public bool CapturesToShelf { get; set; } = true;

	public bool ClipboardEnabled { get; set; } = true;

	public int ClipboardHistorySize { get; set; } = 12;

	public int ClipboardKeepHours { get; set; } = 10;

	public bool ClipboardList { get; set; }

	public IReadOnlyList<Snippet> Snippets { get; set; } = Array.Empty<Snippet>();

	public string CalendarIcsUrl { get; set; } = "";

	public string WeatherLocation { get; set; } = "";

	public double? WeatherLatitude { get; set; }

	public double? WeatherLongitude { get; set; }

	public bool WeatherFahrenheit { get; set; }

	public string WeatherLook { get; set; } = "minimal";

	public string TimeFormat { get; set; } = "system";

	public bool ShowDateWidget { get; set; } = true;

	public bool ShowTimerWidget { get; set; } = true;

	public bool ShowWeatherWidget { get; set; } = true;

	public bool ShowStatsWidget { get; set; } = true;

	public IReadOnlyList<string>? ChosenWidgets { get; set; }

	public bool MicSwitchMuted { get; set; }

	public IReadOnlyList<string> MicSwitchIds { get; set; } = Array.Empty<string>();

	public string WorldClockCity { get; set; } = "";

	public string WorldClockCity2 { get; set; } = "";

	public string WorldClockCity3 { get; set; } = "";

	public string NoteText { get; set; } = "";

	public string CountdownTitle { get; set; } = "";

	public string CountdownDate { get; set; } = "";

	public string CalcLine { get; set; } = "";

	public string CalcAnswer { get; set; } = "";

	public string CurrencyWatch { get; set; } = "USD: EUR, INR";

	public string SitesWatch { get; set; } = "";

	public string PingHost { get; set; } = "1.1.1.1";

	public int DayClockSize { get; set; } = 100;

	public string DayClockColor { get; set; } = "white";

	public IReadOnlyList<TodoItem> Todos { get; set; } = Array.Empty<TodoItem>();

	public string PhotosFolder { get; set; } = "";

	public IReadOnlyList<DesktopWidget> DesktopWidgets { get; set; } = Array.Empty<DesktopWidget>();

	public int FocusMinutes { get; set; } = 25;

	public int BreakMinutes { get; set; } = 5;

	public IReadOnlyList<AppRule> AppRules { get; set; } = Array.Empty<AppRule>();

	public IReadOnlyList<HotkeyBinding> Hotkeys { get; set; } = new global::_003C_003Ez__ReadOnlyArray<HotkeyBinding>(new HotkeyBinding[11]
	{
		new HotkeyBinding("toggle-card", "Ctrl+Alt+N"),
		new HotkeyBinding("play-pause", "Ctrl+Alt+P"),
		new HotkeyBinding("timer", "Ctrl+Alt+T"),
		new HotkeyBinding("hide", "Ctrl+Alt+H"),
		new HotkeyBinding("mic-mute", "Ctrl+Alt+M"),
		new HotkeyBinding("obs-record", "Ctrl+Alt+R"),
		new HotkeyBinding("output", "Ctrl+Alt+O"),
		new HotkeyBinding("color-pick", "Ctrl+Alt+C"),
		new HotkeyBinding("screenshot", "Ctrl+Alt+S"),
		new HotkeyBinding("screen-record", "Ctrl+Alt+Shift+R"),
		new HotkeyBinding("chat-drawer", "Ctrl+Alt+Shift+C")
	});

	public bool GamerOverlay { get; set; }

	public bool GameStripEverywhere { get; set; }

	public bool GameStripFullscreen { get; set; }

	public bool OverlayFps { get; set; } = true;

	public bool OverlayCpu { get; set; } = true;

	public bool OverlayGpu { get; set; } = true;

	public bool OverlayRam { get; set; } = true;

	public bool OverlayNetwork { get; set; } = true;

	public bool OverlayUpload { get; set; } = true;

	public bool OverlayClock { get; set; } = true;

	public bool OverlayBars { get; set; }

	public string GameStripBackground { get; set; } = "black";

	[JsonIgnore]
	public OverlayItem OverlayItems => OverlayLayout.Compose(OverlayFps, OverlayCpu, OverlayGpu, OverlayRam, OverlayNetwork, OverlayClock, OverlayUpload);

	public bool ShowCallActivity { get; set; } = true;

	public bool MeetingCountdown { get; set; } = true;

	public bool ObsEnabled { get; set; }

	public int ObsPort { get; set; } = 4455;

	public bool ObsAuto { get; set; } = true;

	public string ObsPasswordProtected { get; set; } = "";

	[JsonIgnore]
	public string ObsPassword
	{
		get
		{
			return Secret.Unprotect(ObsPasswordProtected);
		}
		set
		{
			ObsPasswordProtected = Secret.Protect(value);
		}
	}

	public bool NotifyEndpoint { get; set; }

	public int NotifyPort { get; set; } = 47823;

	public bool PhoneShare { get; set; } = true;

	public bool PhoneShareCopiedText { get; set; } = true;

	public bool ControlsPanel { get; set; } = true;

	public string Language { get; set; } = "auto";

	public bool WebPanel { get; set; }

	public IReadOnlyList<WebPin> WebPins { get; set; } = Array.Empty<WebPin>();

	public IReadOnlyList<BrowserExtension> WebExtensions { get; set; } = Array.Empty<BrowserExtension>();

	public string ReminderSound { get; set; } = "repeat";

	// Which sound a reminder plays (ReminderSound says how often): a key from Services.Alarm.Tones().
	public string ReminderTone { get; set; } = "chime";

	// The sound at the end of a focus or break: a tone key, or "none".
	public string TimerTone { get; set; } = "cascade";

	public IReadOnlyList<Reminder> Reminders { get; set; } = Array.Empty<Reminder>();

	public bool NotificationsPanel { get; set; } = true;

	public bool LauncherPanel { get; set; } = true;

	public bool DeckPanel { get; set; }

	public IReadOnlyList<string>? DeckApps { get; set; }

	public bool RecordMicrophone { get; set; } = true;

	public bool RecordPcSound { get; set; } = true;

	public IReadOnlyList<string> LaunchApps { get; set; } = new global::_003C_003Ez__ReadOnlyArray<string>(new string[6] { "", "", "", "", "", "" });

	public string ExportFolders { get; set; } = "";

	public bool ColorWorkWarning { get; set; } = true;

	public bool MediaInfoOnDrop { get; set; } = true;

	public string TickerSymbols { get; set; } = "";

	public bool ShowBatteryEstimate { get; set; } = true;

	public bool ShowMicHud { get; set; } = true;

	public bool ShowDownloadActivity { get; set; } = true;

	public bool ShowPrivacyIndicator { get; set; } = true;

	public IReadOnlyList<string> PrivacyIgnoredApps { get; set; } = Array.Empty<string>();

	public bool CameraEnabled { get; set; } = true;

	public string ChatTwitch { get; set; } = "";

	public string ChatYouTube { get; set; } = "";

	public bool ChatPopups { get; set; }

	public bool ChatOverlay { get; set; } = true;

	public string ChatBackground { get; set; } = "#0B0B0C";

	public int ChatOpacity { get; set; } = 92;

	public string ChatTextColor { get; set; } = "#F5F5F7";

	public int ChatTextSize { get; set; } = 14;

	public string ChatBounds { get; set; } = "";

	public RatingMemory Rating { get; set; } = new RatingMemory();

	private static string BackupPath => FilePath + ".bak";

	public const int MinSize = 70;

	public const int MaxSize = 150;

	public const int MinOpenSize = 80;

	public const int MaxOpenSize = 130;

	public const int DefaultTopGap = 6;

	public const int MinTopGap = 0;

	public const int MaxTopGap = 60;

	public const string VisualizerPixels = "pixels";

	public const string VisualizerBars = "bars";

	public const string OpenOnLast = "last";

	public const string OpenOnMain = "main";

	private const int ReadAttempts = 3;

	private const int ReadRetryMs = 100;

	private const int WriteAttempts = 6;

	private const int WriteRetryMs = 50;

	private static bool _unreadOriginal;

	private static readonly object SaveGate = new object();

	private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

	private static bool _swapRefused;

	private static bool _backupWarned;

	public IReadOnlyList<WidgetTiles> PanelWidgets()
	{
		return WidgetChoice.Parse(ChosenWidgets, (WidgetTiles)((ShowDateWidget ? 1 : 0) | (ShowTimerWidget ? 2 : 0) | (ShowWeatherWidget ? 4 : 0) | (ShowStatsWidget ? 8 : 0)));
	}

	public static Settings Load()
	{
		AppPaths.Migrate();
		if (!File.Exists(FilePath))
		{
			return Recover() ?? new Settings();
		}
		Settings settings = NewerUnsavedCopy();
		if ((object)settings != null)
		{
			return settings;
		}
		string text = ReadText(FilePath);
		if (text == null)
		{
			lock (SaveGate)
			{
				_unreadOriginal = true;
			}
			Log.Write("Settings could not be read; this run keeps away from the file until it can copy it.");
			return LoadBackup() ?? new Settings();
		}
		string error;
		Settings settings2 = Parse(text, out error);
		if ((object)settings2 != null)
		{
			return settings2;
		}
		Log.Write("Settings load failed: " + error);
		KeepBadCopy();
		return LoadBackup() ?? new Settings();
	}

	private static Settings? Recover()
	{
		foreach (string item in SettingsRepair.RecoveryCandidates(FilePath, File.Exists))
		{
			string text = ReadText(item);
			if (text == null)
			{
				continue;
			}
			string error;
			Settings settings = Parse(text, out error);
			if ((object)settings == null)
			{
				continue;
			}
			Log.Write("Settings: settings.json was missing after a save that did not finish; started from " + Path.GetFileName(item) + ".");
			lock (SaveGate)
			{
				try
				{
					File.Copy(item, FilePath, overwrite: false);
				}
				catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
				{
					Log.Write("Settings: the recovered file could not be put back in place: " + ex.Message);
				}
			}
			return settings;
		}
		return null;
	}

	private static Settings? NewerUnsavedCopy()
	{
		string path = FilePath + ".tmp";
		try
		{
			if (!File.Exists(path) || !SettingsRepair.TempIsNewer(File.GetLastWriteTimeUtc(FilePath), File.GetLastWriteTimeUtc(path)))
			{
				return null;
			}
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			return null;
		}
		string text = ReadText(path);
		if (text != null)
		{
			string error;
			Settings settings = Parse(text, out error);
			if ((object)settings != null)
			{
				Log.Write("Settings: settings.json.tmp is newer than settings.json (a save Windows never let replace it); using it.");
				lock (SaveGate)
				{
					try
					{
						WriteInPlace(Utf8NoBom.GetBytes(text));
					}
					catch (Exception ex2) when (((ex2 is IOException || ex2 is UnauthorizedAccessException) ? 1 : 0) != 0)
					{
						Log.Write("Settings: the newer copy could not be written in place: " + ex2.Message);
					}
				}
				return settings;
			}
		}
		return null;
	}

	private static string? ReadText(string path)
	{
		int num = 1;
		while (true)
		{
			try
			{
				return File.ReadAllText(path);
			}
			catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
			{
				if (num >= 3)
				{
					Log.Write("Settings read failed: " + ex.Message);
					return null;
				}
				Thread.Sleep(100);
			}
			num++;
		}
	}

	private static Settings? Parse(string text, out string error)
	{
		error = "";
		try
		{
			Settings settings = JsonSerializer.Deserialize(text, SettingsJsonContext.Default.Settings);
			if ((object)settings != null)
			{
				Settings settings2 = settings.Normalized().WithNewHotkeyDefaults();
				return settings2 with
				{
					CustomAgents = Moku.Core.Agents.CustomAgents.Sanitize(settings2.CustomAgents)
				};
			}
			error = "the file holds no settings";
		}
		catch (Exception ex) when (((ex is JsonException || ex is NotSupportedException || ex is InvalidOperationException || ex is ArgumentException) ? 1 : 0) != 0)
		{
			error = ex.Message;
		}
		return null;
	}

	private static Settings? LoadBackup()
	{
		if (File.Exists(BackupPath))
		{
			string text = ReadText(BackupPath);
			if (text != null)
			{
				string error;
				Settings settings = Parse(text, out error);
				if ((object)settings != null)
				{
					Log.Write("Settings: using the backup from before the last save.");
					return settings;
				}
				Log.Write("Settings backup unreadable too (" + error + "); using defaults.");
				return null;
			}
		}
		Log.Write("Settings: no backup to fall back to; using defaults.");
		return null;
	}

	private static void KeepBadCopy()
	{
		lock (SaveGate)
		{
			string text = SettingsRepair.BadCopyPath(FilePath, DateTime.Now);
			try
			{
				File.Move(FilePath, text, overwrite: true);
				Log.Write("Settings: the unreadable file is kept as " + Path.GetFileName(text) + ".");
			}
			catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
			{
				_unreadOriginal = true;
				Log.Write("Settings: could not move the unreadable file aside: " + ex.Message);
			}
		}
	}

	private static readonly Settings Defaults = new Settings();

	internal Settings Normalized()
	{
		Settings settings = Defaults;
		RatingMemory ratingMemory = Rating ?? new RatingMemory();
		Settings obj = this with
		{
			MuteKeyAnnounced = S(MuteKeyAnnounced, settings.MuteKeyAnnounced),
			Surface = ((S(Surface, settings.Surface) == "rose") ? "sakura" : S(Surface, settings.Surface)),
			Accent = S(Accent, settings.Accent),
			GlassBlur = Moku.Core.Integrations.GlassBlur.Clamp(GlassBlur),
			NotificationSeconds = NoticeDuration.Migrate(NotificationSeconds, NotificationTimeRule),
			NotificationTimeRule = NoticeDuration.Rule,
			Motion = S(Motion, settings.Motion),
			Visualizer = S(Visualizer, settings.Visualizer),
			MusicBackground = S(MusicBackground, settings.MusicBackground),
			ProgressBar = S(ProgressBar, settings.ProgressBar),
			Monitor = Monitor ?? "",
			IdleShows = S(IdleShows, settings.IdleShows),
			IdlePet = S(IdlePet, settings.IdlePet),
			MediaSourceMode = MediaSources.Mode(MediaSourceMode),
			MediaSourceApps = L<string>(MediaSourceApps, settings.MediaSourceApps, (string a) => a.Trim().Length > 0),
			PrivacyIgnoredApps = L<string>(PrivacyIgnoredApps, settings.PrivacyIgnoredApps, (string a) => a.Trim().Length > 0),
			AnimationSpeed = S(AnimationSpeed, settings.AnimationSpeed),
			CustomAgents = L<string>(CustomAgents, settings.CustomAgents),
			OpenOn = S(OpenOn, settings.OpenOn),
			LastPanel = S(LastPanel, settings.LastPanel),
			Snippets = (from s in L<Snippet>(Snippets, settings.Snippets, (Snippet s) => s.Text != null)
				select (s.Name != null) ? s : s with
				{
					Name = ""
				}).ToArray(),
			CalendarIcsUrl = CalendarIcsUrl ?? "",
			WeatherLocation = WeatherLocation ?? "",
			WeatherLook = S(WeatherLook, settings.WeatherLook),
			TimeFormat = S(TimeFormat, settings.TimeFormat),
			MicSwitchIds = L<string>(MicSwitchIds, Array.Empty<string>(), (string id) => !string.IsNullOrWhiteSpace(id)),
			ChosenWidgets = ((ChosenWidgets == null) ? null : L<string>(ChosenWidgets, Array.Empty<string>())),
			WorldClockCity = WorldClockCity ?? "",
			WorldClockCity2 = WorldClockCity2 ?? "",
			WorldClockCity3 = WorldClockCity3 ?? "",
			NoteText = NoteText ?? "",
			CountdownTitle = CountdownTitle ?? "",
			CountdownDate = CountdownDate ?? "",
			CalcLine = CalcLine ?? "",
			CalcAnswer = CalcAnswer ?? "",
			CurrencyWatch = CurrencyWatch ?? settings.CurrencyWatch,
			SitesWatch = SitesWatch ?? "",
			PingHost = S(PingHost, settings.PingHost),
			DayClockColor = S(DayClockColor, settings.DayClockColor),
			GameStripBackground = S(GameStripBackground, settings.GameStripBackground),
			Todos = (from t in L<TodoItem>(Todos, settings.Todos, (TodoItem t) => t.Id != null)
				select (t.Text != null) ? t : t with
				{
					Text = ""
				}).ToArray(),
			PhotosFolder = PhotosFolder ?? "",
			DesktopWidgets = L<DesktopWidget>(DesktopWidgets, settings.DesktopWidgets, (DesktopWidget w) => w.Tile != null),
			AppRules = L<AppRule>(AppRules, settings.AppRules, (AppRule r) => !string.IsNullOrWhiteSpace(r.Process)),
			Hotkeys = (from h in L<HotkeyBinding>(Hotkeys, settings.Hotkeys, (HotkeyBinding h) => h.Action != null)
				select (h.Gesture != null) ? h : h with
				{
					Gesture = ""
				}).ToArray()
		};
		int obsPort = ObsPort;
		obj.ObsPort = ((obsPort >= 1 && obsPort <= 65535) ? ObsPort : settings.ObsPort);
		obj.ObsPasswordProtected = S(ObsPasswordProtected, settings.ObsPasswordProtected);
		obj.NotifyPort = SettingsRepair.Port(NotifyPort, settings.NotifyPort);
		obj.Language = S(Language, settings.Language);
		obj.WebPins = (from p in L<WebPin>(WebPins, settings.WebPins, (WebPin p) => p.Url != null)
			select (p.Name != null && p.Icon != null) ? p : p with
			{
				Name = (p.Name ?? p.Url),
				Icon = (p.Icon ?? "")
			}).ToArray();
		obj.WebExtensions = (from e in L<BrowserExtension>(WebExtensions, settings.WebExtensions, (BrowserExtension e) => e.Id != null && e.Folder != null)
			select (e.Name != null) ? e : e with
			{
				Name = e.Id
			}).ToArray();
		obj.ReminderSound = S(ReminderSound, settings.ReminderSound);
		obj.ReminderTone = S(ReminderTone, settings.ReminderTone);
		obj.TimerTone = S(TimerTone, settings.TimerTone);
		obj.Reminders = (from r in L<Reminder>(Reminders, settings.Reminders, (Reminder r) => r.Id != null)
			select (r.Text != null) ? r : r with
			{
				Text = ""
			}).ToArray();
		IReadOnlyList<string> launchApps;
		if (LaunchApps != null)
		{
			IReadOnlyList<string> readOnlyList = LaunchApps.Select((string a) => a ?? "").ToArray();
			launchApps = readOnlyList;
		}
		else
		{
			launchApps = settings.LaunchApps;
		}
		obj.LaunchApps = launchApps;
		obj.ExportFolders = S(ExportFolders, settings.ExportFolders);
		obj.TickerSymbols = S(TickerSymbols, settings.TickerSymbols);
		obj.ChatTwitch = S(ChatTwitch, settings.ChatTwitch);
		obj.ChatYouTube = S(ChatYouTube, settings.ChatYouTube);
		obj.ChatBackground = S(ChatBackground, settings.ChatBackground);
		obj.ChatTextColor = S(ChatTextColor, settings.ChatTextColor);
		obj.ChatBounds = S(ChatBounds, settings.ChatBounds);
		obj.Rating = ((ratingMemory.LastPromptedVersion == null) ? ratingMemory with
		{
			LastPromptedVersion = ""
		} : ratingMemory);
		return obj;
		static IReadOnlyList<T> L<T>(IReadOnlyList<T?>? list, IReadOnlyList<T> fallback, Func<T, bool>? keep = null) where T : class
		{
			return SettingsRepair.List(list, fallback, keep);
		}
		static string S(string? value, string fallback)
		{
			return SettingsRepair.Text(value, fallback);
		}
	}

	private Settings WithNewHotkeyDefaults()
	{
		HashSet<string> known = Hotkeys.Select((HotkeyBinding h) => h.Action).ToHashSet<string>(StringComparer.OrdinalIgnoreCase);
		HotkeyBinding[] array = Defaults.Hotkeys.Where((HotkeyBinding d) => !known.Contains(d.Action)).ToArray();
		if (array.Length == 0)
		{
			return this;
		}
		Log.Write("Settings: default hotkey added for " + string.Join(", ", array.Select((HotkeyBinding m) => m.Action)));
		return this with
		{
			Hotkeys = [.. Hotkeys, .. array]
		};
	}

	public void Save()
	{
		lock (SaveGate)
		{
			WriteLocked(JsonSerializer.SerializeToUtf8Bytes(this, SettingsJsonContext.Default.Settings));
		}
	}

	public static void SaveLatest(Func<Settings> latest)
	{
		lock (SaveGate)
		{
			WriteLocked(JsonSerializer.SerializeToUtf8Bytes(latest(), SettingsJsonContext.Default.Settings));
		}
	}

	private static void WriteLocked(byte[] utf8Json)
	{
		if (_unreadOriginal && !CopyUnreadOriginal())
		{
			return;
		}
		string text = FilePath + ".tmp";
		int num = 1;
		while (true)
		{
			try
			{
				Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
				if (_swapRefused)
				{
					WriteInPlace(utf8Json);
					break;
				}
				using (FileStream fileStream = new FileStream(text, FileMode.Create, FileAccess.Write, FileShare.None))
				{
					fileStream.Write(utf8Json);
					fileStream.Flush(flushToDisk: true);
				}
				Replace(text);
				break;
			}
			catch (IOException ex) when (!_swapRefused && SwapRefused(ex))
			{
				_swapRefused = true;
				Log.Write("Settings: Windows will not swap settings.json for the new copy here (" + ex.Message + "); from now on it is written in place.");
				num = 0;
			}
			catch (IOException ex2) when (num < 6)
			{
				Log.Write("Settings save, trying again: " + ex2.Message);
				Thread.Sleep(50 << num - 1);
			}
			catch (Exception ex3) when (((ex3 is IOException || ex3 is UnauthorizedAccessException || ex3 is NotSupportedException) ? 1 : 0) != 0)
			{
				Log.Write("Settings save failed: " + ex3.Message);
				break;
			}
			num++;
		}
	}

	private static bool SwapRefused(IOException ex)
	{
		int num = ex.HResult & 0xFFFF;
		if ((uint)(num - 1175) <= 2u)
		{
			return true;
		}
		return false;
	}

	private static void WriteInPlace(byte[] utf8Json)
	{
		try
		{
			if (File.Exists(FilePath))
			{
				File.Copy(FilePath, BackupPath, overwrite: true);
			}
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			if (!_backupWarned)
			{
				Log.Write("Settings: the backup cannot be written here (" + ex.Message + "); saving without it.");
			}
			_backupWarned = true;
		}
		using (FileStream fileStream = new FileStream(FilePath, FileMode.Create, FileAccess.Write, FileShare.Read))
		{
			fileStream.Write(utf8Json);
			fileStream.Flush(flushToDisk: true);
		}
		try
		{
			File.Delete(FilePath + ".tmp");
		}
		catch (Exception ex2) when (((ex2 is IOException || ex2 is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
		}
	}

	private static void Replace(string temp)
	{
		if (!File.Exists(FilePath))
		{
			File.Move(temp, FilePath);
			return;
		}
		try
		{
			File.Replace(temp, FilePath, BackupPath, ignoreMetadataErrors: true);
		}
		catch (PlatformNotSupportedException)
		{
			File.Copy(FilePath, BackupPath, overwrite: true);
			File.Move(temp, FilePath, overwrite: true);
		}
	}

	private static bool CopyUnreadOriginal()
	{
		if (!File.Exists(FilePath))
		{
			_unreadOriginal = false;
			return true;
		}
		string text = SettingsRepair.BadCopyPath(FilePath, DateTime.Now);
		try
		{
			File.Copy(FilePath, text, overwrite: true);
			_unreadOriginal = false;
			Log.Write("Settings: the file unread at start is kept as " + Path.GetFileName(text) + " before this save.");
			return true;
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			Log.Write("Settings save skipped: the file unread at start still cannot be copied (" + ex.Message + ").");
			return false;
		}
	}

	public Settings()
	{
	}
}
