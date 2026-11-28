using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using MokuSetup.Core;

namespace MokuSetup;

/// <summary>
/// The installer window, laid out like the macOS Installer: the steps in a sidebar on the left, the current
/// step's page on the right, Back and Continue at the bottom. The same window runs the uninstaller.
/// Pages are built in code from the state below and rebuilt on every step or language change.
/// </summary>
internal partial class MainWindow : Window, ISetupUi
{
	private enum Page
	{
		Intro,
		Components,
		Location,
		Install,
		Done,
		UninstallConfirm,
		UninstallDone
	}

	private readonly Options _options;

	private readonly bool _uninstall;

	private Page _page;

	public int ExitCode { get; private set; } = 3;

	// Install state
	private readonly Payload? _payload;

	private readonly string? _payloadError;

	private readonly ComponentSet? _components;

	private readonly InstallPlan _plan = new InstallPlan();

	private readonly Registration.Existing? _existing;

	private InstallResult? _result;

	private bool _launchAfter = true;

	private bool _voicesExpanded;

	private string? _locationError;

	// Uninstall state
	private readonly UninstallPlan _uninstallPlan = new UninstallPlan();

	private string? _uninstallError;

	private bool _uninstallRunning;

	// Progress, fed from worker threads and drawn ten times a second
	private IReadOnlyList<InstallStep> _steps = Array.Empty<InstallStep>();

	private readonly Dictionary<string, (StepState State, string? Note)> _stepStates = new Dictionary<string, (StepState, string?)>();

	private volatile string _statusText = "";

	private volatile string _detailText = "";

	private double _progress;

	private readonly DispatcherTimer _ticker;

	private TextBlock? _statusBlock;

	private TextBlock? _detailBlock;

	private ProgressLine? _bar;

	private StackPanel? _checklist;

	private Border? _retryCard;

	private TaskCompletionSource<bool>? _retry;

	private string _retryWhat = "";

	private string _retryError = "";

	private bool _copying;

	private bool _downloading;

	private bool _closeWhenDone;

	private bool _closeAllowed;

	private readonly CancellationTokenSource _downloadCancel = new CancellationTokenSource();

	internal MainWindow(Options options)
	{
		InitializeComponent();
		_options = options;
		_uninstall = options.Uninstall;
		LogoHost.Content = Ui.Logo(40);
		_ticker = new DispatcherTimer(TimeSpan.FromMilliseconds(100), DispatcherPriority.Background, (_, _) => DrawProgress(), Dispatcher);
		if (_uninstall)
		{
			_page = Page.UninstallConfirm;
			_uninstallPlan.InstallDir = options.Dir ?? QuietRunner.SelfInstallDir() ?? Registration.FindExisting()?.InstallDir ?? "";
		}
		else
		{
			_page = Page.Intro;
			try
			{
				_payload = Payload.Find(options.Payload);
				if (_payload == null)
				{
					_payloadError = Loc.T("Установочный пакет не найден. Скачайте установщик ещё раз целиком.", "The package is missing. Download the installer again in full.");
				}
			}
			catch (Exception ex)
			{
				_payloadError = Loc.T("Установочный пакет не читается: ", "The package cannot be read: ") + ex.Message;
				SetupLog.Write("Payload error: " + ex);
			}
			_components = new ComponentSet(_payload?.Items ?? Array.Empty<DownloadItem>(), !WebView2.IsInstalled);
			_existing = Registration.FindExisting();
			_plan.InstallDir = options.Dir ?? _existing?.InstallDir ?? Paths.DefaultInstallDir;
			if (_existing != null)
			{
				_plan.Autostart = Registration.StartupPointsInto(_existing.InstallDir);
				_plan.DesktopShortcut = File.Exists(Shortcuts.DesktopPath);
			}
		}
		Loaded += OnLoaded;
		Render();
	}

	// ----- Window chrome: no title bar; native caption buttons in a corner painted the content grey -----

