using System;
using System.Buffers;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Moku.Core.Widgets;
using Moku.Localization;
using Moku.Scene;
using Moku.Services;
using SkiaSharp;

namespace Moku.Configuration;

// Settings > Widgets, after macOS Sequoia's widget gallery: what is on the island (in order, with
// each widget's settings a sheet away), a gallery to add from, the desktop day clock, and the few
// settings every widget shares. Spec: reports/settings-design-spec.md §3.
internal static partial class SettingsWindow
{
	private const double GalleryTileWidth = 184.0;

	private const double GalleryTileHeight = 148.0;

	private const double PreviewWidth = 160.0;

	private const double PreviewHeight = 96.0;

	// The widget inside its preview, inset as it is in the island's own card.
	private const double PreviewTileWidth = 144.0;

	private const double IslandRowHeight = 40.0;

	private static Action<string>? _benchSheet;

	private static IslandRenderer? _sampleRenderer;

	private static SKImage? _samplePhoto;

	// Demo hook for design shots (MOKU_SHOT_SHEET): opens a widget's settings sheet, or the
	// Reminders or Prices one, on the Widgets page.
	internal static void OpenSheetForBench(string name)
	{
		Ui().BeginInvoke((Action)delegate
		{
			_benchSheet?.Invoke(name);
		});
	}

	private static void AddWidgetsPage(StackPanel page, Settings state, Func<Settings> current, Action<Func<Settings, Settings>> update, SettingsContext context)
	{
		new WidgetsPage(page, current, update, context).Build(state);
	}

	private sealed class WidgetsPage
	{
		private readonly StackPanel _page;

		private readonly Func<Settings> _current;

		private readonly Action<Func<Settings, Settings>> _save;

		private readonly SettingsContext _context;

		private readonly StackPanel _rows = new StackPanel();

		private readonly TextBlock _footer;

		private readonly UniformGrid _gallery = new UniformGrid
		{
			Columns = 3,
			Margin = new Thickness(-6.0, 6.0, -6.0, 6.0)
		};

		private readonly Dictionary<WidgetTiles, GalleryTile> _tiles = new Dictionary<WidgetTiles, GalleryTile>();

		private readonly DispatcherTimer _redraw;

		private DispatcherTimer? _flash;

		private string _drawnFor = "";

		private int _drawPasses;

		public WidgetsPage(StackPanel page, Func<Settings> current, Action<Func<Settings, Settings>> update, SettingsContext context)
		{
			_page = page;
			_current = current;
			_save = update;
			_context = context;
			_footer = Label("", Muted, 12.0, null);
			_redraw = new DispatcherTimer(DispatcherPriority.Background)
			{
				Interval = TimeSpan.FromMilliseconds(300.0)
			};
			_redraw.Tick += delegate
			{
				// Twice: some looks (weather, time format) reach the island a moment after the save.
				if (++_drawPasses >= 2)
				{
					_redraw.Stop();
				}
				DrawPreviews();
			};
		}

		// Saves a change and lets the previews catch up with it.
		private void Update(Func<Settings, Settings> change)
		{
			_save(change);
			_drawPasses = 0;
			_redraw.Stop();
			_redraw.Start();
		}

		public void Build(Settings state)
		{
			_page.Children.Add(Section("On the island"));
			_page.Children.Add(Group(_rows));
			_page.Children.Add(_footer);
			_page.Children.Add(Section("Gallery"));
			_page.Children.Add(Group(BuildGallery()));
			_page.Children.Add(Label("Previews show sample data. Click a widget to add it to the island; click it again to take it off.", Muted, 12.0, null));
			_page.Children.Add(Section("Reminders and prices"));
			_page.Children.Add(Group(SheetRow("Reminders", "", "Reminders"), SheetRow("Prices", "", "Prices")));
			_page.Children.Add(Section("On the desktop"));
			_page.Children.Add(DesktopGroup(state));
			_page.Children.Add(Section("For all widgets"));
			_page.Children.Add(SharedGroup(state));
			IndexSheets(state);
			_widgetPickerRebuild = Refresh;
			_benchSheet = OpenByName;
			Refresh();
		}

		// ---- On the island ---------------------------------------------------------------------

		private void Refresh()
		{
			IReadOnlyList<WidgetTiles> chosen = _current().PanelWidgets();
			_rows.Children.Clear();
			if (chosen.Count == 0)
			{
				TextBlock empty = new TextBlock
				{
					Text = Loc.T("No widgets on the island yet. Pick some in the gallery below."),
					VerticalAlignment = VerticalAlignment.Center,
					TextTrimming = TextTrimming.CharacterEllipsis
				};
				Look.Text(empty, Look.RowLabelSize, FontWeights.Normal, Look.TextSecondary, 20.0);
				_rows.Children.Add(new Grid
				{
					Height = IslandRowHeight,
					Children = { (UIElement)empty }
				});
			}
			for (int i = 0; i < chosen.Count; i++)
			{
				_rows.Children.Add(IslandRow(chosen, i));
			}
			ShowCount(chosen.Count, refused: false);
			bool full = chosen.Count >= WidgetChoice.MaxTiles;
			foreach (GalleryTile tile in _tiles.Values)
			{
				tile.Sync(chosen.Contains(tile.Tile), full);
			}
		}

		private void ShowCount(int count, bool refused)
		{
			int max = WidgetChoice.MaxTiles;
			_footer.Text = ((count == 0) ? Loc.T("{0} of {1} on the island.", count, max) : (refused ? Loc.T("{0} of {1} on the island. Take one off to add another.", count, max) : ((count == 1) ? Loc.T("{0} of {1} on the island.", count, max) : Loc.T("{0} of {1} on the island. Drag a widget to change the order.", count, max))));
			_footer.Foreground = (refused ? Look.Warning : Muted);
			if (!refused)
			{
				return;
			}
			_flash?.Stop();
			_flash = new DispatcherTimer
			{
				Interval = TimeSpan.FromSeconds(2.5)
			};
			_flash.Tick += delegate
			{
				_flash?.Stop();
				ShowCount(_current().PanelWidgets().Count, refused: false);
			};
			_flash.Start();
		}

		private Grid IslandRow(IReadOnlyList<WidgetTiles> chosen, int index)
		{
			WidgetTiles tile = chosen[index];
			string name = WidgetText(tile).Name;
			Grid row = new Grid
			{
				Height = IslandRowHeight,
				Background = Brushes.Transparent,
				Focusable = true,
				FocusVisualStyle = null,
				RenderTransform = new TranslateTransform(),
				ToolTip = Loc.T("Drag to change the order")
			};
			ToolTipService.SetInitialShowDelay(row, 900);
			System.Windows.Automation.AutomationProperties.SetName(row, name);
			for (int c = 0; c < 5; c++)
			{
				row.ColumnDefinitions.Add(new ColumnDefinition
				{
					Width = ((c == 2) ? new GridLength(1.0, GridUnitType.Star) : GridLength.Auto)
				});
			}
			// Lifted while dragged: a card of its own over the others.
			Border lift = new Border
			{
				Background = Look.CardFill,
				BorderBrush = Look.PanelEdge,
				BorderThickness = new Thickness(1.0),
				CornerRadius = new CornerRadius(8.0),
				Margin = new Thickness(-8.0, 0.0, -8.0, 0.0),
				Visibility = Visibility.Hidden,
				IsHitTestVisible = false,
				Effect = new DropShadowEffect
				{
					Color = Colors.Black,
					BlurRadius = 16.0,
					ShadowDepth = 4.0,
					Direction = 270.0,
					Opacity = 0.45
				}
			};
			Grid.SetColumnSpan(lift, 5);
			row.Children.Add(lift);
			Border focus = new Border
			{
				BorderBrush = Look.FocusRing,
				BorderThickness = new Thickness(2.0),
				CornerRadius = new CornerRadius(8.0),
				Margin = new Thickness(-6.0, 2.0, -6.0, 2.0),
				Visibility = Visibility.Hidden,
				IsHitTestVisible = false
			};
			Grid.SetColumnSpan(focus, 5);
			row.Children.Add(focus);
			if (index > 0)
			{
				Border line = new Border
				{
					Height = 1.0,
					Background = Look.Separator,
					VerticalAlignment = VerticalAlignment.Top,
					IsHitTestVisible = false,
					Tag = "line"
				};
				Grid.SetColumnSpan(line, 5);
				row.Children.Add(line);
			}
			FrameworkElement grip = Grip();
			grip.Margin = new Thickness(0.0, 0.0, 10.0, 0.0);
			row.Children.Add(grip);
			FrameworkElement icon = WidgetBadge(tile, Look.IconTileSize);
			icon.Margin = new Thickness(0.0, 0.0, 10.0, 0.0);
			Grid.SetColumn(icon, 1);
			row.Children.Add(icon);
			TextBlock label = new TextBlock
			{
				Text = name,
				VerticalAlignment = VerticalAlignment.Center,
				TextTrimming = TextTrimming.CharacterEllipsis
			};
			Look.Text(label, Look.RowLabelSize, FontWeights.Normal, Look.TextPrimary, 20.0);
			Grid.SetColumn(label, 2);
			row.Children.Add(label);
			// A quiet chevron opens the widget's settings; a widget without any keeps the same room, so
			// the column stays straight.
			FrameworkElement customize;
			if (HasSettings(tile))
			{
				Button chevron = null;
				chevron = ChevronButton("Customize…", delegate
				{
					OpenSheet(tile, chevron);
				});
				customize = chevron;
			}
			else
			{
				customize = ChevronSpace();
			}
			customize.Margin = new Thickness(Look.RowControlGap, 0.0, 8.0, 0.0);
			Grid.SetColumn(customize, 3);
			row.Children.Add(customize);
			Button remove = MinusButton("Remove from the island", delegate
			{
				Remove(tile);
			});
			Grid.SetColumn(remove, 4);
			row.Children.Add(remove);
			row.GotKeyboardFocus += delegate(object _, KeyboardFocusChangedEventArgs e)
			{
				focus.Visibility = ((e.NewFocus == row) ? Visibility.Visible : Visibility.Hidden);
			};
			row.LostKeyboardFocus += delegate
			{
				focus.Visibility = Visibility.Hidden;
			};
			// Alt+Up and Alt+Down move the focused widget; Delete takes it off.
			row.KeyDown += delegate(object _, KeyEventArgs e)
			{
				if (e.OriginalSource != row)
				{
					return;
				}
				Key key = ((e.Key == Key.System) ? e.SystemKey : e.Key);
				bool alt = (Keyboard.Modifiers & ModifierKeys.Alt) != 0;
				if (alt && (key == Key.Up || key == Key.Down))
				{
					e.Handled = true;
					Move(tile, index, index + ((key == Key.Up) ? (-1) : 1), refocus: true);
				}
				else if (key == Key.Delete || key == Key.Back)
				{
					e.Handled = true;
					Remove(tile);
				}
			};
			Draggable(row, lift, index, chosen.Count, tile);
			return row;
		}

