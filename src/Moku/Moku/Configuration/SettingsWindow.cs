using System;
using System.Buffers;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Win32;
using Moku.Core.Accessibility;
using Moku.Core.Activities;
using Moku.Core.Agents;
using Moku.Core.Diagnostics;
using Moku.Core.Integrations;
using Moku.Core.Media;
using Moku.Core.Rules;
using Moku.Core.Store;
using Moku.Core.Widgets;
using Moku.Localization;
using Moku.Platform;
using Moku.Rendering;
using Moku.Scene;
using Moku.Services;
using SkiaSharp;

namespace Moku.Configuration;

internal static partial class SettingsWindow
{
	private sealed record RunningApp(string Process, string Name, string? Path);

	[CompilerGenerated]
	private sealed class _003CShrinkers_003Ed__106 : IEnumerable<FrameworkElement>, IEnumerable, IEnumerator<FrameworkElement>, IEnumerator, IDisposable
	{
		private int _003C_003E1__state;

		private FrameworkElement _003C_003E2__current;

		private int _003C_003El__initialThreadId;

		private FrameworkElement root;

		public FrameworkElement _003C_003E3__root;

		private IEnumerator<FrameworkElement> _003C_003E7__wrap1;

		private IEnumerator<FrameworkElement> _003C_003E7__wrap2;

		FrameworkElement IEnumerator<FrameworkElement>.Current
		{
			[DebuggerHidden]
			get
			{
				return _003C_003E2__current;
			}
		}

		object IEnumerator.Current
		{
			[DebuggerHidden]
			get
			{
				return _003C_003E2__current;
			}
		}

		[DebuggerHidden]
		public _003CShrinkers_003Ed__106(int _003C_003E1__state)
		{
			this._003C_003E1__state = _003C_003E1__state;
			_003C_003El__initialThreadId = Environment.CurrentManagedThreadId;
		}

		[DebuggerHidden]
		void IDisposable.Dispose()
		{
			int num = _003C_003E1__state;
			if ((uint)(num - -4) <= 1u || num == 2)
			{
				try
				{
					if (num == -4 || num == 2)
					{
						try
						{
						}
						finally
						{
							_003C_003Em__Finally2();
						}
					}
				}
				finally
				{
					_003C_003Em__Finally1();
				}
			}
			_003C_003E7__wrap1 = null;
			_003C_003E7__wrap2 = null;
			_003C_003E1__state = -2;
		}

		private bool MoveNext()
		{
			try
			{
				switch (_003C_003E1__state)
				{
				default:
					return false;
				case 0:
					_003C_003E1__state = -1;
					if (root.Tag is string text && text == "shrink-when-stacked" && !double.IsNaN(root.Width))
					{
						_003C_003E2__current = root;
						_003C_003E1__state = 1;
						return true;
					}
					goto IL_007b;
				case 1:
					_003C_003E1__state = -1;
					goto IL_007b;
				case 2:
					{
						_003C_003E1__state = -4;
						goto IL_00ef;
					}
					IL_0109:
					if (_003C_003E7__wrap1.MoveNext())
					{
						FrameworkElement current = _003C_003E7__wrap1.Current;
						_003C_003E7__wrap2 = Shrinkers(current).GetEnumerator();
						_003C_003E1__state = -4;
						goto IL_00ef;
					}
					_003C_003Em__Finally1();
					_003C_003E7__wrap1 = null;
					return false;
					IL_00ef:
					if (_003C_003E7__wrap2.MoveNext())
					{
						FrameworkElement current2 = _003C_003E7__wrap2.Current;
						_003C_003E2__current = current2;
						_003C_003E1__state = 2;
						return true;
					}
					_003C_003Em__Finally2();
					_003C_003E7__wrap2 = null;
					goto IL_0109;
					IL_007b:
					_003C_003E7__wrap1 = LogicalTreeHelper.GetChildren(root).OfType<FrameworkElement>().GetEnumerator();
					_003C_003E1__state = -3;
					goto IL_0109;
				}
			}
			catch
			{
				//try-fault
				((IDisposable)this).Dispose();
				throw;
			}
		}

		bool IEnumerator.MoveNext()
		{
			//ILSpy generated this explicit interface implementation from .override directive in MoveNext
			return this.MoveNext();
		}

		private void _003C_003Em__Finally1()
		{
			_003C_003E1__state = -1;
			if (_003C_003E7__wrap1 != null)
			{
				_003C_003E7__wrap1.Dispose();
			}
		}

		private void _003C_003Em__Finally2()
		{
			_003C_003E1__state = -3;
			if (_003C_003E7__wrap2 != null)
			{
				_003C_003E7__wrap2.Dispose();
			}
		}

		[DebuggerHidden]
		void IEnumerator.Reset()
		{
			throw new NotSupportedException();
		}

		[DebuggerHidden]
		IEnumerator<FrameworkElement> IEnumerable<FrameworkElement>.GetEnumerator()
		{
			_003CShrinkers_003Ed__106 _003CShrinkers_003Ed__;
			if (_003C_003E1__state == -2 && _003C_003El__initialThreadId == Environment.CurrentManagedThreadId)
			{
				_003C_003E1__state = 0;
				_003CShrinkers_003Ed__ = this;
			}
			else
			{
				_003CShrinkers_003Ed__ = new _003CShrinkers_003Ed__106(0);
			}
			_003CShrinkers_003Ed__.root = _003C_003E3__root;
			return _003CShrinkers_003Ed__;
		}

		[DebuggerHidden]
		IEnumerator IEnumerable.GetEnumerator()
		{
			return ((IEnumerable<FrameworkElement>)this).GetEnumerator();
		}
	}

	private static Window? _agentReplyWindow;

	private static Window? _appPicker;

	private static IReadOnlyList<InstalledApp>? _installedApps;

	private static readonly Dictionary<string, ImageSource?> AppIcons = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);

	private static Window? _asking;

	private static Window? _calcWindow;

	private const int CalcHistory = 5;

	private static bool _calcOpen;

	// Chat drawer colours that stay apart from each other and from the #2A2A2A card: black, graphite,
	// navy, plum, forest and white. Any other colour is still one click away under Other….
	private static readonly IReadOnlyList<string> ChatBackgrounds = new global::_003C_003Ez__ReadOnlyArray<string>(new string[6] { "#0B0B0C", "#48484A", "#1F3A6E", "#4A2470", "#1E5A3C", "#FFFFFF" });

	private static readonly IReadOnlyList<string> ChatTextColors = new global::_003C_003Ez__ReadOnlyArray<string>(new string[5] { "#F5F5F7", "#C7C7CC", "#FFE66D", "#7CF5C4", "#111111" });

	private static readonly System.Windows.Media.Brush SwatchRim = Freeze(239, 237, 232, 102);

	private static readonly Dictionary<string, Window> DesktopWindows = new Dictionary<string, Window>(StringComparer.Ordinal);

	private static readonly Dictionary<string, TilePicture> DesktopShown = new Dictionary<string, TilePicture>(StringComparer.Ordinal);

	private static readonly ConcurrentDictionary<string, TilePicture> Waiting = new ConcurrentDictionary<string, TilePicture>(StringComparer.Ordinal);

	private static int _drainQueued;

	private const int SM_SWAPBUTTON = 23;

	private const int VK_RBUTTON = 2;

	private static readonly nint HwndBottom = 1;

	private static readonly ConcurrentDictionary<string, (int X, int Y)> DesktopOrigins = new ConcurrentDictionary<string, (int, int)>(StringComparer.Ordinal);

	private static readonly ConcurrentDictionary<string, nint> DesktopHandles = new ConcurrentDictionary<string, nint>(StringComparer.Ordinal);

	private static readonly (double X, double Y)[] LookedAt = new(double, double)[9]
	{
		(0.5, 0.5),
		(0.14, 0.2),
		(0.86, 0.2),
		(0.14, 0.8),
		(0.86, 0.8),
		(0.5, 0.2),
		(0.5, 0.8),
		(0.14, 0.5),
		(0.86, 0.5)
	};

	private const int MaxWindowsUnder = 64;

	private static Window? _dragged;

	private static Window? _noteWindow;

	private static readonly TimeSpan NoteSaveDelay = TimeSpan.FromMilliseconds(600L);

	private static Window? _reminderWindow;

	private const double ReminderWidth = 440.0;

	private static readonly Dictionary<string, ImageSource?> ExeIcons = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);

	private static IReadOnlyList<RunningApp>? _runningApps;

	private static readonly HashSet<string> ShellHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "applicationframehost", "textinputhost", "shellexperiencehost", "startmenuexperiencehost", "searchhost", "searchapp", "lockapp", "shellhost" };

	private static readonly TimeSpan ConfirmFor = TimeSpan.FromSeconds(2L);

	// The narrowest the text column of a row gets before its control moves under the text: low
	// enough that a switch or a two-option segmented control stays beside its text in a 480 px sheet.
	private const double RowTextMinWidth = 140.0;

	private const string ShrinkWhenStacked = "shrink-when-stacked";

	private static System.Windows.Media.Brush Panel = Freeze(28, 28, 30);

	private static System.Windows.Media.Brush GlassTint = Freeze(20, 20, 24, 153);

	private const string NetworkBytes = "NetworkBytes";

	private const string NetworkBits = "NetworkBits";

	private const string TempCelsius = "TempCelsius";

	private const string TempFahrenheit = "TempFahrenheit";

	private static bool _glassTheme;

	private static readonly System.Windows.Media.Brush Card = Freeze(255, 255, 255, 20);

	private static readonly System.Windows.Media.Brush CardEdge = Freeze(255, 255, 255, 31);

	// The palette comes from Look (SettingsWindow.Design.cs); these names stay for the code that uses them.
	private static readonly System.Windows.Media.Brush GroupFill = Look.CardFill;

	private static readonly System.Windows.Media.Brush GroupEdge = Look.CardBorder;

	private static readonly System.Windows.Media.Brush ContentBg = Look.ContentBackground;

	private static readonly System.Windows.Media.Brush ControlFill = Look.ControlFill;

	private static readonly System.Windows.Media.Brush SegmentOn = Look.SegmentThumb;

	private static Grid? _musicBackgroundRow;

	private static readonly System.Windows.Media.Brush Line = Look.Separator;

	private static readonly System.Windows.Media.Brush Well = Freeze(255, 255, 255, 10);

	private static readonly System.Windows.Media.Brush Edge = Freeze(255, 255, 255, 31);

	private static readonly System.Windows.Media.Brush Text = Look.TextPrimary;

	private static System.Windows.Media.Brush Muted = Look.TextSecondary;

	private static System.Windows.Media.Brush Accent = Look.Accent;

	private static System.Windows.Media.Brush OnAccent = System.Windows.Media.Brushes.White;

	private static System.Windows.Media.Brush AccentHover = Look.AccentHover;

	private static System.Windows.Media.Brush OnAccentHover = System.Windows.Media.Brushes.White;

	private static System.Windows.Media.Brush AccentText = Freeze(10, 132, byte.MaxValue);

	private static ImageSource? _appIcon;

	private const uint TintAbgr = 2820151320u;

	private static Settings? _shared;

	private static readonly object Gate = new object();

	private static (Settings, SettingsContext, Action<Func<Settings, Settings>>)? _lastShow;

	private static Dispatcher? _dispatcher;

	private static Window? _window;

	private static ContentControl? _host;

	private static (double Scale, bool RightToLeft, System.Windows.Media.Color Surface, bool Glass) _shellKey;

	private static bool _discarding;

	private static (string Page, double Offset)? _keep;

	private static bool _rebuilding;

	private static Window? _replaced;

	private static string? _page;

	private static ScrollViewer? _scroll;

	private static int _sentEdits;

	private static int _appliedEdits;

	private static bool _flowing;

	private static int _flow;

	private static readonly TimeSpan FlowSafety = TimeSpan.FromSeconds(2L);

	private static readonly TimeSpan ReleaseAfter = TimeSpan.FromSeconds(60L);

	private static DispatcherTimer? _releaseTimer;

	private static Task _startupChange = Task.CompletedTask;

	private static readonly HttpClient LocalHttp = new HttpClient
	{
		Timeout = TimeSpan.FromSeconds(3L)
	};

	private static readonly System.Windows.Media.Color PaperColor = System.Windows.Media.Color.FromRgb(239, 237, 232);

	private static readonly System.Windows.Media.Color InkColor = System.Windows.Media.Color.FromRgb(12, 12, 14);

	private static readonly System.Windows.Media.Brush Paper = Freeze(239, 237, 232);

	private static readonly System.Windows.Media.Brush Ink = Freeze(12, 12, 14);

	private static readonly System.Windows.Media.Brush Faint = Look.TextTertiary;

	private static System.Windows.Media.Brush AccentPixel = Freeze(10, 132, byte.MaxValue);

	// One text face for the window (Look.Font) and its display cut for titles of 20 px and up.
	private static readonly System.Windows.Media.FontFamily Font = Look.Font;

	private static readonly System.Windows.Media.FontFamily DisplayFont = Look.DisplayFont;

	private static readonly System.Windows.Media.FontFamily Mono = Brand("Geist Mono", "Consolas");

	private static readonly Dictionary<(LucideIcon, int), ImageSource> IconMasks = new Dictionary<(LucideIcon, int), ImageSource>();

	private static readonly (string Key, string Label)[] MediaSourceModes = new(string, string)[3]
	{
		("all", "Every app"),
		("only", "Only these apps"),
		("except", "All but these apps")
	};

	private static readonly List<WeakReference<ToggleSwitch>> CaptureSwitches = new List<WeakReference<ToggleSwitch>>();

	private static readonly (string Key, string Label)[] RuleBehaviours = new(string, string)[4]
	{
		("Normal", BehaviourLabel(AppBehaviour.Normal)),
		("Slim", BehaviourLabel(AppBehaviour.Slim)),
		("Game", BehaviourLabel(AppBehaviour.Game)),
		("Hide", BehaviourLabel(AppBehaviour.Hide))
	};

	private static int _acknowledged;

	private static readonly List<(int Number, Action Done)> WhenSavedQueue = new List<(int, Action)>();

	private static readonly List<Action> LeaveCommits = new List<Action>();

	private const int MaxResults = 40;

	private static readonly List<(string Page, string Title, string Description, FrameworkElement Row)> SearchIndex = new List<(string, string, string, FrameworkElement)>();

	private static string? _indexPage;

	private static Action? _snippetsRebuild;

	private static readonly string[] TickerSuggestions = new string[12]
	{
		"AAPL", "MSFT", "NVDA", "TSLA", "GOOGL", "AMZN", "BTC", "ETH", "SOL", "EURUSD",
		"GBPUSD", "^GSPC"
	};

	private static Action? _widgetPickerRebuild;

	private const int QrQuietModules = 4;

	private const double QrTargetSize = 196.0;

	private static Window? _shareWindow;

	private static Window? _todoWindow;

	private const double TodoListMaxHeight = 320.0;

	private const string GlyphFont = "Segoe Fluent Icons, Segoe MDL2 Assets";

	private static Window? _tour;

	private const int PulseBreaths = 3;

	private const int PulseFrameRate = 20;

	private static Window? _welcome;

	private static bool _welcomeRebuilding;

	private static BitmapImage? _logo;

	private const double ShadowMargin = 10.0;

	private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

	private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;

	private const int DWMWA_BORDER_COLOR = 34;

	private const int DWMWCP_ROUND = 2;

	private static double _textScale = 1.0;

	private static bool _clearTypeHooked;

	public static bool CalculatorOpen => Volatile.Read(in _calcOpen);

	public static bool DesktopWidgetsInFront { get; set; }

	public static string DayClockColour { get; set; } = "white";

	internal static System.Windows.Media.Brush PreviewEdge => CardEdge;

	private static System.Windows.Media.Color SurfaceColor
	{
		get
		{
			if (!(Panel is SolidColorBrush solidColorBrush))
			{
				return Colors.Black;
			}
			return solidColorBrush.Color;
		}
	}

	public static (string Page, string Section)? StartAt { get; set; }

	private static bool NativeFrame
	{
		get
		{
			if (!GlassChrome.IsWindows11)
			{
				return Environment.GetEnvironmentVariable("MOKU_NATIVE_FRAME") == "1";
			}
			return true;
		}
	}

	private static bool UsesSystemFrame => NativeFrame;

	public static event Action? Released;

	private static void AddAccessibilityPage(StackPanel content, Settings state, Action<Func<Settings, Settings>> update, Action rebuild)
	{
		List<(string, string)> options = new List<(string, string)>
		{
			("auto", Loc.T("Same as Windows")),
			("on", Loc.T("On")),
			("off", Loc.T("Off"))
		};
		content.Children.Add(Section("Reading"));
		List<(string Key, string Label)> list = new List<(string, string)>
		{
			("0", Loc.T("Same as Windows")),
			("1", Loc.T("Default")),
			("1.15", Loc.T("Large")),
			("1.3", Loc.T("Larger")),
			("1.5", Loc.T("Largest")),
			(1.75.ToString(CultureInfo.InvariantCulture), Loc.T("Extra large")),
			// 200 %, the size WCAG 1.4.4 asks text to reach.
			("2", Loc.T("Double size"))
		};
		string current = ((state.WindowTextSize <= 0.0) ? "0" : (from o in list.Skip(1)
			select o.Key into k
			orderby Math.Abs(double.Parse(k, CultureInfo.InvariantCulture) - state.WindowTextSize)
			select k).First());
		content.Children.Add(Group(SelectRow("Text size", "", list, current, delegate(string key)
		{
			update((Settings s) => s with
			{
				WindowTextSize = double.Parse(key, CultureInfo.InvariantCulture)
			});
			rebuild();
		}), SelectRow("Higher contrast text", "", options, Key(state.HigherContrast), delegate(string key)
		{
			update((Settings s) => s with
			{
				HigherContrast = Choice(key)
			});
			rebuild();
		})));
		content.Children.Add(Section("Motion and timing"));
		content.Children.Add(Group(SelectRow("Reduce motion", "", options, Key(state.ReduceMotion), delegate(string key)
		{
			update((Settings s) => s with
			{
				ReduceMotion = Choice(key)
			});
		}), Row("Keep notices longer", "", state.LongerNotices, delegate(bool on)
		{
			update((Settings s) => s with
			{
				LongerNotices = on
			});
			return on;
		})));
		// One footnote under the card, two lines.
		TextBlock textBlock = CardNote("To make the island and its text bigger, use Size under Appearance.");
		textBlock.Inlines.Add(new LineBreak());
		textBlock.Inlines.Add(new Run(Loc.T("Everything the island does also has a keyboard shortcut. See and change them under Keys.")));
		content.Children.Add(textBlock);
		static bool? Choice(string key)
		{
			if (key == "on")
			{
				return true;
			}
			if (key == "off")
			{
				return false;
			}
			return null;
		}
		static string Key(bool? choice)
		{
			if (!choice.HasValue)
			{
				return "auto";
			}
			if (choice == true)
			{
				return "on";
			}
			return "off";
		}
	}

	public static void ShowAgentReply(Settings settings, string agent, string context, Action<string> onSend)
	{
		Ui().BeginInvoke((Action)delegate
		{
			UseIslandTheme(settings);
			_agentReplyWindow?.Close();
			_agentReplyWindow = BuildAgentReply(agent, context, onSend);
			BringToFront(_agentReplyWindow);
		});
	}

	private static Window BuildAgentReply(string agent, string context, Action<string> onSend)
	{
		TextBox text = DarkTextBox("", 396.0);
		text.FontSize = 14.0;
		text.Padding = new Thickness(10.0, 8.0, 10.0, 8.0);
		text.TextWrapping = TextWrapping.Wrap;
		text.MinHeight = 64.0;
		text.MaxHeight = 160.0;
		text.VerticalContentAlignment = VerticalAlignment.Top;
		text.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		Window window = new Window
		{
			Title = Loc.T("Reply to {0}", agent),
			Width = 436.0,
			SizeToContent = SizeToContent.Height,
			ShowInTaskbar = false,
			WindowStartupLocation = WindowStartupLocation.CenterScreen,
			Topmost = true,
			Icon = AppIcon()
		};
		WrapPanel wrapPanel = new WrapPanel
		{
			Margin = new Thickness(0.0, 10.0, 0.0, 0.0)
		};
		string[] array = new string[3]
		{
			Loc.T("Continue"),
			Loc.T("Yes, go ahead"),
			Loc.T("No, stop there")
		};
		foreach (string quick in array)
		{
			Button button = SmallButton(quick, delegate
			{
				Send(quick);
			});
			button.Margin = new Thickness(0.0, 0.0, Look.ButtonGap, Look.ButtonGap);
			wrapPanel.Children.Add(button);
		}
		Button button2 = SmallButton("Send", delegate
		{
			Send(text.Text);
		});
		button2.Background = Accent;
		button2.Foreground = OnAccent;
		button2.FontWeight = FontWeights.SemiBold;
		button2.Template = PrimaryButtonTemplate();
		button2.Padding = new Thickness(16.0, 6.0, 16.0, 6.0);
		Button button3 = SmallButton("Cancel", delegate
		{
			window.Close();
		});
		// Cancel left of the default button (Send), as macOS lays out a sheet's buttons.
		button3.Margin = new Thickness(0.0, 0.0, Look.ButtonGap, 0.0);
		text.PreviewKeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Return && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
			{
				e.Handled = true;
				Send(text.Text);
			}
		};
		text.AcceptsReturn = true;
		window.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				window.Close();
			}
		};
		window.Closed += delegate
		{
			if (_agentReplyWindow == window)
			{
				_agentReplyWindow = null;
			}
		};
		StackPanel stackPanel = new StackPanel();
		stackPanel.Background = System.Windows.Media.Brushes.Transparent;
		stackPanel.Children.Add(new TextBlock
		{
			Text = Loc.T("Reply to {0}", agent),
			Foreground = Text,
			FontFamily = Font,
			FontSize = 16.0,
			FontWeight = FontWeights.SemiBold,
			Padding = new Thickness(2.0, 0.0, 0.0, 0.0)
		});
		stackPanel.Children.Add(new TextBlock
		{
			Text = ((context.Length > 0) ? context : Loc.T("It is typed into its terminal, as if at its keyboard.")),
			Foreground = Muted,
			FontFamily = Font,
			FontSize = 11.5,
			Margin = new Thickness(0.0, 2.0, 0.0, 12.0),
			TextWrapping = TextWrapping.Wrap,
			MaxHeight = 48.0,
			TextTrimming = TextTrimming.CharacterEllipsis
		});
		StackPanel stackPanel2 = stackPanel;
		stackPanel2.MouseLeftButtonDown += delegate
		{
			try
			{
				window.DragMove();
			}
			catch (InvalidOperationException)
			{
			}
		};
		StackPanel stackPanel3 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Right,
			Margin = new Thickness(0.0, 10.0, 0.0, 0.0)
		};
		stackPanel3.Children.Add(button3);
		stackPanel3.Children.Add(button2);
		Frame(window, new StackPanel
		{
			Margin = new Thickness(20.0),
			Children = 
			{
				(UIElement)stackPanel2,
				(UIElement)text,
				(UIElement)wrapPanel,
				(UIElement)stackPanel3
			}
		}, 18.0, resizable: false);
		window.SourceInitialized += delegate
		{
			ApplyIcon(window);
		};
		window.Loaded += delegate
		{
			text.Focus();
		};
		return window;
		void Send(string reply)
		{
			if (reply.Trim().Length == 0)
			{
				text.Focus();
			}
			else
			{
				onSend(reply);
				window.Close();
			}
		}
	}

	public static void PickApp(Settings settings, string title, Action<string> chosen)
	{
		Ui().BeginInvoke((Action)delegate
		{
			UseIslandTheme(settings);
			_appPicker?.Close();
			_appPicker = BuildAppPicker(title, chosen);
			BringToFront(_appPicker);
		});
	}

	private static Window BuildAppPicker(string title, Action<string> chosen)
	{
		Window window = new Window
		{
			Title = Loc.T("Choose an app"),
			Width = 396.0,
			Height = 536.0,
			ShowInTaskbar = false,
			WindowStartupLocation = WindowStartupLocation.CenterScreen,
			Topmost = true,
			Icon = AppIcon()
		};
		TextBox search = DarkTextBox("", 356.0);
		search.FontSize = 14.0;
		search.Padding = new Thickness(10.0, 8.0, 10.0, 8.0);
		TextBlock hint = Label(Loc.T("Loading your apps…"), Muted, 11.5, null);
		hint.Margin = new Thickness(2.0, 8.0, 0.0, 6.0);
		ListBox list = new ListBox
		{
			Background = System.Windows.Media.Brushes.Transparent,
			BorderThickness = new Thickness(0.0),
			Foreground = Text,
			FontFamily = Font,
			FontSize = 13.0,
			Height = 340.0
		};
		ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
		VirtualizingPanel.SetIsVirtualizing(list, value: true);
		List<InstalledApp> all = new List<InstalledApp>();
		search.TextChanged += delegate
		{
			Fill();
		};
		search.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Return && list.Items.Count > 0)
			{
				Choose((string)((ListBoxItem)list.Items[0]).Tag);
			}
			else if (e.Key == Key.Down && list.Items.Count > 0)
			{
				list.SelectedIndex = 0;
				((ListBoxItem)list.Items[0]).Focus();
			}
		};
		Button element = SmallButton("Choose a file instead…", delegate
		{
			OpenFileDialog openFileDialog = new OpenFileDialog
			{
				Title = Loc.T("Choose an app, folder shortcut or file for this slot"),
				Filter = Loc.T("Apps and shortcuts") + "|*.exe;*.lnk;*.url|" + Loc.T("Everything") + "|*.*",
				CheckFileExists = true
			};
			if (openFileDialog.ShowDialog(window) == true)
			{
				Choose(openFileDialog.FileName);
			}
		});
		Button button = SmallButton("Cancel", delegate
		{
			window.Close();
		});
		button.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Right,
			Margin = new Thickness(0.0, 14.0, 0.0, 0.0)
		};
		stackPanel.Children.Add(element);
		stackPanel.Children.Add(button);
		StackPanel stackPanel2 = new StackPanel
		{
			Background = System.Windows.Media.Brushes.Transparent,
			Children = 
			{
				(UIElement)new TextBlock
				{
					Text = Loc.T(title),
					Foreground = Text,
					FontFamily = Font,
					FontSize = 16.0,
					FontWeight = FontWeights.SemiBold,
					Padding = new Thickness(2.0, 0.0, 0.0, 0.0)
				},
				(UIElement)new TextBlock
				{
					Text = Loc.T("Every app in your Start menu, Store apps too."),
					Foreground = Muted,
					FontFamily = Font,
					FontSize = 11.5,
					Margin = new Thickness(0.0, 2.0, 0.0, 12.0)
				}
			}
		};
		stackPanel2.MouseLeftButtonDown += delegate
		{
			try
			{
				window.DragMove();
			}
			catch (InvalidOperationException)
			{
			}
		};
		Frame(window, new StackPanel
		{
			Margin = new Thickness(20.0),
			Children = 
			{
				(UIElement)stackPanel2,
				(UIElement)search,
				(UIElement)hint,
				(UIElement)list,
				(UIElement)stackPanel
			}
		}, 18.0, resizable: false);
		window.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				window.Close();
			}
		};
		window.Closed += delegate
		{
			if (_appPicker == window)
			{
				_appPicker = null;
			}
		};
		window.SourceInitialized += delegate
		{
			ApplyIcon(window);
		};
		window.Loaded += delegate
		{
			search.Focus();
			IReadOnlyList<InstalledApp> installedApps = _installedApps;
			if (installedApps != null && installedApps.Count > 0)
			{
				all = installedApps.ToList();
				Fill();
			}
			OffThreadSta(window.Dispatcher, InstalledApps.List, delegate(IReadOnlyList<InstalledApp> fresh)
			{
				if (fresh.Count > 0)
				{
					_installedApps = fresh;
				}
				all = (_installedApps ?? Array.Empty<InstalledApp>()).ToList();
				Fill();
			}, "Installed apps", Fill);
		};
		return window;
		void Choose(string path)
		{
			window.Close();
			chosen(path);
		}
		void Fill()
		{
			string filter = search.Text.Trim();
			list.Items.Clear();
			foreach (InstalledApp item in all.Where((InstalledApp a) => filter.Length == 0 || a.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase)))
			{
				list.Items.Add(Row(item));
			}
			hint.Text = ((list.Items.Count == 0) ? Loc.T("No app by that name. Choose a file instead.") : Loc.T("Click an app to put it in the slot."));
		}
		ListBoxItem Row(InstalledApp app)
		{
			System.Windows.Controls.Image image = new System.Windows.Controls.Image
			{
				Width = 24.0,
				Height = 24.0,
				Margin = new Thickness(0.0, 0.0, 10.0, 0.0)
			};
			if (AppIcons.TryGetValue(app.ShellPath, out ImageSource value))
			{
				image.Source = value;
			}
			else
			{
				window.Dispatcher.BeginInvoke(DispatcherPriority.Background, (Func<ImageSource>)(() => image.Source = LoadIcon(app.ShellPath)));
			}
			StackPanel stackPanel3 = new StackPanel
			{
				Orientation = Orientation.Horizontal
			};
			stackPanel3.Children.Add(image);
			stackPanel3.Children.Add(new TextBlock
			{
				Text = app.Name,
				VerticalAlignment = VerticalAlignment.Center,
				Foreground = Text
			});
			ListBoxItem listBoxItem = new ListBoxItem();
			listBoxItem.Content = stackPanel3;
			listBoxItem.Padding = new Thickness(8.0, 6.0, 8.0, 6.0);
			listBoxItem.Cursor = Cursors.Hand;
			listBoxItem.Tag = app.ShellPath;
			listBoxItem.MouseLeftButtonUp += delegate
			{
				Choose(app.ShellPath);
			};
			listBoxItem.KeyDown += delegate(object _, KeyEventArgs e)
			{
				if (e.Key == Key.Return)
				{
					Choose(app.ShellPath);
				}
			};
			return listBoxItem;
		}
	}

	private static ImageSource? LoadIcon(string shellPath)
	{
		if (AppIcons.TryGetValue(shellPath, out ImageSource value))
		{
			return value;
		}
		ImageSource imageSource = null;
		nint num = InstalledApps.IconHandle(shellPath);
		if (num != 0)
		{
			try
			{
				imageSource = Imaging.CreateBitmapSourceFromHIcon(num, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
				imageSource.Freeze();
			}
			catch (Exception)
			{
				imageSource = null;
			}
			finally
			{
				DestroyIcon(num);
			}
		}
		AppIcons[shellPath] = imageSource;
		return imageSource;
	}

	[DllImport("user32.dll")]
	private static extern bool DestroyIcon(nint handle);

	private static bool Ask(string title, string text, string yes, string no)
	{
		Window asking = _asking;
		if (asking != null)
		{
			asking.Activate();
			return false;
		}
		bool answer = false;
		Window window = new Window
		{
			Title = Loc.T(title),
			Width = 340.0,
			SizeToContent = SizeToContent.Height,
			ShowInTaskbar = false,
			WindowStartupLocation = WindowStartupLocation.CenterScreen,
			FlowDirection = (Loc.Current.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight),
			FontFamily = Font,
			Icon = AppIcon()
		};
		Window window2 = _window;
		if (window2 != null && window2.IsVisible)
		{
			window.Owner = _window;
			window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
		}
		StackPanel stackPanel = new StackPanel
		{
			Background = System.Windows.Media.Brushes.Transparent,
			Children = 
			{
				(UIElement)new TextBlock
				{
					Text = Loc.T(title),
					Foreground = Text,
					FontFamily = Font,
					FontSize = 16.0,
					FontWeight = FontWeights.SemiBold,
					Padding = new Thickness(2.0, 0.0, 0.0, 0.0)
				},
				(UIElement)new TextBlock
				{
					Text = Loc.T(text),
					Foreground = Muted,
					FontFamily = Font,
					FontSize = 12.5,
					Margin = new Thickness(0.0, 8.0, 0.0, 0.0),
					TextWrapping = TextWrapping.Wrap
				}
			}
		};
		stackPanel.MouseLeftButtonDown += delegate
		{
			try
			{
				window.DragMove();
			}
			catch (InvalidOperationException)
			{
			}
		};
		Button button = SmallButton(yes, delegate
		{
			answer = true;
			window.Close();
		});
		button.Background = Accent;
		button.Foreground = OnAccent;
		button.FontWeight = FontWeights.SemiBold;
		button.Template = PrimaryButtonTemplate();
		button.Padding = new Thickness(16.0, 6.0, 16.0, 6.0);
		Button cancel = SmallButton((no.Length > 0) ? no : yes, delegate
		{
			window.Close();
		});
		cancel.Margin = new Thickness(0.0, 0.0, Look.ButtonGap, 0.0);
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Right,
			Margin = new Thickness(0.0, 18.0, 0.0, 0.0)
		};
		// As in a macOS alert: the default button at the right, Cancel to its left; Return answers yes
		// (unless Cancel has the focus, which it starts with), Esc answers no (the window's KeyDown).
		button.IsDefault = true;
		if (no.Length > 0)
		{
			stackPanel2.Children.Add(cancel);
			stackPanel2.Children.Add(button);
		}
		else
		{
			stackPanel2.Children.Add(button);
			cancel = button;
		}
		window.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				window.Close();
			}
		};
		Frame(window, new StackPanel
		{
			Margin = new Thickness(20.0),
			Children = 
			{
				(UIElement)stackPanel,
				(UIElement)stackPanel2
			}
		}, 18.0, resizable: false);
		window.SourceInitialized += delegate
		{
			ApplyIcon(window);
		};
		window.Loaded += delegate
		{
			cancel.Focus();
		};
		_asking = window;
		try
		{
			window.ShowDialog();
		}
		finally
		{
			_asking = null;
		}
		return answer;
	}

	public static void Tell(Settings settings, string title, string text)
	{
		Ui().BeginInvoke((Action)delegate
		{
			Window asking = _asking;
			if (asking != null)
			{
				asking.Closed += delegate
				{
					Tell(settings, title, text);
				};
			}
			else
			{
				UseIslandTheme(settings);
				Ask(title, text, "OK", "");
			}
		});
	}

	public static void ShowCalculator(Settings settings, string lastLine, Func<string, string, double?> rate, Action<string, string> kept)
	{
		Ui().BeginInvoke((Action)delegate
		{
			UseIslandTheme(settings);
			Window calcWindow = _calcWindow;
			if (calcWindow != null && calcWindow.IsVisible)
			{
				BringToFront(_calcWindow);
			}
			else
			{
				_calcWindow = BuildCalculator(lastLine, rate, kept);
				Volatile.Write(ref _calcOpen, value: true);
				BringToFront(_calcWindow);
			}
		});
	}

	private static Window BuildCalculator(string lastLine, Func<string, string, double?> rate, Action<string, string> kept)
	{
		TextBox line = DarkTextBox(lastLine, 0.0);
		line.Width = double.NaN;
		line.HorizontalAlignment = HorizontalAlignment.Stretch;
		line.FontSize = 17.0;
		line.Padding = new Thickness(12.0, 10.0, 12.0, 10.0);
		TextBlock answer = new TextBlock
		{
			Foreground = Text,
			FontFamily = Font,
			FontSize = 26.0,
			FontWeight = FontWeights.SemiBold,
			Margin = new Thickness(2.0, 12.0, 0.0, 0.0),
			TextTrimming = TextTrimming.CharacterEllipsis
		};
		TextBlock why = new TextBlock
		{
			Foreground = Muted,
			FontFamily = Font,
			FontSize = 11.5,
			Margin = new Thickness(2.0, 2.0, 0.0, 0.0),
			Text = Loc.T("Try 18% of 2400, 5 km in mi, 100 usd to inr, 72 f in c.")
		};
		StackPanel history = new StackPanel
		{
			Margin = new Thickness(0.0, 12.0, 0.0, 0.0)
		};
		Window window = new Window
		{
			Title = Loc.T("Calculator"),
			Width = 420.0,
			SizeToContent = SizeToContent.Height,
			ShowInTaskbar = false,
			WindowStartupLocation = WindowStartupLocation.CenterScreen,
			Topmost = true,
			Icon = AppIcon()
		};
		line.TextChanged += delegate
		{
			Show();
		};
		line.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Return)
			{
				Keep();
			}
		};
		window.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				window.Close();
			}
		};
		window.Closed += delegate
		{
			_calcWindow = null;
			Volatile.Write(ref _calcOpen, value: false);
		};
		TextBlock textBlock = new TextBlock
		{
			Text = Loc.T("Calculator"),
			Foreground = Text,
			FontFamily = Font,
			FontSize = 17.0,
			FontWeight = FontWeights.SemiBold,
			Margin = new Thickness(1.0, 0.0, 0.0, 14.0)
		};
		textBlock.MouseLeftButtonDown += delegate
		{
			try
			{
				window.DragMove();
			}
			catch (InvalidOperationException)
			{
			}
		};
		StackPanel content = new StackPanel
		{
			Margin = new Thickness(24.0, 22.0, 24.0, 20.0),
			Children = 
			{
				(UIElement)textBlock,
				(UIElement)line,
				(UIElement)answer,
				(UIElement)why,
				(UIElement)history
			}
		};
		Frame(window, content, 20.0, resizable: false, clearGlass: true);
		window.SourceInitialized += delegate
		{
			ApplyIcon(window);
		};
		window.Loaded += delegate
		{
			line.Focus();
			line.SelectAll();
			Show();
		};
		return window;
		void Keep()
		{
			CalcResult calcResult2 = Work();
			if (calcResult2.Ok)
			{
				string text2 = line.Text.Trim();
				kept(text2, calcResult2.Text);
				try
				{
					Clipboard.SetText(calcResult2.Text.Split(' ')[0].Replace(",", ""));
				}
				catch (ExternalException)
				{
				}
				TextBlock textBlock2 = new TextBlock
				{
					Text = text2 + " = " + calcResult2.Text,
					Foreground = Muted,
					FontFamily = Font,
					FontSize = 13.0,
					Margin = new Thickness(2.0, 3.0, 0.0, 3.0),
					Cursor = Cursors.Hand,
					TextTrimming = TextTrimming.CharacterEllipsis,
					ToolTip = Loc.T("Copy")
				};
				string copied = calcResult2.Text.Split(' ')[0].Replace(",", "");
				textBlock2.MouseLeftButtonUp += delegate
				{
					try
					{
						Clipboard.SetText(copied);
					}
					catch (ExternalException)
					{
					}
				};
				history.Children.Insert(0, textBlock2);
				while (history.Children.Count > 5)
				{
					history.Children.RemoveAt(history.Children.Count - 1);
				}
				why.Text = Loc.T("Kept and copied.");
				line.SelectAll();
			}
		}
		void Show()
		{
			CalcResult calcResult = Work();
			answer.Text = (calcResult.Ok ? ("= " + calcResult.Text) : "");
			why.Text = ((line.Text.Trim().Length == 0) ? Loc.T("Try 18% of 2400, 5 km in mi, 100 usd to inr, 72 f in c.") : (calcResult.Ok ? Loc.T("Enter keeps it and copies it.") : Loc.T(calcResult.Text)));
		}
		static string Spoken(string text)
		{
			return Regex.Replace(text, "%\\s*of\\b", "% *", RegexOptions.IgnoreCase);
		}
		CalcResult Work()
		{
			return Calculator.Evaluate(Spoken(line.Text), rate);
		}
	}

	private static void AddChatSection(StackPanel content, Settings state, Action<Func<Settings, Settings>> update)
	{
		content.Children.Add(Section("Stream chat"));
		TextBlock textBlock = CardNote("TikTok LIVE chat is not available: TikTok only lets its own apps and paid services read it.");
		content.Children.Add(Group(Row("Chat drawer", "", state.ChatOverlay, delegate(bool on)
		{
			update((Settings s) => s with
			{
				ChatOverlay = on
			});
			return on;
		}), TextRow("Twitch channel", "", state.ChatTwitch, delegate(string text)
		{
			update((Settings s) => s with
			{
				ChatTwitch = text
			});
		}, placeholder: "twitch.tv/…"), TextRow("YouTube channel", "", state.ChatYouTube, delegate(string text)
		{
			update((Settings s) => s with
			{
				ChatYouTube = text
			});
		}, placeholder: "@handle"), Row("Show new messages on the island", "", state.ChatPopups, delegate(bool on)
		{
			update((Settings s) => s with
			{
				ChatPopups = on
			});
			return on;
		}), ColorRow("Background", "", ChatBackgrounds, state.ChatBackground, delegate(string hex)
		{
			update((Settings s) => s with
			{
				ChatBackground = hex
			});
		}), SliderRow("Background opacity", "", state.ChatOpacity, 0, 100, delegate(int n)
		{
			update((Settings s) => s with
			{
				ChatOpacity = n
			});
		}, "%"), ColorRow("Text colour", "Names keep the colour each person picked on Twitch.", ChatTextColors, state.ChatTextColor, delegate(string hex)
		{
			update((Settings s) => s with
			{
				ChatTextColor = hex
			});
		}), SliderRow("Text size", "", state.ChatTextSize, 10, 28, delegate(int n)
		{
			update((Settings s) => s with
			{
				ChatTextSize = n
			});
		}, Unit("pt"))));
		content.Children.Add(textBlock);
	}

	private static Grid ColorRow(string title, string description, IReadOnlyList<string> swatches, string current, Action<string> apply)
	{
		// macOS colour row: 16 px swatches 8 px apart (SwatchTemplate), and a last "Other…" swatch that
		// opens a popover with the colour wheel and a hex field (it commits on Enter or when it loses
		// focus).
		StackPanel wrapPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center,
			HorizontalAlignment = HorizontalAlignment.Right
		};
		List<(ToggleButton Swatch, string Hex)> rings = new List<(ToggleButton, string)>();
		TextBox box = DarkTextBox(current, 96.0);
		box.MaxLength = 7;
		box.HorizontalAlignment = HorizontalAlignment.Center;
		box.TextAlignment = TextAlignment.Center;
		box.Margin = new Thickness(0.0, 10.0, 0.0, 0.0);
		string last = current;
		ToggleButton other = null;
		Popup popover = null;
		foreach (string hex2 in swatches)
		{
			System.Windows.Media.Color color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex2);
			rings.Add((Swatch(new SolidColorBrush(color), SwatchSelection(color), hex2), hex2));
		}
		LinearGradientBrush rainbow = new LinearGradientBrush
		{
			StartPoint = new System.Windows.Point(0.0, 0.0),
			EndPoint = new System.Windows.Point(1.0, 1.0)
		};
		string[] spectrum = new string[6] { "#FF453A", "#FFD60A", "#30D158", "#64D2FF", "#0A84FF", "#BF5AF2" };
		for (int i = 0; i < spectrum.Length; i++)
		{
			rainbow.GradientStops.Add(new GradientStop((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(spectrum[i]), (double)i / (double)(spectrum.Length - 1)));
		}
		rainbow.Freeze();
		other = Swatch(rainbow, Look.TextPrimary, Loc.T("Other…"));
		popover = new Popup
		{
			PlacementTarget = other,
			Placement = PlacementMode.Bottom,
			VerticalOffset = 6.0,
			HorizontalOffset = -90.0,
			StaysOpen = false,
			AllowsTransparency = true,
			PopupAnimation = PopupAnimation.Fade
		};
		DispatcherTimer settle = new DispatcherTimer
		{
			Interval = TimeSpan.FromMilliseconds(150L)
		};
		string pending = current;
		settle.Tick += delegate
		{
			settle.Stop();
			Choose(pending, fromBox: false);
		};
		other.Click += delegate
		{
			if (box.Parent is Panel holder)
			{
				holder.Children.Remove(box);
			}
			box.Text = last;
			popover.Child = new Border
			{
				Background = Look.MenuFill,
				BorderBrush = Look.MenuBorder,
				BorderThickness = new Thickness(1.0),
				CornerRadius = new CornerRadius(10.0),
				Padding = new Thickness(14.0),
				Margin = new Thickness(8.0, 0.0, 8.0, 12.0),
				Effect = new DropShadowEffect
				{
					BlurRadius = 14.0,
					ShadowDepth = 3.0,
					Direction = 270.0,
					Opacity = 0.45,
					Color = Colors.Black
				},
				Child = new StackPanel
				{
					Children =
					{
						(UIElement)new ColourPicker(last, Text, Font, delegate(string hex)
						{
							pending = hex;
							box.Text = hex;
							settle.Stop();
							settle.Start();
						}, showHex: false),
						(UIElement)box
					}
				}
			};
			popover.IsOpen = true;
			Mark();
		};
		popover.Closed += delegate
		{
			if (settle.IsEnabled)
			{
				settle.Stop();
				Choose(pending, fromBox: false);
			}
			CommitBox();
			if (box.Parent is Panel holder2)
			{
				holder2.Children.Remove(box);
			}
			popover.Child = null;
			Mark();
		};
		box.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Return)
			{
				CommitBox();
				popover.IsOpen = false;
			}
		};
		box.LostKeyboardFocus += delegate
		{
			CommitBox();
		};
		OnLeave(CommitBox);
		Mark();
		return RowShell(title, description, wrapPanel);
		ToggleButton Swatch(System.Windows.Media.Brush fill, System.Windows.Media.Brush dot, string tip)
		{
			ToggleButton swatch = new ToggleButton
			{
				Width = SwatchBox,
				Height = SwatchBox,
				Cursor = Cursors.Hand,
				ToolTip = tip,
				Background = fill,
				Foreground = dot,
				FocusVisualStyle = FocusRingStyle(SwatchBox / 2.0),
				Template = SwatchTemplate()
			};
			AutomationProperties.SetName(swatch, tip);
			swatch.Click += delegate
			{
				if (swatch != other)
				{
					Choose(tip, fromBox: false);
				}
			};
			wrapPanel.Children.Add(swatch);
			return swatch;
		}
		void Mark()
		{
			bool known = false;
			foreach (var (swatch2, hex3) in rings)
			{
				bool flag = string.Equals(hex3, last, StringComparison.OrdinalIgnoreCase);
				swatch2.IsChecked = flag;
				known |= flag;
			}
			other.IsChecked = !known || popover.IsOpen;
			other.ToolTip = (known ? Loc.T("Other…") : last);
		}
		void Choose(string hex, bool fromBox)
		{
			hex = hex.ToUpperInvariant();
			bool num = !string.Equals(hex, last, StringComparison.OrdinalIgnoreCase);
			last = hex;
			if (!fromBox)
			{
				box.Text = hex;
			}
			if (num)
			{
				apply(hex);
			}
			Mark();
		}
		void CommitBox()
		{
			string text2 = box.Text.Trim();
			if (!text2.StartsWith('#'))
			{
				text2 = "#" + text2;
			}
			if (Regex.IsMatch(text2, "^#[0-9A-Fa-f]{6}$"))
			{
				Choose(text2, fromBox: true);
			}
			else
			{
				box.Text = last;
			}
		}
	}

	public static bool TryDesktopOrigin(string tile, out (int X, int Y) origin)
	{
		return DesktopOrigins.TryGetValue(tile, out origin);
	}

	private static void NoteDesktopOrigin(string tile, Window window)
	{
		nint handle = new WindowInteropHelper(window).Handle;
		if (handle != 0)
		{
			DesktopHandles[tile] = handle;
			if (Win32.GetWindowRect(handle, out var lpRect))
			{
				DesktopOrigins[tile] = (lpRect.Left, lpRect.Top);
			}
		}
	}

	public static bool DesktopWidgetCovered(string tile)
	{
		if (!DesktopHandles.TryGetValue(tile, out var value) || !Win32.GetWindowRect(value, out var lpRect))
		{
			return false;
		}
		Span<nint> span = stackalloc nint[LookedAt.Length];
		for (int i = 0; i < LookedAt.Length; i++)
		{
			(double X, double Y) tuple = LookedAt[i];
			double item = tuple.X;
			double item2 = tuple.Y;
			POINT pOINT = default(POINT);
			pOINT.X = lpRect.Left + (int)((double)(lpRect.Right - lpRect.Left) * item);
			pOINT.Y = lpRect.Top + (int)((double)(lpRect.Bottom - lpRect.Top) * item2);
			POINT point = pOINT;
			span[i] = Win32.GetAncestor(Win32.WindowFromPoint(point), 2u);
		}
		return WidgetCover.Covered(value, span, LiesUnder);
	}

	private static bool LiesUnder(nint widget, nint window)
	{
		nint window2 = Win32.GetWindow(widget, 2u);
		int num = 0;
		while (window2 != 0 && num < 64)
		{
			if (window2 == window)
			{
				return true;
			}
			window2 = Win32.GetWindow(window2, 2u);
			num++;
		}
		return false;
	}

	public static void SyncDesktopWidgets(IReadOnlyList<DesktopWidget> pinned, Action<DesktopWidget> moved, Action<string> removed, Action<string, Hit> clicked, Action<string, int> scrolled, Action<string> recoloured)
	{
		Ui().BeginInvoke((Action)delegate
		{
			string[] array = DesktopWindows.Keys.Where((string k) => pinned.All((DesktopWidget p) => p.Tile != k)).ToArray();
			foreach (string key in array)
			{
				DesktopWindows[key].Close();
				DesktopWindows.Remove(key);
				DesktopShown.Remove(key);
				DesktopOrigins.TryRemove(key, out (int, int) _);
				DesktopHandles.TryRemove(key, out var _);
			}
			foreach (DesktopWidget item in pinned)
			{
				WidgetTiles result;
				if (DesktopWindows.TryGetValue(item.Tile, out Window value3))
				{
					PlaceOpenWidget(value3, item);
				}
				else if (Enum.TryParse<WidgetTiles>(item.Tile, out result) && WidgetChoice.Catalogue.Contains(result))
				{
					Window window = BuildDesktopWidget(item.Tile, moved, removed, clicked, scrolled, recoloured);
					(window.Left, window.Top) = OnAScreen(item);
					DesktopWindows[item.Tile] = window;
					string name = item.Tile;
					window.LocationChanged += delegate
					{
						NoteDesktopOrigin(name, window);
					};
					window.Show();
					SendToBottom(window);
					NoteDesktopOrigin(name, window);
				}
			}
		});
	}

	private static (double Left, double Top) OnAScreen(DesktopWidget widget)
	{
		return (Left: Math.Clamp(widget.X, SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 120.0), Top: Math.Clamp(widget.Y, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 60.0));
	}

	private static void PlaceOpenWidget(Window window, DesktopWidget widget)
	{
		if (window == _dragged)
		{
			return;
		}
		(double Left, double Top) tuple = OnAScreen(widget);
		double item = tuple.Left;
		double item2 = tuple.Top;
		bool flag = Math.Abs(window.Left - item) > 0.5 || Math.Abs(window.Top - item2) > 0.5;
		nint handle = new WindowInteropHelper(window).Handle;
		bool flag2 = handle != 0 && (!Win32.IsWindowVisible(handle) || Win32.IsIconic(handle));
		if (flag || flag2)
		{
			if (flag)
			{
				double left = item;
				double top = item2;
				window.Left = left;
				window.Top = top;
			}
			if (flag2)
			{
				Win32.ShowWindow(handle, 4);
			}
			SendToBottom(window);
			NoteDesktopOrigin(widget.Tile, window);
		}
	}

	public static void ShowDesktopPicture(string tile, TilePicture picture)
	{
		Waiting[tile] = picture;
		if (Interlocked.Exchange(ref _drainQueued, 1) == 1)
		{
			return;
		}
		Ui().BeginInvoke(DispatcherPriority.Background, (Action)delegate
		{
			Interlocked.Exchange(ref _drainQueued, 0);
			string[] array = Waiting.Keys.ToArray();
			foreach (string key in array)
			{
				if (Waiting.TryRemove(key, out TilePicture value))
				{
					if (DesktopWindows.TryGetValue(key, out Window value2))
					{
						SetPicture(value2, value);
						DesktopShown[key] = value with
						{
							Pixels = Array.Empty<byte>()
						};
					}
					ArrayPool<byte>.Shared.Return(value.Pixels);
				}
			}
		});
	}

	private static int DragButton()
	{
		if (Win32.GetSystemMetrics(23) == 0)
		{
			return 1;
		}
		return 2;
	}

	public static void DragDesktopWidget(string tile, TilePicture picture, RECT island, Action<double, double> dropped)
	{
		Ui().BeginInvoke((Action)delegate
		{
			Window ghost = new Window
			{
				WindowStyle = WindowStyle.None,
				AllowsTransparency = true,
				Background = System.Windows.Media.Brushes.Transparent,
				ShowInTaskbar = false,
				ShowActivated = false,
				Topmost = true,
				Opacity = 0.85,
				SizeToContent = SizeToContent.WidthAndHeight,
				IsHitTestVisible = false
			};
			SetPicture(ghost, picture);
			ghost.SourceInitialized += delegate
			{
				MakeToolWindow(ghost, clickThrough: true);
			};
			ghost.Show();
			DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Render)
			{
				Interval = TimeSpan.FromMilliseconds(15L)
			};
			int button = DragButton();
			timer.Tick += delegate
			{
				Follow();
			};
			timer.Start();
			Follow();
			void Follow()
			{
				try
				{
					FollowOnce();
				}
				catch (Exception ex)
				{
					Log.Write("Widget drag: " + ex.Message);
					timer.Stop();
					ghost.Close();
				}
			}
			void FollowOnce()
			{
				if (Win32.GetCursorPos(out var lpPoint))
				{
					nint handle = new WindowInteropHelper(ghost).Handle;
					double num = PresentationSource.FromVisual(ghost)?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
					int num2 = (int)(picture.WidthDip * num / 2.0);
					int num3 = (int)(picture.HeightDip * num / 2.0);
					Win32.SetWindowPos(handle, 0, lpPoint.X - num2, lpPoint.Y - num3, 0, 0, 17u);
					if ((Win32.GetAsyncKeyState(button) & 0x8000) == 0)
					{
						timer.Stop();
						bool num4 = lpPoint.X >= island.Left - 24 && lpPoint.X <= island.Right + 24 && lpPoint.Y >= island.Top - 24 && lpPoint.Y <= island.Bottom + 24;
						double left = ghost.Left;
						double top = ghost.Top;
						ghost.Close();
						if (!num4)
						{
							dropped(left, top);
						}
					}
				}
			}
		});
	}

	private static Window BuildDesktopWidget(string tile, Action<DesktopWidget> moved, Action<string> removed, Action<string, Hit> clicked, Action<string, int> scrolled, Action<string> recoloured)
	{
		bool flag = tile == "DayClock";
		Window window = new Window
		{
			Title = Loc.T("Moku widget"),
			WindowStyle = WindowStyle.None,
			AllowsTransparency = true,
			Background = System.Windows.Media.Brushes.Transparent,
			ShowInTaskbar = false,
			ShowActivated = false,
			ResizeMode = ResizeMode.NoResize,
			SizeToContent = SizeToContent.WidthAndHeight,
			WindowStartupLocation = WindowStartupLocation.Manual,
			Cursor = Cursors.SizeAll,
			Content = new Border
			{
				Width = 230.0,
				Height = 92.0,
				CornerRadius = new CornerRadius(20.0),
				Background = new SolidColorBrush(flag ? System.Windows.Media.Color.FromArgb(1, 0, 0, 0) : System.Windows.Media.Color.FromArgb(230, 22, 22, 24))
			}
		};
		int wheel = 0;
		window.MouseWheel += delegate(object _, MouseWheelEventArgs e)
		{
			wheel += e.Delta;
			int num = wheel / 120;
			if (num != 0)
			{
				wheel -= num * 120;
				scrolled(tile, num);
			}
		};
		window.SourceInitialized += delegate
		{
			MakeToolWindow(window, clickThrough: false);
		};
		window.Activated += delegate
		{
			SendToBottom(window);
		};
		window.StateChanged += delegate
		{
			if (window.WindowState == WindowState.Minimized)
			{
				window.WindowState = WindowState.Normal;
				SendToBottom(window);
			}
		};
		window.MouseLeftButtonDown += delegate(object _, MouseButtonEventArgs e)
		{
			double left = window.Left;
			double top = window.Top;
			double num2 = left;
			Hit arg = ButtonAt(tile, e.GetPosition(window));
			_dragged = window;
			try
			{
				window.DragMove();
			}
			catch (InvalidOperationException)
			{
			}
			finally
			{
				_dragged = null;
			}
			SendToBottom(window);
			bool flag2 = Math.Abs(window.Left - num2) > SystemParameters.MinimumHorizontalDragDistance || Math.Abs(window.Top - top) > SystemParameters.MinimumVerticalDragDistance;
			if (arg.Kind != 0 && !flag2)
			{
				Window window2 = window;
				Window window3 = window;
				double left2 = num2;
				double top2 = top;
				window2.Left = left2;
				window3.Top = top2;
				clicked(tile, arg);
			}
			else if (window.Left != num2 || window.Top != top)
			{
				moved(new DesktopWidget(tile, window.Left, window.Top));
			}
		};
		window.MouseMove += delegate(object _, MouseEventArgs e)
		{
			window.Cursor = ((ButtonAt(tile, e.GetPosition(window)).Kind != 0) ? Cursors.Hand : Cursors.SizeAll);
		};
		MenuItem menuItem = new MenuItem
		{
			Header = Loc.T("Widget settings")
		};
		menuItem.Click += delegate
		{
			clicked(tile, new Hit(IslandHit.WidgetSettings));
		};
		MenuItem menuItem2 = new MenuItem
		{
			Header = Loc.T("Remove from desktop")
		};
		menuItem2.Click += delegate
		{
			removed(tile);
		};
		ContextMenu contextMenu = new ContextMenu();
		if (flag)
		{
			AddDayClockItems(contextMenu, delegate(int notches)
			{
				scrolled(tile, notches);
			}, recoloured);
		}
		contextMenu.Items.Add(menuItem);
		contextMenu.Items.Add(menuItem2);
		window.ContextMenu = contextMenu;
		return window;
	}

	private static void AddDayClockItems(ContextMenu menu, Action<int> resize, Action<string> recoloured)
	{
		MenuItem menuItem = new MenuItem
		{
			Header = "Bigger",
			InputGestureText = "Scroll up"
		};
		menuItem.Click += delegate
		{
			resize(1);
		};
		MenuItem menuItem2 = new MenuItem
		{
			Header = "Smaller",
			InputGestureText = "Scroll down"
		};
		menuItem2.Click += delegate
		{
			resize(-1);
		};
		MenuItem menuItem3 = new MenuItem
		{
			Header = "Colour..."
		};
		menuItem3.Click += delegate
		{
			ShowColourWheel(recoloured);
		};
		menu.Items.Add(menuItem);
		menu.Items.Add(menuItem2);
		menu.Items.Add(menuItem3);
		menu.Items.Add(new Separator());
	}

	private static void ShowColourWheel(Action<string> recoloured)
	{
		string startHex = DayClock.HexOf(DayClockColour) ?? "#FFFFFF";
		Window panel = new Window
		{
			Title = Loc.T("Moku widget"),
			WindowStyle = WindowStyle.None,
			AllowsTransparency = true,
			Background = System.Windows.Media.Brushes.Transparent,
			ShowInTaskbar = false,
			ResizeMode = ResizeMode.NoResize,
			SizeToContent = SizeToContent.WidthAndHeight,
			WindowStartupLocation = WindowStartupLocation.Manual,
			Topmost = true,
			Content = new Border
			{
				Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(22, 22, 24)),
				BorderBrush = CardEdge,
				BorderThickness = new Thickness(1.0),
				CornerRadius = new CornerRadius(14.0),
				Padding = new Thickness(16.0),
				Child = new ColourPicker(startHex, Text, Font, recoloured)
			}
		};
		panel.Deactivated += delegate
		{
			panel.Close();
		};
		panel.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				panel.Close();
			}
		};
		System.Windows.Point point = Mouse.GetPosition(null);
		if (Win32.GetCursorPos(out var lpPoint))
		{
			double dpiScaleX = VisualTreeHelper.GetDpi(Application.Current?.MainWindow ?? panel).DpiScaleX;
			point = new System.Windows.Point((double)lpPoint.X / dpiScaleX, (double)lpPoint.Y / dpiScaleX);
		}
		panel.Left = Math.Min(point.X, SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 190.0);
		panel.Top = Math.Min(point.Y, SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 250.0);
		panel.Show();
		panel.Activate();
	}

	private static Hit ButtonAt(string tile, System.Windows.Point point)
	{
		if (!DesktopShown.TryGetValue(tile, out TilePicture value))
		{
			return Hit.None;
		}
		return value.HitAt(point.X, point.Y);
	}

	private static void SetPicture(Window window, TilePicture picture)
	{
		WriteableBitmap writeableBitmap = window.Tag as WriteableBitmap;
		if (writeableBitmap == null || writeableBitmap.PixelWidth != picture.Width || writeableBitmap.PixelHeight != picture.Height)
		{
			writeableBitmap = (WriteableBitmap)(window.Tag = new WriteableBitmap(picture.Width, picture.Height, 96.0, 96.0, PixelFormats.Pbgra32, null));
			window.Content = new System.Windows.Controls.Image
			{
				Source = writeableBitmap,
				Width = picture.WidthDip,
				Height = picture.HeightDip,
				Stretch = Stretch.Fill,
				SnapsToDevicePixels = true
			};
			RenderOptions.SetBitmapScalingMode((System.Windows.Controls.Image)window.Content, BitmapScalingMode.HighQuality);
		}
		writeableBitmap.WritePixels(new Int32Rect(0, 0, picture.Width, picture.Height), picture.Pixels, picture.Width * 4, 0);
	}

	private static void MakeToolWindow(Window window, bool clickThrough)
	{
		nint handle = new WindowInteropHelper(window).Handle;
		long num = Win32.GetWindowLongPtrW(handle, -20);
		num |= 0x8000080;
		if (clickThrough)
		{
			num |= 0x80020;
		}
		Win32.SetWindowLongPtrW(handle, -20, (nint)num);
	}

	private static void SendToBottom(Window window)
	{
		if (DesktopWidgetsInFront)
		{
			window.Topmost = true;
			return;
		}
		nint handle = new WindowInteropHelper(window).Handle;
		if (handle != 0)
		{
			Win32.SetWindowPos(handle, HwndBottom, 0, 0, 0, 0, 19u);
		}
	}

	public static void ShowNote(Settings settings, Func<string> saved, Action<string> save)
	{
		Ui().BeginInvoke((Action)delegate
		{
			UseIslandTheme(settings);
			Window noteWindow = _noteWindow;
			if (noteWindow != null && noteWindow.IsVisible)
			{
				BringToFront(_noteWindow);
			}
			else
			{
				_noteWindow = BuildNote(saved, save);
				BringToFront(_noteWindow);
			}
		});
	}

	private static Window BuildNote(Func<string> saved, Action<string> save)
	{
		TextBox text = DarkTextBox(saved(), 0.0);
		text.Width = double.NaN;
		text.HorizontalAlignment = HorizontalAlignment.Stretch;
		text.AcceptsReturn = true;
		text.TextWrapping = TextWrapping.Wrap;
		text.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		text.FontSize = 15.0;
		text.Height = 220.0;
		text.VerticalContentAlignment = VerticalAlignment.Top;
		text.Padding = new Thickness(12.0, 10.0, 12.0, 10.0);
		TextBlock element = new TextBlock
		{
			Foreground = Muted,
			FontFamily = Font,
			FontSize = 11.5,
			Margin = new Thickness(2.0, 8.0, 0.0, 0.0),
			Text = Loc.T("Kept as you type. The widget shows the first lines.")
		};
		Window window = new Window
		{
			Title = Loc.T("Note"),
			Width = 440.0,
			SizeToContent = SizeToContent.Height,
			ShowInTaskbar = false,
			WindowStartupLocation = WindowStartupLocation.CenterScreen,
			Topmost = true,
			Icon = AppIcon()
		};
		string lastSaved = text.Text;
		DispatcherTimer later = new DispatcherTimer
		{
			Interval = NoteSaveDelay
		};
		later.Tick += delegate
		{
			later.Stop();
			Save();
		};
		text.TextChanged += delegate
		{
			later.Stop();
			later.Start();
		};
		window.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				window.Close();
			}
		};
		window.Closed += delegate
		{
			later.Stop();
			Save();
			_noteWindow = null;
		};
		Button button = SmallButton("Clear", delegate
		{
			text.Clear();
			text.Focus();
		});
		button.Padding = new Thickness(14.0, 7.0, 14.0, 7.0);
		Button button2 = SmallButton("Done", delegate
		{
			window.Close();
		});
		button2.Background = Accent;
		button2.Foreground = OnAccent;
		button2.FontWeight = FontWeights.SemiBold;
		button2.Template = PrimaryButtonTemplate();
		button2.Padding = new Thickness(18.0, 7.0, 18.0, 7.0);
		TextBlock textBlock = new TextBlock
		{
			Text = Loc.T("Note"),
			Foreground = Text,
			FontFamily = Font,
			FontSize = 17.0,
			FontWeight = FontWeights.SemiBold,
			Margin = new Thickness(1.0, 0.0, 0.0, 14.0)
		};
		textBlock.MouseLeftButtonDown += delegate
		{
			try
			{
				window.DragMove();
			}
			catch (InvalidOperationException)
			{
			}
		};
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(0.0, 16.0, 0.0, 0.0),
			LastChildFill = false
		};
		DockPanel.SetDock(button, Dock.Left);
		DockPanel.SetDock(button2, Dock.Right);
		dockPanel.Children.Add(button);
		dockPanel.Children.Add(button2);
		StackPanel content = new StackPanel
		{
			Margin = new Thickness(24.0, 22.0, 24.0, 20.0),
			Children = 
			{
				(UIElement)textBlock,
				(UIElement)text,
				(UIElement)element,
				(UIElement)dockPanel
			}
		};
		Frame(window, content, 20.0, resizable: false, clearGlass: true);
		window.SourceInitialized += delegate
		{
			ApplyIcon(window);
		};
		window.Loaded += delegate
		{
			text.Focus();
			text.CaretIndex = text.Text.Length;
		};
		return window;
		void Save()
		{
			if (!(text.Text == lastSaved))
			{
				lastSaved = text.Text;
				save(text.Text);
			}
		}
	}

	private static Grid ObsStatusRow()
	{
		ContentControl chip = new ContentControl
		{
			Focusable = false,
			IsTabStop = false,
			VerticalAlignment = VerticalAlignment.Center
		};
		Grid grid = RowShell("OBS on this PC", "Looking for OBS on this PC…", chip);
		OffThread(grid.Dispatcher, ObsConfig.Read, delegate(ObsConfig obs)
		{
			bool flag = obs.Installed && obs.ServerEnabled;
			SetRowNote(grid, Loc.T(obs.Describe()));
			chip.Content = StatusChip(flag ? "Found" : "Not found", flag);
		}, "OBS status", delegate
		{
			chip.Content = StatusChip("Not found", ok: false);
		});
		return grid;
	}

	private static Grid PlaceRow(string title, string description, string current, Action<WeatherPlace?> apply)
	{
		TextBox box = DarkTextBox(current, 220.0);
		Button save = SaveButton();
		TextBlock status = Label("", Muted, 11.0, null);
		status.Margin = new Thickness(0.0, 6.0, 0.0, 0.0);
		status.TextWrapping = TextWrapping.Wrap;
		status.MaxWidth = 300.0;
		ListBox list = new ListBox
		{
			Background = Panel,
			Foreground = Text,
			BorderThickness = new Thickness(0.0),
			FontFamily = Font,
			FontSize = 12.0,
			MaxHeight = 240.0,
			MinWidth = 280.0
		};
		ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
		Popup popup = new Popup
		{
			PlacementTarget = box,
			Placement = PlacementMode.Bottom,
			StaysOpen = false,
			AllowsTransparency = true,
			Child = new Border
			{
				Background = Panel,
				BorderBrush = CardEdge,
				BorderThickness = new Thickness(1.0),
				CornerRadius = new CornerRadius(8.0),
				Padding = new Thickness(4.0),
				Margin = new Thickness(0.0, 4.0, 0.0, 0.0),
				Child = list
			}
		};
		string last = current;
		List<WeatherPlace> found = new List<WeatherPlace>();
		string foundFor = "";
		bool suppress = false;
		CancellationTokenSource search = null;
		DispatcherTimer debounce = new DispatcherTimer
		{
			Interval = TimeSpan.FromMilliseconds(350L)
		};
		debounce.Tick += async delegate
		{
			debounce.Stop();
			search?.Cancel();
			string text = box.Text.Trim();
			if (text.Length < 2)
			{
				popup.IsOpen = false;
			}
			else
			{
				CancellationTokenSource cancel = (search = new CancellationTokenSource());
				status.Text = Loc.T("Searching…");
				IReadOnlyList<WeatherPlace> source;
				try
				{
					source = await WeatherService.SearchAsync(text, cancel.Token);
				}
				catch (OperationCanceledException)
				{
					return;
				}
				if (!cancel.IsCancellationRequested)
				{
					found = source.ToList();
					foundFor = text;
					list.Items.Clear();
					foreach (WeatherPlace item in found)
					{
						list.Items.Add(new ListBoxItem
						{
							Content = item.Label,
							Foreground = Text,
							Padding = new Thickness(8.0, 6.0, 8.0, 6.0),
							Cursor = Cursors.Hand
						});
					}
					popup.IsOpen = found.Count > 0 && box.IsKeyboardFocusWithin;
					status.Text = ((found.Count > 0) ? Loc.T("Pick your place from the list.") : Loc.T("No place by that name. Try the city on its own."));
				}
			}
		};
		box.TextChanged += delegate
		{
			if (!suppress)
			{
				MarkDirty(save, box.Text.Trim() != last);
				debounce.Stop();
				debounce.Start();
			}
		};
		box.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Down && popup.IsOpen && list.Items.Count > 0)
			{
				list.SelectedIndex = 0;
				((ListBoxItem)list.Items[0]).Focus();
				e.Handled = true;
			}
			else if (e.Key == Key.Return)
			{
				Commit();
				e.Handled = true;
			}
			else if (e.Key == Key.Escape)
			{
				popup.IsOpen = false;
			}
		};
		list.PreviewMouseLeftButtonUp += delegate
		{
			if (list.SelectedIndex >= 0)
			{
				Pick(found[list.SelectedIndex]);
			}
		};
		list.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Return && list.SelectedIndex >= 0)
			{
				Pick(found[list.SelectedIndex]);
				e.Handled = true;
			}
		};
		save.Click += delegate
		{
			Commit();
		};
		// No Save button: the place is looked up on Enter and when the field loses focus (not when
		// focus moves into the list of suggestions).
		box.LostKeyboardFocus += delegate(object _, KeyboardFocusChangedEventArgs e)
		{
			if (!(e.NewFocus is DependencyObject next && (next == list || list.IsAncestorOf(next))))
			{
				Commit();
			}
		};
		OnLeave(Commit);
		Button locate = SmallButton("Use my location", delegate
		{
		});
		locate.Margin = new Thickness(0.0, 3.0, 0.0, 3.0);
		locate.HorizontalAlignment = HorizontalAlignment.Left;
		locate.Click += async delegate
		{
			locate.IsEnabled = false;
			status.Text = Loc.T("Finding this PC…");
			var (weatherPlace, english) = await WeatherService.LocateAsync();
			locate.IsEnabled = true;
			if ((object)weatherPlace != null)
			{
				Pick(weatherPlace);
			}
			else
			{
				status.Text = Loc.T(english) + " " + Loc.T("Search for your city instead.");
			}
		};
		// The field and its "Use my location" button share a line when they fit and wrap otherwise,
		// both lined up on the left; the status goes under them.
		Grid fieldGrid = WithSave(box, save);
		fieldGrid.HorizontalAlignment = HorizontalAlignment.Left;
		fieldGrid.Margin = new Thickness(0.0, 3.0, 8.0, 3.0);
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		WrapPanel stackPanel2 = new WrapPanel
		{
			Orientation = Orientation.Horizontal
		};
		stackPanel2.Children.Add(fieldGrid);
		stackPanel2.Children.Add(locate);
		stackPanel.Children.Add(stackPanel2);
		Look.Text(status, Look.CaptionSize, FontWeights.Normal, Muted, 16.0);
		status.Margin = new Thickness(0.0, 4.0, 0.0, 0.0);
		status.Style = HiddenWhenEmpty();
		stackPanel.Children.Add(status);
		return RowShell(title, description, stackPanel);
		async void Commit()
		{
			string text2 = box.Text.Trim();
			if (!(text2 == last))
			{
				if (text2.Length == 0)
				{
					Pick(null);
				}
				else
				{
					if (foundFor != text2)
					{
						debounce.Stop();
						search?.Cancel();
						status.Text = Loc.T("Searching…");
						found = (await WeatherService.SearchAsync(text2)).ToList();
						foundFor = text2;
						if (box.Text.Trim() != text2)
						{
							return;
						}
					}
					if (found.Count > 0)
					{
						Pick(found[0]);
					}
					else
					{
						status.Text = Loc.T("No place by that name. Try the city on its own.");
					}
				}
			}
		}
		void Pick(WeatherPlace? place)
		{
			search?.Cancel();
			debounce.Stop();
			popup.IsOpen = false;
			suppress = true;
			box.Text = place?.Label ?? "";
			suppress = false;
			last = box.Text;
			apply(place);
			status.Text = (((object)place == null) ? Loc.T("Weather is off.") : "");
			ShowSaved(save);
		}
	}

	public static void ShowNewReminder(Settings settings, Action<Reminder> onSave, string startWith = "", Action? onClosed = null)
	{
		Ui().BeginInvoke((Action)delegate
		{
			UseIslandTheme(settings);
			Window reminderWindow = _reminderWindow;
			if (reminderWindow != null && reminderWindow.IsVisible)
			{
				BringToFront(_reminderWindow);
			}
			else
			{
				_reminderWindow = BuildReminder(onSave, startWith);
				if (onClosed != null)
				{
					_reminderWindow.Closed += delegate
					{
						onClosed();
					};
				}
				BringToFront(_reminderWindow);
			}
		});
	}

	private static DateTimeOffset EveningOrTomorrow(DateTimeOffset now)
	{
		DateTimeOffset dateTimeOffset = new DateTimeOffset(now.Date.AddHours(18.0), now.Offset);
		if (!(dateTimeOffset > now.AddMinutes(5.0)))
		{
			return dateTimeOffset.AddDays(1.0);
		}
		return dateTimeOffset;
	}

	private static string DayLabel(DateTime date, DateTime today)
	{
		return (date - today).Days switch
		{
			0 => Loc.T("Today"), 
			1 => Loc.T("Tomorrow"), 
			_ => date.ToString("ddd d MMM"), 
		};
	}

	private static string Spell(TimeSpan left)
	{
		double totalMinutes = left.TotalMinutes;
		if (!(totalMinutes < 60.0))
		{
			if (totalMinutes < 1440.0)
			{
				return (left.Minutes == 0) ? Loc.T("{0} h", left.Hours) : Loc.T("{0} h {1} min", (int)left.TotalHours, left.Minutes);
			}
			return Loc.Plural((int)Math.Round(left.TotalDays), "1 day", "{0} days");
		}
		return Loc.T("{0} min", (int)Math.Ceiling(left.TotalMinutes));
	}

	private static IReadOnlyList<RunningApp> RunningAppsWithIcons()
	{
		IReadOnlyList<RunningApp> readOnlyList = RunningApps();
		foreach (RunningApp item in readOnlyList)
		{
			ExeIcon(item.Path);
		}
		return readOnlyList;
	}

	private static IReadOnlyList<RunningApp> RunningApps()
	{
		int processId = Environment.ProcessId;
		Dictionary<string, RunningApp> dictionary = new Dictionary<string, RunningApp>(StringComparer.OrdinalIgnoreCase);
		Process[] processes = Process.GetProcesses();
		foreach (Process process in processes)
		{
			using (process)
			{
				try
				{
					if (process.Id == processId || process.MainWindowHandle == 0 || string.IsNullOrEmpty(process.MainWindowTitle))
					{
						continue;
					}
					string text = AppRules.NormalizeProcess(process.ProcessName);
					if (dictionary.ContainsKey(text) || ShellHosts.Contains(text))
					{
						continue;
					}
					string text2 = null;
					string text3 = "";
					try
					{
						text2 = process.MainModule?.FileName;
						if (text2 != null)
						{
							FileVersionInfo versionInfo = FileVersionInfo.GetVersionInfo(text2);
							text3 = (versionInfo.FileDescription ?? "").Trim();
							if (text3.Length == 0)
							{
								text3 = (versionInfo.ProductName ?? "").Trim();
							}
							if (text3.StartsWith("Microsoft® Windows®", StringComparison.Ordinal))
							{
								text3 = process.MainWindowTitle.Trim();
							}
						}
					}
					catch (Exception)
					{
					}
					dictionary[text] = new RunningApp(text, (text3.Length > 0) ? text3 : process.ProcessName, text2);
				}
				catch (InvalidOperationException)
				{
				}
			}
		}
		List<RunningApp> list = new List<RunningApp>();
		list.AddRange(dictionary.Values.OrderBy<RunningApp, string>((RunningApp a) => a.Name, StringComparer.CurrentCultureIgnoreCase));
		return new global::_003C_003Ez__ReadOnlyList<RunningApp>(list);
	}

	private static (string Name, ImageSource? Icon) DescribeProcess(string process, IReadOnlyList<RunningApp> running)
	{
		RunningApp runningApp = running.FirstOrDefault((RunningApp a) => string.Equals(a.Process, process, StringComparison.OrdinalIgnoreCase));
		if ((object)runningApp == null)
		{
			return (Name: (process.Length == 0) ? Loc.T("No app chosen") : process, Icon: null);
		}
		return (Name: runningApp.Name, Icon: ExeIcon(runningApp.Path));
	}

	private static ImageSource? ExeIcon(string? path)
	{
		if (path == null)
		{
			return null;
		}
		lock (ExeIcons)
		{
			if (ExeIcons.TryGetValue(path, out ImageSource value))
			{
				return value;
			}
		}
		ImageSource imageSource = null;
		try
		{
			using Icon icon = System.Drawing.Icon.ExtractAssociatedIcon(path);
			if (icon != null)
			{
				imageSource = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
				imageSource.Freeze();
			}
		}
		catch (Exception)
		{
			imageSource = null;
		}
		lock (ExeIcons)
		{
			ExeIcons[path] = imageSource;
			return imageSource;
		}
	}

	private static void PickRunningApp(Action<string> chosen)
	{
		_appPicker?.Close();
		Window window = new Window
		{
			Title = Loc.T("Choose an app"),
			Width = 396.0,
			Height = 520.0,
			ShowInTaskbar = false,
			WindowStartupLocation = WindowStartupLocation.CenterScreen,
			Topmost = true,
			Icon = AppIcon()
		};
		_appPicker = window;
		TextBox search = DarkTextBox("", 356.0);
		search.FontSize = 14.0;
		search.Padding = new Thickness(10.0, 8.0, 10.0, 8.0);
		TextBlock hint = Label(Loc.T("Looking at what's open…"), Muted, 11.5, null);
		hint.Margin = new Thickness(2.0, 8.0, 0.0, 6.0);
		hint.TextWrapping = TextWrapping.Wrap;
		ListBox list = new ListBox
		{
			Background = System.Windows.Media.Brushes.Transparent,
			BorderThickness = new Thickness(0.0),
			Foreground = Text,
			FontFamily = Font,
			FontSize = 13.0,
			Height = 320.0
		};
		ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
		IReadOnlyList<RunningApp> all = Array.Empty<RunningApp>();
		search.TextChanged += delegate
		{
			Fill();
		};
		search.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Return)
			{
				Choose((list.Items.Count > 0) ? ((string)((ListBoxItem)list.Items[0]).Tag) : AppRules.NormalizeProcess(search.Text));
			}
			else if (e.Key == Key.Down && list.Items.Count > 0)
			{
				list.SelectedIndex = 0;
				((ListBoxItem)list.Items[0]).Focus();
			}
		};
		Button element = SmallButton("Cancel", delegate
		{
			window.Close();
		});
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Right,
			Margin = new Thickness(0.0, 14.0, 0.0, 0.0)
		};
		stackPanel.Children.Add(element);
		StackPanel stackPanel2 = new StackPanel
		{
			Background = System.Windows.Media.Brushes.Transparent,
			Children = 
			{
				(UIElement)new TextBlock
				{
					Text = Loc.T("Add a per-app rule"),
					Foreground = Text,
					FontFamily = Font,
					FontSize = 16.0,
					FontWeight = FontWeights.SemiBold,
					Padding = new Thickness(2.0, 0.0, 0.0, 0.0)
				},
				(UIElement)new TextBlock
				{
					Text = Loc.T("Pick the app the rule is for."),
					Foreground = Muted,
					FontFamily = Font,
					FontSize = 11.5,
					Margin = new Thickness(0.0, 2.0, 0.0, 12.0)
				}
			}
		};
		stackPanel2.MouseLeftButtonDown += delegate
		{
			try
			{
				window.DragMove();
			}
			catch (InvalidOperationException)
			{
			}
		};
		Frame(window, new StackPanel
		{
			Margin = new Thickness(20.0),
			Children = 
			{
				(UIElement)stackPanel2,
				(UIElement)search,
				(UIElement)hint,
				(UIElement)list,
				(UIElement)stackPanel
			}
		}, 18.0, resizable: false);
		window.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				window.Close();
			}
		};
		window.Closed += delegate
		{
			if (_appPicker == window)
			{
				_appPicker = null;
			}
		};
		window.SourceInitialized += delegate
		{
			ApplyIcon(window);
		};
		window.Loaded += delegate
		{
			search.Focus();
			OffThread(window.Dispatcher, RunningAppsWithIcons, delegate(IReadOnlyList<RunningApp> fresh)
			{
				all = fresh;
				_runningApps = fresh;
				Fill();
			}, "Running apps", Fill);
		};
		BringToFront(window);
		void Choose(string process)
		{
			window.Close();
			if (process.Length > 0)
			{
				chosen(process);
			}
		}
		void Fill()
		{
			string filter = search.Text.Trim();
			list.Items.Clear();
			foreach (RunningApp item in all.Where((RunningApp a) => filter.Length == 0 || a.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase) || a.Process.Contains(filter, StringComparison.OrdinalIgnoreCase)))
			{
				list.Items.Add(Row(item));
			}
			hint.Text = ((list.Items.Count > 0) ? Loc.T("The apps open right now. Click one to make a rule for it.") : ((filter.Length > 0) ? Loc.T("Nothing open by that name. Press Enter to add \"{0}\" anyway.", AppRules.NormalizeProcess(filter)) : Loc.T("Open the app, then come back here.")));
		}
		ListBoxItem Row(RunningApp app)
		{
			System.Windows.Controls.Image element2 = new System.Windows.Controls.Image
			{
				Width = 24.0,
				Height = 24.0,
				Margin = new Thickness(0.0, 0.0, 10.0, 0.0),
				Source = ExeIcon(app.Path)
			};
			StackPanel stackPanel3 = new StackPanel
			{
				VerticalAlignment = VerticalAlignment.Center
			};
			stackPanel3.Children.Add(new TextBlock
			{
				Text = app.Name,
				Foreground = Text,
				TextTrimming = TextTrimming.CharacterEllipsis
			});
			stackPanel3.Children.Add(new TextBlock
			{
				Text = app.Process,
				Foreground = Muted,
				FontSize = 11.0
			});
			StackPanel stackPanel4 = new StackPanel
			{
				Orientation = Orientation.Horizontal
			};
			stackPanel4.Children.Add(element2);
			stackPanel4.Children.Add(stackPanel3);
			ListBoxItem obj = new ListBoxItem
			{
				Content = stackPanel4,
				Padding = new Thickness(8.0, 5.0, 8.0, 5.0),
				Cursor = Cursors.Hand,
				Tag = app.Process
			};
			AutomationProperties.SetName(obj, app.Name + " (" + app.Process + ")");
			obj.MouseLeftButtonUp += delegate
			{
				Choose(app.Process);
			};
			obj.KeyDown += delegate(object _, KeyEventArgs e)
			{
				if (e.Key == Key.Return)
				{
					Choose(app.Process);
				}
			};
			return obj;
		}
	}

	private static string AppVersion()
	{
		AssemblyInformationalVersionAttribute? customAttribute = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>();
		object obj;
		if (customAttribute == null)
		{
			obj = null;
		}
		else
		{
			string informationalVersion = customAttribute.InformationalVersion;
			obj = ((informationalVersion != null) ? informationalVersion.Split('+')[0] : null);
		}
		if (obj == null)
		{
			obj = "0.1";
		}
		return (string)obj;
	}

	// About, as in macOS: the icon, the name, the version and one plain line about what Moku is.
	// Nothing to buy, rate or share here.
	private static void AddAboutPage(StackPanel content, SettingsContext context)
	{
		content.Children.Add(Section("About"));
		content.Children.Add(AboutHero(AppVersion()));
	}

	private static void Confirm(Button button, string label, string message)
	{
		button.Content = message;
		DispatcherTimer timer = new DispatcherTimer
		{
			Interval = ConfirmFor
		};
		timer.Tick += delegate
		{
			timer.Stop();
			button.Content = Loc.T(label);
		};
		timer.Start();
	}

	private static void AddAgentsPage(StackPanel page, Settings state, Action<Func<Settings, Settings>> update)
	{
		page.Children.Add(Section("On the island"));
		List<FrameworkElement> dependents = new List<FrameworkElement>();
		Grid grid = Row("Show AI agents", "Claude Code, Codex, Antigravity, Hermes and your own agents on the island: the pill shows what an agent is doing, a notice says when it needs you, and the Agents tab lists every session. Click one to bring its terminal forward.", state.AgentsEnabled, delegate(bool on)
		{
			update((Settings s) => s with
			{
				AgentsEnabled = on
			});
			ShowEnabled(on);
			return on;
		});
		ToggleSwitch masterSwitch = grid.Children.OfType<ToggleSwitch>().First();
		Grid grid2 = Row("Tell me when one finishes", "", state.AgentsNotifyDone, delegate(bool on)
		{
			update((Settings s) => s with
			{
				AgentsNotifyDone = on
			});
			return on;
		});
		page.Children.Add(Group(grid, grid2));
		page.Children.Add(Section("Agents"));
		// Each agent: its connection status as the subtitle, one button in a fixed column on the right.
		Grid[] array = new Grid[4]
		{
			AgentStatusRow(AgentKind.Claude, "Claude Code", "Adds HTTP hooks to Claude Code's settings.json, so it tells the island as it works. Needs Claude Code 2.1.63 or later.", state.NotifyPort, TurnOn),
			AgentStatusRow(AgentKind.Codex, "Codex", "Adds hooks to Codex's hooks.json. Codex asks you to trust new hooks once: type /hooks in Codex and trust Moku's.", state.NotifyPort, TurnOn),
			AgentStatusRow(AgentKind.Antigravity, "Antigravity", "Adds hooks to Antigravity's hooks.json, for the app and the CLI. They load in the next conversation; /hooks in the CLI lists them. Moku never answers for a tool: Antigravity still asks you.", state.NotifyPort, TurnOn),
			AgentStatusRow(AgentKind.Hermes, "Hermes", "Adds an outbound webhook to Hermes's config.yaml. It takes effect in the next Hermes session.", state.NotifyPort, TurnOn)
		};
		UIElementCollection children = page.Children;
		UIElement[] rows = array;
		children.Add(Group(rows));
		dependents.Add(grid2);
		dependents.AddRange(array);
		ShowEnabled(state.AgentsEnabled);
		page.Children.Add(PageNote("Connect writes only Moku's entries into that agent's own file, after keeping a copy of it beside the file (.moku-backup). Disconnect removes exactly those entries. The hooks report to Moku on this PC (127.0.0.1); nothing about your agents leaves it."));
		AddCustomAgentsList(page, state, update, TurnOn);
		void ShowEnabled(bool on)
		{
			foreach (FrameworkElement item in dependents)
			{
				item.IsEnabled = on;
				item.Opacity = (on ? 1.0 : 0.45);
			}
		}
		void TurnOn()
		{
			if (!masterSwitch.IsOn)
			{
				masterSwitch.Set(on: true, animate: true);
				update((Settings s) => s with
				{
					AgentsEnabled = true
				});
				ShowEnabled(on: true);
			}
		}
	}

	private static Border Spaced(Border group)
	{
		group.Margin = new Thickness(0.0, Look.BlockGap, 0.0, 0.0);
		return group;
	}

	private static Border Group(params UIElement[] rows)
	{
		// An inset card, as in macOS System Settings: one quiet fill, a hairline edge, and 1 px
		// separators between rows, inset 12 px on both sides and snapped to whole pixels.
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(Look.CardPaddingX, 0.0, Look.CardPaddingX, 0.0)
		};
		for (int i = 0; i < rows.Length; i++)
		{
			if (i > 0)
			{
				Border border = new Border
				{
					Height = 1.0,
					Background = Line,
					Tag = SeparatorTag,
					SnapsToDevicePixels = true,
					UseLayoutRounding = true
				};
				border.SetBinding(UIElement.VisibilityProperty, new Binding("Visibility")
				{
					Source = rows[i],
					Mode = BindingMode.OneWay
				});
				stackPanel.Children.Add(border);
			}
			stackPanel.Children.Add(rows[i]);
		}
		return new Border
		{
			Background = GroupFill,
			CornerRadius = new CornerRadius(Look.CardRadius),
			BorderBrush = GroupEdge,
			BorderThickness = new Thickness(1.0),
			SnapsToDevicePixels = true,
			UseLayoutRounding = true,
			Child = stackPanel
		};
	}

	// The row template: [text * | 16 | control], 8 px above and below, at least 40 px tall (54 with a
	// subtitle). The control sits right and vertically centred; it moves under the text only when the
	// row is too narrow for both. A subtitle is one short line and is never cut: a longer description
	// (over Look.SubtitleMaxChars in English, or more than one sentence) is help, opened from an (i)
	// beside the title, and so is a translation too long for the row's width.
	private static Grid RowShell(string title, string description, UIElement control, bool enabled = true)
	{
		bool subtitled = description.Length > 0;
		bool help = subtitled && IsHelpText(description);
		bool lined = subtitled && !help;
		Grid grid = new Grid
		{
			Margin = new Thickness(0.0, Look.RowPaddingY, 0.0, Look.RowPaddingY),
			MinHeight = (lined ? Look.RowMinHeightWithSubtitle : Look.RowMinHeight) - 2.0 * Look.RowPaddingY
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(Look.RowControlGap)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		TextBlock heading = Label(title, Text, Look.RowLabelSize, FontWeights.Normal);
		Look.Text(heading, Look.RowLabelSize, FontWeights.Normal, enabled ? Text : Look.TextDisabled, 20.0);
		stackPanel.Children.Add(heading);
		if (help)
		{
			TitleInfo(heading, Loc.T(description), fitted: false);
		}
		else if (lined)
		{
			TextBlock textBlock = Label(description, Muted, Look.SubtitleSize, null);
			Look.Text(textBlock, Look.SubtitleSize, FontWeights.Normal, enabled ? Muted : Look.TextDisabled, 16.0);
			textBlock.TextWrapping = TextWrapping.NoWrap;
			textBlock.Margin = new Thickness(0.0, 2.0, 0.0, 0.0);
			stackPanel.Children.Add(textBlock);
			OneLine(grid, stackPanel, heading, textBlock);
		}
		grid.Children.Add(stackPanel);
		if (control is FrameworkElement placed)
		{
			if (placed.HorizontalAlignment == HorizontalAlignment.Stretch)
			{
				placed.HorizontalAlignment = HorizontalAlignment.Right;
			}
			if (placed.VerticalAlignment == VerticalAlignment.Stretch)
			{
				placed.VerticalAlignment = VerticalAlignment.Center;
			}
		}
		if (!enabled)
		{
			control.IsEnabled = false;
			if (!(control is ToggleSwitch))
			{
				control.Opacity = Look.DisabledOpacity;
			}
		}
		Grid.SetColumn(control, 2);
		grid.Children.Add(control);
		NameControl(control, Loc.T(title), subtitled ? Loc.T(description) : "");
		StackWhenNarrow(grid, stackPanel, control);
		IndexRow(title, description, grid);
		return grid;
	}

	// A row's control is named after the row (WCAG 4.1.2), so a screen reader says "Reduce motion, pop-up
	// button, Same as Windows" rather than an unnamed button. A segmented control's segments are named by their
	// own text and get the row's title as help; a control that already has a name keeps it.
	private static void NameControl(UIElement control, string title, string help)
	{
		if (control is GlassSlider slider)
		{
			if (string.IsNullOrEmpty(AutomationProperties.GetName(slider)))
			{
				AutomationProperties.SetName(slider, title);
			}
		}
		else if (control is Control named)
		{
			if (string.IsNullOrEmpty(AutomationProperties.GetName(named)))
			{
				AutomationProperties.SetName(named, title);
			}
			if (help.Length > 0 && string.IsNullOrEmpty(AutomationProperties.GetHelpText(named)))
			{
				AutomationProperties.SetHelpText(named, help);
			}
		}
		else if (control is Border { Child: System.Windows.Controls.Primitives.UniformGrid strip })
		{
			foreach (UIElement segment in strip.Children)
			{
				AutomationProperties.SetHelpText(segment, title);
			}
		}
		else if (control is System.Windows.Controls.Panel panel)
		{
			// A row of swatches or buttons: each keeps its own name; the row's title tells what they are for.
			foreach (UIElement child in panel.Children)
			{
				if (child is GlassSlider inner && string.IsNullOrEmpty(AutomationProperties.GetName(inner)))
				{
					// A slider with its value beside it: the slider is the row's control.
					AutomationProperties.SetName(inner, title);
				}
				else if (child is Control part && string.IsNullOrEmpty(AutomationProperties.GetHelpText(part)))
				{
					AutomationProperties.SetHelpText(part, title);
				}
			}
		}
	}

	// A description too long for a one-line subtitle: help, opened from an (i) beside the title.
	private static bool IsHelpText(string english)
	{
		return english.Length > Look.SubtitleMaxChars || FirstSentence(english).Length < english.Length;
	}

	private const string FitInfoTag = "fit-info";

	// Puts an (i) right after a row's title (it wraps with the last word); a click opens `full`.
	// `fitted` marks the one OneLine adds for a subtitle that did not fit, which it takes away again.
	private static void TitleInfo(TextBlock heading, string full, bool fitted)
	{
		if (heading.Inlines.OfType<InlineUIContainer>().Any())
		{
			return;
		}
		string title = heading.Text;
		FrameworkElement info = InfoButton(full);
		info.Tag = (fitted ? FitInfoTag : null);
		heading.Inlines.Clear();
		heading.Inlines.Add(new Run(title));
		heading.Inlines.Add(new Run(" "));
		heading.Inlines.Add(new InlineUIContainer(info)
		{
			BaselineAlignment = BaselineAlignment.Center
		});
	}

	private static void DropFittedInfo(TextBlock heading)
	{
		if (heading.Inlines.OfType<InlineUIContainer>().FirstOrDefault() is InlineUIContainer { Child: FrameworkElement { Tag: FitInfoTag } } && heading.Inlines.FirstInline is Run title)
		{
			string text = title.Text;
			heading.Inlines.Clear();
			heading.Text = text;
		}
	}

	// The plain title of a row heading, without the (i) that may follow it.
	private static string HeadingText(TextBlock heading)
	{
		if (heading.Inlines.Count > 1 && heading.Inlines.FirstInline is Run title)
		{
			return title.Text;
		}
		return heading.Text;
	}

	// Keeps a subtitle to one line without cutting it: when the (translated) line is wider than the
	// row's text column, it hides and its text opens from an (i) beside the title instead, and comes
	// back when the column is wide enough. A status the page writes into the line later (SetRowNote,
	// a check's result) is the page's: it may wrap and is never hidden.
	private static void OneLine(Grid row, FrameworkElement column, TextBlock heading, TextBlock line)
	{
		string expected = line.Text;
		bool released = false;
		column.SizeChanged += delegate(object _, SizeChangedEventArgs e)
		{
			if (e.WidthChanged)
			{
				Fit();
			}
		};
		line.SizeChanged += delegate
		{
			Released();
		};
		void Fit()
		{
			if (Released())
			{
				return;
			}
			double width = column.ActualWidth;
			if (width <= 1.0)
			{
				return;
			}
			FormattedText formatted = new FormattedText(line.Text, CultureInfo.CurrentUICulture, line.FlowDirection, new Typeface(line.FontFamily, line.FontStyle, line.FontWeight, line.FontStretch), line.FontSize, System.Windows.Media.Brushes.White, VisualTreeHelper.GetDpi(line).PixelsPerDip);
			bool fits = formatted.WidthIncludingTrailingWhitespace <= width - 4.0;
			line.Visibility = (fits ? Visibility.Visible : Visibility.Collapsed);
			row.MinHeight = (fits ? Look.RowMinHeightWithSubtitle : Look.RowMinHeight) - 2.0 * Look.RowPaddingY;
			if (fits)
			{
				DropFittedInfo(heading);
			}
			else
			{
				TitleInfo(heading, line.Text, fitted: true);
			}
		}
		bool Released()
		{
			if (!released && (line.Text != expected || line.Tag is NoteTag))
			{
				released = true;
				line.TextWrapping = TextWrapping.Wrap;
				if (line.Tag is not NoteTag)
				{
					line.Visibility = Visibility.Visible;
				}
				DropFittedInfo(heading);
				row.MinHeight = Look.RowMinHeightWithSubtitle - 2.0 * Look.RowPaddingY;
			}
			return released;
		}
	}

	// The first sentence of a description, or the whole text when it is one sentence (or has no
	// sentence marks, as in Thai). Very short first sentences ("E.g.") are skipped past.
	internal static string FirstSentence(string text)
	{
		int from = 0;
		while (from < text.Length)
		{
			int num = text.IndexOfAny(SentenceEnds, from);
			if (num < 0 || num >= text.Length - 1)
			{
				return text;
			}
			bool cjk = text[num] == '。' || text[num] == '！' || text[num] == '？';
			int letters = 0;
			while (num - letters - 1 >= 0 && char.IsLetter(text[num - letters - 1]))
			{
				letters++;
			}
			// "z. B.", "т. е.", "e.g." end in one- or two-letter words: abbreviations, not sentence ends.
			bool abbreviation = !cjk && letters > 0 && letters <= 2;
			if ((cjk || char.IsWhiteSpace(text[num + 1])) && num + 1 >= 24 && !abbreviation)
			{
				return text.Substring(0, num + 1).TrimEnd();
			}
			from = num + 1;
		}
		return text;
	}

	private static readonly char[] SentenceEnds = new char[6] { '.', '!', '?', '。', '！', '？' };

	private static void FullTextTip(FrameworkElement owner, string full)
	{
		if (owner.ToolTip != null)
		{
			return;
		}
		owner.ToolTip = new TextBlock
		{
			Text = full,
			TextWrapping = TextWrapping.Wrap,
			MaxWidth = 360.0
		};
		ToolTipService.SetInitialShowDelay(owner, 450);
		// Stays until the pointer leaves or Ctrl dismisses it (WCAG 1.4.13: persistent).
		ToolTipService.SetShowDuration(owner, int.MaxValue);
	}

	// Keeps a wrapped text block to at most `lines` lines: past that it ends in "…" at a word break.
	// When the text is shortened (here, or already by FirstSentence: `shortened`), an (i) follows it
	// that opens the whole text, which also shows on hover. (WPF's own trimming under a MaxHeight
	// drops to one line when the text runs to three, so the text is fitted here, again whenever the
	// width changes.)
	private static void ClampLines(TextBlock block, string text, int lines, FrameworkElement owner, string full, bool shortened = false)
	{
		double fitted = -1.0;
		FrameworkElement? info = null;
		ShowSubtitle(block, text, shortened ? Info() : null);
		string expected = block.Text;
		bool released = false;
		block.SizeChanged += delegate(object _, SizeChangedEventArgs e)
		{
			double width = block.ActualWidth;
			if (!released && e.WidthChanged && !(width <= 1.0) && !(Math.Abs(width - fitted) < 0.5))
			{
				if (block.Text != expected || block.Tag is NoteTag)
				{
					// The page put its own text here (a status line, RowNote): it is the page's from
					// now on and is never cut or replaced.
					released = true;
					return;
				}
				fitted = width;
				string shown = Fit(width);
				bool cut = shown.Length < text.Length;
				ShowSubtitle(block, shown, (shortened || cut) ? Info() : null);
				expected = block.Text;
				if (cut)
				{
					FullTextTip(owner, full);
				}
			}
		};
		FrameworkElement Info()
		{
			return info ?? (info = InfoButton(full));
		}
		string Fit(double width)
		{
			if (Count(text, width) <= lines)
			{
				return text;
			}
			int lo = 1;
			int hi = text.Length - 1;
			while (lo < hi)
			{
				int mid = (lo + hi + 1) / 2;
				if (Count(Cut(mid), width) <= lines)
				{
					lo = mid;
				}
				else
				{
					hi = mid - 1;
				}
			}
			int space = text.LastIndexOf(' ', Math.Max(0, lo - 1));
			return Cut((space > lo * 2 / 3) ? space : lo);
		}
		string Cut(int length)
		{
			return text.Substring(0, length).TrimEnd(' ', ',', ';', ':', '—', '–', '-') + "…";
		}
		int Count(string candidate, double width)
		{
			// " WW" holds room on the last line for the (i) that may follow the text.
			FormattedText formatted = new FormattedText(candidate + " WW", CultureInfo.CurrentUICulture, block.FlowDirection, new Typeface(block.FontFamily, block.FontStyle, block.FontWeight, block.FontStretch), block.FontSize, System.Windows.Media.Brushes.White, null, TextFormattingMode.Display, 1.25)
			{
				// A little narrower than the block, so rounding when it draws never adds a line.
				MaxTextWidth = Math.Max(1.0, width - 4.0),
				LineHeight = block.LineHeight
			};
			return (int)Math.Round(formatted.Height / block.LineHeight);
		}
	}

	// A subtitle's text, followed by the (i) when there is more to read.
	private static void ShowSubtitle(TextBlock block, string text, FrameworkElement? info)
	{
		block.Inlines.Clear();
		block.Inlines.Add(new Run(text));
		if (info != null)
		{
			if (info.Parent is InlineUIContainer previous)
			{
				previous.Child = null;
			}
			// A no-break space: the (i) wraps with the last word instead of alone on a line.
			block.Inlines.Add(new Run(" "));
			block.Inlines.Add(new InlineUIContainer(info)
			{
				BaselineAlignment = BaselineAlignment.Center
			});
		}
	}

	// A 16 px (i): tertiary, secondary on hover. A click (or Enter) opens a 280 px popover with the
	// whole text; Esc or a click outside closes it. RowShell puts one after any shortened subtitle.
	internal static FrameworkElement InfoButton(string fullText)
	{
		Ellipse ring = new Ellipse
		{
			Stroke = Look.TextTertiary,
			StrokeThickness = 1.2,
			Margin = new Thickness(1.5)
		};
		System.Windows.Shapes.Path stem = new System.Windows.Shapes.Path
		{
			Data = Geometry.Parse("M 8,7.2 L 8,11.4 M 8,4.9 L 8,5.0"),
			Stroke = Look.TextTertiary,
			StrokeThickness = 1.5,
			StrokeStartLineCap = PenLineCap.Round,
			StrokeEndLineCap = PenLineCap.Round
		};
		// The glyph is 16 px; the target round it is 24 (WCAG 2.5.8). The negative margin keeps the line's
		// layout as it was with a 16 px box. A real button, so it is in the tab order, answers Enter and
		// Space, and is announced (4.1.2) as "More information" with the text as its help.
		Button button = new Button
		{
			Width = 24.0,
			Height = 24.0,
			Margin = new Thickness(-4.0),
			Background = System.Windows.Media.Brushes.Transparent,
			BorderThickness = new Thickness(0.0),
			Cursor = Cursors.Hand,
			Focusable = true,
			FocusVisualStyle = FocusRingStyle(12.0),
			SnapsToDevicePixels = true,
			Template = BareButtonTemplate(),
			HorizontalContentAlignment = HorizontalAlignment.Center,
			VerticalContentAlignment = VerticalAlignment.Center,
			Content = new Grid
			{
				Width = 16.0,
				Height = 16.0,
				Children =
				{
					(UIElement)ring,
					(UIElement)stem
				}
			}
		};
		AutomationProperties.SetName(button, Loc.T("More information"));
		AutomationProperties.SetHelpText(button, fullText);
		Popup? popover = null;
		long closedAt = 0L;
		button.MouseEnter += delegate
		{
			Paint(Look.TextSecondary);
		};
		button.MouseLeave += delegate
		{
			Paint(Look.TextTertiary);
		};
		button.Click += delegate
		{
			Toggle();
		};
		return button;
		void Paint(System.Windows.Media.Brush brush)
		{
			ring.Stroke = brush;
			stem.Stroke = brush;
		}
		void Toggle()
		{
			if (popover != null && popover.IsOpen)
			{
				popover.IsOpen = false;
				return;
			}
			// The click that closed it (outside, on this button) must not open it again.
			if (Environment.TickCount64 - closedAt < 250)
			{
				return;
			}
			TextBlock body = new TextBlock
			{
				Text = fullText,
				TextWrapping = TextWrapping.Wrap
			};
			Look.Text(body, Look.CaptionSize, FontWeights.Normal, Text, 16.0);
			Border card = new Border
			{
				Width = 280.0,
				Background = Look.CardFill,
				BorderBrush = Look.MenuBorder,
				BorderThickness = new Thickness(1.0),
				CornerRadius = new CornerRadius(Look.CardRadius),
				Padding = new Thickness(12.0),
				Margin = new Thickness(12.0, 4.0, 12.0, 16.0),
				Focusable = true,
				FocusVisualStyle = null,
				Effect = new DropShadowEffect
				{
					BlurRadius = 14.0,
					ShadowDepth = 3.0,
					Direction = 270.0,
					Opacity = 0.45,
					Color = Colors.Black
				},
				Child = body
			};
			TextOptions.SetTextFormattingMode(card, TextFormattingMode.Display);
			popover = new Popup
			{
				Child = card,
				PlacementTarget = button,
				Placement = PlacementMode.Bottom,
				HorizontalOffset = -24.0,
				StaysOpen = false,
				AllowsTransparency = true,
				PopupAnimation = (SmoothScroll.ReduceMotion ? PopupAnimation.None : PopupAnimation.Fade)
			};
			card.KeyDown += delegate(object _, KeyEventArgs e)
			{
				if (e.Key == Key.Escape)
				{
					e.Handled = true;
					popover.IsOpen = false;
					button.Focus();
				}
			};
			popover.Opened += delegate
			{
				card.Focus();
			};
			popover.Closed += delegate
			{
				closedAt = Environment.TickCount64;
			};
			popover.IsOpen = true;
		}
	}

	private static void StackWhenNarrow(Grid grid, FrameworkElement text, UIElement control)
	{
		bool stacked = false;
		FrameworkElement element = control as FrameworkElement;
		HorizontalAlignment alignment = element?.HorizontalAlignment ?? HorizontalAlignment.Stretch;
		Thickness margin = element?.Margin ?? default(Thickness);
		(FrameworkElement Part, double Width)[] shrinkers = ((element == null) ? Array.Empty<(FrameworkElement, double)>() : (from e in Shrinkers(element)
			select (Part: e, Width: e.Width)).ToArray());
		grid.SizeChanged += delegate(object _, SizeChangedEventArgs e)
		{
			if (e.WidthChanged && !(grid.ActualWidth <= 0.0))
			{
				// The control keeps the right column; only a row too narrow for it and the text
				// (a small window) moves it under the text, left-aligned.
				bool flag = grid.ActualWidth < DesignedWidth() + Look.RowControlGap + RowTextMinWidth;
				(FrameworkElement, double)[] array = shrinkers;
				for (int i = 0; i < array.Length; i++)
				{
					(FrameworkElement, double) tuple = array[i];
					FrameworkElement item = tuple.Item1;
					double item2 = tuple.Item2;
					// Stacked, a field takes the row's width up to its MaxWidth (280 px for text).
					double grown = (double.IsInfinity(item.MaxWidth) ? item2 : Math.Max(item2, item.MaxWidth));
					item.Width = (flag ? Math.Min(grown, grid.ActualWidth - margin.Left - margin.Right) : item2);
				}
				if (flag != stacked)
				{
					stacked = flag;
					int columns = grid.ColumnDefinitions.Count;
					Grid.SetRow(control, flag ? 1 : 0);
					Grid.SetColumn(control, (!flag) ? Math.Max(0, columns - 1) : 0);
					Grid.SetColumnSpan(control, (!flag) ? 1 : Math.Max(1, columns));
					Grid.SetColumnSpan(text, (!flag) ? 1 : Math.Max(1, columns));
					if (element != null)
					{
						element.HorizontalAlignment = ((!flag) ? alignment : HorizontalAlignment.Left);
						element.Margin = (flag ? new Thickness(margin.Left, margin.Top + 8.0, margin.Right, margin.Bottom) : margin);
					}
				}
			}
		};
		double DesignedWidth()
		{
			if (shrinkers.Length != 0 && shrinkers[0].Part == element)
			{
				return shrinkers[0].Width;
			}
			(FrameworkElement, double)[] array2 = shrinkers;
			for (int j = 0; j < array2.Length; j++)
			{
				(FrameworkElement, double) tuple2 = array2[j];
				FrameworkElement item3 = tuple2.Item1;
				double item4 = tuple2.Item2;
				item3.Width = item4;
			}
			control.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
			return control.DesiredSize.Width;
		}
	}

	private static Grid Footer(TextBlock hint, FrameworkElement button)
	{
		Grid obj = new Grid
		{
			Margin = new Thickness(16.0, 10.0, 16.0, 12.0),
			ColumnDefinitions = 
			{
				new ColumnDefinition
				{
					Width = new GridLength(1.0, GridUnitType.Star)
				},
				new ColumnDefinition
				{
					Width = GridLength.Auto
				}
			},
			RowDefinitions = 
			{
				new RowDefinition
				{
					Height = GridLength.Auto
				},
				new RowDefinition
				{
					Height = GridLength.Auto
				}
			}
		};
		hint.TextWrapping = TextWrapping.Wrap;
		hint.VerticalAlignment = VerticalAlignment.Center;
		hint.Margin = new Thickness(0.0, 0.0, 12.0, 0.0);
		obj.Children.Add(hint);
		obj.Children.Add(button);
		bool? stacked = null;
		obj.SizeChanged += delegate(object _, SizeChangedEventArgs e)
		{
			bool flag = e.NewSize.Width < 440.0;
			if (flag != stacked)
			{
				stacked = flag;
				Grid.SetColumnSpan(hint, (!flag) ? 1 : 2);
				hint.Margin = new Thickness(0.0, 0.0, (!flag) ? 12 : 0, 0.0);
				Grid.SetRow(button, flag ? 1 : 0);
				Grid.SetColumn(button, (!flag) ? 1 : 0);
				button.HorizontalAlignment = ((!flag) ? HorizontalAlignment.Stretch : HorizontalAlignment.Left);
				button.Margin = new Thickness(0.0, flag ? 10 : 0, 0.0, 0.0);
			}
		};
		Grid.SetColumn(button, 1);
		return obj;
	}

	[IteratorStateMachine(typeof(_003CShrinkers_003Ed__106))]
	private static IEnumerable<FrameworkElement> Shrinkers(FrameworkElement root)
	{
		//yield-return decompiler failed: Unexpected instruction in Iterator.Dispose()
		return new _003CShrinkers_003Ed__106(-2)
		{
			_003C_003E3__root = root
		};
	}

	private static void Applies(FrameworkElement? row, bool applies)
	{
		// A setting that does nothing right now is hidden, not dimmed (the owner's choice); its card and
		// group title go too when nothing in the card applies. Dimming at 40 % is kept for controls
		// disabled for other reasons.
		if (row != null)
		{
			row.IsEnabled = applies;
			row.Opacity = 1.0;
			if (row is Border { Child: StackPanel cardRows } wholeCard && wholeCard.Background == GroupFill)
			{
				// A whole card switched off: remember it, so tidying its rows never brings it back.
				wholeCard.Tag = (applies ? null : CardOffTag);
				RefreshGroup(cardRows, wholeCard);
				return;
			}
			row.Visibility = (applies ? Visibility.Visible : Visibility.Collapsed);
			if (row.Parent is StackPanel rows && rows.Parent is Border card)
			{
				RefreshGroup(rows, card);
			}
		}
	}

	// A row whose setting only means something while another is on: still there, but quiet, drawn as
	// RowShell draws a disabled row (tertiary title, the control at DisabledOpacity; a switch dims
	// itself), so colour swatches don't stay in full colour.
	private static void Quiet(Grid row, bool on)
	{
		row.IsEnabled = on;
		row.Opacity = 1.0;
		if (row.Children.Count > 0 && row.Children[0] is StackPanel text)
		{
			TextBlock[] lines = text.Children.OfType<TextBlock>().ToArray();
			for (int i = 0; i < lines.Length; i++)
			{
				lines[i].Foreground = (on ? ((i == 0) ? Text : Muted) : Look.TextDisabled);
			}
		}
		if (row.Children.Count > 1 && !(row.Children[1] is ToggleSwitch))
		{
			row.Children[1].Opacity = (on ? 1.0 : Look.DisabledOpacity);
		}
	}

	private const string CardOffTag = "card-off";

	private const string SeparatorTag = "separator";

	private static void RefreshGroup(StackPanel rows, Border card)
	{
		bool anyShown = false;
		Border? separator = null;
		foreach (UIElement child in rows.Children)
		{
			if (child is Border { Tag: SeparatorTag } line)
			{
				separator = line;
				line.Visibility = Visibility.Collapsed;
				continue;
			}
			bool shown = child.Visibility == Visibility.Visible;
			if (shown && anyShown && separator != null)
			{
				separator.Visibility = Visibility.Visible;
			}
			anyShown |= shown;
			separator = null;
		}
		card.Visibility = ((anyShown && !(card.Tag is CardOffTag)) ? Visibility.Visible : Visibility.Collapsed);
		if (card.Parent is Panel page)
		{
			int num = page.Children.IndexOf(card);
			if (num > 0 && page.Children[num - 1] is TextBlock { Tag: SectionTag } heading)
			{
				heading.Visibility = card.Visibility;
			}
			if (num >= 0 && num + 1 < page.Children.Count && page.Children[num + 1] is TextBlock { Tag: CardNoteTag } note)
			{
				note.Visibility = card.Visibility;
			}
		}
	}

	private static Border StatusChip(string text, bool ok)
	{
		// macOS status: a 6 px dot and plain text, no pill.
		Ellipse element = new Ellipse
		{
			Width = 6.0,
			Height = 6.0,
			Margin = new Thickness(0.0, 0.0, 6.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center,
			Fill = (ok ? Look.Green : Look.Red)
		};
		TextBlock textBlock = Label(text, Muted, Look.ControlTextSize, null);
		Look.Text(textBlock, Look.ControlTextSize, FontWeights.Normal, Muted, 18.0);
		textBlock.TextWrapping = TextWrapping.NoWrap;
		textBlock.VerticalAlignment = VerticalAlignment.Center;
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		stackPanel.Children.Add(element);
		stackPanel.Children.Add(textBlock);
		return new Border
		{
			Background = System.Windows.Media.Brushes.Transparent,
			VerticalAlignment = VerticalAlignment.Center,
			Child = stackPanel
		};
	}

	private static Grid Row(string title, string description, bool isOn, Func<bool, bool> apply, bool enabled = true)
	{
		ToggleSwitch toggle = new ToggleSwitch(isOn)
		{
			VerticalAlignment = VerticalAlignment.Center,
			IsEnabled = enabled
		};
		toggle.Toggled += delegate(bool on)
		{
			bool flag = apply(on);
			if (flag != on)
			{
				toggle.Set(flag, animate: true);
			}
		};
		return RowShell(title, description, toggle, enabled);
	}

	private static bool SelectChoice(DependencyObject row, string key)
	{
		foreach (DependencyObject item in LogicalTreeHelper.GetChildren(row).OfType<DependencyObject>())
		{
			if (item is ToggleButton { Tag: string tag } toggleButton && tag == key)
			{
				toggleButton.IsChecked = true;
				return true;
			}
			if (item is ComboBox comboBox && comboBox.Items.OfType<ComboBoxItem>().Any((ComboBoxItem i) => i.Tag is string t && t == key))
			{
				Select(comboBox, key);
				return true;
			}
			if (SelectChoice(item, key))
			{
				return true;
			}
		}
		return false;
	}

	private static Grid ChoiceRow(string title, string description, IReadOnlyList<(string Key, string Label)> options, string current, Action<string> apply, double maxWidth = 300.0)
	{
		// A segmented control holds at most four equal segments on one line; more options, or labels
		// too long to fit, become a pop-up menu, as in macOS, instead of wrapping into a second row.
		// Segments stay short, as in System Settings: past 300 px (long labels, a long translation) the
		// choice is a pop-up.
		double room = Math.Min(maxWidth, 300.0);
		if (options.Count > 4 || SegmentsWidth(options) > room)
		{
			return SelectRow(title, description, options.Select<(string, string), (string, string)>(((string Key, string Label) o) => (o.Key, Loc.T(o.Label))).ToArray(), current, apply);
		}
		return RowShell(title, description, Segments(options, current, apply, maxWidth));
	}

	// The width of a segmented control: equal segments as wide as the longest label (in its selected,
	// medium weight) plus 10 px a side, inside the track's 2 px.
	private static double SegmentsWidth(IReadOnlyList<(string Key, string Label)> options)
	{
		double widest = 0.0;
		foreach (var option in options)
		{
			widest = Math.Max(widest, TextWidth(Loc.T(option.Label), Look.ControlTextSize, FontWeights.Medium));
		}
		return (double)options.Count * (widest + 20.0) + 4.0;
	}

	private static double TextWidth(string text, double size, FontWeight weight)
	{
		// Measured as the window draws text (Display mode rounds each glyph's advance), plus a little
		// room for the rounding at fractional scales.
		FormattedText formatted = new FormattedText(text, CultureInfo.CurrentUICulture, System.Windows.FlowDirection.LeftToRight, new Typeface(Font, FontStyles.Normal, weight, FontStretches.Normal), size, System.Windows.Media.Brushes.White, null, TextFormattingMode.Display, 1.25);
		return Math.Ceiling(formatted.WidthIncludingTrailingWhitespace * 1.04) + 2.0;
	}

	private static Border Segments(IReadOnlyList<(string Key, string Label)> options, string current, Action<string> apply, double maxWidth = 300.0)
	{
		UniformGrid strip = new UniformGrid
		{
			Rows = 1,
			VerticalAlignment = VerticalAlignment.Center
		};
		List<ToggleButton> buttons = new List<ToggleButton>();
		foreach (var option in options)
		{
			string item = option.Key;
			string item2 = option.Label;
			ToggleButton toggleButton = new ToggleButton
			{
				Content = Loc.T(item2),
				IsChecked = (item == current),
				Tag = item,
				Height = Look.ControlHeight - 4.0,
				Padding = new Thickness(10.0, 0.0, 10.0, 0.0),
				Margin = new Thickness(0.0),
				FontFamily = Font,
				FontSize = Look.ControlTextSize,
				Cursor = Cursors.Hand,
				FocusVisualStyle = FocusRingStyle(Look.ControlRadius),
				Template = SegmentTemplate()
			};
			toggleButton.Checked += delegate(object s, RoutedEventArgs _)
			{
				ToggleButton toggleButton2 = (ToggleButton)s;
				foreach (ToggleButton item3 in buttons)
				{
					if (item3 != toggleButton2)
					{
						item3.IsChecked = false;
					}
				}
				apply((string)toggleButton2.Tag);
			};
			toggleButton.Unchecked += delegate(object s, RoutedEventArgs _)
			{
				if (buttons.All((ToggleButton b) => b.IsChecked != true))
				{
					((ToggleButton)s).IsChecked = true;
				}
			};
			// As in macOS, the arrow keys move the choice along the segments (Space picks the focused one).
			toggleButton.KeyDown += delegate(object s, KeyEventArgs e)
			{
				int step = e.Key switch
				{
					Key.Left => -1,
					Key.Right => 1,
					_ => 0
				};
				if (step == 0)
				{
					return;
				}
				if (((FrameworkElement)s).FlowDirection == System.Windows.FlowDirection.RightToLeft)
				{
					step = -step;
				}
				int at = buttons.IndexOf((ToggleButton)s) + step;
				if (at >= 0 && at < buttons.Count)
				{
					buttons[at].IsChecked = true;
					buttons[at].Focus();
				}
				e.Handled = true;
			};
			buttons.Add(toggleButton);
			strip.Children.Add(toggleButton);
		}
		Border track = new Border
		{
			Background = Look.SegmentTrack,
			CornerRadius = new CornerRadius(Look.ControlRadius),
			Padding = new Thickness(2.0),
			Height = Look.ControlHeight,
			Child = strip,
			VerticalAlignment = VerticalAlignment.Center,
			HorizontalAlignment = HorizontalAlignment.Right
		};
		track.IsEnabledChanged += delegate
		{
			track.Opacity = (track.IsEnabled ? 1.0 : Look.DisabledOpacity);
		};
		return track;
	}

	private static ControlTemplate? _segmentTemplate;

	private static ControlTemplate SegmentTemplate()
	{
		// macOS segment: the chosen one is a raised thumb (inset 2 px, a light grey with a soft shadow)
		// with medium text; the others are plain text on the track.
		if (_segmentTemplate != null)
		{
			return _segmentTemplate;
		}
		FrameworkElementFactory root = new FrameworkElementFactory(typeof(Grid));
		FrameworkElementFactory thumb = new FrameworkElementFactory(typeof(Border), "thumb");
		thumb.SetValue(Border.CornerRadiusProperty, new CornerRadius(Look.ControlRadius - 2.0));
		thumb.SetValue(Border.BackgroundProperty, System.Windows.Media.Brushes.Transparent);
		thumb.SetValue(Border.BorderBrushProperty, System.Windows.Media.Brushes.Transparent);
		thumb.SetValue(Border.BorderThicknessProperty, new Thickness(1.0));
		root.AppendChild(thumb);
		FrameworkElementFactory hover = new FrameworkElementFactory(typeof(Border), "hover");
		hover.SetValue(Border.CornerRadiusProperty, new CornerRadius(Look.ControlRadius - 2.0));
		hover.SetValue(Border.BackgroundProperty, System.Windows.Media.Brushes.Transparent);
		root.AppendChild(hover);
		FrameworkElementFactory content = new FrameworkElementFactory(typeof(ContentPresenter), "content");
		content.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
		content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
		content.SetValue(FrameworkElement.MarginProperty, new TemplateBindingExtension(Control.PaddingProperty));
		content.SetValue(TextElement.ForegroundProperty, Text);
		content.SetValue(TextElement.FontWeightProperty, FontWeights.Normal);
		root.AppendChild(content);
		ControlTemplate obj = new ControlTemplate(typeof(ToggleButton))
		{
			VisualTree = root
		};
		MultiTrigger item = new MultiTrigger
		{
			Conditions =
			{
				new System.Windows.Condition(ToggleButton.IsCheckedProperty, false),
				new System.Windows.Condition(UIElement.IsMouseOverProperty, true)
			},
			Setters = { (SetterBase)new Setter(Border.BackgroundProperty, Look.RowHover, "hover") }
		};
		obj.Triggers.Add(item);
		Trigger trigger = new Trigger
		{
			Property = ToggleButton.IsCheckedProperty,
			Value = true
		};
		DropShadowEffect shadow = new DropShadowEffect
		{
			BlurRadius = 3.0,
			ShadowDepth = 1.0,
			Direction = 270.0,
			Opacity = 0.3,
			Color = Colors.Black
		};
		shadow.Freeze();
		trigger.Setters.Add(new Setter(Border.BackgroundProperty, SegmentOn, "thumb"));
		trigger.Setters.Add(new Setter(Border.BorderBrushProperty, Look.SegmentThumbEdge, "thumb"));
		trigger.Setters.Add(new Setter(UIElement.EffectProperty, shadow, "thumb"));
		trigger.Setters.Add(new Setter(TextElement.FontWeightProperty, FontWeights.Medium, "content"));
		obj.Triggers.Add(trigger);
		obj.Seal();
		_segmentTemplate = obj;
		return obj;
	}

	private static readonly Dictionary<double, Style> FocusRings = new Dictionary<double, Style>();

	// The keyboard focus ring (spec: 3 px of #0A84FF at 50 %) drawn just outside a control with the
	// given corner radius. WPF shows focus visuals only after keyboard navigation, as macOS does.
	internal static Style FocusRingStyle(double radius)
	{
		if (FocusRings.TryGetValue(radius, out Style? style))
		{
			return style;
		}
		FrameworkElementFactory ring = new FrameworkElementFactory(typeof(Border));
		ring.SetValue(Border.BorderBrushProperty, Look.FocusRing);
		ring.SetValue(Border.BorderThicknessProperty, new Thickness(3.0));
		ring.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius + 3.0));
		ring.SetValue(FrameworkElement.MarginProperty, new Thickness(-3.0));
		ring.SetValue(UIElement.SnapsToDevicePixelsProperty, true);
		style = new Style(typeof(Control));
		style.Setters.Add(new Setter(Control.TemplateProperty, new ControlTemplate(typeof(Control))
		{
			VisualTree = ring
		}));
		style.Seal();
		FocusRings[radius] = style;
		return style;
	}

	private static ComboBox DarkCombo(IReadOnlyList<(string Key, string Label)> options, string current, double width)
	{
		ComboBox comboBox = PopUpButton(options);
		if (width > 0.0)
		{
			comboBox.Width = width;
		}
		Select(comboBox, current);
		return comboBox;
	}

	// A macOS pop-up button: 26 px, the choice and a ⌃⌄ glyph, as wide as its longest choice
	// (96 to 220 px); its menu lists the choices with a check by the current one.
	private static double PopUpWidth(IReadOnlyList<(string Key, string Label)> options)
	{
		double widest = 0.0;
		foreach (var option in options)
		{
			widest = Math.Max(widest, TextWidth(option.Label, Look.ControlTextSize, FontWeights.Normal));
		}
		return Math.Clamp(widest + 10.0 + 26.0 + 2.0, 96.0, 220.0);
	}

	private static ComboBoxItem PopUpItem(string tag, string content)
	{
		return new ComboBoxItem
		{
			Content = content,
			Tag = tag,
			FontFamily = Font,
			FontSize = Look.ControlTextSize,
			Background = System.Windows.Media.Brushes.Transparent,
			Padding = new Thickness(4.0, 3.0, 12.0, 3.0),
			Template = DarkComboItemTemplate()
		};
	}

	private static bool _repopulating;

	// Refills a pop-up (a SelectRow's, or PopUpButton's) after its choices load later, keeping its
	// look and resizing it to the new longest choice. It selects `current` (or the first choice)
	// without calling the row's apply.
	private static void SetPopUpOptions(ComboBox box, IReadOnlyList<(string Key, string Label)> options, string current)
	{
		_repopulating = true;
		try
		{
			box.Items.Clear();
			foreach (var (tag, content) in options)
			{
				box.Items.Add(PopUpItem(tag, content));
			}
			box.Width = PopUpWidth(options);
			Select(box, current);
			box.Tag = Selected(box);
		}
		finally
		{
			_repopulating = false;
		}
	}

	private static ComboBox PopUpButton(IReadOnlyList<(string Key, string Label)> options)
	{
		ComboBox comboBox = new ComboBox
		{
			Width = PopUpWidth(options),
			Height = Look.ControlHeight,
			FontFamily = Font,
			FontSize = Look.ControlTextSize,
			Foreground = Text,
			Background = ControlFill,
			BorderBrush = System.Windows.Media.Brushes.Transparent,
			VerticalAlignment = VerticalAlignment.Center,
			HorizontalAlignment = HorizontalAlignment.Right,
			Cursor = Cursors.Hand,
			FocusVisualStyle = FocusRingStyle(Look.ControlRadius),
			Template = DarkComboTemplate(),
			MaxDropDownHeight = 360.0
		};
		foreach (var (tag, content) in options)
		{
			comboBox.Items.Add(PopUpItem(tag, content));
		}
		comboBox.IsEnabledChanged += delegate
		{
			comboBox.Opacity = (comboBox.IsEnabled ? 1.0 : Look.DisabledOpacity);
		};
		return comboBox;
	}

	private static string Selected(ComboBox box)
	{
		if (!(box.SelectedItem is ComboBoxItem { Tag: string tag }))
		{
			return "";
		}
		return tag;
	}

	private static void Select(ComboBox box, string key)
	{
		for (int i = 0; i < box.Items.Count; i++)
		{
			if (box.Items[i] is ComboBoxItem { Tag: string tag } && tag == key)
			{
				box.SelectedIndex = i;
				return;
			}
		}
		if (box.SelectedIndex < 0 && box.Items.Count > 0)
		{
			box.SelectedIndex = 0;
		}
	}

	private static Grid SelectRow(string title, string description, IReadOnlyList<(string Key, string Label)> options, string current, Action<string> apply)
	{
		// The pop-up's Tag holds the applied key, so SetPopUpOptions can refill it without applying.
		ComboBox box = PopUpButton(options);
		box.SelectedIndex = Math.Max(0, options.ToList().FindIndex(((string Key, string Label) o) => o.Key == current));
		box.Tag = current;
		box.SelectionChanged += delegate
		{
			if (!_repopulating && box.SelectedItem is ComboBoxItem { Tag: string tag2 } && tag2 != (box.Tag as string))
			{
				box.Tag = tag2;
				apply(tag2);
			}
		};
		return RowShell(title, description, box);
	}

	private static ControlTemplate DarkComboTemplate()
	{
		FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(Grid));
		FrameworkElementFactory frameworkElementFactory2 = new FrameworkElementFactory(typeof(Border));
		frameworkElementFactory2.SetValue(Border.CornerRadiusProperty, new CornerRadius(Look.ControlRadius));
		frameworkElementFactory2.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
		frameworkElementFactory2.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
		frameworkElementFactory2.SetValue(Border.BorderThicknessProperty, new Thickness(0.0));
		frameworkElementFactory2.SetValue(Border.PaddingProperty, new Thickness(10.0, 0.0, 26.0, 0.0));
		// The choices are text: shown in a text block so a long one ends in "…" at the 220 px cap.
		FrameworkElementFactory frameworkElementFactory3 = new FrameworkElementFactory(typeof(TextBlock));
		frameworkElementFactory3.SetValue(TextBlock.TextProperty, new Binding("SelectionBoxItem")
		{
			RelativeSource = RelativeSource.TemplatedParent
		});
		frameworkElementFactory3.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
		frameworkElementFactory3.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
		frameworkElementFactory2.AppendChild(frameworkElementFactory3);
		frameworkElementFactory.AppendChild(frameworkElementFactory2);
		FrameworkElementFactory hover = new FrameworkElementFactory(typeof(Border), "hover");
		hover.SetValue(Border.CornerRadiusProperty, new CornerRadius(Look.ControlRadius));
		hover.SetValue(Border.BackgroundProperty, System.Windows.Media.Brushes.Transparent);
		hover.SetValue(UIElement.IsHitTestVisibleProperty, false);
		frameworkElementFactory.AppendChild(hover);
		frameworkElementFactory.AppendChild(UpDownFactory());
		FrameworkElementFactory frameworkElementFactory4 = new FrameworkElementFactory(typeof(ToggleButton));
		frameworkElementFactory4.SetValue(Control.BackgroundProperty, System.Windows.Media.Brushes.Transparent);
		frameworkElementFactory4.SetValue(Control.BorderThicknessProperty, new Thickness(0.0));
		frameworkElementFactory4.SetValue(FrameworkElement.CursorProperty, Cursors.Hand);
		frameworkElementFactory4.SetValue(ToggleButton.IsCheckedProperty, new Binding("IsDropDownOpen")
		{
			RelativeSource = RelativeSource.TemplatedParent,
			Mode = BindingMode.TwoWay
		});
		frameworkElementFactory4.SetValue(Control.TemplateProperty, TransparentToggleTemplate());
		frameworkElementFactory.AppendChild(frameworkElementFactory4);
		FrameworkElementFactory frameworkElementFactory5 = new FrameworkElementFactory(typeof(Popup));
		frameworkElementFactory5.SetValue(Popup.IsOpenProperty, new Binding("IsDropDownOpen")
		{
			RelativeSource = RelativeSource.TemplatedParent
		});
		frameworkElementFactory5.SetValue(Popup.PlacementProperty, PlacementMode.Bottom);
		frameworkElementFactory5.SetValue(Popup.AllowsTransparencyProperty, true);
		frameworkElementFactory5.SetValue(Popup.StaysOpenProperty, false);
		frameworkElementFactory5.SetValue(Popup.PopupAnimationProperty, PopupAnimation.Fade);
		// The menu: macOS's dark menu, a hairline edge, 7 px corners and a soft shadow.
		FrameworkElementFactory frameworkElementFactory6 = new FrameworkElementFactory(typeof(Border));
		frameworkElementFactory6.SetValue(Border.BackgroundProperty, Look.MenuFill);
		frameworkElementFactory6.SetValue(Border.BorderBrushProperty, Look.MenuBorder);
		frameworkElementFactory6.SetValue(Border.BorderThicknessProperty, new Thickness(1.0));
		frameworkElementFactory6.SetValue(Border.CornerRadiusProperty, new CornerRadius(7.0));
		frameworkElementFactory6.SetValue(FrameworkElement.MarginProperty, new Thickness(8.0, 4.0, 8.0, 12.0));
		frameworkElementFactory6.SetValue(FrameworkElement.MinWidthProperty, new TemplateBindingExtension(FrameworkElement.ActualWidthProperty));
		frameworkElementFactory6.SetValue(FrameworkElement.MaxHeightProperty, new TemplateBindingExtension(ComboBox.MaxDropDownHeightProperty));
		DropShadowEffect menuShadow = new DropShadowEffect
		{
			BlurRadius = 12.0,
			ShadowDepth = 3.0,
			Direction = 270.0,
			Opacity = 0.45,
			Color = Colors.Black
		};
		menuShadow.Freeze();
		frameworkElementFactory6.SetValue(UIElement.EffectProperty, menuShadow);
		FrameworkElementFactory frameworkElementFactory7 = new FrameworkElementFactory(typeof(ScrollViewer));
		frameworkElementFactory7.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Auto);
		frameworkElementFactory7.SetValue(FrameworkElement.MarginProperty, new Thickness(5.0));
		FrameworkElementFactory child = new FrameworkElementFactory(typeof(ItemsPresenter));
		frameworkElementFactory7.AppendChild(child);
		frameworkElementFactory6.AppendChild(frameworkElementFactory7);
		frameworkElementFactory5.SetValue(Popup.HorizontalOffsetProperty, -8.0);
		frameworkElementFactory5.AppendChild(frameworkElementFactory6);
		frameworkElementFactory.AppendChild(frameworkElementFactory5);
		ControlTemplate template = new ControlTemplate(typeof(ComboBox))
		{
			VisualTree = frameworkElementFactory
		};
		Trigger hovered = new Trigger
		{
			Property = UIElement.IsMouseOverProperty,
			Value = true
		};
		hovered.Setters.Add(new Setter(Border.BackgroundProperty, Look.HoverOverlay, "hover"));
		template.Triggers.Add(hovered);
		return template;
	}

	// The ⌃⌄ glyph of a macOS pop-up button, at the right end.
	private static FrameworkElementFactory UpDownFactory()
	{
		FrameworkElementFactory glyph = new FrameworkElementFactory(typeof(System.Windows.Shapes.Path));
		glyph.SetValue(System.Windows.Shapes.Path.DataProperty, Geometry.Parse("M 1,4.5 L 4,1.5 L 7,4.5 M 1,8.5 L 4,11.5 L 7,8.5"));
		glyph.SetValue(Shape.StrokeProperty, Text);
		glyph.SetValue(Shape.StrokeThicknessProperty, 1.4);
		glyph.SetValue(Shape.StrokeStartLineCapProperty, PenLineCap.Round);
		glyph.SetValue(Shape.StrokeEndLineCapProperty, PenLineCap.Round);
		glyph.SetValue(Shape.StrokeLineJoinProperty, PenLineJoin.Round);
		glyph.SetValue(FrameworkElement.WidthProperty, 8.0);
		glyph.SetValue(FrameworkElement.HeightProperty, 13.0);
		glyph.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
		glyph.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
		glyph.SetValue(FrameworkElement.MarginProperty, new Thickness(0.0, 0.0, 9.0, 0.0));
		glyph.SetValue(UIElement.IsHitTestVisibleProperty, false);
		return glyph;
	}

	private static ControlTemplate TransparentToggleTemplate()
	{
		FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(Border));
		frameworkElementFactory.SetValue(Border.BackgroundProperty, System.Windows.Media.Brushes.Transparent);
		return new ControlTemplate(typeof(ToggleButton))
		{
			VisualTree = frameworkElementFactory
		};
	}

	private static ControlTemplate DarkComboItemTemplate()
	{
		// A macOS menu item: a check by the current choice; the item under the pointer (or the
		// keyboard) fills with the accent and turns white.
		FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(Border), "bg");
		frameworkElementFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(4.0));
		frameworkElementFactory.SetValue(Border.BackgroundProperty, System.Windows.Media.Brushes.Transparent);
		frameworkElementFactory.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
		FrameworkElementFactory row = new FrameworkElementFactory(typeof(DockPanel));
		FrameworkElementFactory check = new FrameworkElementFactory(typeof(System.Windows.Shapes.Path), "check");
		check.SetValue(System.Windows.Shapes.Path.DataProperty, Geometry.Parse("M 1,5 L 4,8 L 10,1.5"));
		check.SetValue(Shape.StrokeProperty, Text);
		check.SetValue(Shape.StrokeThicknessProperty, 1.6);
		check.SetValue(Shape.StrokeStartLineCapProperty, PenLineCap.Round);
		check.SetValue(Shape.StrokeEndLineCapProperty, PenLineCap.Round);
		check.SetValue(Shape.StrokeLineJoinProperty, PenLineJoin.Round);
		check.SetValue(FrameworkElement.WidthProperty, 12.0);
		check.SetValue(FrameworkElement.HeightProperty, 10.0);
		check.SetValue(FrameworkElement.MarginProperty, new Thickness(2.0, 0.0, 6.0, 0.0));
		check.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
		check.SetValue(UIElement.VisibilityProperty, Visibility.Hidden);
		check.SetValue(DockPanel.DockProperty, Dock.Left);
		row.AppendChild(check);
		FrameworkElementFactory frameworkElementFactory2 = new FrameworkElementFactory(typeof(ContentPresenter), "content");
		frameworkElementFactory2.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
		frameworkElementFactory2.SetValue(TextElement.ForegroundProperty, Text);
		row.AppendChild(frameworkElementFactory2);
		frameworkElementFactory.AppendChild(row);
		ControlTemplate obj = new ControlTemplate(typeof(ComboBoxItem))
		{
			VisualTree = frameworkElementFactory
		};
		Trigger trigger2 = new Trigger
		{
			Property = ListBoxItem.IsSelectedProperty,
			Value = true
		};
		trigger2.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "check"));
		obj.Triggers.Add(trigger2);
		Trigger trigger = new Trigger
		{
			Property = ComboBoxItem.IsHighlightedProperty,
			Value = true
		};
		trigger.Setters.Add(new Setter(Border.BackgroundProperty, Accent, "bg"));
		trigger.Setters.Add(new Setter(TextElement.ForegroundProperty, OnAccent, "content"));
		trigger.Setters.Add(new Setter(Shape.StrokeProperty, OnAccent, "check"));
		obj.Triggers.Add(trigger);
		return obj;
	}

	private static MultiTrigger AccentHoverTrigger(DependencyProperty selectedProperty, string background, string content)
	{
		return new MultiTrigger
		{
			Conditions = 
			{
				new System.Windows.Condition(selectedProperty, true),
				new System.Windows.Condition(UIElement.IsMouseOverProperty, true)
			},
			Setters = 
			{
				(SetterBase)new Setter(Border.BackgroundProperty, AccentHover, background),
				(SetterBase)new Setter(TextElement.ForegroundProperty, OnAccentHover, content)
			}
		};
	}

	private static TextBox DarkTextBox(string value, double width = 200.0)
	{
		// macOS text field: 26 px, 6 px corners, a dark well with a hairline edge; while editing, the
		// edge turns accent with a 3 px focus ring around it.
		TextBox obj = new TextBox
		{
			Text = value,
			Width = width,
			MinHeight = Look.ControlHeight,
			Background = Look.FieldBackground,
			Foreground = Text,
			BorderBrush = Look.FieldBorder,
			BorderThickness = new Thickness(1.0),
			Padding = new Thickness(7.0, 3.0, 7.0, 3.0),
			FontFamily = Font,
			FontSize = Look.ControlTextSize,
			CaretBrush = Text,
			VerticalAlignment = VerticalAlignment.Center,
			VerticalContentAlignment = VerticalAlignment.Center,
			FocusVisualStyle = null,
			Template = FieldTemplate(),
			Resources = { [(object)System.Windows.SystemColors.HighlightBrushKey] = AccentPixel }
		};
		return obj;
	}

	private static ControlTemplate? _fieldTemplate;

	private static ControlTemplate? _secretTemplate;

	// The focus ring's 120 ms fade, for a template part by name (instant with Reduce motion).
	private static Storyboard RingFade(string part, double to)
	{
		DoubleAnimation fade = new DoubleAnimation(to, new Duration(TimeSpan.FromMilliseconds(SmoothScroll.ReduceMotion ? 0.0 : 120.0)));
		Storyboard.SetTargetName(fade, part);
		Storyboard.SetTargetProperty(fade, new PropertyPath(UIElement.OpacityProperty));
		Storyboard storyboard = new Storyboard();
		storyboard.Children.Add(fade);
		return storyboard;
	}

	// The field look for a TextBox, or (password: true) a PasswordBox.
	private static ControlTemplate FieldTemplate(bool password = false)
	{
		ControlTemplate? cached = (password ? _secretTemplate : _fieldTemplate);
		if (cached != null)
		{
			return cached;
		}
		// A #1C1C1E well with a 1 px white-12 % edge and 7 px corners. Focused: a 1 px border in the
		// focus colour and a 3 px ring outside it at 45 %, fading in over 120 ms.
		FrameworkElementFactory root = new FrameworkElementFactory(typeof(Grid), "root");
		FrameworkElementFactory ring = new FrameworkElementFactory(typeof(Border), "ring");
		ring.SetValue(Border.BorderBrushProperty, Look.FieldRing);
		ring.SetValue(Border.BorderThicknessProperty, new Thickness(3.0));
		ring.SetValue(Border.CornerRadiusProperty, new CornerRadius(Look.FieldRadius + 3.0));
		ring.SetValue(FrameworkElement.MarginProperty, new Thickness(-3.0));
		ring.SetValue(UIElement.IsHitTestVisibleProperty, false);
		ring.SetValue(UIElement.OpacityProperty, 0.0);
		root.AppendChild(ring);
		FrameworkElementFactory well = new FrameworkElementFactory(typeof(Border), "well");
		well.SetValue(Border.CornerRadiusProperty, new CornerRadius(Look.FieldRadius));
		well.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
		well.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
		well.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
		FrameworkElementFactory host = new FrameworkElementFactory(typeof(ScrollViewer), "PART_ContentHost");
		host.SetValue(FrameworkElement.MarginProperty, new TemplateBindingExtension(Control.PaddingProperty));
		host.SetValue(UIElement.FocusableProperty, false);
		if (password)
		{
			host.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Hidden);
			host.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Hidden);
		}
		else
		{
			host.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, new TemplateBindingExtension(TextBoxBase.HorizontalScrollBarVisibilityProperty));
			host.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, new TemplateBindingExtension(TextBoxBase.VerticalScrollBarVisibilityProperty));
		}
		host.SetValue(FrameworkElement.VerticalAlignmentProperty, new TemplateBindingExtension(Control.VerticalContentAlignmentProperty));
		well.AppendChild(host);
		root.AppendChild(well);
		ControlTemplate template = new ControlTemplate(password ? typeof(PasswordBox) : typeof(TextBox))
		{
			VisualTree = root
		};
		Trigger focused = new Trigger
		{
			Property = UIElement.IsKeyboardFocusedProperty,
			Value = true
		};
		focused.Setters.Add(new Setter(Border.BorderBrushProperty, Look.FieldFocusBorder, "well"));
		focused.EnterActions.Add(new BeginStoryboard
		{
			Storyboard = RingFade("ring", 1.0)
		});
		focused.ExitActions.Add(new BeginStoryboard
		{
			Storyboard = RingFade("ring", 0.0)
		});
		template.Triggers.Add(focused);
		Trigger disabled = new Trigger
		{
			Property = UIElement.IsEnabledProperty,
			Value = false
		};
		disabled.Setters.Add(new Setter(UIElement.OpacityProperty, Look.DisabledOpacity, "root"));
		template.Triggers.Add(disabled);
		template.Seal();
		if (password)
		{
			_secretTemplate = template;
		}
		else
		{
			_fieldTemplate = template;
		}
		return template;
	}

	// A masked field for a secret (an API key) in the text field's look. It hands over the clear text
	// on Enter or when it loses focus, then empties itself; while a value is stored and the field is
	// empty it shows a row of dots, so it reads as filled.
	private static Grid SecretRow(string title, string description, bool hasValue, Action<string> applyClearText)
	{
		PasswordBox box = new PasswordBox
		{
			MinHeight = Look.ControlHeight,
			Background = Look.FieldBackground,
			Foreground = Text,
			BorderBrush = Look.FieldBorder,
			BorderThickness = new Thickness(1.0),
			Padding = new Thickness(7.0, 3.0, 7.0, 3.0),
			FontFamily = Font,
			FontSize = Look.ControlTextSize,
			CaretBrush = Text,
			VerticalAlignment = VerticalAlignment.Center,
			VerticalContentAlignment = VerticalAlignment.Center,
			FocusVisualStyle = null,
			Template = FieldTemplate(password: true),
			Resources = { [(object)System.Windows.SystemColors.HighlightBrushKey] = AccentPixel }
		};
		TextBlock dots = new TextBlock
		{
			Text = "••••••••••••",
			IsHitTestVisible = false,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(10.0, 0.0, 10.0, 0.0)
		};
		Look.Text(dots, Look.ControlTextSize, FontWeights.Normal, Muted, 18.0);
		Grid field = new Grid
		{
			Width = Look.FieldWidth,
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Center,
			Tag = "shrink-when-stacked",
			Children =
			{
				(UIElement)box,
				(UIElement)dots
			}
		};
		box.PasswordChanged += delegate
		{
			Sync();
		};
		box.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Return)
			{
				Commit();
				Keyboard.ClearFocus();
			}
		};
		box.LostKeyboardFocus += delegate
		{
			Commit();
		};
		OnLeave(Commit);
		Sync();
		return RowShell(title, description, field);
		void Commit()
		{
			string clear = box.Password.Trim();
			if (clear.Length != 0)
			{
				box.Password = "";
				hasValue = true;
				Sync();
				applyClearText(clear);
			}
		}
		void Sync()
		{
			dots.Visibility = ((hasValue && box.Password.Length == 0) ? Visibility.Visible : Visibility.Collapsed);
		}
	}

	private const string NoteTag = "note";

	// Changes a RowShell row's subtitle at runtime (a status: download progress, a check's result).
	// The subtitle stays the second text block in the row's first StackPanel; a row built without
	// one gets it here. A note is the page's own text: the two-line clamp leaves it alone, and the
	// row's hover text (the original description) goes. Empty text hides the line.
	private static void SetRowNote(Grid row, string text)
	{
		if (!(row.Children.OfType<StackPanel>().FirstOrDefault() is StackPanel lines))
		{
			return;
		}
		TextBlock? note = lines.Children.OfType<TextBlock>().Skip(1).FirstOrDefault();
		if (note == null)
		{
			note = new TextBlock
			{
				TextWrapping = TextWrapping.Wrap,
				Margin = new Thickness(0.0, 2.0, 0.0, 0.0)
			};
			Look.Text(note, Look.SubtitleSize, FontWeights.Normal, Muted, 16.0);
			lines.Children.Add(note);
		}
		note.Tag = NoteTag;
		note.Style = HiddenWhenEmpty();
		note.ClearValue(UIElement.VisibilityProperty);
		note.TextWrapping = TextWrapping.Wrap;
		note.Text = text;
		lines.ToolTip = null;
		if (lines.Children.OfType<TextBlock>().FirstOrDefault() is TextBlock heading)
		{
			DropFittedInfo(heading);
		}
	}

	private static Style? _hiddenWhenEmpty;

	// A status line that takes no room while it has nothing to say.
	private static Style HiddenWhenEmpty()
	{
		if (_hiddenWhenEmpty != null)
		{
			return _hiddenWhenEmpty;
		}
		Style style = new Style(typeof(TextBlock));
		style.Triggers.Add(new Trigger
		{
			Property = TextBlock.TextProperty,
			Value = "",
			Setters = { (SetterBase)new Setter(UIElement.VisibilityProperty, Visibility.Collapsed) }
		});
		style.Seal();
		_hiddenWhenEmpty = style;
		return style;
	}

	// Text fields come in two widths, 200 and 280; narrower ones (a hex code, a number) keep theirs.
	private static double FieldWidth(double width)
	{
		if (double.IsNaN(width) || width >= 250.0)
		{
			return Look.WideFieldWidth;
		}
		return (width >= 150.0) ? Look.FieldWidth : width;
	}

	// A text field row commits on Enter and when the field loses focus; there is no Save button. An
	// action other than saving ("Add") keeps its push button.
	private static Grid TextRow(string title, string description, string value, Action<string> apply, double width = 220.0, string action = "Save", bool clearAfter = false, string placeholder = "")
	{
		TextBox box = DarkTextBox(value, FieldWidth(width));
		string last = value;
		Button save = SaveButton(action);
		box.TextChanged += delegate
		{
			MarkDirty(save, box.Text.Trim() != last);
		};
		save.Click += delegate
		{
			Commit();
			Keyboard.ClearFocus();
		};
		box.LostFocus += delegate
		{
			Commit();
		};
		box.LostKeyboardFocus += delegate
		{
			Commit();
		};
		box.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Return)
			{
				Commit();
				Keyboard.ClearFocus();
			}
		};
		OnLeave(Commit);
		Grid field = WithSave(box, save);
		if (placeholder.Length > 0)
		{
			AddPlaceholder(field, box, placeholder);
		}
		return RowShell(title, description, field);
		void Commit()
		{
			string text = box.Text.Trim();
			if (!(text == last))
			{
				apply(text);
				if (clearAfter)
				{
					box.Text = "";
					last = "";
					ShowSaved(save, "Added");
				}
				else
				{
					last = text;
					ShowSaved(save);
				}
			}
		}
	}

	// Grey example text inside an empty field, as macOS text fields show; it goes as soon as there is
	// text, and never takes clicks.
	private static void AddPlaceholder(Grid field, TextBox box, string english)
	{
		TextBlock hint = new TextBlock
		{
			Text = Loc.T(english),
			IsHitTestVisible = false,
			VerticalAlignment = VerticalAlignment.Center,
			HorizontalAlignment = HorizontalAlignment.Left,
			Margin = new Thickness(box.Padding.Left + 1.0, 0.0, box.Padding.Right + 1.0, 0.0),
			TextTrimming = TextTrimming.CharacterEllipsis
		};
		Look.Text(hint, Look.ControlTextSize, FontWeights.Normal, Look.TextTertiary, 18.0);
		Grid.SetColumn(hint, Grid.GetColumn(box));
		field.Children.Add(hint);
		Sync();
		box.TextChanged += delegate
		{
			Sync();
		};
		void Sync()
		{
			hint.Visibility = ((box.Text.Length == 0) ? Visibility.Visible : Visibility.Collapsed);
		}
	}

	private static Button SaveButton(string action = "Save")
	{
		Button button = SmallButton(action, delegate
		{
		});
		button.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
		button.MinWidth = 64.0;
		button.Uid = action;
		MarkDirty(button, dirty: false);
		return button;
	}

	private static Grid WithSave(FrameworkElement box, Button save)
	{
		// Fields save on Enter and on focus loss, so a plain "Save" button is left out (its callbacks
		// still run through the field). Other actions ("Add") keep their button beside the field.
		// MaxWidth is the width it grows to when its row stacks (a text field: 280 px).
		double num = FieldWidth(double.IsNaN(box.Width) ? 220.0 : box.Width);
		double stacked = ((num >= 150.0) ? Math.Max(num, Look.WideFieldWidth) : num);
		box.Width = double.NaN;
		box.MinWidth = Math.Min(num, 90.0);
		box.HorizontalAlignment = HorizontalAlignment.Stretch;
		if (string.IsNullOrEmpty(save.Uid) || save.Uid == "Save")
		{
			return new Grid
			{
				VerticalAlignment = VerticalAlignment.Center,
				Width = num,
				MaxWidth = stacked,
				Tag = "shrink-when-stacked",
				Children = { (UIElement)box }
			};
		}
		save.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
		double button = save.DesiredSize.Width + save.Margin.Left;
		Grid obj = new Grid
		{
			VerticalAlignment = VerticalAlignment.Center,
			Width = num + button,
			MaxWidth = stacked + button,
			Tag = "shrink-when-stacked",
			ColumnDefinitions = 
			{
				new ColumnDefinition
				{
					Width = new GridLength(1.0, GridUnitType.Star)
				},
				new ColumnDefinition
				{
					Width = GridLength.Auto
				}
			},
			Children = { (UIElement)box }
		};
		Grid.SetColumn(save, 1);
		obj.Children.Add(save);
		return obj;
	}

	private static void MarkDirty(Button save, bool dirty)
	{
		if (!(save.Tag is DispatcherTimer { IsEnabled: not false }) || dirty)
		{
			save.Content = Loc.T(string.IsNullOrEmpty(save.Uid) ? "Save" : save.Uid);
			// The button template draws the disabled state (40 %).
			save.IsEnabled = dirty;
			save.Opacity = 1.0;
		}
	}

	private static void ShowSaved(Button save, string done = "Saved")
	{
		save.Content = "✓ " + Loc.T(done);
		save.IsEnabled = false;
		save.Opacity = 1.0;
		object tag = save.Tag;
		DispatcherTimer timer = tag as DispatcherTimer;
		if (timer == null)
		{
			timer = new DispatcherTimer
			{
				Interval = TimeSpan.FromSeconds(2L)
			};
			timer.Tick += delegate
			{
				timer.Stop();
				MarkDirty(save, dirty: false);
			};
			save.Tag = timer;
		}
		timer.Stop();
		timer.Start();
	}

	// A slider readout's unit in the window's language ("ms" reads "мс" in Russian), after a space.
	private static string Unit(string english)
	{
		return " " + Loc.T(english);
	}

	private static Grid SliderRow(string title, string description, int value, int min, int max, Action<int> apply, string suffix = "")
	{
		// A 200 px slider in the control column with its value in a 40 px tabular column to its right.
		GlassSlider glassSlider = new GlassSlider(value, min, max)
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		TextBlock readout = Label(value + suffix, Muted, Look.CaptionSize, null);
		Look.Text(readout, Look.CaptionSize, FontWeights.Normal, Muted, 16.0);
		Typography.SetNumeralAlignment(readout, FontNumeralAlignment.Tabular);
		readout.TextWrapping = TextWrapping.NoWrap;
		readout.MinWidth = Look.ValueColumnWidth;
		readout.TextAlignment = TextAlignment.Right;
		readout.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
		readout.VerticalAlignment = VerticalAlignment.Center;
		int pending = value;
		DispatcherTimer settle = new DispatcherTimer
		{
			Interval = TimeSpan.FromMilliseconds(120L)
		};
		settle.Tick += delegate
		{
			settle.Stop();
			apply(pending);
		};
		glassSlider.ValueChanged += delegate(int n)
		{
			pending = n;
			readout.Text = n + suffix;
			settle.Stop();
			settle.Start();
		};
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center,
			HorizontalAlignment = HorizontalAlignment.Right
		};
		stackPanel.Children.Add(glassSlider);
		stackPanel.Children.Add(readout);
		return RowShell(title, description, stackPanel);
	}

	// A 56 px number field and a stepper; it commits on Enter, on focus loss and on each step.
	private static Grid NumberRow(string title, string description, int value, int min, int max, Action<int> apply)
	{
		// 56 px, wider only when the largest value needs it (a port: 65535).
		TextBox box = DarkTextBox(value.ToString(), Math.Max(Look.NumberFieldWidth, TextWidth(max.ToString(), Look.ControlTextSize, FontWeights.Normal) + 28.0));
		box.TextAlignment = TextAlignment.Right;
		Typography.SetNumeralAlignment(box, FontNumeralAlignment.Tabular);
		int last = value;
		Button save = SaveButton();
		box.TextChanged += delegate
		{
			MarkDirty(save, box.Text.Trim() != last.ToString());
		};
		save.Click += delegate
		{
			Commit();
			Keyboard.ClearFocus();
		};
		FrameworkElement stepper = Stepper(delegate(int step)
		{
			int current = (int.TryParse(box.Text.Trim(), out var typed) ? typed : last);
			box.Text = Math.Clamp(current + step, min, max).ToString();
			Commit();
		});
		box.LostFocus += delegate
		{
			Commit();
		};
		box.LostKeyboardFocus += delegate
		{
			Commit();
		};
		box.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Return)
			{
				Commit();
				Keyboard.ClearFocus();
			}
		};
		OnLeave(Commit);
		StackPanel control = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center,
			HorizontalAlignment = HorizontalAlignment.Right,
			Children =
			{
				(UIElement)box,
				(UIElement)stepper
			}
		};
		return RowShell(title, description, control);
		void Commit()
		{
			if (!int.TryParse(box.Text.Trim(), out var result))
			{
				box.Text = last.ToString();
			}
			else
			{
				result = Math.Clamp(result, min, max);
				box.Text = result.ToString();
				if (result == last)
				{
					MarkDirty(save, dirty: false);
				}
				else
				{
					last = result;
					apply(result);
					ShowSaved(save);
				}
			}
		}
	}

	// macOS's stepper: a narrow rounded pill with an up and a down arrow, repeating while held.
	private static FrameworkElement Stepper(Action<int> step)
	{
		Grid grid = new Grid
		{
			Width = 15.0,
			Height = 22.0,
			Margin = new Thickness(4.0, 0.0, 0.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center,
			RowDefinitions =
			{
				new RowDefinition(),
				new RowDefinition()
			}
		};
		grid.Children.Add(new Border
		{
			Background = ControlFill,
			CornerRadius = new CornerRadius(5.0)
		});
		Grid.SetRowSpan(grid.Children[0], 2);
		grid.Children.Add(Arrow(up: true));
		grid.Children.Add(Arrow(up: false));
		return grid;
		RepeatButton Arrow(bool up)
		{
			FrameworkElementFactory face = new FrameworkElementFactory(typeof(Border), "face");
			face.SetValue(Border.BackgroundProperty, System.Windows.Media.Brushes.Transparent);
			face.SetValue(Border.CornerRadiusProperty, up ? new CornerRadius(5.0, 5.0, 0.0, 0.0) : new CornerRadius(0.0, 0.0, 5.0, 5.0));
			FrameworkElementFactory glyph = new FrameworkElementFactory(typeof(System.Windows.Shapes.Path));
			glyph.SetValue(System.Windows.Shapes.Path.DataProperty, Geometry.Parse(up ? "M 1,4 L 3.5,1.5 L 6,4" : "M 1,1.5 L 3.5,4 L 6,1.5"));
			glyph.SetValue(Shape.StrokeProperty, Text);
			glyph.SetValue(Shape.StrokeThicknessProperty, 1.3);
			glyph.SetValue(Shape.StrokeStartLineCapProperty, PenLineCap.Round);
			glyph.SetValue(Shape.StrokeEndLineCapProperty, PenLineCap.Round);
			glyph.SetValue(FrameworkElement.WidthProperty, 7.0);
			glyph.SetValue(FrameworkElement.HeightProperty, 5.5);
			glyph.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
			glyph.SetValue(FrameworkElement.VerticalAlignmentProperty, up ? VerticalAlignment.Bottom : VerticalAlignment.Top);
			glyph.SetValue(FrameworkElement.MarginProperty, up ? new Thickness(0.0, 0.0, 0.0, 1.5) : new Thickness(0.0, 1.5, 0.0, 0.0));
			face.AppendChild(glyph);
			ControlTemplate template = new ControlTemplate(typeof(RepeatButton))
			{
				VisualTree = face
			};
			Trigger pressed = new Trigger
			{
				Property = ButtonBase.IsPressedProperty,
				Value = true
			};
			pressed.Setters.Add(new Setter(Border.BackgroundProperty, Look.HoverOverlay, "face"));
			template.Triggers.Add(pressed);
			RepeatButton button = new RepeatButton
			{
				Template = template,
				Cursor = Cursors.Hand,
				Focusable = false,
				Delay = 400,
				Interval = 80
			};
			AutomationProperties.SetName(button, up ? "+" : "−");
			Grid.SetRow(button, up ? 0 : 1);
			button.Click += delegate
			{
				step(up ? 1 : (-1));
			};
			return button;
		}
	}

	private static Button SmallButton(string text, Action onClick)
	{
		// macOS push button: 26 px, hugs its label with 12 px a side, a quiet fill that lightens on
		// hover. Prominent() makes it the accent default button, Destructive() gives it red text.
		Button button = new Button();
		button.Content = Loc.T(text);
		button.Padding = new Thickness(12.0, 0.0, 12.0, 0.0);
		button.MinHeight = Look.ControlHeight;
		button.Background = ControlFill;
		button.Foreground = Text;
		button.BorderBrush = System.Windows.Media.Brushes.Transparent;
		button.BorderThickness = new Thickness(0.0);
		button.FontFamily = Font;
		button.FontSize = Look.ControlTextSize;
		button.FontWeight = FontWeights.Normal;
		button.Cursor = Cursors.Hand;
		button.FocusVisualStyle = FocusRingStyle(Look.ControlRadius);
		button.Template = FlatButtonTemplate();
		button.VerticalAlignment = VerticalAlignment.Center;
		button.Click += delegate
		{
			onClick();
		};
		return button;
	}

	private static Button Prominent(Button button)
	{
		button.Background = Accent;
		button.Foreground = OnAccent;
		return button;
	}

	private static Button Destructive(Button button)
	{
		button.Foreground = Look.Red;
		return button;
	}

	// macOS's borderless button: the label alone, no fill until hovered. For a quiet or destructive
	// action at the end of a row.
	private static Button Plain(Button button)
	{
		button.Background = System.Windows.Media.Brushes.Transparent;
		button.Padding = new Thickness(8.0, 0.0, 8.0, 0.0);
		return button;
	}

	// A quiet chevron that opens more settings (a sheet): 26 px, no fill until hovered, its name in
	// the tooltip. Rows without one keep the same room (ChevronSpace), so a column of them lines up.
	private static Button ChevronButton(string name, Action onClick)
	{
		Button button = SmallButton("", onClick);
		button.Content = TintedIcon(LucideIcon.ChevronRight, 14.0, Look.TextSecondary);
		button.Background = System.Windows.Media.Brushes.Transparent;
		button.Width = Look.ControlHeight;
		button.Height = Look.ControlHeight;
		button.Padding = new Thickness(0.0);
		button.ToolTip = Loc.T(name);
		AutomationProperties.SetName(button, Loc.T(name));
		return button;
	}

	private static FrameworkElement ChevronSpace()
	{
		return new Border
		{
			Width = Look.ControlHeight,
			Height = Look.ControlHeight,
			VerticalAlignment = VerticalAlignment.Center
		};
	}

	private static void ApplyIcon(Window window)
	{
		Win32.ApplyAppIcon(new WindowInteropHelper(window).Handle);
	}

	private static ImageSource? AppIcon()
	{
		if (_appIcon != null)
		{
			return _appIcon;
		}
		try
		{
			string processPath = Environment.ProcessPath;
			if (processPath == null)
			{
				return null;
			}
			if (Win32.ExtractIconExW(processPath, 0, out var large, out var small, 1u) == 0)
			{
				return null;
			}
			nint num = ((large != 0) ? large : small);
			if (num != 0)
			{
				_appIcon = Imaging.CreateBitmapSourceFromHIcon(num, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
				_appIcon.Freeze();
			}
			if (large != 0)
			{
				Win32.DestroyIcon(large);
			}
			if (small != 0)
			{
				Win32.DestroyIcon(small);
			}
		}
		catch (Exception ex)
		{
			Log.Write("Window icon: " + ex.Message);
		}
		return _appIcon;
	}

	private static void UseIslandTheme(Settings settings)
	{
		Theme theme = Theme.Resolve(settings.Surface, settings.Accent);
		// The windows wear macOS's dark window colour whatever the island's surface; only the glass
		// surfaces tint their blur with it.
		Panel = Look.ContentBackground;
		GlassTint = Freeze(theme.Pill.Red, theme.Pill.Green, theme.Pill.Blue, 242);
		_glassTheme = theme.Glass;
		Accent = Freeze(theme.Accent.Red, theme.Accent.Green, theme.Accent.Blue, byte.MaxValue);
		AccentPalette palette = theme.Palette;
		OnAccent = Freeze(palette.Text.R, palette.Text.G, palette.Text.B);
		AccentHover = Freeze(palette.HoverFill.R, palette.HoverFill.G, palette.HoverFill.B);
		OnAccentHover = Freeze(palette.HoverText.R, palette.HoverText.G, palette.HoverText.B);
		AccentText = Freeze(palette.AsText.R, palette.AsText.G, palette.AsText.B);
		UsePaperForSelection(System.Windows.Media.Color.FromRgb(theme.Accent.Red, theme.Accent.Green, theme.Accent.Blue));
		_textScale = AccessibilityPrefs.TextScale(settings.WindowTextSize, WindowsAccessibility.TextScalePercent());
		SmoothScroll.ReduceMotion = AccessibilityPrefs.Resolve(settings.ReduceMotion, WindowsAccessibility.AnimationsOff());
		Muted = (AccessibilityPrefs.Resolve(settings.HigherContrast, WindowsAccessibility.HighContrast()) ? Freeze(255, 255, 255, 191) : Look.TextSecondary);
	}

	private static Dispatcher Ui()
	{
		lock (Gate)
		{
			if (_dispatcher != null)
			{
				return _dispatcher;
			}
			ManualResetEventSlim ready = new ManualResetEventSlim();
			Thread thread = new Thread((ThreadStart)delegate
			{
				_dispatcher = Dispatcher.CurrentDispatcher;
				_dispatcher.UnhandledException += delegate(object _, DispatcherUnhandledExceptionEventArgs e)
				{
					Log.Write("Settings UI: " + e.Exception);
					e.Handled = true;
				};
				ready.Set();
				Dispatcher.Run();
			});
			thread.IsBackground = true;
			thread.Name = "Moku settings";
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			ready.Wait();
			return _dispatcher;
		}
	}

	private static void OffThread<T>(Dispatcher dispatcher, Func<T> work, Action<T> done, string what, Action? failed = null)
	{
		Hand(Task.Run(work), dispatcher, done, what, failed);
	}

	private static void OffThreadSta<T>(Dispatcher dispatcher, Func<T> work, Action<T> done, string what, Action? failed = null)
	{
		TaskCompletionSource<T> answer = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
		Thread thread = new Thread((ThreadStart)delegate
		{
			try
			{
				answer.SetResult(work());
			}
			catch (Exception exception)
			{
				answer.SetException(exception);
			}
		});
		thread.IsBackground = true;
		thread.Name = "Moku shell read";
		thread.SetApartmentState(ApartmentState.STA);
		thread.Start();
		Hand(answer.Task, dispatcher, done, what, failed);
	}

	private static void Hand<T>(Task<T> task, Dispatcher dispatcher, Action<T> done, string what, Action? failed)
	{
		task.ContinueWith(delegate(Task<T> t)
		{
			if (t.IsCompletedSuccessfully)
			{
				dispatcher.BeginInvoke((Action)delegate
				{
					done(t.Result);
				});
			}
			else
			{
				Log.Write(what + ": " + (t.Exception?.GetBaseException().Message ?? "cancelled"));
				if (failed != null)
				{
					dispatcher.BeginInvoke(failed);
				}
			}
		}, TaskScheduler.Default);
	}

	public static void MusicBackgroundChanged(string key)
	{
		if (_dispatcher == null)
		{
			return;
		}
		_dispatcher.BeginInvoke((Action)delegate
		{
			Window window = _window;
			if (window != null && window.IsVisible)
			{
				Grid musicBackgroundRow = _musicBackgroundRow;
				if (musicBackgroundRow != null && SelectChoice(musicBackgroundRow, key))
				{
					return;
				}
			}
			if ((object)_shared != null)
			{
				_shared = _shared with
				{
					MusicBackground = key
				};
			}
			(Settings, SettingsContext, Action<Func<Settings, Settings>>)? lastShow = _lastShow;
			if (lastShow.HasValue)
			{
				(Settings, SettingsContext, Action<Func<Settings, Settings>>) valueOrDefault = lastShow.GetValueOrDefault();
				_lastShow = (valueOrDefault.Item1 with
				{
					MusicBackground = key
				}, valueOrDefault.Item2, valueOrDefault.Item3);
			}
		});
	}

	public static void SnippetsChanged(IReadOnlyList<Snippet> list)
	{
		if (_dispatcher == null)
		{
			return;
		}
		_dispatcher.BeginInvoke((Action)delegate
		{
			if ((object)_shared != null)
			{
				_shared = _shared with
				{
					Snippets = list
				};
			}
			(Settings, SettingsContext, Action<Func<Settings, Settings>>)? lastShow = _lastShow;
			if (lastShow.HasValue)
			{
				(Settings, SettingsContext, Action<Func<Settings, Settings>>) valueOrDefault = lastShow.GetValueOrDefault();
				_lastShow = (valueOrDefault.Item1 with
				{
					Snippets = list
				}, valueOrDefault.Item2, valueOrDefault.Item3);
			}
			_snippetsRebuild?.Invoke();
		});
	}

	public static void IslandListsChanged(Func<Settings, Settings> follow)
	{
		if (_dispatcher == null)
		{
			return;
		}
		_dispatcher.BeginInvoke((Action)delegate
		{
			if ((object)_shared != null)
			{
				_shared = follow(_shared);
			}
			(Settings, SettingsContext, Action<Func<Settings, Settings>>)? lastShow = _lastShow;
			if (lastShow.HasValue)
			{
				(Settings, SettingsContext, Action<Func<Settings, Settings>>) valueOrDefault = lastShow.GetValueOrDefault();
				_lastShow = (follow(valueOrDefault.Item1), valueOrDefault.Item2, valueOrDefault.Item3);
			}
			_widgetPickerRebuild?.Invoke();
		});
	}

	public static void IslandSettingsChanged(Settings now)
	{
		if (_dispatcher == null)
		{
			return;
		}
		int applied = Volatile.Read(in _appliedEdits);
		_dispatcher.BeginInvoke(DispatcherPriority.Send, (Action)delegate
		{
			Acknowledge(applied);
			if (applied >= _sentEdits)
			{
				if ((object)_shared != null)
				{
					_shared = now;
				}
				(Settings, SettingsContext, Action<Func<Settings, Settings>>)? lastShow = _lastShow;
				if (lastShow.HasValue)
				{
					(Settings, SettingsContext, Action<Func<Settings, Settings>>) valueOrDefault = lastShow.GetValueOrDefault();
					_lastShow = (now, valueOrDefault.Item2, valueOrDefault.Item3);
				}
			}
		});
	}

	private static Func<Settings, Settings> Counted(Func<Settings, Settings> change)
	{
		int number = ++_sentEdits;
		return delegate(Settings s)
		{
			try
			{
				return change(s);
			}
			finally
			{
				Volatile.Write(ref _appliedEdits, number);
			}
		};
	}

	public static void Show(Settings current, SettingsContext context, Action<Func<Settings, Settings>> onChange)
	{
		Ui().BeginInvoke((Action)delegate
		{
			_lastShow = (current, context, onChange);
			Window window = _window;
			if (window != null && window.IsVisible && !StartAt.HasValue)
			{
				BringToFront(_window);
			}
			else
			{
				Open(current, context, onChange);
			}
		});
	}

	private static void Open(Settings settings, SettingsContext context, Action<Func<Settings, Settings>> onChange)
	{
		Stopwatch timer = Stopwatch.StartNew();
		// The shell (window, frame) depends only on the theme, so it is ready before the pages are
		// built. That lets the morph start on the click and the pages build while it plays.
		UseIslandTheme(settings);
		bool rightToLeft = Loc.Current.RightToLeft;
		(double, bool, System.Windows.Media.Color, bool) tuple = (_textScale, rightToLeft, Look.ContentBackground is SolidColorBrush shellBrush ? shellBrush.Color : Colors.Black, false);
		int num;
		if (_window != null)
		{
			(double, bool, System.Windows.Media.Color, bool) tuple2 = tuple;
			(double, bool, System.Windows.Media.Color, bool) shellKey = _shellKey;
			num = ((tuple2.Item1 == shellKey.Item1 && tuple2.Item2 == shellKey.Item2 && tuple2.Item3 == shellKey.Item3 && tuple2.Item4 == shellKey.Item4) ? 1 : 0);
		}
		else
		{
			num = 0;
		}
		bool reused = (byte)num != 0;
		if (!reused)
		{
			NewShell(tuple);
		}
		Window window = _window;
		if (!window.IsVisible)
		{
			FitToScreen(window);
		}
		window.Title = Loc.T("Moku settings");
		window.FlowDirection = (rightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);
		int flow = 0;
		DispatcherTimer? safety = null;
		bool morphing = false;
		if (!window.IsVisible && !_rebuilding && !_flowing && LiquidMorph.Enabled)
		{
			(RECT, float)? tuple3 = OnScreen(window);
			if (tuple3.HasValue)
			{
				(RECT, float) valueOrDefault = tuple3.GetValueOrDefault();
				_flowing = true;
				morphing = true;
				flow = ++_flow;
				Dispatcher dispatcher = _dispatcher;
				safety = new DispatcherTimer(DispatcherPriority.Normal, dispatcher)
				{
					Interval = FlowSafety
				};
				safety.Tick += delegate
				{
					Landed();
				};
				safety.Start();
				LiquidMorph.Open(valueOrDefault.Item1, valueOrDefault.Item2, delegate
				{
					dispatcher.BeginInvoke(new Action(Landed));
				});
			}
		}
		FrameworkElement content = Build(settings, context, onChange);
		DisposePreviews(_host);
		_host.Content = content;
		long buildMs = timer.ElapsedMilliseconds;
		if (!window.IsVisible && !_rebuilding)
		{
			window.LayoutUpdated += Shown;
			if (morphing)
			{
				// Lay out and paint the window while the morph is still on screen, hidden from view,
				// so it appears complete the moment the morph lands.
				Preshow(window);
				return;
			}
			if (_flowing)
			{
				return;
			}
		}
		Window old = _replaced;
		if (old == null)
		{
			BringToFront(window);
			return;
		}
		_replaced = null;
		old.Topmost = true;
		old.IsHitTestVisible = false;
		PausePreviews(old);
		bool swapped = false;
		DispatcherTimer fallback = new DispatcherTimer(DispatcherPriority.Normal)
		{
			Interval = TimeSpan.FromSeconds(1L)
		};
		fallback.Tick += delegate
		{
			Swap();
		};
		fallback.Start();
		window.ContentRendered += Painted;
		window.ShowActivated = false;
		window.Show();
		void Landed()
		{
			safety?.Stop();
			if (_flowing && flow == _flow)
			{
				_flowing = false;
				Window window2 = _window;
				if (window2 != null)
				{
					long landed = Stopwatch.GetTimestamp();
					Uncloak(window2);
					BringToFront(window2);
					if (TraceOpens)
					{
						TraceFirstFrames(window2, timer, Stopwatch.GetElapsedTime(landed).TotalMilliseconds);
					}
				}
			}
		}
		void Painted(object? sender, EventArgs e)
		{
			window.Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(Swap));
		}
		void Shown(object? sender, EventArgs e)
		{
			window.LayoutUpdated -= Shown;
			Log.Write($"Settings: built in {buildMs} ms, laid out after {timer.ElapsedMilliseconds} ms (window reused: {reused}, behind the morph: {morphing})");
		}
		void Swap()
		{
			if (swapped)
			{
				return;
			}
			swapped = true;
			fallback.Stop();
			window.ContentRendered -= Painted;
			try
			{
				if (_window == window)
				{
					BringToFront(window);
				}
			}
			catch (InvalidOperationException ex)
			{
				Log.Write("Settings swap: " + ex.Message);
			}
			finally
			{
				_discarding = true;
				try
				{
					if (_window != old)
					{
						DisposePreviews(old);
						old.Close();
					}
				}
				catch (InvalidOperationException ex2)
				{
					Log.Write("Settings swap close: " + ex2.Message);
				}
				finally
				{
					_discarding = false;
				}
			}
		}
	}

	private const int DWMWA_CLOAK = 13;

	private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;

	private const int DWMSBT_MAINWINDOW = 2;

	// Mica Alt: a deeper, more neutral tint, the one Windows uses behind tabbed and sidebar layouts.
	private const int DWMSBT_TABBEDWINDOW = 4;

	// Over plain Mica, a neutral grey at 80 %: the sidebar stays a touch translucent but never takes
	// the wallpaper's colour cast, and reads as a slightly different grey from the content.
	private static readonly System.Windows.Media.Brush SidebarTint = Freeze(0x20, 0x20, 0x22, 0xCC);

	private const int DWMWA_CAPTION_COLOR = 35;

	// Windows 11's caption buttons: three 46 px buttons at the top right. The corner left open for
	// them is a little shorter than the caption band, so no sliver of Mica shows under it at 125 %.
	private const double CaptionButtonsWidth = 138.0;

	private const double CaptionButtonsHeight = 29.0;

	// Mica behind the settings shell: Windows 11 22H2+ with the system frame and a solid
	// (non-glass) island surface; the glass surfaces paint their own blur instead.
	private static bool MicaShell => UsesSystemFrame && Environment.OSVersion.Version.Build >= 22621 && Environment.GetEnvironmentVariable("MOKU_NO_MICA") != "1";

	private static void UseMica(Window window)
	{
		window.Background = System.Windows.Media.Brushes.Transparent;
		if (window.Content is Border border)
		{
			border.Background = System.Windows.Media.Brushes.Transparent;
		}
		// The top 52 px (sidebar head and toolbar) drag the window; Windows draws its own caption
		// buttons there (minimize, maximize with Snap layouts, close).
		WindowChrome.SetWindowChrome(window, new WindowChrome
		{
			CaptionHeight = 52.0 - 6.0,
			GlassFrameThickness = new Thickness(-1.0),
			CornerRadius = new CornerRadius(0.0),
			ResizeBorderThickness = new Thickness(6.0),
			UseAeroCaptionButtons = true
		});
		window.SourceInitialized += delegate
		{
			try
			{
				nint handle = new WindowInteropHelper(window).Handle;
				HwndSource hwndSource = HwndSource.FromHwnd(handle);
				if (hwndSource?.CompositionTarget != null)
				{
					hwndSource.CompositionTarget.BackgroundColor = Colors.Transparent;
				}
				// Plain Mica (Mica Alt took on a strong wallpaper cast in the sidebar).
				int value = DWMSBT_MAINWINDOW;
				DwmSetWindowAttribute(handle, DWMWA_SYSTEMBACKDROP_TYPE, ref value, 4);
				// The caption colour is the content grey: with "Show accent colour on title bars" on,
				// Windows would otherwise paint the accent where the window is see-through at the top
				// (the corner left open for the caption buttons). Dark mode keeps the caption glyphs
				// light, and the window edge is a neutral grey, active or not.
				int dark = 1;
				DwmSetWindowAttribute(handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, 4);
				System.Windows.Media.Color grey = ((ContentBg is SolidColorBrush content) ? content.Color : System.Windows.Media.Color.FromRgb(30, 30, 30));
				int caption = grey.R | (grey.G << 8) | (grey.B << 16);
				DwmSetWindowAttribute(handle, DWMWA_CAPTION_COLOR, ref caption, 4);
				int edge = 0x003A3A3A;
				DwmSetWindowAttribute(handle, DWMWA_BORDER_COLOR, ref edge, 4);
			}
			catch (Exception ex)
			{
				Log.Write("Settings Mica: " + ex.Message);
			}
		};
	}

	// Logs how each open went (frame gaps right after it lands); on for the settings bench and loop debugging.
	internal static bool TraceOpens = Environment.GetEnvironmentVariable("MOKU_LOOP_DEBUG") == "1";

	private static Window? _cloaked;

	// Shows the window cloaked (DWM composes it but keeps it off screen): WPF lays it out and paints
	// its first frame now, instead of in the frames right after the morph lands.
	private static void Preshow(Window window)
	{
		try
		{
			nint handle = new WindowInteropHelper(window).EnsureHandle();
			int value = 1;
			if (handle == 0 || DwmSetWindowAttribute(handle, DWMWA_CLOAK, ref value, 4) != 0)
			{
				return;
			}
			_cloaked = window;
			window.ShowActivated = false;
			window.Show();
		}
		catch (Exception ex)
		{
			Log.Write("Settings pre-show: " + ex.Message);
			Uncloak(window);
		}
	}

	private static void Uncloak(Window window)
	{
		window.ShowActivated = true;
		if (_cloaked != window)
		{
			return;
		}
		_cloaked = null;
		try
		{
			nint handle = new WindowInteropHelper(window).Handle;
			int value = 0;
			if (handle != 0)
			{
				DwmSetWindowAttribute(handle, DWMWA_CLOAK, ref value, 4);
			}
		}
		catch (Exception ex)
		{
			Log.Write("Settings uncloak: " + ex.Message);
		}
	}

	private static void TraceFirstFrames(Window window, Stopwatch sinceClick, double showMs)
	{
		long started = Stopwatch.GetTimestamp();
		long last = started;
		double firstFrameMs = -1.0;
		double worstGapMs = 0.0;
		int frames = 0;
		CompositionTarget.Rendering += OnFrame;
		void OnFrame(object? sender, EventArgs e)
		{
			long now = Stopwatch.GetTimestamp();
			if (firstFrameMs < 0.0)
			{
				firstFrameMs = Stopwatch.GetElapsedTime(started, now).TotalMilliseconds;
			}
			else
			{
				worstGapMs = Math.Max(worstGapMs, Stopwatch.GetElapsedTime(last, now).TotalMilliseconds);
			}
			last = now;
			frames++;
			if (Stopwatch.GetElapsedTime(started, now).TotalMilliseconds >= 700.0 || !window.IsVisible)
			{
				CompositionTarget.Rendering -= OnFrame;
				Log.Write($"Settings: shown in {showMs:0} ms after the morph landed, first frame +{firstFrameMs:0} ms, worst frame gap {worstGapMs:0} ms over {frames} frames, {sinceClick.ElapsedMilliseconds} ms since the click");
			}
		}
	}

	// Saves the open Settings window, as drawn, to a PNG (demo mode for design reviews).
	internal static void SnapshotForBench(string path)
	{
		Ui().BeginInvoke((Action)delegate
		{
			try
			{
				if (!(_window?.Content is FrameworkElement root) || root.ActualWidth < 1.0)
				{
					return;
				}
				// The window as drawn, and the current page at its full height. Mica and the caption
				// corner (which DWM fills with the content grey) show as the content grey.
				Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
				SavePng(Flatten(root, ContentBg), path);
				if (_scroll?.Content is FrameworkElement page && page.ActualHeight > 1.0)
				{
					SavePng(Flatten(page, Panel), System.IO.Path.ChangeExtension(path, null) + "_full.png");
				}
				Log.Write("Settings shot: " + path);
			}
			catch (Exception ex)
			{
				Log.Write("Settings shot: " + ex.Message);
			}
		});
	}

	private static BitmapSource Flatten(FrameworkElement element, System.Windows.Media.Brush background)
	{
		double pixelsPerDip = VisualTreeHelper.GetDpi(element).PixelsPerDip;
		double actualWidth = element.ActualWidth;
		double actualHeight = element.ActualHeight;
		DrawingVisual drawingVisual = new DrawingVisual();
		using (DrawingContext drawingContext = drawingVisual.RenderOpen())
		{
			drawingContext.DrawRectangle(background, null, new Rect(0.0, 0.0, actualWidth, actualHeight));
			drawingContext.DrawRectangle(new VisualBrush(element)
			{
				Stretch = Stretch.None,
				AlignmentX = AlignmentX.Left,
				AlignmentY = AlignmentY.Top
			}, null, new Rect(0.0, 0.0, actualWidth, actualHeight));
		}
		RenderTargetBitmap renderTargetBitmap = new RenderTargetBitmap((int)Math.Ceiling(actualWidth * pixelsPerDip), (int)Math.Ceiling(actualHeight * pixelsPerDip), 96.0 * pixelsPerDip, 96.0 * pixelsPerDip, PixelFormats.Pbgra32);
		renderTargetBitmap.Render(drawingVisual);
		return renderTargetBitmap;
	}

	private static void SavePng(BitmapSource bitmap, string path)
	{
		PngBitmapEncoder pngBitmapEncoder = new PngBitmapEncoder();
		pngBitmapEncoder.Frames.Add(BitmapFrame.Create(bitmap));
		using FileStream stream = File.Create(path);
		pngBitmapEncoder.Save(stream);
	}

	// Demo hook (MOKU_DEMO_SCROLL=1 with --demo-settings): scrolls the page down and up in
	// steps for a while, so a screen capture catches the overlay scrollbar mid-scroll.
	internal static void KeepScrollingForBench()
	{
		Ui().BeginInvoke((Action)delegate
		{
			int steps = 0;
			double direction = 1.0;
			DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Input)
			{
				Interval = TimeSpan.FromMilliseconds(400.0)
			};
			timer.Tick += delegate
			{
				ScrollViewer scroll = _scroll;
				if (scroll == null || ++steps > 120)
				{
					timer.Stop();
					return;
				}
				if ((direction > 0.0 && scroll.VerticalOffset >= scroll.ScrollableHeight - 1.0) || (direction < 0.0 && scroll.VerticalOffset <= 1.0))
				{
					direction = 0.0 - direction;
				}
				SmoothScroll.ScrollBy(scroll, direction * 150.0);
			};
			timer.Start();
		});
	}

	internal static void ScrollForBench()
	{
		Ui().BeginInvoke((Action)delegate
		{
			ScrollViewer scroll = _scroll;
			if (scroll == null)
			{
				return;
			}
			Log.Write($"Settings bench: scrolling '{_page}' ({scroll.ScrollableHeight:0} px to scroll)");
			int notches = 0;
			DispatcherTimer wheel = new DispatcherTimer(DispatcherPriority.Input)
			{
				Interval = TimeSpan.FromMilliseconds(45.0)
			};
			wheel.Tick += delegate
			{
				SmoothScroll.ScrollBy(scroll, 60.0);
				if (++notches >= 8)
				{
					wheel.Stop();
				}
			};
			wheel.Start();
		});
	}

	internal static void CloseForBench()
	{
		Ui().BeginInvoke((Action)delegate
		{
			_window?.Close();
		});
	}

	private static (RECT Rect, float Radius)? OnScreen(Window window)
	{
		if (window.WindowState != 0)
		{
			return null;
		}
		nint num = new WindowInteropHelper(window).EnsureHandle();
		if (num == 0)
		{
			return null;
		}
		Rect workArea = SystemParameters.WorkArea;
		if (window.WindowStartupLocation == WindowStartupLocation.CenterScreen || double.IsNaN(window.Left) || double.IsNaN(window.Top))
		{
			window.WindowStartupLocation = WindowStartupLocation.Manual;
			window.Left = workArea.Left + (workArea.Width - window.Width) / 2.0;
			window.Top = workArea.Top + (workArea.Height - window.Height) / 2.0;
		}
		double num2 = (double)Win32.GetDpiForWindow(num) / 96.0;
		double num3 = (UsesSystemFrame ? 0.0 : 10.0);
		RECT item = default(RECT);
		item.Left = (int)Math.Round((window.Left + num3) * num2);
		item.Top = (int)Math.Round((window.Top + num3) * num2);
		item.Right = (int)Math.Round((window.Left + window.Width - num3) * num2);
		item.Bottom = (int)Math.Round((window.Top + window.Height - num3) * num2);
		return (item, (float)(16.0 * num2));
	}

	private static (string Key, string Label)[] MonitorChoices(string picked)
	{
		List<(string Key, string Label)> list = new List<(string, string)> { ("", "Main display") };
		foreach (MONITORINFO monitor2 in Win32.GetMonitors())
		{
			MONITORINFO monitor = monitor2;
			string text = Win32.MonitorDevice(in monitor);
			if (text.Length > 0)
			{
				list.Add((text, $"{ScreenName(text)} · {monitor.rcMonitor.Width} × {monitor.rcMonitor.Height}"));
			}
		}
		if (picked.Length > 0 && !list.Any<(string, string)>(((string Key, string Label) c) => c.Key == picked))
		{
			list.Add((picked, Loc.T("{0} (not connected)", ScreenName(picked))));
		}
		return list.ToArray();
	}

	private static string ScreenName(string device)
	{
		int num = device.Length - device.AsSpan().TrimEnd("0123456789".AsSpan()).Length;
		object[] array = new object[1];
		string text;
		if (num <= 0)
		{
			text = device;
		}
		else
		{
			int num2 = num;
			text = device.Substring(device.Length - num2);
		}
		array[0] = text;
		return Loc.T("Screen {0}", array);
	}

	private static void FitToScreen(Window window)
	{
		Rect workArea = SystemParameters.WorkArea;
		double num = Math.Max(320.0, workArea.Width - 32.0);
		double num2 = Math.Max(320.0, workArea.Height - 32.0);
		window.MinWidth = Math.Min(window.MinWidth, num);
		window.MinHeight = Math.Min(window.MinHeight, num2);
		if (!double.IsNaN(window.Width) && window.Width > num)
		{
			window.Width = num;
		}
		if (!double.IsNaN(window.Height) && window.Height > num2)
		{
			window.Height = num2;
		}
		if (!double.IsNaN(window.Left) && !double.IsNaN(window.Top) && window.WindowStartupLocation != WindowStartupLocation.CenterScreen)
		{
			if (window.Left < workArea.Left)
			{
				window.Left = workArea.Left;
			}
			if (window.Top < workArea.Top)
			{
				window.Top = workArea.Top;
			}
			if (window.Left + window.Width > workArea.Right)
			{
				window.Left = Math.Max(workArea.Left, workArea.Right - window.Width);
			}
			if (window.Top + window.Height > workArea.Bottom)
			{
				window.Top = Math.Max(workArea.Top, workArea.Bottom - window.Height);
			}
		}
	}

	private static void NewShell((double Scale, bool RightToLeft, System.Windows.Media.Color Surface, bool Glass) key)
	{
		Window window = _window;
		Window window2 = new Window
		{
			Width = 880.0,
			Height = 700.0,
			MinWidth = 680.0,
			MinHeight = 496.0,
			WindowStartupLocation = WindowStartupLocation.CenterScreen,
			ShowInTaskbar = true,
			FontFamily = Font,
			Icon = AppIcon()
		};
		ContentControl host = new ContentControl
		{
			Focusable = false,
			IsTabStop = false
		};
		// The settings window keeps its own look whatever the island's surface (as macOS's settings
		// don't change with the Dock): never the live desktop-capture glass, so changing the surface
		// neither rebuilds the window nor makes it heavier.
		Frame(window2, host, 16.0, resizable: true, clearGlass: false, islandGlass: false);
		if (MicaShell)
		{
			UseMica(window2);
		}
		FitToScreen(window2);
		UseMacChoices(window2);
		window2.SourceInitialized += delegate
		{
			ApplyIcon(window2);
		};
		window2.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Escape && !(Keyboard.FocusedElement is TextBox))
			{
				window2.Close();
			}
		};
		window2.Closing += delegate(object? _, CancelEventArgs e)
		{
			if (!_discarding)
			{
				e.Cancel = true;
				(RECT, float)? tuple = OnScreen(window2);
				window2.Hide();
				Uncloak(window2);
				if (tuple.HasValue)
				{
					(RECT, float) valueOrDefault = tuple.GetValueOrDefault();
					if (window2.WindowState == WindowState.Normal)
					{
						LiquidMorph.Close(valueOrDefault.Item1, valueOrDefault.Item2);
					}
				}
				CommitStaged();
				DisposePreviews(host);
				host.Content = null;
				ReleaseLater();
			}
		};
		if (window != null)
		{
			window2.Left = window.Left;
			window2.Top = window.Top;
			window2.WindowStartupLocation = WindowStartupLocation.Manual;
			if (_rebuilding)
			{
				window2.Width = window.Width;
				window2.Height = window.Height;
				if (window.WindowState == WindowState.Maximized)
				{
					window2.WindowState = WindowState.Maximized;
				}
				_replaced = window;
			}
			else
			{
				_discarding = true;
				try
				{
					DisposePreviews(window);
					window.Close();
				}
				finally
				{
					_discarding = false;
				}
			}
		}
		_window = window2;
		_host = host;
		_shellKey = key;
	}

	public static void WarmUp(Settings current, SettingsContext context, Action<Func<Settings, Settings>> onChange)
	{
		Ui().BeginInvoke(DispatcherPriority.ApplicationIdle, (Action)delegate
		{
			if (_window != null || StartAt.HasValue)
			{
				return;
			}
			try
			{
				Stopwatch stopwatch = Stopwatch.StartNew();
				FrameworkElement frameworkElement = Build(current, context, onChange);
				NewShell((Scale: _textScale, RightToLeft: Loc.Current.RightToLeft, Surface: (Look.ContentBackground is SolidColorBrush shellBrush) ? shellBrush.Color : Colors.Black, Glass: false));
				new WindowInteropHelper(_window).EnsureHandle();
				frameworkElement.Measure(new System.Windows.Size(880.0, 700.0));
				Log.Write($"Settings: ready in the background in {stopwatch.ElapsedMilliseconds} ms");
				ReleaseLater();
			}
			catch (Exception ex)
			{
				Log.Write("Settings warm-up: " + ex.Message);
			}
		});
	}

	private static void Rebuild()
	{
		if (_window == null)
		{
			return;
		}
		(Settings, SettingsContext, Action<Func<Settings, Settings>>)? lastShow = _lastShow;
		if (!lastShow.HasValue)
		{
			return;
		}
		_dispatcher.BeginInvoke((Action)delegate
		{
			if (_window != null)
			{
				(Settings, SettingsContext, Action<Func<Settings, Settings>>)? lastShow2 = _lastShow;
				if (lastShow2.HasValue && _window.IsVisible)
				{
					CommitStaged();
					(Settings, SettingsContext, Action<Func<Settings, Settings>>) value = _lastShow.Value;
					Settings item = value.Item1;
					SettingsContext item2 = value.Item2;
					Action<Func<Settings, Settings>> item3 = value.Item3;
					item = _shared ?? item;
					string page = _page;
					_keep = ((page != null) ? new(string, double)?((page, _scroll?.VerticalOffset ?? 0.0)) : (((string, double)?)null));
					_rebuilding = true;
					try
					{
						Open(item, item2, item3);
					}
					finally
					{
						_rebuilding = false;
						_keep = null;
					}
				}
			}
		});
	}

	private static void ReleaseLater()
	{
		_releaseTimer?.Stop();
		_releaseTimer = new DispatcherTimer(DispatcherPriority.Background)
		{
			Interval = ReleaseAfter
		};
		_releaseTimer.Tick += delegate
		{
			_releaseTimer?.Stop();
			_releaseTimer = null;
			Window window = _window;
			if (window != null && !window.IsVisible && !_flowing)
			{
				_discarding = true;
				try
				{
					DisposePreviews(window);
					window.Close();
				}
				finally
				{
					_discarding = false;
				}
				_window = null;
				_host = null;
				_shellKey = default((double, bool, System.Windows.Media.Color, bool));
				_scroll = null;
				_page = null;
				_keep = null;
				_musicBackgroundRow = null;
				_snippetsRebuild = null;
				_widgetPickerRebuild = null;
				WhenSavedQueue.Clear();
				LeaveCommits.Clear();
				SearchIndex.Clear();
				IconMasks.Clear();
				AppIcons.Clear();
				lock (ExeIcons)
				{
					ExeIcons.Clear();
				}
				_installedApps = null;
				_runningApps = null;
				IslandPreview.ReleaseSharedGpu();
				Log.Write("Settings: released after being closed for a minute");
				SettingsWindow.Released?.Invoke();
			}
		};
		_releaseTimer.Start();
	}

	private static void PausePreviews(DependencyObject root)
	{
		if (root is IslandPreview islandPreview)
		{
			islandPreview.Pause();
			return;
		}
		foreach (DependencyObject item in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
		{
			PausePreviews(item);
		}
	}

	private static void DisposePreviews(DependencyObject root)
	{
		if (root is IslandPreview islandPreview)
		{
			islandPreview.Dispose();
			return;
		}
		foreach (DependencyObject item in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
		{
			DisposePreviews(item);
		}
	}

	private static void BringToFront(Window window)
	{
		window.Show();
		if (window.WindowState == WindowState.Minimized)
		{
			window.WindowState = WindowState.Normal;
		}
		window.Topmost = true;
		window.Activate();
		window.Topmost = false;
		window.Focus();
	}

	private static FrameworkElement Build(Settings settings, SettingsContext context, Action<Func<Settings, Settings>> onChange)
	{
		CommitStaged();
		LeaveCommits.Clear();
		Settings state = settings;
		TextBlock toolbarTitle = new TextBlock
		{
			FontFamily = Font,
			FontSize = 15.0,
			FontWeight = FontWeights.SemiBold,
			Foreground = Text,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(20.0, 0.0, 150.0, 0.0),
			TextTrimming = TextTrimming.CharacterEllipsis
		};
		_shared = settings;
		IslandPreview preview = null;
		_musicBackgroundRow = null;
		preview = new IslandPreview(state, delegate(string key)
		{
			Grid musicBackgroundRow = _musicBackgroundRow;
			if (musicBackgroundRow != null)
			{
				SelectChoice(musicBackgroundRow, key);
			}
		});
		UseIslandTheme(state);
		List<(string Name, StackPanel Panel)> pages = new List<(string, StackPanel)>();
		SearchIndex.Clear();
		StackPanel stackPanel = Page("General");
		stackPanel.Children.Add(Section("Language"));
		List<(string, string)> list2 = new List<(string, string)> { ("auto", Loc.T("Same as Windows")) };
		list2.AddRange(Loc.Languages.Select((Loc.Language l) => (Code: l.Code, Name: l.Name)));
		stackPanel.Children.Add(Group(SelectRow("Language", "", list2, state.Language, delegate(string key)
		{
			Update((Settings s) => s with
			{
				Language = key
			});
			Loc.Apply(key);
			Rebuild();
		})));
		AddAccessibilityPage(Page("Accessibility"), state, Update, Rebuild);
		stackPanel = Page("General");
		stackPanel.Children.Add(Section("General"));
		stackPanel.Children.Add(Group(StartupRow(context), Row("Slim strip under maximized windows", "Collapse to a thin line so the island never covers browser tabs. Rest the cursor on it to open.", state.SlimWhenCovered, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				SlimWhenCovered = on
			});
			return on;
		}), SelectRow("When the island opens", "Last tab opens the card on the tab you were on when it closed, even after a restart. Music always opens on the music card, or on the widgets while nothing is playing. A tab you have turned off is skipped.", new(string, string)[2]
		{
			("last", Loc.T("Last tab")),
			("main", Loc.T("Music"))
		}, (state.OpenOn == "main") ? "main" : "last", delegate(string key)
		{
			Update((Settings s) => s with
			{
				OpenOn = key
			});
		})));
		stackPanel = Page("Gaming");
		stackPanel.Children.Add(Section("While a game is running"));
		Grid grid = Row("Game strip", "In fullscreen games show a slim FPS, CPU, GPU, RAM and network strip instead of hiding. Set the game to borderless or windowed fullscreen: in exclusive fullscreen nothing can draw over it.", state.GamerOverlay, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				GamerOverlay = on
			});
			return on;
		});
		ToggleSwitch overlaySwitch = grid.Children.OfType<ToggleSwitch>().First();
		(Grid? fpsRow, string? fpsNote) = FpsPermission(context);
		stackPanel.Children.Add(Group(new UIElement?[5] { Row("Hide in fullscreen apps and games", "", state.HideInFullscreen, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				HideInFullscreen = on
			});
			return on;
		}), grid, Row("Show it everywhere", "", state.GameStripEverywhere, delegate(bool on)
		{
			if (on && !overlaySwitch.IsOn)
			{
				overlaySwitch.Set(on: true, animate: true);
			}
			Update((Settings s) => s with
			{
				GameStripEverywhere = on,
				GamerOverlay = (s.GamerOverlay || on)
			});
			return on;
		}), Row("Every fullscreen app", "Show the strip over any app in fullscreen, browsers and videos too, not only over games. A per-app rule still decides for its app.", state.GameStripFullscreen, delegate(bool on)
		{
			if (on && !overlaySwitch.IsOn)
			{
				overlaySwitch.Set(on: true, animate: true);
			}
			Update((Settings s) => s with
			{
				GameStripFullscreen = on,
				GamerOverlay = (s.GamerOverlay || on)
			});
			return on;
		}), fpsRow }.OfType<UIElement>().ToArray()));
		if (fpsNote != null)
		{
			stackPanel.Children.Add(CardNote(fpsNote));
		}
		stackPanel = Page("Gaming");
		stackPanel.Children.Add(Section("What the strip shows"));
		Border overlayItems = Group(Row("FPS", "", state.OverlayFps, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				OverlayFps = on
			});
			return on;
		}), Row("CPU", "", state.OverlayCpu, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				OverlayCpu = on
			});
			return on;
		}), Row("GPU", "", state.OverlayGpu, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				OverlayGpu = on
			});
			return on;
		}), Row("RAM", "", state.OverlayRam, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				OverlayRam = on
			});
			return on;
		}), Row("Network", "", state.OverlayNetwork, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				OverlayNetwork = on
			});
			return on;
		}), Row("Upload", "", state.OverlayUpload, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				OverlayUpload = on
			});
			return on;
		}), Row("Clock", "", state.OverlayClock, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				OverlayClock = on
			});
			return on;
		}), Row("Usage bars", "", state.OverlayBars, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				OverlayBars = on
			});
			return on;
		}), ChoiceRow("Strip background", "Black reads over any game. Glass keeps the island's glass over the game, which asks a little more of your PC. None shows only the numbers, with a soft shadow.", new global::_003C_003Ez__ReadOnlyArray<(string, string)>(new(string, string)[3]
		{
			("black", "Black"),
			("glass", "Glass"),
			("none", "None")
		}), StripLook.KeyOf(StripLook.Parse(state.GameStripBackground)), delegate(string key)
		{
			Update((Settings s) => s with
			{
				GameStripBackground = key
			});
		}));
		stackPanel.Children.Add(overlayItems);
		stackPanel.Children.Add(CardNote("The strip shrinks to fit what you keep; turn everything off and it stays hidden in games."));
		Applies(overlayItems, state.GamerOverlay);
		overlaySwitch.Toggled += delegate(bool on)
		{
			Applies(overlayItems, on);
		};
		AddResourceSaverSection(Page("Gaming"), state, Update);
		stackPanel = Page("Appearance");
		stackPanel.Children.Add(Section("Appearance"));
		(string, string)[] options = new(string, string)[2]
		{
			("Island", "Island"),
			("Notch", "Notch")
		};
		Grid grid2 = SliderRow("Glass blur", "", state.GlassBlur, 0, 100, delegate(int n)
		{
			Update((Settings s) => s with
			{
				GlassBlur = n
			});
		}, "%");
		grid2.Visibility = ((!Theme.IsLiquidGlass(state.Surface)) ? Visibility.Collapsed : Visibility.Visible);
		Grid topGap = SliderRow("Distance from top", "", state.TopGap, 0, 60, delegate(int n)
		{
			Update((Settings s) => s with
			{
				TopGap = n
			});
		}, " px");
		Applies(topGap, state.Shape != IslandShape.Notch);
		Grid pet = ChoiceRow("Pet", "", new global::_003C_003Ez__ReadOnlyArray<(string, string)>(new(string, string)[3]
		{
			("cat", "Cat"),
			("dog", "Dog"),
			("bunny", "Bunny")
		}), IdleFace.KeyOf(IdleFace.ParsePet(state.IdlePet)), delegate(string key)
		{
			Update((Settings s) => s with
			{
				IdlePet = key
			});
		});
		Applies(pet, IdleFace.Parse(state.IdleShows) == IdleFaceKind.Pet);
		stackPanel.Children.Add(Group(ChoiceRow("Shape", "", options, state.Shape.ToString(), delegate(string key)
		{
			Update((Settings s) => s with
			{
				Shape = Enum.Parse<IslandShape>(key)
			});
			Applies(topGap, key != "Notch");
		}), topGap, SelectRow("When resting, show", "", new global::_003C_003Ez__ReadOnlyArray<(string, string)>(new(string, string)[9]
		{
			("empty", Loc.T("Nothing, just the island")),
			("time", Loc.T("Time")),
			("date", Loc.T("Date")),
			("weather", Loc.T("Weather")),
			("timeweather", Loc.T("Time and weather")),
			("battery", Loc.T("Battery")),
			("computer", Loc.T("CPU and temperature")),
			("event", Loc.T("Next event")),
			("pet", Loc.T("A pet"))
		}), IdleFace.KeyOf(IdleFace.Parse(state.IdleShows)), delegate(string key)
		{
			Update((Settings s) => s with
			{
				IdleShows = key
			});
			Applies(pet, IdleFace.Parse(key) == IdleFaceKind.Pet);
		}), pet, SliderRow("Size", "The pill, the card and its text scale together.", state.Size, 70, 150, delegate(int n)
		{
			Update((Settings s) => s with
			{
				Size = n
			});
		}, "%"), SliderRow("Open size", "How big the island grows when it opens. The resting pill stays the same; the open card, its text and controls scale with this.", state.OpenSize, 80, 130, delegate(int n)
		{
			Update((Settings s) => s with
			{
				OpenSize = n
			});
		}, "%"), AnimationSpeedRow(state, Update), SmoothnessRow(state, Update), ChoiceRow("Visualizer", "", new global::_003C_003Ez__ReadOnlyArray<(string, string)>(new(string, string)[2]
		{
			("pixels", "Pixels"),
			("bars", "Bars")
		}), state.Visualizer, delegate(string key)
		{
			Update((Settings s) => s with
			{
				Visualizer = key
			});
		}), SliderRow("Corners", "", state.CornerRoundness, 0, 100, delegate(int n)
		{
			Update((Settings s) => s with
			{
				CornerRoundness = n
			});
		}, "%"), WithNote(SelectRow("Surface", Loc.T(AcrylicBackdrop.IsSupported ? "Glass bends and blurs what's behind the island; Acrylic shows the desktop softly blurred; Graphite is a lighter black; OLED is true black with its pixels off." : "Glass bends and blurs what's behind the island; Graphite is a lighter black; OLED is true black with its pixels off.") + " " + Loc.T("Lavender, Peach, Sakura and Pink glass bring their own accent and edge colour."), Theme.Surfaces.Select(((string Key, string Label) o) => (o.Key, Loc.T(o.Label))).ToArray(), state.Surface, delegate(string key)
		{
			if (SurfaceSafety.IsSeeThrough(key) && !SurfaceSafety.IsSeeThrough((_shared ?? state).Surface) && !Ask("See-through surface", "See-through surfaces read the screen behind the island and use more graphics memory. On a PC with limited resources this can make Moku close. Use it anyway?", "Use it", "Cancel"))
			{
				Rebuild();
			}
			else
			{
				SurfaceTrial.Begin(key);
				Update((Settings s) => s with
				{
					Surface = key,
					Accent = (Theme.MatchingAccent(key) ?? s.Accent)
				});
				// No window rebuild: the live preview has already taken the new surface; only the glass
				// note and, for the soft themes, the accent swatch follow it here.
				RefreshAppearance(Page("Appearance"), key, Theme.MatchingAccent(key));
				RecolourControls(key, (_shared ?? state).Accent);
			}
		}), "Glass and Pink glass don't show in screenshots or recordings: Windows keeps them out of every capture. Choose another surface to show the island in your screenshots and videos.", Theme.IsLiquidGlass(state.Surface)), grid2, Tagged(SwatchRow("Accent", Loc.T("Colours the visualizer, progress and level bars.") + " " + Loc.T("With Album colours behind the music card, the card takes the cover's colours."), OfferedAccents(), state.Accent, (string key) => AccentColor(state.Surface, key), delegate(string key)
		{
			Update((Settings s) => s with
			{
				Accent = key
			});
			RecolourControls((_shared ?? state).Surface, key);
		}), AccentSwatchesTag)));
		stackPanel = Page("Appearance");
		stackPanel.Children.Add(Section("Music card"));
		_musicBackgroundRow = ChoiceRow("Background", "", new global::_003C_003Ez__ReadOnlyArray<(string, string)>(new(string, string)[2]
		{
			("album", "Album colours"),
			("plain", "Plain")
		}), MusicCardStyle.AlbumBackground(state.MusicBackground) ? "album" : "plain", delegate(string key)
		{
			Update((Settings s) => s with
			{
				MusicBackground = key
			});
		});
		// Six styles: a pop-up, so nothing wraps.
		stackPanel.Children.Add(Group(_musicBackgroundRow, SelectRow("Progress bar", "", new(string, string)[6]
		{
			("wave", Loc.T("Wave")),
			("pixels", Loc.T("Pixels")),
			("comet", Loc.T("Comet")),
			("shape", Loc.T("Song shape")),
			("simple", Loc.T("Simple")),
			("hearts", Loc.T("Hearts"))
		}, MusicCardStyle.Bar(state.ProgressBar), delegate(string key)
		{
			Update((Settings s) => s with
			{
				ProgressBar = key
			});
		})));
		stackPanel = Page("Island");
		stackPanel.Children.Add(Section("Placement"));
		Grid edgeMargin = SliderRow("Edge margin", "", state.EdgeMargin, 0, 600, delegate(int n)
		{
			Update((Settings s) => s with
			{
				EdgeMargin = n
			});
		}, " px");
		FrameworkElement row2 = edgeMargin;
		IslandPosition position = state.Position;
		bool applies = (uint)(position - 1) <= 1u;
		Applies(row2, applies);
		Grid sideHeight = SliderRow("Height on the side", "", state.SidePositionPercent, 0, 100, delegate(int n)
		{
			Update((Settings s) => s with
			{
				SidePosition = n
			});
		}, "%");
		Applies(sideHeight, OnSide(state.Position));
		Grid grid3 = ChoiceRow("Monitor", "The screen the island shows on. Main display follows the one Windows calls main. A screen that is unplugged hands the island to the main display until it is back.", MonitorChoices(state.Monitor ?? ""), state.Monitor ?? "", delegate(string key)
		{
			Update((Settings s) => s with
			{
				Monitor = key
			});
		}, 460.0);
		Applies(grid3, context.MonitorCount > 1 || !string.IsNullOrEmpty(state.Monitor));
		// Position as two pop-ups: which edge of the screen, and where along the top edge. The setting
		// keeps its five values (Left, Center, Right, LeftEdge, RightEdge).
		string topAlign = (OnSide(state.Position) ? "Center" : state.Position.ToString());
		Grid alignRow = null;
		Action<IslandPosition> setPosition = delegate(IslandPosition next)
		{
			Update((Settings s) => s with
			{
				Position = next
			});
			Applies(edgeMargin, (uint)(next - 1) <= 1u);
			Applies(sideHeight, OnSide(next));
			Applies(alignRow, !OnSide(next));
		};
		Grid edgeRow = SelectRow("Screen edge", "Where the island sits: along the top edge, or upright against the left or right side, where it opens sideways into the same card. On a side another screen touches, the island stays at the top.", new(string, string)[3]
		{
			("top", Loc.T("Top")),
			("left", Loc.T("Left")),
			("right", Loc.T("Right"))
		}, (state.Position == IslandPosition.LeftEdge) ? "left" : ((state.Position == IslandPosition.RightEdge) ? "right" : "top"), delegate(string key)
		{
			setPosition(key switch
			{
				"left" => IslandPosition.LeftEdge,
				"right" => IslandPosition.RightEdge,
				_ => Enum.Parse<IslandPosition>(topAlign)
			});
		});
		alignRow = SelectRow("Alignment", "", new(string, string)[3]
		{
			("Left", Loc.T("Left")),
			("Center", Loc.T("Center")),
			("Right", Loc.T("Right"))
		}, topAlign, delegate(string key)
		{
			topAlign = key;
			setPosition(Enum.Parse<IslandPosition>(key));
		});
		Applies(alignRow, !OnSide(state.Position));
		stackPanel.Children.Add(Group(edgeRow, alignRow, edgeMargin, sideHeight, grid3, Row("Hidden until hover", "Nothing on screen until you rest the pointer on the island's edge, where it would be; then the card opens as usual. Volume, notifications, reminders and a call or recording in progress still show.", state.HiddenUntilHover, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				HiddenUntilHover = on
			});
			return on;
		}), SliderRow("Open delay", "", state.HoverDelayMs, 0, 1500, delegate(int n)
		{
			Update((Settings s) => s with
			{
				HoverDelayMs = n
			});
		}, Unit("ms")), Row("Reverse scrolling on the island", "The wheel turns the island's tabs, lists and music volume the other way. Turn it on if you reversed your wheel in your mouse's own app or in Windows, and the island still goes the opposite way to everything else.", state.ReverseIslandScroll, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				ReverseIslandScroll = on
			});
			return on;
		}), Row("Every monitor", (context.MonitorCount > 1) ? "" : "Only one monitor is connected right now.", state.AllMonitors, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				AllMonitors = on
			});
			return on;
		}, context.MonitorCount > 1 || state.AllMonitors)));
		stackPanel = Page("Taskbar");
		stackPanel.Children.Add(Section("Moku taskbar"));
		Grid sideTuck = Row("Auto-hide it while the island is on a side", "", state.AutoHideTaskbarOnSide, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				AutoHideTaskbarOnSide = on
			});
			return on;
		});
		Grid hideBar = Row("Hide the taskbar", "Takes Windows' taskbar off the screen, so the island is all there is at the edges and windows get the full height. Start still opens with the Windows key, and Moku's settings with the gear in the open island. The taskbar comes back as it was when you turn this off or Moku closes.", state.HideTaskbar, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				HideTaskbar = on
			});
			Applies(sideTuck, !on);
			return on;
		});
		Border trayIcons = Group(Row("Show every tray icon", "", state.TaskbarAllTrayIcons, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				TaskbarAllTrayIcons = on
			});
			return on;
		}), RowShell("Choose which icons show", "With the setting above off, the taskbar shows the icons turned on under Other system tray icons in Windows' taskbar settings, and keeps the rest behind the arrow.", SmallButton("Open Windows settings", delegate
		{
			OpenUri("ms-settings:taskbar");
		})));
		Grid barStyle = ChoiceRow("Style", "How your apps, tray and clock sit along the bottom.", new (string, string)[4]
		{
			("grouped", "Grouped"),
			("dock", "Dock at the edge"),
			("minimal", "Minimal bar"),
			("macos", "Floating Dock")
		}, global::Moku.Core.Taskbar.BarStyles.KeyOf(global::Moku.Core.Taskbar.BarStyles.Parse(state.TaskbarStyle)), delegate(string key)
		{
			Update((Settings s) => s with
			{
				TaskbarStyle = key
			});
		}, 360.0);
		// Where the tray, quick settings and clock live: on the bar, or in a small capsule at the top
		// right beside the island.
		Grid trayPlace = ChoiceRow("Tray, quick settings and clock", "", new (string, string)[2]
		{
			("bar", "On the taskbar"),
			("top", "Top right")
		}, (state.TrayPlacement == "top") ? "top" : "bar", delegate(string key)
		{
			Update((Settings s) => s with
			{
				TrayPlacement = key
			});
		});
		ApplyOwnBar(state.CustomTaskbar);
		stackPanel.Children.Add(Group(Row("Moku taskbar", "A notch along the bottom of your main screen in place of Windows' taskbar, in the island's look: Start, your pinned and open apps, the song playing and the timer, the tray, quick settings and the clock. Windows stop above it. Right-click an app to pin it. Windows' taskbar comes back as it was when you turn this off or Moku closes.", state.CustomTaskbar, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				CustomTaskbar = on
			});
			ApplyOwnBar(on);
			return on;
		}), barStyle, trayPlace));
		stackPanel = Page("Taskbar");
		stackPanel.Children.Add(Section("System tray"));
		stackPanel.Children.Add(trayIcons);
		stackPanel = Page("Taskbar");
		stackPanel.Children.Add(Section("Windows' taskbar"));
		stackPanel.Children.Add(Group(hideBar, sideTuck));
		stackPanel = Page("Island");
		stackPanel.Children.Add(Section("HUDs"));
		UIElementCollection children = stackPanel.Children;
		UIElement[] obj = new UIElement[6]
		{
			Row("Volume", "", state.ShowVolumeHud, delegate(bool on)
			{
				Update((Settings s) => s with
				{
					ShowVolumeHud = on
				});
				return on;
			}),
			null,
			null,
			null,
			null,
			null
		};
		// When Windows' own popup could not be found yet, the card says so underneath.
		Func<bool>? isVolumeFlyoutHidden = context.IsVolumeFlyoutHidden;
		bool flyoutMissing = state.ReplaceVolumeFlyout && isVolumeFlyoutHidden != null && !isVolumeFlyoutHidden();
		obj[1] = Row("Hide the Windows volume popup", "", state.ReplaceVolumeFlyout, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				ReplaceVolumeFlyout = on
			});
			return on;
		});
		obj[2] = Row("Brightness", "", state.ShowBrightnessHud, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				ShowBrightnessHud = on
			});
			return on;
		});
		obj[3] = Row("Battery", "Charging, unplugged and low battery.", state.ShowBatteryHud, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				ShowBatteryHud = on
			});
			return on;
		});
		obj[4] = Row("Bluetooth devices", "", state.ShowBluetoothHud, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				ShowBluetoothHud = on
			});
			return on;
		});
		obj[5] = Row("Caps Lock and Num Lock", "", state.ShowLockKeysHud, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				ShowLockKeysHud = on
			});
			return on;
		});
		children.Add(Group(obj));
		if (flyoutMissing)
		{
			children.Add(CardNote("Windows' own volume popup has not been found on this PC yet, so it may still show next to the island. Change the volume once to look again."));
		}
		stackPanel = Page("Panels");
		stackPanel.Children.Add(Section("Notifications"));
		// Mirroring needs Windows' notification access, which only packaged apps get. Without it the
		// row and its details stay out of the card, and one line under the card says why.
		string? notificationsWhy = ((!context.IsPackaged) ? "Mirroring notifications isn't available: Windows lets only packaged apps read them." : ((!context.NotificationsAllowed) ? "Allow Moku under Settings > Privacy > Notifications, then restart." : null));
		bool flag = context.IsPackaged && context.NotificationsAllowed;
		// The shortest hold: a notice with more text stays longer (NoticeDuration.ForText), up to 15 s.
		Grid notificationTime = SliderRow("Notification time", "The minimum: longer text stays longer.", NoticeDuration.Clamp(state.NotificationSeconds), 2, 15, delegate(int n)
		{
			Update((Settings s) => s with
			{
				NotificationSeconds = n,
				NotificationTimeRule = NoticeDuration.Rule
			});
		}, Unit("s"));
		Applies(notificationTime, flag && state.MirrorNotifications);
		Grid onlyInIsland = RowShell("Only in the island", "Windows still shows its own banner for each app. To see an app's notifications only in the island, open that app in Windows' notification settings and turn off Show notification banners. Leave its notifications on.", SmallButton("Open Windows settings", delegate
		{
			OpenUri("ms-settings:notifications");
		}));
		Applies(onlyInIsland, flag && state.MirrorNotifications);
		Grid mirrorRow = Row("Mirror notifications", "", state.MirrorNotifications && flag, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				MirrorNotifications = on
			});
			Applies(notificationTime, on);
			Applies(onlyInIsland, on);
			return on;
		}, flag);
		Applies(mirrorRow, flag);
		stackPanel.Children.Add(Group(mirrorRow, notificationTime, onlyInIsland, Row("Notifications tab", "", state.NotificationsPanel, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				NotificationsPanel = on
			});
			return on;
		})));
		if (notificationsWhy != null)
		{
			stackPanel.Children.Add(CardNote(notificationsWhy));
		}
		stackPanel = Page("Panels");
		stackPanel.Children.Add(Section("Files and clipboard"));
		// A tab's detail rows show only while its switch is on.
		Grid capturesToShelf = Row("Add captures to Files", "", state.CapturesToShelf, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				CapturesToShelf = on
			});
			return on;
		});
		Applies(capturesToShelf, state.ShelfEnabled);
		Grid copiedTextOnPhone = Row("Copied text on the phone", "The page your phone opens also shows the last few things you copied on this PC, each with a Copy button. Only while the code is open, only on your Wi-Fi. Password managers' copies never show.", state.PhoneShareCopiedText, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				PhoneShareCopiedText = on
			});
			return on;
		});
		Applies(copiedTextOnPhone, state.PhoneShare);
		List<FrameworkElement> clipboardDetails = new List<FrameworkElement>();
		stackPanel.Children.Add(Group(Row("Files tab", "Drop files on the island to park them, drag them out into any app, or send them to your phone. Cleared when Moku quits.", state.ShelfEnabled, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				ShelfEnabled = on
			});
			Applies(capturesToShelf, on);
			return on;
		}), capturesToShelf, Row("Send to phone", "Send to phone in the Files tab shows a code. Scan it on the same Wi-Fi to download those files, or send photos, files and text to this PC. Received files go to Downloads\\Moku and into the Files tab. No account, nothing leaves your network.", state.PhoneShare, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				PhoneShare = on
			});
			Applies(copiedTextOnPhone, on);
			return on;
		}), copiedTextOnPhone, Row("Clipboard history", "Keeps copied text in the island, even across a restart, encrypted for your Windows account. Pin a line to keep it for good. Password managers' copies are skipped.", state.ClipboardEnabled, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				ClipboardEnabled = on
			});
			foreach (FrameworkElement detail in clipboardDetails)
			{
				Applies(detail, on);
			}
			return on;
		}), Tracked(clipboardDetails, ChoiceRow("Clipboard layout", "", new global::_003C_003Ez__ReadOnlyArray<(string, string)>(new(string, string)[2]
		{
			("cards", "Cards"),
			("list", "List")
		}), state.ClipboardList ? "list" : "cards", delegate(string key)
		{
			Update((Settings s) => s with
			{
				ClipboardList = (key == "list")
			});
		})), Tracked(clipboardDetails, NumberRow("Entries to keep", "Pinned entries do not count, and stay until you remove them.", state.ClipboardHistorySize, 3, 50, delegate(int n)
		{
			Update((Settings s) => s with
			{
				ClipboardHistorySize = n
			});
		})), Tracked(clipboardDetails, NumberRow("Hours to keep them", "", state.ClipboardKeepHours, 1, 720, delegate(int n)
		{
			Update((Settings s) => s with
			{
				ClipboardKeepHours = n
			});
		}))));
		// Snippets live in the Clipboard tab, so they go with it.
		stackPanel.Children.Add(Tracked(clipboardDetails, Section("Snippets")));
		stackPanel.Children.Add(Tracked(clipboardDetails, (FrameworkElement)SnippetsEditor(() => (_shared ?? state).Snippets, delegate(IReadOnlyList<Snippet> list)
		{
			Update((Settings s) => s with
			{
				Snippets = list
			});
		})));
		foreach (FrameworkElement detail in clipboardDetails)
		{
			Applies(detail, state.ClipboardEnabled);
		}
		stackPanel = Page("Island");
		stackPanel.Children.Add(Section("Live activities"));
		Grid grid4 = Row("Sensor indicator", "", state.ShowPrivacyIndicator, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				ShowPrivacyIndicator = on
			});
			return on;
		});
		stackPanel.Children.Add(Group(Row("Downloads", "", state.ShowDownloadActivity, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				ShowDownloadActivity = on
			});
			return on;
		}), grid4));
		// Apps that never light the sensor dot: a list table of their own, shown while the dot is on.
		stackPanel.Children.Add(Section("Ignore these apps"));
		Border sensorIgnore = SensorIgnoreList(state, Update, context);
		stackPanel.Children.Add(sensorIgnore);
		TextBlock sensorIgnoreNote = PageNote("Rest the pointer on the dot in the open island to see which app is using the microphone, camera or screen. Apps added here never light it.");
		stackPanel.Children.Add(sensorIgnoreNote);
		AppliesBlock(state.ShowPrivacyIndicator, sensorIgnore, sensorIgnoreNote);
		grid4.Children.OfType<ToggleSwitch>().First().Toggled += delegate(bool on)
		{
			AppliesBlock(on, sensorIgnore, sensorIgnoreNote);
		};
		stackPanel = Page("Island");
		stackPanel.Children.Add(Section("Now playing"));
		(Grid musicFrom, TextBlock musicAppsHeading, Border musicApps) = MediaSourcesList(state, Update, context);
		stackPanel.Children.Add(Group(Row("Lyrics", "The line being sung, under the progress bar. To find it, the title, artist, album and length of whatever is playing (browser videos too) go to LRCLIB (lrclib.net), once per song. Off, nothing about what you play leaves your PC.", state.ShowLyrics, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				ShowLyrics = on
			});
			return on;
		}), Row("Show the song title in the closed island", "", state.TitleInPill, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				TitleInPill = on
			});
			return on;
		}), musicFrom));
		stackPanel.Children.Add(musicAppsHeading);
		stackPanel.Children.Add(musicApps);
		// Widgets: the island's widgets, a gallery, the desktop clock; each widget's own settings open
		// in a sheet (SettingsWindow.Widgets.cs).
		stackPanel = Page("Widgets");
		AddWidgetsPage(stackPanel, state, () => _shared ?? state, Update, context);
		stackPanel = Page("Calls");
		stackPanel.Children.Add(Section("Calls"));
		stackPanel.Children.Add(Group(Row("Call timer", "", state.ShowCallActivity, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				ShowCallActivity = on
			});
			return on;
		}), Row("Microphone HUD", "", state.ShowMicHud, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				ShowMicHud = on
			});
			return on;
		}), Row("Call tab", "A tab for calls: the call timer, the meeting clock, mute, your speaker and microphone, and a camera mirror that opens only when you press Preview. The camera is released the moment the tab closes.", state.CameraEnabled, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				CameraEnabled = on
			});
			return on;
		}), Row("Meeting clock", "In a call that overlaps a calendar event, the pill shows how long the meeting has left.", state.MeetingCountdown, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				MeetingCountdown = on
			});
			return on;
		})));
		stackPanel = Page("Streaming");
		stackPanel.Children.Add(Section("On stream"));
		stackPanel.Children.Add(Group(CaptureRow(state, Update)));
		stackPanel.Children.Add(Section("OBS Studio"));
		FrameworkElement obsStatus = null;
		FrameworkElement obsAuto = null;
		FrameworkElement obsPort = null;
		FrameworkElement obsPassword = null;
		bool obsOn = state.ObsEnabled;
		bool autoOn = state.ObsAuto;
		Grid grid6 = Row("Connect to OBS", "", state.ObsEnabled, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				ObsEnabled = on
			});
			obsOn = on;
			SyncObsRows();
			return on;
		});
		obsStatus = ObsStatusRow();
		obsAuto = Row("Use OBS's own settings", "", state.ObsAuto, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				ObsAuto = on
			});
			autoOn = on;
			SyncObsRows();
			return on;
		});
		obsPort = NumberRow("Port", "", state.ObsPort, 1, 65535, delegate(int n)
		{
			Update((Settings s) => s with
			{
				ObsPort = n
			});
		});
		obsPassword = TextRow("Password", "", state.ObsPassword, delegate(string text)
		{
			Update((Settings s) => s with
			{
				ObsPassword = text
			});
		}, 200.0, placeholder: "None");
		SyncObsRows();
		stackPanel.Children.Add(Group(grid6, obsStatus, obsAuto, obsPort, obsPassword));
		AddChatSection(Page("Streaming"), state, Update);
		AddAssistantPage(Page("Assistant"), state, Update);
		AddAgentsPage(Page("AI agents"), state, Update);
		stackPanel = Page("Panels");
		stackPanel.Children.Add(Section("Controls"));
		stackPanel.Children.Add(Group(Row("Controls tab", "", state.ControlsPanel, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				ControlsPanel = on
			});
			return on;
		})));
		stackPanel = Page("Panels");
		stackPanel.Children.Add(Section("Web"));
		Border extensions = ExtensionsList(() => (_shared ?? state).WebExtensions, delegate(IReadOnlyList<BrowserExtension> list)
		{
			Update((Settings s) => s with
			{
				WebExtensions = list
			});
		});
		stackPanel.Children.Add(Group(Row("Web tab", "YouTube Music, YouTube and Spotify in a small browser under the island. Sign in once and it stays. Open any page in it and press Add site to pin it as a tile.", state.WebPanel, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				WebPanel = on
			});
			Applies(extensions, on);
			return on;
		})));
		// Extensions work in the Web drawer only, so they show while the Web tab is on.
		stackPanel.Children.Add(Section("Extensions"));
		stackPanel.Children.Add(extensions);
		Applies(extensions, state.WebPanel);
		stackPanel = Page("Panels");
		stackPanel.Children.Add(Section("PC Deck"));
		stackPanel.Children.Add(Group(Row("Deck tab", "Turn your phone into a trackpad, remote and app launcher for this PC by scanning a code. It stays off until you turn it on in the tab, and you allow each phone here. Add more apps from the phone: Apps, then Add.", state.DeckPanel, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				DeckPanel = on
			});
			return on;
		})));
		stackPanel.Children.Add(Section("Launcher"));
		stackPanel.Children.Add(Group(Row("Launcher tab", "Screenshot, snip and screen recording buttons, and six slots that open your apps. Screenshots go to Pictures\\Screenshots, recordings to Videos\\Moku; the notice after each one opens the file.", state.LauncherPanel, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				LauncherPanel = on
			});
			return on;
		}), Row("Record your microphone", "", state.RecordMicrophone, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				RecordMicrophone = on
			});
			return on;
		}), Row("Record the PC's sound", "", state.RecordPcSound, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				RecordPcSound = on
			});
			return on;
		})));
		// Six app slots as tiles in one row; the slots also serve their hotkeys and the phone Deck, so
		// they stay whether or not the Launcher tab is on.
		stackPanel.Children.Add(Section("App slots"));
		stackPanel.Children.Add(SlotTiles(state, delegate(int i, string path)
		{
			Update((Settings s) => s with
			{
				LaunchApps = SetSlot(s.LaunchApps, i, path)
			});
		}));
		stackPanel.Children.Add(PageNote("Click a slot to put an app, file, folder or shortcut in it; right-click it to clear it. An empty slot in the card opens the same list."));
		stackPanel = Page("Tools");
		stackPanel.Children.Add(Section("Video and photo"));
		stackPanel.Children.Add(Group(Row("Night light warning", "When Photoshop, Lightroom, Premiere, Resolve, Capture One, Affinity, GIMP, Krita or Blender is in front with Night light on, the island says so; one click turns it off.", state.ColorWorkWarning, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				ColorWorkWarning = on
			});
			return on;
		}), Row("Media info on drop", "", state.MediaInfoOnDrop, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				MediaInfoOnDrop = on
			});
			return on;
		})));
		stackPanel.Children.Add(PageNote("The colour picker is on Ctrl+Alt+C; change the shortcut under Keys."));
		stackPanel.Children.Add(Section("Export folders"));
		stackPanel.Children.Add(FoldersList(state.ExportFolders, delegate(string folders)
		{
			Update((Settings s) => s with
			{
				ExportFolders = folders
			});
		}));
		stackPanel.Children.Add(PageNote("Where your editor writes its renders. A file growing there shows in the pill with its size, speed and time, and a HUD says when it is done."));
		stackPanel = Page("Tools");
		stackPanel.Children.Add(Section("Scripts and builds"));
		stackPanel.Children.Add(Group(Row("Notify endpoint", "Lets your scripts and builds put a line on the island, a tile in the card, or a finished file in the Files tab. Only programs on this PC can reach it; browsers are refused. Examples below.", state.NotifyEndpoint, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				NotifyEndpoint = on
			});
			return on;
		}), NumberRow("Port", "", state.NotifyPort, 1024, 65535, delegate(int n)
		{
			Update((Settings s) => s with
			{
				NotifyPort = n
			});
		})));
		stackPanel.Children.Add(Section("Examples"));
		stackPanel.Children.Add(CodeCard($"curl \"http://127.0.0.1:{state.NotifyPort}/notify?title=Build&body=failed\"", $"curl \"http://127.0.0.1:{state.NotifyPort}/tile?id=ci&title=main&value=passing&state=ok\"", "Moku.exe --tile ci main passing", "Moku.exe --shelf C:\\renders\\final.mp4"));
		stackPanel = Page("Island");
		stackPanel.Children.Add(Section("Battery"));
		stackPanel.Children.Add(Group(Row("Time left", "Windows' estimate under the percentage in the battery HUD.", state.ShowBatteryEstimate, delegate(bool on)
		{
			Update((Settings s) => s with
			{
				ShowBatteryEstimate = on
			});
			return on;
		})));
		// "Hide from screenshots and recordings" lives on Streaming only.
		stackPanel = Page("Gaming");
		stackPanel.Children.Add(Section("Per-app rules"));
		stackPanel.Children.Add(RulesList(() => (_shared ?? state).AppRules, delegate(IReadOnlyList<AppRule> rules)
		{
			Update((Settings s) => s with
			{
				AppRules = rules
			});
		}));
		AddKeysPage(Page("Keys"), () => _shared ?? state, Update);
		AddAboutPage(Page("About"), context);
		_indexPage = null;
		ScrollViewer scroll = new ScrollViewer
		{
			VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
			PanningMode = PanningMode.VerticalOnly
		};
		_scroll = scroll;
		// No fade under the toolbar: it gets a hairline once the page scrolls under it.
		FrameworkElement element = FadeEdges(scroll, 22.0, ContentBg, topFade: false);
		StackPanel stackPanel2 = new StackPanel
		{
			Margin = new Thickness(10.0, 0.0, 10.0, 16.0)
		};
		string[] order = new string[15]
		{
			"General", "Accessibility", "Appearance", "Island", "Taskbar", "Panels", "Widgets", "Calls", "Streaming", "Gaming",
			"Assistant", "AI agents", "Tools", "Keys", "About"
		};
		foreach (var (echoPage, echoPanel) in pages)
		{
			DropEchoedSections(echoPage, echoPanel);
			TidySpacing(echoPanel);
		}
		pages.Sort(((string Name, StackPanel Panel) x, (string Name, StackPanel Panel) y) => Rank(x.Name).CompareTo(Rank(y.Name)));
		List<(string Name, Button Button, UIElement Pixel)> tabs = new List<(string, Button, UIElement)>();
		var (element2, searchInput) = SearchBox();
		Border previewHost = new Border
		{
			Margin = new Thickness(Look.ContentMargin, 8.0, Look.ContentMargin, 0.0),
			MaxWidth = Look.ContentMaxWidth,
			Child = preview,
			Visibility = Visibility.Collapsed
		};
		StackPanel before = null;
		searchInput.TextChanged += delegate
		{
			string text2 = searchInput.Text.Trim();
			if (text2.Length == 0)
			{
				if (before != null)
				{
					scroll.Content = before;
					before = null;
				}
				Border border = previewHost;
				bool flag2;
				switch (_page)
				{
				case "Appearance":
				case "Island":
					flag2 = true;
					break;
				default:
					flag2 = false;
					break;
				}
				border.Visibility = ((!flag2) ? Visibility.Collapsed : Visibility.Visible);
			}
			else
			{
				if (before == null)
				{
					before = scroll.Content as StackPanel;
				}
				previewHost.Visibility = Visibility.Collapsed;
				foreach (var item10 in tabs)
				{
					Button item = item10.Button;
					UIElement item2 = item10.Pixel;
					item.Background = System.Windows.Media.Brushes.Transparent;
					item.Foreground = Text;
					item.FontWeight = FontWeights.Normal;
					item2.Visibility = Visibility.Hidden;
				}
				scroll.Content = SearchResults(text2, delegate(string page, FrameworkElement row)
				{
					before = null;
					ShowPage(page);
					Reveal(scroll, row);
				});
				scroll.ScrollToTop();
			}
		};
		searchInput.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Escape && searchInput.Text.Length > 0)
			{
				searchInput.Text = "";
				e.Handled = true;
			}
		};
		foreach (var item11 in pages)
		{
			string item3 = item11.Name;
			(UIElement Content, UIElement Pixel) tuple2 = TabContent(item3);
			UIElement item4 = tuple2.Content;
			UIElement item5 = tuple2.Pixel;
			// The sidebar reads as four groups (system, surfaces, scenarios, keys and about), as in macOS.
			bool startsGroup = item3 == "Island" || item3 == "Calls" || item3 == "Keys";
			Button button2 = new Button
			{
				Content = item4,
				HorizontalContentAlignment = HorizontalAlignment.Stretch,
				Height = Look.SidebarItemHeight,
				Padding = new Thickness(6.0, 0.0, 8.0, 0.0),
				Margin = new Thickness(0.0, startsGroup ? Look.SidebarGroupGap : 0.0, 0.0, 0.0),
				Background = System.Windows.Media.Brushes.Transparent,
				Foreground = Text,
				BorderThickness = new Thickness(0.0),
				FontFamily = Font,
				FontSize = Look.SidebarTextSize,
				Cursor = Cursors.Hand,
				FocusVisualStyle = FocusRingStyle(Look.SidebarItemRadius),
				Template = SidebarTemplate()
			};
			AutomationProperties.SetName(button2, Loc.T(item3));
			string pageName = item3;
			button2.Click += delegate
			{
				ShowPage(pageName);
			};
			tabs.Add((item3, button2, item5));
			stackPanel2.Children.Add(button2);
		}
		// macOS layout: the sidebar runs the full window height (on Mica Alt where Windows has it,
		// #262626 otherwise): a 52 px head, the search field, then the pages. The page column has a
		// 52 px toolbar with the page title, which gets a hairline once the page scrolls under it.
		// With Mica, Windows draws its own caption buttons at the toolbar's right end (the toolbar
		// stays see-through for that); without, the toolbar has a close button of its own.
		ScrollViewer sideScroll = new ScrollViewer
		{
			VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
			PanningMode = PanningMode.VerticalOnly,
			Focusable = false,
			Content = stackPanel2
		};
		SmoothScroll.Attach(sideScroll);
		// The search field sits 12 px from the top, as in System Settings; it lies inside the caption
		// band Windows drags by, so it takes its own clicks there.
		Border sideHead = new Border
		{
			Height = 12.0,
			Background = System.Windows.Media.Brushes.Transparent
		};
		element2.Margin = new Thickness(10.0, 0.0, 10.0, 10.0);
		WindowChrome.SetIsHitTestVisibleInChrome(element2, true);
		WindowChrome.SetIsHitTestVisibleInChrome(searchInput, true);
		DockPanel sideDock = new DockPanel();
		DockPanel.SetDock(sideHead, Dock.Top);
		sideDock.Children.Add(sideHead);
		DockPanel.SetDock(element2, Dock.Top);
		sideDock.Children.Add(element2);
		sideDock.Children.Add(OverlayScrollbar(sideScroll));
		Border element3 = new Border
		{
			Width = Look.SidebarWidth,
			Child = sideDock,
			Background = (MicaShell ? SidebarTint : (_glassTheme ? System.Windows.Media.Brushes.Transparent : Look.SidebarFallback))
		};
		DockPanel dockPanel2 = new DockPanel();
		DockPanel.SetDock(previewHost, Dock.Top);
		dockPanel2.Children.Add(previewHost);
		dockPanel2.Children.Add(element);
		Look.Text(toolbarTitle, Look.ToolbarTitleSize, FontWeights.SemiBold, Text, 20.0);
		toolbarTitle.TextWrapping = TextWrapping.NoWrap;
		toolbarTitle.TextTrimming = TextTrimming.CharacterEllipsis;
		toolbarTitle.VerticalAlignment = VerticalAlignment.Center;
		toolbarTitle.Margin = new Thickness(Look.ContentMargin, 0.0, MicaShell ? 150.0 : 56.0, 0.0);
		// The toolbar is opaque content grey, one surface with the page below (a hairline only once
		// the page scrolls under it); Windows' caption buttons sit at its right end on the same grey.
		Grid toolbarBand = new Grid
		{
			Height = Look.ToolbarHeight,
			Background = ((MicaShell || _glassTheme) ? System.Windows.Media.Brushes.Transparent : ContentBg)
		};
		if (MicaShell)
		{
			// DWM draws its caption buttons only where the window is see-through, so the grey leaves
			// their 138 × 32 corner open; DWM fills it with the same grey (DWMWA_CAPTION_COLOR).
			toolbarBand.Children.Add(new Border
			{
				Background = ContentBg,
				Margin = new Thickness(0.0, 0.0, CaptionButtonsWidth, 0.0)
			});
			toolbarBand.Children.Add(new Border
			{
				Background = ContentBg,
				Margin = new Thickness(0.0, CaptionButtonsHeight, 0.0, 0.0)
			});
		}
		toolbarBand.Children.Add(toolbarTitle);
		if (!MicaShell)
		{
			// Without Mica there are no Windows caption buttons: a close button of our own, as Windows
			// 11 draws one: 46 × 32 in the corner, a thin 10 px cross, red with a white cross on hover.
			Button close = new Button
			{
				Content = CaptionGlyph("M 0,0 L 10,10 M 10,0 L 0,10"),
				Width = 46.0,
				Height = 32.0,
				HorizontalAlignment = HorizontalAlignment.Right,
				VerticalAlignment = VerticalAlignment.Top,
				Background = System.Windows.Media.Brushes.Transparent,
				BorderThickness = new Thickness(0.0),
				Foreground = Text,
				FocusVisualStyle = FocusRingStyle(0.0),
				Template = CaptionButtonTemplate(closing: true),
				ToolTip = Loc.T("Close")
			};
			AutomationProperties.SetName(close, Loc.T("Close"));
			close.Click += delegate(object s, RoutedEventArgs _)
			{
				Window.GetWindow((DependencyObject)s)?.Close();
			};
			toolbarBand.Children.Add(close);
		}
		// Dragging: with Mica the top 46 px are Windows' caption; elsewhere (and for the rest of the
		// band) the toolbar and the sidebar head move the window themselves.
		MouseButtonEventHandler drag = delegate(object s, MouseButtonEventArgs e)
		{
			if (e.ButtonState == MouseButtonState.Pressed)
			{
				try
				{
					Window.GetWindow((DependencyObject)s)?.DragMove();
				}
				catch (InvalidOperationException)
				{
				}
			}
		};
		toolbarBand.MouseLeftButtonDown += drag;
		sideHead.MouseLeftButtonDown += drag;
		Border pageLayer = new Border
		{
			Background = ContentBg,
			BorderBrush = System.Windows.Media.Brushes.Transparent,
			BorderThickness = new Thickness(0.0, 1.0, 0.0, 0.0),
			Child = dockPanel2
		};
		RenderOptions.SetClearTypeHint(pageLayer, ClearTypeHint.Enabled);
		scroll.ScrollChanged += delegate
		{
			pageLayer.BorderBrush = ((scroll.VerticalOffset > 0.5) ? Line : System.Windows.Media.Brushes.Transparent);
		};
		DockPanel mainColumn = new DockPanel();
		DockPanel.SetDock(toolbarBand, Dock.Top);
		mainColumn.Children.Add(toolbarBand);
		mainColumn.Children.Add(pageLayer);
		Border columnLayer = new Border
		{
			// Transparent with Mica only so the caption-button corner stays see-through; the
			// toolbar's grey and the page layer cover everything else.
			Background = ((MicaShell || _glassTheme) ? System.Windows.Media.Brushes.Transparent : ContentBg),
			BorderBrush = Line,
			BorderThickness = new Thickness(1.0, 0.0, 0.0, 0.0),
			Child = mainColumn
		};
		DockPanel dockPanel3 = new DockPanel();
		DockPanel.SetDock(element3, Dock.Left);
		dockPanel3.Children.Add(element3);
		dockPanel3.Children.Add(columnLayer);
		ShowPage(pages[0].Name);
		(string, double)? keep = _keep;
		if (keep.HasValue)
		{
			(string Page, double Offset) keep2 = keep.GetValueOrDefault();
			if (pages.Any<(string, StackPanel)>(((string Name, StackPanel Panel) p) => p.Name == keep2.Page))
			{
				ShowPage(keep2.Page);
				scroll.Loaded += delegate
				{
					scroll.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, (Action)delegate
					{
						scroll.ScrollToVerticalOffset(keep2.Offset);
					});
				};
				return dockPanel3;
			}
		}
		(string, string)? startAt = StartAt;
		if (startAt.HasValue)
		{
			(string Page, string Section) start = startAt.GetValueOrDefault();
			if (pages.Any<(string, StackPanel)>(((string Name, StackPanel Panel) p) => p.Name == start.Page))
			{
				StartAt = null;
				ShowPage(start.Page);
				string heading = Loc.T(start.Section);
				scroll.Loaded += delegate
				{
					scroll.Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)delegate
					{
						if (scroll.Content is Panel panel)
						{
							TextBlock textBlock4 = panel.Children.OfType<TextBlock>().FirstOrDefault((TextBlock t) => string.Equals(t.Text, heading, StringComparison.OrdinalIgnoreCase));
							if (textBlock4 != null)
							{
								double y2 = textBlock4.TransformToAncestor(panel).Transform(new System.Windows.Point(0.0, 0.0)).Y;
								scroll.ScrollToVerticalOffset(Math.Max(0.0, y2 - 8.0));
							}
						}
					});
				};
			}
		}
		return dockPanel3;
		void ApplyOwnBar(bool own)
		{
			Applies(hideBar, !own);
			Applies(sideTuck, !own && !state.HideTaskbar);
			Applies(trayIcons, own);
			Applies(barStyle, own);
			Applies(trayPlace, own);
		}
		static bool OnSide(IslandPosition p)
		{
			if ((uint)(p - 3) <= 1u)
			{
				return true;
			}
			return false;
		}
		StackPanel Page(string name)
		{
			_indexPage = name;
			foreach (var (text3, result) in pages)
			{
				if (text3 == name)
				{
					return result;
				}
			}
			// One centred column, at most 600 px of content with 20 px margins (macOS System Settings
			// proportions). The page title lives in the toolbar above; the in-page one stays in the
			// tree (index 0) but never shows.
			StackPanel stackPanel3 = new StackPanel
			{
				Margin = new Thickness(Look.ContentMargin, 12.0, Look.ContentMargin, 28.0),
				MaxWidth = Look.ContentMaxWidth,
				Background = System.Windows.Media.Brushes.Transparent
			};
			UIElement pageHeader = PageHeader(name);
			pageHeader.Visibility = Visibility.Collapsed;
			stackPanel3.Children.Add(pageHeader);
			stackPanel3.MouseDown += delegate
			{
				Keyboard.ClearFocus();
			};
			pages.Add((name, stackPanel3));
			return stackPanel3;
		}
		int Rank(string name)
		{
			int num2 = Array.IndexOf(order, name);
			if (num2 < 0)
			{
				return order.Length;
			}
			return num2;
		}
		void ShowPage(string name)
		{
			CommitStaged();
			_page = name;
			toolbarTitle.Text = Loc.T(name);
			Border border2 = previewHost;
			bool flag3;
			switch (name)
			{
			case "Appearance":
			case "Island":
				flag3 = true;
				break;
			default:
				flag3 = false;
				break;
			}
			border2.Visibility = ((!flag3) ? Visibility.Collapsed : Visibility.Visible);
			if (searchInput.Text.Length > 0)
			{
				searchInput.Text = "";
			}
			foreach (var item12 in tabs)
			{
				string item6 = item12.Name;
				Button item7 = item12.Button;
				UIElement item8 = item12.Pixel;
				bool flag4 = item6 == name;
				// The selected page: its tile colour, soft (multicolour), or the accent (SidebarSelection).
				(System.Windows.Media.Brush Fill, System.Windows.Media.Brush Text) selection = SidebarSelection(item6);
				item7.Background = (flag4 ? selection.Fill : System.Windows.Media.Brushes.Transparent);
				item7.Foreground = (flag4 ? selection.Text : Text);
				item7.FontWeight = FontWeights.Normal;
				item8.Visibility = Visibility.Collapsed;
			}
			foreach (var (text4, content) in pages)
			{
				if (text4 == name)
				{
					scroll.Content = content;
					scroll.ScrollToTop();
				}
			}
		}
		void SyncObsRows()
		{
			Applies(obsStatus, obsOn);
			Applies(obsAuto, obsOn);
			Applies(obsPort, obsOn && !autoOn);
			Applies(obsPassword, obsOn && !autoOn);
		}
		void Update(Func<Settings, Settings> change)
		{
			Settings settings4 = _shared ?? state;
			state = change(settings4);
			_shared = state;
			onChange(Counted(change));
			_lastShow = (state, context, onChange);
			preview?.Apply(state, settings4);
		}
	}

	private static Grid StartupRow(SettingsContext context)
	{
		ToggleSwitch toggle = null;
		int asked = 0;
		Grid grid = Row("Run at startup", "", context.IsStartupEnabled(), delegate(bool on)
		{
			int request = ++asked;
			Dispatcher currentDispatcher = Dispatcher.CurrentDispatcher;
			Hand((Task<bool>)(_startupChange = _startupChange.ContinueWith((Task _) => context.SetStartup(on), TaskScheduler.Default)), currentDispatcher, delegate(bool effective)
			{
				if (request == asked && toggle != null)
				{
					ToggleSwitch toggleSwitch = toggle;
					if (toggleSwitch.IsOn != effective)
					{
						toggleSwitch.Set(effective, animate: true);
					}
				}
			}, "Run at startup", null);
			return on;
		});
		toggle = grid.Children.OfType<ToggleSwitch>().First();
		return grid;
	}

	// The FPS counter's one-time permission. A row with Allow… only while it is needed; once granted,
	// nothing (it just works), or a footnote until the next sign-in applies it.
	private static (Grid? Row, string? Note) FpsPermission(SettingsContext context)
	{
		if (context.HasFpsPermission())
		{
			return (Row: null, Note: null);
		}
		if (context.IsFpsGroupMember())
		{
			return (Row: null, Note: "Permission granted. Windows applies it at your next sign-in: sign out and back in (or restart), then the strip shows FPS.");
		}
		TextBlock status = Label("", Muted, 11.5, null);
		Button button = null;
		button = SmallButton("Allow…", delegate
		{
			button.IsEnabled = false;
			status.Text = Loc.T("Waiting for Windows…");
			OffThread(status.Dispatcher, context.GrantFpsPermission, delegate(bool ok)
			{
				status.Text = (ok ? Loc.T("Added. Sign out and back in, then the strip shows FPS.") : Loc.T("Not added (the prompt was declined or failed)."));
				button.IsEnabled = !ok;
			}, "FPS permission", delegate
			{
				status.Text = Loc.T("Not added (the prompt was declined or failed).");
				button.IsEnabled = true;
			});
		});
		StackPanel stackPanel = new StackPanel();
		stackPanel.Children.Add(button);
		stackPanel.Children.Add(status);
		return (Row: RowShell("FPS counter", "Needs a one-time permission: adds you to the Performance Log Users group (Windows asks for admin approval once).", stackPanel), Note: null);
	}

	private static IReadOnlyList<HotkeyBinding> SetHotkey(IReadOnlyList<HotkeyBinding> bindings, string action, string gesture)
	{
		List<HotkeyBinding> list = new List<HotkeyBinding>();
		list.AddRange(bindings.Where((HotkeyBinding b) => b.Action != action));
		list.Add(new HotkeyBinding(action, gesture));
		return new global::_003C_003Ez__ReadOnlyList<HotkeyBinding>(list);
	}

	// The version string, for the About page (the settings window has no title bar to show it in;
	// TitleBar below is only used by the Getting started tour now).
	internal static string VersionText => AppVersion();

	private static UIElement TitleBar(string subtitle = "Settings")
	{
		Grid grid = new Grid();
		grid.Height = 56.0;
		grid.Background = System.Windows.Media.Brushes.Transparent;
		grid.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs _)
		{
			Window.GetWindow((DependencyObject)s)?.DragMove();
		};
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(22.0, 0.0, 0.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		BitmapImage bitmapImage = LogoImage();
		if (bitmapImage != null)
		{
			stackPanel.Children.Add(new System.Windows.Controls.Image
			{
				Source = bitmapImage,
				Width = 26.0,
				Height = 26.0,
				Margin = new Thickness(0.0, 0.0, 10.0, 0.0),
				VerticalAlignment = VerticalAlignment.Center
			});
		}
		TextBlock textBlock = Label("Moku", Text, 15.0, FontWeights.Bold);
		textBlock.VerticalAlignment = VerticalAlignment.Center;
		stackPanel.Children.Add(textBlock);
		TextBlock element = new TextBlock
		{
			Text = AppVersion(),
			Foreground = Faint,
			FontFamily = Mono,
			FontSize = 10.5,
			Margin = new Thickness(10.0, 1.0, 0.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		stackPanel.Children.Add(element);
		grid.Children.Add(stackPanel);
		Button button = new Button
		{
			Content = Icon(LucideIcon.X, 16.0),
			Width = 32.0,
			Height = 32.0,
			Margin = new Thickness(0.0, 0.0, 14.0, 0.0),
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Center,
			Background = System.Windows.Media.Brushes.Transparent,
			BorderThickness = new Thickness(0.0),
			Foreground = Muted,
			FontSize = 14.0,
			Cursor = Cursors.Hand
		};
		button.Template = FlatButtonTemplate();
		button.ToolTip = Loc.T("Close");
		AutomationProperties.SetName(button, Loc.T("Close"));
		button.Click += delegate(object s, RoutedEventArgs _)
		{
			Window.GetWindow((DependencyObject)s)?.Close();
		};
		grid.Children.Add(button);
		return grid;
	}

	private static ControlTemplate FlatButtonTemplate()
	{
		// The button's own fill (a local value) stays; hover lightens it and a press darkens it with an
		// overlay, so the same template serves quiet, accent and icon-only buttons.
		if (_flatButtonTemplate != null)
		{
			return _flatButtonTemplate;
		}
		FrameworkElementFactory root = new FrameworkElementFactory(typeof(Grid), "root");
		FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(Border));
		frameworkElementFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(Look.ControlRadius));
		frameworkElementFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
		frameworkElementFactory.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
		frameworkElementFactory.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
		root.AppendChild(frameworkElementFactory);
		FrameworkElementFactory overlay = new FrameworkElementFactory(typeof(Border), "overlay");
		overlay.SetValue(Border.CornerRadiusProperty, new CornerRadius(Look.ControlRadius));
		overlay.SetValue(Border.BackgroundProperty, System.Windows.Media.Brushes.Transparent);
		root.AppendChild(overlay);
		FrameworkElementFactory frameworkElementFactory2 = new FrameworkElementFactory(typeof(ContentPresenter));
		frameworkElementFactory2.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
		frameworkElementFactory2.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
		frameworkElementFactory2.SetValue(FrameworkElement.MarginProperty, new TemplateBindingExtension(Control.PaddingProperty));
		root.AppendChild(frameworkElementFactory2);
		ControlTemplate obj = new ControlTemplate(typeof(Button))
		{
			VisualTree = root
		};
		Trigger trigger = new Trigger
		{
			Property = UIElement.IsMouseOverProperty,
			Value = true
		};
		trigger.Setters.Add(new Setter(Border.BackgroundProperty, Look.HoverOverlay, "overlay"));
		obj.Triggers.Add(trigger);
		Trigger pressed = new Trigger
		{
			Property = ButtonBase.IsPressedProperty,
			Value = true
		};
		pressed.Setters.Add(new Setter(Border.BackgroundProperty, Look.PressedOverlay, "overlay"));
		obj.Triggers.Add(pressed);
		Trigger disabled = new Trigger
		{
			Property = UIElement.IsEnabledProperty,
			Value = false
		};
		disabled.Setters.Add(new Setter(UIElement.OpacityProperty, Look.DisabledOpacity, "root"));
		obj.Triggers.Add(disabled);
		obj.Seal();
		_flatButtonTemplate = obj;
		return obj;
	}

	private static ControlTemplate? _flatButtonTemplate;

	private static ControlTemplate? _bareButtonTemplate;

	// A button that draws only its content (on its own Background, for hit testing): for a glyph or a
	// picture that must still be a real button, with its focus ring, Enter and Space, and a UIA name.
	internal static ControlTemplate BareButtonTemplate()
	{
		if (_bareButtonTemplate != null)
		{
			return _bareButtonTemplate;
		}
		FrameworkElementFactory root = new FrameworkElementFactory(typeof(Border));
		root.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
		FrameworkElementFactory content = new FrameworkElementFactory(typeof(ContentPresenter));
		content.SetValue(FrameworkElement.HorizontalAlignmentProperty, new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
		content.SetValue(FrameworkElement.VerticalAlignmentProperty, new TemplateBindingExtension(Control.VerticalContentAlignmentProperty));
		root.AppendChild(content);
		ControlTemplate template = new ControlTemplate(typeof(ButtonBase))
		{
			VisualTree = root
		};
		template.Seal();
		_bareButtonTemplate = template;
		return template;
	}

	private static ControlTemplate SidebarTemplate()
	{
		// A sidebar item: 32 px, 6 px corners; the selected one is filled (a local Background set by
		// ShowPage), any item under the pointer gets a faint highlight on top.
		FrameworkElementFactory root = new FrameworkElementFactory(typeof(Grid));
		FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(Border));
		frameworkElementFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(Look.SidebarItemRadius));
		frameworkElementFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
		root.AppendChild(frameworkElementFactory);
		FrameworkElementFactory hover = new FrameworkElementFactory(typeof(Border), "hover");
		hover.SetValue(Border.CornerRadiusProperty, new CornerRadius(Look.SidebarItemRadius));
		hover.SetValue(Border.BackgroundProperty, System.Windows.Media.Brushes.Transparent);
		root.AppendChild(hover);
		FrameworkElementFactory frameworkElementFactory2 = new FrameworkElementFactory(typeof(ContentPresenter));
		frameworkElementFactory2.SetValue(FrameworkElement.HorizontalAlignmentProperty, new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
		frameworkElementFactory2.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
		frameworkElementFactory2.SetValue(FrameworkElement.MarginProperty, new TemplateBindingExtension(Control.PaddingProperty));
		root.AppendChild(frameworkElementFactory2);
		ControlTemplate obj = new ControlTemplate(typeof(Button))
		{
			VisualTree = root
		};
		Trigger trigger = new Trigger
		{
			Property = UIElement.IsMouseOverProperty,
			Value = true
		};
		trigger.Setters.Add(new Setter(Border.BackgroundProperty, Look.RowHover, "hover"));
		obj.Triggers.Add(trigger);
		return obj;
	}

	private static TextBlock Section(string text)
	{
		// One typeface throughout, as macOS does: group titles are 13/18 semibold above their card,
		// lined up with the row text inside it.
		TextBlock textBlock = new TextBlock
		{
			Text = Loc.T(text),
			Margin = new Thickness(Look.TextInset, Look.BlockGap, Look.TextInset, Look.HeaderToCard),
			TextWrapping = TextWrapping.Wrap,
			Tag = SectionTag
		};
		Look.Text(textBlock, Look.GroupTitleSize, FontWeights.SemiBold, Text, 18.0);
		return textBlock;
	}

	// Secondary text between cards: a footnote under a card or an intro above one, 12/16, lined up
	// with the row text. TidySpacing gives it its gaps (6 px to its card, 20 px to the next block).
	private static TextBlock Footer(string text)
	{
		TextBlock textBlock = Label(text, Muted, Look.CaptionSize, null);
		Look.Text(textBlock, Look.CaptionSize, FontWeights.Normal, Muted, 16.0);
		textBlock.Margin = new Thickness(Look.TextInset, Look.CardToFooter, Look.TextInset, 0.0);
		textBlock.Tag = FooterTag;
		return textBlock;
	}

	// The footnote that belongs to the card just above it: the longer explanation of its rows, small
	// secondary text under the card. It shows and hides with that card.
	private static TextBlock CardNote(string english)
	{
		TextBlock note = Footer(english);
		note.Tag = CardNoteTag;
		return note;
	}

	// A card with its footnote, for adding to a page in one go.
	private static FrameworkElement[] WithCardNote(Border card, string english)
	{
		return new FrameworkElement[2]
		{
			card,
			CardNote(english)
		};
	}

	private static void AddAll(Panel page, params FrameworkElement[] blocks)
	{
		foreach (FrameworkElement block in blocks)
		{
			page.Children.Add(block);
		}
	}

	private const string CardNoteTag = "card-note";

	private const string SectionTag = "section";

	private const string FooterTag = "footer";

	private const string EchoTag = "echo";

	// Runs once a page is built. Cards whose rows are all hidden go, with their titles. A group title
	// that only repeats the page title, or the first row right under it, is noise: at the top of the
	// page it collapses, further down it becomes a plain gap so the cards around it don't touch.
	// Either way it stays in the tree, so jumping to a section by name still finds it.
	private static void DropEchoedSections(string page, Panel panel)
	{
		foreach (UIElement child in panel.Children)
		{
			if (child is Border { Child: StackPanel rows } card && card.Background == GroupFill)
			{
				RefreshGroup(rows, card);
			}
		}
		string title = Loc.T(page);
		for (int i = 0; i < panel.Children.Count; i++)
		{
			if (!(panel.Children[i] is TextBlock { Tag: SectionTag } section))
			{
				continue;
			}
			string text = section.Text;
			bool echo = string.Equals(text, title, StringComparison.CurrentCultureIgnoreCase);
			if (!echo && i + 1 < panel.Children.Count)
			{
				echo = string.Equals(FirstRowTitle(panel.Children[i + 1]), text, StringComparison.CurrentCultureIgnoreCase);
			}
			if (!echo)
			{
				continue;
			}
			section.Tag = EchoTag;
			if (i <= 1)
			{
				section.Visibility = Visibility.Collapsed;
			}
			else
			{
				section.Height = 0.0;
				section.ClipToBounds = true;
				section.Margin = new Thickness(0.0, Look.BlockGap, 0.0, 0.0);
			}
		}
	}

	private enum Block
	{
		None,
		Header,
		Card,
		Intro,
		Footer,
		Other
	}

	// One spacing system for every page (4-pt grid, macOS System Settings rhythm): group title →
	// card 6, card → its footnote 6, anything → the next group 20. Loose explanatory text lines up
	// with the text inside the cards (12 px in) and reads as secondary.
	private static void TidySpacing(Panel panel)
	{
		// Margins are given by position in the page, hidden blocks included: Applies() hides and
		// shows rows, cards and their titles later, and they must come back with the right gaps.
		Block previous = Block.None;
		double inset = Look.TextInset;
		for (int i = 1; i < panel.Children.Count; i++)
		{
			if (!(panel.Children[i] is FrameworkElement element) || (element.Visibility == Visibility.Collapsed && element.Tag is EchoTag))
			{
				continue;
			}
			double top = ((previous == Block.None) ? 0.0 : Look.BlockGap);
			if (element is TextBlock { Tag: SectionTag } || (element is TextBlock spacer && spacer.Height == 0.0))
			{
				element.Margin = new Thickness(inset, top, inset, (element.Height == 0.0) ? 0.0 : Look.HeaderToCard);
				previous = Block.Header;
			}
			else if (element is Border { Child: StackPanel } card && card.Background == GroupFill)
			{
				card.Margin = new Thickness(0.0, (previous == Block.Header || previous == Block.Intro) ? 0.0 : top, 0.0, 0.0);
				previous = Block.Card;
			}
			else if (element is TextBlock note && note.FontSize <= 13.5)
			{
				// Explanations read as secondary 12/16 text; a coloured note (a warning) keeps its colour.
				if (note.Foreground == Text || note.Foreground == Muted || note.Foreground == Faint)
				{
					note.Foreground = Muted;
				}
				Look.Text(note, Look.CaptionSize, note.FontWeight, note.Foreground, 16.0);
				note.TextWrapping = TextWrapping.Wrap;
				if (previous == Block.Card)
				{
					note.Margin = new Thickness(inset, Look.CardToFooter, inset, 0.0);
					previous = Block.Footer;
				}
				else
				{
					note.Margin = new Thickness(inset, (previous == Block.Header) ? 0.0 : top, inset, 8.0);
					previous = Block.Intro;
				}
			}
			else
			{
				Thickness margin = element.Margin;
				element.Margin = new Thickness(margin.Left, (previous == Block.Header || previous == Block.Intro) ? 0.0 : top, margin.Right, 0.0);
				previous = Block.Other;
			}
		}
	}

	private static string? FirstRowTitle(UIElement element)
	{
		if (element is Border { Child: StackPanel rows } && rows.Children.Count > 0 && rows.Children[0] is Grid row && row.Children.Count > 0 && row.Children[0] is StackPanel text && text.Children.Count > 0 && text.Children[0] is TextBlock first)
		{
			return HeadingText(first);
		}
		return null;
	}

	private static System.Windows.Media.Brush Freeze(byte r, byte g, byte b, byte a)
	{
		SolidColorBrush solidColorBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(a, r, g, b));
		solidColorBrush.Freeze();
		return solidColorBrush;
	}

	private static IReadOnlyList<string> SetSlot(IReadOnlyList<string> apps, int index, string path)
	{
		string[] array = new string[6];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = ((i < apps.Count) ? apps[i] : "");
		}
		array[index] = path;
		return array;
	}

	private static TextBlock Label(string text, System.Windows.Media.Brush brush, double size, FontWeight? weight = null)
	{
		return new TextBlock
		{
			Text = Loc.T(text),
			Foreground = brush,
			FontSize = size,
			FontWeight = (weight ?? FontWeights.Normal),
			FontFamily = Font,
			TextWrapping = TextWrapping.Wrap
		};
	}

	private static System.Windows.Media.Brush Freeze(byte r, byte g, byte b)
	{
		SolidColorBrush solidColorBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(r, g, b));
		solidColorBrush.Freeze();
		return solidColorBrush;
	}

	private static StackPanel CustomAgentSetupPanel(string name, int port)
	{
		string text = CustomAgents.Setup(name, port);
		TextBox textBox = DarkTextBox(text, double.NaN);
		textBox.FontFamily = Mono;
		textBox.FontSize = 11.0;
		textBox.IsReadOnly = true;
		textBox.TextWrapping = TextWrapping.NoWrap;
		textBox.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
		textBox.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
		textBox.HorizontalAlignment = HorizontalAlignment.Stretch;
		TextBlock status = Label("", Muted, 11.5, null);
		status.Margin = new Thickness(10.0, 0.0, 0.0, 0.0);
		status.VerticalAlignment = VerticalAlignment.Center;
		Button element = SmallButton("Copy", delegate
		{
			try
			{
				Clipboard.SetText(text);
				status.Text = Loc.T("Copied. Paste it into your agent.");
			}
			catch (Exception ex) when (((ex is ExternalException || ex is InvalidOperationException) ? 1 : 0) != 0)
			{
				status.Text = Loc.T("Couldn't reach the clipboard. Try again.");
			}
		});
		TextBlock textBlock = Label("Run a line from your agent at each moment, or press Test to see how it will look.", Muted, 11.5, null);
		textBlock.Margin = new Thickness(0.0, 0.0, 0.0, 6.0);
		StackPanel element2 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 8.0, 0.0, 0.0),
			Children = 
			{
				(UIElement)element,
				(UIElement)status
			}
		};
		return new StackPanel
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 14.0),
			Children = 
			{
				(UIElement)textBlock,
				(UIElement)textBox,
				(UIElement)element2
			}
		};
	}

	private static async Task SendTest(string name, int port, TextBlock status)
	{
		string url = CustomAgents.ReportUrl(name, port) + "&session=test";
		try
		{
			bool flag = false;
			for (int attempt = 0; attempt < 5; attempt++)
			{
				if (flag)
				{
					break;
				}
				await Task.Delay(400);
				using HttpResponseMessage httpResponseMessage = await LocalHttp.PostAsync(url + "&event=working&detail=" + Uri.EscapeDataString(Loc.T("Testing the connection")), new StringContent(""));
				httpResponseMessage.EnsureSuccessStatusCode();
				flag = httpResponseMessage.StatusCode == HttpStatusCode.Accepted;
			}
			if (!flag)
			{
				await status.Dispatcher.InvokeAsync(() => status.Text = Loc.T("The island isn't listening for this name. Is Show AI agents on?"));
				return;
			}
			await Task.Delay(TimeSpan.FromSeconds(4L));
			using HttpResponseMessage done = await LocalHttp.PostAsync(url + "&event=done", new StringContent(""));
			done.EnsureSuccessStatusCode();
			await status.Dispatcher.InvokeAsync(() => status.Text = Loc.T("Sent: it showed as working, then done."));
		}
		catch (Exception ex) when (((ex is HttpRequestException || ex is TaskCanceledException) ? 1 : 0) != 0)
		{
			Log.Write("Custom agent test: " + ex.Message);
			await status.Dispatcher.InvokeAsync(() => status.Text = Loc.T("The island didn't answer. Is the notify endpoint's port in use?"));
		}
	}

	private static System.Windows.Media.FontFamily Brand(string family, string fallback)
	{
		try
		{
			if (Directory.Exists(BrandFonts.Folder))
			{
				return new System.Windows.Media.FontFamily(new Uri(BrandFonts.Folder.TrimEnd('\\') + "\\"), "./#" + family + ", " + fallback);
			}
		}
		catch (Exception ex)
		{
			Log.Write("Settings font " + family + ": " + ex.Message);
		}
		return new System.Windows.Media.FontFamily(fallback);
	}

	private static void UsePaperForSelection(System.Windows.Media.Color accent)
	{
		AccentPixel = Freeze(accent.R, accent.G, accent.B, byte.MaxValue);
		UseControlAccent(accent);
	}

	// macOS uses one accent for the default button, selection, switches, sliders and the focus ring,
	// and the user picks it. Moku does the same with the island's accent: White (the default) gives a
	// neutral graphite look, like macOS's Graphite accent; a colour tints the controls. On the settings
	// thread the brushes are live, so picking a new accent recolours the open windows without a rebuild.
	// After an accent or surface change: the window controls take the new accent at once.
	private static void RecolourControls(string surface, string accent)
	{
		Theme theme = Theme.Resolve(surface, accent);
		UseControlAccent(System.Windows.Media.Color.FromRgb(theme.Accent.Red, theme.Accent.Green, theme.Accent.Blue));
	}

	private static void UseControlAccent(System.Windows.Media.Color island)
	{
		int spread = Math.Max(island.R, Math.Max(island.G, island.B)) - Math.Min(island.R, Math.Min(island.G, island.B));
		// White or a near-grey: "multicolour", as macOS does: a white primary button with near-black
		// text (17:1), green switches (6.9:1 on the card), a white slider, a cyan focus ring (7:1), a
		// neutral list selection, and blue for links and selected text. A colour: that one colour for
		// all of them, with near-black or white text on it, whichever reads better.
		bool multicolour = spread < 28;
		System.Windows.Media.Color white = System.Windows.Media.Color.FromRgb(0xF5, 0xF5, 0xF7);
		System.Windows.Media.Color cyan = System.Windows.Media.Color.FromRgb(0x64, 0xD2, 0xFF);
		System.Windows.Media.Color control = (multicolour ? white : island);
		System.Windows.Media.Color onControl = ((Contrast(control, Look.InkColor) >= Contrast(control, System.Windows.Media.Colors.White)) ? Look.InkColor : System.Windows.Media.Colors.White);
		// A mid-tone accent (a Windows accent can be anything) may leave both under 4.5:1; pure black
		// always reaches it where near-black does not.
		if (onControl == Look.InkColor && Contrast(control, onControl) < 4.5)
		{
			onControl = System.Windows.Media.Colors.Black;
		}
		System.Windows.Media.Color hover = (multicolour ? System.Windows.Media.Colors.White : Mix(control, System.Windows.Media.Colors.White, 0.14));
		System.Windows.Media.Color pressed = (multicolour ? System.Windows.Media.Color.FromRgb(0xE5, 0xE5, 0xEA) : Mix(control, System.Windows.Media.Colors.Black, 0.14));
		System.Windows.Media.Color focus = (multicolour ? cyan : control);
		Look.Multicolour = multicolour;
		Look.AccentColor = control;
		// Brushes used inside templates get frozen by WPF; those are replaced, the rest recoloured in place.
		bool live = Ui().CheckAccess();
		Look.Accent = Recolour(Look.Accent, control, live);
		Look.AccentHover = Recolour(Look.AccentHover, hover, live);
		Look.AccentPressed = Recolour(Look.AccentPressed, pressed, live);
		Look.OnAccent = Recolour(Look.OnAccent, onControl, live);
		Look.SwitchOn = Recolour(Look.SwitchOn, multicolour ? System.Windows.Media.Color.FromRgb(0x30, 0xD1, 0x58) : control, live);
		Look.SliderFill = Recolour(Look.SliderFill, control, live);
		Look.FocusRing = Recolour(Look.FocusRing, System.Windows.Media.Color.FromArgb(0xB3, focus.R, focus.G, focus.B), live);
		Look.FieldRing = Recolour(Look.FieldRing, System.Windows.Media.Color.FromArgb(0x73, focus.R, focus.G, focus.B), live);
		Look.FieldFocusBorder = Recolour(Look.FieldFocusBorder, focus, live);
		Look.Selection = Recolour(Look.Selection, multicolour ? System.Windows.Media.Color.FromRgb(0x63, 0x63, 0x66) : control, live);
		Accent = Look.Accent;
		AccentHover = Look.AccentHover;
		OnAccent = Look.OnAccent;
		OnAccentHover = Look.OnAccent;
		if (multicolour)
		{
			// Links and accent text: #409CFF, 4.9:1.
			AccentText = Look.Link;
		}
		// Selected text in fields: blue in multicolour, the accent otherwise.
		System.Windows.Media.Color highlight = (multicolour ? System.Windows.Media.Color.FromRgb(0x40, 0x9C, 0xFF) : control);
		AccentPixel = Freeze(highlight.R, highlight.G, highlight.B, byte.MaxValue);
		// Fields built from now on take the new focus colours.
		_fieldTemplate = null;
		_secretTemplate = null;
		ToggleSwitch.UseAccent(Look.SwitchOn);
		GlassSlider.UseAccent(Look.SliderFill);
		static System.Windows.Media.Brush Recolour(System.Windows.Media.Brush current, System.Windows.Media.Color colour, bool keepLive)
		{
			if (keepLive && current is SolidColorBrush { IsFrozen: false } brush && brush.Dispatcher.CheckAccess())
			{
				brush.Color = colour;
				return brush;
			}
			SolidColorBrush solidColorBrush = new SolidColorBrush(colour);
			if (!keepLive)
			{
				solidColorBrush.Freeze();
			}
			return solidColorBrush;
		}
	}

	private static System.Windows.Media.Color Mix(System.Windows.Media.Color a, System.Windows.Media.Color b, double t)
	{
		return System.Windows.Media.Color.FromRgb((byte)((double)(int)a.R + (double)(b.R - a.R) * t), (byte)((double)(int)a.G + (double)(b.G - a.G) * t), (byte)((double)(int)a.B + (double)(b.B - a.B) * t));
	}

	// WCAG 2.2 contrast ratio of two opaque colours (relative luminance, sRGB).
	private static double Contrast(System.Windows.Media.Color a, System.Windows.Media.Color b)
	{
		double la = Luminance(a);
		double lb = Luminance(b);
		return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
		static double Luminance(System.Windows.Media.Color c)
		{
			return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
		}
		static double Channel(byte v)
		{
			double s = (double)(int)v / 255.0;
			return (s <= 0.04045) ? (s / 12.92) : Math.Pow((s + 0.055) / 1.055, 2.4);
		}
	}

	// The selected sidebar row. Multicolour: the page's own tile colour at 30 % over the sidebar (a
	// dark tile is lifted to systemGray first, so the row still stands out), white text at 8:1 or
	// more. A colourful accent: that colour, with the text that reads best on it.
	private static (System.Windows.Media.Brush Fill, System.Windows.Media.Brush Text) SidebarSelection(string page)
	{
		if (!Look.Multicolour)
		{
			return (Fill: Look.Accent, Text: Look.OnAccent);
		}
		System.Windows.Media.Color tile = PageTile(page);
		System.Windows.Media.Color sidebar = System.Windows.Media.Color.FromRgb(0x23, 0x23, 0x25);
		if (Contrast(tile, sidebar) < 2.0)
		{
			tile = Look.GraphiteAccent;
		}
		System.Windows.Media.Color fill = Mix(sidebar, tile, 0.3);
		return (Fill: Freeze(fill.R, fill.G, fill.B, byte.MaxValue), Text: System.Windows.Media.Brushes.White);
	}

	private static FrameworkElement Icon(LucideIcon icon, double size = 17.0)
	{
		System.Windows.Shapes.Rectangle rectangle = new System.Windows.Shapes.Rectangle();
		rectangle.Width = size;
		rectangle.Height = size;
		rectangle.OpacityMask = new ImageBrush(IconMask(icon, size));
		rectangle.SnapsToDevicePixels = true;
		rectangle.SetBinding(Shape.FillProperty, new Binding("Foreground")
		{
			RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Control), 1)
		});
		return rectangle;
	}

	private static ImageSource IconMask(LucideIcon icon, double size)
	{
		int num = (int)Math.Ceiling(size * 3.0);
		if (IconMasks.TryGetValue((icon, num), out ImageSource value))
		{
			return value;
		}
		using SKBitmap sKBitmap = new SKBitmap(new SKImageInfo(num, num, SKColorType.Bgra8888, SKAlphaType.Premul));
		using (SKCanvas sKCanvas = new SKCanvas(sKBitmap))
		{
			sKCanvas.Clear(SKColors.Transparent);
			Lucide.Draw(sKCanvas, icon, SKRect.Create(0f, 0f, num, num), SKColors.White);
		}
		BitmapSource bitmapSource = BitmapSource.Create(num, num, 96.0, 96.0, PixelFormats.Pbgra32, null, sKBitmap.Bytes, sKBitmap.RowBytes);
		bitmapSource.Freeze();
		IconMasks[(icon, num)] = bitmapSource;
		return bitmapSource;
	}

	private static LucideIcon PageIcon(string page)
	{
		return page switch
		{
			"General" => LucideIcon.Sliders, 
			"Accessibility" => LucideIcon.Eye, 
			"Appearance" => LucideIcon.Palette, 
			"Island" => LucideIcon.AppWindow, 
			"Taskbar" => LucideIcon.PanelBottom, 
			"Panels" => LucideIcon.LayoutGrid, 
			"Widgets" => LucideIcon.Gauge, 
			"Calls" => LucideIcon.Phone,
			"Streaming" => LucideIcon.Radio, 
			"Gaming" => LucideIcon.Gamepad, 
			"Assistant" => LucideIcon.Mic,
			"AI agents" => LucideIcon.Terminal,
			"Tools" => LucideIcon.Zap, 
			"Keys" => LucideIcon.Keyboard, 
			"About" => LucideIcon.Info, 
			_ => LucideIcon.LayoutGrid, 
		};
	}

	private static UIElement PageHeader(string name)
	{
		return new StackPanel
		{
			Margin = new Thickness(4.0, 8.0, 0.0, 0.0),
			Children =
			{
				(UIElement)new TextBlock
				{
					Text = Loc.T(name),
					Foreground = Paper,
					FontFamily = DisplayFont,
					FontSize = 24.0,
					FontWeight = FontWeights.SemiBold,
					TextWrapping = TextWrapping.Wrap
				}
			}
		};
	}

	// The sidebar tile colours live with the other tokens (Look.TileColour).
	private static System.Windows.Media.Color PageTile(string name)
	{
		return Look.TileColour(name);
	}

	private static (UIElement Content, UIElement Pixel) TabContent(string name)
	{
		Grid obj = new Grid
		{
			ColumnDefinitions = 
			{
				new ColumnDefinition
				{
					Width = GridLength.Auto
				},
				new ColumnDefinition
				{
					Width = new GridLength(1.0, GridUnitType.Star)
				},
				new ColumnDefinition
				{
					Width = GridLength.Auto
				}
			}
		};
		// Sequoia's sidebar: a white glyph on a small tile in each section's own colour.
		System.Windows.Shapes.Rectangle glyph = new System.Windows.Shapes.Rectangle
		{
			Width = 13.0,
			Height = 13.0,
			Fill = System.Windows.Media.Brushes.White,
			OpacityMask = new ImageBrush(IconMask(PageIcon(name), 13.0)),
			SnapsToDevicePixels = true
		};
		System.Windows.Media.Color tint = PageTile(name);
		Border frameworkElement = new Border
		{
			Width = Look.IconTileSize,
			Height = Look.IconTileSize,
			CornerRadius = new CornerRadius(Look.IconTileRadius),
			Background = Freeze(tint.R, tint.G, tint.B, byte.MaxValue),
			// A 1 px inner ring: the tile stays a tile on the selected row's accent fill, and dark tiles
			// stay visible on the sidebar.
			BorderBrush = Look.TileRing,
			BorderThickness = new Thickness(1.0),
			Child = glyph,
			VerticalAlignment = VerticalAlignment.Center
		};
		obj.Children.Add(frameworkElement);
		TextBlock element = new TextBlock
		{
			Text = Loc.T(name),
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(8.0, 0.0, 4.0, 0.0),
			TextTrimming = TextTrimming.CharacterEllipsis,
			LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
			LineHeight = 20.0
		};
		Grid.SetColumn(element, 1);
		obj.Children.Add(element);
		// The selected row's fill is the indicator; this marker stays out of the layout.
		System.Windows.Shapes.Rectangle rectangle = new System.Windows.Shapes.Rectangle
		{
			Width = 0.0,
			Height = 0.0,
			Visibility = Visibility.Collapsed
		};
		Grid.SetColumn(rectangle, 2);
		obj.Children.Add(rectangle);
		return (Content: obj, Pixel: rectangle);
	}

	private static Grid SwatchRow(string title, string description, IReadOnlyList<(string Key, string Label)> options, string current, Func<string, System.Windows.Media.Color> colorOf, Action<string> apply)
	{
		// macOS colour swatches: 16 px circles 8 px apart on one line (SwatchTemplate).
		StackPanel wrapPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center,
			HorizontalAlignment = HorizontalAlignment.Right
		};
		List<ToggleButton> buttons = new List<ToggleButton>();
		string chosenKey = current;
		foreach (var option in options)
		{
			string item = option.Key;
			string item2 = option.Label;
			System.Windows.Media.Color colour = colorOf(item);
			ToggleButton toggleButton = new ToggleButton
			{
				IsChecked = (item == current),
				Tag = item,
				Width = SwatchBox,
				Height = SwatchBox,
				Cursor = Cursors.Hand,
				ToolTip = Loc.T(item2),
				Background = new SolidColorBrush(colour),
				Foreground = SwatchSelection(colour),
				FocusVisualStyle = FocusRingStyle(SwatchBox / 2.0),
				Template = SwatchTemplate()
			};
			AutomationProperties.SetName(toggleButton, Loc.T(item2));
			toggleButton.Checked += delegate(object sender, RoutedEventArgs _)
			{
				ToggleButton toggleButton2 = (ToggleButton)sender;
				foreach (ToggleButton item3 in buttons)
				{
					if (item3 != toggleButton2)
					{
						item3.IsChecked = false;
					}
				}
				if (!((string)toggleButton2.Tag == chosenKey))
				{
					chosenKey = (string)toggleButton2.Tag;
					apply(chosenKey);
				}
			};
			toggleButton.Unchecked += delegate(object sender, RoutedEventArgs _)
			{
				if (buttons.All((ToggleButton b) => b.IsChecked != true))
				{
					((ToggleButton)sender).IsChecked = true;
				}
			};
			buttons.Add(toggleButton);
			wrapPanel.Children.Add(toggleButton);
		}
		return RowShell(title, description, wrapPanel);
	}

	private static ControlTemplate? _swatchTemplate;

	// The whole box of one swatch: the 16 px circle with room round it for the selection ring.
	private const double SwatchBox = Look.SwatchSize + 2.0 * (Look.SwatchRingGap + Look.SwatchRingWidth);

	// A macOS colour swatch: a 16 px circle in the colour (Background) with a faint 1 px inner edge, so
	// dark colours keep their shape on the card; the chosen one gets a 2 px ring 2 px out, in the
	// Foreground colour (SwatchSelection). Boxes sit side by side with no margin, which leaves the
	// circles 8 px apart.
	private static ControlTemplate SwatchTemplate()
	{
		if (_swatchTemplate != null)
		{
			return _swatchTemplate;
		}
		FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(Grid));
		frameworkElementFactory.SetValue(FrameworkElement.WidthProperty, SwatchBox);
		frameworkElementFactory.SetValue(FrameworkElement.HeightProperty, SwatchBox);
		frameworkElementFactory.SetValue(System.Windows.Controls.Panel.BackgroundProperty, System.Windows.Media.Brushes.Transparent);
		FrameworkElementFactory selection = new FrameworkElementFactory(typeof(Ellipse), "selection");
		selection.SetValue(Shape.StrokeProperty, new TemplateBindingExtension(Control.ForegroundProperty));
		selection.SetValue(Shape.StrokeThicknessProperty, Look.SwatchRingWidth);
		selection.SetValue(UIElement.VisibilityProperty, Visibility.Hidden);
		frameworkElementFactory.AppendChild(selection);
		FrameworkElementFactory fill = new FrameworkElementFactory(typeof(Ellipse));
		fill.SetValue(FrameworkElement.WidthProperty, Look.SwatchSize);
		fill.SetValue(FrameworkElement.HeightProperty, Look.SwatchSize);
		fill.SetValue(Shape.FillProperty, new TemplateBindingExtension(Control.BackgroundProperty));
		frameworkElementFactory.AppendChild(fill);
		FrameworkElementFactory ring = new FrameworkElementFactory(typeof(Ellipse), "ring");
		ring.SetValue(FrameworkElement.WidthProperty, Look.SwatchSize);
		ring.SetValue(FrameworkElement.HeightProperty, Look.SwatchSize);
		ring.SetValue(Shape.StrokeProperty, Look.SwatchRing);
		ring.SetValue(Shape.StrokeThicknessProperty, 1.0);
		frameworkElementFactory.AppendChild(ring);
		ControlTemplate obj = new ControlTemplate(typeof(ToggleButton))
		{
			VisualTree = frameworkElementFactory
		};
		Trigger trigger = new Trigger
		{
			Property = UIElement.IsMouseOverProperty,
			Value = true
		};
		trigger.Setters.Add(new Setter(Shape.StrokeProperty, Freeze(255, 255, 255, 89), "ring"));
		obj.Triggers.Add(trigger);
		Trigger trigger2 = new Trigger
		{
			Property = ToggleButton.IsCheckedProperty,
			Value = true
		};
		trigger2.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "selection"));
		obj.Triggers.Add(trigger2);
		obj.Seal();
		_swatchTemplate = obj;
		return obj;
	}

	// The selection ring of a chosen swatch: the swatch's own colour, or light text colour for a colour
	// too dark to show on the card.
	private static System.Windows.Media.Brush SwatchSelection(System.Windows.Media.Color colour)
	{
		double luminance = 0.299 * (double)(int)colour.R + 0.587 * (double)(int)colour.G + 0.114 * (double)(int)colour.B;
		if (luminance < 90.0)
		{
			return Look.TextPrimary;
		}
		SolidColorBrush brush = new SolidColorBrush(colour);
		brush.Freeze();
		return brush;
	}

	// The accents offered on Appearance: Moku's White, then the macOS set Theme knows (Windows accent in
	// the place of macOS's Multicolour). A saved accent that is not offered (teal, the soft pastels)
	// still works; it is just not shown as a swatch.
	private static readonly string[] OfferedAccentKeys = new string[7] { "white", "system", "blue", "purple", "pink", "orange", "green" };

	private static IReadOnlyList<(string Key, string Label)> OfferedAccents()
	{
		return (from key in OfferedAccentKeys
			from accent in Theme.Accents
			where accent.Key == key
			select accent).ToArray();
	}

	private static FrameworkElementFactory ChevronFactory()
	{
		FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(System.Windows.Shapes.Rectangle));
		frameworkElementFactory.SetValue(FrameworkElement.WidthProperty, 13.0);
		frameworkElementFactory.SetValue(FrameworkElement.HeightProperty, 13.0);
		frameworkElementFactory.SetValue(Shape.FillProperty, Muted);
		frameworkElementFactory.SetValue(UIElement.OpacityMaskProperty, new ImageBrush(IconMask(LucideIcon.ChevronDown, 13.0)));
		frameworkElementFactory.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
		frameworkElementFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
		frameworkElementFactory.SetValue(FrameworkElement.MarginProperty, new Thickness(0.0, 0.0, 10.0, 0.0));
		frameworkElementFactory.SetValue(UIElement.IsHitTestVisibleProperty, false);
		return frameworkElementFactory;
	}

	private static System.Windows.Media.Color AccentColor(string surface, string accent)
	{
		SKColor accent2 = Theme.Resolve(surface, accent).Accent;
		return System.Windows.Media.Color.FromRgb(accent2.Red, accent2.Green, accent2.Blue);
	}

	private static bool SameMediaApp(string a, string b)
	{
		return MediaSources.Key(a) == MediaSources.Key(b);
	}

	private static Grid CaptureRow(Settings state, Action<Func<Settings, Settings>> update)
	{
		ToggleSwitch toggle = new ToggleSwitch(state.HideFromCaptures)
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		CaptureSwitches.RemoveAll((WeakReference<ToggleSwitch> w) => !w.TryGetTarget(out ToggleSwitch _));
		CaptureSwitches.Add(new WeakReference<ToggleSwitch>(toggle));
		toggle.Toggled += delegate(bool on)
		{
			update((Settings s) => s with
			{
				HideFromCaptures = on
			});
			foreach (WeakReference<ToggleSwitch> captureSwitch in CaptureSwitches)
			{
				if (captureSwitch.TryGetTarget(out var target2) && target2 != toggle)
				{
					target2.Set(on, animate: false);
				}
			}
		};
		// The glass warning shows once, under Surface on Appearance, and only while a glass surface is chosen.
		return RowShell("Hide from screenshots and recordings", "", toggle);
	}

	private static string BehaviourLabel(AppBehaviour behaviour)
	{
		return behaviour switch
		{
			AppBehaviour.Normal => "Normal island", 
			AppBehaviour.Slim => "Slim strip", 
			AppBehaviour.Game => "Game strip", 
			_ => "Hide", 
		};
	}

	private static string BehaviourHint(AppBehaviour behaviour)
	{
		return behaviour switch
		{
			AppBehaviour.Normal => "The island as usual over this app, even maximized or fullscreen.", 
			AppBehaviour.Slim => "A thin strip over this app, even fullscreen. Rest the pointer on it to open the island.", 
			AppBehaviour.Game => "The game strip over this app: FPS, CPU, GPU and RAM, as in a game.", 
			_ => "No island while this app is in front.", 
		};
	}

	private static IReadOnlyList<AppRule> Replace(IReadOnlyList<AppRule> rules, int index, AppRule rule)
	{
		return rules.Select((AppRule r, int i) => (i != index) ? r : rule).ToArray();
	}

	private static void Acknowledge(int applied)
	{
		if (applied <= _acknowledged)
		{
			return;
		}
		_acknowledged = applied;
		(int, Action)[] array = WhenSavedQueue.Where<(int, Action)>(((int Number, Action Done) w) => w.Number <= applied).ToArray();
		WhenSavedQueue.RemoveAll(((int Number, Action Done) w) => w.Number <= applied);
		(int, Action)[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			Action item = array2[i].Item2;
			try
			{
				item();
			}
			catch (Exception ex)
			{
				Log.Write("Settings saved: " + ex.Message);
			}
		}
	}

	private static void OnLeave(Action commit)
	{
		LeaveCommits.Add(commit);
	}

	private static void CommitStaged()
	{
		Action[] array = LeaveCommits.ToArray();
		foreach (Action action in array)
		{
			try
			{
				action();
			}
			catch (Exception ex)
			{
				Log.Write("Settings unsaved edits: " + ex.Message);
			}
		}
	}

	private static void IndexRow(string title, string description, FrameworkElement row)
	{
		string indexPage = _indexPage;
		if (indexPage != null && title.Length > 0)
		{
			SearchIndex.Add((indexPage, Loc.T(title), (description.Length > 0) ? Loc.T(description) : "", row));
		}
	}

	private static List<(string Page, string Title, string Description, FrameworkElement Row)> Search(string query)
	{
		string[] words = query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		if (words.Length == 0)
		{
			return new List<(string, string, string, FrameworkElement)>();
		}
		return (from e in SearchIndex
			where words.All((string w) => Has(e.Title, w) || Has(e.Description, w) || Has(Loc.T(e.Page), w))
			orderby words.Count((string w) => Has(e.Title, w)) descending
			select e).Take(40).ToList();
		static bool Has(string text, string word)
		{
			return text.Contains(word, StringComparison.CurrentCultureIgnoreCase);
		}
	}

	private static (FrameworkElement Box, TextBox Input) SearchBox()
	{
		TextBox input = new TextBox
		{
			Background = System.Windows.Media.Brushes.Transparent,
			BorderThickness = new Thickness(0.0),
			Foreground = Text,
			CaretBrush = Text,
			FontFamily = Font,
			FontSize = 13.0,
			VerticalContentAlignment = VerticalAlignment.Center,
			Padding = new Thickness(0.0)
		};
		input.Resources[System.Windows.SystemColors.HighlightBrushKey] = AccentPixel;
		TextBlock hint = new TextBlock
		{
			Text = Loc.T("Search settings"),
			Foreground = Faint,
			FontFamily = Font,
			FontSize = 13.0,
			IsHitTestVisible = false,
			VerticalAlignment = VerticalAlignment.Center,
			TextTrimming = TextTrimming.CharacterEllipsis
		};
		input.TextChanged += delegate
		{
			hint.Visibility = ((input.Text.Length != 0) ? Visibility.Collapsed : Visibility.Visible);
		};
		FrameworkElement frameworkElement = Icon(LucideIcon.Search, 13.0);
		frameworkElement.Margin = new Thickness(0.0, 0.0, 6.0, 0.0);
		frameworkElement.VerticalAlignment = VerticalAlignment.Center;
		Grid grid = new Grid();
		grid.Children.Add(hint);
		grid.Children.Add(input);
		DockPanel dockPanel = new DockPanel();
		DockPanel.SetDock(frameworkElement, Dock.Left);
		dockPanel.Children.Add(frameworkElement);
		dockPanel.Children.Add(grid);
		// The sidebar search, a text field like the others: 28 px, the #1C1C1E well with a 1 px
		// white-12 % edge and 7 px corners, the 13 px magnifier inside on the left. Typing: a 1 px
		// border and a 3 px ring at 45 % in the focus colour, fading in over 120 ms.
		Border box = new Border
		{
			Height = 28.0,
			Padding = new Thickness(8.0, 0.0, 8.0, 0.0),
			CornerRadius = new CornerRadius(Look.FieldRadius),
			BorderBrush = Look.FieldBorder,
			BorderThickness = new Thickness(1.0),
			Background = Look.FieldBackground,
			Child = new ContentControl
			{
				Content = dockPanel,
				Foreground = Muted,
				Focusable = false,
				IsTabStop = false
			},
			Cursor = Cursors.IBeam
		};
		Border ring = new Border
		{
			Margin = new Thickness(-3.0),
			CornerRadius = new CornerRadius(Look.FieldRadius + 3.0),
			BorderBrush = Look.FieldRing,
			BorderThickness = new Thickness(3.0),
			IsHitTestVisible = false,
			Opacity = 0.0
		};
		Grid field = new Grid
		{
			Children =
			{
				(UIElement)box,
				(UIElement)ring
			}
		};
		box.MouseLeftButtonDown += delegate(object _, MouseButtonEventArgs e)
		{
			input.Focus();
			e.Handled = true;
		};
		Duration fade = new Duration(TimeSpan.FromMilliseconds(SmoothScroll.ReduceMotion ? 0.0 : 120.0));
		input.GotKeyboardFocus += delegate
		{
			box.BorderBrush = Look.FieldFocusBorder;
			ring.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1.0, fade));
		};
		input.LostKeyboardFocus += delegate
		{
			box.BorderBrush = Look.FieldBorder;
			ring.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, fade));
		};
		return (Box: field, Input: input);
	}

	private static StackPanel SearchResults(string query, Action<string, FrameworkElement> open)
	{
		// Results in the page column: a group title with the count, then one card of drill-in rows
		// (title, first line of the description, the page it lives on).
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(Look.ContentMargin, 12.0, Look.ContentMargin, 28.0),
			MaxWidth = Look.ContentMaxWidth
		};
		List<(string, string, string, FrameworkElement)> list = Search(query);
		TextBlock heading = Section("");
		heading.Text = ((list.Count == 0) ? Loc.T("Nothing matches “{0}”", query) : Loc.T("{0} for “{1}”", Loc.Plural(list.Count, "1 setting", "{0} settings"), query));
		heading.Margin = new Thickness(Look.TextInset, 0.0, Look.TextInset, Look.HeaderToCard);
		stackPanel.Children.Add(heading);
		if (list.Count == 0)
		{
			stackPanel.Children.Add(Footer("Try another word: a feature (lyrics, clipboard), a thing it does (mute, hide), or a page's name."));
			return stackPanel;
		}
		StackPanel stackPanel3 = new StackPanel();
		foreach (var item2 in list)
		{
			(string Page, string Title, string Description, FrameworkElement Row) item = item2;
			TextBlock element = Label(item.Title, Text, Look.RowLabelSize, FontWeights.Normal);
			Look.Text(element, Look.RowLabelSize, FontWeights.Normal, Text, 20.0);
			TextBlock element2 = new TextBlock
			{
				Text = Loc.T(item.Page),
				Margin = new Thickness(0.0, 2.0, 0.0, 0.0)
			};
			Look.Text(element2, Look.CaptionSize, FontWeights.Normal, Faint, 16.0);
			StackPanel stackPanel4 = new StackPanel();
			stackPanel4.Children.Add(element);
			if (item.Description.Length > 0)
			{
				TextBlock element3 = new TextBlock
				{
					Text = FirstSentence(item.Description.Split('\n')[0]),
					TextTrimming = TextTrimming.CharacterEllipsis,
					Margin = new Thickness(0.0, 2.0, 0.0, 0.0)
				};
				Look.Text(element3, Look.SubtitleSize, FontWeights.Normal, Muted, 16.0);
				stackPanel4.Children.Add(element3);
			}
			stackPanel4.Children.Add(element2);
			Button button = new Button
			{
				Content = stackPanel4,
				HorizontalContentAlignment = HorizontalAlignment.Stretch,
				Padding = new Thickness(Look.CardPaddingX, Look.RowPaddingY, Look.CardPaddingX, Look.RowPaddingY),
				Background = System.Windows.Media.Brushes.Transparent,
				Foreground = Text,
				BorderThickness = new Thickness(0.0),
				Cursor = Cursors.Hand,
				FocusVisualStyle = FocusRingStyle(Look.SidebarItemRadius),
				Template = SidebarTemplate()
			};
			button.Click += delegate
			{
				open(item.Page, item.Row);
			};
			if (stackPanel3.Children.Count > 0)
			{
				stackPanel3.Children.Add(new Border
				{
					Height = 1.0,
					Background = Line,
					SnapsToDevicePixels = true,
					Margin = new Thickness(Look.CardPaddingX, 0.0, Look.CardPaddingX, 0.0)
				});
			}
			stackPanel3.Children.Add(button);
		}
		stackPanel.Children.Add(new Border
		{
			Background = GroupFill,
			BorderBrush = GroupEdge,
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(Look.CardRadius),
			Padding = new Thickness(0.0, 2.0, 0.0, 2.0),
			SnapsToDevicePixels = true,
			Child = stackPanel3
		});
		return stackPanel;
	}

	private static void Reveal(ScrollViewer scroll, FrameworkElement row)
	{
		scroll.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, (Action)delegate
		{
			if (scroll.Content is Visual ancestor && row.IsDescendantOf(ancestor))
			{
				double y = row.TransformToAncestor(ancestor).Transform(new System.Windows.Point(0.0, 0.0)).Y;
				scroll.ScrollToVerticalOffset(Math.Max(0.0, y - 80.0));
				Panel panel = row as Panel;
				if (panel != null)
				{
					System.Windows.Media.Brush before = panel.Background;
					panel.Background = Card;
					DispatcherTimer timer = new DispatcherTimer
					{
						Interval = TimeSpan.FromMilliseconds(1400L)
					};
					timer.Tick += delegate
					{
						timer.Stop();
						panel.Background = before;
					};
					timer.Start();
				}
			}
		});
	}

	private static UIElement SnippetsEditor(Func<IReadOnlyList<Snippet>> current, Action<IReadOnlyList<Snippet>> apply)
	{
		StackPanel stack = new StackPanel();
		List<Action> rowCommits = new List<Action>();
		OnLeave(CommitRows);
		Rebuild();
		_snippetsRebuild = delegate
		{
			CommitRows();
			Rebuild();
		};
		return new Border
		{
			Background = Card,
			CornerRadius = new CornerRadius(10.0),
			Child = stack
		};
		void CommitRows()
		{
			Action[] array = rowCommits.ToArray();
			for (int i = 0; i < array.Length; i++)
			{
				array[i]();
			}
		}
		void Rebuild()
		{
			stack.Children.Clear();
			rowCommits.Clear();
			IReadOnlyList<Snippet> readOnlyList = current();
			for (int j = 0; j < readOnlyList.Count; j++)
			{
				stack.Children.Add(SnippetRow(readOnlyList[j], current, apply, Rebuild, rowCommits));
				stack.Children.Add(new Border
				{
					Height = 1.0,
					Background = Line,
					Margin = new Thickness(16.0, 0.0, 16.0, 0.0)
				});
			}
			TextBlock hint = Label((readOnlyList.Count == 0) ? "Texts you paste again and again: an address, a sign-off, a meeting link. The bookmark on a text card in the Clipboard tab saves one here too." : "In the island, open Clipboard and pick Snippets. A click copies one.", Muted, 11.5, null);
			Button button = SmallButton("Add snippet", delegate
			{
				CommitRows();
				Action<IReadOnlyList<Snippet>> action = apply;
				IReadOnlyList<Snippet> readOnlyList2 = current();
				int num = 0;
				Snippet[] array2 = new Snippet[1 + readOnlyList2.Count];
				foreach (Snippet item in readOnlyList2)
				{
					array2[num] = item;
					num++;
				}
				array2[num] = new Snippet("", "");
				action(new global::_003C_003Ez__ReadOnlyArray<Snippet>(array2));
				Rebuild();
			});
			stack.Children.Add(Footer(hint, button));
		}
	}

	private static Grid SnippetRow(Snippet snippet, Func<IReadOnlyList<Snippet>> current, Action<IReadOnlyList<Snippet>> apply, Action rebuild, List<Action> rowCommits)
	{
		Grid row = new Grid
		{
			Margin = new Thickness(16.0, 10.0, 16.0, 10.0)
		};
		row.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		row.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		TextBox name = DarkTextBox(snippet.Name, double.NaN);
		name.HorizontalAlignment = HorizontalAlignment.Stretch;
		name.ToolTip = Loc.T("Its name on the card");
		TextBox text = DarkTextBox(snippet.Text, double.NaN);
		text.HorizontalAlignment = HorizontalAlignment.Stretch;
		text.AcceptsReturn = true;
		text.TextWrapping = TextWrapping.Wrap;
		text.MinHeight = 52.0;
		text.MaxHeight = 140.0;
		text.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		text.Margin = new Thickness(0.0, 6.0, 0.0, 0.0);
		text.ToolTip = Loc.T("Ctrl+Enter saves");
		row.Children.Add(new StackPanel
		{
			Children = 
			{
				(UIElement)name,
				(UIElement)text
			}
		});
		Button save = SaveButton();
		rowCommits.Add(Commit);
		name.TextChanged += delegate
		{
			MarkDirty(save, Dirty());
		};
		text.TextChanged += delegate
		{
			MarkDirty(save, Dirty());
		};
		name.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Return)
			{
				Commit();
				Keyboard.ClearFocus();
			}
		};
		text.PreviewKeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Return && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
			{
				e.Handled = true;
				Commit();
				Keyboard.ClearFocus();
			}
		};
		name.LostKeyboardFocus += Left;
		text.LostKeyboardFocus += Left;
		save.Click += delegate
		{
			Commit();
			Keyboard.ClearFocus();
		};
		Button button = SmallButton("✕", delegate
		{
			IReadOnlyList<Snippet> readOnlyList = current();
			int index = IndexOf(readOnlyList, snippet);
			if (index >= 0)
			{
				apply(readOnlyList.Where((Snippet _, int j) => j != index).ToArray());
			}
			rowCommits.Remove(Commit);
			rebuild();
		});
		button.ToolTip = Loc.T("Remove this snippet");
		button.Margin = new Thickness(8.0, 6.0, 0.0, 0.0);
		button.HorizontalAlignment = HorizontalAlignment.Stretch;
		save.HorizontalAlignment = HorizontalAlignment.Stretch;
		StackPanel element = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Top,
			Children = 
			{
				(UIElement)save,
				(UIElement)button
			}
		};
		Grid.SetColumn(element, 1);
		row.Children.Add(element);
		return row;
		void Commit()
		{
			if (Dirty())
			{
				IReadOnlyList<Snippet> readOnlyList2 = current();
				int index2 = IndexOf(readOnlyList2, snippet);
				if (index2 >= 0)
				{
					string text2 = name.Text.Trim();
					Snippet edited = new Snippet((text2.Length > 0) ? text2 : ((text.Text.Length > 0) ? ClipFilters.NameFor(text.Text) : ""), text.Text);
					apply(readOnlyList2.Select((Snippet n, int j) => (j != index2) ? n : edited).ToArray());
					snippet = edited;
					if (edited.Name != name.Text)
					{
						name.Text = edited.Name;
					}
					ShowSaved(save);
				}
			}
		}
		bool Dirty()
		{
			if (!(name.Text.Trim() != snippet.Name))
			{
				return text.Text != snippet.Text;
			}
			return true;
		}
		void Left(object sender, RoutedEventArgs e)
		{
			row.Dispatcher.InvokeAsync(delegate
			{
				if (!name.IsKeyboardFocusWithin && !text.IsKeyboardFocusWithin)
				{
					Commit();
				}
			});
		}
	}

	private static int IndexOf(IReadOnlyList<Snippet> list, Snippet snippet)
	{
		for (int i = 0; i < list.Count; i++)
		{
			if ((object)list[i] == snippet || list[i] == snippet)
			{
				return i;
			}
		}
		return -1;
	}

	private static Button TickerSuggestion(string symbol, Action add)
	{
		Button button = SmallButton("+ " + symbol, add);
		button.Margin = new Thickness(0.0, 2.0, Look.ButtonGap, 2.0);
		return button;
	}

	private static (string Name, string Description) WidgetText(WidgetTiles tile)
	{
		return tile switch
		{
			WidgetTiles.Date => (Name: Loc.T("Today"), Description: Loc.T("The date and your next events.")), 
			WidgetTiles.Timer => (Name: Loc.T("Focus timer"), Description: Loc.T("A Pomodoro timer you start on the island.")), 
			WidgetTiles.Weather => (Name: Loc.T("Weather"), Description: Loc.T("Now, and today's high and low.")), 
			WidgetTiles.Stats => (Name: Loc.T("System stats"), Description: Loc.T("CPU, GPU and memory as they move.")), 
			WidgetTiles.Clock => (Name: Loc.T("Clock"), Description: Loc.T("Your time, and the time in a city you pick.")), 
			WidgetTiles.Todo => (Name: Loc.T("To do"), Description: Loc.T("A short list you tick off.")), 
			WidgetTiles.Photos => (Name: Loc.T("Photos"), Description: Loc.T("Your pictures, a new one every half minute.")), 
			WidgetTiles.Battery => (Name: Loc.T("Batteries"), Description: Loc.T("This PC, headphones, mouse and more.")), 
			WidgetTiles.DayClock => (Name: Loc.T("Day clock"), Description: Loc.T("The day, date and time in big spaced letters. On the desktop, just the words.")), 
			WidgetTiles.Note => (Name: Loc.T("Note"), Description: Loc.T("A sticky note. Click it to write.")), 
			WidgetTiles.Countdown => (Name: Loc.T("Countdown"), Description: Loc.T("Days left until a date you set: a trip, an exam, a launch.")), 
			WidgetTiles.Calculator => (Name: Loc.T("Calculator"), Description: Loc.T("Sums, percentages and conversions. Click it to type.")), 
			WidgetTiles.Currency => (Name: Loc.T("Currency rates"), Description: Loc.T("Today's rates and how they moved this week.")), 
			WidgetTiles.Website => (Name: Loc.T("Website check"), Description: Loc.T("Whether your sites are up, and how fast they answer.")), 
			WidgetTiles.Ping => (Name: Loc.T("Ping"), Description: Loc.T("Your connection's delay, jitter and lost packets, live.")), 
			WidgetTiles.PlayTime => (Name: Loc.T("Play time"), Description: Loc.T("How long you've played today, and which games.")), 
			WidgetTiles.ScreenTime => (Name: Loc.T("Screen time"), Description: Loc.T("Time in each app today, counted on your PC only.")), 
			WidgetTiles.Air => (Name: Loc.T("Air quality"), Description: Loc.T("The air where you are: US AQI and PM2.5.")), 
			WidgetTiles.Sun => (Name: Loc.T("Sun and moon"), Description: Loc.T("Sunrise, sunset, daylight and tonight's moon.")), 
			WidgetTiles.Progress => (Name: Loc.T("Progress"), Description: Loc.T("How much of today, the week, the month and the year has gone.")), 
			_ => (Name: tile.ToString(), Description: ""), 
		};
	}

	private static IReadOnlyList<DesktopWidget> WithDayClock(IReadOnlyList<DesktopWidget> widgets, bool on)
	{
		if (!on)
		{
			List<DesktopWidget> list = new List<DesktopWidget>();
			list.AddRange(widgets.Where((DesktopWidget w) => w.Tile != "DayClock"));
			return new global::_003C_003Ez__ReadOnlyList<DesktopWidget>(list);
		}
		if (widgets.Any((DesktopWidget w) => w.Tile == "DayClock"))
		{
			return widgets;
		}
		Rect workArea = SystemParameters.WorkArea;
		int num = 0;
		DesktopWidget[] array = new DesktopWidget[1 + widgets.Count];
		foreach (DesktopWidget widget in widgets)
		{
			array[num] = widget;
			num++;
		}
		array[num] = new DesktopWidget("DayClock", workArea.Left + (workArea.Width - 440.0) / 2.0, workArea.Top + workArea.Height * 0.12);
		return new global::_003C_003Ez__ReadOnlyArray<DesktopWidget>(array);
	}

	private static LucideIcon WidgetIcon(WidgetTiles tile)
	{
		return tile switch
		{
			WidgetTiles.Date => LucideIcon.Calendar, 
			WidgetTiles.Timer => LucideIcon.Timer, 
			WidgetTiles.Weather => LucideIcon.CloudSun, 
			WidgetTiles.Stats => LucideIcon.Cpu, 
			WidgetTiles.Clock => LucideIcon.Clock, 
			WidgetTiles.Todo => LucideIcon.Check, 
			WidgetTiles.Photos => LucideIcon.Image, 
			WidgetTiles.Battery => LucideIcon.Battery, 
			WidgetTiles.DayClock => LucideIcon.Clock, 
			WidgetTiles.Note => LucideIcon.Pencil, 
			WidgetTiles.Countdown => LucideIcon.Hourglass, 
			WidgetTiles.Calculator => LucideIcon.Calculator, 
			WidgetTiles.Currency => LucideIcon.Banknote, 
			WidgetTiles.Website => LucideIcon.Globe, 
			WidgetTiles.Ping => LucideIcon.Activity, 
			WidgetTiles.PlayTime => LucideIcon.Gamepad, 
			WidgetTiles.ScreenTime => LucideIcon.Monitor, 
			WidgetTiles.Air => LucideIcon.Wind, 
			WidgetTiles.Sun => LucideIcon.Sunrise, 
			WidgetTiles.Progress => LucideIcon.Gauge, 
			_ => LucideIcon.LayoutGrid, 
		};
	}

	public static void ShowShare(Settings settings)
	{
		Ui().BeginInvoke((Action)delegate
		{
			UseIslandTheme(settings);
			Window shareWindow = _shareWindow;
			if (shareWindow != null && shareWindow.IsVisible)
			{
				BringToFront(_shareWindow);
			}
			else
			{
				_shareWindow = BuildShare();
				BringToFront(_shareWindow);
			}
		});
	}

	private static Window BuildShare()
	{
		Window window = new Window
		{
			Title = Loc.T("Share Moku"),
			Width = 300.0,
			SizeToContent = SizeToContent.Height,
			ShowInTaskbar = true,
			WindowStartupLocation = WindowStartupLocation.CenterScreen,
			FlowDirection = (Loc.Current.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight),
			FontFamily = Font,
			Icon = AppIcon()
		};
		StackPanel stackPanel = new StackPanel
		{
			Background = System.Windows.Media.Brushes.Transparent,
			Children = 
			{
				(UIElement)new TextBlock
				{
					Text = Loc.T("Share Moku"),
					Foreground = Text,
					FontFamily = Font,
					FontSize = 16.0,
					FontWeight = FontWeights.SemiBold,
					Padding = new Thickness(2.0, 0.0, 0.0, 0.0)
				},
				(UIElement)new TextBlock
				{
					Text = Loc.T("Scan the code with a phone, or copy the link."),
					Foreground = Muted,
					FontFamily = Font,
					FontSize = 11.5,
					Margin = new Thickness(0.0, 2.0, 0.0, 14.0),
					TextWrapping = TextWrapping.Wrap
				}
			}
		};
		stackPanel.MouseLeftButtonDown += delegate
		{
			try
			{
				window.DragMove();
			}
			catch (InvalidOperationException)
			{
			}
		};
		System.Windows.Controls.Image child = QrCode("https://moku.com/?ref=app-share");
		Border element = new Border
		{
			Background = System.Windows.Media.Brushes.White,
			CornerRadius = new CornerRadius(14.0),
			HorizontalAlignment = HorizontalAlignment.Center,
			Child = child
		};
		TextBlock element2 = new TextBlock
		{
			Text = "https://moku.com/?ref=app-share".Replace("https://", ""),
			Foreground = Muted,
			FontFamily = Font,
			FontSize = 12.0,
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(0.0, 12.0, 0.0, 0.0)
		};
		Button copy = SmallButton("Copy link", delegate
		{
		});
		copy.Background = Accent;
		copy.Foreground = OnAccent;
		copy.FontWeight = FontWeights.SemiBold;
		copy.Template = PrimaryButtonTemplate();
		copy.Padding = new Thickness(16.0, 6.0, 16.0, 6.0);
		copy.Click += delegate
		{
			Confirm(copy, "Copy link", CopyText("https://moku.com/?ref=app-share") ? ("✓ " + Loc.T("Copied")) : Loc.T("The clipboard is busy. Try again."));
		};
		Button button = SmallButton("Close", delegate
		{
			window.Close();
		});
		button.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Right,
			Margin = new Thickness(0.0, 16.0, 0.0, 0.0)
		};
		stackPanel2.Children.Add(copy);
		stackPanel2.Children.Add(button);
		window.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				window.Close();
			}
		};
		window.Closed += delegate
		{
			_shareWindow = null;
		};
		Frame(window, new StackPanel
		{
			Margin = new Thickness(20.0),
			Children = 
			{
				(UIElement)stackPanel,
				(UIElement)element,
				(UIElement)element2,
				(UIElement)stackPanel2
			}
		}, 18.0, resizable: false);
		window.SourceInitialized += delegate
		{
			ApplyIcon(window);
		};
		window.Loaded += delegate
		{
			copy.Focus();
		};
		return window;
	}

	private static System.Windows.Controls.Image QrCode(string text)
	{
		bool[][] array = PhoneShareService.QrModules(text);
		int num = array.Length + 8;
		byte[] array2 = new byte[num * num];
		Array.Fill(array2, byte.MaxValue);
		for (int i = 0; i < array.Length; i++)
		{
			for (int j = 0; j < array[i].Length; j++)
			{
				if (array[i][j])
				{
					array2[(i + 4) * num + j + 4] = 0;
				}
			}
		}
		BitmapSource bitmapSource = BitmapSource.Create(num, num, 96.0, 96.0, PixelFormats.Gray8, null, array2, num);
		bitmapSource.Freeze();
		double num2 = (double)num * Math.Max(1.0, Math.Floor(196.0 / (double)num));
		System.Windows.Controls.Image obj = new System.Windows.Controls.Image
		{
			Source = bitmapSource,
			Width = num2,
			Height = num2,
			SnapsToDevicePixels = true
		};
		RenderOptions.SetBitmapScalingMode(obj, BitmapScalingMode.NearestNeighbor);
		return obj;
	}

	private static bool CopyText(string text)
	{
		try
		{
			Clipboard.SetText(text);
			return true;
		}
		catch (Exception ex)
		{
			Log.Write("Link not copied: " + ex.Message);
			return false;
		}
	}

	public static void ShowTodos(Settings settings, Func<IReadOnlyList<TodoItem>> saved, Action<Func<IReadOnlyList<TodoItem>, IReadOnlyList<TodoItem>>> edit)
	{
		Ui().BeginInvoke((Action)delegate
		{
			UseIslandTheme(settings);
			Window todoWindow = _todoWindow;
			if (todoWindow != null && todoWindow.IsVisible)
			{
				BringToFront(_todoWindow);
			}
			else
			{
				_todoWindow = BuildTodo(saved, edit);
				BringToFront(_todoWindow);
			}
		});
	}

	private static Window BuildTodo(Func<IReadOnlyList<TodoItem>> saved, Action<Func<IReadOnlyList<TodoItem>, IReadOnlyList<TodoItem>>> edit)
	{
		IReadOnlyList<TodoItem> current = saved();
		StackPanel rows = new StackPanel();
		ScrollViewer scroll = new ScrollViewer
		{
			Content = rows,
			MaxHeight = 320.0,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			Margin = new Thickness(0.0, 0.0, 0.0, 14.0)
		};
		SmoothScroll.Attach(scroll);
		TextBlock count = new TextBlock
		{
			Foreground = AccentText,
			FontFamily = Font,
			FontSize = 17.0,
			FontWeight = FontWeights.SemiBold,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(8.0, 0.0, 0.0, 0.0)
		};
		TextBox text = DarkTextBox("", 0.0);
		text.Width = double.NaN;
		text.HorizontalAlignment = HorizontalAlignment.Stretch;
		text.FontSize = 15.0;
		text.Padding = new Thickness(12.0, 10.0, 12.0, 10.0);
		TextBlock placeholder = new TextBlock
		{
			Text = Loc.T("Something to do…"),
			Foreground = Muted,
			FontFamily = Font,
			FontSize = 15.0,
			Margin = new Thickness(15.0, 0.0, 0.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center,
			IsHitTestVisible = false
		};
		Grid grid = new Grid();
		grid.Children.Add(text);
		grid.Children.Add(placeholder);
		TextBlock hint = new TextBlock
		{
			Foreground = Muted,
			FontFamily = Font,
			FontSize = 11.5,
			Margin = new Thickness(2.0, 8.0, 0.0, 0.0),
			Text = Loc.T("Enter adds it. Add a few in a row.")
		};
		Window window = new Window
		{
			Title = Loc.T("To do"),
			Width = 420.0,
			SizeToContent = SizeToContent.Height,
			ShowInTaskbar = false,
			WindowStartupLocation = WindowStartupLocation.CenterScreen,
			Topmost = true,
			Icon = AppIcon()
		};
		text.TextChanged += delegate
		{
			placeholder.Visibility = ((text.Text.Length != 0) ? Visibility.Collapsed : Visibility.Visible);
		};
		text.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Return)
			{
				Add();
			}
		};
		window.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				window.Close();
			}
		};
		window.Activated += delegate
		{
			current = saved();
			Fill();
		};
		window.Closed += delegate
		{
			_todoWindow = null;
		};
		Button button = SmallButton("Add", Add);
		button.Background = Accent;
		button.Foreground = OnAccent;
		button.FontWeight = FontWeights.SemiBold;
		button.Template = PrimaryButtonTemplate();
		button.Padding = new Thickness(18.0, 7.0, 18.0, 7.0);
		Button button2 = SmallButton("Done", delegate
		{
			window.Close();
		});
		button2.Padding = new Thickness(14.0, 7.0, 14.0, 7.0);
		button2.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
		Button button3 = SmallButton("Clear done", delegate
		{
			Change(TodoList.ClearDone);
			hint.Text = Loc.T("Done items cleared.");
		});
		button3.Padding = new Thickness(14.0, 7.0, 14.0, 7.0);
		Border element = new Border
		{
			Width = 34.0,
			Height = 34.0,
			CornerRadius = new CornerRadius(17.0),
			Background = Accent,
			Margin = new Thickness(0.0, 0.0, 12.0, 0.0),
			Child = new TextBlock
			{
				Text = "\ue73e",
				FontFamily = new System.Windows.Media.FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
				FontSize = 16.0,
				Foreground = OnAccent,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			}
		};
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 14.0),
			Background = System.Windows.Media.Brushes.Transparent
		};
		DockPanel.SetDock(element, Dock.Left);
		dockPanel.Children.Add(element);
		dockPanel.Children.Add(new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Children = 
			{
				(UIElement)new TextBlock
				{
					Text = Loc.T("To do"),
					Foreground = Text,
					FontFamily = Font,
					FontSize = 17.0,
					FontWeight = FontWeights.SemiBold,
					VerticalAlignment = VerticalAlignment.Center,
					Padding = new Thickness(1.0, 0.0, 0.0, 0.0)
				},
				(UIElement)count
			}
		});
		dockPanel.MouseLeftButtonDown += delegate
		{
			try
			{
				window.DragMove();
			}
			catch (InvalidOperationException)
			{
			}
		};
		DockPanel dockPanel2 = new DockPanel
		{
			Margin = new Thickness(0.0, 16.0, 0.0, 0.0),
			LastChildFill = false
		};
		DockPanel.SetDock(button3, Dock.Left);
		DockPanel.SetDock(button, Dock.Right);
		DockPanel.SetDock(button2, Dock.Right);
		dockPanel2.Children.Add(button3);
		dockPanel2.Children.Add(button);
		dockPanel2.Children.Add(button2);
		Fill();
		StackPanel content = new StackPanel
		{
			Margin = new Thickness(24.0, 22.0, 24.0, 20.0),
			Children = 
			{
				(UIElement)dockPanel,
				(UIElement)scroll,
				(UIElement)grid,
				(UIElement)hint,
				(UIElement)dockPanel2
			}
		};
		Frame(window, content, 20.0, resizable: false, clearGlass: true);
		window.SourceInitialized += delegate
		{
			ApplyIcon(window);
		};
		window.Loaded += delegate
		{
			text.Focus();
		};
		return window;
		void Add()
		{
			string words = text.Text.Trim();
			if (words.Length == 0)
			{
				window.Close();
			}
			else
			{
				string id = TodoList.NewId();
				int count2 = current.Count;
				Change((IReadOnlyList<TodoItem> list) => TodoList.Add(list, words, id));
				text.Text = "";
				hint.Text = ((current.Count > count2) ? Loc.T("Added. Another, or Done.") : Loc.T("The list is full. Clear done items to make room."));
			}
		}
		void Change(Func<IReadOnlyList<TodoItem>, IReadOnlyList<TodoItem>> change)
		{
			current = change(current);
			edit(change);
			Fill();
		}
		void Fill()
		{
			rows.Children.Clear();
			foreach (TodoItem item in TodoList.ForDisplay(current))
			{
				rows.Children.Add(TodoRow(item, Change));
			}
			int num = current.Count((TodoItem i) => !i.Done);
			count.Text = ((num > 0) ? num.ToString() : "");
			scroll.Visibility = ((current.Count <= 0) ? Visibility.Collapsed : Visibility.Visible);
		}
	}

	private static FrameworkElement TodoRow(TodoItem item, Action<Func<IReadOnlyList<TodoItem>, IReadOnlyList<TodoItem>>> change)
	{
		Button button = GlyphButton(item.Done ? "\ue73e" : "\uea3a", item.Done ? Loc.T("Mark as not done") : Loc.T("Mark as done"), delegate
		{
			change((IReadOnlyList<TodoItem> list) => TodoList.Toggle(list, item.Id));
		});
		if (item.Done)
		{
			button.Background = Accent;
			button.Foreground = OnAccent;
		}
		Button button2 = GlyphButton("\ue711", Loc.T("Remove"), delegate
		{
			change((IReadOnlyList<TodoItem> list) => TodoList.Remove(list, item.Id));
		});
		button2.Foreground = Muted;
		TextBlock element = new TextBlock
		{
			Text = item.Text,
			Foreground = (item.Done ? Muted : Text),
			FontFamily = Font,
			FontSize = 14.0,
			TextWrapping = TextWrapping.Wrap,
			TextDecorations = (item.Done ? TextDecorations.Strikethrough : null),
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(10.0, 0.0, 8.0, 0.0)
		};
		DockPanel obj = new DockPanel
		{
			Margin = new Thickness(0.0, 2.0, 0.0, 2.0)
		};
		DockPanel.SetDock(button, Dock.Left);
		DockPanel.SetDock(button2, Dock.Right);
		obj.Children.Add(button);
		obj.Children.Add(button2);
		obj.Children.Add(element);
		return obj;
	}

	private static Button GlyphButton(string glyph, string name, Action onClick)
	{
		Button obj = new Button
		{
			Content = glyph,
			Width = 30.0,
			Height = 30.0,
			Padding = new Thickness(0.0),
			Background = System.Windows.Media.Brushes.Transparent,
			Foreground = Text,
			BorderThickness = new Thickness(0.0),
			FontFamily = new System.Windows.Media.FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
			FontSize = 13.0,
			Cursor = Cursors.Hand,
			Template = FlatButtonTemplate(),
			VerticalAlignment = VerticalAlignment.Center,
			ToolTip = name
		};
		AutomationProperties.SetName(obj, name);
		obj.Click += delegate
		{
			onClick();
		};
		return obj;
	}

	public static void ShowTour(Settings settings, IReadOnlyList<TourStep> steps, Action onDone)
	{
		Ui().BeginInvoke((Action)delegate
		{
			UseIslandTheme(settings);
			_tour?.Close();
			_tour = BuildTour(steps, onDone);
			_tour.Show();
			_tour.Activate();
		});
	}

	private static Window BuildTour(IReadOnlyList<TourStep> steps, Action onDone)
	{
		Rect screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
		Window window = new Window
		{
			Title = Loc.T("Moku tour"),
			WindowStyle = WindowStyle.None,
			AllowsTransparency = true,
			Background = System.Windows.Media.Brushes.Transparent,
			ShowInTaskbar = false,
			ResizeMode = ResizeMode.NoResize,
			Topmost = true,
			Left = screen.Left,
			Top = screen.Top,
			Width = screen.Width,
			Height = screen.Height
		};
		Canvas canvas = new Canvas();
		System.Windows.Shapes.Path dim = new System.Windows.Shapes.Path
		{
			Fill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(184, 0, 0, 0))
		};
		Ellipse ring = new Ellipse
		{
			StrokeThickness = 3.0,
			Stroke = Accent,
			IsHitTestVisible = false
		};
		Ellipse glow = new Ellipse
		{
			StrokeThickness = 14.0,
			Stroke = new SolidColorBrush(System.Windows.Media.Color.FromArgb(64, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			IsHitTestVisible = false
		};
		canvas.Children.Add(dim);
		canvas.Children.Add(glow);
		canvas.Children.Add(ring);
		TextBlock title = new TextBlock
		{
			Foreground = Text,
			FontFamily = Font,
			FontSize = 17.0,
			FontWeight = FontWeights.SemiBold,
			TextWrapping = TextWrapping.Wrap
		};
		TextBlock body = new TextBlock
		{
			Foreground = Muted,
			FontFamily = Font,
			FontSize = 13.0,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(0.0, 6.0, 0.0, 0.0)
		};
		TextBlock count = new TextBlock
		{
			Foreground = Muted,
			FontFamily = Font,
			FontSize = 11.0,
			VerticalAlignment = VerticalAlignment.Center
		};
		Button next = SmallButton("Next", delegate
		{
		});
		next.Background = Accent;
		next.Foreground = OnAccent;
		next.FontWeight = FontWeights.SemiBold;
		next.Padding = new Thickness(18.0, 6.0, 18.0, 6.0);
		next.Template = PrimaryButtonTemplate();
		Button button = SmallButton("Skip tour", delegate
		{
		});
		button.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(0.0, 14.0, 0.0, 0.0),
			LastChildFill = false
		};
		DockPanel.SetDock(count, Dock.Left);
		DockPanel.SetDock(next, Dock.Right);
		DockPanel.SetDock(button, Dock.Right);
		dockPanel.Children.Add(count);
		dockPanel.Children.Add(next);
		dockPanel.Children.Add(button);
		Border border = new Border
		{
			Background = Panel,
			CornerRadius = new CornerRadius(16.0),
			BorderBrush = CardEdge,
			BorderThickness = new Thickness(1.0),
			Padding = new Thickness(18.0),
			Child = new StackPanel
			{
				Children = 
				{
					(UIElement)title,
					(UIElement)body,
					(UIElement)dockPanel
				}
			}
		};
		RenderOptions.SetClearTypeHint(border, ClearTypeHint.Enabled);
		TextOptions.SetTextFormattingMode(border, TextFormattingMode.Display);
		Grid card = new Grid
		{
			Width = 340.0 * _textScale
		};
		card.Children.Add(new Border
		{
			Background = Panel,
			CornerRadius = new CornerRadius(16.0),
			Effect = new DropShadowEffect
			{
				BlurRadius = 24.0,
				ShadowDepth = 3.0,
				Opacity = 0.4,
				Color = Colors.Black
			}
		});
		card.Children.Add(border);
		if (_textScale > 1.001)
		{
			border.LayoutTransform = new ScaleTransform(_textScale, _textScale);
		}
		canvas.Children.Add(card);
		window.Content = canvas;
		int index = -1;
		bool finished = false;
		next.Click += delegate
		{
			if (index + 1 < steps.Count)
			{
				Show(index + 1);
			}
			else
			{
				Finish();
			}
		};
		button.Click += delegate
		{
			Finish();
		};
		window.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				Finish();
			}
			else
			{
				Key key = e.Key;
				if ((key == Key.Return || key == Key.Space || key == Key.Right) ? true : false)
				{
					if (index + 1 < steps.Count)
					{
						Show(index + 1);
					}
					else
					{
						Finish();
					}
				}
			}
		};
		window.Loaded += delegate
		{
			Show(0);
		};
		window.Closed += delegate
		{
			if (_tour == window)
			{
				_tour = null;
			}
			if (!finished)
			{
				finished = true;
				onDone();
			}
		};
		return window;
		void Finish()
		{
			if (!finished)
			{
				finished = true;
				window.Close();
				onDone();
			}
		}
		void Place(TourStep step)
		{
			Matrix matrix = PresentationSource.FromVisual(window)?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
			Rect rect = step.Spot();
			System.Windows.Point point = matrix.Transform(new System.Windows.Point(rect.Left, rect.Top));
			System.Windows.Point point2 = matrix.Transform(new System.Windows.Point(rect.Right, rect.Bottom));
			Rect rect2 = new Rect(point, point2);
			rect2.Offset(0.0 - screen.Left, 0.0 - screen.Top);
			rect2.Inflate(18.0, 14.0);
			EllipseGeometry geometry = new EllipseGeometry(rect2);
			dim.Data = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(0.0, 0.0, screen.Width, screen.Height)), geometry);
			Ellipse[] array = new Ellipse[2] { ring, glow };
			foreach (Ellipse obj in array)
			{
				obj.Width = rect2.Width;
				obj.Height = rect2.Height;
				Canvas.SetLeft(obj, rect2.Left);
				Canvas.SetTop(obj, rect2.Top);
			}
			card.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
			double length = Math.Clamp(rect2.Left + rect2.Width / 2.0 - card.Width / 2.0, 16.0, screen.Width - card.Width - 16.0);
			double num = rect2.Bottom + 18.0;
			double length2 = ((num + card.DesiredSize.Height < screen.Height - 16.0) ? num : (rect2.Top - card.DesiredSize.Height - 18.0));
			Canvas.SetLeft(card, length);
			Canvas.SetTop(card, length2);
			DoubleAnimation doubleAnimation = new DoubleAnimation(1.0, 0.35, TimeSpan.FromMilliseconds(900L))
			{
				AutoReverse = true,
				RepeatBehavior = new RepeatBehavior(3.0),
				FillBehavior = FillBehavior.Stop
			};
			Timeline.SetDesiredFrameRate(doubleAnimation, 20);
			glow.BeginAnimation(UIElement.OpacityProperty, doubleAnimation);
		}
		void Show(int i)
		{
			index = i;
			TourStep step2 = steps[i];
			step2.OnShow?.Invoke();
			DispatcherTimer settle = new DispatcherTimer
			{
				Interval = TimeSpan.FromMilliseconds((step2.OnShow != null) ? 450 : 0)
			};
			settle.Tick += delegate
			{
				settle.Stop();
				Place(step2);
			};
			settle.Start();
			title.Text = Loc.T(step2.Title);
			body.Text = Loc.T(step2.Body);
			count.Text = $"{i + 1} / {steps.Count}";
			next.Content = Loc.T((i == steps.Count - 1) ? "Done" : "Next");
		}
	}

	public static void ShowWelcome(Settings current, SettingsContext context, Action<Settings> onChange, Func<bool> islandOpened, Action onFinished)
	{
		Ui().BeginInvoke((Action)delegate
		{
			Window welcome = _welcome;
			if (welcome != null && welcome.IsVisible)
			{
				BringToFront(_welcome);
			}
			else
			{
				// MOKU_WELCOME_PAGE opens a given page, for screenshots on a test data folder.
				int.TryParse(Environment.GetEnvironmentVariable("MOKU_WELCOME_PAGE"), out int startPage);
				_welcome = BuildWelcome(current, context, onChange, islandOpened, onFinished, string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MOKU_DATA_DIR")) ? 0 : startPage);
				BringToFront(_welcome);
			}
		});
	}

	private static TextBlock Heading(string text)
	{
		TextBlock textBlock = Label(text, Text, 24.0, FontWeights.SemiBold);
		textBlock.Margin = new Thickness(0.0, 0.0, 0.0, 8.0);
		return textBlock;
	}

	private static TextBlock Paragraph(string text)
	{
		TextBlock textBlock = Label(text, Muted, 13.5, null);
		textBlock.LineHeight = 20.0;
		return textBlock;
	}

	private static Button WideButton(string text, bool primary)
	{
		Button button = SmallButton(text, delegate
		{
		});
		button.Padding = new Thickness(22.0, 8.0, 22.0, 8.0);
		button.FontSize = 13.0;
		if (primary)
		{
			button.Background = Accent;
			button.Foreground = OnAccent;
			button.FontWeight = FontWeights.SemiBold;
			button.Template = PrimaryButtonTemplate();
		}
		return button;
	}

	private static ControlTemplate PrimaryButtonTemplate()
	{
		FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(Border), "bg");
		frameworkElementFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(16.0));
		frameworkElementFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
		frameworkElementFactory.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
		FrameworkElementFactory frameworkElementFactory2 = new FrameworkElementFactory(typeof(ContentPresenter), "content");
		frameworkElementFactory2.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
		frameworkElementFactory2.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
		frameworkElementFactory2.SetValue(TextElement.ForegroundProperty, OnAccent);
		frameworkElementFactory.AppendChild(frameworkElementFactory2);
		ControlTemplate obj = new ControlTemplate(typeof(Button))
		{
			VisualTree = frameworkElementFactory
		};
		Trigger trigger = new Trigger
		{
			Property = UIElement.IsMouseOverProperty,
			Value = true
		};
		trigger.Setters.Add(new Setter(Border.BackgroundProperty, AccentHover, "bg"));
		trigger.Setters.Add(new Setter(TextElement.ForegroundProperty, OnAccentHover, "content"));
		obj.Triggers.Add(trigger);
		Trigger pressed = new Trigger
		{
			Property = ButtonBase.IsPressedProperty,
			Value = true
		};
		pressed.Setters.Add(new Setter(Border.BackgroundProperty, Look.AccentPressed, "bg"));
		obj.Triggers.Add(pressed);
		return obj;
	}

	// A caption button's glyph: a thin 10 px path in the button's foreground.
	private static FrameworkElement CaptionGlyph(string data)
	{
		System.Windows.Shapes.Path glyph = new System.Windows.Shapes.Path
		{
			Data = Geometry.Parse(data),
			StrokeThickness = 1.0,
			Width = 10.0,
			Height = 10.0,
			Stretch = Stretch.None,
			SnapsToDevicePixels = true,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		glyph.SetBinding(Shape.StrokeProperty, new Binding("Foreground")
		{
			RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Control), 1)
		});
		return glyph;
	}

	// Windows 11's caption buttons: square, no corners; hover fills white 8 %, the close button turns
	// #FF453A with a white glyph; pressed is a little darker.
	private static ControlTemplate CaptionButtonTemplate(bool closing)
	{
		FrameworkElementFactory face = new FrameworkElementFactory(typeof(Border), "face");
		face.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
		FrameworkElementFactory presenter = new FrameworkElementFactory(typeof(ContentPresenter), "content");
		presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
		presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
		face.AppendChild(presenter);
		ControlTemplate template = new ControlTemplate(typeof(Button))
		{
			VisualTree = face
		};
		Trigger over = new Trigger
		{
			Property = UIElement.IsMouseOverProperty,
			Value = true
		};
		over.Setters.Add(new Setter(Border.BackgroundProperty, closing ? Look.Red : Freeze(255, 255, 255, 20), "face"));
		if (closing)
		{
			over.Setters.Add(new Setter(Control.ForegroundProperty, System.Windows.Media.Brushes.White));
		}
		template.Triggers.Add(over);
		Trigger down = new Trigger
		{
			Property = ButtonBase.IsPressedProperty,
			Value = true
		};
		down.Setters.Add(new Setter(Border.BackgroundProperty, closing ? Freeze(0xD9, 0x3A, 0x31, byte.MaxValue) : Freeze(255, 255, 255, 12), "face"));
		template.Triggers.Add(down);
		template.Seal();
		return template;
	}

	// Checkboxes and radio buttons as macOS draws them, for any that appear in Moku's windows (implicit
	// styles on the window, so no WPF default ever shows): a 16 px rounded square (4.5 px corners)
	// with a 1.5 px #EBEBF5-30 % outline when off, filled with the switch colour and a white tick that
	// draws itself in over 160 ms when on; a 16 px circle with a 6 px white dot. Hover adds 6 % fill,
	// disabled is 40 %.
	private static void UseMacChoices(FrameworkElement root)
	{
		root.Resources[typeof(CheckBox)] = ChoiceStyle(radio: false);
		root.Resources[typeof(RadioButton)] = ChoiceStyle(radio: true);
	}

	private static Style ChoiceStyle(bool radio)
	{
		const double tickLength = 7.5;
		FrameworkElementFactory panel = new FrameworkElementFactory(typeof(StackPanel), "root");
		panel.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
		panel.SetValue(System.Windows.Controls.Panel.BackgroundProperty, System.Windows.Media.Brushes.Transparent);
		FrameworkElementFactory box = new FrameworkElementFactory(typeof(Grid));
		box.SetValue(FrameworkElement.WidthProperty, 16.0);
		box.SetValue(FrameworkElement.HeightProperty, 16.0);
		box.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
		FrameworkElementFactory face = new FrameworkElementFactory(typeof(Border), "face");
		face.SetValue(Border.CornerRadiusProperty, new CornerRadius(radio ? 8.0 : 4.5));
		face.SetValue(Border.BorderThicknessProperty, new Thickness(1.5));
		face.SetValue(Border.BorderBrushProperty, Look.CheckOutline);
		face.SetValue(Border.BackgroundProperty, System.Windows.Media.Brushes.Transparent);
		box.AppendChild(face);
		FrameworkElementFactory hover = new FrameworkElementFactory(typeof(Border), "hover");
		hover.SetValue(Border.CornerRadiusProperty, new CornerRadius(radio ? 8.0 : 4.5));
		hover.SetValue(Border.BackgroundProperty, Freeze(255, 255, 255, 15));
		hover.SetValue(UIElement.VisibilityProperty, Visibility.Hidden);
		box.AppendChild(hover);
		FrameworkElementFactory mark;
		if (radio)
		{
			mark = new FrameworkElementFactory(typeof(Ellipse), "mark");
			mark.SetValue(FrameworkElement.WidthProperty, 6.0);
			mark.SetValue(FrameworkElement.HeightProperty, 6.0);
			mark.SetValue(Shape.FillProperty, System.Windows.Media.Brushes.White);
			mark.SetValue(UIElement.VisibilityProperty, Visibility.Hidden);
		}
		else
		{
			// The tick's dash covers its whole length (about 12 px at 1.8 px wide); offsetting the dash
			// by its own length hides it, and animating the offset to 0 draws it in.
			mark = new FrameworkElementFactory(typeof(System.Windows.Shapes.Path), "mark");
			mark.SetValue(System.Windows.Shapes.Path.DataProperty, Geometry.Parse("M 4,8.2 L 7,11 L 12,5"));
			mark.SetValue(Shape.StrokeProperty, System.Windows.Media.Brushes.White);
			mark.SetValue(Shape.StrokeThicknessProperty, 1.8);
			mark.SetValue(Shape.StrokeStartLineCapProperty, PenLineCap.Round);
			mark.SetValue(Shape.StrokeEndLineCapProperty, PenLineCap.Round);
			mark.SetValue(Shape.StrokeLineJoinProperty, PenLineJoin.Round);
			mark.SetValue(Shape.StrokeDashArrayProperty, new DoubleCollection { tickLength, tickLength + 1.0 });
			mark.SetValue(Shape.StrokeDashOffsetProperty, tickLength);
			mark.SetValue(UIElement.VisibilityProperty, Visibility.Hidden);
		}
		box.AppendChild(mark);
		panel.AppendChild(box);
		FrameworkElementFactory content = new FrameworkElementFactory(typeof(ContentPresenter));
		content.SetValue(FrameworkElement.MarginProperty, new Thickness(8.0, 0.0, 0.0, 0.0));
		content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
		panel.AppendChild(content);
		ControlTemplate template = new ControlTemplate(radio ? typeof(RadioButton) : typeof(CheckBox))
		{
			VisualTree = panel
		};
		Trigger on = new Trigger
		{
			Property = ToggleButton.IsCheckedProperty,
			Value = true
		};
		on.Setters.Add(new Setter(Border.BackgroundProperty, Look.SwitchOn, "face"));
		on.Setters.Add(new Setter(Border.BorderBrushProperty, Look.SwitchOn, "face"));
		on.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "mark"));
		if (!radio)
		{
			DoubleAnimation draw = new DoubleAnimation(tickLength, 0.0, new Duration(TimeSpan.FromMilliseconds(SmoothScroll.ReduceMotion ? 0.0 : 160.0)))
			{
				EasingFunction = new CubicEase
				{
					EasingMode = EasingMode.EaseOut
				}
			};
			Storyboard.SetTargetName(draw, "mark");
			Storyboard.SetTargetProperty(draw, new PropertyPath(Shape.StrokeDashOffsetProperty));
			Storyboard drawIn = new Storyboard();
			drawIn.Children.Add(draw);
			on.EnterActions.Add(new BeginStoryboard
			{
				Storyboard = drawIn
			});
		}
		template.Triggers.Add(on);
		Trigger over = new Trigger
		{
			Property = UIElement.IsMouseOverProperty,
			Value = true
		};
		over.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "hover"));
		template.Triggers.Add(over);
		Trigger disabled = new Trigger
		{
			Property = UIElement.IsEnabledProperty,
			Value = false
		};
		disabled.Setters.Add(new Setter(UIElement.OpacityProperty, Look.DisabledOpacity, "root"));
		template.Triggers.Add(disabled);
		Style style = new Style(radio ? typeof(RadioButton) : typeof(CheckBox));
		style.Setters.Add(new Setter(Control.TemplateProperty, template));
		style.Setters.Add(new Setter(Control.ForegroundProperty, Look.TextPrimary));
		style.Setters.Add(new Setter(Control.FontFamilyProperty, Look.Font));
		style.Setters.Add(new Setter(Control.FontSizeProperty, Look.ControlTextSize));
		style.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Hand));
		style.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, FocusRingStyle(radio ? 8.0 : 4.5)));
		style.Seal();
		return style;
	}

	private static void OpenUri(string uri)
	{
		try
		{
			Process.Start(new ProcessStartInfo(uri)
			{
				UseShellExecute = true
			});
		}
		catch (Exception ex)
		{
			Log.Write("Open " + uri + ": " + ex.Message);
		}
	}

	private static BitmapImage? LogoImage()
	{
		if (_logo != null)
		{
			return _logo;
		}
		try
		{
			using Stream stream = typeof(SettingsWindow).Assembly.GetManifestResourceStream("Moku.Assets.logo-128.png");
			if (stream == null)
			{
				return null;
			}
			BitmapImage bitmapImage = new BitmapImage();
			bitmapImage.BeginInit();
			bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
			bitmapImage.StreamSource = stream;
			bitmapImage.EndInit();
			bitmapImage.Freeze();
			_logo = bitmapImage;
		}
		catch (Exception ex)
		{
			Log.Write("Logo: " + ex.Message);
		}
		return _logo;
	}

	[DllImport("dwmapi.dll")]
	private static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);

	private static void Frame(Window window, FrameworkElement content, double radius, bool resizable, bool clearGlass = false, bool islandGlass = true)
	{
		window.UseLayoutRounding = true;
		window.SnapsToDevicePixels = true;
		window.ResizeMode = (resizable ? ResizeMode.CanResize : ResizeMode.NoResize);
		double num = FittingScale(window, _textScale);
		TextOptions.SetTextFormattingMode(window, (!(num > 1.001)) ? TextFormattingMode.Display : TextFormattingMode.Ideal);
		TextOptions.SetTextRenderingMode(window, TextRenderingMode.ClearType);
		if (num > 1.001)
		{
			content.LayoutTransform = new ScaleTransform(num, num);
			Grow(window, num);
		}
		if (UsesSystemFrame)
		{
			NativeWindowFrame(window, content, resizable, clearGlass, islandGlass);
		}
		else if (_glassTheme && islandGlass)
		{
			GlassWindowFrame(window, content, radius, resizable, clearGlass);
		}
		else
		{
			DrawnWindowFrame(window, content, radius, resizable);
		}
	}

	private static double FittingScale(Window window, double scale)
	{
		if (window.ResizeMode == ResizeMode.CanResize)
		{
			return scale;
		}
		Rect workArea = SystemParameters.WorkArea;
		if (!double.IsNaN(window.Width) && window.Width > 0.0)
		{
			scale = Math.Min(scale, (workArea.Width - 40.0) / window.Width);
		}
		if (!double.IsNaN(window.Height) && window.Height > 0.0)
		{
			scale = Math.Min(scale, (workArea.Height - 40.0) / window.Height);
		}
		return Math.Max(1.0, scale);
	}

	private static void Grow(Window window, double scale)
	{
		Rect workArea = SystemParameters.WorkArea;
		if (!double.IsNaN(window.Width))
		{
			window.Width = Math.Min(window.Width * scale, workArea.Width - 40.0);
		}
		if (!double.IsNaN(window.Height))
		{
			window.Height = Math.Min(window.Height * scale, workArea.Height - 40.0);
		}
		window.MinWidth = Math.Min(window.MinWidth * scale, workArea.Width - 40.0);
		window.MinHeight = Math.Min(window.MinHeight * scale, workArea.Height - 40.0);
	}

	private static void NativeWindowFrame(Window window, FrameworkElement content, bool resizable, bool clearGlass = false, bool islandGlass = true)
	{
		window.AllowsTransparency = false;
		window.WindowStyle = WindowStyle.SingleBorderWindow;
		window.Background = Panel;
		Border border = new Border
		{
			Background = Panel,
			Child = content
		};
		window.Content = border;
		GlassSurface.Attach(window, border, 0.0, SurfaceColor, _glassTheme && islandGlass, clearGlass);
		WindowChrome.SetWindowChrome(window, new WindowChrome
		{
			CaptionHeight = 0.0,
			GlassFrameThickness = new Thickness(0.0),
			CornerRadius = new CornerRadius(0.0),
			ResizeBorderThickness = (resizable ? new Thickness(6.0) : new Thickness(0.0)),
			UseAeroCaptionButtons = false
		});
		window.SourceInitialized += delegate
		{
			nint handle = new WindowInteropHelper(window).Handle;
			int value = 1;
			DwmSetWindowAttribute(handle, 20, ref value, 4);
			int value2 = 2;
			DwmSetWindowAttribute(handle, 33, ref value2, 4);
			int value3 = 4209210;
			DwmSetWindowAttribute(handle, 34, ref value3, 4);
		};
	}

	private static void DrawnWindowFrame(Window window, FrameworkElement content, double radius, bool resizable)
	{
		HookClearType();
		window.ContentRendered += delegate
		{
			Redraw(window);
		};
		window.WindowStyle = WindowStyle.None;
		window.AllowsTransparency = true;
		window.Background = System.Windows.Media.Brushes.Transparent;
		if (!double.IsNaN(window.Width))
		{
			window.Width += 20.0;
		}
		if (!double.IsNaN(window.Height))
		{
			window.Height += 20.0;
		}
		window.MinWidth += 20.0;
		window.MinHeight += 20.0;
		Border element = new Border
		{
			Background = Panel,
			CornerRadius = new CornerRadius(radius),
			Effect = new DropShadowEffect
			{
				BlurRadius = 18.0,
				ShadowDepth = 2.0,
				Opacity = 0.32,
				Color = Colors.Black
			},
			CacheMode = new BitmapCache()
		};
		Border border = new Border
		{
			Background = Panel,
			CornerRadius = new CornerRadius(radius),
			BorderBrush = CardEdge,
			BorderThickness = new Thickness(1.0),
			Child = content
		};
		GlassSurface.Attach(window, border, 10.0, SurfaceColor, _glassTheme);
		RenderOptions.SetClearTypeHint(border, ClearTypeHint.Enabled);
		ClipToCorners(content, (radius - 1.0) / Math.Max(1.0, _textScale));
		Grid grid = new Grid
		{
			Margin = new Thickness(10.0)
		};
		grid.Children.Add(element);
		grid.Children.Add(border);
		window.Content = grid;
		if (resizable)
		{
			WindowChrome.SetWindowChrome(window, new WindowChrome
			{
				CaptionHeight = 0.0,
				CornerRadius = new CornerRadius(0.0),
				GlassFrameThickness = new Thickness(0.0),
				ResizeBorderThickness = new Thickness(10.0),
				UseAeroCaptionButtons = false
			});
		}
	}

	private static void GlassWindowFrame(Window window, FrameworkElement content, double radius, bool resizable, bool clearGlass = false)
	{
		HookClearType();
		window.ContentRendered += delegate
		{
			Redraw(window);
		};
		window.WindowStyle = WindowStyle.None;
		window.AllowsTransparency = false;
		window.ResizeMode = ResizeMode.NoResize;
		window.Background = System.Windows.Media.Brushes.Transparent;
		if (!double.IsNaN(window.Width))
		{
			window.Width += 20.0;
		}
		if (!double.IsNaN(window.Height))
		{
			window.Height += 20.0;
		}
		window.MinWidth += 20.0;
		window.MinHeight += 20.0;
		WindowChrome.SetWindowChrome(window, new WindowChrome
		{
			CaptionHeight = 0.0,
			GlassFrameThickness = new Thickness(-1.0),
			CornerRadius = new CornerRadius(0.0),
			ResizeBorderThickness = new Thickness(0.0),
			UseAeroCaptionButtons = false
		});
		Border element = new Border
		{
			Background = Panel,
			CornerRadius = new CornerRadius(radius),
			Effect = new DropShadowEffect
			{
				BlurRadius = 18.0,
				ShadowDepth = 2.0,
				Opacity = 0.32,
				Color = Colors.Black
			},
			CacheMode = new BitmapCache()
		};
		Border border = new Border
		{
			Background = Panel,
			CornerRadius = new CornerRadius(radius),
			BorderBrush = CardEdge,
			BorderThickness = new Thickness(1.0),
			Child = content
		};
		GlassSurface.Attach(window, border, 10.0, SurfaceColor, glass: true, clearGlass);
		RenderOptions.SetClearTypeHint(border, ClearTypeHint.Enabled);
		ClipToCorners(content, (radius - 1.0) / Math.Max(1.0, _textScale));
		Grid grid = new Grid
		{
			Margin = new Thickness(10.0)
		};
		grid.Children.Add(element);
		grid.Children.Add(border);
		Grid grid2 = new Grid();
		grid2.Children.Add(grid);
		if (resizable)
		{
			AddResizeEdges(window, grid2);
		}
		window.Content = grid2;
	}

	private static void AddResizeEdges(Window window, Grid root)
	{
		(HorizontalAlignment, VerticalAlignment, int, int, Cursor)[] array = new(HorizontalAlignment, VerticalAlignment, int, int, Cursor)[8]
		{
			(HorizontalAlignment.Left, VerticalAlignment.Stretch, -1, 0, Cursors.SizeWE),
			(HorizontalAlignment.Right, VerticalAlignment.Stretch, 1, 0, Cursors.SizeWE),
			(HorizontalAlignment.Stretch, VerticalAlignment.Top, 0, -1, Cursors.SizeNS),
			(HorizontalAlignment.Stretch, VerticalAlignment.Bottom, 0, 1, Cursors.SizeNS),
			(HorizontalAlignment.Left, VerticalAlignment.Top, -1, -1, Cursors.SizeNWSE),
			(HorizontalAlignment.Right, VerticalAlignment.Bottom, 1, 1, Cursors.SizeNWSE),
			(HorizontalAlignment.Right, VerticalAlignment.Top, 1, -1, Cursors.SizeNESW),
			(HorizontalAlignment.Left, VerticalAlignment.Bottom, -1, 1, Cursors.SizeNESW)
		};
		for (int i = 0; i < array.Length; i++)
		{
			(HorizontalAlignment, VerticalAlignment, int, int, Cursor) tuple = array[i];
			HorizontalAlignment item = tuple.Item1;
			VerticalAlignment item2 = tuple.Item2;
			int item3 = tuple.Item3;
			int item4 = tuple.Item4;
			Cursor item5 = tuple.Item5;
			bool flag = item3 != 0 && item4 != 0;
			System.Windows.Shapes.Rectangle rectangle = new System.Windows.Shapes.Rectangle
			{
				Fill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(1, 0, 0, 0)),
				HorizontalAlignment = item,
				VerticalAlignment = item2,
				Width = ((item3 != 0) ? (10.0 * (double)((!flag) ? 1 : 2)) : double.NaN),
				Height = ((item4 != 0) ? (10.0 * (double)((!flag) ? 1 : 2)) : double.NaN),
				Cursor = item5
			};
			WireResize(window, rectangle, item3, item4);
			root.Children.Add(rectangle);
		}
	}

	private static void WireResize(Window window, System.Windows.Shapes.Rectangle grip, int edgeX, int edgeY)
	{
		POINT start = default(POINT);
		RECT from = default(RECT);
		grip.MouseLeftButtonDown += delegate(object _, MouseButtonEventArgs e)
		{
			nint handle = new WindowInteropHelper(window).Handle;
			if (handle != 0 && window.WindowState == WindowState.Normal && Win32.GetCursorPos(out start) && Win32.GetWindowRect(handle, out from))
			{
				grip.CaptureMouse();
				e.Handled = true;
			}
		};
		grip.MouseMove += delegate
		{
			if (grip.IsMouseCaptured && Win32.GetCursorPos(out var lpPoint))
			{
				nint handle2 = new WindowInteropHelper(window).Handle;
				double num = (double)Win32.GetDpiForWindow(handle2) / 96.0;
				int num2 = (int)Math.Ceiling(window.MinWidth * num);
				int num3 = (int)Math.Ceiling(window.MinHeight * num);
				int num4 = lpPoint.X - start.X;
				int num5 = lpPoint.Y - start.Y;
				int num6 = from.Left;
				int num7 = from.Top;
				int num8 = from.Right;
				int num9 = from.Bottom;
				if (edgeX < 0)
				{
					num6 = Math.Min(from.Left + num4, num8 - num2);
				}
				if (edgeX > 0)
				{
					num8 = Math.Max(from.Right + num4, num6 + num2);
				}
				if (edgeY < 0)
				{
					num7 = Math.Min(from.Top + num5, num9 - num3);
				}
				if (edgeY > 0)
				{
					num9 = Math.Max(from.Bottom + num5, num7 + num3);
				}
				Win32.SetWindowPos(handle2, 0, num6, num7, num8 - num6, num9 - num7, 20u);
			}
		};
		grip.MouseLeftButtonUp += delegate
		{
			grip.ReleaseMouseCapture();
		};
	}

	private static void ClipToCorners(FrameworkElement element, double radius)
	{
		element.SizeChanged += delegate
		{
			Clip();
		};
		void Clip()
		{
			element.Clip = new RectangleGeometry(new Rect(0.0, 0.0, element.ActualWidth, element.ActualHeight), radius, radius);
		}
	}

	// A scroll view with macOS's overlay scrollbar (for views that don't use FadeEdges).
	private static FrameworkElement OverlayScrollbar(ScrollViewer scroll)
	{
		SmoothScroll.Attach(scroll);
		Grid host = new Grid
		{
			Children = { (UIElement)scroll }
		};
		AddOverlayScrollbar(scroll, host);
		return host;
	}

	// macOS's overlay scrollbar over `scroll` (which must be a child of `host`): a thumb 6 px wide
	// (10 when the pointer is on it), white at 35 % (50 %), 3 px in from the right edge, no track. It
	// takes no layout width: the view's own bar stays hidden. It fades in while the view scrolls or
	// the pointer is near the right edge and fades out a second after (150 ms fades, none with reduce
	// motion). The thumb drags; a click above or below it pages.
	private static void AddOverlayScrollbar(ScrollViewer scroll, Grid host)
	{
		scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
		System.Windows.Media.Brush idle = Freeze(255, 255, 255, 89);
		System.Windows.Media.Brush hot = Freeze(255, 255, 255, 128);
		Border thumb = new Border
		{
			Width = 6.0,
			CornerRadius = new CornerRadius(3.0),
			Background = idle,
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(0.0, 3.0, 3.0, 0.0),
			IsHitTestVisible = false
		};
		// The gutter: a 14 px strip along the right edge that notices the pointer, takes the clicks
		// that page and the drags, and passes the wheel on to the view.
		Grid gutter = new Grid
		{
			Width = 14.0,
			HorizontalAlignment = HorizontalAlignment.Right,
			Background = System.Windows.Media.Brushes.Transparent,
			Opacity = 0.0,
			Visibility = Visibility.Collapsed,
			Children = { (UIElement)thumb }
		};
		Grid.SetRowSpan(gutter, Math.Max(1, host.RowDefinitions.Count));
		Grid.SetColumnSpan(gutter, Math.Max(1, host.ColumnDefinitions.Count));
		host.Children.Add(gutter);
		DispatcherTimer hide = new DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(1.0)
		};
		bool hovered = false;
		bool dragging = false;
		double grabY = 0.0;
		double grabOffset = 0.0;
		hide.Tick += delegate
		{
			hide.Stop();
			if (!hovered && !dragging)
			{
				Fade(0.0);
			}
		};
		scroll.ScrollChanged += delegate(object _, ScrollChangedEventArgs e)
		{
			Place();
			if (e.VerticalChange != 0.0)
			{
				Show();
			}
		};
		scroll.SizeChanged += delegate
		{
			Place();
		};
		gutter.MouseEnter += delegate
		{
			hovered = true;
			Hot(on: true);
			Show();
		};
		gutter.MouseLeave += delegate
		{
			hovered = false;
			if (!dragging)
			{
				Hot(on: false);
			}
			Show();
		};
		gutter.MouseWheel += delegate(object _, MouseWheelEventArgs e)
		{
			e.Handled = true;
			scroll.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta)
			{
				RoutedEvent = UIElement.PreviewMouseWheelEvent,
				Source = scroll
			});
		};
		gutter.MouseLeftButtonDown += delegate(object _, MouseButtonEventArgs e)
		{
			double y = e.GetPosition(gutter).Y;
			double top = thumb.Margin.Top;
			if (y >= top && y <= top + thumb.Height)
			{
				dragging = true;
				grabY = y;
				grabOffset = scroll.VerticalOffset;
				gutter.CaptureMouse();
			}
			else
			{
				// A click above or below the thumb pages, as macOS does by default.
				SmoothScroll.ScrollBy(scroll, ((y < top) ? (-1.0) : 1.0) * Math.Max(40.0, scroll.ViewportHeight - 40.0));
			}
			e.Handled = true;
		};
		gutter.MouseMove += delegate(object _, MouseEventArgs e)
		{
			if (dragging)
			{
				double travel = Math.Max(1.0, Track() - thumb.Height);
				double next = grabOffset + (e.GetPosition(gutter).Y - grabY) / travel * scroll.ScrollableHeight;
				scroll.ScrollToVerticalOffset(Math.Clamp(next, 0.0, scroll.ScrollableHeight));
			}
		};
		gutter.MouseLeftButtonUp += delegate(object _, MouseButtonEventArgs e)
		{
			if (dragging)
			{
				dragging = false;
				gutter.ReleaseMouseCapture();
				if (!hovered)
				{
					Hot(on: false);
				}
				Show();
				e.Handled = true;
			}
		};
		gutter.LostMouseCapture += delegate
		{
			dragging = false;
		};
		double Track()
		{
			return Math.Max(0.0, scroll.ViewportHeight - 6.0);
		}
		void Place()
		{
			bool scrollable = scroll.ScrollableHeight > 0.5 && scroll.ViewportHeight > 30.0;
			gutter.Visibility = ((!scrollable) ? Visibility.Collapsed : Visibility.Visible);
			if (scrollable)
			{
				double track = Track();
				double height = Math.Max(24.0, Math.Round(track * scroll.ViewportHeight / Math.Max(1.0, scroll.ExtentHeight)));
				double top = 3.0 + Math.Round((track - height) * (scroll.VerticalOffset / scroll.ScrollableHeight));
				thumb.Height = height;
				thumb.Margin = new Thickness(0.0, top, 3.0, 0.0);
			}
		}
		void Hot(bool on)
		{
			thumb.Width = (on ? 10.0 : 6.0);
			thumb.Background = (on ? hot : idle);
		}
		void Show()
		{
			Fade(1.0);
			hide.Stop();
			hide.Start();
		}
		void Fade(double to)
		{
			if (SmoothScroll.ReduceMotion)
			{
				gutter.BeginAnimation(UIElement.OpacityProperty, null);
				gutter.Opacity = to;
				return;
			}
			if (Math.Abs(gutter.Opacity - to) < 0.01 && !gutter.HasAnimatedProperties)
			{
				return;
			}
			gutter.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(150.0)));
		}
	}

	// topFade: false where a toolbar above the scroll shows a hairline instead (the settings window).
	private static FrameworkElement FadeEdges(ScrollViewer scroll, double fade = 22.0, System.Windows.Media.Brush? surface = null, bool topFade = true)
	{
		SmoothScroll.Attach(scroll);
		System.Windows.Media.Color colour = (((surface ?? Panel) is SolidColorBrush solidColorBrush) ? solidColorBrush.Color : Colors.Black);
		System.Windows.Shapes.Rectangle topStrip = Strip(top: true);
		topStrip.Opacity = (topFade ? 1.0 : 0.0);
		System.Windows.Shapes.Rectangle bottomStrip = Strip(top: false);
		scroll.SizeChanged += delegate
		{
			Update();
		};
		scroll.ScrollChanged += delegate
		{
			Update();
		};
		Grid host = new Grid
		{
			Children =
			{
				(UIElement)scroll,
				(UIElement)topStrip,
				(UIElement)bottomStrip
			}
		};
		AddOverlayScrollbar(scroll, host);
		return host;
		System.Windows.Shapes.Rectangle Strip(bool top)
		{
			LinearGradientBrush linearGradientBrush = new LinearGradientBrush
			{
				StartPoint = new System.Windows.Point(0.0, (!top) ? 1 : 0),
				EndPoint = new System.Windows.Point(0.0, top ? 1 : 0)
			};
			linearGradientBrush.GradientStops.Add(new GradientStop(colour, 0.0));
			linearGradientBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0, colour.R, colour.G, colour.B), 1.0));
			linearGradientBrush.Freeze();
			return new System.Windows.Shapes.Rectangle
			{
				Height = fade,
				Fill = linearGradientBrush,
				IsHitTestVisible = false,
				VerticalAlignment = ((!top) ? VerticalAlignment.Bottom : VerticalAlignment.Top),
				Visibility = Visibility.Collapsed
			};
		}
		void Update()
		{
			bool flag = scroll.ActualHeight > fade * 2.0;
			topStrip.Visibility = ((!flag || !(scroll.VerticalOffset > 0.5)) ? Visibility.Collapsed : Visibility.Visible);
			bottomStrip.Visibility = ((!flag || !(scroll.VerticalOffset < scroll.ScrollableHeight - 0.5)) ? Visibility.Collapsed : Visibility.Visible);
		}
	}

	private static void HookClearType()
	{
		if (!_clearTypeHooked)
		{
			_clearTypeHooked = true;
			EventManager.RegisterClassHandler(typeof(FrameworkElement), FrameworkElement.LoadedEvent, new RoutedEventHandler(OnElementLoaded));
		}
	}

	private static bool SeeThrough(Window window)
	{
		if (!window.AllowsTransparency)
		{
			if (window.Background is SolidColorBrush { Color: var color })
			{
				return color.A == 0;
			}
			return false;
		}
		return true;
	}

	private static void Redraw(DependencyObject node)
	{
		if (node is UIElement uIElement)
		{
			RenderOptions.SetClearTypeHint(uIElement, ClearTypeHint.Enabled);
			uIElement.InvalidateVisual();
		}
		for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
		{
			Redraw(VisualTreeHelper.GetChild(node, i));
		}
	}

	private static void OnElementLoaded(object sender, RoutedEventArgs e)
	{
		if (sender is FrameworkElement frameworkElement)
		{
			Window window = Window.GetWindow(frameworkElement);
			if (window != null && SeeThrough(window))
			{
				RenderOptions.SetClearTypeHint(frameworkElement, ClearTypeHint.Enabled);
			}
		}
	}
}
