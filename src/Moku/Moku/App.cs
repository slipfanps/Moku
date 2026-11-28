using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Media;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Moku.Configuration;
using Moku.Core.Accessibility;
using Moku.Core.Activities;
using Moku.Core.Agents;
using Moku.Core.Deck;
using Moku.Core.Diagnostics;
using Moku.Core.Input;
using Moku.Core.Integrations;
using Moku.Core.Media;
using Moku.Core.Motion;
using Moku.Core.Rules;
using Moku.Core.Store;
using Moku.Core.Taskbar;
using Moku.Core.Widgets;
using Moku.Localization;
using Moku.Platform;
using Moku.Rendering;
using Moku.Scene;
using Moku.Services;
using Moku.Taskbar;
using SkiaSharp;
using Windows.Devices.Radios;

namespace Moku;

internal sealed partial class App : IDisposable
{
	private sealed record HudNotice(NotificationItem Item, Action? OnClick, bool Stacks = false);

	private sealed record HudRequest(HudKind Kind, float Seconds, string Message);

	private sealed record DeckApp(DeckAction Action, string Path, byte[]? Icon);

	private sealed class DeckBridge(App app) : IDeckHost
	{
		public string PcName => Environment.MachineName;

		public string AccentHex
		{
			get
			{
				SKColor accent = Theme.Resolve(app._settings.Surface, app._settings.Accent).Accent;
				return $"#{accent.Red:X2}{accent.Green:X2}{accent.Blue:X2}";
			}
		}

		public IReadOnlyList<DeckAction> Apps
		{
			get
			{
				Task.WaitAny(new Task[1] { app._deckAppsBuilt }, 1500);
				List<DeckAction> list = new List<DeckAction>();
				list.AddRange(app._deckApps.Select((DeckApp a) => a.Action));
				return new global::_003C_003Ez__ReadOnlyList<DeckAction>(list);
			}
		}

		public DeckStatus Status()
		{
			return app._deckStatus;
		}

		public void RunAction(string id)
		{
			if (id == "movie:full")
			{
				DeckFullScreen.Toggle();
			}
			else
			{
				if (RanThroughSession(id))
				{
					return;
				}
				IReadOnlyList<ushort> readOnlyList = DeckCatalog.Keys(id);
				if (readOnlyList != null)
				{
					DeckInput.ThrowIfBlocked();
					ShellKeys.Press(readOnlyList.ToArray());
					return;
				}
				switch (id)
				{
				case "pc:mic":
					app.OnLoop(delegate
					{
						app._mic.ToggleMute();
					});
					return;
				case "game:shot":
					app.OnLoop(app.TakeScreenshot);
					return;
				case "work:snip":
					app.OnLoop(delegate
					{
						app.RequestShot(CaptureKind.Snip);
					});
					return;
				case "game:record":
					app.OnLoop(app.ToggleScreenRecording);
					return;
				case "pc:desktop":
					DeckInput.ShowDesktop();
					return;
				case "sys:lock":
					DeckInput.Lock();
					return;
				case "sys:sleep":
					DeckInput.Sleep();
					return;
				case "sys:restart":
					DeckInput.Restart();
					return;
				case "sys:shutdown":
					DeckInput.Shutdown();
					return;
				}
				DeckApp deckApp = app._deckApps.FirstOrDefault((DeckApp a) => a.Action.Id == id);
				if ((object)deckApp != null)
				{
					LaunchSlots.Open(new LaunchSlot(deckApp.Path, deckApp.Action.Label, null));
				}
			}
		}

		public void MouseMove(int dx, int dy)
		{
			DeckInput.Move(dx, dy);
		}

		public void MouseClick(string button)
		{
			DeckInput.Click(button);
		}

		public void MousePress(string button)
		{
			DeckInput.Press(button);
		}

		public void MouseRelease(string button)
		{
			DeckInput.Release(button);
		}

		public void Scroll(int amount)
		{
			DeckInput.Scroll(amount);
		}

		public void Type(string text)
		{
			DeckInput.Type(text);
		}

		public void SetVolume(double level)
		{
			app.OnLoop(delegate
			{
				app._audio.SetLevel((float)level);
			});
		}

		public void Seek(double position)
		{
			app.OnLoop(delegate
			{
				app._media.Seek(position);
			});
		}

		public byte[]? Artwork()
		{
			return app._deckArt;
		}

		private bool RanThroughSession(string id)
		{
			bool flag;
			switch (id)
			{
			case "media:play-pause":
			case "media:next":
			case "media:prev":
			case "movie:play":
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			if (!flag)
			{
				return false;
			}
			MediaSnapshot snapshot = app._media.Snapshot;
			string process = DeckFullScreen.ForegroundProcess();
			if (!((id == "movie:play") ? DeckPlayers.PlayThroughSession(process, snapshot.HasSession, snapshot.AppId) : DeckPlayers.TransportThroughSession(process, snapshot.HasSession)))
			{
				return false;
			}
			if (!(id == "media:next"))
			{
				if (id == "media:prev")
				{
					app._media.SkipPrevious();
				}
				else
				{
					app._media.TogglePlayPause();
				}
			}
			else
			{
				app._media.SkipNext();
			}
			return true;
		}

		public byte[]? AppIcon(string id)
		{
			return app._deckApps.FirstOrDefault((DeckApp a) => a.Action.Id == id)?.Icon;
		}

		public IReadOnlyList<DeckAppChoice> AppChoices()
		{
			IReadOnlyList<DeckApp> listed = app._deckApps;
			List<DeckAppChoice> list = new List<DeckAppChoice>();
			list.AddRange(from c in app.DeckChoices()
				where !listed.Any((DeckApp a) => string.Equals(a.Path, c.Path, StringComparison.OrdinalIgnoreCase) || string.Equals(a.Action.Label, c.Choice.Name, StringComparison.OrdinalIgnoreCase))
				select c.Choice);
			return new global::_003C_003Ez__ReadOnlyList<DeckAppChoice>(list);
		}

		public byte[]? ChoiceIcon(string id)
		{
			string path = app.DeckChoices().FirstOrDefault<(DeckAppChoice, string)>(((DeckAppChoice Choice, string Path) c) => c.Choice.Id == id).Item2;
			if (path != null)
			{
				return OnShellThread(() => DeckIconPng(path)).GetAwaiter().GetResult();
			}
			return null;
		}

		public void AddApp(string id)
		{
			string path = app.DeckChoices().FirstOrDefault<(DeckAppChoice, string)>(((DeckAppChoice Choice, string Path) c) => c.Choice.Id == id).Item2;
			if (path == null)
			{
				return;
			}
			app.EditDeckApps(delegate(IReadOnlyList<string> current)
			{
				int num = 0;
				string[] array = new string[1 + current.Count];
				foreach (string item in current)
				{
					array[num] = item;
					num++;
				}
				array[num] = path;
				return new global::_003C_003Ez__ReadOnlyArray<string>(array);
			});
		}

		public void RemoveApp(string id)
		{
			DeckApp found = app._deckApps.FirstOrDefault((DeckApp a) => a.Action.Id == id);
			if ((object)found == null)
			{
				return;
			}
			app.EditDeckApps(delegate(IReadOnlyList<string> current)
			{
				List<string> list = new List<string>();
				list.AddRange(current.Where((string p) => !string.Equals(p, found.Path, StringComparison.OrdinalIgnoreCase)));
				return new global::_003C_003Ez__ReadOnlyList<string>(list);
			});
		}
	}

	private sealed record BarPins(IReadOnlyList<TaskbarPin> From, IReadOnlyList<PinnedApp> Pins, IReadOnlyDictionary<string, string> Aliases);

	private sealed record BarInputs(ShellState Shell, BarPins Pins, long Minute, bool Music, bool Playing, int Artwork, string? Timer, VolumeSnapshot Volume, PowerSnapshot Power, NetworkSnapshot Network, bool TrayExpanded, bool AllTray, BarStyle Style = BarStyle.Grouped, bool ClusterOpen = false, bool IslandShowsExtras = false, IReadOnlyList<string>? TrayChosen = null, bool TrayOnTop = false);

	private sealed record WarmUpStep(CardPanel Panel, bool WithSampleData);

	private sealed class WarmUpRun(int generation, IslandRenderer twin, Queue<WarmUpStep> steps) : IDisposable
	{
		private bool _disposed;

		public int Generation { get; } = generation;

		public IslandRenderer Twin { get; } = twin;

		public Queue<WarmUpStep> Steps { get; } = steps;

		public void Dispose()
		{
			if (!_disposed)
			{
				_disposed = true;
				Twin.Dispose();
			}
		}
	}

	private (AgentKind Agent, string SessionId)? _agentOpenKey;

	private AgentSession? _agentOpen;

	private bool _agentOpenEnded;

	private int? _agentTypePid;

	private double _agentTypeCheckedAt;

	private AgentState _agentTypeCheckedState;

	private volatile object? _agentCanType;

	private string _agentHostApp = "";

	private string _agentSummaryKey = "";

	private double _agentSummaryAt;

	private volatile AgentSummary? _agentSummary;

	private volatile bool _agentSummaryBusy;

	private volatile TranscriptFollower? _agentFollower;

	private volatile AgentBoard _agentBoardSeen = AgentBoard.Empty;

	private readonly ConcurrentDictionary<int, DateTime> _agentProcessStarts = new ConcurrentDictionary<int, DateTime>();

	private const double AgentSummaryEverySeconds = 1.0;

	private const double AgentTypeRecheckSeconds = 10.0;

	private readonly Dictionary<string, (string Name, double CheckedAt)> _agentNames = new Dictionary<string, (string, double)>();

	private IReadOnlyDictionary<string, string> _agentNamesShown = new Dictionary<string, string>();

	private volatile bool _agentNamesBusy;

	private const double AgentNameEverySeconds = 30.0;

	private const double AgentNameRetrySeconds = 3.0;

	private const int MaxAgentNames = 32;

	private readonly ConcurrentQueue<AgentSignal> _agentSignals = new ConcurrentQueue<AgentSignal>();

	private AgentBoard _agentBoard = AgentBoard.Empty;

	private readonly HashSet<string> _agentsUnseen = new HashSet<string>();

	private AgentsPanelState _agentsSeen = AgentsPanelState.Off;

	private double _nextAgentTickAt;

	private static readonly bool AgentDebug = Environment.GetEnvironmentVariable("MOKU_AGENT_DEBUG") == "1";

	private int _agentsScroll;

	private AgentBoard? _demoAgentBoard;

	private static readonly bool DemoAgentOpen = Environment.GetEnvironmentVariable("MOKU_DEMO_AGENT_OPEN") == "1";

	private static readonly Dictionary<string, string> DemoAgentNames = new Dictionary<string, string>
	{
		["demo-1"] = "Redesign the agents tab",
		["demo-2"] = "Fix tax rounding at checkout",
		["demo-3"] = "Rate limits for the public API",
		["demo-4"] = "Write the release notes"
	};

	private readonly CaptureGallery _gallery = new CaptureGallery();

	private int _captureWheel;

	private const int WheelNotch = 120;

	private const double ChatPopupSeconds = 4.0;

	private const double ChatPopupGapSeconds = 2.5;

	private readonly ChatService _chat = new ChatService();

	private ChatDrawer? _chatDrawerInstance;

	private ChatMessage? _chatPopup;

	private NotificationItem? _chatPopupItem;

	private double _nextChatPopupAt;

	private int _chatWakeScheduled;

	private ChatLook _chatLook = ChatLook.Default;

	private RECT? _chatPlace;

	private static readonly Dictionary<ChatPlatform, SKImage> ChatLogos = new Dictionary<ChatPlatform, SKImage>();

	internal static readonly bool LowEnd = DeviceClass.IsLowEnd(Environment.ProcessorCount, GC.GetGCMemoryInfo().TotalAvailableMemoryBytes);

	private const int LowEndWarmUpMs = 60000;

	private const double PacerWarmUpSeconds = 10.0;

	private const uint SecondIntervalMs = 1000u;

	private const uint StripIntervalMs = 100u;

	private const uint SkippedFrameRestMs = 4u;

	private const uint NearCursorPollMs = 50u;

	private const uint FarCursorPollMs = 100u;

	private const int StartupWarmUpMs = 8000;

	private double _nextSecondFrameAt;

	private const double TrimIntervalSeconds = 600.0;

	private const double TrimAfterQuietSeconds = 120.0;

	private const double HandBackEverySeconds = 120.0;

	private volatile bool _trimSoon;

	private readonly IslandMetrics _metrics = IslandMetrics.Default;

	private readonly List<IslandHost> _hosts = new List<IslandHost>();

	private readonly MediaService _media = new MediaService();

	private readonly TrayIcon _tray = new TrayIcon();

	private readonly AudioService _audio = new AudioService();

	private readonly AudioMixerService _audioMixer = new AudioMixerService();

	private bool _mixerOpen;

	private float _mixerScroll;

	private (SKPoint Press, string Key)? _mixerDraggingKey;

	private (SKPoint Press, float From)? _mixerDrag;

	private IReadOnlyList<AudioMixerEntry> _renderedMixer = Array.Empty<AudioMixerEntry>();

	private Func<string, SKImage?>? _mixerIconFn;

	private static readonly bool DemoMixer = Environment.GetEnvironmentVariable("MOKU_DEMO_MIXER") == "1";

	private readonly NativeOsdSuppressor _osd = new NativeOsdSuppressor();

	private readonly TaskbarControl _taskbar = new TaskbarControl();

	private readonly PowerService _power = new PowerService();

	private readonly BrightnessService _brightness = new BrightnessService();

	private readonly BluetoothService _bluetooth = new BluetoothService();

	private readonly RadioSwitch _radio = new RadioSwitch(RadioKind.Bluetooth);

	private readonly RadioSwitch _wifi = new RadioSwitch(RadioKind.WiFi);

	private readonly NotificationService _notifications = new NotificationService();

	private readonly ShelfService _shelf = new ShelfService();

	private readonly ClipboardService _clipboard = new ClipboardService();

	private readonly HotkeyService _hotkeys = new HotkeyService();

	private readonly CalendarService _calendar = new CalendarService();

	private readonly WeatherService _weather = new WeatherService();

	private readonly PingService _pinger = new PingService();

	private readonly SiteChecker _siteChecker = new SiteChecker();

	private readonly RatesService _rates = new RatesService();

	private readonly ScreenTimeTracker _screenTime = new ScreenTimeTracker(Path.Combine(AppPaths.DataDirectory, "screen-time.json"));

	private readonly LyricsService _lyrics = new LyricsService();

	private readonly StatsService _stats = new StatsService();

	private readonly FpsService _fps = new FpsService();

	private readonly MicrophoneService _mic = new MicrophoneService();

	private readonly SoundCheck _soundCheck = new SoundCheck();

	private double _micTestUntil;

	private const double MicTestSeconds = 12.0;

	private IReadOnlyList<CalendarEvent> _eventsShown = Array.Empty<CalendarEvent>();

	private readonly DownloadService _downloads = new DownloadService();

	private readonly PrivacyService _privacy = new PrivacyService();

	private readonly CameraService _camera = new CameraService();

	private readonly ShareService _share = new ShareService();

	private readonly CallSession _call = new CallSession();

	private readonly PomodoroTimer _timer = new PomodoroTimer();

	private readonly Stopwatch _clock = Stopwatch.StartNew();

	private Settings _settings = LoadSettingsAndLanguage();

	private static readonly bool NoSourceBadge = Environment.GetEnvironmentVariable("MOKU_NO_SOURCE_BADGE") == "1";

	private Settings? _pendingSettings;

	private readonly ConcurrentQueue<Func<Settings, Settings>> _settingsEdits = new ConcurrentQueue<Func<Settings, Settings>>();

	private readonly ConcurrentQueue<Action> _loopWork = new ConcurrentQueue<Action>();

	private bool _displayChanged;

	private double _nextMusicFrameAt;

	private const int MaxLoopFailures = 50;

	private BluetoothDeviceInfo _hudDevice;

	private HudKind _hudKind;

	private string _hudMessage = "";

	private double _hudUntil = -1.0;

	private HudRequest? _pendingHud;

	private readonly List<Timer> _timers = new List<Timer>();

	private double _nextTrimAt = 14.0;

	private double _nextHandBackAt;

	private double _quietSince;

	private float _clipboardScroll;

	private float _shelfScroll;

	private volatile ShelfSelection _shelfSelection = ShelfSelection.None;

	private int _panelWheel;

	private string? _clipboardCopiedText;

	private double _clipboardCopiedUntil;

	private const double ClipboardCopiedSeconds = 1.2;

	private static readonly Lazy<string?> GuessedCity = new Lazy<string>(delegate
	{
		try
		{
			RegionInfo currentRegion = RegionInfo.CurrentRegion;
			TimeZoneInfo local = TimeZoneInfo.Local;
			if (local.HasIanaId)
			{
				return CityGuess.FromTimeZone(local.Id, "");
			}
			if (!TimeZoneInfo.TryConvertWindowsIdToIanaId(local.Id, out string ianaId))
			{
				return (string?)null;
			}
			string ianaId2;
			string obj = (TimeZoneInfo.TryConvertWindowsIdToIanaId(local.Id, currentRegion.TwoLetterISORegionName, out ianaId2) ? ianaId2 : ianaId);
			return CityGuess.FromTimeZone(obj, (obj != ianaId) ? currentRegion.EnglishName : "");
		}
		catch (Exception ex) when (((ex is ArgumentException || ex is InvalidOperationException) ? 1 : 0) != 0)
		{
			return (string?)null;
		}
	});

	private ClipFilter _clipFilter;

	private static readonly Snippet[] DemoSnippets = new Snippet[3]
	{
		new Snippet("Home address", "12 Long Street\nLeeds LS1 4AB"),
		new Snippet("Thanks", "Thanks so much, I'll get back to you by Friday."),
		new Snippet("Standup link", "https://meet.moku.com/standup")
	};

	private float _noticesScroll;

	private NoticeEntry? _noticeOpen;

	private (SKPoint Press, float From)? _noticeDrag;

	private const float NoticeWheelStep = 52f;

	private readonly NoticeLog _notices = new NoticeLog();

	private readonly WebPlayer _webPlayer = new WebPlayer();

	private readonly WebTiles _webTiles = new WebTiles();

	private IReadOnlyList<NoticeEntry> _renderedNotices = Array.Empty<NoticeEntry>();

	private bool _hiddenByUser;

	private bool _sawExclusiveGame;

	private bool _exclusiveHintShown;

	private volatile bool _rebindAudio;

	private volatile bool _rebindMic;

	private volatile bool _refreshMic;

	private bool _lastMicMuted;

	private SKImage? _artwork;

	private int _artworkVersion;

	private readonly MusicAppService _musicApp = new MusicAppService();

	private readonly ThumbnailCache _shelfThumbnails = new ThumbnailCache();

	private double _musicVolumeShownUntil = double.NegativeInfinity;

	private const double MusicVolumeReadoutSeconds = 0.9;

	private const float StripArrowCards = 2f;

	private int _musicWheel;

	private string _lastTrackKey = "";

	private volatile bool _needsRedraw = true;

	private volatile bool _running = true;

	private double _displayRetryAt;

	private double _displayRetrySeconds;

	private int _displayFailures;

	private const double DisplayRetryFirstSeconds = 1.0;

	private const double DisplayRetryMaxSeconds = 30.0;

	private readonly ReminderList _reminders = new ReminderList();

	private bool _remindersOpen;

	private Timer? _reminderWake;

	private const float ReminderCardSeconds = 120f;

	private const float ReminderOverFullscreenSeconds = 12f;

	private static readonly TimeSpan ReminderSnoozeTime = TimeSpan.FromMinutes(10L);

	private double _reminderShowUntil = -1.0;

	private double _reminderOverFullscreenUntil = -1.0;

	private IReadOnlyList<Reminder> _ringingReminders = Array.Empty<Reminder>();

	private double _nextTopCheckAt;

	private const double TopCheckSeconds = 0.5;

	private RuleSet _rules = RuleSet.Empty;

	private IReadOnlyList<AppRule>? _rulesFrom;

	private CardPanel _savedPanel;

	private readonly object _saveGate = new object();

	private readonly object _saveFlushGate = new object();

	private Timer? _saveTimer;

	private bool _savePending;

	private bool _saveDisposed;

	private volatile bool _openedSinceWelcome;

	private const double MediaGraceSeconds = 3.0;

	private double _mediaGoneAt = -1.0;

	private LyricsDrawer? _lyricsDrawerInstance;

	private string? _lyricsSourceTrack;

	private string _lyricsSourceAlbum = "";

	private string? _lyricsSourcePage;

	private volatile bool _lyricsSourceIsMusic = true;

	private string _lyricsLengthTrack = "";

	private TimeSpan _lyricsLength;

	private MediaSnapshot? _keyedSnapshot;

	private string _snapshotTrackKey = "";

	private string _snapshotLyricsKey = "";

	private double _trimWaitLoggedAt = double.NegativeInfinity;

	private IReadOnlyList<ClipboardEntry> _renderedClipboard = Array.Empty<ClipboardEntry>();

	private IReadOnlyList<ShelfItem> _renderedShelf = Array.Empty<ShelfItem>();

	private IReadOnlyList<WebTile> _renderedWebTiles = Array.Empty<WebTile>();

	private IReadOnlyList<Reminder> _renderedReminders = Array.Empty<Reminder>();

	private bool _mutedMicWarned;

	private const int DeckEditWaitMs = 1500;

	private const string DeckTutorialUrl = "https://youtu.be/JvnfP3iuAA8";

	private const int DeckArtSize = 1024;

	private const double DeckPhoneLiveSeconds = 6.0;

	private readonly DeckService _deck = new DeckService();

	private DeckBridge? _deckBridge;

	private IslandHost? _deckHost;

	private DeckPanelState _deckPanel;

	private volatile IReadOnlyList<DeckApp> _deckApps = Array.Empty<DeckApp>();

	private volatile Task _deckAppsBuilt = Task.CompletedTask;

	private volatile DeckStatus _deckStatus = DeckStatus.Empty;

	private volatile byte[]? _deckArt;

	private IReadOnlyList<(DeckAppChoice Choice, string Path)>? _deckChoices;

	private readonly object _deckChoicesGate = new object();

	private int _deckArtVersion = -1;

	private readonly PetLife _pet = new PetLife(Environment.TickCount);

	private string? _idleFaceDrawn;

	private double _musicPausedAt = -1.0;

	private readonly ObsService _obs;

	private readonly NotifyServer _notify = new NotifyServer();

	private readonly TickerService _ticker = new TickerService();

	private readonly PhoneShareService _phone = new PhoneShareService();

	private readonly ExportService _exports;

	private readonly ScreenRecorder _recorder;

	private readonly LaunchSlots _launcher = new LaunchSlots();

	private int _shotsInFlight;

	private bool _captureExcluded;

	private IslandCaptureState _islandCapture = IslandCaptureState.Idle;

	private IslandCaptureInput _captureInput;

	private CaptureKind? _pendingShot;

	private double _pendingShotAt;

	private volatile bool _glassNoteOnSave;

	private bool _glassNoteGiven;

	private ScreenColor _hudColor;

	private string _colorWarnedFor = "";

	private double _nextColorCheckAt;

	private readonly ConcurrentQueue<string> _phoneUploads = new ConcurrentQueue<string>();

	private readonly ConcurrentQueue<string> _shelfRequests = new ConcurrentQueue<string>();

	private readonly ConcurrentQueue<string> _webRequests = new ConcurrentQueue<string>();

	private readonly ConcurrentQueue<(string Path, string Kind, string Folder)> _captures = new ConcurrentQueue<(string, string, string)>();

	// Notices about a saved picture, and the file each can be dragged out as (see IslandHost.NoticeFile).
	private readonly ConditionalWeakTable<NotificationItem, string> _noticeFiles = new ConditionalWeakTable<NotificationItem, string>();

	private readonly HashSet<string> _quietShelfAdds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	private readonly ConcurrentQueue<string> _phoneTexts = new ConcurrentQueue<string>();

	private readonly object _tilesGate = new object();

	private volatile TileBoard _tiles = TileBoard.Empty;

	private volatile ShelfItem[] _shelfSnapshot = Array.Empty<ShelfItem>();

	private string _meetingText = "";

	private double _nextMeetingCheckAt;

	private double _nextTilePruneAt;

	private double _phoneStartedAt;

	private bool _nightLightOn;

	private bool _nightLightAvailable;

	private bool _focusOn;

	private bool _focusAvailable;

	private string _powerModeName = "";

	private bool _callPreview;

	private string _outputName = "";

	private double _nextOutputCheckAt;

	private double _nextNightLightCheckAt;

	private const double PhoneShareSeconds = 900.0;

	private const string RecordingsFolderName = "Videos\\Moku";

	private readonly HashSet<string> _logoTried = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	private DevicePickerState _picker = DevicePickerState.Closed;

	private CardPanel _pickerPanel = CardPanel.Call;

	private double _nextMonitorBrightnessAt;

	private IslandHost? _brightnessHost;

	private static readonly bool DemoDesktop = Environment.GetEnvironmentVariable("MOKU_DEMO_DESKTOP") == "1";

	private double _nextClipboardExpireAt;

	private string _inputName = "";

	private IReadOnlyList<AudioOutput> _outputs = Array.Empty<AudioOutput>();

	private IReadOnlyList<AudioOutput> _inputs = Array.Empty<AudioOutput>();

	private int _scanning;

	private (bool On, double Fps, bool Frozen) _drawerGlass;

	private static readonly bool GlassSnapshot = Environment.GetEnvironmentVariable("MOKU_GLASS_SNAPSHOT") == "1";

	private static readonly string DemoCall;

	private static readonly bool DemoRec;

	private const double GlassSnapshotVisibleSeconds = 10.0;

	private const float CardGoneProgress = 0.01f;

	private const int CompositorSettleMs = 150;

	private const string ScreenshotsFolderName = "Pictures\\Screenshots";

	private const double LockCheckSeconds = 0.1;

	private LockState? _lockState;

	private double _nextLockCheckAt;

	private LockChange _hudLock;

	private const int MenuRunAtStartup = 1;

	private const int MenuSlimWhenCovered = 2;

	private const int MenuHideInFullscreen = 3;

	private const int MenuReplaceVolumeFlyout = 4;

	private const int MenuGamerOverlay = 5;

	private const int MenuTimer = 6;

	private const int MenuSettings = 8;

	private const int MenuQuit = 9;

	private const int MenuOutput = 10;

	private const int MenuPowerMode = 11;

	private const int MenuObsRecord = 12;

	private const int MenuNewReminder = 13;

	private const int MenuWelcome = 14;

	private const int MenuTour = 15;

	private const int MenuShare = 16;

	private const int MenuBuy = 17;

	private volatile int _pendingDemoPanel = -1;

	private readonly ConcurrentQueue<HudNotice> _pendingNotices = new ConcurrentQueue<HudNotice>();

	private NoticeStack<HudNotice> _hudStack = NoticeStack<HudNotice>.Empty;

	private int _noticeWheel;

	private double _noticeFlippedAt = double.NegativeInfinity;

	private Func<SKImage, bool>? _shownOnHud;

	private double _hudStackAt = double.NegativeInfinity;

	private const double NoticeFlipPause = 0.22;

	private const double StackGraceSeconds = 1.0;

	private const double NoticeHoverOpenSeconds = 0.5;

	private double _noticeHoveredSince = -1.0;

	// While the pointer is on a notice its countdown stands still: the time it had left when the
	// pointer arrived (at least NoticeDuration.LeaveGraceSeconds), which runs again once it leaves.
	private double _noticeHoverLeft;

	private PhoneDrawer? _phoneDrawerInstance;

	private bool _phoneReceiving;

	private volatile PhoneView _phoneView = PhoneView.Off;

	private IslandHost? _phoneHost;

	private int _phoneOpens;

	private static readonly Lazy<PhoneShareState> DemoPhone;

	private volatile string[] _phoneClips = Array.Empty<string>();

	private const double GameSessionMinSeconds = 600.0;

	private const double GameSessionGraceSeconds = 30.0;

	private const double UsageDayCheckSeconds = 60.0;

	private const double LockedIntroSeconds = 8.0;

	private const int TrialReminderDays = 2;

	private const int TrialReminderDelayMs = 20000;

	private const float TrialReminderSeconds = 9f;

	private bool _trialReminderShown;

	private readonly StoreLicenseService _store;

	private LicenseState _license = LicenseState.Full;

	private double _lockedIntroUntil = -1.0;

	private RatingWin _pendingWin;

	private bool _wasExpanded;

	private int _phoneSentSeen;

	private double _gameStripSince = -1.0;

	private double _gameStripSeenAt;

	private double _nextUsageDayAt;

	private const int BarMenuOpen = 1;

	private const int BarMenuPin = 2;

	private const int BarMenuClose = 3;

	private const int BarMenuTaskManager = 4;

	private const int BarMenuSettings = 5;

	private const ushort KeyX = 88;

	private TaskbarHost? _bar;

	private ShellBridge? _shellBridge;

	private NetworkStatus? _network;

	private volatile bool _barRebuild;

	private bool _barTrayExpanded;

	private bool _barClusterOpen;

	private BarPins? _barPins;

	private FileSystemWatcher? _pinWatcher;

	private volatile bool _windowsPinsChanged = true;

	private TaskbarScene? _barScene;

	private BarInputs? _barInputs;

	private int _barPassFailures;

	private int _barFrameFailures;

	private double _barRetryAt;

	private const int MaxBarFailures = 60;

	private const double BarRetrySeconds = 60.0;

	private const uint MonitorPrimary = 1u;

	private nint _barExplorer;

	private const double ExplorerSettleSeconds = 2.0;

	private ShellBridge? _parkedBridge;

	private SKImage? _barArt;

	private int _barArtVersion = -1;

	private const double WarmUpAfterSeconds = 4.0;

	private const double LowEndWarmUpAfterSeconds = 10.0;

	private const double WarmUpGiveUpSeconds = 180.0;

	private static readonly bool WarmUpDebug;

	private readonly Dictionary<IslandHost, WarmUpRun> _warmUps = new Dictionary<IslandHost, WarmUpRun>();

	private bool _warmUpFinished;

	private bool _sweptBeforeWarmUp;

	private readonly List<IslandHost> _dirtyHosts = new List<IslandHost>();

	private readonly List<(IslandHost Host, Task<(double ElapsedMs, ExceptionDispatchInfo? Error)> Task, bool WasAnimating)> _concurrentRenders = new List<(IslandHost, Task<(double, ExceptionDispatchInfo?)>, bool)>();

	private readonly List<(IslandHost Host, double ElapsedMs, bool WasAnimating)> _hostRenderResults = new List<(IslandHost, double, bool)>();

	private static readonly float DesktopZoom;

	private PhotoFrame? _photoFrame;

	private Timer? _desktopTick;

	private readonly Dictionary<string, double> _desktopDrawnAt = new Dictionary<string, double>(StringComparer.Ordinal);

	private WallpaperBackdrop.Lease? _desktopWallLease;

	private readonly Dictionary<string, GlassBackdrop> _desktopGlass = new Dictionary<string, GlassBackdrop>(StringComparer.Ordinal);

	private readonly HashSet<string> _desktopGlassFresh = new HashSet<string>(StringComparer.Ordinal);

	private const float DesktopGlassMarginDip = 16f;

	private const double DesktopSeenSeconds = 0.5;

	private readonly Dictionary<string, (double At, bool Seen)> _desktopSeen = new Dictionary<string, (double, bool)>(StringComparer.Ordinal);

	private readonly HashSet<string> _desktopHidden = new HashSet<string>(StringComparer.Ordinal);

	private string? _dayClockShows;

	private bool AgentsLive
	{
		get
		{
			bool flag = _settings.AgentsEnabled;
			bool flag2;
			if (flag)
			{
				AgentSession lead = _agentBoard.Lead;
				if ((object)lead != null)
				{
					AgentState state = lead.State;
					if ((uint)(state - 1) <= 1u || (uint)(state - 4) <= 1u)
					{
						flag2 = true;
						goto IL_0037;
					}
				}
				flag2 = false;
				goto IL_0037;
			}
			goto IL_0039;
			IL_0039:
			return flag;
			IL_0037:
			flag = flag2;
			goto IL_0039;
		}
	}

	private ChatDrawer ChatDrawer => _chatDrawerInstance ?? (_chatDrawerInstance = CreateChatDrawer());

	private double MusicFrameSeconds
	{
		get
		{
			if (!Primary.Pacer.Slowed)
			{
				return _profile.MusicSeconds(MotionPacing.MusicFrameSeconds(_settings.Motion, GameInFront));
			}
			return _profile.MusicSeconds(Math.Max(MotionPacing.MusicFrameSeconds(_settings.Motion, GameInFront), 1.0 / 30.0));
		}
	}

	private bool GameInFront => _hosts.Any((IslandHost h) => h.GameInFront && !h.WindowHidden);

	private bool FullscreenActive => _hosts.Any((IslandHost h) => h.GameInFront && h.Watcher.FullscreenActive);

	private bool OnBattery
	{
		get
		{
			PowerSnapshot snapshot = _power.Snapshot;
			if (snapshot.HasBattery)
			{
				return !snapshot.OnAc;
			}
			return false;
		}
	}

	private NotificationItem? _hudNotification => Volatile.Read(in _hudStack).Current?.Item;

	public string? DemoHud { get; set; }

	public bool OpenSettingsOnStart { get; set; }

	private IslandHost Primary => _hosts[0];

	private bool ControlsOpen => _hosts.Any(ShowsControls);

	private float NotificationSeconds => NoticeDuration.Clamp(_settings.NotificationSeconds);

	private RuleSet AppRuleSet
	{
		get
		{
			IReadOnlyList<AppRule> appRules = _settings.AppRules;
			if (appRules == _rulesFrom)
			{
				return _rules;
			}
			_rulesFrom = appRules;
			return _rules = new RuleSet(appRules.Select((AppRule r) => (r.Process, (RuleBehaviour)r.Behaviour)));
		}
	}

	private LyricsDrawer LyricsDrawer => _lyricsDrawerInstance ?? (_lyricsDrawerInstance = CreateLyricsDrawer());

	private IdleFaceKind IdleFaceNow => IdleFace.Parse(_settings.IdleShows);

	private bool LiquidGlassWanted
	{
		get
		{
			if (Theme.IsLiquidGlass(_settings.Surface))
			{
				return !_obs.State.Active && !_glassOff;
			}
			return false;
		}
	}

	private double GlassFramesPerSecond
	{
		get
		{
			string motion = _settings.Motion;
			int num = ((motion == "fluid") ? 45 : ((!(motion == "saver")) ? (OnBattery ? 15 : 30) : 12));
			return Math.Max(1.0, _profile.GlassFps(num));
		}
	}

	private static string GlassCaptureNote => Loc.T("Glass looks can't appear in captures; pick a solid look such as Black.");

	private PhoneDrawer PhoneDrawer => _phoneDrawerInstance ?? (_phoneDrawerInstance = CreatePhoneDrawer());

	private RatingMemory Rating => _settings.Rating ?? new RatingMemory();

	private bool CustomTaskbarOn
	{
		get
		{
			if (_settings.CustomTaskbar)
			{
				return !_license.IsLocked;
			}
			return false;
		}
	}

	private bool BarGlassWanted
	{
		get
		{
			if (Theme.IsLiquidGlass(_settings.Surface) || _settings.Surface == "acrylic")
			{
				return !_obs.State.Active && !_glassOff;
			}
			return false;
		}
	}

	private bool BarAnimating => (_bar?.Animating ?? false) || TrayExtrasAnimating;

	private PhotoFrame Photos => _photoFrame ?? (_photoFrame = new PhotoFrame(delegate(Action work)
	{
		OnLoop(delegate
		{
			work();
			_needsRedraw = true;
			RefreshDesktopTile(WidgetTiles.Photos);
		});
	}));

	private AgentsPanelState AgentsPanelWithOpen(AgentsPanelState state)
	{
		_agentBoardSeen = state.Board;
		_agentsSeen = state;
		AgentSession agentOpen = _agentOpen;
		if ((object)agentOpen == null)
		{
			return state;
		}
		return state with
		{
			Open = agentOpen,
			Summary = _agentSummary,
			CanType = (_agentCanType as bool?),
			HostApp = _agentHostApp
		};
	}

	private void RememberAgentProcess(int? pid)
	{
		if (!pid.HasValue)
		{
			return;
		}
		int valueOrDefault = pid.GetValueOrDefault();
		if (!_agentProcessStarts.ContainsKey(valueOrDefault))
		{
			DateTime? dateTime = StartTimeOf(valueOrDefault);
			if (dateTime.HasValue)
			{
				DateTime valueOrDefault2 = dateTime.GetValueOrDefault();
				_agentProcessStarts[valueOrDefault] = valueOrDefault2;
			}
		}
	}

	private bool SameAgentProcess(int pid)
	{
		if (_agentProcessStarts.TryGetValue(pid, out var value))
		{
			return StartTimeOf(pid) == value;
		}
		return false;
	}

	private static DateTime? StartTimeOf(int pid)
	{
		try
		{
			using Process process = Process.GetProcessById(pid);
			return process.StartTime;
		}
		catch (Exception ex) when (((ex is ArgumentException || ex is InvalidOperationException || ex is Win32Exception) ? 1 : 0) != 0)
		{
			return null;
		}
	}

	private void OpenAgentSession(AgentSession session)
	{
		_agentsUnseen.Remove(session.Key);
		CloseAgentSession();
		_agentOpenKey = (session.Agent, session.SessionId);
		_agentOpen = session;
		RefreshOpenAgent(_clock.Elapsed.TotalSeconds);
	}

	private void CloseAgentSession()
	{
		_agentOpenKey = null;
		_agentOpen = null;
		_agentOpenEnded = false;
		_agentSummary = null;
		_agentSummaryKey = "";
		_agentSummaryAt = 0.0;
		_agentFollower = null;
		_agentTypePid = null;
		_agentCanType = null;
		_agentHostApp = "";
	}

	private void RefreshOpenAgent(double seconds)
	{
		(AgentKind, string)? agentOpenKey = _agentOpenKey;
		if (!agentOpenKey.HasValue)
		{
			return;
		}
		(AgentKind Agent, string SessionId) key = agentOpenKey.GetValueOrDefault();
		AgentSession agentSession = _agentBoard.Sessions.FirstOrDefault((AgentSession s) => s.Agent == key.Agent && s.SessionId == key.SessionId);
		int? num;
		if ((object)agentSession == null)
		{
			num = _agentOpen?.Pid;
			if (num.HasValue)
			{
				int pid = num.GetValueOrDefault();
				agentSession = _agentBoard.Sessions.FirstOrDefault((AgentSession s) => s.Agent == key.Agent && s.Pid == pid);
			}
		}
		if ((object)agentSession != null)
		{
			if (agentSession.SessionId != key.SessionId)
			{
				_agentOpenKey = (agentSession.Agent, agentSession.SessionId);
				_agentSummary = null;
				_agentSummaryKey = "";
			}
			_agentOpen = agentSession;
			_agentOpenEnded = false;
		}
		else
		{
			AgentSession agentOpen = _agentOpen;
			if ((object)agentOpen != null && agentOpen.Pid.HasValue && !_agentOpenEnded)
			{
				_agentOpenEnded = true;
				_agentOpen = agentOpen with
				{
					State = AgentState.Listening,
					Detail = "",
					Transcript = "",
					Since = DateTimeOffset.Now
				};
				_agentSummary = AgentSummary.Empty;
				_agentFollower = null;
				_agentTypePid = null;
			}
			else
			{
				AgentSession agentOpen2 = _agentOpen;
				if ((object)agentOpen2 == null || !agentOpen2.Pid.HasValue)
				{
					CloseAgentSession();
					return;
				}
			}
		}
		num = _agentOpen.Pid;
		if (num.HasValue)
		{
			int valueOrDefault = num.GetValueOrDefault();
			if (TypingCheckDue(valueOrDefault, _agentOpen.State, seconds))
			{
				CheckTyping(valueOrDefault, _agentOpen.State, seconds);
			}
		}
		RefreshAgentSummary(seconds);
	}

	private bool TypingCheckDue(int pid, AgentState state, double seconds)
	{
		if (pid == _agentTypePid && (state == _agentTypeCheckedState || !(seconds - _agentTypeCheckedAt > 2.0)))
		{
			object agentCanType = _agentCanType;
			if (agentCanType is bool && !(bool)agentCanType)
			{
				return seconds - _agentTypeCheckedAt > 10.0;
			}
			return false;
		}
		return true;
	}

	private void CheckTyping(int pid, AgentState state, double seconds)
	{
		bool num = pid != _agentTypePid;
		_agentTypePid = pid;
		_agentTypeCheckedAt = seconds;
		_agentTypeCheckedState = state;
		if (num)
		{
			_agentCanType = null;
			_agentHostApp = "";
		}
		Task.Run(async delegate
		{
			bool flag = SameAgentProcess(pid);
			if (flag)
			{
				flag = await ConsoleInput.CanTypeAsync(pid).ConfigureAwait(continueOnCapturedContext: false);
			}
			bool can = flag;
			string app = (can ? "" : TerminalFinder.HostAppName(pid));
			OnLoop(delegate
			{
				if (_agentTypePid == pid)
				{
					_agentCanType = can;
					_agentHostApp = app;
				}
			});
		});
	}

	private void RefreshAgentSummary(double seconds)
	{
		AgentSession agentOpen = _agentOpen;
		if ((object)agentOpen == null)
		{
			return;
		}
		string transcript = agentOpen.Transcript;
		if (transcript == null || transcript.Length <= 0 || _agentSummaryBusy || seconds - _agentSummaryAt < 1.0)
		{
			return;
		}
		_agentSummaryAt = seconds;
		string key;
		try
		{
			FileInfo fileInfo = new FileInfo(agentOpen.Transcript);
			if (!fileInfo.Exists)
			{
				return;
			}
			key = $"{agentOpen.Transcript}|{fileInfo.Length}|{fileInfo.LastWriteTimeUtc.Ticks}";
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException) ? 1 : 0) != 0)
		{
			return;
		}
		if (key == _agentSummaryKey)
		{
			return;
		}
		_agentSummaryBusy = true;
		string path = agentOpen.Transcript;
		TranscriptFollower follower = ((_agentFollower?.Path == path) ? _agentFollower : new TranscriptFollower(path));
		Task.Run(delegate
		{
			try
			{
				AgentSummary summary = follower.Read();
				OnLoop(delegate
				{
					if (!(_agentOpen?.Transcript != path))
					{
						_agentFollower = follower;
						_agentSummary = summary;
						_agentSummaryKey = key;
					}
				});
			}
			catch (Exception ex2)
			{
				Log.Write("Agent transcript: " + ex2.Message);
			}
			finally
			{
				_agentSummaryBusy = false;
				Wake();
			}
		});
	}

	private bool IsAsking(AgentKind agent, int pid)
	{
		return Volatile.Read(in _agentBoard).Sessions.Any((AgentSession s) => s.Agent == agent && s.Pid == pid && s.State == AgentState.Waiting);
	}

	private bool AskingNow(AgentKind agent, int pid)
	{
		if (!IsAsking(agent, pid))
		{
			return false;
		}
		ShowNotice(Loc.T("{0} is asking something", IslandRenderer.AgentName(agent)), Loc.T("Answer it in its terminal; nothing was typed."), null, 0f, NoticeGlyph.Script);
		return true;
	}

	private void ReplyToAgent()
	{
		AgentSession session = _agentOpen;
		if ((object)session == null)
		{
			return;
		}
		int? pid = session.Pid;
		if (!pid.HasValue)
		{
			return;
		}
		int pid2 = pid.GetValueOrDefault();
		if (AskingNow(session.Agent, pid2))
		{
			return;
		}
		string text2 = _agentSummary?.Reply;
		string context = ((text2 != null && text2.Length > 0) ? Clip(text2, 160) : "");
		SettingsWindow.ShowAgentReply(_settings, IslandRenderer.AgentName(session), context, delegate(string text)
		{
			OnLoop(delegate
			{
				if (!AskingNow(session.Agent, pid2))
				{
					TypeIntoAgent(session.Agent, pid2, AgentKeystrokes.Reply(text));
				}
			});
		});
	}

	private void StopAgent()
	{
		AgentSession session = _agentOpen;
		if ((object)session == null)
		{
			return;
		}
		int? pid = session.Pid;
		if (pid.HasValue)
		{
			int valueOrDefault = pid.GetValueOrDefault();
			TypeIntoAgent(session.Agent, valueOrDefault, AgentKeystrokes.Stop(session.Agent), stopping: true, delegate
			{
				_agentBoard = _agentBoard.Apply(new AgentSignal(session.Agent, session.SessionId, session.Folder, AgentSignalKind.Idle, "", null), DateTimeOffset.Now);
			});
		}
	}

	private void NewAgentConversation()
	{
		AgentSession session = _agentOpen;
		if ((object)session == null)
		{
			return;
		}
		int? pid = session.Pid;
		if (!pid.HasValue)
		{
			return;
		}
		int valueOrDefault = pid.GetValueOrDefault();
		if (!AskingNow(session.Agent, valueOrDefault))
		{
			AgentKind agent = session.Agent;
			int pid2 = valueOrDefault;
			AgentKind agent2 = session.Agent;
			AgentState state = session.State;
			bool working = ((state == AgentState.Working || state == AgentState.Unknown) ? true : false);
			TypeIntoAgent(agent, pid2, AgentKeystrokes.NewConversation(agent2, working), stopping: false, delegate
			{
				_agentBoard = _agentBoard.Apply(new AgentSignal(session.Agent, session.SessionId, session.Folder, AgentSignalKind.End, "", null), DateTimeOffset.Now);
			});
		}
	}

	private void TypeIntoAgent(AgentKind agent, int pid, IReadOnlyList<KeyStep> steps, bool stopping = false, Action? typed = null)
	{
		if (steps.Count == 0)
		{
			return;
		}
		Task.Run(async delegate
		{
			if (await ConsoleInput.SendAsync(pid, steps, MayGoOn).ConfigureAwait(continueOnCapturedContext: false))
			{
				if (typed != null)
				{
					OnLoop(typed);
				}
			}
			else
			{
				OnLoop(delegate
				{
					if (_agentTypePid == pid)
					{
						_agentCanType = (SameAgentProcess(pid) ? _agentCanType : ((object)false));
					}
					ShowNotice(Loc.T("Could not type into its terminal"), Loc.T("It may have closed, started asking something, or left its prompt."), null, 0f, NoticeGlyph.Warning);
				});
			}
		});
		bool MayGoOn()
		{
			if (SameAgentProcess(pid))
			{
				if (!stopping)
				{
					return !IsAsking(agent, pid);
				}
				return true;
			}
			return false;
		}
	}

	private static string Clip(string text, int max)
	{
		if (text.Length <= max)
		{
			return text;
		}
		int num = max - 1;
		if (char.IsHighSurrogate(text[num - 1]))
		{
			num--;
		}
		return text.Substring(0, num) + "…";
	}

	private void RefreshAgentNames(double seconds)
	{
		if (_agentNamesBusy)
		{
			return;
		}
		foreach (AgentSession session in _agentBoard.Sessions)
		{
			string path = session.Transcript;
			if (path.Length == 0)
			{
				continue;
			}
			(string, double) value;
			(string, double) tuple = (_agentNames.TryGetValue(path, out value) ? value : ("", double.NegativeInfinity));
			if (seconds - tuple.Item2 < ((tuple.Item1.Length > 0) ? 30.0 : 3.0))
			{
				continue;
			}
			_agentNames[path] = (tuple.Item1, seconds);
			_agentNamesBusy = true;
			Task.Run(delegate
			{
				try
				{
					string name = TranscriptFollower.ReadName(path);
					OnLoop(delegate
					{
						SetAgentName(path, name, seconds);
					});
				}
				catch (Exception ex)
				{
					Log.Write("Agent name: " + ex.Message);
				}
				finally
				{
					_agentNamesBusy = false;
					Wake();
				}
			});
			break;
		}
	}

	private void SetAgentName(string path, string name, double checkedAt)
	{
		_agentNames[path] = (name, checkedAt);
		if (_agentNames.Count > 32)
		{
			HashSet<string> listed = _agentBoard.Sessions.Select((AgentSession s) => s.Transcript).ToHashSet();
			foreach (string item in _agentNames.Keys.Where((string k) => !listed.Contains(k)).ToList())
			{
				_agentNames.Remove(item);
			}
		}
		_agentNamesShown = _agentNames.Where<KeyValuePair<string, (string, double)>>((KeyValuePair<string, (string Name, double CheckedAt)> n) => n.Value.Name.Length > 0).ToDictionary<KeyValuePair<string, (string, double)>, string, string>((KeyValuePair<string, (string Name, double CheckedAt)> n) => n.Key, (KeyValuePair<string, (string Name, double CheckedAt)> n) => n.Value.Name);
	}

	private AgentsPanelState AgentsPanel()
	{
		AgentsPanelState agentsPanelState;
		if (!(DemoHud == "agents"))
		{
			if (!_settings.AgentsEnabled)
			{
				agentsPanelState = AgentsPanelState.Off;
			}
			else
			{
				AgentBoard agentBoard = _agentBoard;
				DateTimeOffset now = DateTimeOffset.Now;
				bool connected = AgentHooks.AnyConnected();
				IReadOnlyDictionary<string, string> agentNamesShown = _agentNamesShown;
				IReadOnlyCollection<string> unseen = new global::_003C_003Ez__ReadOnlyArray<string>(_agentsUnseen.ToArray());
				agentsPanelState = AgentsPanelWithOpen(new AgentsPanelState(agentBoard, now, connected, null, null, null, agentNamesShown, "", unseen));
			}
		}
		else
		{
			agentsPanelState = DemoAgentsPanel();
		}
		return agentsPanelState with
		{
			Scroll = _agentsScroll
		};
	}

	private void OnAgentReport(AgentKind agent, string body, int? pid)
	{
		AgentSignal agentSignal = (_settings.AgentsEnabled ? AgentEvents.Parse(agent, body, pid) : null);
		if ((object)agentSignal != null)
		{
			RememberAgentProcess(agentSignal.Pid);
		}
		if (AgentDebug)
		{
			Log.Write($"Agent report ({agent}, pid {pid?.ToString() ?? "?"}): {(((object)agentSignal == null) ? "ignored" : $"{agentSignal.Kind} {agentSignal.Detail}")}, {body.Length} bytes, on={_settings.AgentsEnabled}, starts {body.Substring(0, Math.Min(40, body.Length))}");
		}
		if ((object)agentSignal != null)
		{
			_agentSignals.Enqueue(agentSignal);
			Wake();
		}
	}

	private void OnCustomAgentReport(string name, string body, IReadOnlyDictionary<string, string> query, int? pid)
	{
		if (_settings.AgentsEnabled)
		{
			string text = CustomAgents.Find(_settings.CustomAgents, name);
			if (text != null)
			{
				AgentSignal agentSignal = AgentEvents.ParseCustom(text, body, query, pid);
				if (AgentDebug)
				{
					Log.Write("Custom agent report (" + text + "): " + (((object)agentSignal == null) ? "ignored" : $"{agentSignal.Kind} {agentSignal.Detail}"));
				}
				if ((object)agentSignal != null)
				{
					RememberAgentProcess(agentSignal.Pid);
					_agentSignals.Enqueue(agentSignal);
					Wake();
				}
				return;
			}
		}
		if (AgentDebug)
		{
			Log.Write("Custom agent report from \"" + name + "\" ignored: not on the list, or agents are off");
		}
	}

	private void SyncAgents(double seconds)
	{
		if (!_settings.AgentsEnabled)
		{
			_agentSignals.Clear();
			_agentsUnseen.Clear();
			if (_agentBoard.Sessions.Count > 0)
			{
				_agentBoard = AgentBoard.Empty;
			}
			CloseAgentSession();
			return;
		}
		DateTimeOffset now = DateTimeOffset.Now;
		AgentBoard agentBoard = _agentBoard;
		AgentSignal result;
		while (_agentSignals.TryDequeue(out result))
		{
			_agentBoard = _agentBoard.Apply(result, now);
		}
		if (seconds >= _nextAgentTickAt)
		{
			_nextAgentTickAt = seconds + 1.0;
			_agentBoard = _agentBoard.Tick(now);
		}
		if (agentBoard != _agentBoard)
		{
			AnnounceAgentChanges(agentBoard, _agentBoard);
		}
		RefreshOpenAgent(seconds);
		RefreshAgentNames(seconds);
	}

	private void AnnounceAgentChanges(AgentBoard before, AgentBoard after)
	{
		_agentsUnseen.RemoveWhere((string key) => !after.Sessions.Any((AgentSession s) => s.Key == key));
		foreach (AgentSession session in after.Sessions)
		{
			AgentSession agentSession = before.Sessions.FirstOrDefault((AgentSession s) => s.Agent == session.Agent && s.SessionId == session.SessionId);
			if ((object)agentSession != null && agentSession.State == session.State)
			{
				continue;
			}
			(AgentKind, string)? agentOpenKey = _agentOpenKey;
			int num;
			if (agentOpenKey.HasValue)
			{
				(AgentKind, string) valueOrDefault = agentOpenKey.GetValueOrDefault();
				if (valueOrDefault.Item1 == session.Agent)
				{
					num = ((valueOrDefault.Item2 == session.SessionId) ? 1 : 0);
					goto IL_00cf;
				}
			}
			num = 0;
			goto IL_00cf;
			IL_00cf:
			bool flag = (byte)num != 0;
			bool flag2 = session.State == AgentState.Done;
			if (flag2)
			{
				bool flag3;
				switch (agentSession?.State)
				{
				case AgentState.Listening:
				case AgentState.Done:
					flag3 = true;
					break;
				default:
					flag3 = false;
					break;
				}
				flag2 = !flag3;
			}
			if (flag2 && !flag)
			{
				_agentsUnseen.Add(session.Key);
			}
			else
			{
				AgentState state = session.State;
				if (((uint)(state - 1) <= 1u || state == AgentState.Error) ? true : false)
				{
					_agentsUnseen.Remove(session.Key);
				}
			}
			string text = IslandRenderer.AgentName(session);
			string text2 = ((session.Project.Length > 0) ? session.Project : text);
			int? pid = session.Pid;
			object obj;
			if (pid.HasValue)
			{
				int p = pid.GetValueOrDefault();
				obj = (Action)delegate
				{
					TerminalFinder.Focus(p);
				};
			}
			else
			{
				obj = null;
			}
			Action onClick = (Action)obj;
			switch (session.State)
			{
			case AgentState.Waiting:
				ShowNotice(Loc.T("{0} needs you", text), (session.Detail.Length > 0) ? (text2 + " · " + session.Detail) : text2, onClick, _metrics.NotificationSeconds + 3f, NoticeGlyph.Script);
				break;
			case AgentState.Done:
				if (_settings.AgentsNotifyDone && (object)agentSession != null && agentSession.State == AgentState.Working)
				{
					ShowNotice(Loc.T("{0} finished", text), text2, onClick, 0f, NoticeGlyph.Script);
				}
				break;
			case AgentState.Error:
				ShowNotice(Loc.T("{0} stopped", text), (session.Detail.Length > 0) ? (text2 + " · " + session.Detail) : text2, onClick, 0f, NoticeGlyph.Warning);
				break;
			}
		}
	}

	private void OnAgentHit(IslandHost host, Hit hit)
	{
		if (DemoHud == "agents")
		{
			return;
		}
		switch (hit.Kind)
		{
		case IslandHit.AgentPill:
		{
			AgentSession lead = _agentBoard.Lead;
			if ((object)lead != null)
			{
				OpenAgentSession(lead);
			}
			host.Model.SetPanel(CardPanel.Agents);
			host.ForceOpen(open: true, _clock.Elapsed.TotalSeconds);
			break;
		}
		case IslandHit.AgentRow:
		{
			IReadOnlyList<AgentSession> ordered = _agentsSeen.Ordered;
			if (hit.Index < ordered.Count)
			{
				OpenAgentSession(ordered[hit.Index]);
			}
			break;
		}
		case IslandHit.AgentBack:
			CloseAgentSession();
			break;
		case IslandHit.AgentReply:
			ReplyToAgent();
			break;
		case IslandHit.AgentStop:
			StopAgent();
			break;
		case IslandHit.AgentNew:
			NewAgentConversation();
			break;
		case IslandHit.AgentTerminal:
		{
			int? num = _agentOpen?.Pid;
			if (num.HasValue)
			{
				int valueOrDefault = num.GetValueOrDefault();
				if (!TerminalFinder.Focus(valueOrDefault))
				{
					ShowNotice(Loc.T("Could not find its window"), Loc.T("The terminal it runs in may have closed."), null, 0f, NoticeGlyph.Script);
				}
			}
			break;
		}
		case IslandHit.AgentsClear:
			_agentBoard = _agentBoard.ForgetIdle();
			_agentsUnseen.Clear();
			break;
		}
	}

	private AgentsPanelState DemoAgentsPanel()
	{
		DateTimeOffset now = DateTimeOffset.Now;
		if (_demoAgentBoard == null)
		{
			_demoAgentBoard = AgentBoard.Empty.Apply(new AgentSignal(AgentKind.Hermes, "d", "C:\\code\\docs", AgentSignalKind.Start, "", null, "demo-4"), now.AddMinutes(-26.0)).Apply(new AgentSignal(AgentKind.Claude, "c", "C:\\code\\api", AgentSignalKind.Done, "", null, "demo-3"), now.AddSeconds(-3.0)).Apply(new AgentSignal(AgentKind.Codex, "b", "C:\\code\\storefront", AgentSignalKind.Waiting, "Allow Bash?", null, "demo-2"), now.AddSeconds(-48.0))
				.Apply(new AgentSignal(AgentKind.Claude, "a", "C:\\code\\moku", AgentSignalKind.Tool, "Editing IslandRenderer.Agents.cs", null, "demo-1"), now.AddMinutes(-4.0).AddSeconds(-12.0));
		}
		AgentBoard? demoAgentBoard = _demoAgentBoard;
		DateTimeOffset now2 = now;
		IReadOnlyDictionary<string, string> demoAgentNames = DemoAgentNames;
		IReadOnlyCollection<string> unseen = new global::_003C_003Ez__ReadOnlySingleElementList<string>("Claude:c");
		AgentsPanelState agentsPanelState = new AgentsPanelState(demoAgentBoard, now2, Connected: true, null, null, null, demoAgentNames, "", unseen);
		if (!DemoAgentOpen)
		{
			return agentsPanelState;
		}
		AgentSession open = _demoAgentBoard.Sessions.First((AgentSession s) => s.SessionId == "a");
		AgentSummary summary = new AgentSummary("Redesign the agents tab", "Make the agents tab easy to read at a glance", "Each session is a card now: the agent's mark with a ring that moves while it works, and what it is doing as an icon. Next, the steps beside the reply.", new AgentActivity(new global::_003C_003Ez__ReadOnlyArray<string>(new string[2] { "IslandRenderer.Agents.cs", "AgentTool.cs" }), 3, 9, 2, 0, 1), "", new global::_003C_003Ez__ReadOnlyArray<AgentStep>(new AgentStep[6]
		{
			new AgentStep(AgentToolKind.Reading, "IslandRenderer.Agents.cs"),
			new AgentStep(AgentToolKind.Searching, "DrawAgentRow"),
			new AgentStep(AgentToolKind.Planning, ""),
			new AgentStep(AgentToolKind.Command, "Run the tests"),
			new AgentStep(AgentToolKind.Editing, "AgentTool.cs"),
			new AgentStep(AgentToolKind.Editing, "IslandRenderer.Agents.cs")
		}), 3, 5);
		return agentsPanelState with
		{
			Open = open,
			Summary = summary,
			CanType = true
		};
	}

	private void StartCaptureGallery()
	{
		_gallery.Changed += delegate
		{
			_needsRedraw = true;
			Wake();
		};
		_shelfThumbnails.Changed += delegate
		{
			_needsRedraw = true;
			Wake();
		};
		_gallery.ItemsChanged += delegate
		{
			OnLoop(delegate
			{
				foreach (IslandHost host in _hosts)
				{
					CaptureKind? captures = host.Model.Captures;
					if (captures.HasValue)
					{
						CaptureKind valueOrDefault = captures.GetValueOrDefault();
						host.Model.CapturesChanged(_gallery.Items(valueOrDefault).Count, host.Renderer.CaptureGridMax);
					}
				}
			});
		};
		_gallery.Start();
	}

	private bool OnCaptureRightClick(IslandHost host)
	{
		CaptureKind? captures = host.Model.Captures;
		if (captures.HasValue)
		{
			CaptureKind valueOrDefault = captures.GetValueOrDefault();
			Hit hit = host.HitUnderCursor();
			if (hit.Kind == IslandHit.CaptureCard)
			{
				int count = _gallery.Items(valueOrDefault).Count;
				if (hit.Index >= count)
				{
					return false;
				}
				host.Model.FocusCapture(hit.Index, count);
				host.Model.ShowCaptureActions(hit.Index);
				_needsRedraw = true;
				Wake();
				return true;
			}
		}
		return false;
	}

	private bool ShowRecordings(IslandHost host)
	{
		if (host.Model.OverlayActive || _license.IsLocked || !host.Model.IsPanelAvailable(CardPanel.Launcher))
		{
			return false;
		}
		host.Model.SetPanel(CardPanel.Launcher);
		host.Model.ShowCaptures(CaptureKind.Recording);
		if (!host.Hovered)
		{
			host.ForceOpen(open: true, _clock.Elapsed.TotalSeconds);
		}
		_needsRedraw = true;
		Wake();
		return true;
	}

	private void OpenCaptures(IslandHost host, CaptureKind kind)
	{
		if (kind == CaptureKind.Recording && _recorder.IsRecording)
		{
			ToggleScreenRecording();
		}
		else
		{
			host.Model.ShowCaptures(kind);
		}
	}

	private void OnCaptureHit(IslandHost host, Hit hit)
	{
		IslandModel model = host.Model;
		CaptureKind? captures = model.Captures;
		if (!captures.HasValue)
		{
			return;
		}
		CaptureKind valueOrDefault = captures.GetValueOrDefault();
		IReadOnlyList<CaptureItem> readOnlyList = _gallery.Items(valueOrDefault);
		switch (hit.Kind)
		{
		case IslandHit.CaptureBack:
			model.CloseCaptures();
			_captureWheel = 0;
			break;
		case IslandHit.CaptureTab:
			model.ShowCaptures((CaptureKind)hit.Index);
			break;
		case IslandHit.CaptureGridToggle:
			model.ToggleCaptureGrid();
			break;
		case IslandHit.CaptureCard:
			if (hit.Index < readOnlyList.Count)
			{
				bool num2 = model.CaptureSelected == hit.Index;
				model.FocusCapture(hit.Index, readOnlyList.Count);
				if (num2)
				{
					model.SelectCapture(-1);
				}
				else
				{
					model.ShowCaptureActions(hit.Index);
				}
			}
			break;
		case IslandHit.CapturePrevious:
		case IslandHit.CaptureNext:
		{
			int num = ((hit.Kind == IslandHit.CaptureNext) ? 1 : (-1));
			if (model.CaptureGrid)
			{
				model.ScrollCaptureGrid(model.CaptureGridTarget + (float)num * host.Renderer.CaptureGridRow, host.Renderer.CaptureGridMax);
			}
			else
			{
				model.FocusCapture(model.CaptureFocus + num, readOnlyList.Count);
			}
			break;
		}
		case IslandHit.CaptureFolder:
			if (hit.Index < 0)
			{
				ShowInFolder((readOnlyList.Count > 0) ? readOnlyList[0].Path : null, valueOrDefault);
				break;
			}
			goto case IslandHit.CaptureCopy;
		case IslandHit.CaptureCopy:
		case IslandHit.CaptureOpen:
			if (model.CaptureSelected >= 0 && model.CaptureSelected < readOnlyList.Count)
			{
				CaptureItem captureItem = readOnlyList[model.CaptureSelected];
				model.SelectCapture(-1);
				if (hit.Kind == IslandHit.CaptureCopy)
				{
					CopyCapture(captureItem);
				}
				else if (hit.Kind == IslandHit.CaptureFolder)
				{
					ShowInFolder(captureItem.Path, valueOrDefault);
				}
				else
				{
					OpenFile(captureItem.Path);
				}
			}
			break;
		case IslandHit.CaptureTake:
			TakeCapture(host, valueOrDefault);
			break;
		}
		_needsRedraw = true;
	}

	private void TakeCapture(IslandHost host, CaptureKind kind)
	{
		switch (kind)
		{
		case CaptureKind.Screenshot:
			TakeScreenshot();
			return;
		case CaptureKind.Snip:
			RequestShot(CaptureKind.Snip);
			return;
		}
		if (!_recorder.IsRecording)
		{
			host.CloseCard();
		}
		ToggleScreenRecording();
	}

	private void ScrollCaptures(IslandHost host, CaptureKind kind, int delta)
	{
		_captureWheel += delta;
		if (Math.Abs(_captureWheel) >= 120)
		{
			int num = _captureWheel / 120;
			_captureWheel -= num * 120;
			IslandModel model = host.Model;
			if (model.CaptureGrid)
			{
				model.ScrollCaptureGrid(model.CaptureGridTarget - (float)num * host.Renderer.CaptureGridRow, host.Renderer.CaptureGridMax);
			}
			else
			{
				model.FocusCapture(model.CaptureFocus - num, _gallery.Items(kind).Count);
			}
		}
	}

	private void CopyCapture(CaptureItem item)
	{
		UiThread.Post(delegate
		{
			Exception ex2 = default(Exception);
			try
			{
				DataObject dataObject = new DataObject();
				dataObject.SetFileDropList(new StringCollection { item.Path });
				if (!item.IsVideo)
				{
					BitmapImage bitmapImage = new BitmapImage();
					bitmapImage.BeginInit();
					bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
					bitmapImage.UriSource = new Uri(item.Path);
					bitmapImage.EndInit();
					bitmapImage.Freeze();
					dataObject.SetImage(bitmapImage);
				}
				Clipboard.SetDataObject(dataObject, copy: true);
				OnLoop(delegate
				{
					ShowNotice(Loc.T("Copied"), Path.GetFileName(item.Path), null, 0f, NoticeGlyph.Camera);
				});
			}
			catch (Exception ex) when (((Func<bool>)delegate
			{
				// Could not convert BlockContainer to single expression
				ex2 = ex;
				return ((ex2 is COMException || ex2 is IOException || ex2 is NotSupportedException || ex2 is UriFormatException) ? 1 : 0) != 0;
			}).Invoke())
			{
				Log.Write("Copy capture: " + ex2.Message);
				OnLoop(delegate
				{
					ShowNotice(Loc.T("Could not copy"), ex2.Message, null, 0f, NoticeGlyph.Warning);
				});
			}
		});
	}

	private static void ShowInFolder(string? path, CaptureKind kind)
	{
		try
		{
			using ((path != null && File.Exists(path)) ? Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"")
			{
				UseShellExecute = true
			}) : Process.Start(new ProcessStartInfo((kind == CaptureKind.Recording) ? CaptureGallery.RecordingFolder : CaptureGallery.ScreenshotFolder)
			{
				UseShellExecute = true
			}))
			{
			}
		}
		catch (Exception ex) when (((ex is Win32Exception || ex is InvalidOperationException) ? 1 : 0) != 0)
		{
			Log.Write("Show in folder: " + ex.Message);
		}
	}

	private ChatDrawer CreateChatDrawer()
	{
		ChatDrawer chatDrawer = new ChatDrawer(() => new ChatView(_chat.Messages, _chat.Twitch, _chat.YouTube));
		chatDrawer.SetLook(_chatLook);
		chatDrawer.SetSavedPlace(_chatPlace);
		chatDrawer.Changed += Wake;
		chatDrawer.Placed += delegate(RECT rect)
		{
			string bounds = $"{rect.Left},{rect.Top},{rect.Width},{rect.Height}";
			_settingsEdits.Enqueue((Settings s) => s with
			{
				ChatBounds = bounds
			});
			Wake();
		};
		return chatDrawer;
	}

	private static bool ChatConfigured(Settings s)
	{
		if (s.ChatTwitch.Trim().Length <= 0)
		{
			return s.ChatYouTube.Trim().Length > 0;
		}
		return true;
	}

	private static bool ChatRunning(Settings s)
	{
		if (s.ChatOverlay)
		{
			return ChatConfigured(s);
		}
		return false;
	}

	private static bool NewChannel(string before, string after)
	{
		if (after.Trim().Length > 0)
		{
			return !string.Equals(before.Trim(), after.Trim(), StringComparison.OrdinalIgnoreCase);
		}
		return false;
	}

	private ChatPanelState ChatPanel()
	{
		bool flag = ChatRunning(_settings);
		string[] status = (flag ? new string[2]
		{
			ChatService.Describe(_chat.Twitch),
			ChatService.Describe(_chat.YouTube)
		}.Where((string line) => line.Length > 0).ToArray() : Array.Empty<string>());
		return new ChatPanelState(flag, _chatDrawerInstance?.IsOpen ?? false, status);
	}

	private void ToggleChatOverlay()
	{
		_settingsEdits.Enqueue((Settings s) => s with
		{
			ChatOverlay = !s.ChatOverlay
		});
		Wake();
	}

	private void StartChat()
	{
		_chat.Changed += delegate
		{
			_chatDrawerInstance?.Refresh();
		};
		_chat.Received += OnChatReceived;
	}

	private void ApplyChatSettings(Settings s, Settings? previous)
	{
		bool flag = ChatRunning(s) && !_license.IsLocked;
		_chat.Configure(flag ? s.ChatTwitch : "", flag ? s.ChatYouTube : "");
		_chatLook = new ChatLook(ParseColor(s.ChatBackground, ChatLook.Default.Background), (byte)Math.Round((double)Math.Clamp(s.ChatOpacity, 0, 100) * 2.55), ParseColor(s.ChatTextColor, ChatLook.Default.Text), Math.Clamp(s.ChatTextSize, 10, 28), Theme.Resolve(s.Surface, s.Accent).Accent, DrawerRadius(_settings, 0.6f));
		_chatPlace = ParseBounds(s.ChatBounds);
		ChatDrawer chatDrawerInstance = _chatDrawerInstance;
		if (chatDrawerInstance != null)
		{
			chatDrawerInstance.SetLook(_chatLook);
			chatDrawerInstance.SetSavedPlace(_chatPlace);
			if ((object)previous != null && ChatRunning(previous) && !flag && chatDrawerInstance.IsOpen)
			{
				chatDrawerInstance.Hide();
			}
		}
		if ((object)previous != null && flag && (!ChatRunning(previous) || NewChannel(previous.ChatTwitch, s.ChatTwitch) || NewChannel(previous.ChatYouTube, s.ChatYouTube)))
		{
			ChatDrawer? chatDrawerInstance2 = _chatDrawerInstance;
			if (chatDrawerInstance2 == null || !chatDrawerInstance2.IsOpen)
			{
				ChatDrawer.Open(Primary.IslandScreenRect());
			}
		}
	}

	private void ToggleChatDrawer()
	{
		ChatDrawer.Toggle(Primary.IslandScreenRect());
	}

	private void OnChatReceived(ChatMessage message)
	{
		if (_settings.ChatPopups)
		{
			ChatDrawer? chatDrawerInstance = _chatDrawerInstance;
			if (chatDrawerInstance == null || !chatDrawerInstance.IsOpen)
			{
				Interlocked.Exchange(ref _chatPopup, message);
				Wake();
			}
		}
	}

	private void SyncChat(double seconds)
	{
		bool chatLive = ChatRunning(_settings);
		foreach (IslandHost host in _hosts)
		{
			host.Renderer.ChatDrawerOpen = _chatDrawerInstance?.IsOpen ?? false;
			host.Renderer.ChatLive = chatLive;
		}
		if ((object)Volatile.Read(in _chatPopup) == null)
		{
			return;
		}
		bool flag = _hudUntil > seconds && (_hudKind != HudKind.Notification || (object)_hudNotification != _chatPopupItem);
		double num = Math.Max(_nextChatPopupAt, flag ? _hudUntil : 0.0);
		if (seconds < num)
		{
			if (Interlocked.Exchange(ref _chatWakeScheduled, 1) == 0)
			{
				Task.Delay(TimeSpan.FromSeconds(num - seconds + 0.05)).ContinueWith(delegate
				{
					Volatile.Write(ref _chatWakeScheduled, 0);
					Wake();
				});
			}
			return;
		}
		ChatMessage chatMessage = Interlocked.Exchange(ref _chatPopup, null);
		if ((object)chatMessage != null)
		{
			ChatDrawer? chatDrawerInstance = _chatDrawerInstance;
			if (chatDrawerInstance == null || !chatDrawerInstance.IsOpen)
			{
				_nextChatPopupAt = seconds + 2.5;
				string appName = ((chatMessage.Platform == ChatPlatform.Twitch) ? "Twitch" : "YouTube");
				string body = ((chatMessage.Amount.Length > 0) ? (chatMessage.Amount + " · " + chatMessage.Text) : chatMessage.Text);
				SetHudNotice(_chatPopupItem = new NotificationItem(0u, appName, "", chatMessage.Author, body, ChatLogo(chatMessage.Platform), NoticeGlyph.Message), ToggleChatDrawer);
				// Live chat keeps moving: its own 4 s floor rather than the Notification time setting.
				ShowHud(HudKind.Notification, NoticeDuration.ForText(chatMessage.Author, body, 4f));
			}
		}
	}

	private static SKImage ChatLogo(ChatPlatform platform)
	{
		if (ChatLogos.TryGetValue(platform, out SKImage value))
		{
			return value;
		}
		using SKSurface sKSurface = SKSurface.Create(new SKImageInfo(64, 64, SKColorType.Rgba8888, SKAlphaType.Premul));
		sKSurface.Canvas.Clear(SKColors.Transparent);
		Moku.Services.ChatDrawer.DrawLogo(sKSurface.Canvas, platform, SKRect.Create(4f, 4f, 56f, 56f));
		value = sKSurface.Snapshot();
		ChatLogos[platform] = value;
		return value;
	}

	private static SKColor ParseColor(string hex, SKColor fallback)
	{
		if (!SKColor.TryParse(hex.Trim(), out var color))
		{
			return fallback;
		}
		return color.WithAlpha(byte.MaxValue);
	}

	private static RECT? ParseBounds(string text)
	{
		string[] array = text.Split(',');
		if (array.Length != 4 || !array.All((string p) => int.TryParse(p, NumberStyles.Integer, CultureInfo.InvariantCulture, out var _)))
		{
			return null;
		}
		int[] array2 = array.Select((string p) => int.Parse(p, CultureInfo.InvariantCulture)).ToArray();
		int num = array2[2];
		bool flag = ((num < 100 || num > 16000) ? true : false);
		bool flag2 = flag;
		if (!flag2)
		{
			int num2 = array2[3];
			bool flag3 = ((num2 < 80 || num2 > 16000) ? true : false);
			flag2 = flag3;
		}
		if (flag2 || Math.Abs(array2[0]) > 64000 || Math.Abs(array2[1]) > 64000)
		{
			return null;
		}
		RECT value = default(RECT);
		value.Left = array2[0];
		value.Top = array2[1];
		value.Right = array2[0] + array2[2];
		value.Bottom = array2[1] + array2[3];
		return value;
	}

	private void SeedChatDemo()
	{
		DateTimeOffset now = DateTimeOffset.Now;
		_chat.Seed(new global::_003C_003Ez__ReadOnlyArray<ChatMessage>(new ChatMessage[7]
		{
			new ChatMessage(ChatPlatform.Twitch, "d1", "PixelPilot", "that clutch was insane \ud83d\udd25", 2003199u, now),
			new ChatMessage(ChatPlatform.YouTube, "d2", "@maya.plays", "hi from Mumbai! loving the stream", 0u, now),
			new ChatMessage(ChatPlatform.Twitch, "d3", "gg_andrew", "Cheer100 first time catching you live", 16744272u, now, "100 bits"),
			new ChatMessage(ChatPlatform.YouTube, "d4", "@techtalks", "what settings are you running for this? the game looks so smooth on your setup", 0u, now),
			new ChatMessage(ChatPlatform.YouTube, "d5", "@rohan_k", "keep it up bro", 0u, now, "₹199.00"),
			new ChatMessage(ChatPlatform.Twitch, "d6", "LurkerLuna", "LUL", 10145074u, now),
			new ChatMessage(ChatPlatform.Twitch, "d7", "NightOwl", "नमस\u094dत\u0947 everyone \ud83d\udc4b", 14315734u, now)
		}));
	}

	private void StartChatDemo(bool openDrawer)
	{
		_chat.Seed(Array.Empty<ChatMessage>());
		ChatMessage[] script = new ChatMessage[12]
		{
			new ChatMessage(ChatPlatform.Twitch, "s1", "PixelPilot", "that clutch was insane \ud83d\udd25", 2003199u, default(DateTimeOffset)),
			new ChatMessage(ChatPlatform.YouTube, "s2", "@maya.plays", "hi from Mumbai! loving the stream", 0u, default(DateTimeOffset)),
			new ChatMessage(ChatPlatform.Twitch, "s3", "gg_andrew", "first time catching you live", 16744272u, default(DateTimeOffset), "100 bits"),
			new ChatMessage(ChatPlatform.YouTube, "s4", "@rohan_k", "keep it up bro", 0u, default(DateTimeOffset), "₹199.00"),
			new ChatMessage(ChatPlatform.Twitch, "s5", "LurkerLuna", "that notch is so clean", 10145074u, default(DateTimeOffset)),
			new ChatMessage(ChatPlatform.YouTube, "s6", "@techtalks", "what settings are you running?", 0u, default(DateTimeOffset)),
			new ChatMessage(ChatPlatform.Twitch, "s7", "NightOwl", "नमस\u094dत\u0947 everyone \ud83d\udc4b", 14315734u, default(DateTimeOffset)),
			new ChatMessage(ChatPlatform.Twitch, "s8", "SkyHopper", "one more round!", 52945u, default(DateTimeOffset)),
			new ChatMessage(ChatPlatform.YouTube, "s9", "@lena.draws", "the chat in the corner is genius", 0u, default(DateTimeOffset)),
			new ChatMessage(ChatPlatform.Twitch, "s10", "BitRunner", "GG", 16766720u, default(DateTimeOffset)),
			new ChatMessage(ChatPlatform.YouTube, "s11", "@arjun.live", "watching from Delhi ❤\ufe0f", 0u, default(DateTimeOffset)),
			new ChatMessage(ChatPlatform.Twitch, "s12", "cozycoder", "how do you get the chat like that?", 16738740u, default(DateTimeOffset))
		};
		int index = 0;
		Timer feed = null;
		feed = new Timer(delegate
		{
			if (index >= script.Length)
			{
				feed?.Dispose();
			}
			else
			{
				ChatService chat = _chat;
				ChatMessage[] array = script;
				int num = index++;
				chat.Inject(array[num]with
				{
					At = DateTimeOffset.Now
				});
			}
		}, null, 1800, 1300);
		lock (_timers)
		{
			_timers.Add(feed);
		}
		if (openDrawer)
		{
			After(1500, delegate
			{
				OnLoop(delegate
				{
					ForEachModel(delegate(IslandModel m)
					{
						m.ChatEnabled = true;
					});
					ToggleChatDrawer();
				});
			});
			return;
		}
		OnLoop(delegate
		{
			ForEachModel(delegate(IslandModel m)
			{
				m.ChatEnabled = true;
			});
		});
	}

	private void DisposeChat()
	{
		_chatDrawerInstance?.Dispose();
		_chat.Dispose();
	}

	private static Settings LoadSettingsAndLanguage()
	{
		Settings settings = SurfaceTrial.Recover(Settings.Load());
		// The MOKU_DEMO_* overrides are for screenshots and tests, which run on a data folder of
		// their own (MOKU_DATA_DIR); they never touch someone's real settings, which would keep them.
		if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MOKU_DATA_DIR")))
		{
			Loc.Apply(settings.Language);
			return settings;
		}
		if (Enum.TryParse<IslandPosition>(Environment.GetEnvironmentVariable("MOKU_DEMO_POSITION"), ignoreCase: true, out var result))
		{
			settings = settings with
			{
				Position = result,
				EdgeMargin = 220
			};
		}
		string environmentVariable = Environment.GetEnvironmentVariable("MOKU_DEMO_SURFACE");
		if (environmentVariable != null && environmentVariable.Length > 0)
		{
			settings = settings with
			{
				Surface = environmentVariable,
				Accent = (Theme.MatchingAccent(environmentVariable) ?? settings.Accent)
			};
		}
		if (Environment.GetEnvironmentVariable("MOKU_DEMO_STRIP_EVERYWHERE") == "1")
		{
			settings = settings with
			{
				GamerOverlay = true,
				GameStripEverywhere = true
			};
		}
		string environmentVariable2 = Environment.GetEnvironmentVariable("MOKU_DEMO_BAR");
		if (environmentVariable2 != null && environmentVariable2.Length > 0)
		{
			settings = settings with
			{
				ProgressBar = environmentVariable2
			};
		}
		Loc.Apply(settings.Language);
		return settings;
	}

	private int _loopThreadId;

	private double _lastDeckReadingAt = -10.0;

	private Func<CaptureKind, IReadOnlyList<CaptureItem>>? _galleryItemsFn;

	private Func<string, SKImage?>? _galleryThumbFn;

	private Func<string, SKImage?>? _shelfThumbFn;

	private void OnLoop(Action action)
	{
		_loopWork.Enqueue(action);
		Wake();
	}

	private void ApplyAccessibility(IslandHost host)
	{
		host.Renderer.HighContrast = AccessibilityPrefs.Resolve(_settings.HigherContrast, WindowsAccessibility.HighContrast());
		bool flag = AccessibilityPrefs.Resolve(_settings.ReduceMotion, WindowsAccessibility.AnimationsOff());
		host.Model.ReduceMotion = flag;
		host.Renderer.ReduceMotion = flag || _profile.StillDecor;
		LiquidMorph.Enabled = !flag;
		host.NeedsRedraw = true;
	}

	private void OnWindowsPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
	{
		UserPreferenceCategory category = e.Category;
		bool flag = ((category == UserPreferenceCategory.General || category == UserPreferenceCategory.Locale) ? true : false);
		bool timeFormatChanged = flag;
		OnLoop(delegate
		{
			if (timeFormatChanged)
			{
				CultureInfo.CurrentCulture.ClearCachedData();
				foreach (IslandHost host in _hosts)
				{
					host.Model.SetOverlayWidth(OverlayWidth(_settings, host));
				}
			}
			foreach (IslandHost host2 in _hosts)
			{
				ApplyAccessibility(host2);
			}
			TextPixels.Refresh();
			_needsRedraw = true;
		});
	}

	private static float OverlayWidth(Settings s, IslandHost host)
	{
		float num = OverlayLayout.Width(s.OverlayItems, cpuTemperature: false, gpuTemperature: false, bars: s.OverlayBars, twelveHourClock: !ClockFormat.Is24Hour(ClockFormat.Mode, CultureInfo.CurrentCulture));
		if (!(host.MaxStripWidth > 0f))
		{
			return num;
		}
		return Math.Min(host.MaxStripWidth, num);
	}

	private void SetHudNotice(NotificationItem item, Action? onClick, bool stacks = false)
	{
		_pendingNotices.Enqueue(new HudNotice(item, onClick, stacks));
	}

	public App()
	{
		_obs = new ObsService(() => _clock.Elapsed.TotalSeconds);
		_exports = new ExportService(_clock);
		_recorder = new ScreenRecorder(() => _clock.Elapsed.TotalSeconds);
		_store = new StoreLicenseService(OnLoop);
	}

	public int Run()
	{
		if (DemoHud == null && DemoMixer)
		{
			DemoHud = "mixer";
		}
		BuildHosts();
		IslandHost primary = Primary;
		Log.Write($"Moku started on {primary.Gpu.AdapterName}, {_hosts.Count} island(s)");
		_tray.Add(primary.Window.Handle, "Moku", primary.Window.Dpi);
		primary.Window.TrayMessage += OnTrayMessage;
		primary.Window.TaskbarCreated += _tray.Restore;
		primary.Window.DpiChanged += delegate
		{
			_displayChanged = true;
			_displayRetryAt = 0.0;
			Wake();
		};
		primary.Window.DisplayChanged += delegate
		{
			_displayChanged = true;
			_displayRetryAt = 0.0;
			Wake();
		};
		primary.Window.WallpaperChanged += WallpaperBackdrop.Invalidate;
		primary.Window.Closed += delegate
		{
			_running = false;
		};
		primary.Window.PowerChanged += _power.Refresh;
		primary.Window.SessionEnding += SurfaceTrial.CleanExit;
		primary.Window.SessionEnding += CrashTrail.CleanExit;
		primary.Window.SessionEnding += delegate
		{
			_taskbar.Restore();
		};
		primary.Window.SessionEnding += delegate
		{
			_bar?.ReleaseRoom();
		};
		_media.Changed += Wake;
		_media.StartAsync();
		if (LowEnd)
		{
			Log.Write($"Low-end PC ({Environment.ProcessorCount} logical processors, {(double)GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1073741824.0:0.0} GB): lighter background work");
			DesktopBackdrop.BudgetScale = 0.5;
		}
		After(LowEnd ? 60000 : 8000, delegate
		{
			FpsService.CheckGroupInBackground();
			StartupRegistration.RefreshInBackground();
			OnLoop(delegate
			{
				SettingsWindow.WarmUp(_settings, BuildSettingsContext(), OnSettingsEdited);
			});
			SettingsWindow.Released += delegate
			{
				_trimSoon = true;
				if (WarmUpDebug)
				{
					Log.Write("Memory: Settings let go; a sweep at the next quiet moment");
				}
				Wake();
			};
		});
		_audio.Changed += delegate
		{
			OnLoop(OnVolumeChanged);
		};
		_audio.DefaultDeviceChanged += delegate
		{
			_rebindAudio = true;
			_nextOutputCheckAt = 0.0;
			Wake();
		};
		_audio.Start();
		_audioMixer.Changed += Wake;
		_power.Changed += OnPowerEvent;
		_brightness.Changed += delegate
		{
			OnLoop(delegate
			{
				if (_settings.ShowBrightnessHud && !ControlsOpen)
				{
					ShowHud(HudKind.Brightness, _metrics.HudSeconds);
				}
			});
		};
		_brightness.UseScreen(Win32.MonitorDevice(Primary.Monitor));
		_brightness.Start();
		_bluetooth.Changed += delegate(BluetoothEvent evt, BluetoothDeviceInfo device)
		{
			OnLoop(delegate
			{
				OnBluetoothEvent(evt, device);
			});
		};
		_bluetooth.Start();
		_radio.Changed += Wake;
		_radio.Start();
		_wifi.Changed += Wake;
		_wifi.Start();
		RefreshHeadsetBadge();
		_notifications.Arrived += OnNotification;
		_notifications.StartAsync();
		if (_settings.ReplaceVolumeFlyout)
		{
			_osd.Apply();
		}
		primary.Window.TaskbarCreated += delegate
		{
			if (_settings.ReplaceVolumeFlyout && !_license.IsLocked)
			{
				_osd.Apply();
			}
		};
		TaskbarControl.RecoverFromLastRun();
		SyncTaskbar();
		_shelf.Attach(primary.Window.Handle);
		_shelf.Changed += Wake;
		_shelf.Changed += delegate
		{
			_shelfSelection = _shelfSelection.Keep(ShelfPaths());
		};
		_shelf.DragHover += OnShelfDragHover;
		_shelf.Added += OnShelfDropped;
		_shelf.Added += TipAfterShelfDrop;
		_clipboard.Attach(primary.Window, OnLoop);
		_clipboard.Changed += Wake;
		_clipboard.Changed += SnapshotPhoneClips;
		_clipboard.Added += delegate
		{
			_clipboardScroll = 0f;
			TipAfterCopy();
		};
		_clipboard.KeepFor = TimeSpan.FromHours(Math.Clamp(_settings.ClipboardKeepHours, 1, 720));
		_clipboard.Capacity = Math.Clamp(_settings.ClipboardHistorySize, 3, 50);
		if (_settings.ClipboardEnabled)
		{
			_clipboard.Load();
		}
		_notices.Added += delegate
		{
			_noticesScroll = 0f;
		};
		_notices.Changed += Wake;
		_webPlayer.Changed += Wake;
		_webPlayer.ExtensionsEdited += delegate(IReadOnlyList<BrowserExtension> list)
		{
			_settingsEdits.Enqueue((Settings s) => s with
			{
				WebExtensions = list
			});
			Wake();
		};
		_webPlayer.ManageExtensionsRequested += delegate
		{
			OpenSettingsAt("Panels", "Extensions");
		};
		_webPlayer.IsSaved = (string url) => WebAddress.IsSaved(url, _settings.WebPins.Select((WebPin p) => p.Url), WebPlayer.BuiltIn.Select((WebSite b) => b.Url));
		_webPlayer.Pinned += delegate(string name, string url, string icon)
		{
			_settingsEdits.Enqueue((Settings s) => s with
			{
				WebPins = [.. s.WebPins.Where((WebPin p) => p.Url != url), new WebPin(name, url, icon)]
			});
			Wake();
		};
		_hotkeys.Attach(primary.Window);
		_hotkeys.Triggered += OnHotkey;
		_calendar.Changed += Wake;
		_weather.Changed += Wake;
		_pinger.Changed += Wake;
		_siteChecker.Changed += delegate
		{
			RefreshDesktopTile(WidgetTiles.Website);
			Wake();
		};
		_rates.Changed += delegate
		{
			RefreshDesktopTile(WidgetTiles.Currency);
			Wake();
		};
		_lyrics.Changed += Wake;
		SystemEvents.UserPreferenceChanged += OnWindowsPreferenceChanged;
		_mic.Changed += OnMicChanged;
		_mic.DefaultDeviceChanged += delegate
		{
			_rebindMic = true;
			Wake();
		};
		_mic.RefreshNeeded += delegate
		{
			_refreshMic = true;
			Wake();
		};
		_mic.MemoryChanged += delegate(MicMuteMemory memory)
		{
			_settingsEdits.Enqueue((Settings s) => s with
			{
				MicSwitchMuted = memory.Muted,
				MicSwitchIds = memory.Ids
			});
			Wake();
		};
		_mic.Start(new MicMuteMemory(_settings.MicSwitchMuted, _settings.MicSwitchIds));
		_lastMicMuted = _mic.Snapshot.Muted;
		_privacy.Changed += Wake;
		_privacy.Start();
		_privacy.SetMicrophone(_mic.Snapshot.InUse, _mic.Users);
		_downloads.Changed += Wake;
		_downloads.Completed += OnDownloadCompleted;
		_downloads.Start();
		_camera.Changed += Wake;
		_share.Attach(primary.Window.Handle);
		foreach (IslandHost host in _hosts)
		{
			host.Renderer.ShareEnabled = _share.IsAvailable;
		}
		StartIntegrations();
		ApplySettings(_settings, null);
		StartStore();
		StartupRegistration.Repair();
		if (OpenSettingsOnStart)
		{
			OpenSettings();
		}
		ShowWelcomeOnce();
		ShowSurfaceRevertNotice();
		StartDemo();
		RenderLoop();
		return 0;
	}

	private void BuildHosts()
	{
		List<MONITORINFO> monitors = Win32.GetMonitors();
		if (monitors.Count == 0)
		{
			throw new InvalidOperationException("No monitors found.");
		}
		int num = Win32.MainIslandMonitor(monitors, _settings.Monitor);
		AddHost(monitors[num], isPrimary: true);
		if (!_settings.AllMonitors)
		{
			return;
		}
		for (int i = 0; i < monitors.Count; i++)
		{
			if (i != num)
			{
				AddHost(monitors[i], isPrimary: false);
			}
		}
	}

	private void AddHost(MONITORINFO monitor, bool isPrimary)
	{
		IslandHost islandHost = new IslandHost(_metrics, monitor, isPrimary);
		try
		{
			ConfigureHost(islandHost);
		}
		catch
		{
			try
			{
				islandHost.Dispose();
			}
			catch (Exception ex)
			{
				Log.Write("Half-built island: " + ex.Message);
			}
			throw;
		}
		_hosts.Add(islandHost);
	}

	private void ConfigureHost(IslandHost host)
	{
		host.Create(_settings);
		host.Clicked += OnClicked;
		host.SliderDragged += OnSliderDragged;
		host.DragCancelled += delegate
		{
			_mixerDraggingKey = null;
			_mixerDrag = null;
			Wake();
		};
		host.Scrolled += OnScrolled;
		host.NoticeSwiped += delegate(IslandHost _, int steps)
		{
			FlipHudNotices(steps);
		};
		host.CanSwipeNotice = (int steps) => _hudStack.CanFlip(steps);
		host.NoticeFile = delegate
		{
			NotificationItem hudNotification = _hudNotification;
			if (hudNotification == null)
			{
				return null;
			}
			lock (_noticeFiles)
			{
				return (_noticeFiles.TryGetValue(hudNotification, out string value) && File.Exists(value)) ? value : null;
			}
		};
		host.NoticeFileDragged += delegate(IslandHost _, string file)
		{
			ShelfService.DragOut(new string[1] { file });
		};
		host.ScrolledSideways += OnScrolledSideways;
		host.ShelfDragStarted += delegate(IslandHost _, int index)
		{
			int num = ShelfIndex(index);
			if (num >= 0)
			{
				ShelfService.DragOut(_shelfSelection.ToDrag(ShelfPaths(), _shelf.Items[num].Path));
			}
		};
		host.WidgetDragStarted += OnWidgetDragStarted;
		host.RightClicked += delegate(IslandHost h)
		{
			if (!OnCaptureRightClick(h))
			{
				CopyShelfFiles(h);
			}
		};
		host.Renderer.Theme = Theme.Resolve(_settings.Surface, _settings.Accent);
		host.Renderer.OpenScale = _settings.OpenScale;
		host.Renderer.RoundedBars = _settings.Visualizer == "bars";
		host.Renderer.NetworkInBits = _settings.NetworkInBits;
		host.Renderer.TemperatureInFahrenheit = _settings.StatsFahrenheit ?? _settings.WeatherFahrenheit;
		host.Renderer.StripBars = _settings.OverlayBars;
		host.Renderer.StripBackdrop = StripLook.Parse(_settings.GameStripBackground);
		host.Renderer.AlbumBackground = MusicCardStyle.AlbumBackground(_settings.MusicBackground);
		host.Renderer.ProgressBar = MusicCardStyle.Bar(_settings.ProgressBar);
		host.Renderer.ClipboardList = _settings.ClipboardList;
		host.Renderer.LockedNotFromStore = _license.IsNotFromStore;
		host.SetAcrylic(host.Renderer.Theme.Acrylic && !_glassOff);
		host.Renderer.ShareEnabled = _share.IsAvailable;
		host.Renderer.TrialPrice = _store.Price;
		host.OpenDelays = HoverDelays.FromMilliseconds(_settings.HoverDelayMs);
		ApplyAccessibility(host);
		ConfigureModel(host.Model);
	}

	private void ConfigureModel(IslandModel model)
	{
		model.SlimWhenCovered = SlimsWhenCovered(_settings);
		model.HiddenUntilHover = _settings.HiddenUntilHover;
		model.TitleInPill = _settings.TitleInPill;
		model.CornerRoundness = Corners.FromPercent(_settings.CornerRoundness);
		model.TopGap = _settings.TopGapDip;
		model.TimeScale = AnimationPace.TimeScale(_settings.AnimationSpeed);
		model.Notch = _settings.Shape == IslandShape.Notch;
		model.ShelfEnabled = _settings.ShelfEnabled;
		model.ClipboardEnabled = _settings.ClipboardEnabled;
		model.NotificationsEnabled = _settings.NotificationsPanel;
		model.WebEnabled = _settings.WebPanel;
		model.CameraEnabled = _settings.CameraEnabled;
		model.PhoneEnabled = _settings.PhoneShare;
		model.ControlsEnabled = _settings.ControlsPanel;
		model.LauncherEnabled = _settings.LauncherPanel;
		model.DeckEnabled = _settings.DeckPanel;
		model.ChatEnabled = ChatConfigured(_settings);
		model.AgentsEnabled = _settings.AgentsEnabled || DemoHud == "agents";
		model.RemembersPanel = _settings.OpenOn != "main";
		model.LastPanel = (_savedPanel = (Enum.TryParse<CardPanel>(_settings.LastPanel, out var result) ? result : CardPanel.Media));
		model.SetMedia(_media.Snapshot.HasSession);
		model.SetTimerRunning(_timer.IsActive);
		model.SetWidgetRows(_remindersOpen ? 2 : WidgetLayout.Rows(ShownWidgets(_settings)));
		model.SetTickerStrip(PriceAlert.Parse(_settings.TickerSymbols).Symbols.Length > 0);
		model.SetLockedIntro(_lockedIntroUntil > 0.0);
		model.SetLocked(_license.IsLocked);
	}

	private void OnDisplayChanged(bool screensChanged = true)
	{
		if (screensChanged)
		{
			_barRebuild = true;
		}
		try
		{
			_brightness.FindMonitors();
			List<MONITORINFO> monitors = Win32.GetMonitors();
			if (monitors.Count == 0)
			{
				return;
			}
			int num = Win32.MainIslandMonitor(monitors, _settings.Monitor);
			Primary.Retarget(monitors[num], _settings);
			_brightness.UseScreen(Win32.MonitorDevice(Primary.Monitor));
			foreach (IslandHost item in _hosts.Skip(1))
			{
				item.Dispose();
			}
			_hosts.RemoveRange(1, _hosts.Count - 1);
			bool flag = true;
			if (_settings.AllMonitors)
			{
				for (int i = 0; i < monitors.Count; i++)
				{
					if (i != num)
					{
						flag &= TryAddHost(monitors[i]);
					}
				}
			}
			if (!flag)
			{
				DisplayRebuildFailed(null);
				return;
			}
			_displayFailures = 0;
			_displayRetrySeconds = 0.0;
		}
		catch (Exception ex)
		{
			DisplayRebuildFailed(ex);
		}
		finally
		{
			_needsRedraw = true;
		}
	}

	private void DisplayRebuildFailed(Exception? ex)
	{
		_displayFailures++;
		_displayRetrySeconds = ((_displayRetrySeconds <= 0.0) ? 1.0 : Math.Min(30.0, _displayRetrySeconds * 2.0));
		_displayRetryAt = _clock.Elapsed.TotalSeconds + _displayRetrySeconds;
		_displayChanged = true;
		if (_displayFailures == 1 || _displayFailures % 10 == 0)
		{
			Log.Write($"Display rebuild failed ({_displayFailures} in a row), trying again in {_displayRetrySeconds:0} s" + ((ex == null) ? "" : (": " + ex)));
		}
	}

	private bool TryAddHost(MONITORINFO monitor)
	{
		try
		{
			AddHost(monitor, isPrimary: false);
			return true;
		}
		catch (Exception ex)
		{
			Log.Write("Island for a monitor could not be built: " + ex.Message);
			return false;
		}
	}

	private void ForEachModel(Action<IslandModel> apply)
	{
		foreach (IslandHost host in _hosts)
		{
			apply(host.Model);
		}
	}

	private void Wake()
	{
		_needsRedraw = true;
		WakeLoop();
	}

	private void WakeLoop()
	{
		if (_hosts.Count > 0)
		{
			Primary.Window.Wake();
		}
	}

	private void OnVolumeChanged()
	{
		if (!_osd.IsProbing)
		{
			if (_settings.ReplaceVolumeFlyout && !_license.IsLocked)
			{
				_osd.EnsureHeld();
			}
			if (_settings.ShowVolumeHud && !ControlsOpen)
			{
				ShowHud(HudKind.Volume, _metrics.HudSeconds);
			}
		}
	}

	private static bool ShowsControls(IslandHost h)
	{
		if (!h.WindowHidden && h.Model.Mode == IslandMode.Expanded)
		{
			return h.Model.Panel == CardPanel.Controls;
		}
		return false;
	}

	private void OnSliderDragged(IslandHost host, Hit hit, float x, float y)
	{
		(SKPoint, float) tuple;
		if (hit.Kind == IslandHit.NoticeScrollbar)
		{
			(SKPoint, float)? noticeDrag = _noticeDrag;
			if (noticeDrag.HasValue)
			{
				tuple = noticeDrag.GetValueOrDefault();
				if (!(tuple.Item1 != host.PressPoint))
				{
					goto IL_0054;
				}
			}
			_noticeDrag = (tuple = (host.PressPoint, _noticesScroll));
			goto IL_0054;
		}
		if (hit.Kind == IslandHit.MixerScrollbar)
		{
			(SKPoint Press, float From) mixerDrag;
			if (_mixerDrag.HasValue && _mixerDrag.Value.Press == host.PressPoint)
			{
				mixerDrag = _mixerDrag.Value;
			}
			else
			{
				_mixerDrag = (mixerDrag = (host.PressPoint, _mixerScroll));
			}
			_mixerScroll = host.Renderer.MixerScrollDrag(mixerDrag.Press.Y, y, mixerDrag.From);
			Wake();
			return;
		}
		if (hit.Kind == IslandHit.MixerVolume)
		{
			int targetIndex = hit.Index;
			string key;
			if (!_mixerDraggingKey.HasValue || _mixerDraggingKey.Value.Press != host.PressPoint)
			{
				if (targetIndex < 0 || targetIndex >= _renderedMixer.Count)
				{
					return;
				}
				key = _renderedMixer[targetIndex].Key;
				_mixerDraggingKey = (host.PressPoint, key);
			}
			else
			{
				key = _mixerDraggingKey.Value.Key;
				int matchedIndex = -1;
				for (int i = 0; i < _renderedMixer.Count; i++)
				{
					if (string.Equals(_renderedMixer[i].Key, key, StringComparison.Ordinal))
					{
						matchedIndex = i;
						break;
					}
				}
				if (matchedIndex < 0)
				{
					return;
				}
				targetIndex = matchedIndex;
			}
			float level = host.Renderer.SliderAt(new Hit(IslandHit.MixerVolume, targetIndex), x, y);
			if (level >= 0f)
			{
				_audioMixer.SetVolume(key, level);
				Wake();
			}
			return;
		}
		float num = host.Renderer.SliderAt(hit.Kind, x, y);
		if (num < 0f)
		{
			return;
		}
		if (hit.Kind == IslandHit.MusicVolume)
		{
			_musicApp.SetLevel(num);
			ShowMusicVolume();
			return;
		}
		if (hit.Kind == IslandHit.BrightnessSlider)
		{
			_brightnessHost = host;
			_brightness.UseScreen(Win32.MonitorDevice(host.Monitor));
			_brightness.Set((int)MathF.Round(num * 100f));
		}
		else
		{
			_audio.SetLevel(num);
		}
		Wake();
		return;
		IL_0054:
		_noticesScroll = host.Renderer.NoticeScrollDrag(tuple.Item1.Y, y, tuple.Item2);
		Wake();
	}

	private void OnPowerEvent(PowerEvent evt)
	{
		if (_settings.ShowBatteryHud)
		{
			switch (evt)
			{
			case PowerEvent.PluggedIn:
				ShowHud(HudKind.Charging, _metrics.BatteryHudSeconds);
				break;
			case PowerEvent.Unplugged:
				ShowHud(HudKind.Unplugged, _metrics.BatteryHudSeconds);
				break;
			case PowerEvent.LowBattery:
			case PowerEvent.CriticalBattery:
				ShowHud(HudKind.LowBattery, _metrics.BatteryHudSeconds * 2f);
				break;
			default:
				Wake();
				break;
			}
		}
	}

	private void OnBluetoothEvent(BluetoothEvent evt, BluetoothDeviceInfo device)
	{
		RefreshHeadsetBadge();
		if (evt != BluetoothEvent.BatteryChanged && _settings.ShowBluetoothHud)
		{
			_hudDevice = device;
			ShowHud((evt == BluetoothEvent.Connected) ? HudKind.DeviceConnected : HudKind.DeviceDisconnected, _metrics.BatteryHudSeconds);
		}
	}

	private void OnNotification(NotificationItem item)
	{
		if (!_settings.MirrorNotifications)
		{
			item.Icon?.Dispose();
			return;
		}
		_notices.Add(item);
		SetHudNotice(item, null, stacks: true);
		ShowHud(HudKind.Notification, NoticeHold(item));
	}

	private void OnShelfDropped(IReadOnlyList<ShelfItem> added)
	{
		if (added.Count != 0 && _quietShelfAdds.Count <= 0)
		{
			OpenShelfCard(Primary);
			Wake();
		}
	}

	private void OnShelfDragHover(bool over)
	{
		if (over)
		{
			OpenShelfCard(Primary);
		}
		Wake();
	}

	private void OnHotkey(string action)
	{
		if (_license.IsLocked)
		{
			return;
		}
		if (AssistantHotkey(action))
		{
			Wake();
			return;
		}
		if (LauncherHotkeys.TryGetSlot(action, out var slot))
		{
			LaunchSlotFromHotkey(slot);
			return;
		}
		IslandHost primary = Primary;
		switch (action)
		{
		case "delete-hovered":
		{
			NoticeEntry noticeEntry = HoveredNotice();
			if ((object)noticeEntry != null)
			{
				_notices.Remove(noticeEntry);
				Wake();
			}
			break;
		}
		case "toggle-card":
			if (_hiddenByUser)
			{
				_hiddenByUser = false;
			}
			else
			{
				primary.ForceOpen(!primary.Hovered, _clock.Elapsed.TotalSeconds);
			}
			break;
		case "play-pause":
			_media.TogglePlayPause();
			break;
		case "timer":
			ToggleTimer();
			break;
		case "new-reminder":
			NewReminder();
			break;
		case "hide":
			_hiddenByUser = !_hiddenByUser;
			break;
		case "mic-mute":
			Log.Write("Microphone " + (_mic.ToggleMute() ? "muted" : "unmuted") + " by the mic hotkey");
			break;
		case "obs-record":
			_obs.ToggleRecord();
			break;
		case "obs-stream":
			_obs.ToggleStream();
			break;
		case "output":
			SwitchOutput();
			break;
		case "power-mode":
			StepPowerMode();
			break;
		case "color-pick":
			PickColor();
			break;
		case "screenshot":
			TakeScreenshot();
			break;
		case "screen-record":
			ToggleScreenRecording();
			break;
		case "chat-drawer":
			if (ChatConfigured(_settings))
			{
				ToggleChatDrawer();
			}
			break;
		case HotkeyAction.AudioMixer:
			if (ControlsOpen && _mixerOpen)
			{
				_mixerOpen = false;
				_mixerDraggingKey = null;
				_mixerDrag = null;
				_audioMixer.SetWatching(false);
			}
			else
			{
				_picker = DevicePickerState.Closed;
				_mixerOpen = true;
				_mixerDraggingKey = null;
				_mixerDrag = null;
				_audioMixer.SetWatching(true);
				primary.Model.SetPanel(CardPanel.Controls);
				primary.ForceOpen(open: true, _clock.Elapsed.TotalSeconds);
			}
			break;
		}
		Wake();
	}

	private void ShowHud(HudKind kind, float seconds, string message = "")
	{
		if ((uint)kind > 1u)
		{
			seconds = AccessibilityPrefs.NoticeSeconds(seconds, _settings.LongerNotices);
		}
		Interlocked.Exchange(ref _pendingHud, new HudRequest(kind, seconds, message));
		Wake();
	}

	private void ApplyPendingHud()
	{
		ApplyPendingNotices();
		HudRequest hudRequest = Interlocked.Exchange(ref _pendingHud, null);
		if ((object)hudRequest != null)
		{
			_hudKind = hudRequest.Kind;
			_hudMessage = hudRequest.Message;
			_hudUntil = _clock.Elapsed.TotalSeconds + (double)hudRequest.Seconds;
			_needsRedraw = true;
		}
	}

	private void After(int milliseconds, Action action)
	{
		Timer timer = null;
		timer = new Timer(delegate
		{
			try
			{
				OnLoop(delegate
				{
					lock (_timers)
					{
						if (timer != null && _timers.Remove(timer))
						{
							timer.Dispose();
						}
					}
					action();
				});
			}
			catch (Exception ex)
			{
				Log.Write("Timer: " + ex.Message);
			}
		}, null, -1, -1);
		lock (_timers)
		{
			_timers.Add(timer);
		}
		timer.Change(milliseconds, -1);
	}

	private void RefreshHeadsetBadge()
	{
		BluetoothDeviceInfo value = _bluetooth.Devices.FirstOrDefault((BluetoothDeviceInfo d) => d.IsAudio && d.BatteryPercent.HasValue);
		BluetoothDeviceInfo? headsetBadge = ((value.Id != null) ? new BluetoothDeviceInfo?(value) : ((BluetoothDeviceInfo?)null));
		foreach (IslandHost host in _hosts)
		{
			host.Renderer.HeadsetBadge = headsetBadge;
		}
	}

	private void SetRemindersOpen(bool open)
	{
		_remindersOpen = open;
		SyncWidgetRows();
	}

	private void SyncWidgetRows()
	{
		int rows = (_remindersOpen ? 2 : WidgetLayout.Rows(ShownWidgets(_settings)));
		ForEachModel(delegate(IslandModel m)
		{
			m.SetWidgetRows(rows);
		});
	}

	private void AddReminder(Reminder reminder)
	{
		_reminders.Add(reminder.Text, reminder.Due, reminder.Repeat);
		SaveReminders();
		SetRemindersOpen(open: true);
		ScheduleReminderWake();
		Wake();
	}

	private void NewReminder(string startWith = "")
	{
		SettingsWindow.ShowNewReminder(_settings, delegate(Reminder reminder)
		{
			_settingsEdits.Enqueue(delegate(Settings s)
			{
				_reminders.Add(reminder.Text, reminder.Due, reminder.Repeat);
				ScheduleReminderWake();
				return s with
				{
					Reminders = new global::_003C_003Ez__ReadOnlyArray<Reminder>(_reminders.Items.ToArray())
				};
			});
		}, startWith, delegate
		{
			OnLoop(delegate
			{
				SetRemindersOpen(open: false);
			});
		});
	}

	private void AddReminderIn(int minutes)
	{
		DateTimeOffset now = DateTimeOffset.Now;
		DateTimeOffset due = ((minutes < 0) ? ReminderList.TomorrowAt(now, 9, TimeZoneInfo.Local) : now.AddMinutes(minutes));
		AddReminder(new Reminder("", Loc.T("Reminder"), due));
	}

	private void SaveReminders()
	{
		_settingsEdits.Enqueue((Settings s) => s with
		{
			Reminders = new global::_003C_003Ez__ReadOnlyArray<Reminder>(_reminders.Items.ToArray())
		});
	}

	private void ScheduleReminderWake()
	{
		_reminderWake?.Dispose();
		_reminderWake = null;
		Reminder next = _reminders.Next;
		if ((object)next != null)
		{
			double totalMilliseconds = (next.Due - DateTimeOffset.Now).TotalMilliseconds;
			_reminderWake = new Timer(delegate
			{
				Wake();
			}, null, (long)Math.Clamp(totalMilliseconds, 250.0, 900000.0), -1L);
		}
	}

	private void SyncReminders(double seconds)
	{
		KeepReminderCard(seconds);
		if (_remindersOpen && !_hosts.Any((IslandHost h) => h.Model.Mode == IslandMode.Expanded))
		{
			SetRemindersOpen(open: false);
		}
		IReadOnlyList<Reminder> readOnlyList = _reminders.TakeDue(DateTimeOffset.Now);
		if (readOnlyList.Count == 0)
		{
			return;
		}
		SaveReminders();
		ScheduleReminderWake();
		foreach (Reminder item in readOnlyList)
		{
			_notices.Add(new NotificationItem(0u, Loc.T("Reminder"), "", Loc.T("Reminder"), item.Text, null, NoticeGlyph.Reminder));
		}
		IReadOnlyList<Reminder> ringingReminders = _ringingReminders;
		IReadOnlyList<Reminder> readOnlyList2 = readOnlyList;
		int num = 0;
		Reminder[] array = new Reminder[ringingReminders.Count + readOnlyList2.Count];
		foreach (Reminder item2 in ringingReminders)
		{
			array[num] = item2;
			num++;
		}
		foreach (Reminder item3 in readOnlyList2)
		{
			array[num] = item3;
			num++;
		}
		_ringingReminders = new global::_003C_003Ez__ReadOnlyArray<Reminder>(array);
		_reminderShowUntil = seconds + 120.0;
		_reminderOverFullscreenUntil = seconds + (double)AccessibilityPrefs.NoticeSeconds(12f, _settings.LongerNotices);
		_hiddenByUser = false;
		ForEachModel(delegate(IslandModel m)
		{
			m.SetForceSlim(slim: false);
		});
		ShowReminderCard(seconds);
		Alarm.Start(_settings.ReminderSound, _settings.ReminderTone);
		_needsRedraw = true;
	}

	private void ShowReminderCard(double seconds)
	{
		IReadOnlyList<Reminder> ringingReminders = _ringingReminders;
		if (ringingReminders.Count == 0)
		{
			return;
		}
		string message = ((ringingReminders.Count == 1) ? ringingReminders[0].Text : Loc.T("{0} reminders", ringingReminders.Count));
		string reminderDetail = ((ringingReminders.Count == 1) ? ReminderWhen(ringingReminders[0]) : string.Join(" · ", ringingReminders.Select((Reminder r) => r.Text)));
		foreach (IslandHost host in _hosts)
		{
			host.Renderer.ReminderDetail = reminderDetail;
		}
		ShowHud(HudKind.Reminder, (float)Math.Max(1.0, _reminderShowUntil - seconds), message);
	}

	private static string ReminderWhen(Reminder reminder)
	{
		string text = ClockFormat.Time(reminder.Due.ToLocalTime());
		return reminder.Repeat switch
		{
			ReminderRepeat.Daily => Loc.T("{0} · again tomorrow", text), 
			ReminderRepeat.Weekdays => Loc.T("{0} · again next weekday", text), 
			ReminderRepeat.Weekly => Loc.T("{0} · again next week", text), 
			_ => Loc.T("Reminder · {0}", text), 
		};
	}

	private void KeepReminderCard(double seconds)
	{
		if (_ringingReminders.Count == 0)
		{
			return;
		}
		if (seconds >= _reminderShowUntil)
		{
			_ringingReminders = Array.Empty<Reminder>();
			if (_hudKind == HudKind.Reminder)
			{
				_hudUntil = -1.0;
			}
			Alarm.Stop();
			_needsRedraw = true;
		}
		else if (_hudKind != HudKind.Reminder && _hudUntil <= seconds && (object)Volatile.Read(in _pendingHud) == null)
		{
			ShowReminderCard(seconds);
		}
	}

	private void AnswerReminders(bool snooze)
	{
		IReadOnlyList<Reminder> ringingReminders = _ringingReminders;
		_ringingReminders = Array.Empty<Reminder>();
		Alarm.Stop();
		if (snooze && ringingReminders.Count > 0)
		{
			DateTimeOffset now = DateTimeOffset.Now;
			foreach (Reminder item in ringingReminders)
			{
				_reminders.Snooze(item, ReminderSnoozeTime, now);
			}
			SaveReminders();
			ScheduleReminderWake();
		}
		_reminderShowUntil = -1.0;
		_reminderOverFullscreenUntil = -1.0;
		if (_hudKind == HudKind.Reminder)
		{
			_hudUntil = -1.0;
		}
		_needsRedraw = true;
		Wake();
	}

	private void ToggleTimer()
	{
		_timer.Toggle(_clock.Elapsed.TotalSeconds);
		ForEachModel(delegate(IslandModel m)
		{
			m.SetTimerRunning(_timer.IsActive);
		});
		RefreshDesktopTile(WidgetTiles.Timer);
		Wake();
	}

	private void OnClicked(IslandHost host, Hit hit, float x, float y)
	{
		if (_license.IsLocked && !WorksWhileLocked(hit.Kind))
		{
			return;
		}
		if (AssistantClicked(hit) || AssistantReopen(hit, host))
		{
			return;
		}
		switch (hit.Kind)
		{
		case IslandHit.TrialBuy:
			OpenStoreToBuy();
			break;
		case IslandHit.TrialShelf:
			OpenShelfCard(host);
			break;
		case IslandHit.PlayPause:
			host.Renderer.Kick(hit.Kind);
			_media.TogglePlayPause();
			break;
		case IslandHit.Lyrics:
			ToggleLyricsDrawer();
			break;
		case IslandHit.Next:
			host.Renderer.Kick(hit.Kind);
			foreach (IslandHost host2 in _hosts)
			{
				host2.Renderer.SkipDirection(1);
			}
			_media.SkipNext();
			break;
		case IslandHit.Previous:
			host.Renderer.Kick(hit.Kind);
			foreach (IslandHost host3 in _hosts)
			{
				host3.Renderer.SkipDirection(-1);
			}
			_media.SkipPrevious();
			break;
		case IslandHit.AlbumBackground:
			ToggleAlbumBackground();
			break;
		case IslandHit.StripPrevious:
			ScrollStrip(host, -2f);
			break;
		case IslandHit.StripNext:
			ScrollStrip(host, 2f);
			break;
		case IslandHit.MusicMute:
			_musicApp.ToggleMute();
			ShowMusicVolume();
			break;
		case IslandHit.MusicVolume:
			OnSliderDragged(host, hit, x, y);
			break;
		case IslandHit.MusicSource:
			_musicApp.Activate();
			break;
		case IslandHit.Progress:
		{
			double num4 = host.Renderer.ProgressAt(x);
			if (num4 >= 0.0)
			{
				_media.Seek(num4);
			}
			break;
		}
		case IslandHit.Notification:
			ClickHudNotice();
			break;
		case IslandHit.Tab:
			host.Model.SetPanel((CardPanel)hit.Index);
			break;
		case IslandHit.TabsMore:
			host.Model.ToggleTabs();
			break;
		case IslandHit.WidgetSettings:
			host.CloseCard();
			OpenSettingsAt("Widgets", "Widgets");
			break;
		case IslandHit.DeckToggle:
		case IslandHit.DeckAddPhone:
		case IslandHit.DeckCancelCode:
		case IslandHit.DeckAllow:
		case IslandHit.DeckRefuse:
		case IslandHit.DeckRemovePhone:
		case IslandHit.DeckNetwork:
		case IslandHit.DeckTutorial:
			OnDeckHit(host, hit.Kind, hit.Index);
			break;
		case IslandHit.ChatShow:
			ToggleChatDrawer();
			break;
		case IslandHit.ChatStop:
			ToggleChatOverlay();
			break;
		case IslandHit.RemindersOpen:
			SetRemindersOpen(open: true);
			break;
		case IslandHit.RemindersClose:
			SetRemindersOpen(open: false);
			break;
		case IslandHit.ReminderAdd:
			AddReminderIn(IslandRenderer.ReminderPresets[hit.Index]);
			break;
		case IslandHit.ReminderNew:
			NewReminder();
			break;
		case IslandHit.ReminderSnooze:
			AnswerReminders(snooze: true);
			break;
		case IslandHit.TodoToggle:
			ToggleTodo(hit.Index);
			break;
		case IslandHit.TodoAdd:
			NewTodo();
			break;
		case IslandHit.PhotoOpen:
			OpenPhoto();
			break;
		case IslandHit.NoteOpen:
			OpenNote();
			break;
		case IslandHit.CalcOpen:
			OpenCalculator();
			break;
		case IslandHit.SiteOpen:
			OpenSite(hit.Index);
			break;
		case IslandHit.ReminderDismiss:
			AnswerReminders(snooze: false);
			break;
		case IslandHit.ReminderDone:
			if (hit.Index >= 0 && hit.Index < _renderedReminders.Count && _reminders.Remove(_renderedReminders[hit.Index].Id))
			{
				SaveReminders();
				ScheduleReminderWake();
			}
			break;
		case IslandHit.ShelfItem:
		{
			int num6 = ShelfIndex(hit.Index);
			if (num6 >= 0)
			{
				ClickShelfFile(num6);
			}
			break;
		}
		case IslandHit.ShelfRemove:
		{
			int num5 = ShelfIndex(hit.Index);
			if (num5 >= 0)
			{
				_shelf.RemoveAt(num5);
			}
			break;
		}
		case IslandHit.ShelfClear:
			if (_shelfSelection.Active)
			{
				_shelf.Remove(_shelfSelection.Paths);
			}
			else
			{
				_shelf.Clear();
			}
			break;
		case IslandHit.ShelfSelect:
			_shelfSelection = (_shelfSelection.Active ? _shelfSelection.Stop() : _shelfSelection.Start());
			break;
		case IslandHit.ShelfSelectAll:
		{
			string[] shelf = ShelfPaths();
			_shelfSelection = (_shelfSelection.AllSelected(shelf) ? _shelfSelection.Clear() : _shelfSelection.All(shelf));
			break;
		}
		case IslandHit.ClipboardItem:
		{
			int num3 = ClipboardIndex(hit.Index);
			string text3 = ((num3 >= 0) ? _clipboard.Entries[num3].Text : null);
			if (text3 != null && _clipboard.Copy(num3))
			{
				_clipboardCopiedText = text3;
				_clipboardCopiedUntil = _clock.Elapsed.TotalSeconds + 1.2;
			}
			break;
		}
		case IslandHit.ClipboardRemove:
		{
			int num2 = ClipboardIndex(hit.Index);
			if (num2 >= 0)
			{
				_clipboard.RemoveAt(num2);
			}
			break;
		}
		case IslandHit.ClipboardText:
		{
			string text2 = DrawnClip(hit.Index)?.PicturePath;
			if (text2 == null)
			{
				break;
			}
			Task.Run(async delegate
			{
				string words = await ClipboardService.TextInImage(text2);
				OnLoop(delegate
				{
					if (words == null)
					{
						ShowNotice(Loc.T("No text found"), Loc.T("Windows found no words in that picture."));
					}
					else if (_clipboard.Put(words))
					{
						_clipboardCopiedText = words;
						_clipboardCopiedUntil = _clock.Elapsed.TotalSeconds + 2.4;
					}
				});
			});
			break;
		}
		case IslandHit.ClipboardPin:
		{
			int num = ClipboardIndex(hit.Index);
			if (num >= 0)
			{
				_clipboard.TogglePin(num);
			}
			break;
		}
		case IslandHit.ClipboardFilter:
			_clipFilter = (ClipFilter)hit.Index;
			_clipboardScroll = 0f;
			break;
		case IslandHit.ClipboardLayout:
			_clipboardScroll = 0f;
			_settingsEdits.Enqueue((Settings s) => s with
			{
				ClipboardList = !s.ClipboardList
			});
			break;
		case IslandHit.ClipboardSnippet:
		{
			ClipboardEntry clipboardEntry = DrawnClip(hit.Index);
			if ((object)clipboardEntry != null)
			{
				ToggleSnippet(clipboardEntry.Text);
			}
			break;
		}
		case IslandHit.SnippetItem:
			if (hit.Index < _settings.Snippets.Count)
			{
				string text = _settings.Snippets[hit.Index].Text;
				if (_clipboard.Put(text))
				{
					_clipboardCopiedText = text;
					_clipboardCopiedUntil = _clock.Elapsed.TotalSeconds + 1.2;
				}
			}
			break;
		case IslandHit.SnippetRemove:
		{
			if (hit.Index >= _settings.Snippets.Count)
			{
				break;
			}
			int gone = hit.Index;
			EditSnippets((IReadOnlyList<Snippet> list) => list.Where((Snippet _, int i) => i != gone).ToArray());
			break;
		}
		case IslandHit.ClipboardClear:
			_clipboard.Clear();
			break;
		case IslandHit.NoticeItem:
			if (hit.Index < _renderedNotices.Count)
			{
				ClickNotice(host, _renderedNotices[hit.Index]);
			}
			break;
		case IslandHit.NoticeOpen:
		case IslandHit.NoticeIcon:
			if (hit.Index < _renderedNotices.Count)
			{
				OpenNotice(_renderedNotices[hit.Index]);
			}
			break;
		case IslandHit.NoticeRemove:
			if (hit.Index < _renderedNotices.Count)
			{
				NoticeEntry noticeEntry = _renderedNotices[hit.Index];
				if ((object)noticeEntry == _noticeOpen)
				{
					_noticeOpen = null;
				}
				_notices.Remove(noticeEntry);
			}
			break;
		case IslandHit.NoticeClear:
			_noticeOpen = null;
			_notices.Clear();
			break;
		case IslandHit.NoticeScrollbar:
			if (_noticeDrag?.Press != host.PressPoint)
			{
				_noticesScroll = host.Renderer.NoticeScrollPage(y, _noticesScroll);
			}
			_noticeDrag = null;
			break;
		case IslandHit.WebTile:
			if (hit.Index >= 0 && hit.Index < _renderedWebTiles.Count)
			{
				host.CloseCard();
				_webPlayer.Toggle(_renderedWebTiles[hit.Index].Site, host.IslandScreenRect(), host.Scale);
			}
			break;
		case IslandHit.WebUnpin:
		{
			if (hit.Index < 0 || hit.Index >= _renderedWebTiles.Count || !_renderedWebTiles[hit.Index].Pinned)
			{
				break;
			}
			string url = _renderedWebTiles[hit.Index].Site.Url;
			_settingsEdits.Enqueue((Settings s) => s with
			{
				WebPins = s.WebPins.Where((WebPin p) => p.Url != url).ToArray()
			});
			break;
		}
		case IslandHit.WebHide:
		{
			if (_webPlayer.IsOpen)
			{
				_webPlayer.Hide();
				break;
			}
			WebTile webTile = _webTiles.Tiles.FirstOrDefault((WebTile t) => t.Site.Key == _webPlayer.SiteKey);
			if ((object)webTile != null)
			{
				_webPlayer.Open(webTile.Site, host.IslandScreenRect(), host.Scale);
			}
			break;
		}
		case IslandHit.WebStop:
			_webPlayer.Stop();
			break;
		case IslandHit.TimerToggle:
			ToggleTimer();
			break;
		case IslandHit.MicToggle:
			Log.Write("Microphone " + (_mic.ToggleMute() ? "muted" : "unmuted") + " from the island");
			break;
		case IslandHit.AgentPill:
		case IslandHit.AgentRow:
		case IslandHit.AgentsClear:
		case IslandHit.AgentBack:
		case IslandHit.AgentReply:
		case IslandHit.AgentStop:
		case IslandHit.AgentNew:
		case IslandHit.AgentTerminal:
			OnAgentHit(host, hit);
			break;
		case IslandHit.ShelfShare:
			_share.Share(_shelfSelection.Active ? ((IReadOnlyList<string>)ShelfPaths().Where(_shelfSelection.IsSelected).ToArray()) : ((IReadOnlyList<string>)ShelfPaths()));
			break;
		case IslandHit.ShelfToPhone:
			OpenPhoneCode(host, receiving: false, _clock.Elapsed.TotalSeconds);
			break;
		case IslandHit.ShelfFromPhone:
			OpenPhoneCode(host, receiving: true, _clock.Elapsed.TotalSeconds);
			break;
		case IslandHit.Settings:
			OpenSettings();
			break;
		case IslandHit.PrivacyDot:
			host.CloseCard();
			OpenSettingsAt("Island", "Live activities");
			break;
		case IslandHit.Screenshot:
			OpenCaptures(host, CaptureKind.Screenshot);
			break;
		case IslandHit.Snip:
			OpenCaptures(host, CaptureKind.Snip);
			break;
		case IslandHit.ScreenRecord:
			OpenCaptures(host, CaptureKind.Recording);
			break;
		case IslandHit.StopRecording:
			if (_recorder.IsRecording)
			{
				ToggleScreenRecording();
				ShowRecordings(host);
			}
			break;
		case IslandHit.CaptureBack:
		case IslandHit.CaptureTab:
		case IslandHit.CaptureGridToggle:
		case IslandHit.CaptureCard:
		case IslandHit.CaptureCopy:
		case IslandHit.CaptureFolder:
		case IslandHit.CaptureOpen:
		case IslandHit.CaptureTake:
		case IslandHit.CapturePrevious:
		case IslandHit.CaptureNext:
			OnCaptureHit(host, hit);
			break;
		case IslandHit.LaunchSlot:
			OpenSlot(hit.Index);
			break;
		case IslandHit.BrightnessSlider:
		case IslandHit.VolumeSlider:
			OnSliderDragged(host, hit, x, y);
			break;
		case IslandHit.MixerToggle:
			_picker = DevicePickerState.Closed;
			_mixerOpen = !_mixerOpen;
			_mixerDraggingKey = null;
			_mixerDrag = null;
			_audioMixer.SetWatching(_mixerOpen && ControlsOpen);
			break;
		case IslandHit.MixerBack:
			_mixerOpen = false;
			_mixerDraggingKey = null;
			_mixerDrag = null;
			_audioMixer.SetWatching(false);
			break;
		case IslandHit.MixerMute:
			if (hit.Index >= 0 && hit.Index < _renderedMixer.Count)
			{
				_audioMixer.ToggleMute(_renderedMixer[hit.Index].Key);
			}
			break;
		case IslandHit.MixerVolume:
			OnSliderDragged(host, hit, x, y);
			_mixerDraggingKey = null;
			break;
		case IslandHit.MixerScrollbar:
			if (_mixerDrag?.Press != host.PressPoint)
			{
				_mixerScroll = host.Renderer.MixerScrollPage(y, _mixerScroll);
			}
			_mixerDrag = null;
			break;
		case IslandHit.NightLightToggle:
		{
			bool? flag = NightLight.Toggle();
			if (flag.HasValue)
			{
				bool valueOrDefault2 = flag == true;
				_nightLightOn = valueOrDefault2;
				Wake();
			}
			break;
		}
		case IslandHit.MuteToggle:
			_audio.ToggleMute();
			break;
		case IslandHit.BluetoothToggle:
			_radio.Toggle();
			break;
		case IslandHit.WiFiToggle:
			_wifi.Toggle();
			break;
		case IslandHit.FocusToggle:
		{
			bool? flag = FocusAssist.Toggle();
			if (flag.HasValue)
			{
				bool valueOrDefault = flag == true;
				_focusOn = valueOrDefault;
				Wake();
			}
			break;
		}
		case IslandHit.CallOutput:
			_pickerPanel = host.Model.Panel;
			OpenPicker(DevicePickerKind.Output);
			break;
		case IslandHit.CallInput:
			_pickerPanel = host.Model.Panel;
			OpenPicker(DevicePickerKind.Input);
			break;
		case IslandHit.DevicePick:
			PickDevice(hit.Index);
			break;
		case IslandHit.DevicePickerClose:
			_picker = DevicePickerState.Closed;
			break;
		case IslandHit.CallPreview:
			_callPreview = !_callPreview;
			Wake();
			break;
		case IslandHit.CallTestSound:
			SoundCheck.PlayChime();
			break;
		case IslandHit.CallTestMic:
			if (_soundCheck.Listening)
			{
				_soundCheck.StopListening();
			}
			else if (_soundCheck.StartListening())
			{
				_micTestUntil = _clock.Elapsed.TotalSeconds + 12.0;
			}
			else
			{
				ShowNotice(Loc.T("No microphone"), Loc.T("Windows has no microphone to listen to."), null, 0f, NoticeGlyph.Warning);
			}
			break;
		case IslandHit.CallJoin:
			if (hit.Index < _eventsShown.Count)
			{
				string link = _eventsShown[hit.Index].Link;
				if (link != null && link.Length > 0)
				{
					OpenFile(link);
				}
			}
			break;
		case IslandHit.PowerModeChip:
			if (hit.Index >= 0 && hit.Index < PowerMode.Chips.Length)
			{
				string item = PowerMode.Chips[hit.Index].Name;
				if (!PowerMode.Set(item))
				{
					ShowNotice(Loc.T("Power"), (item == "Best power efficiency") ? Loc.T("Windows only allows that on battery.") : Loc.T("Windows refused that mode."));
				}
				_powerModeName = PowerMode.Current() ?? "";
				Wake();
			}
			break;
		case IslandHit.TimerReset:
			_timer.Reset();
			ForEachModel(delegate(IslandModel m)
			{
				m.SetTimerRunning(running: false);
			});
			RefreshDesktopTile(WidgetTiles.Timer);
			break;
		case IslandHit.TimerShorter:
		case IslandHit.TimerLonger:
			if (!_timer.IsActive)
			{
				int minutes = PomodoroTimer.StepMinutes(_timer.FocusSeconds / 60, hit.Kind == IslandHit.TimerLonger);
				_timer.FocusSeconds = minutes * 60;
				RefreshDesktopTile(WidgetTiles.Timer);
				_settingsEdits.Enqueue((Settings s) => s with
				{
					FocusMinutes = minutes
				});
			}
			break;
		}
		_needsRedraw = true;
	}

	private void ShowMusicVolume()
	{
		_musicVolumeShownUntil = _clock.Elapsed.TotalSeconds + 0.9;
		foreach (IslandHost host in _hosts)
		{
			host.NeedsRedraw = true;
		}
		Wake();
	}

	private void ToggleAlbumBackground()
	{
		bool flag = MusicCardStyle.AlbumBackground(_settings.MusicBackground);
		string key = (flag ? "plain" : "album");
		_settingsEdits.Enqueue((Settings s) => s with
		{
			MusicBackground = key
		});
		SettingsWindow.MusicBackgroundChanged(key);
		Wake();
	}

	private void OnScrolled(IslandHost host, int delta)
	{
		if (_settings.ReverseIslandScroll)
		{
			delta = -delta;
		}
		if (host.Model.Mode == IslandMode.Hud && _hudKind == HudKind.Notification)
		{
			WheelHudNotices(delta);
			return;
		}
		if (AssistantScrolled(host, delta))
		{
			return;
		}
		if (host.Model.Mode != IslandMode.Expanded)
		{
			return;
		}
		if (host.Model.Panel == CardPanel.Media && _musicApp.Available)
		{
			_musicWheel += delta;
			while (Math.Abs(_musicWheel) >= 120)
			{
				int num = Math.Sign(_musicWheel) * 120;
				_musicWheel -= num;
				_musicApp.SetLevel(MusicCardStyle.WheelStep(_musicApp.Muted ? 0f : _musicApp.Level, num));
			}
			ShowMusicVolume();
			return;
		}
		var (content, viewport) = host.Renderer.NoticeExtent;
		if (host.Model.Panel == CardPanel.Launcher)
		{
			CaptureKind? captures = host.Model.Captures;
			if (captures.HasValue)
			{
				CaptureKind valueOrDefault = captures.GetValueOrDefault();
				ScrollCaptures(host, valueOrDefault, delta);
				goto IL_0209;
			}
		}
		if (!ScrollStrip(host, (float)(-delta) / 120f))
		{
			var (mixerContent, mixerViewport) = host.Renderer.MixerExtent;
			if (host.Model.Panel == CardPanel.Controls && _mixerOpen && ListScroll.Overflows(mixerContent, mixerViewport))
			{
				_panelWheel = 0;
				_mixerScroll = ListScroll.Wheel(_mixerScroll, delta, 46f, mixerContent, mixerViewport);
			}
			else if (host.Model.Panel == CardPanel.Notifications && ListScroll.Overflows(content, viewport))
			{
				_panelWheel = 0;
				_noticesScroll = ListScroll.Wheel(_noticesScroll, delta, 52f, content, viewport);
			}
			else
			{
				_panelWheel += delta;
				if (Math.Abs(_panelWheel) < 120)
				{
					return;
				}
				int num2 = ((_panelWheel <= 0) ? 1 : (-1));
				_panelWheel = 0;
				if (host.Model.Panel == CardPanel.Agents && host.Renderer.AgentRowCount > host.Renderer.AgentRowsShown)
				{
					_agentsScroll = Math.Clamp(_agentsScroll + num2, 0, host.Renderer.AgentRowCount - host.Renderer.AgentRowsShown);
				}
				else
				{
					host.Model.NextPanel(num2);
				}
			}
		}
		goto IL_0209;
		IL_0209:
		_needsRedraw = true;
	}

	private void OnScrolledSideways(IslandHost host, int delta)
	{
		if (host.Model.Mode == IslandMode.Expanded)
		{
			if (_settings.ReverseIslandScroll)
			{
				delta = -delta;
			}
			if (ScrollStrip(host, (float)delta / 120f))
			{
				_needsRedraw = true;
			}
		}
	}

	private bool ScrollStrip(IslandHost host, float cards)
	{
		switch (host.Model.Panel)
		{
		case CardPanel.Shelf:
			if (_shelf.Items.Count > host.Renderer.ShelfShown)
			{
				_shelfScroll = Math.Clamp(_shelfScroll + cards, 0f, _shelf.Items.Count - host.Renderer.ShelfShown);
				return true;
			}
			break;
		case CardPanel.Clipboard:
			if (host.Renderer.ClipboardCount > host.Renderer.ClipboardShown)
			{
				_clipboardScroll = Math.Clamp(_clipboardScroll + cards, 0f, host.Renderer.ClipboardCount - host.Renderer.ClipboardShown);
				return true;
			}
			break;
		}
		return false;
	}

	private static void KeepOnTop(IslandHost host)
	{
		ForegroundWatcher watcher = host.Watcher;
		int fullscreenAppPid = IslandOnTop.FullscreenAppToStayOver(watcher.State == Occlusion.Fullscreen, watcher.ExclusiveFullscreen, watcher.FullscreenPid, watcher.OccludingPid);
		if (host.Window.Buried(fullscreenAppPid))
		{
			host.Window.RestoreTopmost();
			host.NeedsRedraw = true;
			Log.Write("Island was under another window; put back on top.");
		}
	}

	private void ApplyOcclusion(IslandHost host)
	{
		Occlusion occlusion = host.Occlusion;
		RuleBehaviour? ruleBehaviour = AppRuleSet.Match(host.Watcher.ForegroundProcess);
		bool flag = occlusion == Occlusion.Fullscreen;
		bool flag2 = ruleBehaviour == RuleBehaviour.Game || (!ruleBehaviour.HasValue && host.Watcher.ForegroundIsGame);
		host.GameInFront = flag || flag2;
		bool flag3 = OverlayLayout.ShowsAnything(_settings.OverlayItems);
		Placement placement = IslandPlacement.Decide(new PlacementFacts(occlusion switch
		{
			Occlusion.Fullscreen => Cover.Fullscreen, 
			Occlusion.Covered => Cover.Covered, 
			_ => Cover.None, 
		}, ruleBehaviour, host.Watcher.ForegroundIsGame, host.Watcher.ExclusiveFullscreen, _settings.GamerOverlay, flag3, _settings.GameStripEverywhere, _settings.HideInFullscreen, _clock.Elapsed.TotalSeconds < Math.Min(_reminderShowUntil, _reminderOverFullscreenUntil), _license.IsLocked, _hiddenByUser, _settings.GameStripFullscreen));
		bool flag4 = placement.Overlay;
		if (DemoHud == "strip")
		{
			flag4 = flag3;
		}
		host.Model.SetOverlay(flag4);
		host.SetStripAtTop(flag4, _settings, _clock.Elapsed.TotalSeconds);
		host.SetStripGlass(!StripLook.ReadsScreen(StripLook.Parse(_settings.GameStripBackground), flag4, host.GameInFront));
		if (host.Renderer.SolidOverGame != host.GameInFront)
		{
			host.Renderer.SolidOverGame = host.GameInFront;
			host.NeedsRedraw = true;
		}
		host.Model.SetForceSlim(placement.ForceSlim);
		host.Model.SetCovered(placement.Covered);
		host.SetWindowHidden(placement.Hide);
		HintExclusiveFullscreen(host, flag);
	}

	private void HintExclusiveFullscreen(IslandHost host, bool fullscreen)
	{
		if (_exclusiveHintShown || _settings.HasSeenExclusiveHint || !_settings.GamerOverlay)
		{
			return;
		}
		if (fullscreen && host.Watcher.ExclusiveFullscreen)
		{
			_sawExclusiveGame = true;
		}
		else if (!fullscreen && _sawExclusiveGame)
		{
			_sawExclusiveGame = false;
			_exclusiveHintShown = true;
			_settings = _settings with
			{
				HasSeenExclusiveHint = true
			};
			QueueSave();
			After(800, delegate
			{
				ShowNotice(Loc.T("Game strip not showing?"), Loc.T("Set the game to borderless or windowed fullscreen."), null, _metrics.HudSeconds + 6f, NoticeGlyph.Warning);
			});
		}
	}

	private void OnTrayMessage(uint mouseMessage)
	{
		bool flag;
		switch (mouseMessage)
		{
		case 514u:
			OpenSettings();
			return;
		case 123u:
		case 517u:
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			ShowMenu();
		}
	}

	public void ReleaseTray()
	{
		try
		{
			_bar?.ReleaseRoom();
			_taskbar.Restore();
		}
		catch (Exception ex)
		{
			Log.Write("Taskbar on the way out: " + ex.Message);
		}
		_tray.Dispose();
	}

	private void SyncTaskbar()
	{
		_taskbar.Apply((!_license.IsLocked) ? ((_settings.HideTaskbar || _bar != null) ? TaskbarControl.Mode.Hidden : ((_settings.AutoHideTaskbarOnSide && _hosts.Any((IslandHost h) => h.SideWanted)) ? TaskbarControl.Mode.AutoHide : TaskbarControl.Mode.Normal)) : TaskbarControl.Mode.Normal, FullscreenActive);
	}

	private SettingsContext BuildSettingsContext()
	{
		return new SettingsContext(PackageIdentity.IsPackaged, _notifications.Access == NotificationAccess.Allowed, () => StartupRegistration.IsEnabledQuick, StartupRegistration.Set, Win32.GetMonitors().Count, FpsService.HasPermission, FpsService.IsGroupMemberKnown, FpsService.GrantPermission, () => _store.State, () => _store.Price, _store.WatchForPurchase, delegate
		{
			OnLoop(NoteRatedFromSettings);
		}, WidgetPreview, delegate
		{
			OnLoop(ClearDesktopWidgets);
		}, _media.SeenApps, delegate
		{
			List<string> list = new List<string>();
			list.AddRange(_privacy.Users.Select((SensorUse u) => u.Id));
			list.AddRange(PrivacyService.RecentApps());
			return SensorApps.Distinct(new global::_003C_003Ez__ReadOnlyList<string>(list));
		}, () => _osd.IsHeld || _license.IsLocked);
	}

	private void OpenSettingsAt(string page, string section)
	{
		SettingsWindow.StartAt = (page, section);
		OpenSettings();
	}

	private void OpenSettings()
	{
		SettingsWindow.Show(_settings, BuildSettingsContext(), OnSettingsEdited);
	}

	private void OnSettingsEdited(Func<Settings, Settings> change)
	{
		_settingsEdits.Enqueue(change);
		Wake();
	}

	private void ApplyPendingSettings()
	{
		Settings settings = Interlocked.Exchange(ref _pendingSettings, null);
		bool changed = false;
		if ((object)settings != null)
		{
			settings = KeepRating(settings, ref changed);
		}
		if ((object)settings != null && settings.LastPanel != _settings.LastPanel)
		{
			settings = settings with
			{
				LastPanel = _settings.LastPanel
			};
			changed = true;
		}
		Settings settings2 = settings ?? _settings;
		Func<Settings, Settings> result;
		while (_settingsEdits.TryDequeue(out result))
		{
			try
			{
				settings2 = result(settings2);
				changed = true;
			}
			catch (Exception ex)
			{
				Log.Write("Settings edit skipped: " + ex.Message);
			}
		}
		if ((object)settings != null || changed)
		{
			Settings settings3 = _settings;
			_settings = settings2;
			if (changed)
			{
				QueueSave();
			}
			ApplySettings(settings2, settings3);
			SettingsWindow.IslandSettingsChanged(settings2);
		}
	}

	private static bool SlimsWhenCovered(Settings s)
	{
		return s.SlimWhenCovered;
	}

	private float DrawerRadius(Settings s, float share)
	{
		return _metrics.ExpandedRadius * share * Corners.FromPercent(s.CornerRoundness);
	}

	private void ApplySettings(Settings s, Settings? previous)
	{
		ApplyAssistant(s);
		ApplyResourceSaverSettings(s);
		if ((object)previous != null && s.Language != previous.Language)
		{
			Loc.Apply(s.Language);
			foreach (IslandHost host in _hosts)
			{
				host.Renderer.ReloadFonts();
				host.NeedsRedraw = true;
			}
		}
		Theme theme = Theme.Resolve(s.Surface, s.Accent);
		if (_bar != null)
		{
			_bar.Renderer.Theme = theme;
			_bar.Renderer.Flared = s.TaskbarFlare;
			_bar.NeedsRedraw = true;
			if (!TaskbarRenderer.SameFrame(_bar.Style, BarStyles.Parse(s.TaskbarStyle)))
			{
				_barRebuild = true;
			}
		}
		LiquidMorph.Fill = theme.Pill.WithAlpha((byte)(theme.Glass ? 217 : byte.MaxValue));
		GlassLook.Apply(s.GlassBlur);
		if ((object)previous != null && s.GlassBlur != previous.GlassBlur)
		{
			foreach (IslandHost host2 in _hosts)
			{
				host2.NeedsRedraw = true;
			}
		}
		_recorder.RecordMicrophone = s.RecordMicrophone;
		_recorder.RecordPcSound = s.RecordPcSound;
		_media.SetSources(s.MediaSourceMode, s.MediaSourceApps);
		_privacy.SetIgnored(s.PrivacyIgnoredApps);
		_mic.SetIgnored(s.PrivacyIgnoredApps);
		ClockFormat.Mode = ClockFormat.Parse(s.TimeFormat);
		WeatherLook.Current = WeatherLook.Parse(s.WeatherLook);
		_webPlayer.SetTheme(Theme.Resolve(s.Surface, s.Accent), DrawerRadius(s, 1f));
		if ((object)previous == null || s.WebExtensions != previous.WebExtensions)
		{
			_webPlayer.SetExtensions(s.WebExtensions);
		}
		if ((object)previous == null || s.DesktopWidgets != previous.DesktopWidgets)
		{
			SyncDesktopWidgets();
		}
		RefreshDesktopTiles();
		if ((object)previous != null && (s.Todos != previous.Todos || s.DesktopWidgets != previous.DesktopWidgets || s.Reminders != previous.Reminders))
		{
			SettingsWindow.IslandListsChanged((Settings open) => open with
			{
				Todos = s.Todos,
				DesktopWidgets = s.DesktopWidgets,
				Reminders = s.Reminders
			});
		}
		_phoneDrawerInstance?.SetLook(theme, DrawerRadius(s, 0.6f));
		foreach (IslandHost host3 in _hosts)
		{
			host3.Renderer.Theme = theme;
			host3.Renderer.OpenScale = s.OpenScale;
			host3.Renderer.RoundedBars = s.Visualizer == "bars";
			host3.Renderer.NetworkInBits = s.NetworkInBits;
			host3.Renderer.TemperatureInFahrenheit = s.StatsFahrenheit ?? s.WeatherFahrenheit;
			host3.Renderer.AlbumBackground = MusicCardStyle.AlbumBackground(s.MusicBackground);
			host3.Renderer.ProgressBar = MusicCardStyle.Bar(s.ProgressBar);
			host3.Model.TimeScale = AnimationPace.TimeScale(s.AnimationSpeed);
			host3.SetAcrylic(theme.Acrylic && !_glassOff);
			host3.OpenDelays = HoverDelays.FromMilliseconds(s.HoverDelayMs);
			ApplyAccessibility(host3);
			host3.Model.SlimWhenCovered = SlimsWhenCovered(s);
			host3.Model.HiddenUntilHover = s.HiddenUntilHover;
			host3.Model.TitleInPill = s.TitleInPill;
			host3.Model.IdleWidth = IdleFace.Width(IdleFace.Parse(s.IdleShows), IslandMetrics.Default.IdleWidth);
			host3.Model.CornerRoundness = Corners.FromPercent(s.CornerRoundness);
			host3.Model.TopGap = s.TopGapDip;
			host3.Model.Notch = s.Shape == IslandShape.Notch;
			host3.Renderer.StripBars = s.OverlayBars;
			host3.Renderer.StripBackdrop = StripLook.Parse(s.GameStripBackground);
			host3.Model.SetOverlayWidth(OverlayWidth(s, host3));
			host3.Model.ShelfEnabled = s.ShelfEnabled;
			host3.Model.ClipboardEnabled = s.ClipboardEnabled;
			host3.Model.NotificationsEnabled = s.NotificationsPanel;
			host3.Model.WebEnabled = s.WebPanel;
			host3.Model.CameraEnabled = s.CameraEnabled;
			host3.Model.PhoneEnabled = s.PhoneShare;
			host3.Model.ControlsEnabled = s.ControlsPanel;
			host3.Model.LauncherEnabled = s.LauncherPanel;
			host3.Model.DeckEnabled = s.DeckPanel;
			host3.Model.ChatEnabled = ChatConfigured(s);
			host3.Model.AgentsEnabled = s.AgentsEnabled || DemoHud == "agents";
			host3.Model.RemembersPanel = s.OpenOn != "main";
		}
		if (!s.CameraEnabled)
		{
			_camera.Stop();
		}
		if ((object)previous != null && s.ReplaceVolumeFlyout != previous.ReplaceVolumeFlyout && !_license.IsLocked)
		{
			if (s.ReplaceVolumeFlyout)
			{
				_osd.Apply();
			}
			else
			{
				_osd.Restore();
			}
		}
		if ((object)previous != null && (s.Position != previous.Position || s.EdgeMargin != previous.EdgeMargin || s.TopGap != previous.TopGap || s.AllMonitors != previous.AllMonitors || s.Monitor != previous.Monitor || s.SidePosition != previous.SidePosition || s.Size != previous.Size || s.OpenSize != previous.OpenSize))
		{
			OnDisplayChanged(screensChanged: false);
		}
		else if ((object)previous != null && IslandHost.StripRoom(s) != IslandHost.StripRoom(previous))
		{
			foreach (IslandHost host4 in _hosts)
			{
				host4.Retarget(host4.Monitor, s);
				host4.Model.SetOverlayWidth(OverlayWidth(s, host4));
			}
		}
		_timer.FocusSeconds = Math.Max(60, s.FocusMinutes * 60);
		_timer.BreakSeconds = Math.Max(60, s.BreakMinutes * 60);
		_clipboard.Capacity = Math.Clamp(s.ClipboardHistorySize, 3, 50);
		_clipboard.KeepFor = TimeSpan.FromHours(Math.Clamp(s.ClipboardKeepHours, 1, 720));
		foreach (IslandHost host5 in _hosts)
		{
			host5.Renderer.ClipboardList = s.ClipboardList;
		}
		_clipboard.Enabled = s.ClipboardEnabled;
		_shelf.Enabled = s.ShelfEnabled;
		_calendar.SetSource(s.CalendarIcsUrl);
		bool flag = s.WeatherLocation.Trim().Length == 0 && GuessedCity.Value != null;
		SettingsWindow.DayClockColour = DayClock.ParseColour(s.DayClockColor);
		_weather.AirWanted = WidgetInUse(s, WidgetTiles.Air);
		_pinger.Configure(s.PingHost);
		_siteChecker.Configure(WatchLists.ParseSites(s.SitesWatch));
		_rates.Configure(s.CurrencyWatch);
		_weather.Configure((!WeatherInUse(s)) ? "" : (flag ? GuessedCity.Value : s.WeatherLocation), s.WeatherLatitude, s.WeatherLongitude, s.WeatherFahrenheit, flag);
		_lyrics.Configure(s.ShowLyrics && !_license.IsLocked);
		_notifications.Enabled = s.MirrorNotifications;
		ApplyIntegrationSettings(s, previous);
		SyncWidgetRows();
		if (((object)previous == null || !s.Hotkeys.SequenceEqual(previous.Hotkeys)) && !_license.IsLocked)
		{
			_hotkeys.Apply(s.Hotkeys);
			if (_hotkeys.Substituted.TryGetValue("mic-mute", out string muteKey) && muteKey != s.MuteKeyAnnounced)
			{
				ShowNotice(Loc.T("Mic mute is on {0}", muteKey), Loc.T("Another app already uses the usual shortcut."), null, 6f);
				_settingsEdits.Enqueue((Settings x) => x with
				{
					MuteKeyAnnounced = muteKey
				});
			}
		}
		_needsRedraw = true;
	}

	private void SaveLastPanel()
	{
		foreach (IslandHost host in _hosts)
		{
			CardPanel lastPanel = host.Model.LastPanel;
			if (lastPanel == _savedPanel)
			{
				continue;
			}
			_savedPanel = lastPanel;
			_settings = _settings with
			{
				LastPanel = lastPanel.ToString()
			};
			QueueSave();
			{
				foreach (IslandHost host2 in _hosts)
				{
					host2.Model.LastPanel = lastPanel;
				}
				break;
			}
		}
	}

	private void QueueSave()
	{
		lock (_saveGate)
		{
			if (_saveDisposed)
			{
				return;
			}
			_savePending = true;
			_saveTimer ??= new Timer(delegate
			{
				FlushPendingSave();
			}, null, -1, -1);
			_saveTimer.Change(150, -1);
		}
	}

	private void FlushPendingSave()
	{
		lock (_saveFlushGate)
		{
			while (true)
			{
				lock (_saveGate)
				{
					if (!_savePending || _saveDisposed)
					{
						return;
					}
					_savePending = false;
				}
				try
				{
					Settings.SaveLatest(() => Volatile.Read(in _settings));
				}
				catch (Exception ex)
				{
					Log.Write("Settings save (queued): " + ex.Message);
				}
				lock (_saveGate)
				{
					if (!_savePending || _saveDisposed)
					{
						return;
					}
				}
			}
		}
	}

	private void FlushAndDisposeSave()
	{
		bool shouldFlush;
		Timer? timer;
		lock (_saveGate)
		{
			_saveDisposed = true;
			shouldFlush = _savePending;
			_savePending = false;
			timer = _saveTimer;
			_saveTimer = null;
		}
		timer?.Dispose();
		lock (_saveFlushGate)
		{
			if (shouldFlush)
			{
				try
				{
					Settings.SaveLatest(() => Volatile.Read(in _settings));
				}
				catch (Exception ex)
				{
					Log.Write("Settings save (dispose): " + ex.Message);
				}
			}
		}
	}

	private void ShowSurfaceRevertNotice()
	{
		if (SurfaceTrial.TakeRevertNotice() != null)
		{
			SettingsWindow.Tell(_settings, "Back to Black", "Moku closed while using a see-through surface, so it's back to Black. You can try it again in Settings > Appearance.");
		}
	}

	private void ShowWelcomeOnce()
	{
		if (!_settings.HasSeenWelcome)
		{
			_settings = _settings with
			{
				HasSeenWelcome = true
			};
			QueueSave();
			After(1500, OpenWelcome);
		}
	}

	private void OpenWelcome()
	{
		_openedSinceWelcome = false;
		SettingsWindow.ShowWelcome(_settings, BuildSettingsContext(), delegate(Settings updated)
		{
			Interlocked.Exchange(ref _pendingSettings, updated);
			Wake();
		}, () => _openedSinceWelcome, delegate
		{
			Log.Write("Welcome: closed.");
		});
	}

	private void StartTour()
	{
		_settingsEdits.Enqueue((Settings s) => s with
		{
			HasSeenTour = true
		});
		IslandHost host = Primary;
		IslandMetrics metrics = _metrics;
		List<TourStep> steps = new List<TourStep>
		{
			new TourStep(Island, Loc.T("This is Moku"), Loc.T("Rest your pointer on the island for a moment and it opens. Move away and it closes. It never takes your clicks."), delegate
			{
				OnLoop(delegate
				{
					foreach (IslandHost host2 in _hosts)
					{
						host2.HoldOpen(open: false);
						host2.CloseCard();
					}
				});
			}),
			new TourStep(Card, Loc.T("Everything in one card"), Loc.T("The tabs along the top: music, files, clipboard, widgets, calls, controls and your apps. Scroll over the card or click a tab to switch."), delegate
			{
				OnLoop(delegate
				{
					host.Model.SetPanel(CardPanel.Media);
					host.HoldOpen(open: true);
				});
			}),
			new TourStep(Card, Loc.T("A shelf for files"), Loc.T("Drag any file onto the island. It holds it while you find the right folder, and Phone sends it to your phone over your Wi-Fi."), delegate
			{
				OnLoop(delegate
				{
					host.Model.SetPanel(CardPanel.Shelf);
					host.HoldOpen(open: true);
				});
			}),
			new TourStep(Card, Loc.T("Copy once, keep it"), Loc.T("Everything you copy is here for hours, even after a restart. Pin a line to keep it for good."), delegate
			{
				OnLoop(delegate
				{
					host.Model.SetPanel(CardPanel.Clipboard);
					host.HoldOpen(open: true);
				});
			}),
			new TourStep(Island, Loc.T("In games, it gets out of the way"), Loc.T("In a game the island becomes a slim strip with your FPS, CPU and GPU, or hides completely. Your mouse stays in the game."), delegate
			{
				OnLoop(delegate
				{
					foreach (IslandHost host3 in _hosts)
					{
						host3.HoldOpen(open: false);
						host3.CloseCard();
					}
				});
			}),
			new TourStep(Tray, Loc.T("Settings live here"), Loc.T("Right-click the Moku icon next to the clock for settings, and to take this tour again."))
		};
		_hudUntil = 0.0;
		SettingsWindow.ShowTour(_settings, steps, delegate
		{
			OnLoop(delegate
			{
				foreach (IslandHost host4 in _hosts)
				{
					host4.HoldOpen(open: false);
					host4.CloseCard();
				}
				Log.Write("Tour: done.");
			});
		});
		Rect Card()
		{
			RECT rECT2 = host.IslandScreenRect();
			float num = (float)(rECT2.Right - rECT2.Left) / Math.Max(1f, metrics.CompactWidth);
			float openScale = _settings.OpenScale;
			float num2 = metrics.ExpandedWidth * num * openScale;
			float num3 = (host.TopGap + metrics.MaxExpandedHeight * openScale) * num;
			return new Rect((double)(rECT2.Left + rECT2.Right) / 2.0 - (double)(num2 / 2f), rECT2.Top, num2, num3);
		}
		Rect Island()
		{
			RECT rECT = host.IslandScreenRect();
			return new Rect(rECT.Left, rECT.Top, rECT.Right - rECT.Left, rECT.Bottom - rECT.Top);
		}
		static Rect Tray()
		{
			nint num4 = Win32.FindWindowExW(0, 0, "Shell_TrayWnd", null);
			nint num5 = ((num4 == 0) ? 0 : Win32.FindWindowExW(num4, 0, "TrayNotifyWnd", null));
			if (num5 != 0 && Win32.GetWindowRect(num5, out var lpRect))
			{
				return new Rect(lpRect.Left, lpRect.Top, lpRect.Right - lpRect.Left, lpRect.Bottom - lpRect.Top);
			}
			int systemMetrics = Win32.GetSystemMetrics(0);
			int systemMetrics2 = Win32.GetSystemMetrics(1);
			return new Rect(systemMetrics - 260, systemMetrics2 - 48, 250.0, 44.0);
		}
	}

	private LyricsDrawer CreateLyricsDrawer()
	{
		LyricsDrawer lyricsDrawer = new LyricsDrawer(() => new LyricsView(_media.Snapshot, _lyrics.Current, _settings.ShowLyrics && !_license.IsLocked, _lyricsSourceIsMusic), delegate
		{
			_settingsEdits.Enqueue((Settings s) => s with
			{
				ShowLyrics = true
			});
			Wake();
		}, delegate(double progress)
		{
			_media.Seek(progress);
		});
		lyricsDrawer.SetArtwork(CopyArtwork(_artwork));
		lyricsDrawer.Changed += Wake;
		return lyricsDrawer;
	}

	private static SKImage? CopyArtwork(SKImage? art)
	{
		if (art == null)
		{
			return null;
		}
		try
		{
			using SKBitmap sKBitmap = SKBitmap.FromImage(art);
			return (sKBitmap == null) ? null : SKImage.FromBitmap(sKBitmap.Copy());
		}
		catch (Exception ex)
		{
			Log.Write("Lyrics artwork: " + ex.Message);
			return null;
		}
	}

	private void ToggleLyricsDrawer()
	{
		foreach (IslandHost host in _hosts)
		{
			host.CloseCard();
		}
		LyricsDrawer.Toggle(Primary.IslandScreenRect());
	}

	private bool IsMusicSource(MediaSnapshot snapshot, string trackKey)
	{
		string text = ((snapshot.AppId.Contains("msedgewebview2", StringComparison.OrdinalIgnoreCase) && _webPlayer.IsAlive) ? _webPlayer.PageHost : null);
		if (trackKey == _lyricsSourceTrack && snapshot.Album == _lyricsSourceAlbum && text == _lyricsSourcePage)
		{
			return _lyricsSourceIsMusic;
		}
		_lyricsSourceTrack = trackKey;
		_lyricsSourceAlbum = snapshot.Album;
		_lyricsSourcePage = text;
		IReadOnlyList<string> readOnlyList2;
		if (text != null || !LyricsSource.IsBrowser(snapshot.AppId) || snapshot.Album.Trim().Length != 0)
		{
			IReadOnlyList<string> readOnlyList = Array.Empty<string>();
			readOnlyList2 = readOnlyList;
		}
		else
		{
			readOnlyList2 = BrowserWindows.Titles();
		}
		IReadOnlyList<string> browserTitles = readOnlyList2;
		_lyricsSourceIsMusic = LyricsSource.IsMusic(snapshot.AppId, snapshot.Album, text, browserTitles);
		return _lyricsSourceIsMusic;
	}

	private void SyncLyrics(MediaSnapshot snapshot, string trackKey)
	{
		bool num = _settings.ShowLyrics && !_license.IsLocked && snapshot.HasSession && snapshot.Timeline.HasDuration && snapshot.Title.Length > 0 && IsMusicSource(snapshot, trackKey);
		TimeSpan timeSpan = snapshot.Timeline.Duration;
		if (trackKey == _lyricsLengthTrack)
		{
			timeSpan = Lyrics.SteadyLength(_lyricsLength, timeSpan);
		}
		_lyricsLengthTrack = trackKey;
		_lyricsLength = timeSpan;
		string text = trackKey + "|" + (int)Math.Round(timeSpan.TotalSeconds);
		if (num)
		{
			_lyrics.Request(text, snapshot.Artist, snapshot.Title, snapshot.Album, timeSpan);
		}
		LyricsService.Result current = _lyrics.Current;
		bool flag = num && current.Key == text && (current.Sheet?.Synced ?? false);
		bool flag2 = _lyricsDrawerInstance?.IsOpen ?? false;
		foreach (IslandHost host in _hosts)
		{
			if (host.Renderer.LyricsAvailable != flag || host.Renderer.LyricsOpen != flag2)
			{
				host.NeedsRedraw = true;
			}
			host.Renderer.LyricsAvailable = flag;
			host.Renderer.LyricsOpen = flag2;
		}
	}

	private void SyncMedia()
	{
		MediaSnapshot snapshot = _media.Snapshot;
		double totalSeconds = _clock.Elapsed.TotalSeconds;
		if (snapshot.HasSession)
		{
			_mediaGoneAt = -1.0;
		}
		else if (_mediaGoneAt < 0.0)
		{
			_mediaGoneAt = totalSeconds;
		}
		bool waiting = !snapshot.HasSession && totalSeconds - _mediaGoneAt < 3.0;
		if (waiting)
		{
			_needsRedraw = true;
		}
		ForEachModel(delegate(IslandModel m)
		{
			m.SetMedia(snapshot.HasSession || waiting);
		});
		SyncMusicResting(snapshot, totalSeconds);
		if ((object)snapshot != _keyedSnapshot)
		{
			_keyedSnapshot = snapshot;
			_snapshotTrackKey = snapshot.AppId + "|" + snapshot.Title + "|" + snapshot.Artist;
			_snapshotLyricsKey = _snapshotTrackKey + "|" + (int)Math.Round(snapshot.Timeline.Duration.TotalSeconds);
		}
		string snapshotTrackKey = _snapshotTrackKey;
		if (snapshotTrackKey != _lastTrackKey)
		{
			if (_lastTrackKey.Length > 0 && snapshot.HasSession)
			{
				foreach (IslandHost host in _hosts)
				{
					if (host.Model.Mode == IslandMode.Compact)
					{
						host.Model.Pulse();
					}
				}
			}
			_lastTrackKey = snapshotTrackKey;
			_needsRedraw = true;
		}
		try
		{
			SyncLyrics(snapshot, snapshotTrackKey);
		}
		catch (Exception ex)
		{
			Log.Write("Lyrics sync: " + ex);
		}
		if (_media.TryTakeArtwork(ref _artworkVersion, out SKImage image))
		{
			_artwork?.Dispose();
			_artwork = image;
			_lyricsDrawerInstance?.SetArtwork(CopyArtwork(image));
			_needsRedraw = true;
		}
	}

	private void SyncMusicCard(double seconds)
	{
		bool flag = false;
		foreach (IslandHost host in _hosts)
		{
			flag |= !host.WindowHidden && host.Model.Mode == IslandMode.Expanded && host.Model.Panel == CardPanel.Media;
		}
		try
		{
			_musicApp.Sync(_media.Snapshot.HasSession ? _media.Snapshot.AppId : "", flag, seconds);
		}
		catch (Exception ex)
		{
			Log.Write("Music app: " + ex.Message);
		}
		MusicVolume musicVolume = new MusicVolume(_musicApp.Available, _musicApp.Level, _musicApp.Muted, _musicVolumeShownUntil);
		foreach (IslandHost host2 in _hosts)
		{
			if (host2.Renderer.MusicVolume != musicVolume)
			{
				host2.Renderer.MusicVolume = musicVolume;
				if (flag)
				{
					host2.NeedsRedraw = true;
				}
			}
			host2.Renderer.SourceIcon = (NoSourceBadge ? null : _musicApp.Icon);
			SKPoint? sKPoint = host2.CardPointer();
			if (sKPoint != host2.Renderer.Pointer)
			{
				host2.Renderer.Pointer = sKPoint;
				host2.NeedsRedraw = true;
			}
		}
		_hotkeys.ArmDelete((object)HoveredNotice() != null);
	}

	private NoticeEntry? HoveredNotice()
	{
		foreach (IslandHost host in _hosts)
		{
			if (host.Model.Panel != CardPanel.Notifications)
			{
				continue;
			}
			SKPoint? pointer = host.Renderer.Pointer;
			if (pointer.HasValue)
			{
				SKPoint valueOrDefault = pointer.GetValueOrDefault();
				Hit hit = host.Renderer.HitTest(valueOrDefault.X, valueOrDefault.Y);
				IslandHit kind = hit.Kind;
				bool flag = (((uint)(kind - 53) <= 1u || kind == IslandHit.NoticeOpen || kind == IslandHit.NoticeIcon) ? true : false);
				if (flag && hit.Index < _renderedNotices.Count)
				{
					return _renderedNotices[hit.Index];
				}
			}
		}
		return null;
	}

	private void SyncTimer(double now)
	{
		TimerPhase? timerPhase = _timer.Tick(now);
		if (timerPhase.HasValue)
		{
			TimerPhase valueOrDefault = timerPhase.GetValueOrDefault();
			ShowHud(HudKind.TimerDone, _metrics.BatteryHudSeconds, (valueOrDefault == TimerPhase.Focus) ? Loc.T("Focus done, take a break") : Loc.T("Break over"));
			ForEachModel(delegate(IslandModel m)
			{
				m.SetTimerRunning(_timer.IsActive);
			});
			RefreshDesktopTile(WidgetTiles.Timer);
			Alarm.PlayOnce(_settings.TimerTone, Alarm.DefaultTimerTone);
		}
	}

	private void TrimIfIdle(bool near)
	{
		double totalSeconds = _clock.Elapsed.TotalSeconds;
		if (WarmingUp(totalSeconds))
		{
			return;
		}
		bool flag = _nextTrimAt < 600.0;
		bool flag2 = _trimSoon && !near && totalSeconds - _quietSince >= 5.0;
		if (!flag2 && (totalSeconds < _nextTrimAt || (!flag && totalSeconds - _quietSince < 120.0)))
		{
			if (totalSeconds - _quietSince >= 120.0 && totalSeconds >= _nextHandBackAt)
			{
				_nextHandBackAt = totalSeconds + 120.0;
			}
			else if (WarmUpDebug && _trimSoon && totalSeconds - _trimWaitLoggedAt >= 10.0)
			{
				_trimWaitLoggedAt = totalSeconds;
				Log.Write($"Memory: the Settings sweep waits (near {near}, quiet {totalSeconds - _quietSince:0} s)");
			}
		}
		else
		{
			if (WarmUpDebug)
			{
				Log.Write($"Memory: swept ({(flag2 ? "Settings let go" : (flag ? "startup" : "every ten minutes"))}), quiet {totalSeconds - _quietSince:0} s");
			}
			bool afterSettings = flag2;
			SweepMemory(totalSeconds, afterSettings);
		}
	}

	private void SweepMemory(double now, bool afterSettings = false)
	{
		_nextHandBackAt = now + 120.0;
		_trimSoon = false;
		_nextTrimAt = now + 600.0;
		if (afterSettings)
		{
			GC.Collect(2, GCCollectionMode.Optimized, blocking: false, compacting: false);
		}
	}

	private static IReadOnlyList<T> Drawn<T>(IReadOnlyList<T> live, IReadOnlyList<T> last) where T : class
	{
		if (live.Count == last.Count)
		{
			bool flag = true;
			for (int i = 0; i < live.Count && flag; i++)
			{
				flag = live[i] == last[i];
			}
			if (flag)
			{
				return last;
			}
		}
		return new global::_003C_003Ez__ReadOnlyArray<T>(live.ToArray());
	}

	private static int LiveIndex<T>(IReadOnlyList<T> drawn, int shown, IReadOnlyList<T> live) where T : class
	{
		if (shown < 0 || shown >= drawn.Count)
		{
			return -1;
		}
		T val = drawn[shown];
		for (int i = 0; i < live.Count; i++)
		{
			if (live[i] == val)
			{
				return i;
			}
		}
		return -1;
	}

	private int ClipboardIndex(int shown)
	{
		return LiveIndex(_renderedClipboard, shown, _clipboard.Entries);
	}

	private int ShelfIndex(int shown)
	{
		return LiveIndex(_renderedShelf, shown, _shelf.Items);
	}

	private string[] ShelfPaths()
	{
		return _shelf.Items.Select((ShelfItem i) => i.Path).ToArray();
	}

	private void ClickShelfFile(int index)
	{
		bool flag = (Win32.GetKeyState(17) & 0x8000) != 0;
		if (_shelfSelection.Active || flag)
		{
			_shelfSelection = _shelfSelection.Toggle(_shelf.Items[index].Path);
		}
		else
		{
			_shelf.Open(index);
		}
	}

	private bool CopyShelfFiles(IslandHost host)
	{
		if (host.Model.Mode != IslandMode.Expanded || host.Model.Panel != CardPanel.Shelf)
		{
			return false;
		}
		Hit hit = host.HitUnderCursor();
		if (hit.Kind == IslandHit.ShelfItem)
		{
			int num = ShelfIndex(hit.Index);
			if (num >= 0)
			{
				IReadOnlyList<string> paths = _shelfSelection.ToDrag(ShelfPaths(), _shelf.Items[num].Path);
				UiThread.Post(delegate
				{
					Exception ex2 = default(Exception);
					try
					{
						StringCollection stringCollection = new StringCollection();
						foreach (string item in paths)
						{
							stringCollection.Add(item);
						}
						DataObject dataObject = new DataObject();
						dataObject.SetFileDropList(stringCollection);
						Clipboard.SetDataObject(dataObject, copy: true);
						string what = ((paths.Count == 1) ? Path.GetFileName(paths[0]) : $"{Loc.T("Files")}: {paths.Count}");
						OnLoop(delegate
						{
							ShowNotice(Loc.T("Copied"), what, null, 0f, NoticeGlyph.Files);
						});
					}
					catch (Exception ex) when (((Func<bool>)delegate
					{
						// Could not convert BlockContainer to single expression
						ex2 = ex;
						return ((ex2 is ExternalException || ex2 is IOException) ? 1 : 0) != 0;
					}).Invoke())
					{
						Log.Write("Copy shelf files: " + ex2.Message);
						OnLoop(delegate
						{
							ShowNotice(Loc.T("Could not copy"), ex2.Message, null, 0f, NoticeGlyph.Warning);
						});
					}
				});
				return true;
			}
		}
		return false;
	}

	private ClipboardEntry? DrawnClip(int shown)
	{
		if (shown < 0 || shown >= _renderedClipboard.Count)
		{
			return null;
		}
		return _renderedClipboard[shown];
	}

	private PanelContent BuildPanelContent(double seconds)
	{
		IReadOnlyList<ShelfItem> shelf = (_renderedShelf = Drawn(_shelf.Items, _renderedShelf));
		bool isDragOver = _shelf.IsDragOver;
		IReadOnlyList<ClipboardEntry> clipboard = (_renderedClipboard = Drawn(ClipboardShown(), _renderedClipboard));
		float clipboardScroll = _clipboardScroll;
		string? current = _clipboard.Current;
		string? clipboardCopied = ((seconds < _clipboardCopiedUntil) ? _clipboardCopiedText : null);
		IReadOnlyList<NoticeEntry> notices = (_renderedNotices = _notices.Entries);
		float noticesScroll = _noticesScroll;
		WebState web = new WebState(_renderedWebTiles = _webTiles.Tiles, _webPlayer.SiteKey, _webPlayer.IsOpen, _webPlayer.IsAlive);
		bool shelfEnabled = _settings.ShelfEnabled;
		bool phoneTabAvailable = _settings.PhoneShare && !_license.IsLocked;
		PomodoroTimer timer = _timer;
		IReadOnlyList<CalendarEvent> events = (_eventsShown = ((DemoHud == "devices") ? DemoMeeting() : _calendar.Upcoming(DateTimeOffset.Now, 2)));
		string calendarStatus = ((_settings.CalendarIcsUrl.Length == 0) ? Loc.T("Add an .ics link in settings") : ((_calendar.LastError.Length > 0) ? Loc.T("Calendar unavailable") : Loc.T("No upcoming events")));
		WeatherSnapshot snapshot = _weather.Snapshot;
		RemindersState reminders = new RemindersState(_renderedReminders = Drawn(_reminders.Items, _renderedReminders), _remindersOpen, DateTimeOffset.Now);
		StatsSnapshot snapshot2 = _stats.Snapshot;
		IReadOnlyList<WidgetTiles> widgets = ShownWidgets(_settings);
		float? fps = (_hosts.Any((IslandHost h) => h.GameInFront) ? _fps.Fps : ((float?)null));
		OverlayItem overlayItems = _settings.OverlayItems;
		CallState call = CallStateNow(seconds);
		ObsState obs = (((_recorder.IsRecording || DemoRec) && !_obs.State.Active) ? new ObsState(Connected: true, Recording: true, Streaming: false, _recorder.IsRecording ? _recorder.Since : 0.0, 0.0, "Screen") : _obs.State);
		IReadOnlyList<Quote> quotes = _ticker.Quotes;
		string tickerStatus = ((!_ticker.Enabled || _ticker.Quotes.Count != 0) ? "" : ((_ticker.LastError.Length > 0) ? _ticker.LastError : Loc.T("Loading prices")));
		IReadOnlyList<Tile> tiles = _tiles.Tiles;
		PhoneShareState phone = ((DemoHud == "phone") ? DemoPhone.Value with
		{
			Receiving = _phoneReceiving
		} : PhoneState());
		IReadOnlyList<AudioMixerEntry> mixerEntries = (_renderedMixer = _audioMixer.Entries);
		float mixerContent = ((mixerEntries.Count == 0) ? 0f : ((float)mixerEntries.Count * 46f - 6f));
		_mixerScroll = ListScroll.Clamp(_mixerScroll, mixerContent, 136f);
		AudioMixerState mixerState = (_mixerOpen ? new AudioMixerState(true, mixerEntries, _mixerScroll, _mixerDraggingKey?.Key) : AudioMixerState.Closed);
		ControlsState controls = new ControlsState(_brightness.Snapshot, _audio.Snapshot, _nightLightOn, _nightLightAvailable, _radio.IsOn, _radio.IsAvailable, _wifi.IsOn, _wifi.IsAvailable, _focusOn, _focusAvailable, _power.Snapshot, _powerModeName, BatteryDetail(), ControlTileList(), _outputName, _inputName, _mic.Snapshot, mixerState, _mixerIconFn ?? (_mixerIconFn = _audioMixer.IconFor));
		LauncherState launcher = new LauncherState(_launcher.Slots, _recorder.IsRecording, ScreenRecorder.IsSupported, _galleryItemsFn ?? (_galleryItemsFn = _gallery.Items), _galleryThumbFn ?? (_galleryThumbFn = _gallery.Thumbnail));
		IReadOnlyList<DownloadProgress> active = _downloads.Active;
		IReadOnlyList<ExportProgress> active2 = _exports.Active;
		PrivacySnapshot privacy = (_settings.ShowPrivacyIndicator ? _privacy.Snapshot : PrivacySnapshot.Empty);
		CameraFrame? frame = _camera.Frame;
		CameraState state = _camera.State;
		bool callPreview = _callPreview;
		string outputName = _outputName;
		string inputName = _inputName;
		DevicePickerState picker = _picker;
		ChatPanelState chat = ChatPanel();
		AgentsPanelState agents = AgentsPanel();
		Func<string, SKImage?> shelfThumbnail = _shelfThumbFn ?? (_shelfThumbFn = _shelfThumbnails.Thumbnail);
		float shelfScroll = Math.Clamp(_shelfScroll, 0f, Math.Max(0, _shelf.Items.Count - 1));
		ClipFilter clipFilter = _clipFilter;
		IReadOnlyList<Snippet> snippets;
		if (!(DemoHud == "clipboard") || _settings.Snippets.Count != 0)
		{
			snippets = _settings.Snippets;
		}
		else
		{
			IReadOnlyList<Snippet> demoSnippets = DemoSnippets;
			snippets = demoSnippets;
		}
		return new PanelContent(shelf, isDragOver, clipboard, clipboardScroll, current, clipboardCopied, notices, noticesScroll, web, shelfEnabled, phoneTabAvailable, timer, seconds, events, calendarStatus, snapshot, reminders, snapshot2, widgets, fps, overlayItems, call, obs, quotes, tickerStatus, tiles, phone, controls, launcher, active, active2, privacy, frame, state, callPreview, outputName, inputName, picker, chat, agents, shelfThumbnail, shelfScroll, clipFilter, snippets, WidgetExtrasNow(), _noticeOpen, _settings.ShowPrivacyIndicator ? _privacy.Heeded : null, IdleNow(seconds), _deckPanel, _shelfSelection);
	}

	private void ClickNotice(IslandHost host, NoticeEntry entry)
	{
		if ((object)entry == _noticeOpen)
		{
			_noticeOpen = null;
			return;
		}
		if (!host.Renderer.NoticeIsCut(entry))
		{
			OpenNotice(entry);
			return;
		}
		_noticeOpen = entry;
		float? num = host.Renderer.NoticeRevealFor(entry, _noticesScroll);
		if (num.HasValue)
		{
			float valueOrDefault = num.GetValueOrDefault();
			_noticesScroll = valueOrDefault;
		}
	}

	private static void OpenNotice(NoticeEntry entry)
	{
		Action action = entry.Action;
		if (action != null)
		{
			action();
		}
		else
		{
			NotificationService.OpenSender(entry.Item);
		}
	}

	private void ToggleSnippet(string text)
	{
		EditSnippets(delegate(IReadOnlyList<Snippet> list)
		{
			if (list.Any((Snippet n) => n.Text == text))
			{
				return list.Where((Snippet n) => n.Text != text).ToArray();
			}
			int num = 0;
			Snippet[] array = new Snippet[1 + list.Count];
			foreach (Snippet item in list)
			{
				array[num] = item;
				num++;
			}
			array[num] = new Snippet(ClipFilters.NameFor(text), text);
			return array;
		});
	}

	private void EditSnippets(Func<IReadOnlyList<Snippet>, IReadOnlyList<Snippet>> change)
	{
		_settingsEdits.Enqueue(delegate(Settings s)
		{
			IReadOnlyList<Snippet> readOnlyList = change(s.Snippets);
			SettingsWindow.SnippetsChanged(readOnlyList);
			return s with
			{
				Snippets = readOnlyList
			};
		});
		Wake();
	}

	private void SyncActivities(double seconds)
	{
		_downloads.Sample();
		_exports.Sample();
		_call.Observe(_mic.Snapshot.InUse || DemoCall.Length > 0, seconds);
		WarnIfMicMuted();
		SyncCallExtras(seconds);
		SyncIntegrations(seconds);
		SyncAgents(seconds);
		LiveActivity activity = ((_settings.ShowCallActivity && _call.InCall) ? LiveActivity.Call : (IslandCapture.ShowRecordingPill(_recorder.IsRecording, _obs.State.Active || DemoRec, IslandCapture.CanAppear(_captureInput.HideChosen, _captureInput.GlassReadsScreen)) ? LiveActivity.Recording : (AgentsLive ? LiveActivity.Agent : (_exports.Any ? LiveActivity.Export : ((_settings.ShowDownloadActivity && _downloads.Any) ? LiveActivity.Download : LiveActivity.None)))));
		ForEachModel(delegate(IslandModel m)
		{
			m.SetActivity(AssistantActivity(m, activity));
		});
		bool num = _settings.CameraEnabled && _callPreview && _hosts.Any((IslandHost h) => !h.WindowHidden && h.Model.Mode == IslandMode.Expanded && h.Model.Panel == CardPanel.Call);
		if (_callPreview && !_hosts.Any((IslandHost h) => h.Model.Panel == CardPanel.Call && (h.Model.Mode == IslandMode.Expanded || h.Model.IsAnimating)))
		{
			_callPreview = false;
		}
		if (_shelfSelection.Active && !_hosts.Any((IslandHost h) => h.Model.Panel == CardPanel.Shelf && (h.Model.Mode == IslandMode.Expanded || h.Model.IsAnimating)))
		{
			_shelfSelection = ShelfSelection.None;
		}
		if (num)
		{
			_camera.Start();
		}
		else
		{
			_camera.Stop();
		}
	}

	private void WarnIfMicMuted()
	{
		MicSnapshot snapshot = _mic.Snapshot;
		if (!snapshot.InUse || !snapshot.Muted)
		{
			_mutedMicWarned = false;
		}
		else
		{
			if (_mutedMicWarned)
			{
				return;
			}
			_mutedMicWarned = true;
			string text = ((snapshot.App.Length > 0) ? snapshot.App : Loc.T("An app"));
			ShowNotice(Loc.T("Your mic is muted"), Loc.T("{0} is listening but hears nothing. Click to unmute.", text), delegate
			{
				OnLoop(delegate
				{
					if (_mic.Snapshot.Muted)
					{
						Log.Write("Microphone " + (_mic.ToggleMute() ? "muted" : "unmuted") + " from the muted-mic notice");
					}
				});
			}, _metrics.NotificationSeconds + 4f, NoticeGlyph.Warning);
		}
	}

	private void OnMicChanged()
	{
		MicSnapshot snapshot = _mic.Snapshot;
		_privacy.SetMicrophone(snapshot.InUse, _mic.Users);
		if (snapshot.Muted != _lastMicMuted)
		{
			_lastMicMuted = snapshot.Muted;
			Log.Write("Microphone is now " + (snapshot.Muted ? "muted" : "live"));
			if (_settings.ShowMicHud)
			{
				ShowHud(snapshot.Muted ? HudKind.MicMuted : HudKind.MicLive, _metrics.HudSeconds);
			}
		}
		Wake();
	}

	private void OnDownloadCompleted(string name)
	{
		if (_settings.ShowDownloadActivity)
		{
			ShowHud(HudKind.DownloadDone, _metrics.HudSeconds + 1f, name);
		}
	}

	private void SyncFps()
	{
		ForegroundWatcher foregroundWatcher = _hosts.FirstOrDefault((IslandHost h) => !h.WindowHidden && h.Model.OverlayActive)?.Watcher;
		_stats.SetFocus(foregroundWatcher?.OccludingPid ?? 0, foregroundWatcher?.FullscreenPid ?? 0, (foregroundWatcher != null && foregroundWatcher.ForegroundIsGame) ? foregroundWatcher.ForegroundPid : 0);
		if (foregroundWatcher == null || !_settings.OverlayFps)
		{
			_fps.Stop();
			return;
		}
		_fps.SetTargets(foregroundWatcher.OccludingPid, foregroundWatcher.FullscreenPid, foregroundWatcher.ForegroundIsGame ? foregroundWatcher.ForegroundPid : 0);
		_fps.Start();
		_fps.Sample();
	}

	private bool GameStripShown()
	{
		return _hosts.Any((IslandHost h) => !h.WindowHidden && h.Model.OverlayActive);
	}

	private bool StripStatsShown()
	{
		if (GameStripShown())
		{
			if (!_settings.OverlayFps)
			{
				return OverlayLayout.NeedsStats(_settings.OverlayItems);
			}
			return true;
		}
		return false;
	}

	private bool StatsVisible()
	{
		if (!StatsOnIsland() && !DesktopTileSeen(WidgetTiles.Stats))
		{
			return _deck.PhoneActive;
		}
		return true;
	}

	private bool StatsOnIsland()
	{
		if (!IdleFace.NeedsStats(IdleFaceNow) || !_hosts.Any(IdleFaceShown))
		{
			return _hosts.Any((IslandHost h) => !h.WindowHidden && ((h.Model.OverlayActive && OverlayLayout.NeedsStats(_settings.OverlayItems)) || (h.Model.Mode == IslandMode.Expanded && h.Model.Panel == CardPanel.Widgets && ShownWidgets(_settings).Contains(WidgetTiles.Stats))));
		}
		return true;
	}

	private bool MusicShown(bool reduceMotion)
	{
		if (!_media.Snapshot.IsPlaying)
		{
			return false;
		}
		foreach (IslandHost host in _hosts)
		{
			if (host.Model.ReduceMotion == reduceMotion && (host.Model.Mode == IslandMode.Compact || (host.Model.Mode == IslandMode.Expanded && host.Model.Panel == CardPanel.Media)))
			{
				return true;
			}
		}
		return false;
	}

	private void RenderLoop()
	{
		_loopThreadId = Environment.CurrentManagedThreadId;
		nint[] handles = Array.Empty<nint>();
		long num = Stopwatch.GetTimestamp();
		bool flag = Environment.GetEnvironmentVariable("MOKU_LOOP_DEBUG") == "1";
		double num2 = ((Environment.GetEnvironmentVariable("MOKU_TEST_DEVICE_LOSS") == "1") ? (_clock.Elapsed.TotalSeconds + 8.0) : double.MaxValue);
		int num3 = 0;
		int num4 = 0;
		int num5 = 0;
		double result;
		double num6 = ((double.TryParse(Environment.GetEnvironmentVariable("MOKU_LOOP_DEBUG_SECONDS"), CultureInfo.InvariantCulture, out result) && result >= 1.0) ? result : 10.0);
		double num7 = _clock.Elapsed.TotalSeconds + num6;
		List<double> list = new List<double>();
		double num8 = 0.0;
		double num9 = 0.0;
		int num10 = 0;
		while (_running)
		{
			try
			{
				long num11 = (flag ? Stopwatch.GetTimestamp() : 0);
				if (!Primary.Window.PumpMessages())
				{
					break;
				}
				long num12 = (flag ? Stopwatch.GetTimestamp() : 0);
				if (flag)
				{
					num3++;
					if (_clock.Elapsed.TotalSeconds >= num7)
					{
						IslandHost primary = Primary;
						list.Sort();
						object obj;
						if (list.Count != 0)
						{
							DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(34, 4);
							defaultInterpolatedStringHandler.AppendLiteral(" gaps p50=");
							defaultInterpolatedStringHandler.AppendFormatted(list[list.Count / 2], "0.0");
							defaultInterpolatedStringHandler.AppendLiteral(" p95=");
							defaultInterpolatedStringHandler.AppendFormatted(list[(int)((double)list.Count * 0.95)], "0.0");
							defaultInterpolatedStringHandler.AppendLiteral(" max=");
							defaultInterpolatedStringHandler.AppendFormatted(list[list.Count - 1], "0.0");
							defaultInterpolatedStringHandler.AppendLiteral(" ms, draw ");
							defaultInterpolatedStringHandler.AppendFormatted((num4 == 0) ? 0.0 : (num8 / (double)num4), "0.00");
							defaultInterpolatedStringHandler.AppendLiteral(" ms,");
							obj = defaultInterpolatedStringHandler.ToStringAndClear();
						}
						else
						{
							obj = "";
						}
						string value = (string)obj;
						num8 = 0.0;
						list.Clear();
						Log.Write($"loop: {(double)num3 / num6:0.0} iterations/s, {(double)num4 / num6:0.0} renders/s, {num5} skipped,{value} mode={primary.Model.Mode} panel={primary.Model.Panel} gc0={GC.CollectionCount(0)} gc2={GC.CollectionCount(2)} mem={GC.GetTotalMemory(forceFullCollection: false) / 1048576}MB quiet={_clock.Elapsed.TotalSeconds - _quietSince:0}s overlay={primary.Model.OverlayActive} animating={primary.Model.IsAnimating}/{primary.Renderer.Animating} stats={StatsVisible()} obs={_obs.State.Active} downloads={_downloads.NeedsSampling} call={_call.InCall} timer={_timer.IsRunning} hidden={primary.WindowHidden}");
						num3 = 0;
						num4 = 0;
						num5 = 0;
						num7 += num6;
					}
				}
				if (_clock.Elapsed.TotalSeconds > num2)
				{
					num2 = double.MaxValue;
					Primary.Gpu.SimulateDeviceLoss();
					_bar?.SimulateDeviceLoss();
				}
				ApplyPendingSettings();
				ApplyPendingHud();
				_notices.ReleaseRetired(ShownOnHud);
				_gallery.Sweep();
				_shelfThumbnails.Sweep();
				ApplyPendingDemo();
				Action result2;
				while (_loopWork.TryDequeue(out result2))
				{
					try
					{
						result2();
					}
					catch (Exception ex)
					{
						Log.Write("Loop work: " + ex);
					}
				}
				if (_displayChanged && _clock.Elapsed.TotalSeconds >= _displayRetryAt)
				{
					_displayChanged = false;
					OnDisplayChanged();
				}
				if (_rebindAudio)
				{
					_rebindAudio = false;
					_audio.Rebind();
					_audioMixer.Rebind();
				}
				if (_rebindMic)
				{
					_rebindMic = false;
					_mic.Rebind();
				}
				if (_refreshMic)
				{
					_refreshMic = false;
					_mic.Refresh();
				}
				SyncMedia();
				double seconds = _clock.Elapsed.TotalSeconds;
				SyncTimer(seconds);
				SyncLockKeys(seconds);
				SyncReminders(seconds);
				SyncWidgets(seconds);
				if (_clipboardCopiedText != null)
				{
					if (seconds < _clipboardCopiedUntil + 0.05)
					{
						_needsRedraw = true;
					}
					else
					{
						_clipboardCopiedText = null;
					}
				}
				int shelfRows = (_shelf.Items.Count + 3) / 4;
				bool near = false;
				bool flag2 = false;
				bool flag3 = seconds >= _nextTopCheckAt;
				if (flag3)
				{
					_nextTopCheckAt = seconds + 0.5;
					SyncTaskbar();
				}
				foreach (IslandHost host2 in _hosts)
				{
					host2.Watcher.Poll();
					host2.Model.SetShelfRows(shelfRows);
					ApplyOcclusion(host2);
					if (!host2.WindowHidden)
					{
						if (flag3)
						{
							KeepOnTop(host2);
						}
						host2.PollCursor(seconds, out var near2);
						near = near || near2;
						flag2 |= host2.Hovered;
						if (host2.Hovered)
						{
							_openedSinceWelcome = true;
						}
					}
				}
				SyncWarmUp(seconds, near, flag2);
				TipAfterFirstOpen(flag2);
				SyncResourceSaver(seconds);
				bool flag4 = _hosts.Any((IslandHost h) => h.Occlusion == Occlusion.Fullscreen);
				bool flag5 = flag4 && !Win32.CursorShowing();
				_webPlayer.SetPassThrough(flag5);
				_webPlayer.SetKeepGameInFront(flag4);
				LiquidMorph.Suppressed = flag4 || flag5 || !_profile.Morph;
				_chatDrawerInstance?.SetPassThrough(flag5);
				_phoneDrawerInstance?.SetPassThrough(flag5);
				_lyricsDrawerInstance?.SetPassThrough(flag5);
				if (flag2 && _hudKind == HudKind.Notification && _hudUntil > seconds)
				{
					if (_noticeHoveredSince < 0.0)
					{
						_noticeHoveredSince = seconds;
						_noticeHoverLeft = 0.0;
					}
					// Resting on a notice opens it in the Notifications card, when that card is on;
					// otherwise the notice itself waits under the pointer.
					if (seconds - Math.Max(_noticeHoveredSince, _noticeFlippedAt) >= 0.5 && NoticeOpensCard())
					{
						OpenCardFromNotice();
					}
					else
					{
						// The countdown stands still under the pointer. A notice that arrives or is flipped
						// to meanwhile can only add time.
						_noticeHoverLeft = Math.Max(_noticeHoverLeft, Math.Max(_hudUntil - seconds, NoticeDuration.LeaveGraceSeconds));
						_hudUntil = seconds + _noticeHoverLeft;
					}
				}
				else
				{
					_noticeHoveredSince = -1.0;
				}
				double hudRemaining = _hudUntil - seconds;
				ForEachModel(delegate(IslandModel m)
				{
					m.SetHud(hudRemaining > 0.0, _hudKind);
				});
				SyncLockedIntro(seconds);
				long timestamp = Stopwatch.GetTimestamp();
				float dt = (float)((double)(timestamp - num) / (double)Stopwatch.Frequency);
				num = timestamp;
				bool flag6 = false;
				bool onBattery = OnBattery;
				foreach (IslandHost host3 in _hosts)
				{
					host3.Gpu.SyncInterval = host3.Pacer.Interval(SaverSyncInterval(host3, onBattery));
					host3.Model.Update(dt);
					flag6 |= (host3.Model.IsAnimating || host3.Renderer.Animating) && !host3.WindowHidden;
				}
				bool flag7 = flag6;
				SyncCustomTaskbar(seconds, dt, flag3, FullscreenActive, ref near);
				flag6 |= BarAnimating || ResourceFading;
				long num13 = (flag ? Stopwatch.GetTimestamp() : 0);
				SyncMusicCard(seconds);
				bool num14 = StatsVisible();
				bool flag8 = StripStatsShown();
				if (num14)
				{
					_stats.Sample(_profile.StatsEvery(flag8 ? 0.1 : 0.9));
					foreach (IslandHost host4 in _hosts)
					{
						if (host4.Renderer.OverlayNeededWidth > 0f)
						{
							host4.Model.SetOverlayWidth(Math.Clamp(host4.Renderer.OverlayNeededWidth, 76f, host4.MaxStripWidth));
						}
					}
				}
				SyncFps();
				SyncActivities(seconds);
				SyncIdleFace(seconds);
				SyncRating(seconds);
				SaveLastPanel();
				SurfaceTrial.Tick();
				long num15 = (flag ? Stopwatch.GetTimestamp() : 0);
				bool flag9 = false;
				bool flag10 = false;
				bool flag11 = false;
				_dirtyHosts.Clear();
				bool hasConcurrentSecondary = false;
				IslandHost primaryHost = Primary;
				foreach (IslandHost host in _hosts)
				{
					if (host.WindowHidden)
					{
						host.NeedsRedraw = true;
						continue;
					}
					flag9 = true;
					if (!host.Model.IsAnimating && !host.Renderer.Animating && !_needsRedraw && !host.NeedsRedraw)
					{
						continue;
					}
					_dirtyHosts.Add(host);
					if (host != primaryHost && !host.Renderer.Theme.Acrylic)
					{
						hasConcurrentSecondary = true;
					}
				}
				if (_dirtyHosts.Count > 0)
				{
					MediaSnapshot sharedMedia = _media.Snapshot;
					DateTimeOffset sharedWall = DateTimeOffset.Now;
					HudKind hudKind = _hudKind;
					bool flag12 = (uint)(hudKind - 2) <= 2u;
					string message = (flag12 ? BatteryDetail() : _hudMessage);
					NoticeStack<HudNotice> hudStack = _hudStack;
					HudContent sharedHud = new HudContent(_hudKind, _audio.Snapshot, _power.Snapshot, _brightness.Snapshot, _hudDevice, hudStack.Current?.Item, message, _hudColor, _hudLock, hudStack.Index, hudStack.Count);
					PanelContent sharedPanels = BuildPanelContent(seconds);
					SKImage? artwork = _artwork;
					bool runConcurrent = _dirtyHosts.Count >= 2 && hasConcurrentSecondary;
					_concurrentRenders.Clear();
					_hostRenderResults.Clear();
					ExceptionDispatchInfo? renderError = null;
					if (runConcurrent)
					{
						foreach (IslandHost host in _dirtyHosts)
						{
							if (host != primaryHost && !host.Renderer.Theme.Acrylic)
							{
								IslandHost currentHost = host;
								bool wasAnimating = currentHost.Model.IsAnimating || currentHost.Renderer.Animating;
								_concurrentRenders.Add((currentHost, Task.Run(delegate
								{
									long timestamp2 = Stopwatch.GetTimestamp();
									try
									{
										currentHost.Render(delegate(SKCanvas canvas)
										{
											currentHost.Renderer.Draw(canvas, currentHost.Scale, currentHost.StageWidthDip, currentHost.Model, sharedMedia, artwork, sharedHud, sharedPanels, sharedWall, seconds);
										});
										return (Stopwatch.GetElapsedTime(timestamp2).TotalMilliseconds, (ExceptionDispatchInfo?)null);
									}
									catch (Exception ex)
									{
										return (0.0, ExceptionDispatchInfo.Capture(ex));
									}
								}), wasAnimating));
							}
						}
						foreach (IslandHost host in _dirtyHosts)
						{
							if (host == primaryHost || host.Renderer.Theme.Acrylic)
							{
								IslandHost currentHost = host;
								bool wasAnimating = currentHost.Model.IsAnimating || currentHost.Renderer.Animating;
								long timestamp2 = Stopwatch.GetTimestamp();
								try
								{
									currentHost.Render(delegate(SKCanvas canvas)
									{
										currentHost.Renderer.Draw(canvas, currentHost.Scale, currentHost.StageWidthDip, currentHost.Model, sharedMedia, artwork, sharedHud, sharedPanels, sharedWall, seconds);
									});
									_hostRenderResults.Add((currentHost, Stopwatch.GetElapsedTime(timestamp2).TotalMilliseconds, wasAnimating));
								}
								catch (Exception ex)
								{
									renderError ??= ExceptionDispatchInfo.Capture(ex);
								}
							}
						}
						foreach ((IslandHost Host, Task<(double ElapsedMs, ExceptionDispatchInfo? Error)> Task, bool WasAnimating) entry in _concurrentRenders)
						{
							(double elapsedMs, ExceptionDispatchInfo? err) = entry.Task.GetAwaiter().GetResult();
							if (err != null)
							{
								renderError ??= err;
							}
							else
							{
								_hostRenderResults.Add((entry.Host, elapsedMs, entry.WasAnimating));
							}
						}
						_concurrentRenders.Clear();
						renderError?.Throw();
					}
					else
					{
						foreach (IslandHost host in _dirtyHosts)
						{
							IslandHost currentHost = host;
							bool wasAnimating = currentHost.Model.IsAnimating || currentHost.Renderer.Animating;
							long timestamp2 = Stopwatch.GetTimestamp();
							currentHost.Render(delegate(SKCanvas canvas)
							{
								currentHost.Renderer.Draw(canvas, currentHost.Scale, currentHost.StageWidthDip, currentHost.Model, sharedMedia, artwork, sharedHud, sharedPanels, sharedWall, seconds);
							});
							_hostRenderResults.Add((currentHost, Stopwatch.GetElapsedTime(timestamp2).TotalMilliseconds, wasAnimating));
						}
					}
					foreach ((IslandHost host, double elapsedMs, bool flag13) in _hostRenderResults)
					{
						if (host.Gpu.LastFrameSkipped)
						{
							flag11 = true;
							num5++;
							continue;
						}
						double lastWorkMs = host.Gpu.LastWorkMs;
						if (flag)
						{
							num8 += elapsedMs;
						}
						if ((flag13 || host.Renderer.LiveFrames) && seconds > 10.0)
						{
							bool slowed = host.Pacer.Slowed;
							host.Pacer.Frame(lastWorkMs, host.RefreshHz, SaverSyncInterval(host, onBattery));
							if (host.Pacer.Slowed != slowed)
							{
								Log.Write(host.Pacer.Slowed ? $"Frames run slow ({lastWorkMs:0.0} ms): drawing at half rate to stay even" : "Frames are quick again: full rate");
							}
						}
						num4++;
						if (host == primaryHost)
						{
							LiquidMorph.Island = host.VisibleIslandScreenRect();
							LiquidMorph.IslandWindow = host.Window.Handle;
						}
						flag10 = true;
						if (flag)
						{
							double totalMilliseconds = _clock.Elapsed.TotalMilliseconds;
							if (num9 > 0.0 && totalMilliseconds - num9 < 500.0)
							{
								list.Add(totalMilliseconds - num9);
							}
							num9 = totalMilliseconds;
						}
					}
					_hostRenderResults.Clear();
				}
				bool flag14 = flag10;
				bool flag15 = RenderCustomTaskbar();
				flag10 = flag10 || flag15;
				_needsRedraw = false;
				if (flag && Stopwatch.GetElapsedTime(num11).TotalMilliseconds > 40.0)
				{
					long timestamp3 = Stopwatch.GetTimestamp();
					GpuCompositionHost gpu = Primary.Gpu;
					Log.Write($"slow pass {Ms(num11, timestamp3):0} ms: messages {Ms(num11, num12):0}, work+input+models {Ms(num12, num13):0}, sync {Ms(num13, num15):0}, draw {Ms(num15, timestamp3):0} [island {(flag14 ? gpu.LastFrameReport : "no frame")}] [bar {((!flag15) ? "no frame" : _bar?.LastFrameReport)}] (panel={Primary.Model.Panel} mode={Primary.Model.Mode})");
				}
				if (!flag9)
				{
					num10 = 0;
					TrimIfIdle(near: false);
					OverlayWindow.WaitForInputOrHandles(handles, 100u);
					num = Stopwatch.GetTimestamp();
					continue;
				}
				if (!(flag7 || flag2))
				{
					TaskbarHost? bar = _bar;
					if (bar == null || !bar.InUse)
					{
						goto IL_10cb;
					}
				}
				_quietSince = seconds;
				goto IL_10cb;
				IL_10cb:
				if (flag6)
				{
					OverlayWindow.WaitForInputOrHandles(handles, (!flag10) ? (flag11 ? 4u : 2u) : 0u);
				}
				else if ((MusicShown(reduceMotion: false) && !_profile.StillDecor) || _hosts.Any((IslandHost h) => !h.WindowHidden && h.Renderer.LiveFrames))
				{
					double totalSeconds = _clock.Elapsed.TotalSeconds;
					if (_hosts.Any((IslandHost h) => h.Model.Mode == IslandMode.Expanded))
					{
						_quietSince = totalSeconds;
					}
					TrimIfIdle(near);
					if (_nextMusicFrameAt < totalSeconds - MusicFrameSeconds)
					{
						_nextMusicFrameAt = totalSeconds;
					}
					OverlayWindow.WaitForInputOrTime((_nextMusicFrameAt - totalSeconds) * 1000.0);
					double totalSeconds2 = _clock.Elapsed.TotalSeconds;
					if (totalSeconds2 >= _nextMusicFrameAt - 0.001)
					{
						_needsRedraw = true;
						_nextMusicFrameAt = Math.Max(_nextMusicFrameAt + MusicFrameSeconds, totalSeconds2);
					}
					num = Stopwatch.GetTimestamp();
				}
				else
				{
					TrimIfIdle(near);
					uint val = (near ? 50u : _profile.IdleWaitMs);
					if (hudRemaining > 0.0)
					{
						val = Math.Min(val, (uint)Math.Max(1.0, hudRemaining * 1000.0));
					}
					if (_lockedIntroUntil > seconds)
					{
						val = Math.Min(val, (uint)Math.Max(1.0, (_lockedIntroUntil - seconds) * 1000.0));
					}
					bool flag16 = ChatRunning(_settings) && _hosts.Any((IslandHost h) => h.Model.Mode == IslandMode.Expanded && h.Model.Panel == CardPanel.Chat);
					if (flag8 || _timer.IsRunning || StatsOnIsland() || LiveTilesOpen() || AgentsLive || _call.InCall || _downloads.NeedsSampling || _exports.NeedsSampling || _obs.State.Active || _recorder.IsRecording || DemoRec || flag16 || MusicShown(reduceMotion: true) || (_profile.StillDecor && MusicShown(reduceMotion: false)))
					{
						double num16 = _profile.StatsEvery((double)(flag8 ? 100u : 1000u) / 1000.0);
						double num17 = Math.Min(_nextSecondFrameAt - seconds, num16);
						if (num17 <= 0.0)
						{
							_needsRedraw = true;
							_nextSecondFrameAt = seconds + num16;
							num17 = num16;
						}
						val = Math.Min(val, (uint)Math.Max(1.0, num17 * 1000.0));
					}
					val = Math.Min(val, IdleFaceWaitMs(seconds));
					val = Math.Min(val, MusicRestWaitMs(seconds));
					OverlayWindow.WaitForInputOrHandles(handles, val);
					num = Stopwatch.GetTimestamp();
				}
				num10 = 0;
			}
			catch (Exception value2)
			{
				if (++num10 >= 50)
				{
					throw;
				}
				if (num10 == 1 || num10 % 10 == 0)
				{
					Log.Write($"Loop pass failed ({num10} in a row): {value2}");
				}
				_needsRedraw = true;
				OverlayWindow.WaitForInputOrHandles(handles, 100u);
				num = Stopwatch.GetTimestamp();
			}
		}
		static double Ms(long from, long to)
		{
			return (double)(to - from) * 1000.0 / (double)Stopwatch.Frequency;
		}
	}

	public void Dispose()
	{
		FlushAndDisposeSave();
		SystemEvents.UserPreferenceChanged -= OnWindowsPreferenceChanged;
		_store.Dispose();
		DisposeIntegrations();
		_tray.Dispose();
		_osd.Dispose();
		DisposeCustomTaskbar();
		DisposeParkedTray();
		_network?.Dispose();
		_taskbar.Dispose();
		_reminderWake?.Dispose();
		lock (_timers)
		{
			foreach (Timer timer in _timers)
			{
				timer.Dispose();
			}
		}
		_camera.Dispose();
		_downloads.Dispose();
		_privacy.Dispose();
		_mic.Dispose();
		DisposeAssistant();
		DisposeResourceSaver();
		_radio.Dispose();
		_wifi.Dispose();
		_fps.Dispose();
		_hotkeys.Dispose();
		_clipboard.Dispose();
		_shelf.Dispose();
		_calendar.Dispose();
		_weather.Dispose();
		_pinger.Dispose();
		_siteChecker.Dispose();
		_rates.Dispose();
		_screenTime.Save();
		DisposeWidgets();
		_lyrics.Dispose();
		_lyricsDrawerInstance?.Dispose();
		_stats.Dispose();
		_deck.Dispose();
		_notifications.Dispose();
		_hudNotification?.Icon?.Dispose();
		_bluetooth.Dispose();
		_brightness.Dispose();
		_power.Dispose();
		_audio.Dispose();
		_audioMixer.Dispose();
		_media.Dispose();
		_musicApp.Dispose();
		_shelfThumbnails.Dispose();
		_barArt?.Dispose();
		_barArt = null;
		_artwork?.Dispose();
		DisposeWarmUps();
		foreach (IslandHost host in _hosts)
		{
			host.Dispose();
		}
		_hosts.Clear();
		LiquidMorph.Shutdown();
		UiThread.Shutdown();
		OverlayWindow.ReleasePreciseTimers();
	}

	private void OnDeckHit(IslandHost host, IslandHit kind, int index)
	{
		switch (kind)
		{
		case IslandHit.DeckToggle:
			ToggleDeck(host);
			break;
		case IslandHit.DeckAddPhone:
			_deck.ShowCode();
			HoldDeckCard(host);
			break;
		case IslandHit.DeckCancelCode:
			_deck.HideCode();
			ReleaseDeckHost();
			break;
		case IslandHit.DeckAllow:
			_deck.Answer(allow: true);
			break;
		case IslandHit.DeckRefuse:
			_deck.Answer(allow: false);
			break;
		case IslandHit.DeckRemovePhone:
			if (index >= 0 && index < _deckPanel.Phones.Count)
			{
				_deck.RemovePhone(_deckPanel.Phones[index].Id);
			}
			break;
		case IslandHit.DeckNetwork:
			OpenFile("ms-settings:network-status");
			break;
		case IslandHit.DeckTutorial:
			OpenFile("https://youtu.be/JvnfP3iuAA8");
			break;
		}
		Wake();
	}

	private void ToggleDeck(IslandHost host)
	{
		DeckState state = _deck.State;
		if ((uint)(state - 1) <= 1u)
		{
			_deck.TurnOff();
			ReleaseDeckHost();
			_deckApps = Array.Empty<DeckApp>();
			lock (_deckChoicesGate)
			{
				_deckChoices = null;
				return;
			}
		}
		RefreshDeckApps();
		RefreshDeckReadings();
		HoldDeckCard(host);
		_deck.TurnOn(_deckBridge ?? (_deckBridge = new DeckBridge(this)));
	}

	private void HoldDeckCard(IslandHost host)
	{
		if (_deckHost != host)
		{
			ReleaseDeckHost();
		}
		_deckHost = host;
		host.Model.SetPanel(CardPanel.Deck);
		host.HoldOpen(open: true);
	}

	private void ReleaseDeckHost()
	{
		_deckHost?.Release();
		_deckHost = null;
	}

	private void SyncDeck()
	{
		DeckState state = _deck.State;
		if (state == DeckState.Off && _deckPanel.State == DeckState.Off)
		{
			return;
		}
		_deck.Tick();
		DeckPanelState deckPanelState = BuildDeckPanel(state);
		if (deckPanelState != _deckPanel)
		{
			_deckPanel = deckPanelState;
			_needsRedraw = true;
			foreach (IslandHost host in _hosts)
			{
				host.Renderer.DeckLive = state == DeckState.On;
			}
		}
		if (_deckHost != null && state == DeckState.On && deckPanelState.Modules.Length == 0 && (object)deckPanelState.Pending == null)
		{
			ReleaseDeckHost();
		}
		if (_deck.PhoneActive)
		{
			double nowSec = _clock.Elapsed.TotalSeconds;
			if (nowSec - _lastDeckReadingAt >= 0.25)
			{
				_lastDeckReadingAt = nowSec;
				RefreshDeckReadings();
			}
		}
	}

	private DeckPanelState BuildDeckPanel(DeckState state)
	{
		DateTimeOffset now = DateTimeOffset.UtcNow;
		DeckPhoneRow[] array = _deck.Devices.Select(delegate(DeckDevice d)
		{
			string id = d.Id;
			string name = d.Name;
			DateTimeOffset? lastSeen = d.LastSeen;
			int live;
			if (lastSeen.HasValue)
			{
				DateTimeOffset valueOrDefault = lastSeen.GetValueOrDefault();
				live = (((now - valueOrDefault).TotalSeconds < 6.0) ? 1 : 0);
			}
			else
			{
				live = 0;
			}
			return new DeckPhoneRow(id, name, (byte)live != 0);
		}).ToArray();
		IReadOnlyList<DeckPhoneRow> phones = _deckPanel.Phones;
		IReadOnlyList<DeckPhoneRow> readOnlyList2;
		if (phones == null || !phones.SequenceEqual(array))
		{
			IReadOnlyList<DeckPhoneRow> readOnlyList = array;
			readOnlyList2 = readOnlyList;
		}
		else
		{
			readOnlyList2 = phones;
		}
		IReadOnlyList<DeckPhoneRow> phones2 = readOnlyList2;
		return new DeckPanelState(state, _deck.Modules, _deck.Pending, phones2, _deck.TypedCode, "https://youtu.be/JvnfP3iuAA8".Length > 0);
	}

	private void RefreshDeckApps()
	{
		IReadOnlyList<string> chosen = _settings.DeckApps;
		(string Path, string Label, byte[] Icon)[] slots = ((string Path, string Label, byte[] Icon)[])((chosen != null) ? ((Array)Array.Empty<(string, string, byte[])>()) : ((Array)_launcher.Slots.Where((LaunchSlot s) => !s.IsEmpty).Select(delegate(LaunchSlot slot)
		{
			using SKData sKData = slot.Icon?.Encode(SKEncodedImageFormat.Png, 100);
			return (Path: slot.Path, Label: slot.Label, Icon: sKData?.ToArray());
		}).ToArray()));
		_deckAppsBuilt = OnShellThread(() => _deckApps = ListDeckApps(chosen, slots, Array.Empty<DeckApp>()));
	}

	private static IReadOnlyList<DeckApp> ListDeckApps(IReadOnlyList<string>? chosen, IReadOnlyList<(string Path, string Label, byte[]? Icon)> slots, IReadOnlyList<DeckApp> known)
	{
		List<DeckApp> apps = new List<DeckApp>();
		HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		if (chosen != null)
		{
			foreach (string path2 in chosen.Where((string p) => !string.IsNullOrWhiteSpace(p)))
			{
				DeckApp deckApp = known.FirstOrDefault((DeckApp a) => string.Equals(a.Path, path2, StringComparison.OrdinalIgnoreCase));
				if ((object)deckApp != null)
				{
					Add(path2, deckApp.Action.Label, deckApp.Icon);
				}
				else
				{
					Add(path2, LaunchSlots.LabelFor(path2), DeckIconPng(path2));
				}
			}
			return apps;
		}
		foreach (var (path3, label2, icon2) in slots)
		{
			Add(path3, label2, icon2);
		}
		foreach (TaskbarPin pin in TaskbarPins.FromWindows())
		{
			if (!apps.Exists((DeckApp a) => a.Action.Label.Contains(pin.Name, StringComparison.OrdinalIgnoreCase) || pin.Name.Contains(a.Action.Label, StringComparison.OrdinalIgnoreCase)))
			{
				Add(pin.Path, pin.Name, DeckIconPng(pin.Path));
			}
		}
		return apps;
		void Add(string path, string label, byte[]? icon)
		{
			if (apps.Count < 48 && seen.Add(path))
			{
				string text = apps.Count.ToString(CultureInfo.InvariantCulture);
				apps.Add(new DeckApp(new DeckAction("app:" + text, label, "apps", text), path, icon));
			}
		}
	}

	private static byte[]? DeckIconPng(string path)
	{
		using SKImage sKImage = LaunchSlots.IconFor(path);
		using SKData sKData = sKImage?.Encode(SKEncodedImageFormat.Png, 100);
		return sKData?.ToArray();
	}

	private static Task<T> OnShellThread<T>(Func<T> read)
	{
		TaskCompletionSource<T> done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
		Thread thread = new Thread((ThreadStart)delegate
		{
			try
			{
				done.SetResult(read());
			}
			catch (Exception ex)
			{
				Log.Write("PC Deck: reading from the shell failed: " + ex.Message);
				done.SetException(ex);
			}
		});
		thread.IsBackground = true;
		thread.Name = "Deck shell";
		thread.SetApartmentState(ApartmentState.STA);
		thread.Start();
		return done.Task;
	}

	private IReadOnlyList<(DeckAppChoice Choice, string Path)> DeckChoices()
	{
		lock (_deckChoicesGate)
		{
			if (_deckChoices == null)
			{
				int index = 0;
				List<(DeckAppChoice, string)> list = new List<(DeckAppChoice, string)>();
				list.AddRange(from app in OnShellThread(InstalledApps.List).GetAwaiter().GetResult()
					select (new DeckAppChoice("choice:" + index++, app.Name), ShellPath: app.ShellPath));
				_deckChoices = new global::_003C_003Ez__ReadOnlyList<(DeckAppChoice, string)>(list);
			}
			return _deckChoices;
		}
	}

	private void EditDeckApps(Func<IReadOnlyList<string>, IReadOnlyList<string>> change)
	{
		TaskCompletionSource<IReadOnlyList<string>> saved = new TaskCompletionSource<IReadOnlyList<string>>(TaskCreationOptions.RunContinuationsAsynchronously);
		OnLoop(delegate
		{
			Func<IReadOnlyList<string>, IReadOnlyList<string>> func = change;
			object obj = _settings.DeckApps;
			if (obj == null)
			{
				List<string> list = new List<string>();
				list.AddRange(_deckApps.Select((DeckApp a) => a.Path));
				obj = new global::_003C_003Ez__ReadOnlyList<string>(list);
			}
			IReadOnlyList<string> readOnlyList = func((IReadOnlyList<string>)obj);
			SaveSettings(_settings with
			{
				DeckApps = readOnlyList
			});
			saved.SetResult(readOnlyList);
		});
		if (saved.Task.Wait(1500))
		{
			IReadOnlyList<DeckApp> known = _deckApps;
			_deckApps = OnShellThread(() => ListDeckApps(saved.Task.Result, Array.Empty<(string, string, byte[])>(), known)).GetAwaiter().GetResult();
		}
	}

	private void RefreshDeckReadings()
	{
		StatsSnapshot snapshot = _stats.Snapshot;
		MediaSnapshot snapshot2 = _media.Snapshot;
		VolumeSnapshot snapshot3 = _audio.Snapshot;
		bool flag = snapshot2.HasSession && snapshot2.Title.Length > 0;
		bool flag2 = snapshot.Memory > 0f;
		bool isRecording = _recorder.IsRecording;
		int? cpu = (flag2 ? new int?((int)MathF.Round(snapshot.Cpu)) : ((int?)null));
		float? gpu = snapshot.Gpu;
		int? gpu2;
		if (gpu.HasValue)
		{
			float valueOrDefault = gpu.GetValueOrDefault();
			gpu2 = (int)MathF.Round(valueOrDefault);
		}
		else
		{
			gpu2 = null;
		}
		_deckStatus = new DeckStatus(cpu, gpu2, flag2 ? new int?((int)MathF.Round(snapshot.Memory)) : ((int?)null), Whole(snapshot.GpuTemp ?? snapshot.CpuTemp), snapshot3.Level, snapshot3.Muted, _mic.Snapshot.Muted, DeckInput.ForegroundIsElevated(), flag ? new DeckMedia(snapshot2.Title, snapshot2.Artist, snapshot2.IsPlaying, snapshot2.Timeline.ProgressAt(DateTimeOffset.Now), snapshot2.Timeline.Duration.TotalSeconds, snapshot2.CanSeek && snapshot2.Timeline.HasDuration, snapshot2.ArtworkVersion) : null, Whole(snapshot.CpuTemp), Whole(snapshot.GpuTemp), isRecording, isRecording ? Math.Max(0.0, _clock.Elapsed.TotalSeconds - _recorder.Since) : 0.0);
		if (snapshot2.ArtworkVersion != _deckArtVersion)
		{
			_deckArtVersion = snapshot2.ArtworkVersion;
			_deckArt = EncodeDeckArt(_media.ArtworkBytes);
		}
	}

	private static int? Whole(float? value)
	{
		if (value.HasValue)
		{
			float valueOrDefault = value.GetValueOrDefault();
			return (int)MathF.Round(valueOrDefault);
		}
		return null;
	}

	private static byte[]? EncodeDeckArt(byte[]? cover)
	{
		if (cover == null)
		{
			return null;
		}
		try
		{
			using SKData data = SKData.CreateCopy(cover);
			using SKCodec sKCodec = SKCodec.Create(data);
			if (sKCodec == null)
			{
				return null;
			}
			using SKBitmap sKBitmap = ImageScale.Decode(sKCodec, 1024);
			if (sKBitmap == null)
			{
				return null;
			}
			using SKImage sKImage = SKImage.FromBitmap(sKBitmap);
			using SKData sKData = sKImage.Encode(SKEncodedImageFormat.Jpeg, 88);
			return sKData?.ToArray();
		}
		catch (Exception ex) when (((ex is ArgumentException || ex is InvalidOperationException) ? 1 : 0) != 0)
		{
			return null;
		}
	}

	private static void WriteDemoPhoto(string path)
	{
		using SKSurface sKSurface = SKSurface.Create(new SKImageInfo(240, 240));
		SKCanvas canvas = sKSurface.Canvas;
		using SKPaint sKPaint = new SKPaint
		{
			IsAntialias = true
		};
		using (SKShader shader = SKShader.CreateLinearGradient(new SKPoint(0f, 0f), new SKPoint(0f, 160f), new SKColor[3]
		{
			new SKColor(43, 26, 94),
			new SKColor(byte.MaxValue, 94, 98),
			new SKColor(byte.MaxValue, 179, 71)
		}, SKShaderTileMode.Clamp))
		{
			sKPaint.Shader = shader;
			canvas.DrawRect(0f, 0f, 240f, 160f, sKPaint);
		}
		sKPaint.Shader = null;
		sKPaint.Color = new SKColor(byte.MaxValue, 224, 138);
		canvas.DrawCircle(120f, 150f, 34f, sKPaint);
		sKPaint.Color = new SKColor(27, 42, 74);
		canvas.DrawRect(0f, 160f, 240f, 80f, sKPaint);
		sKPaint.Color = new SKColor(byte.MaxValue, 179, 71, 128);
		for (int i = 0; i < 6; i++)
		{
			canvas.DrawRect(90 - i * 6, 168 + i * 11, 60 + i * 12, 3f, sKPaint);
		}
		using SKImage sKImage = sKSurface.Snapshot();
		using SKData sKData = sKImage.Encode(SKEncodedImageFormat.Png, 90);
		File.WriteAllBytes(path, sKData.ToArray());
	}

	private IdleShow IdleNow(double seconds)
	{
		IdleFaceKind idleFaceNow = IdleFaceNow;
		return new IdleShow(idleFaceNow, IdleFace.ParsePet(_settings.IdlePet), (idleFaceNow == IdleFaceKind.Pet) ? _pet.At(seconds) : default(PetPose));
	}

	private bool IdleFaceShown(IslandHost host)
	{
		if (!host.WindowHidden && host.Model.Mode == IslandMode.Idle && host.Model.Activity == LiveActivity.None)
		{
			return !_timer.IsActive;
		}
		return false;
	}

	private void SyncIdleFace(double seconds)
	{
		IdleFaceKind idleFaceNow = IdleFaceNow;
		if (idleFaceNow == IdleFaceKind.Empty || !_hosts.Any(IdleFaceShown))
		{
			_idleFaceDrawn = null;
			return;
		}
		string text = IdleFaceShows(idleFaceNow, seconds);
		if (text == _idleFaceDrawn)
		{
			return;
		}
		_idleFaceDrawn = text;
		foreach (IslandHost host in _hosts)
		{
			if (IdleFaceShown(host))
			{
				host.NeedsRedraw = true;
			}
		}
	}

	private string IdleFaceShows(IdleFaceKind face, double seconds)
	{
		DateTimeOffset now = DateTimeOffset.Now;
		string text = ClockFormat.Time(now);
		string text2;
		switch (face)
		{
		case IdleFaceKind.Pet:
			text2 = _pet.At(seconds).ToString();
			break;
		case IdleFaceKind.Date:
			text2 = now.Date.ToString("d");
			break;
		case IdleFaceKind.Weather:
		case IdleFaceKind.TimeWeather:
			text2 = $"{text}|{_weather.Snapshot.HasData}|{Math.Round(_weather.Snapshot.Temperature)}|{_weather.Snapshot.IconAt(now)}";
			break;
		case IdleFaceKind.Battery:
			text2 = $"{text}|{_power.Snapshot.Percent}|{_power.Snapshot.IsCharging}";
			break;
		case IdleFaceKind.Computer:
			text2 = $"{_stats.Snapshot.Cpu:0}|{_stats.Snapshot.CpuTemp:0}|{_stats.Snapshot.Memory:0}";
			break;
		case IdleFaceKind.NextEvent:
			text2 = text + "|" + string.Join(",", from e in _calendar.Upcoming(now, 2)
				select e.Title + e.Start.ToString("t"));
			break;
		default:
			text2 = text;
			break;
		}
		return text2 + $"|{face}|{_settings.IdlePet}|{_settings.ShowPrivacyIndicator && _privacy.Snapshot.Any}";
	}

	private void SyncMusicResting(MediaSnapshot media, double seconds)
	{
		bool flag = media.HasSession && !media.IsPlaying;
		if (!flag)
		{
			_musicPausedAt = -1.0;
		}
		else if (_musicPausedAt < 0.0)
		{
			_musicPausedAt = seconds;
		}
		bool rests = IdleFace.MusicRests(IdleFaceNow, media.HasSession, media.IsPlaying, flag ? (seconds - _musicPausedAt) : 0.0);
		ForEachModel(delegate(IslandModel m)
		{
			m.SetMusicResting(rests);
		});
	}

	private uint MusicRestWaitMs(double seconds)
	{
		if (_musicPausedAt < 0.0 || IdleFaceNow == IdleFaceKind.Empty)
		{
			return uint.MaxValue;
		}
		double num = _musicPausedAt + 2.0 - seconds;
		if (!(num <= 0.0))
		{
			return (uint)Math.Ceiling(num * 1000.0);
		}
		return uint.MaxValue;
	}

	private uint IdleFaceWaitMs(double seconds)
	{
		if (IdleFaceNow == IdleFaceKind.Empty || !_hosts.Any(IdleFaceShown))
		{
			return uint.MaxValue;
		}
		if (IdleFaceNow != IdleFaceKind.Pet)
		{
			return 1000u;
		}
		if (_pet.At(seconds).Action != PetAction.Walk)
		{
			return 250u;
		}
		return 125u;
	}

	private void StartIntegrations()
	{
		_exports.Changed += Wake;
		_exports.Completed += delegate(ExportDone export)
		{
			ShowNotice(Loc.T("Export done"), Loc.T("{0}, {1} in {2}", export.Name, DownloadTracker.FormatSize(export.Bytes), ExportTracker.FormatElapsed(export.Seconds)), null, 0f, NoticeGlyph.Media);
		};
		_shelf.Added += OnShelfAdded;
		_shelf.Overflowed += delegate(int left)
		{
			ShowNotice(Loc.T("The shelf holds {0} files", 12), Loc.Plural(left, "1 file was left out.", "{0} files were left out."), null, 0f, NoticeGlyph.Warning);
		};
		_recorder.Changed += Wake;
		StartCaptureGallery();
		_recorder.Notice += delegate(string text)
		{
			ShowNotice(Loc.T("Recording"), text, null, 0f, NoticeGlyph.Warning);
		};
		_recorder.Finished += delegate(string path, string? error)
		{
			if (error != null)
			{
				ShowNotice(Loc.T("Recording failed"), error, null, 0f, NoticeGlyph.Warning);
			}
			else
			{
				_captures.Enqueue((path, Loc.T("Recording"), "Videos\\Moku"));
				Wake();
			}
		};
		_obs.Changed += Wake;
		_notify.Received += OnNotifyRequest;
		_notify.AgentReceived += OnAgentReport;
		_notify.CustomAgentReceived += OnCustomAgentReport;
		_notify.IsKnownCustomAgent = (string name) => CustomAgents.Find(_settings.CustomAgents, name) != null;
		_notify.TileReceived += OnTileRequest;
		_notify.ShelfReceived += delegate(string path)
		{
			_shelfRequests.Enqueue(path);
			Wake();
		};
		_notify.WebReceived += delegate(string site)
		{
			_webRequests.Enqueue(site);
			Wake();
		};
		_ticker.Changed += Wake;
		_ticker.Alert += delegate(string text)
		{
			ShowNotice(Loc.T("Price alert"), text, null, 0f, NoticeGlyph.Chart);
		};
		_phone.Changed += Wake;
		_phone.Uploaded += delegate(string path)
		{
			_phoneUploads.Enqueue(path);
			Wake();
		};
		_phone.TextReceived += delegate(string text)
		{
			_phoneTexts.Enqueue(text);
			Wake();
		};
		_shelf.Changed += delegate
		{
			_shelfSnapshot = _shelf.Items.ToArray();
		};
		StartChat();
	}

	private void OnTileRequest(TileRequest request)
	{
		lock (_tilesGate)
		{
			_tiles = _tiles.Apply(request, DateTimeOffset.Now);
		}
		if (request.Notify && !request.Remove)
		{
			OnLoop(delegate
			{
				NotificationItem item = new NotificationItem(0u, Loc.T("Script"), "", request.Title, request.Value + ((request.Detail.Length > 0) ? (", " + request.Detail) : ""), null);
				_notices.Add(item);
				SetHudNotice(item, null);
				ShowHud(HudKind.Notification, NoticeHold(item, 5f));
			});
			return;
		}
		Wake();
	}

	private void SyncIntegrations(double seconds)
	{
		SyncCaptureExclusion();
		CheckColorWork(seconds);
		SyncChat(seconds);
		bool flag = PanelShown(CardPanel.Call);
		if (_soundCheck.Listening && (!flag || seconds >= _micTestUntil))
		{
			_soundCheck.StopListening();
		}
		if (flag && (_mic.Peak() > 0.003f || _audio.Peak() > 0.003f))
		{
			_needsRedraw = true;
		}
		bool controlsOpen = ControlsOpen;
		if (!controlsOpen)
		{
			_mixerDraggingKey = null;
			_mixerDrag = null;
		}
		_audioMixer.SetWatching(_mixerOpen && controlsOpen);
		if (_picker.Kind != 0 && !PanelShown(_pickerPanel))
		{
			_picker = DevicePickerState.Closed;
		}
		if (seconds >= _nextClipboardExpireAt)
		{
			_nextClipboardExpireAt = seconds + 60.0;
			_clipboard.Expire();
		}
		if ((flag || (controlsOpen && ControlTiles.NeedsDevices(ControlTileList()))) && seconds >= _nextOutputCheckAt)
		{
			_nextOutputCheckAt = seconds + 5.0;
			ScanDevices();
		}
		if (controlsOpen)
		{
			IslandHost islandHost = _hosts.FirstOrDefault(ShowsControls);
			if (islandHost != null && islandHost != _brightnessHost)
			{
				_brightnessHost = islandHost;
				_brightness.UseScreen(Win32.MonitorDevice(islandHost.Monitor));
			}
		}
		if (controlsOpen && seconds >= _nextMonitorBrightnessAt)
		{
			_nextMonitorBrightnessAt = seconds + 3.0;
			_brightness.RefreshMonitors();
		}
		if (seconds >= _nextNightLightCheckAt && (ControlsOpen || _nextNightLightCheckAt == 0.0))
		{
			_nextNightLightCheckAt = seconds + 1.0;
			bool isAvailable = NightLight.IsAvailable;
			bool flag2 = isAvailable && NightLight.IsOn();
			bool isAvailable2 = FocusAssist.IsAvailable;
			bool flag3 = isAvailable2 && FocusAssist.IsOn();
			string text = PowerMode.Current() ?? "";
			if (text != _powerModeName)
			{
				Wake();
			}
			_powerModeName = text;
			if (isAvailable != _nightLightAvailable || flag2 != _nightLightOn || isAvailable2 != _focusAvailable || flag3 != _focusOn)
			{
				Wake();
			}
			_nightLightAvailable = isAvailable;
			_nightLightOn = flag2;
			_focusAvailable = isAvailable2;
			_focusOn = flag3;
		}
		if (seconds >= _nextTilePruneAt)
		{
			_nextTilePruneAt = seconds + 1.0;
			lock (_tilesGate)
			{
				_tiles = _tiles.Prune(DateTimeOffset.Now);
			}
		}
		bool hasTiles = _tiles.Count > 0;
		ForEachModel(delegate(IslandModel m)
		{
			m.SetTiles(hasTiles);
		});
		string result;
		while (_phoneUploads.TryDequeue(out result))
		{
			_quietShelfAdds.Add(result);
			_shelf.Add(new global::_003C_003Ez__ReadOnlySingleElementList<string>(result));
			_quietShelfAdds.Remove(result);
			ShowNotice(Loc.T("From your phone"), Loc.T("{0} is on the shelf", Path.GetFileName(result)), null, 0f, NoticeGlyph.Phone);
		}
		(string, string, string) result2;
		while (_captures.TryDequeue(out result2))
		{
			OnCaptureSaved(result2.Item1, result2.Item2, result2.Item3);
		}
		while (true)
		{
			if (!_webRequests.TryDequeue(out string site))
			{
				break;
			}
			Uri result3;
			WebSite webSite = _webTiles.Tiles.FirstOrDefault((WebTile t) => t.Site.Key.Equals(site, StringComparison.OrdinalIgnoreCase) || t.Site.Url.Equals(site, StringComparison.OrdinalIgnoreCase))?.Site ?? ((Uri.TryCreate(site, UriKind.Absolute, out result3) && (result3.Scheme == Uri.UriSchemeHttp || result3.Scheme == Uri.UriSchemeHttps)) ? new WebSite("url:" + site, result3.Host, site) : null);
			if ((object)webSite != null)
			{
				_webPlayer.Open(webSite, Primary.IslandScreenRect(), Primary.Scale);
			}
		}
		string result4;
		while (_shelfRequests.TryDequeue(out result4))
		{
			_quietShelfAdds.Add(result4);
			_shelf.Add(new global::_003C_003Ez__ReadOnlySingleElementList<string>(result4));
			_quietShelfAdds.Remove(result4);
			if (!MediaInfo.IsMedia(result4) || !_settings.MediaInfoOnDrop)
			{
				ShowNotice(Loc.T("On the shelf"), Path.GetFileName(result4), null, 0f, NoticeGlyph.Files);
			}
		}
		string result5;
		while (_phoneTexts.TryDequeue(out result5))
		{
			if (_clipboard.Put(result5))
			{
				ShowNotice(Loc.T("From your phone"), Loc.T("On the clipboard: {0}", (result5.Length > 60) ? (result5.Substring(0, 60) + "…") : result5), null, 0f, NoticeGlyph.Phone);
			}
		}
		SyncPhone(seconds);
		SyncDeck();
	}

	private void ShowNotice(string title, string body, Action? onClick = null, float seconds = 0f, NoticeGlyph glyph = NoticeGlyph.None)
	{
		if (_loopThreadId != 0 && Environment.CurrentManagedThreadId != _loopThreadId)
		{
			OnLoop(delegate
			{
				ShowNotice(title, body, onClick, seconds, glyph);
			});
			return;
		}
		NotificationItem item = new NotificationItem(0u, title, "", title, body, null, glyph);
		_notices.Add(item, onClick);
		SetHudNotice(item, onClick);
		// One rule for every notice on the island: its reading time, at least the Notification time
		// setting, or longer when a notice asks for it. ShowHud doubles it for Keep notices longer.
		ShowHud(HudKind.Notification, NoticeHold(item, seconds));
	}

	// How long a notice stays before Keep notices longer (ShowHud applies that): time to read its
	// title and body, at least the Notification time setting and at most 15 s, or asked when longer.
	private float NoticeHold(NotificationItem item, float asked = 0f)
	{
		return Math.Max(asked, NoticeDuration.ForText(item.Title, item.Body, NotificationSeconds));
	}

	private void OnCaptureSaved(string path, string kind, string folder)
	{
		if (_settings.CapturesToShelf)
		{
			_quietShelfAdds.Add(path);
			_shelf.Add(new global::_003C_003Ez__ReadOnlySingleElementList<string>(path));
			_quietShelfAdds.Remove(path);
		}
		if (folder == "Videos\\Moku" && ShowRecordings(Primary))
		{
			return;
		}
		bool glassNote = folder != "Videos\\Moku" && _glassNoteOnSave;
		if (glassNote)
		{
			_glassNoteOnSave = false;
		}
		Task.Run(async delegate
		{
			string text = await MediaInfo.DescribeAsync(path);
			// Pictures get a thumbnail in the notice and can be dragged out of it, as on macOS.
			SKImage thumbnail = CaptureThumbnail(path);
			string body = (glassNote ? GlassCaptureNote : ((thumbnail != null) ? Loc.T("In {0}. Drag it into any app, or click to open.", folder) : ((text.Length > 0) ? Loc.T("{0}, in {1}. Click to open.", text, folder) : Loc.T("In {0}. Click to open.", folder))));
			string title = Loc.T("{0} saved", Loc.T(kind));
			Action open = delegate
			{
				OpenFile(path);
			};
			OnLoop(delegate
			{
				NotificationItem item = new NotificationItem(0u, title, "", title, body, thumbnail, NoticeGlyph.Camera);
				if (thumbnail != null)
				{
					lock (_noticeFiles)
					{
						_noticeFiles.AddOrUpdate(item, path);
					}
				}
				_notices.Add(item, open);
				SetHudNotice(item, open);
				ShowHud(HudKind.Notification, NoticeHold(item, _metrics.HudSeconds + 4f));
			});
		});
	}

	// A small square thumbnail (centre crop) of a saved picture for its notice; null for anything else.
	private static SKImage? CaptureThumbnail(string path)
	{
		string extension = Path.GetExtension(path).ToLowerInvariant();
		if (extension != ".png" && extension != ".jpg" && extension != ".jpeg" && extension != ".bmp")
		{
			return null;
		}
		try
		{
			using SKCodec codec = SKCodec.Create(path);
			if (codec == null)
			{
				return null;
			}
			SKImageInfo info = codec.Info;
			// Decode at a reduced size straight away: a 4K screenshot needs only a few hundred pixels here.
			SKSizeI scaled = codec.GetScaledDimensions(Math.Clamp(192f / (float)Math.Min(info.Width, info.Height), 0.0625f, 1f));
			using SKBitmap decoded = SKBitmap.Decode(codec, new SKImageInfo(scaled.Width, scaled.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
			if (decoded == null)
			{
				return null;
			}
			int side = Math.Min(decoded.Width, decoded.Height);
			using SKSurface surface = SKSurface.Create(new SKImageInfo(128, 128, SKColorType.Bgra8888, SKAlphaType.Premul));
			SKRectI source = SKRectI.Create((decoded.Width - side) / 2, (decoded.Height - side) / 2, side, side);
			using (SKImage image = SKImage.FromBitmap(decoded))
			{
				surface.Canvas.DrawImage(image, source, SKRect.Create(0f, 0f, 128f, 128f), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear), null);
			}
			return surface.Snapshot().ToRasterImage();
		}
		catch (Exception ex)
		{
			Log.Write("Capture thumbnail: " + ex.Message);
			return null;
		}
	}

	private static void OpenFile(string path)
	{
		try
		{
			Process.Start(new ProcessStartInfo(path)
			{
				UseShellExecute = true
			});
		}
		catch (Exception ex)
		{
			Log.Write("Could not open " + path + ": " + ex.Message);
		}
	}

	private void ApplyIntegrationSettings(Settings s, Settings? previous)
	{
		if ((object)previous == null || s.ObsEnabled != previous.ObsEnabled || s.ObsAuto != previous.ObsAuto || s.ObsPort != previous.ObsPort || s.ObsPassword != previous.ObsPassword)
		{
			if (s.ObsAuto)
			{
				_obs.Configure(s.ObsEnabled, delegate
				{
					ObsConfig obsConfig = ObsConfig.Read();
					return (!obsConfig.Installed || !obsConfig.ServerEnabled) ? (Port: s.ObsPort, Password: s.ObsPassword) : (Port: obsConfig.Port, Password: obsConfig.AuthRequired ? obsConfig.Password : "");
				});
			}
			else
			{
				_obs.Configure(s.ObsEnabled, s.ObsPort, s.ObsPassword);
			}
		}
		if ((object)previous != null && s.NotifyPort != previous.NotifyPort && s.AgentsEnabled)
		{
			Task.Run(delegate
			{
				AgentHooks.FollowPort(s.NotifyPort);
			});
		}
		if ((object)previous == null)
		{
			Task.Run(delegate
			{
				if (s.AgentsEnabled)
				{
					AgentHooks.FollowPort(s.NotifyPort);
				}
				AgentHooks.Refresh();
			});
		}
		_notify.NotifyRoutes = s.NotifyEndpoint;
		_notify.AgentRoutes = s.AgentsEnabled;
		if (s.NotifyEndpoint || s.AgentsEnabled)
		{
			_notify.Start(s.NotifyPort);
		}
		else
		{
			_notify.Stop();
		}
		_ticker.Configure(s.TickerSymbols);
		ApplyChatSettings(s, previous);
		if ((object)previous == null || !s.LaunchApps.SequenceEqual(previous.LaunchApps))
		{
			_launcher.Configure(s.LaunchApps);
		}
		if ((object)previous == null || !s.WebPins.SequenceEqual(previous.WebPins))
		{
			_webTiles.Configure(s.WebPins);
			FetchSiteLogos(s.WebPins);
		}
		if (!s.Reminders.Select((Reminder r) => r.Id).SequenceEqual(_reminders.Items.Select((Reminder r) => r.Id)))
		{
			_reminders.Load(s.Reminders);
			ScheduleReminderWake();
		}
		if ((object)previous == null || s.ExportFolders != previous.ExportFolders)
		{
			_exports.Configure(s.ExportFolders.Split(new char[3] { '\n', '\r', ';' }, StringSplitOptions.RemoveEmptyEntries));
		}
		ForEachModel(delegate(IslandModel m)
		{
			m.SetTickerStrip(PriceAlert.Parse(s.TickerSymbols).Symbols.Length > 0);
		});
	}

	private void SyncCallExtras(double seconds)
	{
		if (!_call.InCall)
		{
			_meetingText = "";
		}
		else if (_settings.MeetingCountdown && seconds >= _nextMeetingCheckAt)
		{
			_nextMeetingCheckAt = seconds + 15.0;
			DateTimeOffset now = DateTimeOffset.Now;
			CalendarEvent calendarEvent = MeetingClock.Current(_calendar.Upcoming(now.AddHours(-12.0), 10), now);
			_meetingText = (((object)calendarEvent == null) ? "" : MeetingClock.EndsIn(calendarEvent.End - now));
		}
	}

	private void OnNotifyRequest(NotifyRequest request)
	{
		if (_loopThreadId != 0 && Environment.CurrentManagedThreadId != _loopThreadId)
		{
			OnLoop(delegate
			{
				OnNotifyRequest(request);
			});
			return;
		}
		NotificationItem item = new NotificationItem(0u, Loc.T("Script"), "", request.Title, request.Body, null, NoticeGlyph.Script);
		_notices.Add(item);
		SetHudNotice(item, null);
		ShowHud(HudKind.Notification, NoticeHold(item, request.Seconds));
	}

	private void FetchSiteLogos(IReadOnlyList<WebPin> pins)
	{
		foreach (WebPin pin in pins)
		{
			int size = _webTiles.IconSize(pin);
			if (size >= 48 || !_logoTried.Add(pin.Url))
			{
				continue;
			}
			string url = pin.Url;
			string old = pin.Icon;
			Task.Run(async delegate
			{
				string file = await SiteLogos.FetchAsync(url, size);
				if (file != null)
				{
					OnLoop(delegate
					{
						_settingsEdits.Enqueue((Settings s) => s with
						{
							WebPins = [.. s.WebPins.Select((WebPin p) => (!(p.Url == url)) ? p : (p with
							{
								Icon = file
							}))]
						});
						Wake();
						if (old.Length > 0 && old.StartsWith(SiteLogos.Folder, StringComparison.OrdinalIgnoreCase))
						{
							try
							{
								File.Delete(old);
							}
							catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
							{
								Log.Write("Old site icon kept: " + ex.Message);
							}
						}
					});
				}
			});
		}
	}

	private CallState CallStateNow(double seconds)
	{
		bool muted = ((DemoCall.Length > 0) ? (DemoCall == "muted") : _mic.Snapshot.Muted);
		CallState callState = new CallState(_call.InCall, _call.Elapsed(seconds), muted, _meetingText, (DemoCall.Length > 0) ? "" : _mic.Snapshot.App, 0f, 0f, _soundCheck.Listening, _privacy.Snapshot.Camera && !_callPreview, _privacy.Snapshot.Screen);
		if (DemoHud == "devices")
		{
			return callState with
			{
				MicLevel = 0.18f + 0.16f * MathF.Sin((float)seconds * 3.1f),
				SpeakerLevel = 0.25f + 0.2f * MathF.Sin((float)seconds * 2.3f)
			};
		}
		if (!PanelShown(CardPanel.Call))
		{
			return callState;
		}
		return callState with
		{
			MicLevel = _mic.Peak(),
			SpeakerLevel = _audio.Peak()
		};
	}

	private static IReadOnlyList<CalendarEvent> DemoMeeting()
	{
		DateTimeOffset start = DateTimeOffset.Now.AddMinutes(12.0);
		return new global::_003C_003Ez__ReadOnlySingleElementList<CalendarEvent>(new CalendarEvent("Design review", start, start.AddMinutes(30.0), AllDay: false, "https://us02web.zoom.us/j/81234567890"));
	}

	private bool PanelShown(CardPanel panel)
	{
		return _hosts.Any((IslandHost h) => !h.WindowHidden && h.Model.Mode == IslandMode.Expanded && h.Model.Panel == panel);
	}

	private IReadOnlyList<ControlTile> ControlTileList()
	{
		return ControlTiles.Pick(_wifi.IsAvailable && !DemoDesktop, _radio.IsAvailable && !DemoDesktop, _nightLightAvailable, _focusAvailable, _power.Snapshot.HasBattery && !DemoDesktop);
	}

	private void ScanDevices()
	{
		if (Interlocked.CompareExchange(ref _scanning, 1, 0) != 0)
		{
			return;
		}
		Task.Run(delegate
		{
			try
			{
				IReadOnlyList<AudioOutput> outputs = AudioDevices.Outputs();
				IReadOnlyList<AudioOutput> inputs = AudioDevices.Inputs();
				OnLoop(delegate
				{
					ApplyDevices(outputs, inputs);
				});
			}
			catch (Exception ex)
			{
				Log.Write("Audio device scan failed: " + ex.Message);
			}
			finally
			{
				Volatile.Write(ref _scanning, 0);
			}
		});
	}

	private void ApplyDevices(IReadOnlyList<AudioOutput> outputs, IReadOnlyList<AudioOutput> inputs)
	{
		_outputs = outputs;
		_inputs = inputs;
		_outputName = outputs.FirstOrDefault((AudioOutput o) => o.IsDefault)?.Name ?? "";
		_inputName = inputs.FirstOrDefault((AudioOutput o) => o.IsDefault)?.Name ?? "";
		if (_picker.Kind != 0)
		{
			_picker = _picker with
			{
				Devices = ((_picker.Kind == DevicePickerKind.Output) ? outputs : inputs)
			};
		}
		_needsRedraw = true;
	}

	private void OpenPicker(DevicePickerKind kind)
	{
		if (_picker.Kind == kind)
		{
			_picker = DevicePickerState.Closed;
			Wake();
		}
		else
		{
			_mixerOpen = false;
			_mixerDraggingKey = null;
			_mixerDrag = null;
			_audioMixer.SetWatching(false);
			_picker = new DevicePickerState(kind, (kind == DevicePickerKind.Output) ? _outputs : _inputs);
			ScanDevices();
			Wake();
		}
	}

	private void PickDevice(int index)
	{
		DevicePickerState picker = _picker;
		_picker = DevicePickerState.Closed;
		if (index < 0 || index >= picker.Devices.Count)
		{
			Wake();
			return;
		}
		AudioOutput device = picker.Devices[index];
		if (picker.Kind == DevicePickerKind.Output)
		{
			_outputName = device.Name;
		}
		else
		{
			_inputName = device.Name;
		}
		Wake();
		Task.Run(delegate
		{
			bool ok = AudioDevices.SetDefault(device.Id);
			OnLoop(delegate
			{
				if (!ok)
				{
					ShowNotice(Loc.T("Audio"), Loc.T("Windows would not switch to {0}.", device.Name), null, 0f, NoticeGlyph.Warning);
				}
				else if (picker.Kind == DevicePickerKind.Input)
				{
					_rebindMic = true;
				}
				_nextOutputCheckAt = 0.0;
			});
		});
	}

	private void SwitchOutput()
	{
		string text = AudioDevices.CycleDefault();
		if (text != null)
		{
			_outputName = text;
			Wake();
			return;
		}
		NotificationItem item = new NotificationItem(0u, Loc.T("Audio"), "", Loc.T("No other output"), Loc.T("Only one playback device is active."), null, NoticeGlyph.Audio);
		_notices.Add(item);
		SetHudNotice(item, null);
		// Feedback on a key the user just pressed: reading time only, without the Notification time floor.
		ShowHud(HudKind.Notification, NoticeDuration.ForText(item.Title, item.Body, _metrics.HudSeconds));
	}

	private void StepPowerMode()
	{
		string text = PowerMode.Cycle();
		NotificationItem item = new NotificationItem(0u, Loc.T("Power"), "", text ?? Loc.T("Power mode unavailable"), (text == null) ? Loc.T("This PC has no power mode slider.") : Loc.T("Windows power mode"), null, NoticeGlyph.Power);
		_notices.Add(item);
		SetHudNotice(item, null);
		ShowHud(HudKind.Notification, NoticeDuration.ForText(item.Title, item.Body, _metrics.HudSeconds));
	}

	private string BatteryDetail()
	{
		if (!_settings.ShowBatteryEstimate)
		{
			return "";
		}
		int secondsRemaining = _power.Snapshot.SecondsRemaining;
		if (secondsRemaining < 0)
		{
			return "";
		}
		int num = Math.Max(1, (int)Math.Round((double)secondsRemaining / 60.0));
		if (num < 60)
		{
			return Loc.T("{0} min left", num);
		}
		int num2 = num / 60;
		int num3 = num % 60;
		if (num3 != 0)
		{
			return Loc.T("{0} h {1} min left", num2, num3);
		}
		return Loc.T("{0} h left", num2);
	}

	private void CheckColorWork(double seconds)
	{
		if (!_settings.ColorWorkWarning || seconds < _nextColorCheckAt)
		{
			return;
		}
		_nextColorCheckAt = seconds + 2.0;
		string foregroundProcess = Primary.Watcher.ForegroundProcess;
		if (!ColorWork.IsEditor(foregroundProcess))
		{
			_colorWarnedFor = "";
		}
		else
		{
			if (foregroundProcess == _colorWarnedFor || !NightLight.IsOn())
			{
				return;
			}
			_colorWarnedFor = foregroundProcess;
			string text = ColorWork.DisplayName(foregroundProcess);
			NotificationItem item = new NotificationItem(0u, Loc.T("Colour"), "", Loc.T("Night light is on"), Loc.T("{0} sees warmer colours than the file. Click to turn it off.", text), null, NoticeGlyph.Colour);
			Action action = delegate
			{
				bool? flag = NightLight.Toggle();
				if (flag.HasValue)
				{
					bool valueOrDefault = flag == true;
					_nightLightOn = valueOrDefault;
					Wake();
				}
			};
			_notices.Add(item, action);
			SetHudNotice(item, action);
			ShowHud(HudKind.Notification, NoticeHold(item, 10f));
		}
	}

	private void PickColor()
	{
		ScreenColor? screenColor = ColorPicker.UnderCursor();
		if (!screenColor.HasValue)
		{
			ShowNotice(Loc.T("Colour"), Loc.T("That spot could not be read."), null, 0f, NoticeGlyph.Colour);
			return;
		}
		ScreenColor screenColor2 = (_hudColor = screenColor.GetValueOrDefault());
		_clipboard.Put(screenColor2.Hex);
		ShowHud(HudKind.Color, _metrics.HudSeconds + 1f);
	}

	private void OnShelfAdded(IReadOnlyList<ShelfItem> items)
	{
		if (!_settings.MediaInfoOnDrop || items.Count > 1)
		{
			return;
		}
		ShelfItem media = items.FirstOrDefault((ShelfItem i) => !i.IsDirectory && MediaInfo.IsMedia(i.Path) && !_quietShelfAdds.Contains(i.Path));
		if ((object)media == null)
		{
			return;
		}
		Task.Run(async delegate
		{
			string text = await MediaInfo.DescribeAsync(media.Path);
			if (text.Length > 0)
			{
				ShowNotice(media.Name, text, null, 0f, NoticeGlyph.Media);
			}
		});
	}

	private void SyncCaptureExclusion()
	{
		bool liquidGlassWanted = LiquidGlassWanted;
		bool flag = liquidGlassWanted && GlassSnapshot && _clock.Elapsed.TotalSeconds > 8.0;
		foreach (IslandHost host in _hosts)
		{
			host.SetLiquidGlass(liquidGlassWanted, GlassFramesPerSecond, flag);
		}
		WindowGlass.Frozen = flag;
		(bool, double, bool) tuple = (liquidGlassWanted, GlassFramesPerSecond, flag);
		(bool, double, bool) tuple2 = tuple;
		(bool, double, bool) drawerGlass = _drawerGlass;
		if (tuple2.Item1 != drawerGlass.Item1 || tuple2.Item2 != drawerGlass.Item2 || tuple2.Item3 != drawerGlass.Item3)
		{
			_drawerGlass = tuple;
			_phoneDrawerInstance?.SetGlass(tuple.Item1, tuple.Item2);
			_webPlayer.SetGlass(tuple.Item1, tuple.Item2);
		}
		bool flag2 = GlassSnapshot && _clock.Elapsed.TotalSeconds > 10.0;
		if (CapturePrivacy.SetHidden(_settings.HideFromCaptures))
		{
			UiThread.Post(DrawerWindow.ApplyCapturePrivacy);
		}
		IslandCaptureInput input = new IslandCaptureInput(_settings.HideFromCaptures, liquidGlassWanted && !flag2, Volatile.Read(in _shotsInFlight) > 0, _recorder.IsRecording, _hosts.Any((IslandHost h) => !h.WindowHidden && (h.Model.Mode == IslandMode.Expanded || h.Model.ExpandProgress > 0.01f)), _hosts.All((IslandHost h) => h.WindowHidden || (h.Model.Mode != IslandMode.Expanded && !h.Model.IsAnimating)), _clock.Elapsed.TotalSeconds);
		_islandCapture = IslandCapture.Next(_islandCapture, in input);
		_captureInput = input;
		bool flag3 = IslandCapture.Exclude(_islandCapture, in input);
		if (flag3 != _captureExcluded)
		{
			_captureExcluded = flag3;
			foreach (IslandHost host2 in _hosts)
			{
				host2.SetCaptureExcluded(flag3);
			}
		}
		CaptureKind? pendingShot = _pendingShot;
		if (pendingShot.HasValue)
		{
			CaptureKind valueOrDefault = pendingShot.GetValueOrDefault();
			if (IslandCapture.ReadyToShoot(_islandCapture, in input, _pendingShotAt))
			{
				_pendingShot = null;
				Shoot(valueOrDefault, input);
			}
		}
	}

	private void TakeScreenshot()
	{
		RequestShot(CaptureKind.Screenshot);
	}

	private void RequestShot(CaptureKind kind)
	{
		if (Interlocked.CompareExchange(ref _shotsInFlight, 1, 0) != 0)
		{
			return;
		}
		foreach (IslandHost host in _hosts)
		{
			host.CloseCard();
		}
		_pendingShot = kind;
		_pendingShotAt = _clock.Elapsed.TotalSeconds;
		SyncCaptureExclusion();
		Wake();
		Task.Delay(TimeSpan.FromSeconds(1.55)).ContinueWith(delegate
		{
			Wake();
		}, TaskScheduler.Default);
	}

	private void Shoot(CaptureKind kind, IslandCaptureInput input)
	{
		bool flag = IslandCapture.ExplainGlass(input.HideChosen, input.GlassReadsScreen, _glassNoteGiven);
		_glassNoteGiven |= flag;
		_glassNoteOnSave = flag;
		Task.Run(async delegate
		{
			await Task.Delay(150);
			try
			{
				if (kind == CaptureKind.Snip)
				{
					Screenshot.Snip();
					SnipSaver.Watch(delegate(string path)
					{
						_captures.Enqueue((path, "Snip", "Pictures\\Screenshots"));
						Wake();
					});
				}
				else
				{
					string item = Screenshot.Capture(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots"));
					_captures.Enqueue((item, Loc.T("Screenshot"), "Pictures\\Screenshots"));
				}
			}
			catch (Exception ex)
			{
				Log.Write("Screenshot failed: " + ex.Message);
				ShowNotice(Loc.T("Screenshot failed"), ex.Message, null, 0f, NoticeGlyph.Warning);
			}
			finally
			{
				Interlocked.Exchange(ref _shotsInFlight, 0);
				Wake();
			}
		});
	}

	private void ToggleScreenRecording()
	{
		if (_recorder.IsRecording)
		{
			_recorder.Stop();
			return;
		}
		string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Moku");
		if (!_recorder.Start(folder, out string error))
		{
			ShowNotice(Loc.T("Recording"), error, null, 0f, NoticeGlyph.Warning);
		}
		SyncCaptureExclusion();
		if (_recorder.IsRecording && IslandCapture.ExplainGlass(_captureInput.HideChosen, _captureInput.GlassReadsScreen, _glassNoteGiven))
		{
			_glassNoteGiven = true;
			ShowNotice(Loc.T("Recording"), GlassCaptureNote, null, 0f, NoticeGlyph.Warning);
		}
	}

	private void LaunchSlotFromHotkey(int index)
	{
		LaunchSlot launchSlot = ((index < _launcher.Slots.Count) ? _launcher.Slots[index] : LaunchSlot.Empty);
		if (launchSlot.IsEmpty)
		{
			Log.Write($"Hotkey: launcher slot {index + 1} is empty");
		}
		else if (!LaunchSlots.Open(launchSlot))
		{
			ShowNotice(Loc.T("Could not open"), launchSlot.Label, null, 0f, NoticeGlyph.Warning);
		}
	}

	private void OpenSlot(int index)
	{
		LaunchSlot launchSlot = ((index < _launcher.Slots.Count) ? _launcher.Slots[index] : LaunchSlot.Empty);
		if (!launchSlot.IsEmpty)
		{
			foreach (IslandHost host in _hosts)
			{
				host.CloseCard();
			}
			if (!LaunchSlots.Open(launchSlot))
			{
				ShowNotice(Loc.T("Could not open"), launchSlot.Label, null, 0f, NoticeGlyph.Warning);
			}
			return;
		}
		foreach (IslandHost host2 in _hosts)
		{
			host2.CloseCard();
		}
		SettingsWindow.PickApp(_settings, Loc.T("Slot {0}", index + 1), delegate(string chosen)
		{
			_settingsEdits.Enqueue(delegate(Settings s)
			{
				string[] array = new string[6];
				for (int i = 0; i < array.Length; i++)
				{
					array[i] = ((i < s.LaunchApps.Count) ? s.LaunchApps[i] : "");
				}
				array[index] = chosen;
				return s with
				{
					LaunchApps = array
				};
			});
			Wake();
		});
	}

	private void DisposeIntegrations()
	{
		_webPlayer.Stop();
		_webTiles.Dispose();
		_soundCheck.Dispose();
		_recorder.Dispose();
		_launcher.Dispose();
		_gallery.Dispose();
		_exports.Dispose();
		_obs.Dispose();
		_notify.Dispose();
		_ticker.Dispose();
		_phone.Dispose();
		DisposeChat();
		_phoneDrawerInstance?.Dispose();
	}

	private void SyncLockKeys(double seconds)
	{
		if (seconds < _nextLockCheckAt)
		{
			return;
		}
		_nextLockCheckAt = seconds + 0.1;
		LockState lockState = new LockState(Toggled(20), Toggled(144), Toggled(145));
		LockChange? lockChange = LockKeys.Changed(_lockState, lockState);
		_lockState = lockState;
		if (lockChange.HasValue)
		{
			LockChange valueOrDefault = lockChange.GetValueOrDefault();
			if (_settings.ShowLockKeysHud && !GameStripShown())
			{
				_hudLock = valueOrDefault;
				ShowHud(HudKind.LockKey, _metrics.HudSeconds);
			}
		}
	}

	private static bool Toggled(int virtualKey)
	{
		return (Win32.GetKeyState(virtualKey) & 1) != 0;
	}

	private void ApplyPendingDemo()
	{
		int pendingDemoPanel = _pendingDemoPanel;
		if (pendingDemoPanel >= 0)
		{
			_pendingDemoPanel = -1;
			ForEachModel(delegate(IslandModel m)
			{
				m.SetTiles(_tiles.Count > 0);
			});
			Primary.Model.SetPanel((CardPanel)pendingDemoPanel);
			string demoHud = DemoHud;
			if ((demoHud == "camera" || demoHud == "call") ? true : false)
			{
				_callPreview = true;
			}
			if (DemoHud != "timer")
			{
				Primary.ForceOpen(open: true, _clock.Elapsed.TotalSeconds);
			}
			_needsRedraw = true;
		}
	}

	private void ShowMenu()
	{
		bool enabled = !_license.IsLocked;
		List<TrayMenuItem> list = new List<TrayMenuItem>();
		list.Add(new TrayMenuItem(13, Loc.T("New reminder…"), Checked: false, enabled));
		list.Add(new TrayMenuItem(6, (!_timer.IsActive) ? Loc.T("Start focus timer") : (_timer.IsPaused ? Loc.T("Resume timer") : Loc.T("Pause timer")), Checked: false, enabled));
		// Like a macOS menu extra: a few actions, then Settings and Quit. Settings toggles live in
		// Settings only, so the two never disagree; OBS shows only once it is set up.
		if (_settings.ObsEnabled)
		{
			list.Add(new TrayMenuItem(12, (!_obs.State.Connected) ? (_settings.ObsEnabled ? Loc.T("OBS: waiting for OBS…") : Loc.T("Connect OBS…")) : (_obs.State.Recording ? Loc.T("OBS: stop recording") : Loc.T("OBS: start recording")), Checked: false, enabled));
		}
		list.Add(TrayMenuItem.Separator);
		list.Add(new TrayMenuItem(8, Loc.T("Settings…")));
		list.Add(new TrayMenuItem(14, Loc.T("Getting started…")));
		list.Add(TrayMenuItem.Separator);
		list.Add(new TrayMenuItem(9, Loc.T("Quit Moku")));
		List<TrayMenuItem> list2 = list;
		switch (TrayIcon.ShowMenu(Primary.Window.Handle, list2))
		{
		case 17:
			OpenStoreToBuy();
			break;
		case 16:
			SettingsWindow.ShowShare(_settings);
			break;
		case 13:
			NewReminder();
			break;
		case 6:
			ToggleTimer();
			break;
		case 10:
			SwitchOutput();
			break;
		case 11:
			StepPowerMode();
			break;
		case 12:
			if (_obs.State.Connected)
			{
				_obs.ToggleRecord();
			}
			else
			{
				OpenSettingsAt("Streaming", "OBS Studio");
			}
			break;
		case 1:
			StartupRegistration.Set(!StartupRegistration.IsEnabled);
			break;
		case 2:
			SaveSettings(_settings with
			{
				SlimWhenCovered = !_settings.SlimWhenCovered
			});
			break;
		case 3:
			SaveSettings(_settings with
			{
				HideInFullscreen = !_settings.HideInFullscreen
			});
			break;
		case 5:
			SaveSettings(_settings with
			{
				GamerOverlay = !_settings.GamerOverlay
			});
			break;
		case 4:
			SaveSettings(_settings with
			{
				ReplaceVolumeFlyout = !_settings.ReplaceVolumeFlyout
			});
			break;
		case 14:
			OpenWelcome();
			break;
		case 15:
			StartTour();
			break;
		case 8:
			OpenSettings();
			break;
		case 9:
			_running = false;
			break;
		}
		_needsRedraw = true;
	}

	private void SaveSettings(Settings updated)
	{
		Settings settings = _settings;
		_settings = updated;
		QueueSave();
		ApplySettings(updated, settings);
	}

	private void StartDemo()
	{
		if (DemoHud == null)
		{
			return;
		}
		if (DemoHud == "tour")
		{
			_hudDevice = new BluetoothDeviceInfo("demo", "Headphones", 82, IsAudio: true);
			SetHudNotice(new NotificationItem(0u, "Messages", "", "Sam", "Are we still on for 7? I can bring the projector.", null, NoticeGlyph.Message), null);
			(HudKind Kind, float Seconds)[] steps = new(HudKind, float)[4]
			{
				(HudKind.Volume, 1.6f),
				(HudKind.Charging, 2.2f),
				(HudKind.DeviceConnected, 2.2f),
				(HudKind.Notification, 3f)
			};
			int index = 0;
			Timer tour = null;
			tour = new Timer(delegate
			{
				if (index < steps.Length)
				{
					var (kind, num) = steps[index++];
					ShowHud(kind, num);
					tour?.Change((int)(num * 1000f) + 900, -1);
				}
			}, null, 8000, -1);
			lock (_timers)
			{
				_timers.Add(tour);
				return;
			}
		}
		if (DemoHud == "resource-bench")
		{
			// Pins each resource level in turn and measures Moku; see App.ResourceSaver.cs.
			StartResourceBench();
			return;
		}
		if (DemoHud == "preview-bench")
		{
			// Opens Appearance and walks the live preview through settings changes (see PreviewBench).
			After(9950, delegate
			{
				SettingsWindow.StartAt = ("Appearance", "Appearance");
			});
			After(10000, OpenSettings);
			After(14000, delegate
			{
				SettingsWindow.PreviewBench(Path.Combine(AppPaths.DataDirectory, "preview"));
			});
			return;
		}
		if (DemoHud == "settings-shots")
		{
			// Saves each Settings page as a PNG in <data folder>\shots, for design reviews.
			string[] pages = new string[15]
			{
				"General", "Accessibility", "Appearance", "Island", "Taskbar", "Panels", "Widgets", "Calls", "Streaming", "Gaming",
				"Assistant", "AI agents", "Tools", "Keys", "About"
			};
			// MOKU_SHOT_PAGES=General,Widgets limits the run to those pages.
			string only = Environment.GetEnvironmentVariable("MOKU_SHOT_PAGES") ?? "";
			if (only.Length > 0)
			{
				pages = only.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
			}
			for (int i = 0; i < pages.Length; i++)
			{
				string page = pages[i];
				int at = 10000 + i * 3000;
				After(at - 50, delegate
				{
					SettingsWindow.StartAt = (page, page);
				});
				After(at, OpenSettings);
				// MOKU_SHOT_SHEET=Weather opens that widget's settings sheet before the shot.
				string sheet = Environment.GetEnvironmentVariable("MOKU_SHOT_SHEET") ?? "";
				if (sheet.Length > 0)
				{
					After(at + 1000, delegate
					{
						SettingsWindow.OpenSheetForBench(sheet);
					});
				}
				After(at + 1600, delegate
				{
					SettingsWindow.SnapshotForBench(Path.Combine(AppPaths.DataDirectory, "shots", "settings_" + page.ToLowerInvariant() + ".png"));
				});
				After(at + 2200, SettingsWindow.CloseForBench);
			}
			return;
		}
		if (DemoHud == "settings-bench")
		{
			// Opens and closes Settings on a schedule and logs how each open and a wheel scroll went:
			// a warm open, one after the morph's device was let go (20 s), one on the Appearance page.
			SmoothScroll.Trace = Log.Write;
			SettingsWindow.TraceOpens = true;
			(int At, string? Page)[] opens = new(int, string)[3]
			{
				(12000, null),
				(18000, null),
				(44000, "Appearance")
			};
			foreach (var (at, page) in opens)
			{
				After(at - 50, delegate
				{
					SettingsWindow.StartAt = ((page != null) ? new(string, string)?((page, page)) : null);
				});
				After(at, OpenSettings);
				After(at + 1500, SettingsWindow.ScrollForBench);
				After(at + 4000, SettingsWindow.CloseForBench);
			}
			return;
		}
		if (DemoHud == "settings")
		{
			string environmentVariable = Environment.GetEnvironmentVariable("MOKU_DEMO_PAGE");
			if (environmentVariable != null && environmentVariable.Length > 0)
			{
				SettingsWindow.StartAt = (environmentVariable, environmentVariable);
			}
			After(1500, OpenSettings);
			// MOKU_DEMO_SCROLL=1: keep the page scrolling, to capture the overlay scrollbar.
			if (Environment.GetEnvironmentVariable("MOKU_DEMO_SCROLL") == "1")
			{
				After(4000, SettingsWindow.KeepScrollingForBench);
			}
			return;
		}
		if (DemoHud == "spotlight")
		{
			After(1500, delegate
			{
				OnLoop(StartTour);
			});
			return;
		}
		if (DemoHud == "assistant")
		{
			StartAssistantDemo();
			return;
		}
		if (DemoHud == "reminder")
		{
			After(1500, delegate
			{
				NewReminder("Call the framer about the prints");
			});
			return;
		}
		string demoHud = DemoHud;
		if ((demoHud == "chat" || demoHud == "chat-popups") ? true : false)
		{
			StartChatDemo(DemoHud == "chat");
			return;
		}
		if (DemoHud == "chat-look")
		{
			StartChatDemo(openDrawer: true);
			SettingsWindow.StartAt = ("Streaming", "Stream chat");
			After(3000, OpenSettings);
			return;
		}
		if (DemoHud.StartsWith("settings@", StringComparison.Ordinal))
		{
			string[] array = DemoHud.Split('@');
			if (array.Length == 3)
			{
				SettingsWindow.StartAt = (array[1], array[2].Replace('_', ' '));
			}
			After(1500, OpenSettings);
			return;
		}
		bool flag;
		switch (DemoHud)
		{
		case "shelf":
		case "timer":
		case "phone":
		case "tiles":
		case "devices":
		case "widgets":
		case "agents":
		case "camera":
		case "controls":
		case "mixer":
		case "launcher":
		case "clipboard":
		case "call":
		case "notifications":
		case "web":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			string[] samples = new string[2]
			{
				Environment.GetFolderPath(Environment.SpecialFolder.Personal),
				Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
			};
			if (Enum.TryParse<CardPanel>(Environment.GetEnvironmentVariable("MOKU_DEMO_TAB_TO"), ignoreCase: true, out var tabTo))
			{
				int result;
				int milliseconds = ((int.TryParse(Environment.GetEnvironmentVariable("MOKU_DEMO_DELAY_MS"), out result) && result > 0) ? result : 2000) + 2500;
				After(milliseconds, delegate
				{
					OnLoop(delegate
					{
						ForEachModel(delegate(IslandModel m)
						{
							m.SetPanel(tabTo);
						});
					});
				});
			}
			if (DemoHud == "widgets" && Environment.GetEnvironmentVariable("MOKU_DEMO_TAB_CYCLE") == "1")
			{
				After(4500, delegate
				{
					OnLoop(delegate
					{
						ForEachModel(delegate(IslandModel m)
						{
							m.SetPanel(CardPanel.Clipboard);
						});
					});
				});
				After(6500, delegate
				{
					OnLoop(delegate
					{
						ForEachModel(delegate(IslandModel m)
						{
							m.SetPanel(CardPanel.Widgets);
						});
					});
				});
			}
			if (DemoHud == "widgets")
			{
				string environmentVariable2 = Environment.GetEnvironmentVariable("MOKU_DEMO_WIDGETS");
				if (environmentVariable2 != null && environmentVariable2.Length > 0)
				{
					IReadOnlyList<TodoItem> todos = ((_settings.Todos.Count > 0) ? _settings.Todos : TodoList.Toggle(TodoList.Add(TodoList.Add(TodoList.Add(Array.Empty<TodoItem>(), "Send the invoice"), "Book the dentist"), "Water the plants"), ""));
					_settings = _settings with
					{
						ChosenWidgets = environmentVariable2.Split(','),
						Todos = todos
					};
					SyncWidgetRows();
				}
			}
			string[] array2 = samples;
			foreach (string item in array2)
			{
				_quietShelfAdds.Add(item);
			}
			_shelf.Add(samples);
			After(400, delegate
			{
				string[] array3 = samples;
				foreach (string item2 in array3)
				{
					_quietShelfAdds.Remove(item2);
				}
			});
			if (DemoHud == "shelf")
			{
				string folder = Path.Combine(Path.GetTempPath(), "moku-demo-shelf");
				Directory.CreateDirectory(folder);
				string text = Path.Combine(folder, "Sunset over the harbour.png");
				if (!File.Exists(text))
				{
					WriteDemoPhoto(text);
				}
				string[] source = new string[5] { "Launch film.mp4", "Night drive.mp3", "Invoice-October.pdf", "Brand kit.zip", "IslandRenderer.cs" };
				List<string> files = source.Select((string n) => Path.Combine(folder, n)).ToList();
				foreach (string item3 in files)
				{
					if (!File.Exists(item3))
					{
						File.WriteAllText(item3, "");
					}
				}
				files.Insert(0, text);
				foreach (string item4 in files)
				{
					_quietShelfAdds.Add(item4);
				}
				_shelf.Add(files);
				After(400, delegate
				{
					foreach (string item5 in files)
					{
						_quietShelfAdds.Remove(item5);
					}
				});
			}
			if (DemoHud == "phone")
			{
				string text2 = Path.Combine(Path.GetTempPath(), "moku-demo.txt");
				File.WriteAllText(text2, "Hello from the shelf.");
				_shelf.Add(new global::_003C_003Ez__ReadOnlySingleElementList<string>(text2));
			}
			if (DemoHud == "clipboard")
			{
				_clipboard.Seed("https://moku.com/download", "git switch -c island-reminders", "#FF2D55", "C:\\Users\\me\\Documents\\Quarterly report.docx", "The build is green: 142 tests, 38 s. Ship it after lunch, and tell the team the new island is ready to try.", "docs/island-notes.md");
				string text3 = Path.Combine(Path.GetTempPath(), "moku-demo-clip.png");
				if (!File.Exists(text3))
				{
					WriteDemoPhoto(text3);
				}
				_clipboard.SeedImage(text3, 240, 240);
				string text4 = Path.Combine(Path.GetTempPath(), "Moku demo");
				Directory.CreateDirectory(text4);
				string text5 = Path.Combine(text4, "Invoice October.pdf");
				string text6 = Path.Combine(text4, "Holiday photos.zip");
				array2 = new string[2] { text5, text6 };
				foreach (string path in array2)
				{
					if (!File.Exists(path))
					{
						File.WriteAllText(path, "");
					}
				}
				_clipboard.SeedFiles(text5);
				_clipboard.SeedFiles(text3, text5, text6);
				if (Enum.TryParse<ClipFilter>(Environment.GetEnvironmentVariable("MOKU_DEMO_CLIP_FILTER"), ignoreCase: true, out var result2))
				{
					_clipFilter = result2;
				}
			}
			if (DemoHud == "notifications")
			{
				NoticeText noticeText = NoticeText.FromToast(new global::_003C_003Ez__ReadOnlyArray<string>(new string[3] { "Sam", "Are we still on for 7? I can bring the projector.", "Also, could you send the slides tonight? I want to check they open on the venue's laptop before we get there." }), "Messages");
				_notices.Add(new NotificationItem(0u, "Messages", "", noticeText.Title, noticeText.Body, null, NoticeGlyph.Message, noticeText.Lines));
				_notices.Add(new NotificationItem(0u, Loc.T("Export done"), "", Loc.T("Export done"), "wedding_final_4k.mp4, 240.0 MB in 0:17", null, NoticeGlyph.Media));
				_notices.Add(new NotificationItem(0u, Loc.T("Script"), "", "Build main", "142 tests, 38 s, passing", null, NoticeGlyph.Script));
				_notices.Add(new NotificationItem(0u, Loc.T("From your phone"), "", Loc.T("From your phone"), "IMG_2041.jpg is on the shelf", null, NoticeGlyph.Phone));
				_notices.Add(new NotificationItem(0u, Loc.T("Price alert"), "", Loc.T("Price alert"), "BTC above 70,000", null, NoticeGlyph.Chart));
			}
			if (DemoHud == "tiles")
			{
				DateTimeOffset now = DateTimeOffset.Now;
				TileRequest[] array4 = new TileRequest[4]
				{
					new TileRequest("ci", "main", "passing", "142 tests, 38 s", null, TileState.Good, 600, Notify: false, Remove: false),
					new TileRequest("deploy", "Deploy", "73%", "prod, eu-west", 0.73f, TileState.Neutral, 600, Notify: false, Remove: false),
					new TileRequest("errors", "Errors 5xx", "0.4%", "last 5 min", null, TileState.Warn, 600, Notify: false, Remove: false),
					new TileRequest("queue", "Render queue", "12", "oldest 4 min", null, TileState.Bad, 600, Notify: false, Remove: false)
				};
				foreach (TileRequest request in array4)
				{
					_tiles = _tiles.Apply(request, now);
				}
			}
			if (DemoHud == "mixer" || DemoMixer)
			{
				_audioMixer.SeedDemoEntries();
				_mixerOpen = true;
			}
			if (DemoHud == "timer")
			{
				ToggleTimer();
				ForEachModel(delegate(IslandModel m)
				{
					m.SlimWhenCovered = false;
				});
			}
			CardPanel cardPanel;
			switch (DemoHud)
			{
			case "shelf":
				cardPanel = CardPanel.Shelf;
				break;
			case "clipboard":
				cardPanel = CardPanel.Clipboard;
				break;
			case "camera":
			case "call":
			case "devices":
				cardPanel = CardPanel.Call;
				break;
			case "phone":
				cardPanel = CardPanel.Shelf;
				break;
			case "controls":
			case "mixer":
				cardPanel = CardPanel.Controls;
				break;
			case "launcher":
				cardPanel = CardPanel.Launcher;
				break;
			case "notifications":
				cardPanel = CardPanel.Notifications;
				break;
			case "web":
				cardPanel = CardPanel.Web;
				break;
			case "tiles":
				cardPanel = CardPanel.Tiles;
				break;
			case "agents":
				cardPanel = CardPanel.Agents;
				break;
			default:
				cardPanel = CardPanel.Widgets;
				break;
			}
			CardPanel panel = cardPanel;
			int result3;
			int milliseconds2 = ((int.TryParse(Environment.GetEnvironmentVariable("MOKU_DEMO_DELAY_MS"), out result3) && result3 > 0) ? result3 : 2000);
			After(milliseconds2, delegate
			{
				_pendingDemoPanel = (int)panel;
				Wake();
			});
			if (DemoHud == "phone")
			{
				After(2800, delegate
				{
					OnLoop(delegate
					{
						OpenPhoneCode(Primary, receiving: false, _clock.Elapsed.TotalSeconds);
					});
				});
			}
			if (DemoHud == "phone" && Environment.GetEnvironmentVariable("MOKU_DEMO_PHONE_ASK") == "1")
			{
				After(4300, delegate
				{
					PhoneDrawer.AskBeforeClosing();
				});
			}
		}
		else
		{
			if (DemoHud == "strip")
			{
				return;
			}
			if (DemoHud == "customagent")
			{
				After(800, delegate
				{
					OnLoop(delegate
					{
						Settings settings = _settings;
						_settings = _settings with
						{
							AgentsEnabled = true,
							CustomAgents = new global::_003C_003Ez__ReadOnlySingleElementList<string>("Scout")
						};
						ApplySettings(_settings, settings);
					});
				});
				return;
			}
			if (DemoHud == "desktopwidgets")
			{
				After(1500, delegate
				{
					OnLoop(delegate
					{
						SettingsWindow.DesktopWidgetsInFront = true;
						_settings = _settings with
						{
							DesktopWidgets = new global::_003C_003Ez__ReadOnlyArray<DesktopWidget>(new DesktopWidget[2]
							{
								new DesktopWidget("Clock", 160.0, 330.0),
								new DesktopWidget("Battery", 760.0, 330.0)
							})
						};
						SyncDesktopWidgets();
					});
				});
				return;
			}
			if (DemoHud == "newreminder")
			{
				After(1500, delegate
				{
					OnLoop(delegate
					{
						NewReminder("Call the dentist");
					});
				});
				return;
			}
			if (DemoHud == "reminderfire")
			{
				After(1500, delegate
				{
					OnLoop(delegate
					{
						AddReminder(new Reminder("", "Stand-up with the design team", DateTimeOffset.Now.AddSeconds(3.0)));
					});
				});
				return;
			}
			HudKind hudKind = DemoHud switch
			{
				"charging" => HudKind.Charging, 
				"unplugged" => HudKind.Unplugged, 
				"brightness" => HudKind.Brightness, 
				"volume" => HudKind.Volume, 
				"device" => HudKind.DeviceConnected, 
				"notification" => HudKind.Notification, 
				"welcome" => HudKind.Welcome, 
				_ => HudKind.LowBattery, 
			};
			if (hudKind == HudKind.DeviceConnected)
			{
				_hudDevice = new BluetoothDeviceInfo("demo", "Headphones", 82, IsAudio: true);
			}
			if (hudKind == HudKind.Notification)
			{
				SetHudNotice(new NotificationItem(0u, "Messages", "", "Sam", "Are we still on for 7? I can bring the projector.", null), null);
			}
			After(2000, delegate
			{
				ShowHud(hudKind, 6f);
			});
		}
	}

	private void ApplyPendingNotices()
	{
		double totalSeconds = _clock.Elapsed.TotalSeconds;
		if (_pendingNotices.IsEmpty)
		{
			if (_hudStack.Count > 0 && _hudUntil <= totalSeconds && totalSeconds - _hudStackAt > 1.0 && _hosts.All((IslandHost h) => h.Model.HudProgress < 0.001f))
			{
				Volatile.Write(ref _hudStack, NoticeStack<HudNotice>.Empty);
			}
			return;
		}
		bool flag = (_hudKind == HudKind.Notification && _hudUntil > totalSeconds) || totalSeconds - _hudStackAt < 1.0;
		HudNotice result;
		while (_pendingNotices.TryDequeue(out result))
		{
			NoticeStack<HudNotice> hudStack = _hudStack;
			bool flag2 = result.Stacks && flag && (hudStack.Current?.Stacks ?? false);
			Volatile.Write(ref _hudStack, flag2 ? hudStack.Push(result) : NoticeStack<HudNotice>.Of(result));
			flag = true;
		}
		_hudStackAt = totalSeconds;
		_noticeWheel = 0;
	}

	private bool NoticeOpensCard()
	{
		foreach (IslandHost host in _hosts)
		{
			if (host.Hovered && host.Model.IsPanelAvailable(CardPanel.Notifications))
			{
				return true;
			}
		}
		return false;
	}

	private void OpenCardFromNotice()
	{
		_hudUntil = -1.0;
		_noticeHoveredSince = -1.0;
		Log.Write("Notice: the pointer rested on it; opening the card");
		foreach (IslandHost host in _hosts)
		{
			if (host.Hovered)
			{
				host.Model.SetPanel(CardPanel.Notifications);
			}
		}
		Wake();
	}

	private void ClickHudNotice()
	{
		if (_hudUntil <= _clock.Elapsed.TotalSeconds)
		{
			return;
		}
		HudNotice current = _hudStack.Current;
		if ((object)current != null)
		{
			Action onClick = current.OnClick;
			if (onClick != null)
			{
				Volatile.Write(ref _hudStack, _hudStack.Replace(current, current with
				{
					OnClick = null
				}));
				onClick();
			}
			else
			{
				NotificationService.OpenSender(current.Item);
			}
			_hudUntil = -1.0;
		}
	}

	private void WheelHudNotices(int delta)
	{
		if (_clock.Elapsed.TotalSeconds - _noticeFlippedAt < 0.22)
		{
			_noticeWheel = 0;
			return;
		}
		(int Steps, int Carry) tuple = NoticeFlip.Wheel(_noticeWheel, delta);
		int item = tuple.Steps;
		int item2 = tuple.Carry;
		_noticeWheel = item2;
		if (item != 0)
		{
			FlipHudNotices(Math.Sign(item));
		}
	}

	private void FlipHudNotices(int steps)
	{
		double totalSeconds = _clock.Elapsed.TotalSeconds;
		if (_hudKind == HudKind.Notification && !(_hudUntil <= totalSeconds))
		{
			NoticeStack<HudNotice> noticeStack = _hudStack.Flip(steps);
			if ((object)noticeStack != _hudStack)
			{
				Volatile.Write(ref _hudStack, noticeStack);
				_noticeFlippedAt = totalSeconds;
				_noticeWheel = 0;
				float hold = ((noticeStack.Current is HudNotice current) ? NoticeHold(current.Item) : NotificationSeconds);
				_hudUntil = Math.Max(_hudUntil, totalSeconds + (double)AccessibilityPrefs.NoticeSeconds(hold, _settings.LongerNotices));
				Wake();
			}
		}
	}

	private bool ShownOnHud(SKImage icon)
	{
		foreach (HudNotice item in _hudStack.Items)
		{
			if (item.Item.Icon == icon)
			{
				return true;
			}
		}
		return false;
	}

	private PhoneDrawer CreatePhoneDrawer()
	{
		PhoneDrawer drawer = new PhoneDrawer(() => _phoneView, delegate
		{
			OpenFile("ms-settings:network-status");
		}, TogglePhoneClipboard, _metrics.ExpandedWidth);
		drawer.SetLook(Theme.Resolve(_settings.Surface, _settings.Accent), DrawerRadius(_settings, 0.6f));
		drawer.SetGlass(_drawerGlass.On, _drawerGlass.Fps);
		drawer.Changed += delegate
		{
			if (!drawer.IsOpen)
			{
				int opens = Volatile.Read(in _phoneOpens);
				OnLoop(delegate
				{
					if (opens == _phoneOpens)
					{
						if (_phone.IsActive)
						{
							_phone.Stop();
						}
						ReleasePhoneHost();
					}
				});
			}
		};
		return drawer;
	}

	private PhoneShareState PhoneState()
	{
		if (!_phone.IsActive)
		{
			return PhoneShareState.Off;
		}
		return new PhoneShareState(Active: true, _phone.Url, _phone.Modules, _phone.Downloads, _phone.Uploads, _phone.NetworkIsPublic ? "public" : "", _phoneReceiving, _settings.PhoneShareCopiedText);
	}

	private PhonePageExtras PhonePageExtras()
	{
		Settings settings = _settings;
		SKColor accent = Theme.Resolve(settings.Surface, settings.Accent).Accent;
		return new PhonePageExtras(Environment.MachineName, $"#{accent.Red:X2}{accent.Green:X2}{accent.Blue:X2}", settings.PhoneShareCopiedText ? _phoneClips : null);
	}

	private void SnapshotPhoneClips()
	{
		IReadOnlyList<ClipboardEntry> entries = _clipboard.Entries;
		object obj;
		if (entries.Count <= 0)
		{
			string current = _clipboard.Current;
			obj = ((current != null && current.Length > 0) ? ((object)new string[1] { current }) : ((object)Array.Empty<string>()));
		}
		else
		{
			obj = (from e in entries
				where !e.IsImage && !e.IsFiles
				orderby e.At descending
				select e.Text).Take(5).ToArray();
		}
		string[] phoneClips = (string[])obj;
		_phoneClips = phoneClips;
	}

	private void TogglePhoneClipboard()
	{
		OnLoop(delegate
		{
			SaveSettings(_settings with
			{
				PhoneShareCopiedText = !_settings.PhoneShareCopiedText
			});
			_phoneView = BuildPhoneView();
			_phoneDrawerInstance?.Refresh();
		});
	}

	private PhoneView BuildPhoneView()
	{
		if (!(DemoHud == "phone"))
		{
			return new PhoneView(PhoneState(), _shelfSnapshot);
		}
		return new PhoneView(DemoPhone.Value with
		{
			Receiving = _phoneReceiving,
			ClipboardOnPhone = _settings.PhoneShareCopiedText
		}, _shelfSnapshot);
	}

	private void OpenPhoneCode(IslandHost host, bool receiving, double seconds)
	{
		_phoneReceiving = receiving;
		Interlocked.Increment(ref _phoneOpens);
		if (!_phone.IsActive && DemoHud != "phone")
		{
			if (!_phone.Start(() => _shelfSnapshot, PhonePageExtras))
			{
				ShowNotice(Loc.T("Send to phone"), Loc.T("No Wi-Fi or Ethernet network to share on."), null, 0f, NoticeGlyph.Phone);
				return;
			}
			_phoneStartedAt = seconds;
			SnapshotPhoneClips();
			_phoneSentSeen = 0;
		}
		_phoneView = BuildPhoneView();
		if (_phoneHost != host)
		{
			ReleasePhoneHost();
		}
		_phoneHost = host;
		host.Model.SetPanel(CardPanel.Shelf);
		host.HoldOpen(open: true);
		PhoneDrawer.Open(host.IslandScreenRect());
		Wake();
	}

	private void SyncPhone(double seconds)
	{
		CountFilesSent();
		if (_phone.IsActive && (seconds - _phoneStartedAt > 900.0 || !_settings.PhoneShare))
		{
			bool num = seconds - _phoneStartedAt > 900.0;
			_phone.Stop();
			if (num)
			{
				ShowNotice(Loc.T("Send to phone"), Loc.T("The code expired after 15 minutes."), null, 0f, NoticeGlyph.Phone);
			}
		}
		PhoneDrawer phoneDrawerInstance = _phoneDrawerInstance;
		if (phoneDrawerInstance == null)
		{
			return;
		}
		if (!_phone.IsActive && DemoHud != "phone")
		{
			if (phoneDrawerInstance.IsOpen)
			{
				phoneDrawerInstance.Hide();
			}
			ReleasePhoneHost();
			return;
		}
		PhoneView phoneView = BuildPhoneView();
		PhoneView phoneView2 = _phoneView;
		if (!(phoneView.State == phoneView2.State) || phoneView.Shelf != phoneView2.Shelf)
		{
			_phoneView = phoneView;
			phoneDrawerInstance.Refresh();
		}
	}

	private void ReleasePhoneHost()
	{
		_phoneHost?.Release();
		_phoneHost = null;
	}

	private void StartStore()
	{
		_store.Changed += OnStoreChanged;
		_store.Start(Primary.Window.Handle);
		RecordUsageDay();
	}

	private void OnStoreChanged()
	{
		foreach (IslandHost host in _hosts)
		{
			host.Renderer.TrialPrice = _store.Price;
		}
		ApplyLicense(_store.State);
		_needsRedraw = true;
	}

	private void ApplyLicense(LicenseState state)
	{
		bool isLocked = _license.IsLocked;
		_license = state;
		if (state.IsTrial)
		{
			int? daysLeft = state.DaysLeft;
			if (daysLeft.HasValue)
			{
				int daysLeft2 = daysLeft.GetValueOrDefault();
				if (daysLeft2 <= 2 && !_trialReminderShown)
				{
					_trialReminderShown = true;
					After(20000, delegate
					{
						OnLoop(delegate
						{
							ShowTrialReminder(daysLeft2);
						});
					});
				}
			}
		}
		bool locked = state.IsLocked;
		foreach (IslandHost host in _hosts)
		{
			host.Renderer.LockedNotFromStore = state.IsNotFromStore;
		}
		if (locked != isLocked)
		{
			SetLockedIntro(locked ? (_clock.Elapsed.TotalSeconds + 8.0) : (-1.0));
		}
		ForEachModel(delegate(IslandModel m)
		{
			m.SetLocked(locked);
		});
		if (locked == isLocked)
		{
			return;
		}
		if (locked)
		{
			Log.Write(state.IsNotFromStore ? "Licence: not the Store's copy; the island shows only the Get it in the Store card, the shelf, the pins and due reminders." : "Licence: the trial has ended; the island shows only the trial card, the shelf, the pins and due reminders.");
			_hiddenByUser = false;
			_hotkeys.Apply(Array.Empty<HotkeyBinding>());
			if (_settings.ReplaceVolumeFlyout)
			{
				_osd.Restore();
			}
			_webPlayer.Stop();
			_chatDrawerInstance?.Hide();
			ApplyChatSettings(_settings, null);
			if (_phone.IsActive)
			{
				_phone.Stop();
			}
			_lyrics.Configure(enabled: false);
			_callPreview = false;
		}
		else
		{
			Log.Write("Licence: full; everything is back.");
			_hotkeys.Apply(_settings.Hotkeys);
			if (_settings.ReplaceVolumeFlyout)
			{
				_osd.Apply();
			}
			ApplyChatSettings(_settings, null);
			_lyrics.Configure(_settings.ShowLyrics);
		}
	}

	private void ShowTrialReminder(int daysLeft)
	{
		if (_license.IsTrial)
		{
			string title = ((daysLeft <= 1) ? Loc.T("1 day left in your free trial") : Loc.Plural(daysLeft, "1 day left in your free trial", "{0} days left in your free trial"));
			string body = ((_store.Price.Length > 0) ? Loc.T("Keep it for {0}, once. Click to buy.", _store.Price) : Loc.T("Click to buy it in the Microsoft Store."));
			ShowNotice(title, body, OpenStoreToBuy, 9f, NoticeGlyph.Reminder);
		}
	}

	private void SetLockedIntro(double until)
	{
		_lockedIntroUntil = until;
		ForEachModel(delegate(IslandModel m)
		{
			m.SetLockedIntro(until > 0.0);
		});
	}

	private void SyncLockedIntro(double seconds)
	{
		if (_lockedIntroUntil > 0.0 && seconds >= _lockedIntroUntil)
		{
			SetLockedIntro(-1.0);
		}
	}

	private static bool WorksWhileLocked(IslandHit kind)
	{
		switch (kind)
		{
		case IslandHit.Tab:
		case IslandHit.TabsMore:
		case IslandHit.ShelfItem:
		case IslandHit.ShelfRemove:
		case IslandHit.ShelfClear:
		case IslandHit.ClipboardItem:
		case IslandHit.ClipboardRemove:
		case IslandHit.ShelfShare:
		case IslandHit.Settings:
		case IslandHit.ClipboardPin:
		case IslandHit.TrialBuy:
		case IslandHit.TrialShelf:
		case IslandHit.ClipboardFilter:
		case IslandHit.ClipboardLayout:
		case IslandHit.ClipboardSnippet:
		case IslandHit.SnippetItem:
		case IslandHit.SnippetRemove:
			return true;
		default:
			return false;
		}
	}

	private IReadOnlyList<ClipboardEntry> ClipboardShown()
	{
		if (!_license.IsLocked)
		{
			return _clipboard.Entries;
		}
		return _clipboard.Entries.TakeWhile((ClipboardEntry e) => e.Pinned).ToArray();
	}

	private void OpenShelfCard(IslandHost host)
	{
		if (_license.IsLocked)
		{
			host.Model.OpenWhileLocked(CardPanel.Shelf);
		}
		else
		{
			host.Model.SetPanel(CardPanel.Shelf);
		}
		host.ForceOpen(open: true, _clock.Elapsed.TotalSeconds);
	}

	private void OpenStoreToBuy()
	{
		OpenFile("ms-windows-store://pdp/?ProductId=9MXCRL0XBGPH&cid=trial-app");
		_store.WatchForPurchase();
	}

	private void SaveRating(RatingMemory memory)
	{
		_settings = _settings with
		{
			Rating = memory
		};
		QueueSave();
	}

	private Settings KeepRating(Settings updated, ref bool changed)
	{
		if (updated.Rating == Rating)
		{
			return updated;
		}
		changed = true;
		return updated with
		{
			Rating = Rating
		};
	}

	private void RecordUsageDay()
	{
		RatingMemory rating = Rating;
		UsageDays usageDays = new UsageDays(rating.DaysOfUse, rating.LastDayOfUse);
		UsageDays usageDays2 = usageDays.Record(DateTimeOffset.Now);
		if (!(usageDays2 == usageDays))
		{
			SaveRating(rating with
			{
				DaysOfUse = usageDays2.Count,
				LastDayOfUse = usageDays2.LastDay
			});
		}
	}

	private void SyncRating(double seconds)
	{
		if (seconds >= _nextUsageDayAt)
		{
			_nextUsageDayAt = seconds + 60.0;
			RecordUsageDay();
		}
		CountIslandOpen();
		SyncGameSession(seconds);
		if (_pendingWin != 0 && !_hosts.Any((IslandHost h) => h.Model.Mode == IslandMode.Expanded || h.Model.IsAnimating))
		{
			PhoneDrawer? phoneDrawerInstance = _phoneDrawerInstance;
			if (phoneDrawerInstance == null || !phoneDrawerInstance.IsOpen)
			{
				RatingWin pendingWin = _pendingWin;
				_pendingWin = RatingWin.None;
				MaybeAskForRating(pendingWin);
			}
		}
	}

	private void CountIslandOpen()
	{
		bool flag = _hosts.Any((IslandHost h) => h.Model.Mode == IslandMode.Expanded);
		bool num = flag && !_wasExpanded;
		_wasExpanded = flag;
		if (num && DemoHud == null && !_hosts.Any((IslandHost h) => h.Held))
		{
			RatingMemory ratingMemory = Rating;
			if (ratingMemory.IslandOpens < 20)
			{
				ratingMemory = ratingMemory with
				{
					IslandOpens = ratingMemory.IslandOpens + 1
				};
				SaveRating(ratingMemory);
			}
			NoteWin(RatingPromptPolicy.IslandOpened(ratingMemory.IslandOpens));
		}
	}

	private void CountFilesSent()
	{
		int downloads = _phone.Downloads;
		if (downloads <= _phoneSentSeen || DemoHud == "phone")
		{
			_phoneSentSeen = Math.Min(_phoneSentSeen, downloads);
			return;
		}
		int num = downloads - _phoneSentSeen;
		_phoneSentSeen = downloads;
		RatingMemory ratingMemory = Rating;
		if (ratingMemory.FilesSentToPhone < 5)
		{
			ratingMemory = ratingMemory with
			{
				FilesSentToPhone = Math.Min(5, ratingMemory.FilesSentToPhone + num)
			};
			SaveRating(ratingMemory);
		}
		NoteWin(RatingPromptPolicy.FileSent(ratingMemory.FilesSentToPhone));
	}

	private void SyncGameSession(double seconds)
	{
		if (_settings.OverlayFps && _hosts.Any((IslandHost h) => !h.WindowHidden && h.Model.OverlayActive && !h.Watcher.ExclusiveFullscreen))
		{
			if (_gameStripSince < 0.0)
			{
				_gameStripSince = seconds;
			}
			_gameStripSeenAt = seconds;
		}
		else if (!(_gameStripSince < 0.0) && !(seconds - _gameStripSeenAt < 30.0))
		{
			double num = _gameStripSeenAt - _gameStripSince;
			_gameStripSince = -1.0;
			if (num >= 600.0)
			{
				NoteWin(RatingWin.GameSessionWithStrip);
			}
		}
	}

	private void NoteWin(RatingWin win)
	{
		if (win != 0)
		{
			_pendingWin = win;
		}
	}

	private void MaybeAskForRating(RatingWin win)
	{
		if (StoreLicenseService.CanAsk && !_license.IsLocked)
		{
			RatingMemory rating = Rating;
			string version = PackageIdentity.Version;
			DateTimeOffset now = DateTimeOffset.Now;
			RatingPromptFacts ratingPromptFacts = new RatingPromptFacts(rating.DaysOfUse, win, IsIdle: true, version, rating.LastPromptedVersion, rating.LastPromptedAt, rating.HasRated);
			if (RatingPromptPolicy.ShouldPrompt(ratingPromptFacts, now) && RatingPromptPolicy.ShouldPrompt(ratingPromptFacts with
			{
				IsIdle = IsIdleForRating()
			}, now))
			{
				SaveRating(rating with
				{
					LastPromptedVersion = version,
					LastPromptedAt = now
				});
				Log.Write($"Rating: opening the Store's dialog ({win}, {rating.DaysOfUse} days of use).");
				AskForRatingAsync();
			}
		}
	}

	private async Task AskForRatingAsync()
	{
		if (await _store.RequestRatingAsync())
		{
			OnLoop(delegate
			{
				SaveRating(Rating with
				{
					HasRated = true
				});
				Log.Write("Rating: sent; the dialog will not open again.");
			});
		}
	}

	private void NoteRatedFromSettings()
	{
		if (!Rating.HasRated)
		{
			SaveRating(Rating with
			{
				HasRated = true
			});
			Log.Write("Rating: the Store page was opened from Settings; the dialog will not open again.");
		}
	}

	private bool IsIdleForRating()
	{
		if (_hiddenByUser)
		{
			return false;
		}
		if (_hosts.Any((IslandHost h) => h.Occlusion == Occlusion.Fullscreen || h.Watcher.ExclusiveFullscreen || h.Watcher.ForegroundIsGame || h.Model.OverlayActive))
		{
			return false;
		}
		if (_call.InCall || _mic.Snapshot.InUse || _privacy.Snapshot.Camera || _privacy.Snapshot.Screen || _recorder.IsRecording || _obs.State.Active)
		{
			return false;
		}
		if (Win32.SHQueryUserNotificationState(out var state) == 0 && state != 5)
		{
			return false;
		}
		return !FocusAssist.IsOn();
	}

	private void OnBarPressed(TaskbarPress press)
	{
		TaskbarScene barScene = _barScene;
		if ((object)barScene == null)
		{
			return;
		}
		TaskbarSlot slot = press.Slot;
		// Anything on the bar but the tray flyout's own button closes the flyout.
		if (!press.Down && slot.Kind != TaskbarSlotKind.TrayMore && slot.Kind != TaskbarSlotKind.Cluster && (slot.Kind != TaskbarSlotKind.Clock || barScene.Style != BarStyle.Minimal || press.Button == TaskbarButton.Right))
		{
			CloseTrayFlyout();
		}
		if (slot.Kind == TaskbarSlotKind.Tray)
		{
			TrayPress(barScene, slot.Index, press);
		}
		else
		{
			if (press.Down)
			{
				return;
			}
			if (press.Button == TaskbarButton.Right)
			{
				BarMenu(barScene, slot);
				return;
			}
			switch (slot.Kind)
			{
			case TaskbarSlotKind.Start:
				StartClicked();
				break;
			case TaskbarSlotKind.App:
				if (slot.Index < barScene.Apps.Count)
				{
					OpenBarApp(barScene.Apps[slot.Index]);
				}
				break;
			case TaskbarSlotKind.Extra:
				if (slot.Index == 0)
				{
					_media.TogglePlayPause();
					GiveFocusBack();
				}
				else
				{
					ToggleTimer();
					GiveFocusBack();
				}
				break;
			case TaskbarSlotKind.TrayMore:
				// The hidden icons open in the tray flyout above the chevron (App.TrayFlyout.cs).
				ToggleTrayFlyout(FlyoutFrom.TrayMore, press.SlotOnScreen);
				GiveFocusBack();
				break;
			case TaskbarSlotKind.Quick:
				ShellKeys.Press(91, 65);
				break;
			case TaskbarSlotKind.Clock:
				if (barScene.Style == BarStyle.Minimal)
				{
					ToggleTrayFlyout(FlyoutFrom.Clock, press.SlotOnScreen);
					GiveFocusBack();
				}
				else
				{
					ShellKeys.Press(91, 78);
				}
				break;
			case TaskbarSlotKind.Cluster:
				ToggleTrayFlyout(FlyoutFrom.Cluster, press.SlotOnScreen);
				GiveFocusBack();
				break;
			case TaskbarSlotKind.Divider:
			case TaskbarSlotKind.Tray:
			case TaskbarSlotKind.Gap:
				break;
			}
		}
	}

	private void StartClicked()
	{
		nint num = _bar?.FrontAtPress ?? 0;
		bool flag = WindowSwitch.IsStartMenu(num);
		if (WindowSwitch.Diagnose)
		{
			Log.Write($"Taskbar: Start clicked, front at press={WindowSwitch.ProcessOf(num)} 0x{num:X} -> {(flag ? "closed" : "opening")}");
		}
		if (!flag)
		{
			ShellKeys.Press(91);
		}
	}

	private void GiveFocusBack()
	{
		nint? num = _bar?.LastFront;
		if (num.HasValue)
		{
			nint valueOrDefault = num.GetValueOrDefault();
			if (valueOrDefault != 0)
			{
				WindowSwitch.Activate(valueOrDefault);
			}
		}
	}

	private void TrayPress(TaskbarScene scene, int index, TaskbarPress press)
	{
		if (index >= 0 && index < scene.Tray.Count)
		{
			MouseButton button = ((press.Button != 0) ? MouseButton.Right : MouseButton.Left);
			WindowSwitch.LetClickedAppTakeFocus();
			_shellBridge?.TrayClick(scene.Tray[index].Id, button, press.Down, press.SlotOnScreen);
		}
	}

	private void OpenBarApp(TaskbarApp app)
	{
		nint front = _bar?.FrontAtPress ?? 0;
		TaskbarApp taskbarApp2 = app with
		{
			Windows = [.. app.Windows.Select((TaskWindow w) => w with
			{
				IsActive = WindowSwitch.IsInFront(w.Handle, front),
				IsMinimized = WindowSwitch.IsMinimized(w.Handle)
			})]
		};
		TaskbarAppAction taskbarAppAction = TaskbarApps.OnClick(taskbarApp2);
		if (WindowSwitch.Diagnose)
		{
			Log.Write($"Taskbar: click on {app.Name}: front at click={WindowSwitch.ProcessOf(front)} 0x{front:X}, windows=[{string.Join(", ", taskbarApp2.Windows.Select((TaskWindow w) => $"0x{w.Handle:X} active={w.IsActive} minimized={w.IsMinimized}"))}] -> {taskbarAppAction.Kind} 0x{taskbarAppAction.Window:X}");
		}
		switch (taskbarAppAction.Kind)
		{
		case TaskbarAppActionKind.Launch:
		{
			string launchPath = app.LaunchPath;
			if (launchPath != null)
			{
				ShellBridge.Launch(launchPath);
			}
			break;
		}
		case TaskbarAppActionKind.Activate:
			WindowSwitch.Activate(taskbarAppAction.Window);
			break;
		case TaskbarAppActionKind.Minimize:
			WindowSwitch.Minimize(taskbarAppAction.Window);
			break;
		}
	}

	private void BarMenu(TaskbarScene scene, TaskbarSlot slot)
	{
		if (slot.Kind == TaskbarSlotKind.Start)
		{
			ShellKeys.Press(91, 88);
			return;
		}
		if (slot.Kind == TaskbarSlotKind.App && slot.Index < scene.Apps.Count)
		{
			AppMenu(scene.Apps[slot.Index]);
			return;
		}
		if (TrayMoreMenu(slot))
		{
			return;
		}
		int num = 2;
		List<TrayMenuItem> list = new List<TrayMenuItem>(num);
		CollectionsMarshal.SetCount(list, num);
		Span<TrayMenuItem> span = CollectionsMarshal.AsSpan(list);
		span[0] = new TrayMenuItem(4, Loc.T("Task Manager"));
		span[1] = new TrayMenuItem(5, Loc.T("Taskbar settings…"));
		switch (ShowBarMenu(list))
		{
		case 4:
			ShellBridge.Launch("taskmgr.exe");
			break;
		case 5:
			OpenSettingsAt("Taskbar", "Moku taskbar");
			break;
		}
	}

	private void AppMenu(TaskbarApp app)
	{
		string text = app.LaunchPath ?? _shellBridge?.State.Running.GetValueOrDefault(app.AppKey)?.LaunchPath;
		List<TrayMenuItem> list = new List<TrayMenuItem>();
		if (text != null)
		{
			list.Add(new TrayMenuItem(1, app.IsRunning ? Loc.T("New window") : Loc.T("Open")));
		}
		list.Add(new TrayMenuItem(2, app.IsPinned ? Loc.T("Unpin from taskbar") : Loc.T("Pin to taskbar"), Checked: false, app.IsPinned || text != null));
		if (app.IsRunning)
		{
			list.Add(TrayMenuItem.Separator);
			list.Add(new TrayMenuItem(3, (app.Windows.Count > 1) ? Loc.T("Close all windows") : Loc.T("Close window")));
		}
		switch (ShowBarMenu(list))
		{
		case 1:
			if (text != null)
			{
				ShellBridge.Launch(text);
			}
			break;
		case 2:
			TogglePin(app, text);
			break;
		case 3:
		{
			foreach (TaskWindow window in app.Windows)
			{
				_shellBridge?.Close(window.Handle);
			}
			break;
		}
		}
	}

	private int ShowBarMenu(List<TrayMenuItem> items)
	{
		nint num = _bar?.LastFront ?? 0;
		int result = TrayIcon.ShowMenu(Primary.Window.Handle, items);
		if (num != 0)
		{
			WindowSwitch.Activate(num);
		}
		return result;
	}

	private void TogglePin(TaskbarApp app, string? launch)
	{
		if (app.IsPinned)
		{
			HashSet<string> paths = (from p in _barPins?.Pins ?? Array.Empty<PinnedApp>()
				where p.AppKey == app.AppKey
				select p.LaunchPath).ToHashSet<string>(StringComparer.OrdinalIgnoreCase);
			EditBarPins(delegate(IReadOnlyList<TaskbarPin> pins)
			{
				List<TaskbarPin> list = new List<TaskbarPin>();
				list.AddRange(pins.Where((TaskbarPin p) => !paths.Contains(p.Path)));
				return new global::_003C_003Ez__ReadOnlyList<TaskbarPin>(list);
			});
		}
		else
		{
			if (launch == null)
			{
				return;
			}
			string name = app.Name;
			string appKey = app.AppKey;
			string key = appKey;
			string name2 = name;
			EditBarPins(delegate(IReadOnlyList<TaskbarPin> pins)
			{
				int num = 0;
				TaskbarPin[] array = new TaskbarPin[1 + pins.Count];
				foreach (TaskbarPin pin in pins)
				{
					array[num] = pin;
					num++;
				}
				array[num] = new TaskbarPin(launch, name2, key);
				return new global::_003C_003Ez__ReadOnlyArray<TaskbarPin>(array);
			});
		}
	}

	private string? BarLabel(TaskbarSlot slot, TaskbarScene scene)
	{
		object result;
		switch (slot.Kind)
		{
		case TaskbarSlotKind.Start:
			return Loc.T("Start");
		case TaskbarSlotKind.App:
			if (slot.Index < scene.Apps.Count)
			{
				return AppLabel(scene.Apps[slot.Index]);
			}
			break;
		case TaskbarSlotKind.Extra:
			if (slot.Index == 0)
			{
				MediaSnapshot snapshot = _media.Snapshot;
				if ((object)snapshot != null)
				{
					string title = snapshot.Title;
					if (title != null && title.Length > 0)
					{
						result = ((snapshot.Artist.Length > 0) ? (snapshot.Title + " – " + snapshot.Artist) : snapshot.Title);
						goto IL_00d5;
					}
				}
				result = null;
				goto IL_00d5;
			}
			return Loc.T("Focus timer");
		case TaskbarSlotKind.Tray:
			if (slot.Index < scene.Tray.Count)
			{
				return OneLine(scene.Tray[slot.Index].Title);
			}
			break;
		case TaskbarSlotKind.TrayMore:
			return TrayMoreLabel(scene);
		case TaskbarSlotKind.Quick:
			return QuickLabel(scene.Quick);
		case TaskbarSlotKind.Clock:
			return TaskbarRenderer.DateLabel(scene.Now);
		case TaskbarSlotKind.Cluster:
			{
				return ClusterLabel(scene);
			}
			IL_00d5:
			return (string?)result;
		}
		return null;
	}

	private static string QuickLabel(QuickStatus quick)
	{
		string text = quick.Network.Kind switch
		{
			NetworkKind.Ethernet => Loc.T("Ethernet"), 
			NetworkKind.Wifi => Loc.T("Wi-Fi"), 
			NetworkKind.Other => Loc.T("Connected"), 
			_ => Loc.T("No internet"), 
		};
		string text2 = (quick.Muted ? Loc.T("Muted") : Loc.T("Volume {0}%", (int)MathF.Round(quick.Volume * 100f)));
		return text + " · " + text2;
	}

	private static string AppLabel(TaskbarApp app)
	{
		return app.Windows.Count switch
		{
			0 => app.Name, 
			1 => OneLine(app.Windows[0].Title), 
			_ => Loc.T("{0} · {1} windows", app.Name, app.Windows.Count), 
		};
	}

	private static string OneLine(string text)
	{
		return string.Join(" · ", text.Split(new char[2] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
	}

	private void SyncCustomTaskbar(double seconds, float dt, bool checkTop, bool gameInFront, ref bool near)
	{
		try
		{
			if ((_barRebuild || CustomTaskbarOn != (_bar != null)) && seconds >= _barRetryAt)
			{
				RebuildCustomTaskbar(seconds);
			}
			if (_bar == null)
			{
				return;
			}
			if (_windowsPinsChanged)
			{
				FollowWindowsPins();
			}
			if (checkTop && _bar.CheckDevice())
			{
				foreach (IslandHost host in _hosts)
				{
					host.NeedsRedraw = true;
				}
			}
			near |= _bar.Poll(seconds, checkTop);
			_bar.SetGameInFront(gameInFront);
			_bar.SetGlass(BarGlassWanted, GlassFramesPerSecond);
			_bar.SyncInterval = FlyoutSyncInterval(_bar.RefreshHz, _bar.InUse);
			BarInputs barInputs = BarInputsNow(seconds);
			if (barInputs != _barInputs)
			{
				_barInputs = barInputs;
				_barScene = BuildBarScene(barInputs);
				_bar.SetLayout(_bar.Renderer.Arrange(_barScene));
			}
			_bar.Update(dt);
			SyncTrayExtras(seconds, checkTop, gameInFront, ref near);
			_barPassFailures = 0;
		}
		catch (Exception ex)
		{
			BarFailed("pass", ex, seconds, ref _barPassFailures);
		}
	}

	private bool RenderCustomTaskbar()
	{
		// The tray flyout and the top capsule draw beside the bar (App.TrayFlyout.cs).
		bool extras = RenderTrayExtrasGuarded();
		if (_bar == null || (object)_barScene == null || _bar.Hidden || (!_bar.NeedsRedraw && !_bar.Animating))
		{
			return extras;
		}
		try
		{
			TaskbarHost? bar = _bar;
			TaskbarScene? barScene = _barScene;
			TaskbarSlot? labelSlot = _bar.LabelSlot;
			object label;
			if (labelSlot.HasValue)
			{
				TaskbarSlot valueOrDefault = labelSlot.GetValueOrDefault();
				label = BarLabel(valueOrDefault, _barScene);
			}
			else
			{
				label = null;
			}
			bar.Render(barScene, (string?)label);
			_barFrameFailures = 0;
			return !_bar.LastFrameSkipped || extras;
		}
		catch (Exception ex)
		{
			BarFailed("frame", ex, _clock.Elapsed.TotalSeconds, ref _barFrameFailures);
			return false;
		}
	}

	private void BarFailed(string where, Exception ex, double seconds, ref int failures)
	{
		failures++;
		if (failures == 1 || failures % 20 == 0)
		{
			Log.Write($"Taskbar {where} failed ({failures} in a row): {ex}");
		}
		if (failures < 60)
		{
			return;
		}
		Log.Write("Taskbar: Moku's taskbar keeps failing; Windows' is back, and it is tried again in a minute");
		_barPassFailures = (_barFrameFailures = 0);
		_barRetryAt = seconds + 60.0;
		try
		{
			DisposeCustomTaskbar();
		}
		catch (Exception ex2)
		{
			Log.Write("Taskbar: taking it down: " + ex2.Message);
			_bar = null;
			_shellBridge = null;
		}
	}

	private void RebuildCustomTaskbar(double seconds)
	{
		_barRebuild = false;
		DisposeCustomTaskbar(parkTray: true);
		if (!CustomTaskbarOn)
		{
			return;
		}
		try
		{
			MONITORINFO monitor = Win32.GetMonitors().FirstOrDefault((MONITORINFO m) => (m.dwFlags & 1) != 0);
			if (monitor.cbSize == 0)
			{
				_barRetryAt = seconds + 60.0;
				return;
			}
			TaskbarHost taskbarHost = new TaskbarHost();
			BarStyle style = BarStyles.Parse(_settings.TaskbarStyle);
			taskbarHost.Create(monitor, style);
			taskbarHost.Renderer.Theme = Theme.Resolve(_settings.Surface, _settings.Accent);
			taskbarHost.Renderer.Flared = _settings.TaskbarFlare;
			taskbarHost.Pressed += OnBarPressed;
			WireBarDrag(taskbarHost);
			taskbarHost.DisplayChanged += delegate
			{
				_barRebuild = true;
			};
			taskbarHost.Window.CloseRequested = delegate
			{
				Win32.PostMessageW(Primary.Window.Handle, 16u, 0, 0);
			};
			taskbarHost.Window.TaskbarCreated += OnExplorerRestarted;
			_barExplorer = TaskbarControl.ExplorerTaskbar();
			_bar = taskbarHost;
			_pinWatcher = WatchWindowsPins();
			_windowsPinsChanged = true;
			SyncTaskbar();
			taskbarHost.Reserve();
			if (_network == null)
			{
				_network = new NetworkStatus();
				_network.Changed += Wake;
			}
			(_shellBridge = TakeParkedTray((int)MathF.Round(TaskbarRenderer.AppIconFor(style) * taskbarHost.Scale))).SetBarRect(taskbarHost.BarOnScreen);
			_barInputs = null;
			Log.Write("Taskbar: Moku's taskbar is up");
		}
		catch (Exception ex)
		{
			Log.Write("Taskbar: Moku's taskbar could not start, Windows' stays for now: " + ex);
			DisposeCustomTaskbar();
			_barRetryAt = seconds + 60.0;
		}
	}

	private void OnExplorerRestarted()
	{
		nint num = TaskbarControl.ExplorerTaskbar();
		if (num != _barExplorer)
		{
			_barExplorer = num;
			Log.Write("Taskbar: Explorer restarted; Moku's taskbar is built again");
			_barRebuild = true;
			_barRetryAt = _clock.Elapsed.TotalSeconds + 2.0;
		}
	}

	private ShellBridge TakeParkedTray(int iconPixels)
	{
		ShellBridge parkedBridge = _parkedBridge;
		if (parkedBridge != null && parkedBridge.IconPixels == iconPixels)
		{
			_parkedBridge = null;
			parkedBridge.Unpark();
			return parkedBridge;
		}
		DisposeParkedTray();
		ShellBridge shellBridge = new ShellBridge(iconPixels);
		shellBridge.Changed += Wake;
		return shellBridge;
	}

	private void DisposeParkedTray()
	{
		_parkedBridge?.Dispose();
		_parkedBridge = null;
	}

	private void DisposeCustomTaskbar(bool parkTray = false)
	{
		_pinWatcher?.Dispose();
		_pinWatcher = null;
		if (parkTray && _shellBridge != null)
		{
			DisposeParkedTray();
			_parkedBridge = _shellBridge;
			_parkedBridge.Park();
		}
		else
		{
			_shellBridge?.Dispose();
		}
		_shellBridge = null;
		DisposeTrayExtras();
		_bar?.Dispose();
		_bar = null;
		_barScene = null;
		_barInputs = null;
	}

	private BarInputs BarInputsNow(double seconds)
	{
		MediaSnapshot snapshot = _media.Snapshot;
		BarPins barPins = CurrentBarPins();
		_shellBridge?.SetPinsOnce(barPins.Pins);
		string timer = (_timer.IsActive ? PomodoroTimer.Format(_timer.Remaining(seconds)) : null);
		return new BarInputs(_shellBridge?.State ?? ShellState.Empty, barPins, DateTime.Now.Ticks / 600000000, snapshot.HasSession, snapshot.IsPlaying, _artworkVersion, timer, _audio.Snapshot, _power.Snapshot, _network?.Current ?? default(NetworkSnapshot), _barTrayExpanded, _settings.TaskbarAllTrayIcons, BarStyles.Parse(_settings.TaskbarStyle), _barClusterOpen, IslandShowsBarExtras(), _settings.TaskbarTrayShown, TrayPlacements.IsTop(_settings.TrayPlacement));
	}

	private TaskbarScene BuildBarScene(BarInputs inputs)
	{
		ShellState shell = inputs.Shell;
		string value;
		List<TaskWindow> windows = shell.Windows.Select((TaskWindow w) => (!inputs.Pins.Aliases.TryGetValue(w.AppKey, out value)) ? w : w with
		{
			AppKey = value
		}).ToList();
		RunningApp value2;
		List<TaskbarApp> apps = (from a in TaskbarApps.Arrange(inputs.Pins.Pins, windows)
			select (a.IsPinned || !shell.Running.TryGetValue(a.AppKey, out value2)) ? a : a with
			{
				Name = value2.Name
			}).ToList();
		QuickStatus quick = new QuickStatus(inputs.Network, inputs.Volume.Level, inputs.Volume.Muted, inputs.Power.HasBattery, inputs.Power.Percent, inputs.Power.IsCharging);
		TaskbarExtras extras = (inputs.IslandShowsExtras ? TaskbarExtras.None : new TaskbarExtras(inputs.Music, inputs.Playing, BarArtwork(inputs.Artwork), inputs.Timer));
		IReadOnlyList<TrayIconState> readOnlyList;
		if (!inputs.AllTray)
		{
			readOnlyList = ChosenTray(shell.Tray, inputs.TrayChosen);
		}
		else
		{
			List<TrayIconState> list = new List<TrayIconState>();
			list.AddRange(shell.Tray.Select((TrayIconState t) => t with
			{
				Shown = true
			}));
			IReadOnlyList<TrayIconState> readOnlyList2 = new global::_003C_003Ez__ReadOnlyList<TrayIconState>(list);
			readOnlyList = readOnlyList2;
		}
		IReadOnlyList<TrayIconState> tray = readOnlyList;
		return new TaskbarScene(apps, shell.AppIcons, tray, inputs.TrayExpanded, quick, extras, DateTime.Now, shell.IconLoading)
		{
			Style = inputs.Style,
			ClusterOpen = inputs.ClusterOpen,
			AllTray = inputs.AllTray,
			TrayChosen = (inputs.TrayChosen != null),
			TrayOnTop = inputs.TrayOnTop
		};
	}

	// The song and the timer sit on the bar only when the island cannot show them: hidden by the user or until
	// hover, stepped aside, or on another screen than the bar.
	private bool IslandShowsBarExtras()
	{
		TaskbarHost? bar = _bar;
		if (bar == null || _hiddenByUser || _settings.HiddenUntilHover)
		{
			return false;
		}
		return _hosts.Any((IslandHost h) => !h.WindowHidden && bar.OnMonitor(h.Monitor.rcMonitor));
	}

	private SKImage? BarArtwork(int version)
	{
		if (version == _barArtVersion)
		{
			return _barArt;
		}
		_barArtVersion = version;
		_barArt?.Dispose();
		return _barArt = CopyArtwork(_artwork);
	}

	private BarPins CurrentBarPins()
	{
		IReadOnlyList<TaskbarPin> readOnlyList = _settings.TaskbarPins;
		if (readOnlyList == null)
		{
			IReadOnlyList<TaskbarPin> seeded;
			readOnlyList = (seeded = TaskbarPins.FromWindows());
			_settingsEdits.Enqueue(delegate(Settings s)
			{
				if (s.TaskbarPins == null)
				{
					Settings obj = s with
					{
						TaskbarPins = seeded
					};
					List<string> list = new List<string>();
					list.AddRange(seeded.Select((TaskbarPin p) => p.Path));
					obj.TaskbarWindowsPins = new global::_003C_003Ez__ReadOnlyList<string>(list);
					return obj;
				}
				return s;
			});
		}
		BarPins barPins = _barPins;
		if ((object)barPins != null && barPins.From == readOnlyList)
		{
			return barPins;
		}
		var (pins, aliases) = TaskbarPins.Resolve(readOnlyList);
		return _barPins = new BarPins(readOnlyList, pins, aliases);
	}

	private void FollowWindowsPins()
	{
		_windowsPinsChanged = false;
		IReadOnlyList<TaskbarPin> windows = TaskbarPins.FromWindows();
		_settingsEdits.Enqueue(delegate(Settings s)
		{
			IReadOnlyList<TaskbarPin> source = s.TaskbarPins ?? windows;
			IReadOnlyList<string>? taskbarWindowsPins = s.TaskbarWindowsPins;
			List<string> list = new List<string>();
			list.AddRange(windows.Select((TaskbarPin p) => p.Path));
			global::_003C_003Ez__ReadOnlyList<string> windowsNow = new global::_003C_003Ez__ReadOnlyList<string>(list);
			List<string> list2 = new List<string>();
			list2.AddRange(source.Select((TaskbarPin p) => p.Path));
			PinChanges change = PinSync.Changes(taskbarWindowsPins, windowsNow, new global::_003C_003Ez__ReadOnlyList<string>(list2));
			bool flag = s.TaskbarWindowsPins?.SequenceEqual<string>(change.Seen, StringComparer.OrdinalIgnoreCase) ?? false;
			if (!change.Any && flag)
			{
				return s;
			}
			HashSet<string> removed = new HashSet<string>(change.Removed, StringComparer.OrdinalIgnoreCase);
			List<TaskbarPin> list3 = source.Where((TaskbarPin p) => !removed.Contains(p.Path)).ToList();
			HashSet<string> hashSet = (from k in list3.Select(TaskbarPins.KeyOf)
				where k.Length > 0
				select k).ToHashSet();
			foreach (TaskbarPin item in windows.Where((TaskbarPin p) => change.Added.Contains<string>(p.Path, StringComparer.OrdinalIgnoreCase)))
			{
				string text = TaskbarPins.KeyOf(item);
				if (text.Length > 0 && hashSet.Add(text))
				{
					list3.Add(item);
				}
			}
			if (change.Any)
			{
				Log.Write($"Taskbar: following Windows' pins, {change.Added.Count} added, {change.Removed.Count} removed");
			}
			return s with
			{
				TaskbarPins = list3,
				TaskbarWindowsPins = change.Seen
			};
		});
		Wake();
	}

	private FileSystemWatcher? WatchWindowsPins()
	{
		try
		{
			if (!Directory.Exists(TaskbarPins.WindowsPinFolder))
			{
				return null;
			}
			FileSystemWatcher fileSystemWatcher = new FileSystemWatcher(TaskbarPins.WindowsPinFolder, "*.lnk");
			fileSystemWatcher.NotifyFilter = NotifyFilters.FileName;
			FileSystemEventHandler value = delegate
			{
				_windowsPinsChanged = true;
				Wake();
			};
			fileSystemWatcher.Created += value;
			fileSystemWatcher.Deleted += value;
			fileSystemWatcher.Renamed += delegate
			{
				_windowsPinsChanged = true;
				Wake();
			};
			fileSystemWatcher.EnableRaisingEvents = true;
			return fileSystemWatcher;
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException) ? 1 : 0) != 0)
		{
			Log.Write("Taskbar: Windows' pins cannot be watched: " + ex.Message);
			return null;
		}
	}

	private void EditBarPins(Func<IReadOnlyList<TaskbarPin>, IReadOnlyList<TaskbarPin>> change)
	{
		_settingsEdits.Enqueue((Settings s) => s with
		{
			TaskbarPins = change(s.TaskbarPins ?? TaskbarPins.FromWindows())
		});
		Wake();
	}

	private bool WarmingUp(double seconds)
	{
		if (!_warmUpFinished)
		{
			return seconds < 180.0;
		}
		return false;
	}

	private void DisposeWarmUps()
	{
		foreach (WarmUpRun value in _warmUps.Values)
		{
			value.Dispose();
		}
		_warmUps.Clear();
	}

	private void SyncWarmUp(double seconds, bool near, bool anyHovered)
	{
		if (_warmUpFinished)
		{
			return;
		}
		if (!WarmingUp(seconds))
		{
			DisposeWarmUps();
			_warmUpFinished = true;
			Log.Write("Warm-up: given up; tabs not drawn ahead are drawn when first opened");
		}
		else
		{
			if (seconds < (LowEnd ? 10.0 : 4.0) || near || anyHovered || _hudUntil > seconds || _hosts.Any((IslandHost h) => h.Occlusion == Occlusion.Fullscreen))
			{
				return;
			}
			if (!_sweptBeforeWarmUp)
			{
				_sweptBeforeWarmUp = true;
				if (WarmUpDebug)
				{
					Log.Write("Memory: swept before the warm-up");
				}
				SweepMemory(seconds);
				return;
			}
			foreach (IslandHost item in _warmUps.Keys.Where((IslandHost h) => !_hosts.Contains(h)).ToList())
			{
				_warmUps[item].Dispose();
				_warmUps.Remove(item);
			}
			foreach (IslandHost host in _hosts)
			{
				if (host.Gpu.DeviceLost || host.WindowHidden || host.GameInFront || host.Model.IsAnimating || host.Model.Mode == IslandMode.Expanded)
				{
					continue;
				}
				if (!_warmUps.TryGetValue(host, out WarmUpRun value) || value.Generation != host.Gpu.DeviceGeneration)
				{
					value?.Dispose();
					value = StartWarmUp(host);
					_warmUps[host] = value;
				}
				if (value.Steps.Count == 0)
				{
					value.Dispose();
					continue;
				}
				DrawWarmUpStep(host, value, seconds);
				if (value.Steps.Count == 0)
				{
					value.Dispose();
				}
				return;
			}
			_warmUpFinished = _hosts.Count > 0 && _hosts.All((IslandHost h) => !h.Gpu.DeviceLost && _warmUps.TryGetValue(h, out WarmUpRun value2) && value2.Steps.Count == 0 && value2.Generation == h.Gpu.DeviceGeneration);
			if (!_warmUpFinished)
			{
				return;
			}
			DisposeWarmUps();
			Log.Write("Warm-up: every tab drawn once ahead of the first hover");
		}
	}

	private WarmUpRun StartWarmUp(IslandHost host)
	{
		IslandModel model = host.Model;
		List<CardPanel> list = IslandModel.PanelOrder.Where(model.IsPanelAvailable).ToList();
		List<CardPanel> list2 = (from p in list
			where (p == CardPanel.Media || p == CardPanel.Widgets) ? true : false
			orderby p
			select p).ToList();
		Queue<WarmUpStep> queue = new Queue<WarmUpStep>(from p in list2.Concat(list.Except(list2))
			select new WarmUpStep(p, WithSampleData: false));
		if (list.Contains(CardPanel.Widgets))
		{
			queue.Enqueue(new WarmUpStep(CardPanel.Widgets, WithSampleData: true));
		}
		if (ShownWidgets(_settings).Contains(WidgetTiles.Photos))
		{
			Photos.Sync(shown: true, _settings.PhotosFolder);
		}
		return new WarmUpRun(host.Gpu.DeviceGeneration, host.Renderer.CreateWarmUpTwin(), queue);
	}

	private void DrawWarmUpStep(IslandHost host, WarmUpRun run, double seconds)
	{
		WarmUpStep warmUpStep = run.Steps.Dequeue();
		long timestamp = Stopwatch.GetTimestamp();
		try
		{
			IslandModel settled = WarmUpModel(host.Model, warmUpStep.Panel, opening: false);
			IslandModel opening = WarmUpModel(host.Model, warmUpStep.Panel, opening: true);
			DateTimeOffset wall = DateTimeOffset.Now;
			PanelContent panels = BuildPanelContent(seconds);
			if (warmUpStep.WithSampleData)
			{
				panels = WithSampleWidgets(panels, wall);
			}
			HudContent hud = new HudContent(_hudKind, _audio.Snapshot, _power.Snapshot, _brightness.Snapshot, _hudDevice, _hudNotification, _hudMessage, _hudColor);
			MediaSnapshot media = _media.Snapshot;
			using GlassLease glassLease = host.LeaseGlass();
			run.Twin.GlassBackdrop = glassLease.Picture;
			run.Twin.StageOnScreen = host.Renderer.StageOnScreen;
			host.Gpu.WarmUp(delegate(SKCanvas canvas)
			{
				run.Twin.Pointer = null;
				run.Twin.Draw(canvas, host.Scale, host.StageWidthDip, settled, media, _artwork, hud, panels, wall, seconds);
				run.Twin.Pointer = new SKPoint(host.StageWidthDip / 2f, 70f);
				run.Twin.Draw(canvas, host.Scale, host.StageWidthDip, opening, media, _artwork, hud, panels, wall, seconds + 0.05);
			});
			run.Twin.GlassBackdrop = null;
			if (WarmUpDebug)
			{
				Log.Write($"Warm-up: {warmUpStep.Panel}{(warmUpStep.WithSampleData ? " (sample data)" : "")} in {Stopwatch.GetElapsedTime(timestamp).TotalMilliseconds:0} ms");
			}
		}
		catch (Exception ex)
		{
			Log.Write("Warm-up: " + ex.Message);
			run.Steps.Clear();
			run.Dispose();
			_warmUps.Remove(host);
		}
	}

	private IslandModel WarmUpModel(IslandModel live, CardPanel panel, bool opening)
	{
		IslandModel islandModel = new IslandModel(_metrics)
		{
			Notch = live.Notch,
			CornerRoundness = live.CornerRoundness,
			TopGap = live.TopGap,
			ReduceMotion = live.ReduceMotion,
			ChatEnabled = live.ChatEnabled,
			AgentsEnabled = live.AgentsEnabled,
			DeckEnabled = live.DeckEnabled
		};
		islandModel.SetTiles(live.HasTiles);
		islandModel.SetMedia(live.HasMedia);
		islandModel.SetTickerStrip(live.TickerStrip);
		islandModel.SetWidgetRows(live.WidgetRows);
		islandModel.SetShelfRows(live.ShelfRows);
		islandModel.SetPanel(panel);
		islandModel.SetHovered(hovered: true);
		if (!opening)
		{
			islandModel.SnapToTargets();
		}
		else
		{
			for (int i = 0; i < 90; i++)
			{
				if (!(islandModel.ExpandProgress < 0.55f))
				{
					break;
				}
				islandModel.Update(1f / 60f);
			}
		}
		return islandModel;
	}

	private static PanelContent WithSampleWidgets(PanelContent panels, DateTimeOffset now)
	{
		return panels with
		{
			Weather = new WeatherSnapshot("Warm-up", 18.0, 21.0, 12.0, WeatherIcon.PartlyCloudy, Fahrenheit: false, now, Guessed: false, "", -1, IsDay: true, null, null, default(TimeSpan), null, null),
			Stats = new StatsSnapshot(34f, 12f, 56f, 120000.0, 20000.0, 8.9, 16.0, 62f, 54f),
			Events = new global::_003C_003Ez__ReadOnlySingleElementList<CalendarEvent>(new CalendarEvent("Warm-up", now.AddMinutes(30.0), now.AddMinutes(60.0), AllDay: false))
		};
	}

	private float ScreenScale(IslandHost host)
	{
		return host.Scale * 100f / (float)Math.Clamp(_settings.Size, 70, 150);
	}

	private static IReadOnlyList<WidgetTiles> ShownWidgets(Settings s)
	{
		return s.PanelWidgets();
	}

	private static bool WidgetInUse(Settings s, WidgetTiles tile)
	{
		if (!ShownWidgets(s).Contains(tile))
		{
			return OnDesktop(s, tile);
		}
		return true;
	}

	private static bool OnDesktop(Settings s, WidgetTiles tile)
	{
		string name = Enum.GetName(tile);
		foreach (DesktopWidget desktopWidget in s.DesktopWidgets)
		{
			if (desktopWidget.Tile == name)
			{
				return true;
			}
		}
		return false;
	}

	private static bool WeatherInUse(Settings s)
	{
		if (!WidgetInUse(s, WidgetTiles.Weather) && !WidgetInUse(s, WidgetTiles.Air) && !WidgetInUse(s, WidgetTiles.Sun))
		{
			return IdleFace.NeedsWeather(IdleFace.Parse(s.IdleShows));
		}
		return true;
	}

	private bool WidgetSeen(WidgetTiles tile)
	{
		if (!_hosts.Any((IslandHost h) => h.Model.Mode == IslandMode.Expanded && h.Model.Panel == CardPanel.Widgets) || !ShownWidgets(_settings).Contains(tile))
		{
			return DesktopTileSeen(tile);
		}
		return true;
	}

	private bool DesktopTileSeen(WidgetTiles tile)
	{
		if (!OnDesktop(_settings, tile) || _hosts.Any((IslandHost h) => h.Occlusion == Occlusion.Fullscreen))
		{
			return false;
		}
		double totalSeconds = _clock.Elapsed.TotalSeconds;
		string text = tile.ToString();
		if (!_desktopSeen.TryGetValue(text, out (double, bool) value) || totalSeconds - value.Item1 >= 0.5)
		{
			value = (_desktopSeen[text] = (totalSeconds, !SettingsWindow.DesktopWidgetCovered(text)));
		}
		return value.Item2;
	}

	private void SyncWidgetServices()
	{
		_pinger.Wanted = WidgetSeen(WidgetTiles.Ping);
		_siteChecker.Wanted = WidgetInUse(_settings, WidgetTiles.Website);
		_rates.Wanted = WidgetInUse(_settings, WidgetTiles.Currency) || SettingsWindow.CalculatorOpen;
		if ((WidgetInUse(_settings, WidgetTiles.ScreenTime) || WidgetInUse(_settings, WidgetTiles.PlayTime)) && _hosts.Count > 0)
		{
			ForegroundWatcher watcher = Primary.Watcher;
			_screenTime.Tick(watcher.ForegroundProcess, watcher.ForegroundPid, watcher.ForegroundIsGame || Primary.GameInFront, _media.Snapshot.IsPlaying);
		}
		else
		{
			_screenTime.Pause();
		}
	}

	private bool LiveTilesOpen()
	{
		if (_hosts.Any((IslandHost h) => h.Model.Mode == IslandMode.Expanded && h.Model.Panel == CardPanel.Widgets))
		{
			return ShownWidgets(_settings).Any(delegate(WidgetTiles t)
			{
				switch (t)
				{
				case WidgetTiles.Website:
				case WidgetTiles.Ping:
				case WidgetTiles.PlayTime:
				case WidgetTiles.ScreenTime:
				case WidgetTiles.Progress:
					return true;
				default:
					return false;
				}
			});
		}
		return false;
	}

	private WidgetExtras WidgetExtrasNow()
	{
		return new WidgetExtras(_settings.Todos, WorldClock.Find(_settings.WorldClockCity, DateTimeOffset.Now.Offset), _photoFrame?.Image, _photoFrame?.Status ?? "", _bluetooth.Devices, _settings.NoteText, _settings.CountdownTitle, Countdown.ParseDate(_settings.CountdownDate), _settings.CalcLine, _settings.CalcAnswer, _rates.Snapshot, _siteChecker.Sites, _pinger.Stats, _pinger.Host, _screenTime.Today, WatchLists.Cities(new global::_003C_003Ez__ReadOnlyArray<string>(new string[3] { _settings.WorldClockCity, _settings.WorldClockCity2, _settings.WorldClockCity3 }), DateTimeOffset.Now.Offset));
	}

	private void SyncWidgets(double seconds)
	{
		bool flag = _hosts.Any((IslandHost h) => h.Model.Mode == IslandMode.Expanded && h.Model.Panel == CardPanel.Widgets);
		_ticker.SetShown(flag);
		SyncWidgetServices();
		if (_hosts.Any((IslandHost h) => h.Occlusion == Occlusion.Fullscreen))
		{
			WallpaperBackdrop.Rest();
			return;
		}
		if ((flag && ShownWidgets(_settings).Contains(WidgetTiles.Photos)) || OnDesktop(_settings, WidgetTiles.Photos))
		{
			Photos.Sync(shown: true, _settings.PhotosFolder);
		}
		RefreshDesktopWidgets(seconds);
	}

	private void ToggleTodo(int shownIndex)
	{
		IReadOnlyList<TodoItem> readOnlyList = TodoList.ForDisplay(_settings.Todos);
		if (shownIndex >= 0 && shownIndex < readOnlyList.Count)
		{
			string id = readOnlyList[shownIndex].Id;
			EditTodos((IReadOnlyList<TodoItem> list) => TodoList.Toggle(list, id));
		}
	}

	private void NewTodo()
	{
		SettingsWindow.ShowTodos(_settings, () => _settings.Todos, EditTodos);
	}

	private void EditTodos(Func<IReadOnlyList<TodoItem>, IReadOnlyList<TodoItem>> change)
	{
		_settingsEdits.Enqueue((Settings s) => s with
		{
			Todos = change(s.Todos)
		});
		Wake();
	}

	private void OpenNote()
	{
		SettingsWindow.ShowNote(_settings, () => _settings.NoteText, delegate(string text)
		{
			_settingsEdits.Enqueue((Settings s) => s with
			{
				NoteText = text
			});
			RefreshDesktopTile(WidgetTiles.Note);
			Wake();
		});
	}

	private void OpenCalculator()
	{
		SettingsWindow.ShowCalculator(_settings, _settings.CalcLine, (string from, string to) => _rates.Snapshot.Rate(from, to), delegate(string line, string answer)
		{
			_settingsEdits.Enqueue((Settings s) => s with
			{
				CalcLine = line,
				CalcAnswer = answer
			});
			RefreshDesktopTile(WidgetTiles.Calculator);
			Wake();
		});
	}

	private void OpenSite(int index)
	{
		IReadOnlyList<SiteStatus> sites = _siteChecker.Sites;
		if (index < 0 || index >= sites.Count)
		{
			return;
		}
		try
		{
			Process.Start(new ProcessStartInfo(sites[index].Site.ToString())
			{
				UseShellExecute = true
			});
		}
		catch (Exception ex)
		{
			Log.Write("Website widget: open: " + ex.Message);
		}
	}

	private void OpenPhoto()
	{
		string text = _photoFrame?.ImagePath;
		if (text == null)
		{
			OpenSettingsAt("Widgets", "Widgets");
			return;
		}
		try
		{
			Process.Start(new ProcessStartInfo(text)
			{
				UseShellExecute = true
			});
		}
		catch (Exception ex)
		{
			Log.Write("Photos: open: " + ex.Message);
		}
	}

	private Task<TilePicture?> WidgetPreview(WidgetTiles tile)
	{
		TaskCompletionSource<TilePicture?> done = new TaskCompletionSource<TilePicture>(TaskCreationOptions.RunContinuationsAsynchronously);
		OnLoop(delegate
		{
			try
			{
				IslandHost primary = Primary;
				if (tile == WidgetTiles.Photos)
				{
					Photos.Sync(shown: true, _settings.PhotosFolder);
				}
				done.SetResult(primary.Renderer.RenderTile(tile, BuildPanelContent(_clock.Elapsed.TotalSeconds), DateTimeOffset.Now, ScreenScale(primary)));
			}
			catch (Exception ex)
			{
				Log.Write("Widget preview: " + ex.Message);
				done.SetResult(null);
			}
		});
		return done.Task;
	}

	private void OnWidgetDragStarted(IslandHost host, WidgetTiles tile)
	{
		if (!WidgetChoice.Catalogue.Contains(tile))
		{
			return;
		}
		TilePicture tilePicture = ((tile == WidgetTiles.DayClock) ? RenderDayClock(host) : host.Renderer.RenderTile(tile, BuildPanelContent(_clock.Elapsed.TotalSeconds), DateTimeOffset.Now, ScreenScale(host), DesktopZoom));
		if ((object)tilePicture == null)
		{
			return;
		}
		string name = tile.ToString();
		SettingsWindow.DragDesktopWidget(name, tilePicture, host.VisibleIslandScreenRect(), delegate(double x, double y)
		{
			Log.Write("Widgets: " + name + " pinned to the desktop");
			_settingsEdits.Enqueue((Settings s) => s with
			{
				DesktopWidgets = [.. s.DesktopWidgets.Where((DesktopWidget w) => w.Tile != name), new DesktopWidget(name, x, y)]
			});
			Wake();
		});
	}

	private void SyncDesktopWidgets()
	{
		SettingsWindow.SyncDesktopWidgets(_settings.DesktopWidgets, delegate(DesktopWidget moved)
		{
			_settingsEdits.Enqueue((Settings s) => s with
			{
				DesktopWidgets = [.. s.DesktopWidgets.Select((DesktopWidget w) => (!(w.Tile == moved.Tile)) ? w : moved)]
			});
		}, delegate(string removed)
		{
			Log.Write("Widgets: " + removed + " taken off the desktop");
			_settingsEdits.Enqueue((Settings s) => s with
			{
				DesktopWidgets = [.. s.DesktopWidgets.Where((DesktopWidget w) => w.Tile != removed)]
			});
			Wake();
		}, delegate(string tile, Hit hit)
		{
			OnLoop(delegate
			{
				OnDesktopWidgetClicked(tile, hit);
			});
		}, delegate(string tile, int notches)
		{
			OnLoop(delegate
			{
				OnDesktopWidgetScrolled(tile, notches);
			});
		}, delegate(string colour)
		{
			OnLoop(delegate
			{
				_settingsEdits.Enqueue((Settings s) => s with
				{
					DayClockColor = DayClock.ParseColour(colour)
				});
				Wake();
			});
		});
		_desktopDrawnAt.Clear();
		_dayClockShows = null;
		_desktopTick?.Dispose();
		_desktopTick = null;
		WidgetTiles result;
		WidgetTiles[] array = (from w in _settings.DesktopWidgets
			select Enum.TryParse<WidgetTiles>(w.Tile, out result) ? result : WidgetTiles.None into t
			where t != WidgetTiles.None
			select t).ToArray();
		if (array.Length != 0)
		{
			int num = (int)(array.Min((WidgetTiles t) => DesktopRefreshSeconds(t, timerRunning: true)) * 1000.0);
			_desktopTick = new Timer(delegate
			{
				WakeLoop();
			}, null, num, num);
		}
		WallpaperBackdrop.Changed = WakeLoop;
		LiveWallpaperFollow.Changed = WakeLoop;
		Wake();
	}

	private void OnDesktopWidgetClicked(string tile, Hit hit)
	{
		if (_hosts.Count != 0)
		{
			switch (hit.Kind)
			{
			case IslandHit.WidgetSettings:
				OpenSettingsAt("Widgets", "Widgets");
				break;
			case IslandHit.TimerToggle:
			case IslandHit.TimerReset:
			case IslandHit.TimerShorter:
			case IslandHit.TimerLonger:
			case IslandHit.TodoToggle:
			case IslandHit.TodoAdd:
			case IslandHit.PhotoOpen:
			case IslandHit.NoteOpen:
			case IslandHit.CalcOpen:
			case IslandHit.SiteOpen:
				OnClicked(Primary, hit, 0f, 0f);
				_desktopDrawnAt.Remove(tile);
				Wake();
				break;
			default:
				Log.Write($"Desktop widget {tile}: {hit.Kind} is not a widget's button");
				break;
			}
		}
	}

	private void OnDesktopWidgetScrolled(string tile, int notches)
	{
		if (!(tile != "DayClock") && notches != 0)
		{
			_settingsEdits.Enqueue((Settings s) => s with
			{
				DayClockSize = DayClock.Step(s.DayClockSize, notches)
			});
			Wake();
		}
	}

	private TilePicture? RenderDayClock(IslandHost host)
	{
		return host.Renderer.RenderDayClock(DateTimeOffset.Now, ScreenScale(host), _settings.DayClockSize, _settings.DayClockColor);
	}

	private static double DesktopRefreshSeconds(WidgetTiles tile, bool timerRunning)
	{
		int num;
		switch (tile)
		{
		case WidgetTiles.Stats:
			num = 1;
			break;
		case WidgetTiles.Timer:
			num = (timerRunning ? 1 : 20);
			break;
		case WidgetTiles.Clock:
			num = 5;
			break;
		case WidgetTiles.DayClock:
			num = 1;
			break;
		case WidgetTiles.Ping:
			num = 2;
			break;
		case WidgetTiles.Website:
		case WidgetTiles.PlayTime:
		case WidgetTiles.ScreenTime:
			num = 30;
			break;
		case WidgetTiles.Countdown:
		case WidgetTiles.Sun:
		case WidgetTiles.Progress:
			num = 60;
			break;
		case WidgetTiles.Currency:
		case WidgetTiles.Air:
			num = 300;
			break;
		default:
			num = 20;
			break;
		}
		return num;
	}

	private void RefreshDesktopWidgets(double seconds)
	{
		if (_settings.DesktopWidgets.Count == 0 || _hosts.Count == 0)
		{
			_desktopWallLease?.Dispose();
			_desktopWallLease = null;
			return;
		}
		WidgetTiles result;
		bool flag = !_settings.DesktopWidgets.Any((DesktopWidget w) => w.Tile != "DayClock" && Enum.TryParse<WidgetTiles>(w.Tile, out result) && DesktopTileSeen(result));
		if (flag)
		{
			WallpaperBackdrop.Rest();
		}
		GlassBackdrop? glassBackdrop;
		if (!Theme.IsLiquidGlass(_settings.Surface))
		{
			_desktopWallLease?.Dispose();
			_desktopWallLease = null;
			glassBackdrop = null;
		}
		else if (flag && _desktopWallLease != null)
		{
			glassBackdrop = _desktopWallLease.Picture;
		}
		else
		{
			WallpaperBackdrop.Lease? nextLease = WallpaperBackdrop.LeaseCurrent(seconds);
			if (ReferenceEquals(nextLease?.Picture, _desktopWallLease?.Picture))
			{
				nextLease?.Dispose();
			}
			else
			{
				_desktopWallLease?.Dispose();
				_desktopWallLease = nextLease;
				_desktopDrawnAt.Clear();
			}
			glassBackdrop = _desktopWallLease?.Picture;
		}
		IslandHost primary = Primary;
		bool flag2 = (object)glassBackdrop != null && !flag && WallpaperBackdrop.IsLive;
		if (flag2)
		{
			LiveWallpaperFollow.Want(DesktopGlassRegions(primary));
		}
		else
		{
			ForgetDesktopGlass();
		}
		TakeDesktopGlass();
		PanelContent? panelContent = null;
		foreach (DesktopWidget desktopWidget in _settings.DesktopWidgets)
		{
			if (!Enum.TryParse<WidgetTiles>(desktopWidget.Tile, out var result2))
			{
				continue;
			}
			if (!DesktopTileSeen(result2))
			{
				_desktopHidden.Add(desktopWidget.Tile);
				continue;
			}
			if (_desktopHidden.Remove(desktopWidget.Tile))
			{
				_desktopDrawnAt.Remove(desktopWidget.Tile);
				if (result2 == WidgetTiles.DayClock)
				{
					_dayClockShows = null;
				}
			}
			if (result2 == WidgetTiles.DayClock)
			{
				RefreshDayClock(primary, seconds);
				continue;
			}
			GlassBackdrop glassBackdrop2 = (flag2 ? _desktopGlass.GetValueOrDefault(desktopWidget.Tile) : null);
			if (((object)glassBackdrop2 == null || !_desktopGlassFresh.Remove(desktopWidget.Tile)) && _desktopDrawnAt.TryGetValue(desktopWidget.Tile, out var value) && seconds - value < DesktopRefreshSeconds(result2, _timer.IsRunning))
			{
				continue;
			}
			_desktopDrawnAt[desktopWidget.Tile] = seconds;
			PanelContent valueOrDefault = panelContent.GetValueOrDefault();
			if (!panelContent.HasValue)
			{
				valueOrDefault = BuildPanelContent(seconds);
				panelContent = valueOrDefault;
			}
			try
			{
				if ((object)glassBackdrop != null && SettingsWindow.TryDesktopOrigin(desktopWidget.Tile, out (int, int) origin))
				{
					SKSize sKSize = primary.Renderer.TileSize();
					float num = ScreenScale(primary) * DesktopZoom;
					primary.Renderer.TileOnScreen = new SKPointI(origin.Item1, origin.Item2);
					primary.Renderer.TileBackdrop = glassBackdrop2 ?? WallpaperBackdrop.Under(glassBackdrop, SKRectI.Create(origin.Item1, origin.Item2, (int)(sKSize.Width * num), (int)(sKSize.Height * num)));
				}
				TilePicture tilePicture = primary.Renderer.RenderTile(result2, panelContent.Value, DateTimeOffset.Now, ScreenScale(primary), DesktopZoom);
				if ((object)tilePicture != null)
				{
					SettingsWindow.ShowDesktopPicture(desktopWidget.Tile, tilePicture);
				}
			}
			catch (Exception ex)
			{
				Log.Write("Desktop widget " + desktopWidget.Tile + ": " + ex.Message);
			}
			finally
			{
				primary.Renderer.TileBackdrop = null;
			}
		}
	}

	private void RefreshDayClock(IslandHost host, double seconds)
	{
		if (_desktopDrawnAt.TryGetValue("DayClock", out var value) && seconds - value < DesktopRefreshSeconds(WidgetTiles.DayClock, timerRunning: false))
		{
			return;
		}
		_desktopDrawnAt["DayClock"] = seconds;
		DayClock.Lines value2 = DayClock.Text(DateTimeOffset.Now, ClockFormat.Mode, CultureInfo.CurrentCulture);
		string text = $"{value2}|{_settings.DayClockSize}|{_settings.DayClockColor}|{ScreenScale(host)}";
		if (text == _dayClockShows)
		{
			return;
		}
		try
		{
			TilePicture tilePicture = RenderDayClock(host);
			if ((object)tilePicture != null)
			{
				SettingsWindow.ShowDesktopPicture("DayClock", tilePicture);
				_dayClockShows = text;
			}
		}
		catch (Exception ex)
		{
			Log.Write("Desktop widget DayClock: " + ex.Message);
		}
	}

	private Dictionary<string, RECT> DesktopGlassRegions(IslandHost host)
	{
		SKSize sKSize = host.Renderer.TileSize();
		float num = ScreenScale(host) * DesktopZoom;
		int num2 = (int)(16f * num);
		Dictionary<string, RECT> dictionary = new Dictionary<string, RECT>(StringComparer.Ordinal);
		foreach (DesktopWidget desktopWidget in _settings.DesktopWidgets)
		{
			if (desktopWidget.Tile != "DayClock" && !_desktopHidden.Contains(desktopWidget.Tile) && SettingsWindow.TryDesktopOrigin(desktopWidget.Tile, out (int, int) origin))
			{
				dictionary[desktopWidget.Tile] = new RECT
				{
					Left = origin.Item1 - num2,
					Top = origin.Item2 - num2,
					Right = origin.Item1 + (int)(sKSize.Width * num) + num2,
					Bottom = origin.Item2 + (int)(sKSize.Height * num) + num2
				};
			}
		}
		return dictionary;
	}

	private void TakeDesktopGlass()
	{
		Dictionary<string, GlassBackdrop> dictionary = LiveWallpaperFollow.TakeNew();
		if (dictionary == null)
		{
			return;
		}
		foreach (var (text2, value) in dictionary)
		{
			if (_desktopGlass.Remove(text2, out GlassBackdrop value2))
			{
				value2.Image.Dispose();
			}
			_desktopGlass[text2] = value;
			_desktopGlassFresh.Add(text2);
		}
	}

	private void ForgetDesktopGlass()
	{
		Dictionary<string, GlassBackdrop> dictionary = LiveWallpaperFollow.TakeNew();
		if (dictionary != null)
		{
			foreach (GlassBackdrop value in dictionary.Values)
			{
				value.Image.Dispose();
			}
		}
		foreach (GlassBackdrop value2 in _desktopGlass.Values)
		{
			value2.Image.Dispose();
		}
		_desktopGlass.Clear();
		_desktopGlassFresh.Clear();
	}

	private void RefreshDesktopTiles()
	{
		_desktopDrawnAt.Clear();
		_dayClockShows = null;
	}

	private void ClearDesktopWidgets()
	{
		_settingsEdits.Enqueue((Settings s) => s with
		{
			DesktopWidgets = Array.Empty<DesktopWidget>()
		});
		Wake();
	}

	private void RefreshDesktopTile(WidgetTiles tile)
	{
		_desktopDrawnAt.Remove(tile.ToString());
	}

	private void DisposeWidgets()
	{
		_desktopTick?.Dispose();
		_photoFrame?.Dispose();
		_desktopWallLease?.Dispose();
		_desktopWallLease = null;
		ForgetDesktopGlass();
		WallpaperBackdrop.Changed = null;
		LiveWallpaperFollow.Shutdown();
		WallpaperBackdrop.Shutdown();
	}

	static App()
	{
		string environmentVariable = Environment.GetEnvironmentVariable("MOKU_DEMO_CALL");
		string demoCall = ((environmentVariable == "live") ? "live" : ((!(environmentVariable == "muted")) ? "" : "muted"));
		DemoCall = demoCall;
		DemoRec = Environment.GetEnvironmentVariable("MOKU_DEMO_REC") == "1";
		DemoPhone = new Lazy<PhoneShareState>(PhoneShareService.DemoState);
		WarmUpDebug = Environment.GetEnvironmentVariable("MOKU_LOOP_DEBUG") == "1";
		DesktopZoom = ((float.TryParse(Environment.GetEnvironmentVariable("MOKU_DESKTOP_ZOOM"), NumberStyles.Float, CultureInfo.InvariantCulture, out var result) && result > 0.5f && result < 4f) ? result : 1.25f);
	}
}
