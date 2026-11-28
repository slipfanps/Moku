using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using Moku.Core.Diagnostics;
using Moku.Localization;
using Moku.Scene;

namespace Moku.Configuration;

// First-run onboarding, after macOS's Setup Assistant: one idea per page, a picture at the top, a
// centred title with one line under it, the choice itself, and Back / Continue at the bottom with
// page dots between them. Every choice applies at once (the island and taskbar change while you
// watch), and everything here is also in Settings.
internal static partial class SettingsWindow
{
	// While the welcome window is up the island keeps its tips to itself (see App.Tips.cs).
	internal static bool WelcomeOpen => _welcome != null;

	private const double WelcomeWidth = 720.0;

	private const double WelcomeHeight = 620.0;

	private const double WelcomeColumn = 580.0;

	private static Window BuildWelcome(Settings settings, SettingsContext context, Action<Settings> onChange, Func<bool> islandOpened, Action onFinished, int startPage = 0)
	{
		Settings state = settings;
		_shared = settings;
		UseIslandTheme(state);
		Window self = null;
		IslandPreview preview = null;
		List<Action> stops = new List<Action>();

		// 1. Hello, and the language.
		List<(string Key, string Label)> languages = new List<(string, string)> { ("auto", Loc.T("Same as Windows")) };
		languages.AddRange(Loc.Languages.Select((Loc.Language l) => (Code: l.Code, Name: l.Name)));
		Border languageGroup = Group(SelectRow("Language", "The island, its notices and its windows.", languages, state.Language, delegate(string key)
		{
			Update((Settings s) => s with
			{
				Language = key
			});
			Loc.Apply(key);
			Window old = self;
			Window rebuilt = BuildWelcome(state, context, onChange, islandOpened, onFinished);
			rebuilt.WindowStartupLocation = WindowStartupLocation.Manual;
			rebuilt.Left = old?.Left ?? rebuilt.Left;
			rebuilt.Top = old?.Top ?? rebuilt.Top;
			_welcomeRebuilding = true;
			old?.Close();
			_welcomeRebuilding = false;
			_welcome = rebuilt;
			BringToFront(rebuilt);
		}));
		FrameworkElement hello = WelcomePage(WelcomeLogo(), "Welcome to Moku", "A small island at the top of your screen: music, notifications, timers and quick actions, right where you look.", languageGroup);

		// 2. Point at the island: a looping picture, and a line that turns into a tick once it opened.
		TextBlock tryText = Label("Try it now: move your pointer to the top of the screen and rest it on the island.", Look.TextPrimary, 13.0);
		tryText.TextWrapping = TextWrapping.Wrap;
		tryText.VerticalAlignment = VerticalAlignment.Center;
		Border tryMark = new Border
		{
			Width = 22.0,
			Height = 22.0,
			CornerRadius = new CornerRadius(11.0),
			Background = Look.ControlFill,
			Margin = new Thickness(0.0, 0.0, 12.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		DockPanel tryRow = new DockPanel
		{
			Margin = new Thickness(Look.CardPaddingX, 12.0, Look.CardPaddingX, 12.0)
		};
		DockPanel.SetDock(tryMark, Dock.Left);
		tryRow.Children.Add(tryMark);
		tryRow.Children.Add(tryText);
		FrameworkElement point = WelcomePage(WelcomeIslandLoop(stops), "Point at the island", "It lives at the top centre of your screen. Rest your pointer on it and it opens; move away and it closes.", Group(tryRow));
		DispatcherTimer poll = new DispatcherTimer
		{
			Interval = TimeSpan.FromMilliseconds(250.0)
		};
		poll.Tick += delegate
		{
			if (islandOpened())
			{
				poll.Stop();
				tryText.Text = Loc.T("That's it. Move away and it tucks itself back in.");
				tryMark.Background = Look.Green;
				tryMark.Child = WhiteGlyph(LucideIcon.Check, 13.0);
			}
		};
		poll.Start();
		stops.Add(poll.Stop);

		// 3. The look, with the live island above the choices.
		preview = new IslandPreview(state, delegate(string key)
		{
			Update((Settings s) => s with
			{
				MusicBackground = key
			});
		});
		preview.Height = 172.0;
		Border looks = Group(ChoiceRow("Surface", "", new (string, string)[3]
		{
			("black", "Black"),
			("graphite", "Graphite"),
			("glass", "Glass")
		}, state.Surface, delegate(string key)
		{
			if (SurfaceSafety.IsSeeThrough(key) && !SurfaceSafety.IsSeeThrough((_shared ?? state).Surface) && !Ask("See-through surface", "See-through surfaces read the screen behind the island and use more graphics memory. On a PC with limited resources this can make Moku close. Use it anyway?", "Use it", "Cancel"))
			{
				return;
			}
			SurfaceTrial.Begin(key);
			Update((Settings s) => s with
			{
				Surface = key,
				Accent = (Theme.MatchingAccent(key) ?? s.Accent)
			});
		}, 300.0), SwatchRow("Accent", "", Theme.Accents, state.Accent, (string key) => AccentColor(state.Surface, key), delegate(string key)
		{
			Update((Settings s) => s with
			{
				Accent = key
			});
		}));
		looks.Margin = new Thickness(0.0, 12.0, 0.0, 0.0);
		StackPanel lookBody = new StackPanel();
		lookBody.Children.Add(preview);
		lookBody.Children.Add(looks);
		FrameworkElement look = WelcomePage(null, "Choose a look", "You can change it any time in Settings, Appearance.", lookBody);

		// 4. The taskbar: keep Windows' or switch to one of Moku's four, each shown as a small picture.
		string barNow = state.CustomTaskbar ? global::Moku.Core.Taskbar.BarStyles.KeyOf(global::Moku.Core.Taskbar.BarStyles.Parse(state.TaskbarStyle)) : "windows";
		Border trayChoice = null;
		StackPanel bars = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Center
		};
		List<(string Key, Border Card, RadioButton Choice, FrameworkElement Badge)> barCards = new List<(string, Border, RadioButton, FrameworkElement)>();
		foreach (var (key, title, caption) in new (string, string, string)[5]
		{
			("windows", "Windows", "As it is now"),
			("grouped", "Grouped", "Tray and clock in groups"),
			("dock", "Dock at the edge", "Big icons, more behind •••"),
			("minimal", "Minimal bar", "Just the clock"),
			("macos", "Floating Dock", "Like macOS")
		})
		{
			string chosenKey = key;
			(Border card, RadioButton choice, FrameworkElement badge) = WelcomeBarCard(chosenKey, title, caption);
			// A radio button round the card: Tab reaches it, Space or Enter picks it, the arrow keys move
			// along the row, and a screen reader hears "Grouped, Tray and clock in groups, 2 of 5, selected".
			choice.Click += delegate
			{
				Pick(chosenKey);
			};
			choice.KeyDown += delegate(object _, KeyEventArgs e)
			{
				int step = (e.Key == Key.Right || e.Key == Key.Down) ? 1 : ((e.Key == Key.Left || e.Key == Key.Up) ? (-1) : 0);
				if (step == 0)
				{
					return;
				}
				if (Loc.Current.RightToLeft && (e.Key == Key.Left || e.Key == Key.Right))
				{
					step = -step;
				}
				int at = barCards.FindIndex(b => b.Key == chosenKey) + step;
				if (at >= 0 && at < barCards.Count)
				{
					barCards[at].Choice.Focus();
					Pick(barCards[at].Key);
				}
				e.Handled = true;
			};
			barCards.Add((chosenKey, card, choice, badge));
			bars.Children.Add(choice);
		}
		void Pick(string chosen)
		{
			if (chosen == barNow)
			{
				MarkBars();
				return;
			}
			barNow = chosen;
			Update((Settings s) => (chosen == "windows") ? (s with
			{
				CustomTaskbar = false
			}) : (s with
			{
				CustomTaskbar = true,
				TaskbarStyle = chosen
			}));
			MarkBars();
		}
		MarkBars();
		// With Moku's bar, where the tray, quick settings and clock live: on the bar, or in a small
		// capsule at the top right beside the island, as macOS keeps them in its menu bar.
		trayChoice = Group(ChoiceRow("Tray, quick settings and clock", "", new (string, string)[2]
		{
			("bar", "On the taskbar"),
			("top", "Top right")
		}, (state.TrayPlacement == "top") ? "top" : "bar", delegate(string key)
		{
			Update((Settings s) => s with
			{
				TrayPlacement = key
			});
		}, 260.0));
		trayChoice.Margin = new Thickness(0.0, 16.0, 0.0, 0.0);
		StackPanel taskbarBody = new StackPanel();
		taskbarBody.Children.Add(bars);
		taskbarBody.Children.Add(trayChoice);
		FrameworkElement taskbar = WelcomePage(null, "Your taskbar", "Moku can put its own taskbar in place of Windows' one, in the island's look. Windows' taskbar comes back as it was when you switch back.", taskbarBody);
		MarkBars();

		// 5. What changes how Moku looks and behaves day to day, in three groups as in macOS's settings.
		// Background behaviour (saving resources in games) needs no choice; niche tabs stay in Settings.
		Grid RowOf(string title, string description, bool on, Func<bool, Settings, Settings> change)
		{
			return Row(title, description, on, delegate(bool value)
			{
				Update((Settings s) => change(value, s));
				return value;
			});
		}
		List<UIElement> onIsland = new List<UIElement>
		{
			WelcomeTiled(LucideIcon.Volume, Color.FromRgb(0x0A, 0x84, 0xFF), RowOf("Volume in the island", "Replaces the Windows volume popup.", state.ReplaceVolumeFlyout, (bool v, Settings s) => s with
			{
				ReplaceVolumeFlyout = v
			})),
			WelcomeTiled(LucideIcon.Video, Color.FromRgb(0x30, 0xD1, 0x58), RowOf("Camera and microphone in use", "A small dot beside the island while an app uses them.", state.ShowPrivacyIndicator, (bool v, Settings s) => s with
			{
				ShowPrivacyIndicator = v
			}))
		};
		// Notifications only where Windows lets Moku read them; a row that can't be used doesn't belong here.
		if (context.IsPackaged && context.NotificationsAllowed)
		{
			onIsland.Add(WelcomeTiled(LucideIcon.Bell, Color.FromRgb(0xFF, 0x45, 0x3A), RowOf("Notifications in the island", "Windows notifications, shown in the island.", state.MirrorNotifications, (bool v, Settings s) => s with
			{
				MirrorNotifications = v
			})));
		}
		Border helpers = Group(WelcomeTiled(LucideIcon.Clipboard, Color.FromRgb(0xFF, 0x9F, 0x0A), RowOf("Clipboard history", "Paste what you copied earlier. Stays on this PC.", state.ClipboardEnabled, (bool v, Settings s) => s with
		{
			ClipboardEnabled = v
		})), WelcomeTiled(LucideIcon.Mic, Color.FromRgb(0xBF, 0x5A, 0xF2), RowOf("Voice assistant", "Say “Moku”: music, timers, brightness.", state.Assistant?.Enabled ?? false, (bool v, Settings s) => s with
		{
			Assistant = (s.Assistant ?? new Moku.Services.Assistant.AssistantSettings()) with
			{
				Enabled = v
			}
		})));
		Border games = Group(WelcomeTiled(LucideIcon.Gamepad, Color.FromRgb(0x64, 0xD2, 0xFF), RowOf("Game strip", "FPS and load in a slim strip during games.", state.GamerOverlay, (bool v, Settings s) => s with
		{
			GamerOverlay = v
		})));
		StackPanel extras = new StackPanel();
		TextBlock islandTitle = Section("On the island");
		islandTitle.Margin = new Thickness(Look.TextInset, 0.0, Look.TextInset, Look.HeaderToCard);
		extras.Children.Add(islandTitle);
		extras.Children.Add(Group(onIsland.ToArray()));
		extras.Children.Add(Section("Helpers"));
		extras.Children.Add(helpers);
		extras.Children.Add(Section("Games"));
		extras.Children.Add(games);
		FrameworkElement features = WelcomePage(null, "Turn on what you need", "Everything else is in Settings, whenever you want it.", extras);

		// 6. Done: start with Windows, and where Settings live.
		ToggleSwitch startupSwitch = new ToggleSwitch(isOn: true)
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		ContentControl donePicture = new ContentControl();
		FrameworkElement done = WelcomePage(donePicture, "You're all set", "Settings are one click away: the Moku icon in the notification area, next to the clock.", Group(RowShell("Start Moku when you sign in", "You can change this any time in Settings, General.", startupSwitch)));

		FrameworkElement[] pages = new FrameworkElement[6] { hello, point, look, taskbar, features, done };
		int index = 0;
		ContentControl holder = new ContentControl();
		ScrollViewer scroll = new ScrollViewer
		{
			VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			Content = holder
		};
		StackPanel dots = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		Button back = WideButton("Back", primary: false);
		Button next = WideButton("Continue", primary: true);
		next.MinWidth = 120.0;
		back.MinWidth = 96.0;
		back.HorizontalAlignment = HorizontalAlignment.Left;
		next.HorizontalAlignment = HorizontalAlignment.Right;
		next.IsDefault = true;
		back.Click += delegate
		{
			Show(Math.Max(0, index - 1), forward: false);
		};
		next.Click += delegate
		{
			if (index == pages.Length - 1)
			{
				Finish();
			}
			else
			{
				Show(index + 1, forward: true);
			}
		};
		Grid footer = new Grid
		{
			Margin = new Thickness(32.0, 12.0, 32.0, 24.0)
		};
		footer.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		footer.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		footer.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		footer.Children.Add(back);
		Grid.SetColumn(dots, 1);
		footer.Children.Add(dots);
		Grid.SetColumn(next, 2);
		footer.Children.Add(next);

		Grid root = new Grid();
		root.RowDefinitions.Add(new RowDefinition
		{
			Height = new GridLength(44.0)
		});
		root.RowDefinitions.Add(new RowDefinition
		{
			Height = new GridLength(1.0, GridUnitType.Star)
		});
		root.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		root.Children.Add(WelcomeTopBar());
		FrameworkElement body = FadeEdges(scroll, 18.0, Look.ContentBackground);
		Grid.SetRow(body, 1);
		root.Children.Add(body);
		Grid.SetRow(footer, 2);
		root.Children.Add(footer);
		Show(Math.Clamp(startPage, 0, pages.Length - 1), forward: true, animate: false);

		Window window = new Window
		{
			Title = Loc.T("Welcome to Moku"),
			FlowDirection = (Loc.Current.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight),
			Width = WelcomeWidth,
			Height = WelcomeHeight,
			WindowStartupLocation = WindowStartupLocation.CenterScreen,
			ShowInTaskbar = true,
			FontFamily = Look.Font,
			Icon = AppIcon()
		};
		Frame(window, root, 16.0, resizable: false, clearGlass: false, islandGlass: false);
		window.SourceInitialized += delegate
		{
			ApplyIcon(window);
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
			foreach (Action stop in stops)
			{
				stop();
			}
			if (!_welcomeRebuilding)
			{
				_welcome = null;
				onFinished();
			}
		};
		self = window;
		return window;

		void Show(int page, bool forward, bool animate = true)
		{
			index = page;
			FrameworkElement shown = pages[page];
			holder.Content = shown;
			scroll.ScrollToTop();
			// Moku's Reduce Motion (which follows Windows unless set) drops the slide; the page just appears.
			if (animate && SystemParameters.ClientAreaAnimation && !SmoothScroll.ReduceMotion)
			{
				TranslateTransform slide = new TranslateTransform(forward ? 28.0 : -28.0, 0.0);
				shown.RenderTransform = slide;
				CubicEase ease = new CubicEase
				{
					EasingMode = EasingMode.EaseOut
				};
				slide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(260.0))
				{
					EasingFunction = ease
				});
				shown.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(200.0)));
			}
			// The current page's dot is a short pill, so where you are shows by shape as well as by
			// brightness (WCAG 1.4.1); Continue says it in words for a screen reader.
			dots.Children.Clear();
			for (int i = 0; i < pages.Length; i++)
			{
				dots.Children.Add(new Border
				{
					Width = (i == page) ? 18.0 : 7.0,
					Height = 7.0,
					CornerRadius = new CornerRadius(3.5),
					Margin = new Thickness(4.0, 0.0, 4.0, 0.0),
					Background = (i == page) ? Look.TextPrimary : Look.TextTertiary
				});
			}
			System.Windows.Automation.AutomationProperties.SetHelpText(next, Loc.T("Page {0} of {1}", page + 1, pages.Length));
			if (page == pages.Length - 1)
			{
				Theme theme = Theme.Resolve(state.Surface, state.Accent);
				donePicture.Content = WelcomeSetupPicture(barNow, Color.FromRgb(theme.Accent.Red, theme.Accent.Green, theme.Accent.Blue));
			}
			back.Visibility = ((page == 0) ? Visibility.Hidden : Visibility.Visible);
			next.Content = Loc.T((page == pages.Length - 1) ? "Get started" : "Continue");
		}

		void Finish()
		{
			bool on = startupSwitch.IsOn;
			Window owner = self;
			Hand((Task<bool>)(_startupChange = _startupChange.ContinueWith((Task _) => context.SetStartup(on), TaskScheduler.Default)), owner.Dispatcher, delegate(bool effective)
			{
				Log.Write($"Welcome: start with Windows = {effective}.");
			}, "Welcome: start with Windows", null);
			owner.Close();
		}

		void MarkBars()
		{
			if (trayChoice != null)
			{
				trayChoice.Visibility = ((barNow == "windows") ? Visibility.Collapsed : Visibility.Visible);
			}
			foreach (var (key, card, choice, badge) in barCards)
			{
				bool on = key == barNow;
				card.BorderBrush = on ? Look.Accent : Look.CardBorder;
				card.BorderThickness = new Thickness(on ? 2.0 : 1.0);
				// The ring is 1 px thicker when chosen; the padding gives that pixel back, so nothing moves.
				Thickness pad = WelcomeCardPadding;
				card.Padding = on ? new Thickness(pad.Left - 1.0, pad.Top - 1.0, pad.Right - 1.0, pad.Bottom - 1.0) : pad;
				// Not by colour alone (WCAG 1.4.1): the chosen card also wears a tick.
				badge.Visibility = on ? Visibility.Visible : Visibility.Hidden;
				if (badge is Border { Child: Rectangle tick } disc)
				{
					disc.Background = Look.Accent;
					tick.Fill = Look.OnAccent;
				}
				choice.IsChecked = on;
			}
		}

		void Update(Func<Settings, Settings> change)
		{
			Settings before = _shared ?? state;
			state = change(before);
			_shared = state;
			state.Save();
			onChange(state);
			preview?.Apply(state, before);
			if (state.Accent != before.Accent || state.Surface != before.Surface)
			{
				RecolourControls(state.Surface, state.Accent);
			}
		}
	}

	// A page: an optional picture, the title, one line under it, then the content; all in a centred column.
	private static FrameworkElement WelcomePage(FrameworkElement? picture, string title, string subtitle, UIElement content)
	{
		// The title and its line sit at the same place on every page, so nothing jumps as you go on;
		// the picture, if any, comes under them, then the choice. A tall page simply scrolls.
		StackPanel page = new StackPanel
		{
			Width = WelcomeColumn,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(0.0, 20.0, 0.0, 16.0)
		};
		TextBlock heading = new TextBlock
		{
			Text = Loc.T(title),
			FontFamily = Look.DisplayFont,
			FontSize = 26.0,
			FontWeight = FontWeights.SemiBold,
			Foreground = Look.TextPrimary,
			TextAlignment = TextAlignment.Center,
			TextWrapping = TextWrapping.Wrap,
			HorizontalAlignment = HorizontalAlignment.Center
		};
		page.Children.Add(heading);
		TextBlock line = new TextBlock
		{
			Text = Loc.T(subtitle),
			FontFamily = Look.Font,
			FontSize = 14.0,
			Foreground = Look.TextSecondary,
			TextAlignment = TextAlignment.Center,
			TextWrapping = TextWrapping.Wrap,
			LineHeight = 20.0,
			MaxWidth = 460.0,
			Margin = new Thickness(0.0, 8.0, 0.0, 22.0),
			HorizontalAlignment = HorizontalAlignment.Center
		};
		page.Children.Add(line);
		if (picture != null)
		{
			picture.HorizontalAlignment = HorizontalAlignment.Center;
			picture.Margin = new Thickness(0.0, 0.0, 0.0, 22.0);
			page.Children.Add(picture);
		}
		page.Children.Add(content);
		return page;
	}

	// The window's own top strip: drag anywhere, close at the right (the frame draws no caption buttons).
	private static UIElement WelcomeTopBar()
	{
		Grid grid = new Grid
		{
			Background = Brushes.Transparent
		};
		grid.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs _)
		{
			Window.GetWindow((DependencyObject)s)?.DragMove();
		};
		Button close = new Button
		{
			Content = Icon(LucideIcon.X, 14.0),
			Width = 30.0,
			Height = 30.0,
			Margin = new Thickness(0.0, 8.0, 10.0, 0.0),
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Top,
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0.0),
			Foreground = Look.TextSecondary,
			Cursor = Cursors.Hand,
			Template = FlatButtonTemplate(),
			ToolTip = Loc.T("Close")
		};
		System.Windows.Automation.AutomationProperties.SetName(close, Loc.T("Close"));
		close.Click += delegate(object s, RoutedEventArgs _)
		{
			Window.GetWindow((DependencyObject)s)?.Close();
		};
		grid.Children.Add(close);
		return grid;
	}

	private static FrameworkElement WelcomeLogo()
	{
		System.Windows.Media.Imaging.BitmapImage logo = LogoImage();
		if (logo == null)
		{
			return new Border
			{
				Height = 0.0
			};
		}
		return new System.Windows.Controls.Image
		{
			Source = logo,
			Width = 96.0,
			Height = 96.0,
			Effect = new DropShadowEffect
			{
				BlurRadius = 28.0,
				ShadowDepth = 6.0,
				Direction = 270.0,
				Opacity = 0.45,
				Color = Colors.Black
			}
		};
	}

	private static FrameworkElement WhiteGlyph(LucideIcon icon, double size)
	{
		return new Rectangle
		{
			Width = size,
			Height = size,
			Fill = Brushes.White,
			OpacityMask = new ImageBrush(IconMask(icon, size)),
			SnapsToDevicePixels = true,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
	}

	// The onboarding pictures are drawn, not generated: flat shapes in Moku's own language (the
	// capsule of the island, the bar, and one accent pixel), on a plain screen with no gradients.
	private static readonly Brush ArtScreen = FreezeArt(0x3A, 0x3A, 0x3C);

	private static readonly Brush ArtBar = FreezeArt(0x16, 0x16, 0x18);

	private static readonly Brush ArtIcon = FreezeArt(0xFF, 0xFF, 0xFF, 0x8C);

	private static readonly Brush ArtFaint = FreezeArt(0xFF, 0xFF, 0xFF, 0x40);

	private static Brush FreezeArt(byte r, byte g, byte b, byte a = byte.MaxValue)
	{
		SolidColorBrush solidColorBrush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
		solidColorBrush.Freeze();
		return solidColorBrush;
	}

	private static Border ArtScreenFrame(double width, double height, double radius)
	{
		return new Border
		{
			Width = width,
			Height = height,
			CornerRadius = new CornerRadius(radius),
			Background = ArtScreen,
			BorderBrush = Look.CardBorder,
			BorderThickness = new Thickness(1.0)
		};
	}

	// A small screen whose island opens and closes as a pointer comes up to it and leaves, on a loop.
	private static FrameworkElement WelcomeIslandLoop(List<Action> stops)
	{
		Grid screen = new Grid
		{
			Width = 260.0,
			Height = 132.0,
			ClipToBounds = true
		};
		screen.Children.Add(ArtScreenFrame(260.0, 132.0, 12.0));
		Border island = new Border
		{
			Width = 70.0,
			Height = 20.0,
			CornerRadius = new CornerRadius(10.0),
			Background = Brushes.Black,
			VerticalAlignment = VerticalAlignment.Top,
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(0.0, 7.0, 0.0, 0.0)
		};
		screen.Children.Add(island);
		Path pointer = new Path
		{
			Data = Geometry.Parse("M0,0 L0,15 L4,11 L7,18 L9.5,17 L6.5,10 L12,10 Z"),
			Fill = Brushes.White,
			Stroke = Brushes.Black,
			StrokeThickness = 1.0,
			HorizontalAlignment = HorizontalAlignment.Left,
			VerticalAlignment = VerticalAlignment.Top
		};
		TranslateTransform move = new TranslateTransform(150.0, 100.0);
		pointer.RenderTransform = move;
		screen.Children.Add(pointer);
		if (!SystemParameters.ClientAreaAnimation || SmoothScroll.ReduceMotion)
		{
			island.Width = 150.0;
			island.Height = 46.0;
			island.CornerRadius = new CornerRadius(22.0);
			move.X = 128.0;
			move.Y = 24.0;
			return screen;
		}
		// One 4 s cycle: the pointer travels up (0.9 s), the island opens (0.45 s, a little overshoot),
		// stays, the pointer leaves (0.8 s) and the island closes. It plays once each time the page shows,
		// under the 5 s after which moving content must be pausable (WCAG 2.2.2); a click or Enter on the
		// picture plays it again.
		TimeSpan cycle = TimeSpan.FromSeconds(4.0);
		Storyboard story = new Storyboard
		{
			Duration = cycle
		};
		IEasingFunction smooth = new CubicEase
		{
			EasingMode = EasingMode.EaseInOut
		};
		IEasingFunction spring = new BackEase
		{
			EasingMode = EasingMode.EaseOut,
			Amplitude = 0.35
		};
		void Key(DependencyObject target, DependencyProperty property, params (double At, double Value, IEasingFunction? Ease)[] keys)
		{
			DoubleAnimationUsingKeyFrames frames = new DoubleAnimationUsingKeyFrames
			{
				Duration = cycle
			};
			foreach (var (at, value, ease) in keys)
			{
				frames.KeyFrames.Add(new EasingDoubleKeyFrame(value, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(at)), ease));
			}
			Storyboard.SetTarget(frames, target);
			Storyboard.SetTargetProperty(frames, new PropertyPath(property));
			story.Children.Add(frames);
		}
		Key(move, TranslateTransform.XProperty, (0.0, 150.0, null), (0.3, 150.0, null), (1.2, 128.0, smooth), (2.7, 128.0, null), (3.5, 190.0, smooth), (4.0, 150.0, null));
		Key(move, TranslateTransform.YProperty, (0.0, 100.0, null), (0.3, 100.0, null), (1.2, 18.0, smooth), (2.7, 18.0, null), (3.5, 104.0, smooth), (4.0, 100.0, null));
		Key(island, FrameworkElement.WidthProperty, (0.0, 70.0, null), (1.25, 70.0, null), (1.7, 150.0, spring), (2.9, 150.0, null), (3.3, 70.0, smooth));
		Key(island, FrameworkElement.HeightProperty, (0.0, 20.0, null), (1.25, 20.0, null), (1.7, 46.0, spring), (2.9, 46.0, null), (3.3, 20.0, smooth));
		screen.Loaded += delegate
		{
			story.Begin(screen, isControllable: true);
		};
		stops.Add(delegate
		{
			story.Stop(screen);
		});
		Button replay = new Button
		{
			Content = screen,
			Template = BareButtonTemplate(),
			Background = Brushes.Transparent,
			HorizontalContentAlignment = HorizontalAlignment.Center,
			VerticalContentAlignment = VerticalAlignment.Center,
			Cursor = Cursors.Hand,
			FocusVisualStyle = FocusRingStyle(12.0),
			ToolTip = Loc.T("Play again")
		};
		System.Windows.Automation.AutomationProperties.SetName(replay, Loc.T("Play again"));
		replay.Click += delegate
		{
			story.Begin(screen, isControllable: true);
		};
		return replay;
	}

	// The silhouette of a taskbar style along the bottom of a screen `width` wide, `unit` dip per step:
	// Windows' flat bar, Moku's grouped bar (straight sides), the Dock at the edge, the minimal clock
	// pill and the floating Dock with running dots.
	private static UIElement BarSilhouette(string key, double width, double unit)
	{
		StackPanel Icons(int count, double size, double gap, int dotsUnder = 0)
		{
			StackPanel row = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			};
			for (int i = 0; i < count; i++)
			{
				Grid cell = new Grid
				{
					Margin = new Thickness(gap / 2.0, 0.0, gap / 2.0, 0.0)
				};
				cell.Children.Add(new Border
				{
					Width = size,
					Height = size,
					CornerRadius = new CornerRadius(size * 0.3),
					Background = ArtIcon
				});
				if (i < dotsUnder)
				{
					cell.Children.Add(new Border
					{
						Width = unit * 0.6,
						Height = unit * 0.6,
						CornerRadius = new CornerRadius(unit * 0.3),
						Background = ArtFaint,
						VerticalAlignment = VerticalAlignment.Bottom,
						Margin = new Thickness(0.0, 0.0, 0.0, 0.0 - unit * 1.1)
					});
				}
				row.Children.Add(cell);
			}
			return row;
		}
		Border Bar(double barWidth, double height, double radius, double bottom, UIElement child, bool squareBottom = false)
		{
			return new Border
			{
				Width = barWidth,
				Height = height,
				CornerRadius = (squareBottom ? new CornerRadius(radius, radius, 0.0, 0.0) : new CornerRadius(radius)),
				Background = ArtBar,
				VerticalAlignment = VerticalAlignment.Bottom,
				HorizontalAlignment = HorizontalAlignment.Center,
				Margin = new Thickness(0.0, 0.0, 0.0, bottom),
				Child = child
			};
		}
		switch (key)
		{
		case "windows":
		{
			Grid inner = new Grid();
			inner.Children.Add(Icons(5, unit * 2.2, unit * 1.2));
			inner.Children.Add(new Border
			{
				Width = unit * 5.0,
				Height = unit * 1.0,
				CornerRadius = new CornerRadius(unit * 0.5),
				Background = ArtFaint,
				HorizontalAlignment = HorizontalAlignment.Right,
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness(0.0, 0.0, unit * 2.0, 0.0)
			});
			return Bar(width, unit * 4.0, 0.0, 0.0, inner);
		}
		case "grouped":
		{
			Grid inner = new Grid();
			inner.Children.Add(Icons(4, unit * 2.2, unit * 1.2));
			inner.Children.Add(new Border
			{
				Width = unit * 2.2,
				Height = unit * 2.2,
				CornerRadius = new CornerRadius(unit * 1.1),
				Background = ArtFaint,
				HorizontalAlignment = HorizontalAlignment.Left,
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness(unit * 2.0, 0.0, 0.0, 0.0)
			});
			inner.Children.Add(new Border
			{
				Width = unit * 7.0,
				Height = unit * 2.2,
				CornerRadius = new CornerRadius(unit * 1.1),
				Background = ArtFaint,
				HorizontalAlignment = HorizontalAlignment.Right,
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness(0.0, 0.0, unit * 2.0, 0.0)
			});
			return Bar(width - unit * 4.0, unit * 4.4, unit * 2.2, 0.0, inner, squareBottom: true);
		}
		case "dock":
		{
			StackPanel inner = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			};
			inner.Children.Add(Icons(4, unit * 3.0, unit * 1.2));
			inner.Children.Add(new Border
			{
				Width = Math.Max(1.0, unit * 0.35),
				Height = unit * 3.0,
				Background = ArtFaint,
				Margin = new Thickness(unit, 0.0, unit, 0.0)
			});
			inner.Children.Add(Icons(1, unit * 3.0, unit * 1.2));
			return Bar(unit * 25.0, unit * 5.0, unit * 2.0, 0.0, inner, squareBottom: true);
		}
		case "minimal":
			return Bar(unit * 9.0, unit * 3.2, unit * 1.6, 0.0, new Border
			{
				Width = unit * 5.0,
				Height = unit * 1.0,
				CornerRadius = new CornerRadius(unit * 0.5),
				Background = ArtIcon,
				VerticalAlignment = VerticalAlignment.Center
			}, squareBottom: true);
		default:
			return Bar(unit * 28.0, unit * 5.6, unit * 1.8, unit * 2.0, Icons(6, unit * 3.4, unit * 1.0, 2));
		}
	}

	private static readonly Thickness WelcomeCardPadding = new Thickness(10.0);

	// One taskbar choice: the bar's silhouette on a small screen, its name, and a short caption, in a
	// card that is a radio button (its focus ring follows the card's corners), with a tick for the chosen one.
	private static (Border Card, RadioButton Choice, FrameworkElement Badge) WelcomeBarCard(string key, string title, string caption)
	{
		Grid picture = new Grid
		{
			Width = 80.0,
			Height = 46.0,
			ClipToBounds = true
		};
		picture.Children.Add(ArtScreenFrame(80.0, 46.0, 6.0));
		picture.Children.Add(BarSilhouette(key, 80.0, 2.6));
		StackPanel content = new StackPanel();
		content.Children.Add(picture);
		content.Children.Add(new TextBlock
		{
			Text = Loc.T(title),
			FontFamily = Look.Font,
			FontSize = 12.5,
			FontWeight = FontWeights.SemiBold,
			Foreground = Look.TextPrimary,
			Margin = new Thickness(0.0, 8.0, 0.0, 0.0),
			TextAlignment = TextAlignment.Center,
			TextWrapping = TextWrapping.Wrap
		});
		content.Children.Add(new TextBlock
		{
			Text = Loc.T(caption),
			FontFamily = Look.Font,
			FontSize = 11.0,
			Foreground = Look.TextSecondary,
			TextWrapping = TextWrapping.Wrap,
			TextAlignment = TextAlignment.Center,
			Margin = new Thickness(0.0, 2.0, 0.0, 0.0)
		});
		Border badge = new Border
		{
			Width = 18.0,
			Height = 18.0,
			CornerRadius = new CornerRadius(9.0),
			Background = Look.Accent,
			BorderBrush = Look.CardFill,
			BorderThickness = new Thickness(1.5),
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(0.0, -6.0, -6.0, 0.0),
			Visibility = Visibility.Hidden,
			IsHitTestVisible = false,
			Child = new Rectangle
			{
				Width = 11.0,
				Height = 11.0,
				Fill = Look.OnAccent,
				OpacityMask = new ImageBrush(IconMask(LucideIcon.Check, 11.0)),
				SnapsToDevicePixels = true,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			}
		};
		Grid layered = new Grid();
		layered.Children.Add(content);
		layered.Children.Add(badge);
		Border card = new Border
		{
			Width = 110.0,
			Background = Look.CardFill,
			BorderBrush = Look.CardBorder,
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(Look.CardRadius),
			Padding = WelcomeCardPadding,
			Child = layered
		};
		RadioButton choice = new RadioButton
		{
			Content = card,
			Template = BareButtonTemplate(),
			Background = Brushes.Transparent,
			HorizontalContentAlignment = HorizontalAlignment.Stretch,
			VerticalContentAlignment = VerticalAlignment.Stretch,
			Margin = new Thickness(3.0, 0.0, 3.0, 0.0),
			Cursor = Cursors.Hand,
			Focusable = true,
			FocusVisualStyle = FocusRingStyle(Look.CardRadius),
			GroupName = "welcome-taskbar"
		};
		KeyboardNavigation.SetAcceptsReturn(choice, true);
		System.Windows.Automation.AutomationProperties.SetName(choice, Loc.T(title));
		System.Windows.Automation.AutomationProperties.SetHelpText(choice, Loc.T(caption));
		return (card, choice, badge);
	}

	// The last page: a small desktop as it is now set up, with the island, its accent pixel (the
	// Moku mark) and the chosen taskbar, instead of a generic tick.
	private static FrameworkElement WelcomeSetupPicture(string bar, Color accent)
	{
		Grid screen = new Grid
		{
			Width = 240.0,
			Height = 136.0,
			ClipToBounds = true
		};
		screen.Children.Add(ArtScreenFrame(240.0, 136.0, 12.0));
		StackPanel top = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(0.0, 8.0, 0.0, 0.0)
		};
		top.Children.Add(new Border
		{
			Width = 66.0,
			Height = 18.0,
			CornerRadius = new CornerRadius(9.0),
			Background = Brushes.Black
		});
		top.Children.Add(new Border
		{
			Width = 9.0,
			Height = 9.0,
			CornerRadius = new CornerRadius(2.0),
			Background = new SolidColorBrush(accent),
			Margin = new Thickness(5.0, 0.0, 0.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		});
		screen.Children.Add(top);
		screen.Children.Add(BarSilhouette(bar, 240.0, 4.4));
		return screen;
	}

	// A settings row with a coloured tile on its left, as in the Settings sidebar.
	private static UIElement WelcomeTiled(LucideIcon icon, Color tint, UIElement row)
	{
		DockPanel line = new DockPanel();
		Border tile = new Border
		{
			Width = 26.0,
			Height = 26.0,
			CornerRadius = new CornerRadius(6.0),
			Background = new SolidColorBrush(tint),
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(0.0, 0.0, 12.0, 0.0),
			Child = WhiteGlyph(icon, 15.0)
		};
		DockPanel.SetDock(tile, Dock.Left);
		line.Children.Add(tile);
		line.Children.Add(row);
		return line;
	}
}