		// Drag a row up or down; the others make room, and it lands where it is let go.
		private void Draggable(Grid row, Border lift, int index, int count, WidgetTiles tile)
		{
			double startY = 0.0;
			bool pressed = false;
			bool lifted = false;
			int target = index;
			row.MouseLeftButtonDown += delegate(object _, MouseButtonEventArgs e)
			{
				if (count < 2)
				{
					return;
				}
				pressed = true;
				lifted = false;
				target = index;
				startY = e.GetPosition(_rows).Y;
				row.CaptureMouse();
				e.Handled = true;
			};
			row.MouseMove += delegate(object _, MouseEventArgs e)
			{
				if (!pressed || !row.IsMouseCaptured)
				{
					return;
				}
				double dy = e.GetPosition(_rows).Y - startY;
				if (!lifted)
				{
					if (Math.Abs(dy) < 4.0)
					{
						return;
					}
					lifted = true;
					System.Windows.Controls.Panel.SetZIndex(row, 1);
					lift.Visibility = Visibility.Visible;
					SetLine(row, Visibility.Hidden);
					row.Cursor = Cursors.SizeNS;
				}
				dy = Math.Clamp(dy, (0.0 - index) * IslandRowHeight, (double)(count - 1 - index) * IslandRowHeight);
				((TranslateTransform)row.RenderTransform).Y = dy;
				int now = Math.Clamp((int)Math.Round((double)index + dy / IslandRowHeight), 0, count - 1);
				if (now == target)
				{
					return;
				}
				target = now;
				for (int i = 0; i < _rows.Children.Count; i++)
				{
					if (i != index && _rows.Children[i] is Grid other && other.RenderTransform is TranslateTransform shift)
					{
						double to = ((i > index && i <= target) ? (0.0 - IslandRowHeight) : ((i < index && i >= target) ? IslandRowHeight : 0.0));
						shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(to, new Duration(TimeSpan.FromMilliseconds(140.0)))
						{
							EasingFunction = new CubicEase
							{
								EasingMode = EasingMode.EaseOut
							}
						});
					}
				}
			};
			row.MouseLeftButtonUp += delegate(object _, MouseButtonEventArgs e)
			{
				if (pressed)
				{
					e.Handled = true;
					bool moved = lifted && target != index;
					pressed = false;
					row.ReleaseMouseCapture();
					if (moved)
					{
						Move(tile, index, target, refocus: false);
					}
					else
					{
						Settle();
					}
				}
			};
			row.LostMouseCapture += delegate
			{
				if (pressed)
				{
					pressed = false;
					Settle();
				}
			};
			void Settle()
			{
				lifted = false;
				System.Windows.Controls.Panel.SetZIndex(row, 0);
				lift.Visibility = Visibility.Hidden;
				SetLine(row, Visibility.Visible);
				row.Cursor = null;
				foreach (UIElement child in _rows.Children)
				{
					if (child is Grid { RenderTransform: TranslateTransform shift })
					{
						shift.BeginAnimation(TranslateTransform.YProperty, null);
						shift.Y = 0.0;
					}
				}
			}
		}

		private static void SetLine(Grid row, Visibility visibility)
		{
			foreach (UIElement child in row.Children)
			{
				if (child is Border { Tag: "line" } line)
				{
					line.Visibility = visibility;
				}
			}
		}

		private void Move(WidgetTiles tile, int from, int to, bool refocus)
		{
			int count = _current().PanelWidgets().Count;
			if (to < 0 || to >= count || to == from)
			{
				return;
			}
			Update(delegate(Settings s)
			{
				List<WidgetTiles> list = s.PanelWidgets().ToList();
				if (!list.Remove(tile))
				{
					return s;
				}
				list.Insert(Math.Clamp(to, 0, list.Count), tile);
				return s with
				{
					ChosenWidgets = WidgetChoice.Names(list)
				};
			});
			Refresh();
			if (refocus && to < _rows.Children.Count && _rows.Children[to] is Grid moved)
			{
				moved.Focus();
			}
		}

		private void Remove(WidgetTiles tile)
		{
			Update((Settings s) => s with
			{
				ChosenWidgets = WidgetChoice.Names(s.PanelWidgets().Where((WidgetTiles t) => t != tile).ToList())
			});
			Refresh();
		}

		private void Toggle(WidgetTiles tile)
		{
			IReadOnlyList<WidgetTiles> chosen = _current().PanelWidgets();
			if (!chosen.Contains(tile) && chosen.Count >= WidgetChoice.MaxTiles)
			{
				ShowCount(chosen.Count, refused: true);
				return;
			}
			Update((Settings s) => s with
			{
				ChosenWidgets = WidgetChoice.Names(WidgetChoice.Toggle(s.PanelWidgets(), tile))
			});
			Refresh();
		}

		// ---- Gallery -----------------------------------------------------------------------------

		private FrameworkElement BuildGallery()
		{
			foreach (WidgetTiles tile in WidgetChoice.Catalogue)
			{
				GalleryTile galleryTile = new GalleryTile(tile, Toggle);
				galleryTile.Proxy.Revealed = delegate
				{
					// Search landed on one of this widget's settings: show them.
					galleryTile.Root.Dispatcher.BeginInvoke((Action)delegate
					{
						OpenSheet(tile, galleryTile.Root);
					}, DispatcherPriority.Background);
				};
				_tiles[tile] = galleryTile;
				_gallery.Children.Add(galleryTile.Root);
				(string Name, string Description) text = WidgetText(tile);
				IndexRow(text.Name, text.Description, galleryTile.Root);
			}
			_gallery.SizeChanged += delegate(object _, SizeChangedEventArgs e)
			{
				if (e.WidthChanged && e.NewSize.Width > 0.0)
				{
					int columns = ((e.NewSize.Width >= 3.0 * (PreviewWidth + 12.0)) ? 3 : 2);
					if (_gallery.Columns != columns)
					{
						_gallery.Columns = columns;
					}
				}
			};
			_gallery.Loaded += delegate
			{
				_gallery.Dispatcher.BeginInvoke(new Action(DrawPreviews), DispatcherPriority.Background);
			};
			return _gallery;
		}