	protected override void OnSourceInitialized(EventArgs e)
	{
		base.OnSourceInitialized(e);
		nint hwnd = new WindowInteropHelper(this).Handle;
		int on = 1;
		Native.DwmSetWindowAttribute(hwnd, Native.DWMWA_USE_IMMERSIVE_DARK_MODE, ref on, sizeof(int));
		// Flat neutral surfaces, no Mica: Moku is graphite, and Mica takes on the wallpaper's colour.
		bool native = Environment.OSVersion.Version.Build >= 22000 && Environment.GetEnvironmentVariable("MOKUSETUP_DRAWN_CAPTION") != "1";
		if (native)
		{
			// The content is opaque except the caption-button corner, which DWM fills with the caption colour:
			// the content grey (left alone it would be the Windows accent with "Show accent colour on title
			// bars" on). The window edge is a neutral hairline, active or not.
			Color grey = ((SolidColorBrush)FindResource("ContentBrush")).Color;
			int caption = grey.R | (grey.G << 8) | (grey.B << 16);
			native = Native.DwmSetWindowAttribute(hwnd, Native.DWMWA_CAPTION_COLOR, ref caption, sizeof(int)) == 0;
			int edge = 0x003A3A3A;
			Native.DwmSetWindowAttribute(hwnd, Native.DWMWA_BORDER_COLOR, ref edge, sizeof(int));
		}
		if (native)
		{
			HwndSource.FromHwnd(hwnd)!.CompositionTarget!.BackgroundColor = Colors.Transparent;
			Background = Brushes.Transparent;
		}
		else
		{
			// Windows 10 has no caption colour: no see-through corner, drawn caption buttons instead.
			WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 40, GlassFrameThickness = new Thickness(0), ResizeBorderThickness = new Thickness(0), UseAeroCaptionButtons = false, CornerRadius = new CornerRadius(0) });
			CaptionBand.Margin = new Thickness(0);
			DrawnCaptionButtons.Visibility = Visibility.Visible;
		}
	}

	private void OnMinimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

	private void OnCloseButton(object sender, RoutedEventArgs e) => Close();

	private async void OnLoaded(object sender, RoutedEventArgs e)
	{
		if (_options.RenderPages != null)
		{
			await RenderPagesToFiles(_options.RenderPages);
			_closeAllowed = true;
			Close();
		}
	}

	protected override void OnClosing(CancelEventArgs e)
	{
		base.OnClosing(e);
		if (_closeAllowed)
		{
			return;
		}
		if (_copying || _uninstallRunning)
		{
			e.Cancel = true;
			return;
		}
		if (_downloading)
		{
			e.Cancel = true;
			_ = AskStopDownloads(closeAfter: true);
		}
	}

	protected override void OnClosed(EventArgs e)
	{
		_ticker.Stop();
		_payload?.Dispose();
		base.OnClosed(e);
	}

	private void OnLanguage(object sender, RoutedEventArgs e)
	{
		Loc.Set(!Loc.Russian);
		Render();
	}

	// ----- Rendering -----

	private IReadOnlyList<(Page Page, string Name)> SidebarSteps() => _uninstall
		? new[] { (Page.UninstallConfirm, Loc.T("Удаление", "Uninstall")), (Page.UninstallDone, Loc.T("Готово", "Done")) }
		: new[]
		{
			(Page.Intro, Loc.T("Введение", "Introduction")),
			(Page.Components, Loc.T("Компоненты", "Components")),
			(Page.Location, Loc.T("Место", "Location")),
			(Page.Install, Loc.T("Установка", "Installation")),
			(Page.Done, Loc.T("Готово", "Done"))
		};

	private void Render()
	{
		Title = _uninstall ? Loc.T("Удаление Моку", "Uninstall Moku") : Loc.T("Установка Моку", "Install Moku");
		WindowTitle.Text = Title;
		SidebarName.Text = Loc.T("Моку", "Moku");
		SidebarSubtitle.Text = _uninstall ? Loc.T("Удаление", "Uninstaller") : Loc.T("Установщик", "Installer");
		LanguageButton.Content = Loc.Russian ? "English" : "Русский";
		LanguageButton.IsEnabled = !_copying && !_uninstallRunning;
		RenderSidebar();
		ButtonBar.Children.Clear();
		FooterText.Text = "";
		_statusBlock = null;
		_detailBlock = null;
		_bar = null;
		_checklist = null;
		_retryCard = null;
		PageHost.Content = _page switch
		{
			Page.Intro => IntroPage(),
			Page.Components => ComponentsPage(),
			Page.Location => LocationPage(),
			Page.Install => InstallPage(),
			Page.Done => DonePage(),
			Page.UninstallConfirm => UninstallPage(),
			_ => UninstallDonePage()
		};
	}

	private void RenderSidebar()
	{
		StepList.Children.Clear();
		IReadOnlyList<(Page Page, string Name)> steps = SidebarSteps();
		int current = steps.ToList().FindIndex(s => s.Page == _page);
		for (int i = 0; i < steps.Count; i++)
		{
			bool isCurrent = i == current;
			bool done = i < current;
			// The current step: white text on a white-10% capsule. Done steps: a small green dot.
			Grid row = new Grid { Margin = new Thickness(-10, 0, 0, 4) };
			row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
			row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
			Border selection = new Border
			{
				Background = isCurrent ? new SolidColorBrush(Color.FromArgb(0x1A, 0xFF, 0xFF, 0xFF)) : Brushes.Transparent,
				CornerRadius = new CornerRadius(15),
				Height = 30
			};
			Grid.SetColumnSpan(selection, 2);
			row.Children.Add(selection);
			System.Windows.Shapes.Ellipse dot = new System.Windows.Shapes.Ellipse
			{
				Width = done ? 6 : 7,
				Height = done ? 6 : 7,
				Margin = new Thickness(done ? 13.5 : 13, 0, 0, 0),
				VerticalAlignment = VerticalAlignment.Center,
				HorizontalAlignment = HorizontalAlignment.Left,
				Fill = isCurrent ? Ui.Res("TextBrush") : done ? Ui.Res("GreenBrush") : Brushes.Transparent,
				Stroke = isCurrent ? Ui.Res("TextBrush") : done ? Ui.Res("GreenBrush") : new SolidColorBrush(Color.FromRgb(0x55, 0x55, 0x59)),
				StrokeThickness = 1.3
			};
			row.Children.Add(dot);
			TextBlock name = new TextBlock
			{
				Text = steps[i].Name,
				FontSize = 13,
				FontWeight = isCurrent ? FontWeights.SemiBold : FontWeights.Normal,
				Foreground = isCurrent ? Ui.Res("TextBrush") : done ? Ui.Res("SecondaryBrush") : Ui.Res("TertiaryBrush"),
				VerticalAlignment = VerticalAlignment.Center
			};
			Grid.SetColumn(name, 1);
			row.Children.Add(name);
			StepList.Children.Add(row);
		}
	}

	private void Go(Page page)
	{
		_page = page;
		Render();
	}

	private void AddButton(string text, string style, Action click, bool enabled = true, bool isDefault = false)
	{
		Button button = Ui.PushButton(text, style, click);
		button.IsEnabled = enabled;
		button.IsDefault = isDefault;
		ButtonBar.Children.Add(button);
	}

	private static ScrollViewer Scroll(UIElement content) => new ScrollViewer
	{
		Content = content,
		VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
		HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
		Focusable = false,
		Padding = new Thickness(0, 0, 6, 0)
	};

	// ----- Install pages -----

	private UIElement IntroPage()
	{
		StackPanel page = Ui.Stack(Ui.Title(Loc.T("Добро пожаловать в Моку", "Welcome to Moku")));
		page.Children.Add(Ui.Body(Loc.T(
			"Моку — островок в верхней части экрана: музыка, уведомления, виджеты и голосовой ассистент.",
			"Moku is an island at the top of the screen: music, notifications, widgets and a voice assistant.")));
		page.Children.Add(Ui.Body(Loc.T(
			"Установщик скопирует Моку на этот компьютер и загрузит то, что нужно для работы: модели распознавания речи и, если захотите, голоса ассистента.",
			"The installer copies Moku to this PC and downloads what it needs: speech recognition models and, if you like, voices for the assistant."), 18));
		StackPanel facts = new StackPanel();
		if (_payloadError != null)
		{
			TextBlock error = Ui.Body(_payloadError, 0);
			error.Foreground = Ui.Res("DangerBrush");
			facts.Children.Add(error);
		}
		else if (_payload != null)
		{
			facts.Children.Add(Ui.Strong(Loc.T("Моку ", "Moku ") + _payload.Info.Version));
			if (_existing != null)
			{
				TextBlock upgrade = Ui.Muted(Loc.T(
					$"На компьютере уже есть Моку {_existing.Version}. Установщик обновит её, настройки сохранятся.",
					$"Moku {_existing.Version} is already installed. The installer updates it and keeps your settings."));
				upgrade.Margin = new Thickness(0, 6, 0, 0);
				facts.Children.Add(upgrade);
			}
			TextBlock rights = Ui.Muted(Loc.T(
				"Для Windows 10 и 11 (64 бита). Ставится только для вас, права администратора не нужны.",
				"For Windows 10 and 11 (64-bit). Installs for you only; no administrator rights needed."));
			rights.Margin = new Thickness(0, 6, 0, 0);
			facts.Children.Add(rights);
		}
		page.Children.Add(Ui.Card(facts));
		AddButton(Loc.T("Продолжить", "Continue"), "AccentButton", () => Go(Page.Components), _payload != null, isDefault: true);
		return page;
	}

	private UIElement ComponentsPage()
	{
		ComponentSet c = _components!;
		StackPanel page = Ui.Stack(Ui.Title(Loc.T("Выберите компоненты", "Choose components")));
		StackPanel list = new StackPanel();

		list.Children.Add(Ui.ComponentRow(Ui.Check(null!, true, _ => { }, enabled: false), Loc.T("Моку", "Moku"), Loc.Size(_payload?.Info.InstalledBytes ?? 0),
			Loc.T("Само приложение. Обязательно.", "The app itself. Required.")));

		if (c.Speech != null)
		{
			list.Children.Add(Ui.Separator());
			list.Children.Add(Ui.ComponentRow(Ui.Check(null!, c.SpeechOn, on => { c.SpeechOn = on; UpdateComponentsFooter(); }), Loc.T("Распознавание речи", "Speech recognition"), SizeOrReady(c.Speech),
				Loc.T("Модели, с которыми голосовой ассистент понимает русскую речь. Работают без интернета.", "Models that let the voice assistant understand Russian speech. They work offline."),
				Loc.T("Рекомендуется", "Recommended")));
		}

		List<DownloadItem> voices = c.Voices.ToList();
		if (voices.Count > 0)
		{
			list.Children.Add(Ui.Separator());
			bool? all = voices.All(v => c.VoicesOn.Contains(v.Id)) ? true : (c.AnyVoiceOn ? null : false);
			long chosen = voices.Where(v => c.VoicesOn.Contains(v.Id)).Sum(v => v.Ready ? 0 : v.Bytes);
			long total = voices.Sum(v => v.Ready ? 0 : v.Bytes);
			CheckBox parent = Ui.Check(null!, all, on =>
			{
				if (on)
				{
					voices.ForEach(v => c.VoicesOn.Add(v.Id));
				}
				else
				{
					c.VoicesOn.Clear();
				}
				Render();
			});
			Grid row = Ui.ComponentRow(parent, Loc.T("Голоса ассистента", "Assistant voices"), chosen > 0 ? Loc.Size(chosen) : Loc.T("до ", "up to ") + Loc.Size(total),
				Loc.T("Голоса Piper и Supertonic, чтобы Моку отвечала вслух. Без них она говорит голосом Windows. Голоса Piper только для личного использования.",
					"Piper and Supertonic voices for Moku's spoken answers. Without them she uses a Windows voice. Piper voices are for personal use only."));
			list.Children.Add(row);
			Button toggle = new Button
			{
				Content = _voicesExpanded ? "▾  " + Loc.T("Скрыть голоса", "Hide voices") : "▸  " + Loc.T("Выбрать голоса", "Choose voices"),
				Style = (Style)FindResource("LinkButton"),
				Foreground = Ui.Res("BodyBrush"),
				Margin = new Thickness(28, 6, 0, 0),
				HorizontalAlignment = HorizontalAlignment.Left
			};
			toggle.Click += (_, _) =>
			{
				_voicesExpanded = !_voicesExpanded;
				Render();
			};
			list.Children.Add(toggle);
			if (_voicesExpanded)
			{
				StackPanel subs = new StackPanel { Margin = new Thickness(28, 10, 0, 0) };
				foreach (DownloadItem voice in voices)
				{
					string name = c.LabelOf(voice.Id);
					Grid sub = Ui.ComponentRow(Ui.Check(null!, c.VoicesOn.Contains(voice.Id), on =>
					{
						if (on)
						{
							c.VoicesOn.Add(voice.Id);
						}
						else
						{
							c.VoicesOn.Remove(voice.Id);
						}
						Render();
					}), name, SizeOrReady(voice), voice.Engine == "supertonic" ? Loc.T("Одна загрузка на все голоса Supertonic.", "One download for all Supertonic voices.") : "");
					sub.Margin = new Thickness(0, 0, 0, 8);
					subs.Children.Add(sub);
				}
				list.Children.Add(subs);
			}
		}

		if (c.Silero != null)
		{
			list.Children.Add(Ui.Separator());
			list.Children.Add(Ui.ComponentRow(Ui.Check(null!, c.SileroOn, on => { c.SileroOn = on; UpdateComponentsFooter(); }), Loc.T("Голоса Silero", "Silero voices"),
				c.Silero.Ready ? Loc.T("загружено", "downloaded") : Loc.T("около ", "about ") + Loc.Size(c.Silero.Bytes),
				Loc.T("Пять естественных русских голосов. Для них нужны Python и PyTorch: Моку загрузит их в свою папку голосов, система не меняется. Только для некоммерческого использования (CC BY-NC 4.0).",
					"Five natural Russian voices. They need Python and PyTorch, which Moku downloads into its own voices folder; the system is not changed. Non-commercial use only (CC BY-NC 4.0).")));
		}

		if (c.WebView2Missing)
		{
			list.Children.Add(Ui.Separator());
			list.Children.Add(Ui.ComponentRow(Ui.Check(null!, c.WebView2On, on => { c.WebView2On = on; UpdateComponentsFooter(); }), "Microsoft WebView2", Loc.T("около ", "about ") + Loc.Size(WebView2.ApproxBytes),
				Loc.T("Компонент Microsoft, на котором работают веб-плеер и веб-плитки Моку. На этом компьютере его нет; он загрузится с сайта Microsoft.",
					"The Microsoft component behind Moku's web player and web tiles. This PC does not have it; it is downloaded from Microsoft.")));
		}

		page.Children.Add(Ui.Card(list, new Thickness(18, 16, 18, 16), 0));
		DockPanel dock = new DockPanel();
		DockPanel.SetDock(page.Children[0], Dock.Top);
		UIElement title = page.Children[0];
		page.Children.RemoveAt(0);
		dock.Children.Add(title);
		dock.Children.Add(Scroll(page));
		UpdateComponentsFooter();
		AddButton(Loc.T("Назад", "Back"), "SecondaryButton", () => Go(Page.Intro));
		AddButton(Loc.T("Продолжить", "Continue"), "AccentButton", () => Go(Page.Location), isDefault: true);
		return dock;
	}

	private static string SizeOrReady(DownloadItem item) => item.Ready ? Loc.T("загружено", "downloaded") : Loc.Size(item.Bytes);

	private void UpdateComponentsFooter()
	{
		long bytes = _components!.DownloadBytes();
		FooterText.Text = bytes > 0 ? Loc.T("Загрузка из интернета: ", "To download: ") + Loc.Size(bytes) : Loc.T("Без загрузок из интернета", "Nothing to download");
	}

	private UIElement LocationPage()
	{
		StackPanel page = Ui.Stack(Ui.Title(Loc.T("Куда установить Моку", "Where to install Moku")));
		Grid pathRow = new Grid();
		pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		StackPanel pathText = Ui.Stack(Ui.Muted(Loc.T("Папка", "Folder"), 12, 3));
		TextBlock path = Ui.Strong(_plan.InstallDir);
		path.TextWrapping = TextWrapping.NoWrap;
		path.TextTrimming = TextTrimming.CharacterEllipsis;
		path.ToolTip = _plan.InstallDir;
		pathText.Children.Add(path);
		pathRow.Children.Add(pathText);
		Button change = Ui.PushButton(Loc.T("Изменить…", "Change…"), "SecondaryButton", ChooseFolder);
		change.IsEnabled = _existing == null;
		change.VerticalAlignment = VerticalAlignment.Center;
		Grid.SetColumn(change, 1);
		pathRow.Children.Add(change);
		StackPanel where = Ui.Stack(pathRow);

		long app = _payload?.Info.InstalledBytes ?? 0;
		long downloads = _components!.DownloadBytes(includeWebView2: false);
		long free = Paths.FreeSpace(_plan.InstallDir);
		string drive = Path.GetPathRoot(Paths.Normalize(_plan.InstallDir))?.TrimEnd('\\', ':') ?? "";
		string space = Loc.T("Нужно ", "Needs ") + Loc.Size(app) + (free >= 0 ? Loc.T($". Свободно на диске {drive}: ", $". Free on {drive}: ") + Loc.Size(free) : "") + ".";
		TextBlock spaceText = Ui.Muted(space);
		spaceText.Margin = new Thickness(0, 10, 0, 0);
		where.Children.Add(spaceText);
		if (downloads > 0)
		{
			where.Children.Add(Ui.Muted(Loc.T($"Модели и голоса ({Loc.Size(downloads)}) сохраняются отдельно: ", $"Models and voices ({Loc.Size(downloads)}) are stored separately: ") + Path.GetDirectoryName(Paths.ModelsDir)));
		}
		if (_existing != null)
		{
			TextBlock note = Ui.Muted(Loc.T("Моку уже установлена в эту папку, обновление ставится туда же.", "Moku is already installed here, so the update goes to the same folder."));
			note.Margin = new Thickness(0, 6, 0, 0);
			where.Children.Add(note);
		}
		string? problem = _locationError ?? (free >= 0 && free < app + 50_000_000 ? Loc.T("На этом диске не хватает места.", "There is not enough space on this drive.") : null);
		if (problem != null)
		{
			TextBlock error = Ui.Body(problem, 0);
			error.Foreground = Ui.Res("DangerBrush");
			error.Margin = new Thickness(0, 10, 0, 0);
			where.Children.Add(error);
		}
		page.Children.Add(Ui.Card(where));

		StackPanel options = new StackPanel();
		options.Children.Add(Ui.Check(Loc.T("Ярлык на рабочем столе", "Desktop shortcut"), _plan.DesktopShortcut, on => _plan.DesktopShortcut = on));
		CheckBox autostart = Ui.Check(Loc.T("Запускать при входе в Windows", "Start when I sign in to Windows"), _plan.Autostart, on => _plan.Autostart = on);
		autostart.Margin = new Thickness(0, 12, 0, 0);
		options.Children.Add(autostart);
		TextBlock menu = Ui.Muted(Loc.T("Ярлык «Моку» появится в меню «Пуск».", "A “Моку” shortcut is added to the Start menu."));
		menu.Margin = new Thickness(0, 12, 0, 0);
		options.Children.Add(menu);
		page.Children.Add(Ui.Card(options));

		AddButton(Loc.T("Назад", "Back"), "SecondaryButton", () => Go(Page.Components));
		AddButton(_existing != null ? Loc.T("Обновить", "Update") : Loc.T("Установить", "Install"), "AccentButton", StartInstall, problem == null, isDefault: true);
		return page;
	}

	private void ChooseFolder()
	{
		Microsoft.Win32.OpenFolderDialog dialog = new Microsoft.Win32.OpenFolderDialog
		{
			Title = Loc.T("Папка для Моку", "Folder for Moku"),
			InitialDirectory = Directory.Exists(_plan.InstallDir) ? _plan.InstallDir : Path.GetDirectoryName(_plan.InstallDir)
		};
		if (dialog.ShowDialog(this) != true)
		{
			return;
		}
		string chosen = Paths.Normalize(dialog.FolderName);
		// A folder of its own, unless the chosen one already is Moku's or is empty.
		bool own = Path.GetFileName(chosen).Equals("Moku", StringComparison.OrdinalIgnoreCase) || File.Exists(Path.Combine(chosen, Paths.AppExe)) || (Directory.Exists(chosen) && !Directory.EnumerateFileSystemEntries(chosen).Any());
		_plan.InstallDir = own ? chosen : Path.Combine(chosen, "Moku");
		_locationError = Paths.CheckWritable(_plan.InstallDir);
		Render();
	}

	private async void StartInstall()
	{
		_locationError = Paths.CheckWritable(_plan.InstallDir);
		if (_locationError != null)
		{
			Render();
			return;
		}
		ComponentSet c = _components!;
		_plan.InstallWebView2 = c.WebView2Missing && c.WebView2On;
		_plan.Downloads.Clear();
		_plan.Downloads.AddRange(c.DownloadIds());
		InstallEngine engine = new InstallEngine(_payload!, _plan, this, c.LabelOf);
		_steps = engine.Steps();
		_stepStates.Clear();
		_statusText = Loc.T("Подготовка…", "Preparing…");
		_detailText = "";
		_progress = 0;
		_copying = true;
		Go(Page.Install);
		_ticker.Start();
		// Files first (no cancel), then downloads (cancel allowed).
		Task<InstallResult> run = engine.Run(_downloadCancel.Token);
		_ = WatchPhase(run);
		_result = await run;
		_ticker.Stop();
		_copying = false;
		_downloading = false;
		ExitCode = !_result.AppInstalled ? 1 : (_result.Cancelled ? 3 : (_result.Skipped.Count > 0 ? 2 : 0));
		if (_closeWhenDone)
		{
			_closeAllowed = true;
			Close();
			return;
		}
		Go(Page.Done);
	}

	/// <summary>Switches the buttons from "copying" (no cancel) to "downloading" (Stop) when the files are in.</summary>
	private async Task WatchPhase(Task<InstallResult> run)
	{
		while (!run.IsCompleted)
		{
			bool filesDone = _stepStates.TryGetValue("register", out var register) && register.State == StepState.Done;
			if (filesDone && _copying)
			{
				_copying = false;
				_downloading = true;
				Render();
			}
			await Task.Delay(150);
		}
	}

	private UIElement InstallPage()
	{
		StackPanel page = Ui.Stack(Ui.Title(_existing != null ? Loc.T("Обновление Моку", "Updating Moku") : Loc.T("Установка Моку", "Installing Moku")));
		page.Children.Add(ProgressCard());
		_checklist = new StackPanel();
		DrawChecklist();
		page.Children.Add(Ui.Card(_checklist));
		_retryCard = Ui.Card(new StackPanel(), bottom: 0);
		_retryCard.Visibility = Visibility.Collapsed;
		page.Children.Add(_retryCard);
		if (_retry != null)
		{
			ShowRetry();
		}
		if (_downloading)
		{
			AddButton(Loc.T("Остановить загрузку", "Stop download"), "SecondaryButton", () => _ = AskStopDownloads(closeAfter: false));
			FooterText.Text = Loc.T("Моку уже установлена, загрузку можно остановить.", "Moku is installed; the download can be stopped.");
		}
		return Scroll(page);
	}

	private Border ProgressCard()
	{
		_statusBlock = Ui.Strong(_statusText);
		_statusBlock.TextTrimming = TextTrimming.CharacterEllipsis;
		_statusBlock.TextWrapping = TextWrapping.NoWrap;
		_bar = new ProgressLine { Margin = new Thickness(0, 12, 0, 10) };
		_bar.Set(_progress);
		_detailBlock = Ui.Muted(_detailText.Length > 0 ? _detailText : " ");
		return Ui.Card(Ui.Stack(_statusBlock, _bar, _detailBlock));
	}

	private void DrawChecklist()
	{
		if (_checklist == null)
		{
			return;
		}
		_checklist.Children.Clear();
		foreach (InstallStep step in _steps)
		{
			(StepState state, string? note) = _stepStates.TryGetValue(step.Key, out var s) ? s : (StepState.Pending, null);
			StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 9) };
			row.Children.Add(Ui.StateMark(state));
			TextBlock label = new TextBlock
			{
				Text = step.Label,
				Foreground = state == StepState.Pending || state == StepState.Skipped ? Ui.Res("SecondaryBrush") : Ui.Res("TextBrush"),
				FontWeight = state == StepState.Active ? FontWeights.Medium : FontWeights.Normal
			};
			row.Children.Add(label);
			string? text = note ?? (state == StepState.Skipped ? Loc.T("пропущено", "skipped") : state == StepState.Failed ? Loc.T("ошибка", "failed") : null);
			if (text != null)
			{
				row.Children.Add(new TextBlock { Text = "  " + text, Foreground = Ui.Res("TertiaryBrush") });
			}
			_checklist.Children.Add(row);
		}
	}

	private void DrawProgress()
	{
		if (_statusBlock != null && _statusBlock.Text != _statusText)
		{
			_statusBlock.Text = _statusText;
		}
		if (_detailBlock != null)
		{
			string detail = _detailText.Length > 0 ? _detailText : " ";
			if (_detailBlock.Text != detail)
			{
				_detailBlock.Text = detail;
			}
		}
		_bar?.Set(Volatile.Read(ref _progress));
	}

	private async Task AskStopDownloads(bool closeAfter)
	{
		int answer = await ShowSheet(Loc.T("Остановить загрузку?", "Stop the download?"),
			Loc.T("Моку уже установлена и будет работать. То, что не загрузилось, можно загрузить позже в настройках Моку, раздел «Ассистент».",
				"Moku is installed and works. Whatever did not download can be downloaded later in Moku's settings, Assistant section."),
			(Loc.T("Продолжить загрузку", "Keep downloading"), "SecondaryButton"),
			(Loc.T("Остановить", "Stop"), "AccentButton"));
		if (answer == 1 && _downloading)
		{
			_closeWhenDone = closeAfter;
			_retry?.TrySetResult(false);
			_downloadCancel.Cancel();
		}
	}

	private UIElement DonePage()
	{
		InstallResult r = _result!;
		StackPanel page = new StackPanel();
		if (!r.AppInstalled)
		{
			page.Children.Add(Ui.Title(Loc.T("Установка не удалась", "Installation failed")));
			TextBlock error = Ui.Body(r.Error ?? "", 14);
			error.Foreground = Ui.Res("DangerBrush");
			page.Children.Add(error);
			page.Children.Add(Ui.Body(Loc.T("Подробности записаны в журнал установки.", "Details are in the setup log."), 6));
			AddLogLink(page);
			AddButton(Loc.T("Закрыть", "Close"), "AccentButton", CloseNow, isDefault: true);
			return page;
		}
		page.Children.Add(Ui.Title(_existing != null ? Loc.T("Моку обновлена", "Moku is updated") : Loc.T("Моку установлена", "Moku is installed")));
		page.Children.Add(Ui.Body(Loc.T($"Моку в папке {_plan.InstallDir}. Её можно открыть из меню «Пуск»" + (_plan.DesktopShortcut ? " или с рабочего стола." : "."),
			$"Moku is in {_plan.InstallDir}. Open it from the Start menu" + (_plan.DesktopShortcut ? " or the desktop." : "."))));
		if (r.Skipped.Count > 0)
		{
			StackPanel skipped = Ui.Stack(Ui.Strong(Loc.T("Не загружено: ", "Not downloaded: ") + string.Join(", ", r.Skipped)));
			TextBlock later = Ui.Muted(Loc.T("Это можно загрузить позже в настройках Моку, раздел «Ассистент», или запустив установщик ещё раз.",
				"You can download it later in Moku's settings (Assistant), or by running the installer again."));
			later.Margin = new Thickness(0, 6, 0, 0);
			skipped.Children.Add(later);
			page.Children.Add(Ui.Card(skipped));
		}
		CheckBox launch = Ui.Check(Loc.T("Запустить Моку", "Open Moku"), _launchAfter, on => _launchAfter = on);
		launch.Margin = new Thickness(0, 8, 0, 0);
		page.Children.Add(launch);
		AddButton(Loc.T("Закрыть", "Close"), "AccentButton", CloseNow, isDefault: true);
		return page;
	}

	private void AddLogLink(Panel page)
	{
		if (SetupLog.Path.Length == 0)
		{
			return;
		}
		Button link = new Button { Content = SetupLog.Path, Style = (Style)FindResource("LinkButton"), HorizontalAlignment = HorizontalAlignment.Left };
		link.Click += (_, _) =>
		{
			try
			{
				Process.Start(new ProcessStartInfo(SetupLog.Path) { UseShellExecute = true })?.Dispose();
			}
			catch (Exception)
			{
			}
		};
		page.Children.Add(link);
	}

	private void CloseNow()
	{
		if (_page == Page.Done && _result?.AppInstalled == true && _launchAfter)
		{
			QuietRunner.Launch(_plan.InstallDir);
		}
		_closeAllowed = true;
		Close();
	}

	// ----- Uninstall pages -----

	private UIElement UninstallPage()
	{
		StackPanel page = Ui.Stack(Ui.Title(Loc.T("Удаление Моку", "Uninstall Moku")));
		string dir = _uninstallPlan.InstallDir;
		if (_uninstallRunning)
		{
			page.Children.Add(ProgressCard());
			_checklist = new StackPanel();
			DrawChecklist();
			page.Children.Add(Ui.Card(_checklist));
			return page;
		}
		if (dir.Length == 0 || !Directory.Exists(dir))
		{
			page.Children.Add(Ui.Body(Loc.T("Моку не найдена на этом компьютере.", "Moku is not installed on this PC.")));
			ExitCode = 1;
			AddButton(Loc.T("Закрыть", "Close"), "AccentButton", CloseNow, isDefault: true);
			return page;
		}
		page.Children.Add(Ui.Body(Loc.T("Моку будет удалена из папки", "Moku will be removed from"), 4));
		TextBlock path = Ui.Strong(dir);
		path.Margin = new Thickness(0, 0, 0, 10);
		page.Children.Add(path);
		page.Children.Add(Ui.Body(Loc.T("Ярлыки, запись в списке программ и автозапуск тоже удалятся.", "The shortcuts, the Apps entry and the startup entry go too."), 16));

		StackPanel data = new StackPanel();
		long dataBytes = Paths.SizeOf(Paths.DataDir);
		data.Children.Add(Ui.ComponentRow(Ui.Check(null!, _uninstallPlan.DeleteData, on => _uninstallPlan.DeleteData = on), Loc.T("Удалить настройки и данные", "Delete settings and data"), dataBytes > 0 ? Loc.Size(dataBytes) : "",
			Paths.DataDir + Loc.T(". Без этого настройки останутся для следующей установки.", ". Keep them and the next install picks them up.")));
		long downloads = Paths.SizeOf(Paths.ModelsDir) + Paths.SizeOf(Paths.VoicesDir);
		if (downloads > 0)
		{
			data.Children.Add(Ui.Separator());
			data.Children.Add(Ui.ComponentRow(Ui.Check(null!, _uninstallPlan.DeleteDownloads, on => _uninstallPlan.DeleteDownloads = on), Loc.T("Удалить загруженные модели и голоса", "Delete downloaded models and voices"), Loc.Size(downloads),
				Path.GetDirectoryName(Paths.ModelsDir) ?? Paths.ModelsDir));
		}
		page.Children.Add(Ui.Card(data));
		AddButton(Loc.T("Отмена", "Cancel"), "SecondaryButton", () =>
		{
			_closeAllowed = true;
			Close();
		});
		AddButton(Loc.T("Удалить", "Uninstall"), "DangerButton", StartUninstall, isDefault: true);
		return page;
	}

	private async void StartUninstall()
	{
		_steps = UninstallEngine.Steps(_uninstallPlan);
		_stepStates.Clear();
		_statusText = "";
		_detailText = "";
		_progress = -1;
		_uninstallRunning = true;
		Render();
		_ticker.Start();
		_uninstallError = await Task.Run(() => UninstallEngine.Run(_uninstallPlan, this));
		_ticker.Stop();
		_uninstallRunning = false;
		ExitCode = _uninstallError == null ? 0 : 1;
		Go(Page.UninstallDone);
	}

	private UIElement UninstallDonePage()
	{
		StackPanel page = new StackPanel();
		if (_uninstallError != null)
		{
			page.Children.Add(Ui.Title(Loc.T("Удаление не завершено", "Uninstall did not finish")));
			TextBlock error = Ui.Body(_uninstallError, 14);
			error.Foreground = Ui.Res("DangerBrush");
			page.Children.Add(error);
			AddLogLink(page);
		}
		else
		{
			page.Children.Add(Ui.Title(Loc.T("Моку удалена", "Moku is uninstalled")));
			page.Children.Add(Ui.Body(_uninstallPlan.DeleteData
				? Loc.T("Приложение и его данные удалены.", "The app and its data are removed.")
				: Loc.T("Приложение удалено. Настройки остались в папке " + Paths.DataDir + ".", "The app is removed. Your settings stay in " + Paths.DataDir + ".")));
		}
		AddButton(Loc.T("Закрыть", "Close"), "AccentButton", CloseNow, isDefault: true);
		return page;
	}

	// ----- ISetupUi (called from worker threads) -----

	public void Step(string key, StepState state, string? note = null)
	{
		Dispatcher.BeginInvoke(() =>
		{
			_stepStates[key] = (state, note);
			DrawChecklist();
		});
	}

	public void Status(string text) => _statusText = text;

	public void Progress(double fraction) => Volatile.Write(ref _progress, fraction);

	public void Detail(string text) => _detailText = text;

	public Task<bool> AskRetry(string what, string error)
	{
		TaskCompletionSource<bool> tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
		Dispatcher.BeginInvoke(() =>
		{
			if (_downloadCancel.IsCancellationRequested)
			{
				tcs.TrySetResult(false);
				return;
			}
			_retry = tcs;
			_retryWhat = what;
			_retryError = error;
			ShowRetry();
		});
		return tcs.Task;
	}

	private void ShowRetry()
	{
		if (_retryCard == null || _retry == null)
		{
			return;
		}
		StackPanel content = Ui.Stack(Ui.Strong(Loc.T($"Не удалось загрузить «{_retryWhat}»", $"Could not download “{_retryWhat}”")));
		TextBlock why = Ui.Muted(_retryError + Loc.T(". Проверьте подключение к интернету.", ". Check the internet connection."));
		why.Margin = new Thickness(0, 4, 0, 12);
		content.Children.Add(why);
		StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
		TaskCompletionSource<bool> tcs = _retry;
		Button skip = Ui.PushButton(Loc.T("Пропустить", "Skip"), "SecondaryButton", () => Answer(false));
		Button again = Ui.PushButton(Loc.T("Повторить", "Try again"), "AccentButton", () => Answer(true));
		buttons.Children.Add(skip);
		buttons.Children.Add(again);
		content.Children.Add(buttons);
		_retryCard.Child = content;
		_retryCard.Visibility = Visibility.Visible;

		void Answer(bool retry)
		{
			_retry = null;
			if (_retryCard != null)
			{
				_retryCard.Visibility = Visibility.Collapsed;
			}
			tcs.TrySetResult(retry);
		}
	}

	// ----- Sheet -----

	private Task<int> ShowSheet(string title, string text, params (string Label, string Style)[] buttons)
	{
		TaskCompletionSource<int> tcs = new TaskCompletionSource<int>();
		SheetTitle.Text = title;
		SheetText.Text = text;
		SheetButtons.Children.Clear();
		for (int i = 0; i < buttons.Length; i++)
		{
			int index = i;
			Button button = Ui.PushButton(buttons[i].Label, buttons[i].Style, () =>
			{
				SheetLayer.Visibility = Visibility.Collapsed;
				tcs.TrySetResult(index);
			});
			button.IsDefault = i == buttons.Length - 1;
			SheetButtons.Children.Add(button);
		}
		SheetLayer.Visibility = Visibility.Visible;
		return tcs.Task;
	}

	// ----- Development: render pages to PNG -----

	private async Task RenderPagesToFiles(string folder)
	{
		Directory.CreateDirectory(folder);
		foreach (bool russian in new[] { true, false })
		{
			Loc.Set(russian);
			string lang = russian ? "ru" : "en";
			if (_uninstall)
			{
				await Snap(folder, $"{lang}-1-uninstall");
				continue;
			}
			_voicesExpanded = false;
			Go(Page.Intro);
			await Snap(folder, $"{lang}-1-intro");
			Go(Page.Components);
			await Snap(folder, $"{lang}-2-components");
			_voicesExpanded = true;
			Go(Page.Components);
			await Snap(folder, $"{lang}-2b-components-voices");
			Go(Page.Location);
			await Snap(folder, $"{lang}-3-location");
			// A made-up moment of an install, for the picture only.
			ComponentSet c = _components!;
			_plan.Downloads.Clear();
			_plan.Downloads.AddRange(new[] { ComponentSet.SpeechId, "piper:irina" });
			_steps = new InstallEngine(_payload!, _plan, this, c.LabelOf).Steps();
			_stepStates.Clear();
			_stepStates["verify"] = (StepState.Done, null);
			_stepStates["files"] = (StepState.Done, null);
			_stepStates["register"] = (StepState.Done, null);
			_stepStates[ComponentSet.SpeechId] = (StepState.Active, null);
			_statusText = Loc.T("Загрузка: Распознавание речи — GigaAM v3 RNNT (2025)", "Downloading: Speech recognition — GigaAM v3 RNNT (2025)");
			_detailText = Loc.Of(84_500_000, 259_000_000) + " · " + Loc.Speed(6_300_000) + " · " + Loc.T("осталось ", "") + Loc.Remaining(TimeSpan.FromSeconds(28)) + Loc.T("", " left");
			_progress = 0.33;
			_downloading = true;
			Go(Page.Install);
			await Snap(folder, $"{lang}-4-install");
			_downloading = false;
			_result = new InstallResult { AppInstalled = true };
			_result.Skipped.Add(Loc.T("Голоса Silero", "Silero voices"));
			Go(Page.Done);
			await Snap(folder, $"{lang}-5-done");
		}
	}

	private async Task Snap(string folder, string name)
	{
		await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
		Root.UpdateLayout();
		double dpi = VisualTreeHelper.GetDpi(this).PixelsPerInchX;
		RenderTargetBitmap bitmap = new RenderTargetBitmap((int)(Root.ActualWidth * dpi / 96), (int)(Root.ActualHeight * dpi / 96), dpi, dpi, PixelFormats.Pbgra32);
		DrawingVisual visual = new DrawingVisual();
		using (DrawingContext dc = visual.RenderOpen())
		{
			dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x1E)), null, new Rect(0, 0, Root.ActualWidth, Root.ActualHeight));
			dc.DrawRectangle(new VisualBrush(Root), null, new Rect(0, 0, Root.ActualWidth, Root.ActualHeight));
		}
		bitmap.Render(visual);
		PngBitmapEncoder encoder = new PngBitmapEncoder();
		encoder.Frames.Add(BitmapFrame.Create(bitmap));
		await using FileStream file = File.Create(Path.Combine(folder, name + ".png"));
		encoder.Save(file);
	}
}