		// Every preview, drawn by the island's own renderer from made-up data, so the gallery shows
		// what each widget looks like rather than what it is waiting for.
		private void DrawPreviews()
		{
			if (!_gallery.IsLoaded)
			{
				return;
			}
			Settings s = _current();
			double pixelsPerDip = VisualTreeHelper.GetDpi(_gallery).PixelsPerDip;
			string key = string.Join("|", s.Surface, s.Accent, s.WeatherFahrenheit, s.WeatherLook, WeatherLook.Current, s.TimeFormat, ClockFormat.Mode, s.NetworkInBits, s.StatsFahrenheit, s.WorldClockCity, s.WorldClockCity2, s.WorldClockCity3, s.CountdownTitle, s.CountdownDate, s.PingHost, s.FocusMinutes, s.BreakMinutes, s.WeatherLocation, Loc.Current.Code, pixelsPerDip, DateTime.Today);
			if (key == _drawnFor)
			{
				return;
			}
			_drawnFor = key;
			try
			{
				IslandRenderer renderer = SampleRenderer();
				Theme theme = Theme.Resolve(s.Surface, s.Accent);
				renderer.Theme = theme;
				renderer.ReduceMotion = true;
				renderer.NetworkInBits = s.NetworkInBits;
				renderer.TemperatureInFahrenheit = s.StatsFahrenheit ?? s.WeatherFahrenheit;
				SKSize size = renderer.TileSize();
				float scale = (float)(pixelsPerDip * PreviewTileWidth / size.Width);
				double height = Math.Round(PreviewTileWidth * size.Height / size.Width);
				Brush well = IslandWell(theme);
				DateTimeOffset now = SampleNow();
				PanelContent panels = SampleContent(s, now);
				CultureInfo region = CultureInfo.CurrentCulture;
				CultureInfo uiCulture = CultureInfo.CurrentUICulture;
				try
				{
					// Day and month names (and anything else formatted) in the language this window is
					// in (Loc.Current.Code), not the region's.
					CultureInfo.CurrentCulture = PreviewCulture();
					CultureInfo.CurrentUICulture = UiCulture();
					WarmStats(renderer, panels, now, scale);
					foreach (GalleryTile tile in _tiles.Values)
					{
						tile.Show(Picture(renderer.RenderTile(tile.Tile, panels with
						{
							TimerNow = 2000.0
						}, now, scale), pixelsPerDip), height, well);
					}
				}
				finally
				{
					CultureInfo.CurrentCulture = region;
					CultureInfo.CurrentUICulture = uiCulture;
				}
			}
			catch (Exception ex)
			{
				Log.Write("Widget previews: " + ex.Message);
			}
		}

		// The stats sparklines draw the last 40 samples the renderer took; give it a calm made-up minute.
		private static void WarmStats(IslandRenderer renderer, PanelContent panels, DateTimeOffset now, float scale)
		{
			for (int i = 0; i < 40; i++)
			{
				float wave = (float)Math.Sin((double)i * 0.55);
				float ripple = (float)Math.Sin((double)i * 1.7 + 1.0);
				TilePicture? picture = renderer.RenderTile(WidgetTiles.Stats, panels with
				{
					Stats = panels.Stats with
					{
						Cpu = 22f + 9f * wave + 4f * ripple,
						Gpu = 38f + 12f * ripple,
						Memory = 57f + 1.5f * wave
					},
					TimerNow = 1000.0 + (double)i * 1.5
				}, now, scale);
				if ((object)picture != null)
				{
					ArrayPool<byte>.Shared.Return(picture.Pixels);
				}
			}
		}

		private static BitmapSource? Picture(TilePicture? picture, double pixelsPerDip)
		{
			if ((object)picture == null)
			{
				return null;
			}
			WriteableBitmap bitmap = new WriteableBitmap(picture.Width, picture.Height, 96.0 * pixelsPerDip, 96.0 * pixelsPerDip, PixelFormats.Pbgra32, null);
			bitmap.WritePixels(new Int32Rect(0, 0, picture.Width, picture.Height), picture.Pixels, picture.Width * 4, 0);
			bitmap.Freeze();
			ArrayPool<byte>.Shared.Return(picture.Pixels);
			return bitmap;
		}

		private static Brush IslandWell(Theme theme)
		{
			SKColor pill = theme.Pill;
			double a = (double)(int)pill.Alpha / 255.0;
			// A see-through surface sits on a dark desktop in the preview.
			Color colour = Color.FromRgb((byte)((double)(int)pill.Red * a + 14.0 * (1.0 - a)), (byte)((double)(int)pill.Green * a + 14.0 * (1.0 - a)), (byte)((double)(int)pill.Blue * a + 16.0 * (1.0 - a)));
			SolidColorBrush brush = new SolidColorBrush(colour);
			brush.Freeze();
			return brush;
		}

		private static IslandRenderer SampleRenderer()
		{
			return _sampleRenderer ?? (_sampleRenderer = new IslandRenderer(IslandMetrics.Default));
		}

		private static CultureInfo UiCulture()
		{
			try
			{
				return CultureInfo.GetCultureInfo(Loc.Current.Code);
			}
			catch (CultureNotFoundException)
			{
				return CultureInfo.CurrentUICulture;
			}
		}

		private static CultureInfo PreviewCulture()
		{
			CultureInfo region = CultureInfo.CurrentCulture;
			try
			{
				CultureInfo language = CultureInfo.GetCultureInfo(Loc.Current.Code);
				// Same language: keep the region's own formats (week start, 24-hour clock).
				return string.Equals(language.TwoLetterISOLanguageName, region.TwoLetterISOLanguageName, StringComparison.OrdinalIgnoreCase) ? region : language;
			}
			catch (CultureNotFoundException)
			{
				return region;
			}
		}

		// ---- Sample data ---------------------------------------------------------------------------

		private static DateTimeOffset SampleNow()
		{
			return new DateTimeOffset(DateTime.Today.AddHours(9.0).AddMinutes(41.0));
		}

		private static PanelContent SampleContent(Settings s, DateTimeOffset now)
		{
			bool fahrenheit = s.WeatherFahrenheit;
			DateTime today = DateTime.SpecifyKind(now.Date, DateTimeKind.Unspecified);
			string place = SamplePlace(s);
			WeatherSnapshot weather = new WeatherSnapshot(place, Degrees(18.0), Degrees(21.0), Degrees(12.0), WeatherIcon.Sun, fahrenheit, now, Guessed: false, "", -1, IsDay: true, today.AddHours(7.0).AddMinutes(42.0), today.AddHours(16.0).AddMinutes(58.0), now.Offset, 38, 8.6);
			DateOnly? countdownDate = Countdown.ParseDate(s.CountdownDate);
			string countdownTitle = s.CountdownTitle.Trim();
			if (!countdownDate.HasValue)
			{
				countdownDate = DateOnly.FromDateTime(now.Date.AddDays(12.0));
				countdownTitle = Loc.T("Holiday");
			}
			DateOnly day = DateOnly.FromDateTime(now.Date);
			WidgetExtras extras = new WidgetExtras(new TodoItem[3]
			{
				new TodoItem("1", Loc.T("Water the plants")),
				new TodoItem("2", Loc.T("Book the flights")),
				new TodoItem("3", Loc.T("Call the bank"), Done: true)
			}, WorldClock.Find(s.WorldClockCity, now.Offset), SamplePhoto(), "", new BluetoothDeviceInfo[2]
			{
				new BluetoothDeviceInfo("h", Loc.T("Headphones"), 64, IsAudio: true),
				new BluetoothDeviceInfo("m", Loc.T("Mouse"), 31, IsAudio: false)
			}, Loc.T("Pick up the keys before six"), countdownTitle, countdownDate, "15% × 2480", "372", new RatesSnapshot("USD", new RateLine[3]
			{
				new RateLine("EUR", 0.9214, 0.21, new double[7] { 0.917, 0.919, 0.918, 0.921, 0.92, 0.923, 0.9214 }),
				new RateLine("GBP", 0.7893, -0.12, new double[7] { 0.791, 0.792, 0.79, 0.789, 0.7905, 0.7898, 0.7893 }),
				new RateLine("JPY", 151.32, 0.48, new double[7] { 150.4, 150.9, 150.6, 151.0, 151.4, 151.1, 151.32 })
			}, day), new SiteStatus[3]
			{
				Site("https://mysite.dev", 84.0, now),
				Site("https://github.com", 61.0, now),
				Site("https://nas.home", 12.0, now)
			}, new PingStats(Enumerable.Range(0, 30).Select((int i) => (double?)Math.Round(22.0 + 5.0 * Math.Sin((double)i * 0.8) + 3.0 * Math.Sin((double)i * 2.3))).ToArray()), (s.PingHost.Trim().Length > 0) ? s.PingHost.Trim() : "1.1.1.1", new AppTimeLog(day, new AppTimeEntry[5]
			{
				new AppTimeEntry("Visual Studio Code", new TimeSpan(2, 14, 0), Game: false),
				new AppTimeEntry("Firefox", new TimeSpan(1, 32, 0), Game: false),
				new AppTimeEntry("Minecraft", new TimeSpan(1, 5, 0), Game: true),
				new AppTimeEntry("Telegram", new TimeSpan(0, 38, 0), Game: false),
				new AppTimeEntry("Chess", new TimeSpan(0, 22, 0), Game: true)
			}), WatchLists.Cities(new string[3] { s.WorldClockCity, s.WorldClockCity2, s.WorldClockCity3 }, now.Offset));
			PomodoroTimer timer = new PomodoroTimer
			{
				FocusSeconds = Math.Clamp(s.FocusMinutes, 1, 180) * 60,
				BreakSeconds = Math.Clamp(s.BreakMinutes, 1, 60) * 60
			};
			return new PanelContent
			{
				Timer = timer,
				TimerNow = 2000.0,
				Events = Array.Empty<CalendarEvent>(),
				CalendarStatus = "",
				Weather = weather,
				Stats = new StatsSnapshot(23f, 41f, 58f, 12400000.0, 860000.0, 9.3, 16.0),
				Widgets = WidgetChoice.Catalogue,
				Ticker = Array.Empty<Quote>(),
				TickerStatus = "",
				Controls = new ControlsState
				{
					Power = new PowerSnapshot(HasBattery: true, 76, OnAc: false, IsCharging: false)
				},
				Extras = extras
			};
			double Degrees(double celsius)
			{
				return fahrenheit ? Math.Round(celsius * 9.0 / 5.0 + 32.0) : celsius;
			}
		}

		private static SiteStatus Site(string url, double milliseconds, DateTimeOffset now)
		{
			return new SiteStatus(new Uri(url), new SiteCheck[3]
			{
				new SiteCheck(Up: true, 200, milliseconds + 9.0, now.AddMinutes(-2.0)),
				new SiteCheck(Up: true, 200, milliseconds - 6.0, now.AddMinutes(-1.0)),
				new SiteCheck(Up: true, 200, milliseconds, now)
			});
		}

		private static string SamplePlace(Settings s)
		{
			string label = s.WeatherLocation.Trim();
			int comma = label.IndexOf(',');
			if (comma > 0)
			{
				label = label.Substring(0, comma).Trim();
			}
			if (label.Length <= 0)
			{
				return Loc.T("Lisbon");
			}
			return label;
		}

		// A made-up photo: dusk over hills.
		private static SKImage SamplePhoto()
		{
			if (_samplePhoto != null)
			{
				return _samplePhoto;
			}
			const int w = 360;
			const int h = 144;
			using SKSurface surface = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul));
			SKCanvas canvas = surface.Canvas;
			using SKPaint paint = new SKPaint
			{
				IsAntialias = true
			};
			using (SKShader sky = SKShader.CreateLinearGradient(new SKPoint(0f, 0f), new SKPoint(0f, h), new SKColor[3]
			{
				new SKColor(46, 58, 128),
				new SKColor(196, 104, 140),
				new SKColor(248, 170, 96)
			}, new float[3] { 0f, 0.55f, 1f }, SKShaderTileMode.Clamp))
			{
				paint.Shader = sky;
				canvas.DrawRect(0f, 0f, w, h, paint);
			}
			SKPoint sun = new SKPoint(w * 0.68f, h * 0.6f);
			using (SKShader glow = SKShader.CreateRadialGradient(sun, 54f, new SKColor[2]
			{
				new SKColor(255, 222, 150, 220),
				new SKColor(255, 190, 110, 0)
			}, SKShaderTileMode.Clamp))
			{
				paint.Shader = glow;
				canvas.DrawCircle(sun, 54f, paint);
			}
			paint.Shader = null;
			paint.Color = new SKColor(255, 236, 190);
			canvas.DrawCircle(sun, 13f, paint);
			using (SKPath far = new SKPath())
			{
				far.MoveTo(0f, h * 0.7f);
				far.CubicTo(w * 0.12f, h * 0.5f, w * 0.26f, h * 0.52f, w * 0.38f, h * 0.64f);
				far.CubicTo(w * 0.5f, h * 0.46f, w * 0.66f, h * 0.5f, w * 0.8f, h * 0.68f);
				far.CubicTo(w * 0.88f, h * 0.6f, w * 0.95f, h * 0.58f, w, h * 0.6f);
				far.LineTo(w, h);
				far.LineTo(0f, h);
				far.Close();
				paint.Color = new SKColor(98, 66, 120);
				canvas.DrawPath(far, paint);
			}
			using (SKPath near = new SKPath())
			{
				near.MoveTo(0f, h * 0.84f);
				near.CubicTo(w * 0.2f, h * 0.7f, w * 0.42f, h * 0.76f, w * 0.6f, h * 0.86f);
				near.CubicTo(w * 0.76f, h * 0.76f, w * 0.9f, h * 0.78f, w, h * 0.82f);
				near.LineTo(w, h);
				near.LineTo(0f, h);
				near.Close();
				paint.Color = new SKColor(40, 32, 70);
				canvas.DrawPath(near, paint);
			}
			_samplePhoto = surface.Snapshot();
			return _samplePhoto;
		}

		// ---- Sheets ------------------------------------------------------------------------------------

		private void OpenSheet(WidgetTiles tile, FrameworkElement anchor)
		{
			UIElement[]? body = WidgetSettings(tile, _current(), Update);
			if (body != null)
			{
				(string Name, string Description) text = WidgetText(tile);
				ShowSheet(anchor, text.Name, text.Description, body);
			}
		}

		private void OpenExtraSheet(string which, FrameworkElement anchor)
		{
			if (which == "Reminders")
			{
				ShowSheet(anchor, "Reminders", "The circle among the widgets counts down to the next one. Click it for the list, where three chips add one without typing, and a tick puts one to rest.", RemindersSettings(_current(), Update));
			}
			else
			{
				ShowSheet(anchor, "Prices", "", PricesSettings(_current(), Update));
			}
		}

		private void OpenByName(string name)
		{
			if (name == "Reminders" || name == "Prices")
			{
				OpenExtraSheet(name, _gallery);
			}
			else if (Enum.TryParse<WidgetTiles>(name, ignoreCase: true, out WidgetTiles tile) && _tiles.TryGetValue(tile, out GalleryTile galleryTile))
			{
				OpenSheet(tile, galleryTile.Root);
			}
		}

		// A row that opens a sheet (the same quiet chevron as the widgets on the island), on the page.
		private Grid SheetRow(string title, string description, string which)
		{
			Button button = null;
			button = ChevronButton("Customize…", delegate
			{
				OpenExtraSheet(which, button);
			});
			Grid row = RowShell(title, description, button);
			RevealProxy proxy = new RevealProxy();
			proxy.Revealed = delegate
			{
				row.Dispatcher.BeginInvoke((Action)delegate
				{
					OpenExtraSheet(which, button);
				}, DispatcherPriority.Background);
			};
			Grid.SetColumnSpan(proxy, 2);
			row.Children.Add(proxy);
			_extraProxies[which] = proxy;
			return row;
		}

		private readonly Dictionary<string, RevealProxy> _extraProxies = new Dictionary<string, RevealProxy>();

		// The sheets' settings are searchable too: build them once while the page is indexed, and let
		// a search hit open the sheet they live in.
		private void IndexSheets(Settings state)
		{
			foreach (WidgetTiles tile in WidgetChoice.Catalogue)
			{
				// Air and Sun share the Weather widget's place; index it once.
				if (tile != WidgetTiles.Air && tile != WidgetTiles.Sun && _tiles.TryGetValue(tile, out GalleryTile galleryTile))
				{
					int from = SearchIndex.Count;
					WidgetSettings(tile, state, delegate
					{
					});
					PointIndexAt(from, galleryTile.Proxy);
				}
			}
			int reminders = SearchIndex.Count;
			RemindersSettings(state, delegate
			{
			});
			PointIndexAt(reminders, _extraProxies["Reminders"]);
			int prices = SearchIndex.Count;
			PricesSettings(state, delegate
			{
			});
			PointIndexAt(prices, _extraProxies["Prices"]);
		}

		private static void PointIndexAt(int from, FrameworkElement target)
		{
			for (int i = from; i < SearchIndex.Count; i++)
			{
				(string Page, string Title, string Description, FrameworkElement Row) entry = SearchIndex[i];
				SearchIndex[i] = (entry.Page, entry.Title, entry.Description, target);
			}
		}

		// ---- On the desktop ------------------------------------------------------------------------

		private Border DesktopGroup(Settings state)
		{
			bool on = state.DesktopWidgets.Any((DesktopWidget w) => w.Tile == "DayClock");
			Grid size = SliderRow("Size", "", state.DayClockSize, 50, 300, delegate(int value)
			{
				Update((Settings s) => s with
				{
					DayClockSize = DayClock.ClampSize(value)
				});
			}, "%");
			Grid colour = RowShell("Colour", "", new ClockSwatches(state.DayClockColor, delegate(string key)
			{
				Update((Settings s) => s with
				{
					DayClockColor = DayClock.ParseColour(key)
				});
			}).Root);
			Grid clock = Row("Day clock on the desktop", "The day, date and time in big spaced letters on your wallpaper, with nothing behind them. Drag it to move it; scroll on it or right-click it to resize it and change its colour.", on, delegate(bool value)
			{
				Update((Settings s) => s with
				{
					DesktopWidgets = WithDayClock(s.DesktopWidgets, value)
				});
				Dependent(size, value);
				Dependent(colour, value);
				return value;
			});
			Dependent(size, on);
			Dependent(colour, on);
			List<UIElement> rows = new List<UIElement> { clock, size, colour };
			Action clear = _context.ClearDesktopWidgets;
			if (clear != null)
			{
				// A plain red text button, and a question first: it can't be undone.
				Button button = Destructive(Plain(SmallButton("Take all off", delegate
				{
					if (Ask("Take all off", "Every widget on the desktop goes. You can drag them out of the open island again.", "Take all off", "Cancel"))
					{
						clear();
					}
				})));
				rows.Add(RowShell("Widgets on the desktop", "Drag a widget off the open island to keep it on your desktop. Drag it there to move it; right-click it to take it away.", button));
			}
			return Group(rows.ToArray());
		}

		// A setting that only means something while another is on: still there, but quiet.
		private static void Dependent(Grid row, bool applies)
		{
			Quiet(row, applies);
		}

		private Border SharedGroup(Settings state)
		{
			return Group(ChoiceRow("Time format", "System follows Windows (Settings > Time & language > Region), so a PC set to 24 hours shows 14:30. Every clock on the island follows this: the clock widget, the game strip, reminders and event times.", new (string, string)[3]
			{
				("system", "System"),
				("12h", "12-hour"),
				("24h", "24-hour")
			}, ClockFormat.KeyOf(ClockFormat.Parse(state.TimeFormat)), delegate(string key)
			{
				Update((Settings s) => s with
				{
					TimeFormat = key
				});
			}), ChoiceRow("Network speed", "", new (string, string)[2]
			{
				("NetworkBytes", "MB/s"),
				("NetworkBits", "Mbps")
			}, state.NetworkInBits ? "NetworkBits" : "NetworkBytes", delegate(string key)
			{
				Update((Settings s) => s with
				{
					NetworkInBits = (key == "NetworkBits")
				});
			}), ChoiceRow("Temperature", "", new (string, string)[2]
			{
				("TempCelsius", "°C"),
				("TempFahrenheit", "°F")
			}, (state.StatsFahrenheit ?? state.WeatherFahrenheit) ? "TempFahrenheit" : "TempCelsius", delegate(string key)
			{
				// One unit for every temperature: the weather, the CPU and GPU readings, the strip.
				bool fahrenheit = key == "TempFahrenheit";
				Update((Settings s) => s with
				{
					StatsFahrenheit = fahrenheit,
					WeatherFahrenheit = fahrenheit
				});
			}));
		}
	}

	private static bool HasSettings(WidgetTiles tile)
	{
		switch (tile)
		{
		case WidgetTiles.Date:
		case WidgetTiles.Timer:
		case WidgetTiles.Weather:
		case WidgetTiles.Clock:
		case WidgetTiles.Photos:
		case WidgetTiles.Countdown:
		case WidgetTiles.Currency:
		case WidgetTiles.Website:
		case WidgetTiles.Ping:
		case WidgetTiles.Air:
		case WidgetTiles.Sun:
			return true;
		default:
			return false;
		}
	}

	// One widget's own settings, for its sheet. Same keys and saves as before the sheets.
	private static UIElement[]? WidgetSettings(WidgetTiles tile, Settings state, Action<Func<Settings, Settings>> update)
	{
		switch (tile)
		{
		case WidgetTiles.Date:
			return new UIElement[1] { Group(TextRow("Calendar feed", "Today: a private .ics link from Google Calendar, Outlook or iCloud, or a local .ics file.", state.CalendarIcsUrl, delegate(string text)
			{
				update((Settings s) => s with
				{
					CalendarIcsUrl = text
				});
			}, Look.WideFieldWidth)) };
		case WidgetTiles.Timer:
			return new UIElement[1] { Group(NumberRow("Focus minutes", "", state.FocusMinutes, 1, 180, delegate(int n)
			{
				update((Settings s) => s with
				{
					FocusMinutes = n
				});
			}), NumberRow("Break minutes", "", state.BreakMinutes, 1, 60, delegate(int n)
			{
				update((Settings s) => s with
				{
					BreakMinutes = n
				});
			}), ToneRow("Sound", state.TimerTone, Alarm.DefaultTimerTone, offerNone: true, delegate(string key)
			{
				update((Settings s) => s with
				{
					TimerTone = key
				});
			})) };
		case WidgetTiles.Weather:
			// °C or °F is the one Temperature setting under For all widgets.
			return new UIElement[1] { Group(PlaceSetting(state, update), ChoiceRow("Weather look", "", new (string, string)[2]
			{
				("minimal", "Minimal"),
				("colourful", "Colourful")
			}, WeatherLook.KeyOf(WeatherLook.Parse(state.WeatherLook)), delegate(string key)
			{
				update((Settings s) => s with
				{
					WeatherLook = key
				});
			})) };
		case WidgetTiles.Air:
		case WidgetTiles.Sun:
			return new UIElement[2]
			{
				Group(PlaceSetting(state, update)),
				Label("The same place as the Weather widget.", Muted, 12.0, null)
			};
		case WidgetTiles.Clock:
		{
			List<(string, string)> cities = WorldClock.ByName.Select((ClockCity c) => (c.City, c.City)).ToList();
			List<(string, string)> optional = new List<(string, string)> { ("", Loc.T("None")) };
			optional.AddRange(cities);
			return new UIElement[2]
			{
				Group(SelectRow("World clock", "", cities, WorldClock.Find(state.WorldClockCity, DateTimeOffset.Now.Offset).City, delegate(string city)
				{
					update((Settings s) => s with
					{
						WorldClockCity = city
					});
				}), SelectRow("Second city", "", optional, state.WorldClockCity2, delegate(string city)
				{
					update((Settings s) => s with
					{
						WorldClockCity2 = city
					});
				}), SelectRow("Third city", "", optional, state.WorldClockCity3, delegate(string city)
				{
					update((Settings s) => s with
					{
						WorldClockCity3 = city
					});
				})),
				Label("12- or 24-hour time is under For all widgets.", Muted, 12.0, null)
			};
		}
		case WidgetTiles.Photos:
			return new UIElement[1] { Group(TextRow("Photos folder", "Where the photo widget finds pictures, subfolders too. Empty uses your Pictures folder; nothing leaves your PC.", state.PhotosFolder, delegate(string text)
			{
				update((Settings s) => s with
				{
					PhotosFolder = text.Trim().Trim('"')
				});
			}, Look.WideFieldWidth)) };
		case WidgetTiles.Countdown:
			return new UIElement[1] { Group(TextRow("Countdown", "", state.CountdownTitle, delegate(string text)
			{
				update((Settings s) => s with
				{
					CountdownTitle = text.Trim()
				});
			}, Look.FieldWidth), TextRow("Countdown date", "", state.CountdownDate, delegate(string text)
			{
				update((Settings s) => s with
				{
					CountdownDate = text.Trim()
				});
			}, Look.FieldWidth, placeholder: "2026-12-25")) };
		case WidgetTiles.Currency:
			return new UIElement[1] { Group(TextRow("Currencies", "The Currency widget's base and up to three others, like USD: INR, EUR. Rates are the European Central Bank's; only the codes leave your PC.", state.CurrencyWatch, delegate(string text)
			{
				update((Settings s) => s with
				{
					CurrencyWatch = WatchLists.FormatCurrencies(WatchLists.ParseCurrencies(text).Base, WatchLists.ParseCurrencies(text).Targets)
				});
			}, Look.WideFieldWidth)) };
		case WidgetTiles.Website:
			return new UIElement[1] { Group(TextRow("Sites to watch", "Up to three sites for the Website check widget, separated by commas. Each is asked once a minute whether it answers.", state.SitesWatch, delegate(string text)
			{
				update((Settings s) => s with
				{
					SitesWatch = string.Join(", ", from u in WatchLists.ParseSites(text)
						select (!u.IsDefaultPort || !(u.AbsolutePath == "/") || !(u.Scheme == Uri.UriSchemeHttps)) ? u.ToString() : u.Host)
				});
			}, Look.WideFieldWidth)) };
		case WidgetTiles.Ping:
			return new UIElement[1] { Group(TextRow("Ping", "", state.PingHost, delegate(string text)
			{
				update((Settings s) => s with
				{
					PingHost = ((text.Trim().Length > 0) ? text.Trim() : "1.1.1.1")
				});
			}, Look.FieldWidth, placeholder: "1.1.1.1")) };
		default:
			return null;
		}
	}

	private static Grid PlaceSetting(Settings state, Action<Func<Settings, Settings>> update)
	{
		return PlaceRow("Place", "Conditions from Open-Meteo; only the place leaves your PC. Left empty, the city your time zone is named after is used.", state.WeatherLocation, delegate(WeatherPlace? place)
		{
			update((Settings s) => s with
			{
				WeatherLocation = (place?.Label ?? ""),
				WeatherLatitude = place?.Latitude,
				WeatherLongitude = place?.Longitude
			});
		});
	}

	private static UIElement[] RemindersSettings(Settings state, Action<Func<Settings, Settings>> update)
	{
		return new UIElement[1] { Group(TextRow("Remind me", "A time and what it is about: \"20m milk\", \"19:30 call mum\", \"tomorrow 9:00 stand-up\". With no time, it is set for an hour from now.", "", delegate(string text)
		{
			Reminder? reminder = ReminderList.Parse(text, DateTimeOffset.Now, Loc.Current.Code);
			if ((object)reminder != null)
			{
				update((Settings s) => s with
				{
					Reminders = [.. s.Reminders, reminder]
				});
			}
		}, Look.FieldWidth, "Add", clearAfter: true), ChoiceRow("Reminder sound", "When one goes off, the island shows it with Snooze and Done. Until you answer, it chimes every 15 seconds for up to a minute.", new (string, string)[3]
		{
			("repeat", "Until I answer"),
			("once", "Once"),
			("off", "Off")
		}, state.ReminderSound, delegate(string key)
		{
			update((Settings s) => s with
			{
				ReminderSound = key
			});
		}), ToneRow("Sound", state.ReminderTone, Alarm.DefaultReminderTone, offerNone: false, delegate(string key)
		{
			update((Settings s) => s with
			{
				ReminderTone = key
			});
		})) };
	}

	private static UIElement[] PricesSettings(Settings state, Action<Func<Settings, Settings>> update)
	{
		return new UIElement[2]
		{
			Group(TickerRow("Ticker", "", state.TickerSymbols, delegate(string text)
			{
				update((Settings s) => s with
				{
					TickerSymbols = text
				});
			})),
			Label("An alert: add a threshold to a symbol, such as BTC>70000 or AAPL<180. The island says so once when the price crosses it.", Muted, 12.0, null)
		};
	}

	// ---- Small parts -----------------------------------------------------------------------------------

	// Raises Revealed when search highlights it (search sets the background of the row it jumps to).
	private sealed class RevealProxy : Grid
	{
		public Action? Revealed;

		public RevealProxy()
		{
			Width = 0.0;
			Height = 0.0;
			HorizontalAlignment = HorizontalAlignment.Left;
			VerticalAlignment = VerticalAlignment.Top;
			IsHitTestVisible = false;
			Focusable = false;
		}

		protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
		{
			base.OnPropertyChanged(e);
			if (e.Property == System.Windows.Controls.Panel.BackgroundProperty && e.NewValue != null)
			{
				Revealed?.Invoke();
			}
		}
	}

	private sealed class GalleryTile
	{
		public readonly WidgetTiles Tile;

		public readonly Grid Root;

		public readonly RevealProxy Proxy = new RevealProxy();

		private readonly Border _hover;

		private readonly Border _well;

		private readonly System.Windows.Controls.Image _image;

		private readonly Border _ring;

		private readonly Border _badge;

		private readonly FrameworkElement _check;

		private readonly FrameworkElement _plus;

		private readonly string _description;

		private readonly Grid _preview;

		private bool _added;

		private bool _full;

		public GalleryTile(WidgetTiles tile, Action<WidgetTiles> toggle)
		{
			Tile = tile;
			(string Name, string Description) text = WidgetText(tile);
			_description = text.Description;
			Root = new Grid
			{
				Height = GalleryTileHeight,
				Background = Brushes.Transparent,
				Cursor = Cursors.Hand,
				Focusable = true,
				FocusVisualStyle = null
			};
			System.Windows.Automation.AutomationProperties.SetName(Root, text.Name);
			ToolTipService.SetInitialShowDelay(Root, 600);
			_hover = new Border
			{
				Width = GalleryTileWidth,
				CornerRadius = new CornerRadius(Look.CardRadius),
				Background = Brushes.Transparent,
				BorderBrush = Brushes.Transparent,
				BorderThickness = new Thickness(2.0)
			};
			Root.Children.Add(_hover);
			_well = new Border
			{
				CornerRadius = new CornerRadius(Look.CardRadius),
				Background = Brushes.Black
			};
			_image = new System.Windows.Controls.Image
			{
				Width = PreviewTileWidth,
				Stretch = Stretch.Fill,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			};
			RenderOptions.SetBitmapScalingMode(_image, BitmapScalingMode.HighQuality);
			FrameworkElement glyph = WidgetGlyph(tile, 22.0, Look.TextTertiary);
			glyph.HorizontalAlignment = HorizontalAlignment.Center;
			glyph.VerticalAlignment = VerticalAlignment.Center;
			_ring = new Border
			{
				CornerRadius = new CornerRadius(Look.CardRadius + 4.0),
				BorderBrush = Look.Accent,
				BorderThickness = new Thickness(2.0),
				Margin = new Thickness(-4.0),
				Visibility = Visibility.Hidden,
				IsHitTestVisible = false
			};
			_check = WidgetGlyph(LucideIcon.Check, 12.0, Look.OnAccent);
			_plus = WidgetGlyph(LucideIcon.Plus, 12.0, Look.ContentBackground);
			_badge = new Border
			{
				Width = 20.0,
				Height = 20.0,
				CornerRadius = new CornerRadius(10.0),
				HorizontalAlignment = HorizontalAlignment.Left,
				VerticalAlignment = VerticalAlignment.Top,
				// Inside the preview's corner, not hanging off it.
				Margin = new Thickness(6.0, 6.0, 0.0, 0.0),
				Visibility = Visibility.Hidden,
				IsHitTestVisible = false,
				Child = new Grid
				{
					Children =
					{
						(UIElement)_check,
						(UIElement)_plus
					}
				}
			};
			Grid preview = new Grid
			{
				Width = PreviewWidth,
				Height = PreviewHeight,
				Children =
				{
					(UIElement)_well,
					(UIElement)glyph,
					(UIElement)_image,
					(UIElement)_ring,
					(UIElement)_badge
				}
			};
			_preview = preview;
			_image.Tag = glyph;
			TextBlock name = new TextBlock
			{
				Text = text.Name,
				TextAlignment = TextAlignment.Center,
				TextTrimming = TextTrimming.CharacterEllipsis,
				MaxWidth = GalleryTileWidth - 16.0,
				Margin = new Thickness(0.0, 10.0, 0.0, 0.0)
			};
			Look.Text(name, Look.ControlTextSize, FontWeights.Normal, Look.TextPrimary, 18.0);
			StackPanel stack = new StackPanel
			{
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Top,
				Margin = new Thickness(0.0, 12.0, 0.0, 0.0),
				Children =
				{
					(UIElement)preview,
					(UIElement)name
				}
			};
			Root.Children.Add(stack);
			Root.Children.Add(Proxy);
			Root.MouseEnter += delegate
			{
				Paint();
			};
			Root.MouseLeave += delegate
			{
				Paint();
			};
			Root.MouseLeftButtonUp += delegate(object _, MouseButtonEventArgs e)
			{
				e.Handled = true;
				toggle(Tile);
			};
			Root.KeyDown += delegate(object _, KeyEventArgs e)
			{
				if (e.Key == Key.Space || e.Key == Key.Return)
				{
					e.Handled = true;
					toggle(Tile);
				}
			};
			Root.GotKeyboardFocus += delegate
			{
				Paint();
			};
			Root.LostKeyboardFocus += delegate
			{
				Paint();
			};
		}

		public void Sync(bool added, bool full)
		{
			_added = added;
			_full = full;
			Paint();
		}

		public void Show(BitmapSource? picture, double height, Brush well)
		{
			_well.Background = well;
			_image.Height = height;
			_image.Source = picture;
			if (_image.Tag is FrameworkElement glyph)
			{
				glyph.Visibility = ((picture == null) ? Visibility.Visible : Visibility.Collapsed);
			}
		}

		private void Paint()
		{
			bool over = Root.IsMouseOver;
			bool blocked = !_added && _full;
			_hover.Background = ((over && !blocked) ? Look.RowHover : Brushes.Transparent);
			_hover.BorderBrush = (Root.IsKeyboardFocused ? Look.FocusRing : Brushes.Transparent);
			_ring.Visibility = ((!_added) ? Visibility.Hidden : Visibility.Visible);
			// With the island full, a widget not on it can't be added: its preview steps back, but its
			// name stays in primary text, so it never reads as switched off.
			_preview.Opacity = (blocked ? 0.6 : 1.0);
			Root.Cursor = (blocked ? Cursors.Arrow : Cursors.Hand);
			if (_added)
			{
				_badge.Visibility = Visibility.Visible;
				_badge.Background = Look.Accent;
				_check.Visibility = Visibility.Visible;
				_plus.Visibility = Visibility.Collapsed;
			}
			else if ((over || Root.IsKeyboardFocused) && !blocked)
			{
				_badge.Visibility = Visibility.Visible;
				_badge.Background = Look.TextPrimary;
				_check.Visibility = Visibility.Collapsed;
				_plus.Visibility = Visibility.Visible;
			}
			else
			{
				_badge.Visibility = Visibility.Hidden;
			}
			string state = (_added ? Loc.T("On the island. Click to take it off.") : (blocked ? Loc.T("The island holds {0} widgets. Take one off to add this one.", WidgetChoice.MaxTiles) : Loc.T("Click to add it to the island.")));
			Root.ToolTip = new TextBlock
			{
				Text = ((_description.Length > 0) ? (_description + "\n" + state) : state),
				TextWrapping = TextWrapping.Wrap,
				MaxWidth = 280.0
			};
		}
	}

	// The day clock's colour: a few swatches and "Other…", which opens the colour wheel in a popover.
	private sealed class ClockSwatches
	{
		private static readonly string[] Presets = new string[7] { "white", "red", "orange", "yellow", "green", "blue", "purple" };

		public readonly StackPanel Root = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center
		};

		private readonly Action<string> _apply;

		private string _current;

		public ClockSwatches(string current, Action<string> apply)
		{
			_current = DayClock.ParseColour(current);
			_apply = apply;
			Fill();
		}

		private void Fill()
		{
			Root.Children.Clear();
			foreach (string key in Presets)
			{
				string name = DayClock.Colours.First<(string, string, string)>(((string Key, string Name, string Hex) c) => c.Key == key).Item2;
				Root.Children.Add(Swatch(new SolidColorBrush(Hex(DayClock.HexOf(key) ?? "#FFFFFF")), name, key == _current, delegate
				{
					Pick(key);
				}));
			}
			if (!Presets.Contains(_current))
			{
				string hex = DayClock.HexOf(_current);
				Brush fill = ((hex != null) ? new SolidColorBrush(Hex(hex)) : Look.Accent);
				string label = DayClock.Colours.FirstOrDefault<(string, string, string)>(((string Key, string Name, string Hex) c) => c.Key == _current).Item2 ?? hex ?? _current;
				Root.Children.Add(Swatch(fill, label, selected: true, delegate
				{
				}));
			}
			FrameworkElement other = null;
			other = Swatch(Rainbow(), "Other…", selected: false, delegate
			{
				Popover(other);
			});
			Root.Children.Add(other);
			if (Root.Children[Root.Children.Count - 1] is FrameworkElement last)
			{
				last.Margin = new Thickness(0.0);
			}
		}

		private void Pick(string key)
		{
			if (!(key == _current))
			{
				_current = key;
				_apply(key);
				Fill();
			}
		}

		private void Popover(FrameworkElement anchor)
		{
			string start = DayClock.HexOf(_current) ?? "#0A84FF";
			ContentControl wheel = new ContentControl
			{
				Focusable = false
			};
			TextBox hex = DarkTextBox(start, 148.0);
			hex.Margin = new Thickness(0.0, 10.0, 0.0, 0.0);
			bool syncing = false;
			string picked = start;
			Popup popup = new Popup
			{
				PlacementTarget = anchor,
				Placement = PlacementMode.Bottom,
				HorizontalOffset = -78.0,
				VerticalOffset = 6.0,
				StaysOpen = false,
				AllowsTransparency = true,
				PopupAnimation = PopupAnimation.Fade,
				Child = new Border
				{
					Background = Look.ContentBackground,
					BorderBrush = Look.PanelEdge,
					BorderThickness = new Thickness(1.0),
					CornerRadius = new CornerRadius(Look.CardRadius),
					Padding = new Thickness(14.0),
					Child = new StackPanel
					{
						Children =
						{
							(UIElement)wheel,
							(UIElement)hex
						}
					}
				}
			};
			Wheel(start);
			hex.KeyDown += delegate(object _, KeyEventArgs e)
			{
				if (e.Key == Key.Return)
				{
					e.Handled = true;
					Typed();
				}
				else if (e.Key == Key.Escape)
				{
					e.Handled = true;
					popup.IsOpen = false;
				}
			};
			hex.LostKeyboardFocus += delegate
			{
				Typed();
			};
			popup.Closed += delegate
			{
				if (string.Equals(picked, start, StringComparison.OrdinalIgnoreCase))
				{
					return;
				}
				string key = DayClock.ParseColour(picked);
				_current = Presets.FirstOrDefault((string p) => string.Equals(DayClock.HexOf(p), key, StringComparison.OrdinalIgnoreCase)) ?? key;
				Fill();
			};
			popup.IsOpen = true;
			void Typed()
			{
				string text = hex.Text.Trim();
				string colour = DayClock.ParseColour(text);
				if (colour.StartsWith('#') && !string.Equals(colour, DayClock.ParseColour(picked), StringComparison.OrdinalIgnoreCase))
				{
					picked = colour;
					_apply(colour);
					Wheel(colour);
				}
			}
			void Wheel(string from)
			{
				ColourPicker picker = new ColourPicker(from, Look.TextPrimary, Look.Font, delegate(string value)
				{
					picked = value;
					_apply(value);
					if (!syncing)
					{
						syncing = true;
						hex.Text = value;
						syncing = false;
					}
				});
				// The wheel writes its colour as text; the field under it says the same and can be typed in.
				foreach (UIElement child in picker.Children)
				{
					if (child is TextBlock)
					{
						child.Visibility = Visibility.Collapsed;
					}
				}
				wheel.Content = picker;
			}
		}

		// The same swatch as the accent row (SwatchTemplate): a 16 px circle, 8 px apart, the chosen one
		// with a 2 px ring 2 px out; the keyboard focus ring sits outside that.
		private static FrameworkElement Swatch(Brush fill, string name, bool selected, Action pick)
		{
			Ellipse ring = new Ellipse
			{
				Width = SwatchBox + 4.0,
				Height = SwatchBox + 4.0,
				Margin = new Thickness(-2.0),
				Stroke = Look.FocusRing,
				StrokeThickness = 2.0,
				Visibility = Visibility.Hidden
			};
			Ellipse face = new Ellipse
			{
				Width = Look.SwatchSize,
				Height = Look.SwatchSize,
				Fill = fill,
				Stroke = Look.SwatchRing,
				StrokeThickness = 1.0
			};
			Ellipse dot = new Ellipse
			{
				Width = SwatchBox,
				Height = SwatchBox,
				Stroke = ((fill is SolidColorBrush { Color: var c }) ? SwatchSelection(c) : Look.TextPrimary),
				StrokeThickness = Look.SwatchRingWidth,
				Visibility = ((!selected) ? Visibility.Hidden : Visibility.Visible)
			};
			Grid swatch = new Grid
			{
				Width = SwatchBox,
				Height = SwatchBox,
				Background = Brushes.Transparent,
				Cursor = Cursors.Hand,
				Focusable = true,
				FocusVisualStyle = null,
				ToolTip = Loc.T(name),
				Children =
				{
					(UIElement)ring,
					(UIElement)dot,
					(UIElement)face
				}
			};
			System.Windows.Automation.AutomationProperties.SetName(swatch, Loc.T(name));
			swatch.MouseEnter += delegate
			{
				face.Stroke = Look.TextTertiary;
			};
			swatch.MouseLeave += delegate
			{
				face.Stroke = Look.SwatchRing;
			};
			swatch.MouseLeftButtonUp += delegate(object _, MouseButtonEventArgs e)
			{
				e.Handled = true;
				pick();
			};
			swatch.KeyDown += delegate(object _, KeyEventArgs e)
			{
				if (e.Key == Key.Space || e.Key == Key.Return)
				{
					e.Handled = true;
					pick();
				}
			};
			swatch.GotKeyboardFocus += delegate
			{
				ring.Visibility = Visibility.Visible;
			};
			swatch.LostKeyboardFocus += delegate
			{
				ring.Visibility = Visibility.Hidden;
			};
			return swatch;
		}

		// A colour wheel in a 20 px circle: twelve hues around the centre.
		private static Brush Rainbow()
		{
			DrawingGroup group = new DrawingGroup();
			for (int i = 0; i < 12; i++)
			{
				double from = ((double)i * 30.0 - 90.0) * Math.PI / 180.0;
				double to = ((double)(i + 1) * 30.0 - 89.5) * Math.PI / 180.0;
				PathFigure figure = new PathFigure
				{
					StartPoint = new Point(10.0, 10.0),
					IsClosed = true
				};
				figure.Segments.Add(new LineSegment(new Point(10.0 + 10.0 * Math.Cos(from), 10.0 + 10.0 * Math.Sin(from)), isStroked: false));
				figure.Segments.Add(new ArcSegment(new Point(10.0 + 10.0 * Math.Cos(to), 10.0 + 10.0 * Math.Sin(to)), new Size(10.0, 10.0), 0.0, isLargeArc: false, SweepDirection.Clockwise, isStroked: false));
				group.Children.Add(new GeometryDrawing(new SolidColorBrush(Hue((double)i * 30.0)), null, new PathGeometry
				{
					Figures = { figure }
				}));
			}
			DrawingBrush brush = new DrawingBrush(group)
			{
				Stretch = Stretch.Fill
			};
			brush.Freeze();
			return brush;
		}

		private static Color Hue(double degrees)
		{
			double h = degrees / 60.0;
			double x = 1.0 - Math.Abs(h % 2.0 - 1.0);
			(double, double, double) rgb = ((int)h switch
			{
				0 => (1.0, x, 0.0),
				1 => (x, 1.0, 0.0),
				2 => (0.0, 1.0, x),
				3 => (0.0, x, 1.0),
				4 => (x, 0.0, 1.0),
				_ => (1.0, 0.0, x),
			});
			// Soften towards white a little, as macOS's own wheel swatch does.
			return Color.FromRgb((byte)(255.0 * (0.2 + 0.8 * rgb.Item1)), (byte)(255.0 * (0.2 + 0.8 * rgb.Item2)), (byte)(255.0 * (0.2 + 0.8 * rgb.Item3)));
		}

		private static Color Hex(string hex)
		{
			try
			{
				return (Color)ColorConverter.ConvertFromString(hex);
			}
			catch (FormatException)
			{
				return Colors.White;
			}
		}
	}

	// Three short bars: the handle a row is dragged by.
	private static FrameworkElement Grip()
	{
		StackPanel bars = new StackPanel
		{
			Width = 12.0,
			VerticalAlignment = VerticalAlignment.Center,
			Cursor = Cursors.SizeNS
		};
		for (int i = 0; i < 3; i++)
		{
			bars.Children.Add(new Rectangle
			{
				Height = 1.5,
				RadiusX = 0.75,
				RadiusY = 0.75,
				Fill = Look.TextTertiary,
				Margin = new Thickness(0.0, (i == 0) ? 0.0 : 2.5, 0.0, 0.0)
			});
		}
		return bars;
	}

	// The widget's glyph, white on a small coloured tile, as Sequoia draws list icons.
	private static FrameworkElement WidgetBadge(WidgetTiles tile, double size)
	{
		FrameworkElement glyph = WidgetGlyph(WidgetIcon(tile), Math.Round(size * 0.65), Brushes.White);
		glyph.HorizontalAlignment = HorizontalAlignment.Center;
		glyph.VerticalAlignment = VerticalAlignment.Center;
		SolidColorBrush fill = new SolidColorBrush(WidgetColour(tile));
		fill.Freeze();
		return new Border
		{
			Width = size,
			Height = size,
			CornerRadius = new CornerRadius(Look.IconTileRadius),
			Background = fill,
			VerticalAlignment = VerticalAlignment.Center,
			Child = glyph
		};
	}

	private static FrameworkElement WidgetGlyph(WidgetTiles tile, double size, Brush brush)
	{
		return WidgetGlyph(WidgetIcon(tile), size, brush);
	}

	private static FrameworkElement WidgetGlyph(LucideIcon icon, double size, Brush brush)
	{
		return new Rectangle
		{
			Width = size,
			Height = size,
			Fill = brush,
			OpacityMask = new ImageBrush(IconMask(icon, size)),
			SnapsToDevicePixels = true,
			IsHitTestVisible = false
		};
	}

	// Sequoia's system colours (the same family as the sidebar tiles in Look.TileColour).
	private static Color WidgetColour(WidgetTiles tile)
	{
		return tile switch
		{
			WidgetTiles.Date => Color.FromRgb(0xFF, 0x45, 0x3A),
			WidgetTiles.Timer => Color.FromRgb(0xFF, 0x9F, 0x0A),
			WidgetTiles.Weather => Color.FromRgb(0x32, 0xAD, 0xE6),
			WidgetTiles.Stats => Color.FromRgb(0x30, 0xD1, 0x58),
			WidgetTiles.Clock => Color.FromRgb(0x8E, 0x8E, 0x93),
			WidgetTiles.Todo => Color.FromRgb(0x0A, 0x84, 0xFF),
			WidgetTiles.Photos => Color.FromRgb(0xFF, 0x37, 0x5F),
			WidgetTiles.Battery => Color.FromRgb(0x30, 0xD1, 0x58),
			WidgetTiles.DayClock => Color.FromRgb(0x5E, 0x5C, 0xE6),
			WidgetTiles.Note => Color.FromRgb(0xFF, 0x9F, 0x0A),
			WidgetTiles.Countdown => Color.FromRgb(0xBF, 0x5A, 0xF2),
			WidgetTiles.Calculator => Color.FromRgb(0x63, 0x63, 0x66),
			WidgetTiles.Currency => Color.FromRgb(0x30, 0xD1, 0x58),
			WidgetTiles.Website => Color.FromRgb(0x0A, 0x84, 0xFF),
			WidgetTiles.Ping => Color.FromRgb(0x64, 0xD2, 0xFF),
			WidgetTiles.PlayTime => Color.FromRgb(0xFF, 0x45, 0x3A),
			WidgetTiles.ScreenTime => Color.FromRgb(0x5E, 0x5C, 0xE6),
			WidgetTiles.Air => Color.FromRgb(0x64, 0xD2, 0xFF),
			WidgetTiles.Sun => Color.FromRgb(0xFF, 0x9F, 0x0A),
			WidgetTiles.Progress => Color.FromRgb(0x30, 0xB0, 0xC7),
			_ => Color.FromRgb(0x8E, 0x8E, 0x93),
		};
	}

	// A round "−": takes a row off. Red on hover, as macOS's delete buttons are.
	private static Button MinusButton(string name, Action onClick)
	{
		Rectangle bar = new Rectangle
		{
			Width = 8.0,
			Height = 1.5,
			Fill = Look.TextSecondary,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		Ellipse face = new Ellipse
		{
			Fill = Look.ControlFill
		};
		Ellipse ring = new Ellipse
		{
			Stroke = Look.FocusRing,
			StrokeThickness = 3.0,
			Margin = new Thickness(-3.0),
			Visibility = Visibility.Hidden
		};
		// The 20 px disc sits in a 24 px target (WCAG 2.5.8); the negative margin keeps the row's layout.
		Button button = new Button
		{
			Width = 24.0,
			Height = 24.0,
			Margin = new Thickness(-2.0),
			Cursor = Cursors.Hand,
			VerticalAlignment = VerticalAlignment.Center,
			ToolTip = Loc.T(name),
			Background = Brushes.Transparent,
			Template = BareButtonTemplate(),
			HorizontalContentAlignment = HorizontalAlignment.Center,
			VerticalContentAlignment = VerticalAlignment.Center,
			FocusVisualStyle = null,
			Content = new Grid
			{
				Width = 20.0,
				Height = 20.0,
				Children =
				{
					(UIElement)ring,
					(UIElement)face,
					(UIElement)bar
				}
			}
		};
		System.Windows.Automation.AutomationProperties.SetName(button, Loc.T(name));
		button.MouseEnter += delegate
		{
			face.Fill = Look.Red;
			bar.Fill = Brushes.White;
		};
		button.MouseLeave += delegate
		{
			face.Fill = Look.ControlFill;
			bar.Fill = Look.TextSecondary;
		};
		button.GotKeyboardFocus += delegate
		{
			ring.Visibility = Visibility.Visible;
		};
		button.LostKeyboardFocus += delegate
		{
			ring.Visibility = Visibility.Hidden;
		};
		button.Click += delegate
		{
			onClick();
		};
		return button;
	}
}
