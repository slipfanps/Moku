using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Microsoft.Win32;
using Moku.Core.Activities;
using Moku.Core.Agents;
using Moku.Core.Integrations;
using Moku.Core.Media;
using Moku.Core.Rules;
using Moku.Core.Widgets;
using Moku.Localization;
using Moku.Scene;
using Moku.Services;
using SkiaSharp;

namespace Moku.Configuration;

// Page-level pieces of the settings window, after macOS Sequoia's System Settings: list tables with
// + and − under the rows, shortcut recorders, launcher slot tiles, status rows and code cards.
// Everything here saves the moment it changes; none of it has a Save button.
internal static partial class SettingsWindow
{
	// ---- Text and icons ----------------------------------------------------------------------

	private static TextBlock LookText(string text, double size, FontWeight weight, Brush brush, double lineHeight, bool trim = true)
	{
		TextBlock block = new TextBlock
		{
			Text = text,
			VerticalAlignment = VerticalAlignment.Center,
			TextWrapping = (trim ? TextWrapping.NoWrap : TextWrapping.Wrap),
			TextTrimming = (trim ? TextTrimming.CharacterEllipsis : TextTrimming.None)
		};
		Look.Text(block, size, weight, brush, lineHeight);
		return block;
	}

	// A Lucide icon in a fixed colour (Icon() alone takes its colour from the enclosing control).
	private static FrameworkElement TintedIcon(LucideIcon icon, double size, Brush fill)
	{
		FrameworkElement element = Icon(icon, size);
		if (element is Shape shape)
		{
			shape.Fill = fill;
		}
		element.VerticalAlignment = VerticalAlignment.Center;
		return element;
	}

	// A footer under a card: secondary text, lined up with the row text, 6 px below the card.
	private static TextBlock PageNote(string english)
	{
		TextBlock block = LookText(Loc.T(english), Look.CaptionSize, FontWeights.Normal, Look.TextSecondary, 16.0, trim: false);
		block.Margin = new Thickness(Look.CardPaddingX, Look.CardToFooter, Look.CardPaddingX, 0.0);
		return block;
	}

	// Notes an element that depends on a switch, and passes it on (for rows built inline).
	private static T Tracked<T>(List<FrameworkElement> into, T element) where T : FrameworkElement
	{
		into.Add(element);
		return element;
	}

	// Shows or hides a whole card (with its group title) and the footers that go with it.
	private static void AppliesBlock(bool on, FrameworkElement card, params FrameworkElement[] notes)
	{
		Applies(card, on);
		foreach (FrameworkElement note in notes)
		{
			note.Visibility = (on ? Visibility.Visible : Visibility.Collapsed);
		}
	}

	private static FrameworkElement AppGlyph(ImageSource? icon)
	{
		if (icon == null)
		{
			return TintedIcon(LucideIcon.AppWindow, 14.0, Look.TextSecondary);
		}
		return new System.Windows.Controls.Image
		{
			Source = icon,
			Width = 16.0,
			Height = 16.0,
			VerticalAlignment = VerticalAlignment.Center
		};
	}

	private static bool InsideControl(DependencyObject? from, DependencyObject stop)
	{
		DependencyObject? node = from;
		while (node != null && node != stop)
		{
			if (node is Control)
			{
				return true;
			}
			node = ((node is Visual) ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node));
		}
		return false;
	}

	// ---- List tables -------------------------------------------------------------------------

	// A macOS list table: 28 px rows in a card, then a hairline and the + and − buttons. Click a row to
	// pick it; − or Delete removes the picked row. A short note can sit beside the buttons.
	private sealed class ListTable
	{
		private readonly StackPanel _rows = new StackPanel();

		private readonly List<Border> _items = new List<Border>();

		private readonly TextBlock _empty;

		private readonly StackPanel _body;

		private string _defaultNote;

		public Border Card { get; }

		public Button AddButton { get; }

		public Button RemoveButton { get; }

		public TextBlock Note { get; }

		// Inline editors (a name or link field) and detail panels, inside the card under the rows.
		public StackPanel Below { get; } = new StackPanel();

		public int Selected { get; private set; } = -1;

		public int Count => _items.Count;

		public Action? Add { get; set; }

		public Action<int>? Remove { get; set; }

		// card: false leaves out the card, for a list that sits inside a card someone else made.
		public ListTable(string empty, string note = "", bool card = true)
		{
			_empty = LookText(Loc.T(empty), Look.ControlTextSize, FontWeights.Normal, Look.TextTertiary, 18.0);
			_empty.HorizontalAlignment = HorizontalAlignment.Center;
			_empty.Margin = new Thickness(0.0, 15.0, 0.0, 15.0);
			_body = new StackPanel
			{
				Margin = new Thickness(0.0, 4.0, 0.0, 4.0),
				Focusable = true,
				FocusVisualStyle = null,
				Background = Brushes.Transparent
			};
			_body.Children.Add(_rows);
			_body.Children.Add(_empty);
			_body.Children.Add(Below);
			_body.KeyDown += delegate(object _, KeyEventArgs e)
			{
				if (e.OriginalSource != _body)
				{
					return;
				}
				if ((e.Key == Key.Delete || e.Key == Key.Back) && Selected >= 0)
				{
					e.Handled = true;
					Remove?.Invoke(Selected);
				}
				else if (e.Key == Key.Down && _items.Count > 0)
				{
					e.Handled = true;
					Select(Math.Min(_items.Count - 1, Selected + 1));
				}
				else if (e.Key == Key.Up && _items.Count > 0)
				{
					e.Handled = true;
					Select(Math.Max(0, Selected - 1));
				}
			};
			AddButton = BarButton(LucideIcon.Plus, "Add");
			AddButton.Click += delegate
			{
				Add?.Invoke();
			};
			RemoveButton = BarButton(LucideIcon.Minus, "Remove");
			RemoveButton.IsEnabled = false;
			RemoveButton.Click += delegate
			{
				if (Selected >= 0)
				{
					Remove?.Invoke(Selected);
				}
			};
			_defaultNote = ((note.Length > 0) ? Loc.T(note) : "");
			Note = LookText(_defaultNote, Look.CaptionSize, FontWeights.Normal, Look.TextSecondary, 16.0, trim: false);
			Note.Margin = new Thickness(10.0, 6.0, 0.0, 6.0);
			Grid bar = new Grid
			{
				MinHeight = 30.0,
				Margin = new Thickness(-6.0, 0.0, 0.0, 0.0)
			};
			bar.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
			bar.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
			bar.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(1.0, GridUnitType.Star)
			});
			bar.Children.Add(AddButton);
			Grid.SetColumn(RemoveButton, 1);
			bar.Children.Add(RemoveButton);
			Grid.SetColumn(Note, 2);
			bar.Children.Add(Note);
			Card = (card ? Group(_body, bar) : new Border
			{
				Child = new StackPanel
				{
					Children =
					{
						(UIElement)_body,
						(UIElement)new Border
						{
							Height = 1.0,
							Background = Look.Separator,
							SnapsToDevicePixels = true
						},
						(UIElement)bar
					}
				}
			});
		}

		public void SetDefaultNote(string english)
		{
			bool showingDefault = Note.Text == _defaultNote;
			_defaultNote = ((english.Length > 0) ? Loc.T(english) : "");
			if (showingDefault)
			{
				ShowNote("");
			}
		}

		// A message beside + and − (red for a problem); empty brings back the table's own note.
		public void ShowNote(string text, bool error = false)
		{
			Note.Text = ((text.Length > 0) ? text : _defaultNote);
			Note.Foreground = (error ? Look.Red : Look.TextSecondary);
		}

		public void SetRows(IReadOnlyList<FrameworkElement> rows, int select = -1)
		{
			_rows.Children.Clear();
			_items.Clear();
			for (int i = 0; i < rows.Count; i++)
			{
				int index = i;
				Border item = new Border
				{
					MinHeight = 28.0,
					CornerRadius = new CornerRadius(5.0),
					Padding = new Thickness(6.0, 0.0, 6.0, 0.0),
					Margin = new Thickness(-6.0, 0.0, -6.0, 0.0),
					Background = Brushes.Transparent,
					Child = rows[i]
				};
				item.MouseEnter += delegate
				{
					Paint(item, index);
				};
				item.MouseLeave += delegate
				{
					Paint(item, index);
				};
				item.PreviewMouseLeftButtonDown += delegate(object _, MouseButtonEventArgs e)
				{
					Select(index);
					if (!InsideControl(e.OriginalSource as DependencyObject, item))
					{
						_body.Focus();
					}
				};
				_items.Add(item);
				_rows.Children.Add(item);
			}
			_empty.Visibility = ((rows.Count == 0) ? Visibility.Visible : Visibility.Collapsed);
			Select(Math.Min(select, rows.Count - 1));
		}

		public void Select(int index)
		{
			Selected = index;
			for (int i = 0; i < _items.Count; i++)
			{
				Paint(_items[i], i);
			}
			RemoveButton.IsEnabled = index >= 0;
		}

		private void Paint(Border item, int index)
		{
			item.Background = ((index == Selected) ? Look.Selection : (item.IsMouseOver ? Look.RowHover : Brushes.Transparent));
		}
	}

	private static Button BarButton(LucideIcon icon, string name)
	{
		// 26 × 24: the list's + and − meet the 24 px target size (WCAG 2.5.8).
		Button button = new Button
		{
			Width = 26.0,
			Height = 24.0,
			Margin = new Thickness(0.0, 0.0, 2.0, 0.0),
			Cursor = Cursors.Hand,
			Background = Brushes.Transparent,
			Foreground = Look.TextPrimary,
			VerticalAlignment = VerticalAlignment.Center,
			Template = BarButtonTemplate(),
			Content = Icon(icon, 13.0),
			ToolTip = Loc.T(name)
		};
		AutomationProperties.SetName(button, Loc.T(name));
		return button;
	}

	private static ControlTemplate BarButtonTemplate()
	{
		FrameworkElementFactory bg = new FrameworkElementFactory(typeof(Border), "bg");
		bg.SetValue(Border.CornerRadiusProperty, new CornerRadius(5.0));
		bg.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
		FrameworkElementFactory content = new FrameworkElementFactory(typeof(ContentPresenter));
		content.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
		content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
		bg.AppendChild(content);
		ControlTemplate template = new ControlTemplate(typeof(Button))
		{
			VisualTree = bg
		};
		Trigger hover = new Trigger
		{
			Property = UIElement.IsMouseOverProperty,
			Value = true
		};
		hover.Setters.Add(new Setter(Border.BackgroundProperty, Look.ControlFill, "bg"));
		template.Triggers.Add(hover);
		Trigger off = new Trigger
		{
			Property = UIElement.IsEnabledProperty,
			Value = false
		};
		off.Setters.Add(new Setter(UIElement.OpacityProperty, 0.35));
		template.Triggers.Add(off);
		return template;
	}

	// One list-table row: an optional 16 px icon, the name with a quieter detail after it, and
	// controls on the right.
	private static Grid ListRow(UIElement? lead, string title, string detail = "", UIElement? trailing = null)
	{
		Grid grid = new Grid
		{
			MinHeight = 28.0,
			Background = Brushes.Transparent
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		if (lead is FrameworkElement leading)
		{
			leading.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
			leading.VerticalAlignment = VerticalAlignment.Center;
			grid.Children.Add(leading);
		}
		TextBlock text = LookText(title, Look.ControlTextSize, FontWeights.Normal, Look.TextPrimary, 18.0);
		if (detail.Length > 0)
		{
			text.Inlines.Add(new Run("   " + detail)
			{
				Foreground = Look.TextSecondary,
				FontSize = Look.CaptionSize
			});
		}
		text.ToolTip = ((detail.Length > 0) ? (title + "\n" + detail) : title);
		Grid.SetColumn(text, 1);
		grid.Children.Add(text);
		if (trailing is FrameworkElement end)
		{
			end.Margin = new Thickness(8.0, 1.0, 0.0, 1.0);
			end.VerticalAlignment = VerticalAlignment.Center;
			Grid.SetColumn(end, 2);
			grid.Children.Add(end);
		}
		return grid;
	}

	// A field shown inside a list table while something is being added: Enter commits, Esc cancels.
	private static (StackPanel Panel, TextBox Field, TextBlock Problem) InlineField(string hint, double width)
	{
		TextBox field = DarkTextBox("", width);
		field.HorizontalAlignment = HorizontalAlignment.Left;
		TextBlock help = LookText(Loc.T(hint), Look.CaptionSize, FontWeights.Normal, Look.TextSecondary, 16.0, trim: false);
		help.Margin = new Thickness(10.0, 0.0, 0.0, 0.0);
		Grid line = new Grid();
		line.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		line.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		line.Children.Add(field);
		Grid.SetColumn(help, 1);
		line.Children.Add(help);
		TextBlock problem = LookText("", Look.CaptionSize, FontWeights.Normal, Look.Red, 16.0, trim: false);
		problem.Margin = new Thickness(0.0, 4.0, 0.0, 0.0);
		problem.Visibility = Visibility.Collapsed;
		StackPanel panel = new StackPanel
		{
			Margin = new Thickness(0.0, 6.0, 0.0, 6.0),
			Visibility = Visibility.Collapsed,
			Children =
			{
				(UIElement)line,
				(UIElement)problem
			}
		};
		return (Panel: panel, Field: field, Problem: problem);
	}

	private static void SayProblem(TextBlock problem, string text)
	{
		problem.Text = text;
		problem.Visibility = ((text.Length > 0) ? Visibility.Visible : Visibility.Collapsed);
	}

	// ---- Per-app rules (Gaming) --------------------------------------------------------------

	private static UIElement RulesList(Func<IReadOnlyList<AppRule>> current, Action<IReadOnlyList<AppRule>> apply)
	{
		ListTable table = new ListTable("No rules yet.", "The island follows the rule while that app is in front.");
		IReadOnlyList<AppRule> rules = current().Where((AppRule r) => r.Process.Length > 0).ToArray();
		bool asked = false;
		table.Add = delegate
		{
			PickRunningApp(delegate(string process)
			{
				int existing = rules.ToList().FindIndex((AppRule r) => string.Equals(r.Process, process, StringComparison.OrdinalIgnoreCase));
				if (existing >= 0)
				{
					table.Select(existing);
					table.ShowNote(Loc.T("{0} has a rule already: change it above.", NameOf(process)));
				}
				else
				{
					Save(rules.Append(new AppRule(process, AppBehaviour.Hide)).ToArray(), rules.Count);
				}
			});
		};
		table.Remove = delegate(int index)
		{
			Save(rules.Where((AppRule _, int j) => j != index).ToArray(), -1);
		};
		Fill(-1);
		IndexRow("Per-app rules", "Pick an app and what the island does while it is in front.", table.Card);
		return table.Card;
		static string NameOf(string process)
		{
			return DescribeProcess(process, _runningApps ?? Array.Empty<RunningApp>()).Name;
		}
		void Fill(int select)
		{
			IReadOnlyList<RunningApp> running = _runningApps ?? Array.Empty<RunningApp>();
			if (rules.Count > 0 && !asked)
			{
				asked = true;
				OffThread(table.Card.Dispatcher, RunningAppsWithIcons, delegate(IReadOnlyList<RunningApp> fresh)
				{
					bool changed = _runningApps == null || !fresh.SequenceEqual(_runningApps);
					_runningApps = fresh;
					if (changed)
					{
						Fill(table.Selected);
					}
				}, "Running apps");
			}
			(string, string)[] behaviours = RuleBehaviours.Select(((string Key, string Label) b) => (b.Key, Loc.T(b.Label))).ToArray();
			List<FrameworkElement> rows = new List<FrameworkElement>();
			for (int i = 0; i < rules.Count; i++)
			{
				int index = i;
				AppRule rule = rules[i];
				(string Name, ImageSource? Icon) who = DescribeProcess(rule.Process, running);
				ComboBox behaviour = DarkCombo(behaviours, rule.Behaviour.ToString(), 168.0);
				behaviour.ToolTip = Loc.T(BehaviourHint(rule.Behaviour));
				behaviour.SelectionChanged += delegate
				{
					string key = Selected(behaviour);
					if (key.Length != 0 && index < rules.Count)
					{
						AppRule changed2 = rules[index] with
						{
							Behaviour = Enum.Parse<AppBehaviour>(key)
						};
						if (!(changed2 == rules[index]))
						{
							rules = Replace(rules, index, changed2);
							apply(rules);
							behaviour.ToolTip = Loc.T(BehaviourHint(changed2.Behaviour));
							table.ShowNote("");
						}
					}
				};
				string detail = (string.Equals(who.Name, rule.Process, StringComparison.OrdinalIgnoreCase) ? "" : rule.Process);
				rows.Add(ListRow(AppGlyph(who.Icon), who.Name, detail, behaviour));
			}
			table.SetRows(rows, select);
		}
		void Save(IReadOnlyList<AppRule> next, int select)
		{
			rules = next;
			apply(next);
			table.ShowNote("");
			Fill(select);
		}
	}

	// ---- Apps that never light the sensor dot (Island) ----------------------------------------

	private static Border SensorIgnoreList(Settings state, Action<Func<Settings, Settings>> update, SettingsContext context)
	{
		IReadOnlyList<string> ignored = state.PrivacyIgnoredApps;
		ListTable table = new ListTable("No apps yet.");
		table.Add = delegate
		{
			ContextMenu menu = new ContextMenu
			{
				PlacementTarget = table.AddButton,
				Placement = PlacementMode.Bottom
			};
			IReadOnlyList<string> source;
			try
			{
				source = context.PrivacyApps?.Invoke() ?? Array.Empty<string>();
			}
			catch (Exception ex)
			{
				Log.Write("Sensor apps for Settings: " + ex.Message);
				source = Array.Empty<string>();
			}
			(string Id, string Name)[] apps = (from a in source
				where !SensorApps.IsIgnored(ignored, a)
				select (Id: a, Name: SensorAppNames.Name(a))).OrderBy<(string, string), string>(((string Id, string Name) a) => a.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
			if (apps.Length == 0)
			{
				menu.Items.Add(new MenuItem
				{
					Header = Loc.T("No app has used the microphone, camera or screen capture lately."),
					IsEnabled = false
				});
			}
			foreach (var (id, name) in apps)
			{
				string guess = SensorApps.GuessName(id);
				MenuItem item = new MenuItem
				{
					Header = (string.Equals(name, guess, StringComparison.CurrentCultureIgnoreCase) ? name : (name + "  (" + guess + ")"))
				};
				item.Click += delegate
				{
					Apply(ignored.Append(id).ToArray(), ignored.Count);
				};
				menu.Items.Add(item);
			}
			menu.IsOpen = true;
		};
		table.Remove = delegate(int index)
		{
			Apply(ignored.Where((string _, int j) => j != index).ToArray(), -1);
		};
		Fill(-1);
		IndexRow("Ignore these apps", "Rest the pointer on the dot in the open island to see which app is using the microphone, camera or screen. Apps added here never light it.", table.Card);
		return table.Card;
		void Apply(IReadOnlyList<string> next, int select)
		{
			ignored = next;
			update((Settings s) => s with
			{
				PrivacyIgnoredApps = next
			});
			Fill(select);
		}
		void Fill(int select)
		{
			List<FrameworkElement> rows = new List<FrameworkElement>();
			foreach (string app in ignored)
			{
				Grid row = ListRow(TintedIcon(LucideIcon.AppWindow, 14.0, Look.TextSecondary), SensorAppNames.Name(app));
				row.ToolTip = app;
				rows.Add(row);
			}
			table.SetRows(rows, select);
		}
	}

	// ---- Where the music card takes music from (Island) ---------------------------------------

	private static (Grid Row, TextBlock Heading, Border List) MediaSourcesList(Settings state, Action<Func<Settings, Settings>> update, SettingsContext context)
	{
		string mode = MediaSources.Mode(state.MediaSourceMode);
		IReadOnlyList<string> apps = state.MediaSourceApps;
		ListTable table = new ListTable("No apps yet.");
		TextBlock heading = Section(ModeLabel(mode));
		Grid row = SelectRow("Music from", "Which apps the music card shows. Choose your music player so videos in the browser and games never take the card over.", MediaSourceModes.Select(((string Key, string Label) m) => (m.Key, Loc.T(m.Label))).ToArray(), mode, delegate(string key)
		{
			mode = key;
			Save(apps, -1);
		});
		table.Add = delegate
		{
			ContextMenu menu = new ContextMenu
			{
				PlacementTarget = table.AddButton,
				Placement = PlacementMode.Bottom
			};
			string[] playing = (context.MediaApps?.Invoke() ?? Array.Empty<string>()).Where((string a) => !apps.Any((string c) => SameMediaApp(c, a))).OrderBy<string, string>(MediaSources.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
			if (playing.Length == 0)
			{
				menu.Items.Add(new MenuItem
				{
					Header = Loc.T("Play something in the app first: it shows here once it plays."),
					IsEnabled = false
				});
			}
			foreach (string app in playing)
			{
				string name = MediaSources.Name(app);
				MenuItem item = new MenuItem
				{
					Header = (string.Equals(name, app, StringComparison.OrdinalIgnoreCase) ? name : (name + "  (" + app + ")"))
				};
				item.Click += delegate
				{
					Save(apps.Append(app).ToArray(), apps.Count);
				};
				menu.Items.Add(item);
			}
			menu.IsOpen = true;
		};
		table.Remove = delegate(int index)
		{
			Save(apps.Where((string _, int j) => j != index).ToArray(), -1);
		};
		Fill(-1);
		return (Row: row, Heading: heading, List: table.Card);
		static string ModeLabel(string m)
		{
			return m switch
			{
				"only" => "Only these apps",
				"except" => "All but these apps",
				_ => "Every app"
			};
		}
		void Fill(int select)
		{
			heading.Text = Loc.T(ModeLabel(mode));
			table.SetDefaultNote((mode == "only") ? ((apps.Count == 0) ? "Add the apps the card may show. Until you add one, every app shows." : "The card shows music only from these apps.") : ((apps.Count == 0) ? "Add the apps the card should ignore." : "The card ignores these apps."));
			List<FrameworkElement> rows = new List<FrameworkElement>();
			foreach (string app in apps)
			{
				Grid line = ListRow(TintedIcon(LucideIcon.Music, 14.0, Look.TextSecondary), MediaSources.Name(app));
				line.ToolTip = app;
				rows.Add(line);
			}
			table.SetRows(rows, select);
			Applies(table.Card, mode != "all");
		}
		void Save(IReadOnlyList<string> next, int select)
		{
			apps = next;
			string sendingMode = mode;
			update((Settings s) => s with
			{
				MediaSourceMode = sendingMode,
				MediaSourceApps = next
			});
			Fill(select);
		}
	}

	// ---- Your own agents (AI agents) ----------------------------------------------------------

	private static void AddCustomAgentsList(StackPanel page, Settings state, Action<Func<Settings, Settings>> update, Action turnOn)
	{
		page.Children.Add(Section("Your own agents"));
		IReadOnlyList<string> names = state.CustomAgents;
		int port = state.NotifyPort;
		string? opened = null;
		ListTable table = new ListTable("None yet.");
		(StackPanel adder, TextBox field, TextBlock problem) = InlineField("The name it shows under on the island.", Look.FieldWidth);
		field.MaxLength = 24;
		StackPanel setupHost = new StackPanel();
		table.Below.Children.Add(adder);
		table.Below.Children.Add(setupHost);
		table.Add = delegate
		{
			adder.Visibility = Visibility.Visible;
			field.Focus();
		};
		field.TextChanged += delegate
		{
			SayProblem(problem, "");
		};
		field.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Return)
			{
				Add();
			}
			else if (e.Key == Key.Escape)
			{
				Close();
			}
		};
		field.LostKeyboardFocus += delegate
		{
			if (field.Text.Trim().Length == 0)
			{
				Close();
			}
		};
		table.Remove = delegate(int index)
		{
			string gone = names[index];
			names = names.Where((string _, int j) => j != index).ToArray();
			if (opened == gone)
			{
				opened = null;
			}
			Save();
			Fill(-1);
		};
		Fill(-1);
		page.Children.Add(table.Card);
		page.Children.Add(PageNote("A harness or a script of your own: add it by name, paste its lines into it, and it shows on the island like Claude Code does. Only the names here are heard."));
		void Add()
		{
			string text = field.Text.Trim();
			if (text.Length != 0)
			{
				string why = ((!CustomAgents.IsValidName(text)) ? Loc.T("Up to {0} letters, digits, spaces, dots and dashes.", 24) : ((CustomAgents.Find(names, text) != null) ? Loc.T("There is one by that name already.") : ((names.Count >= 8) ? Loc.T("{0} is the most.", 8) : "")));
				SayProblem(problem, why);
				if (why.Length <= 0)
				{
					names = names.Append(text).ToArray();
					Save();
					turnOn();
					opened = text;
					field.Text = "";
					adder.Visibility = Visibility.Collapsed;
					Fill(names.Count - 1);
				}
			}
		}
		void Close()
		{
			field.Text = "";
			SayProblem(problem, "");
			adder.Visibility = Visibility.Collapsed;
		}
		void Fill(int select)
		{
			List<FrameworkElement> rows = new List<FrameworkElement>();
			foreach (string name in names)
			{
				Button test = SmallButton("Test", delegate
				{
					turnOn();
					table.ShowNote(Loc.T("Look at the island…"));
					SendTest(name, port, table.Note);
				});
				Button setup = SmallButton((opened == name) ? "Hide setup" : "Setup", delegate
				{
					opened = ((opened == name) ? null : name);
					Fill(table.Selected);
				});
				setup.Margin = new Thickness(Look.ButtonGap, 0.0, 0.0, 0.0);
				StackPanel buttons = new StackPanel
				{
					Orientation = Orientation.Horizontal,
					Children =
					{
						(UIElement)test,
						(UIElement)setup
					}
				};
				Grid line = ListRow(TintedIcon(LucideIcon.Terminal, 14.0, Look.TextSecondary), name, "", buttons);
				line.ToolTip = Loc.T("Reports to {0}", CustomAgents.ReportUrl(name, port));
				rows.Add(line);
			}
			setupHost.Children.Clear();
			if (opened != null && names.Contains(opened))
			{
				StackPanel panel = CustomAgentSetupPanel(opened, port);
				panel.Margin = new Thickness(0.0, 8.0, 0.0, 8.0);
				setupHost.Children.Add(panel);
			}
			table.SetRows(rows, select);
		}
		void Save()
		{
			IReadOnlyList<string> sending = names;
			update((Settings s) => s with
			{
				CustomAgents = sending
			});
		}
	}

	// ---- Agent connection rows (AI agents) ----------------------------------------------------

	// The agent's name, its connection as a dot and a word under it, and one button in a fixed column
	// on the right. What Connect writes, and where, shows on hover.
	private static Grid AgentStatusRow(AgentKind agent, string title, string description, int port, Action turnOn)
	{
		Ellipse dot = new Ellipse
		{
			Width = 6.0,
			Height = 6.0,
			Fill = Look.TextTertiary,
			Margin = new Thickness(0.0, 0.0, 6.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		TextBlock status = LookText(Loc.T("Checking…"), Look.SubtitleSize, FontWeights.Normal, Look.TextSecondary, 16.0);
		StackPanel subtitle = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 2.0, 0.0, 0.0),
			Children =
			{
				(UIElement)dot,
				(UIElement)status
			}
		};
		StackPanel text = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center,
			Background = Brushes.Transparent,
			Children =
			{
				(UIElement)LookText(title, Look.RowLabelSize, FontWeights.Normal, Look.TextPrimary, 20.0),
				(UIElement)subtitle
			}
		};
		text.ToolTip = new TextBlock
		{
			Text = Loc.T(description) + "\n" + AgentHooks.ConfigFile(agent),
			TextWrapping = TextWrapping.Wrap,
			MaxWidth = 360.0
		};
		ToolTipService.SetInitialShowDelay(text, 450);
		// Stays until the pointer leaves or Ctrl dismisses it (WCAG 1.4.13: persistent).
		ToolTipService.SetShowDuration(text, int.MaxValue);
		Button button = null;
		button = SmallButton("Connect", delegate
		{
			button.IsEnabled = false;
			OffThread(status.Dispatcher, delegate
			{
				bool was = AgentHooks.Connected(agent);
				(bool Ok, string Message) result = (was ? AgentHooks.Disconnect(agent) : AgentHooks.Connect(agent, port));
				return (Connected: was, Ok: result.Ok, Message: result.Message, Now: AgentHooks.Connected(agent), Present: AgentHooks.Present(agent));
			}, delegate((bool Connected, bool Ok, string Message, bool Now, bool Present) done)
			{
				Show(done.Now, done.Present);
				if (!done.Ok)
				{
					status.Text = Loc.T(done.Message);
					status.Foreground = Look.Red;
				}
				else if (!done.Connected)
				{
					turnOn();
					if (agent == AgentKind.Codex)
					{
						Ask("One more step in Codex", "Codex only runs hooks you have trusted.\n\n1. Open Codex, or start a new session.\n2. When it says \"Hooks need review\", choose \"Trust all and continue\". Missed it? Type /hooks in Codex and press T.\n3. Give Codex a task: the island shows what it is doing.\n\nCodex asks again whenever Moku's hooks change, for example after an update.", "Got it", "");
					}
				}
			}, "Agent hooks", delegate
			{
				button.IsEnabled = true;
			});
		});
		button.MinWidth = 104.0;
		button.HorizontalAlignment = HorizontalAlignment.Right;
		button.IsEnabled = false;
		OffThread(status.Dispatcher, () => (Connected: AgentHooks.Connected(agent), Present: AgentHooks.Present(agent)), delegate((bool Connected, bool Present) found)
		{
			Show(found.Connected, found.Present);
		}, "Agent hooks", delegate
		{
			button.IsEnabled = true;
		});
		Grid grid = new Grid
		{
			Margin = new Thickness(0.0, Look.RowPaddingY, 0.0, Look.RowPaddingY),
			MinHeight = Look.RowMinHeightWithSubtitle - 2.0 * Look.RowPaddingY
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
		grid.Children.Add(text);
		Grid.SetColumn(button, 2);
		grid.Children.Add(button);
		IndexRow(title, description, grid);
		return grid;
		void Show(bool connected, bool present)
		{
			button.Content = Loc.T(connected ? "Disconnect" : "Connect");
			button.IsEnabled = true;
			dot.Fill = (connected ? Look.Green : Look.TextTertiary);
			status.Foreground = Look.TextSecondary;
			status.Text = Loc.T(connected ? "Connected" : (present ? "Not connected" : "Not found on this PC"));
		}
	}

	// ---- Extensions (Panels) -------------------------------------------------------------------

	private static Border ExtensionsList(Func<IReadOnlyList<BrowserExtension>> current, Action<IReadOnlyList<BrowserExtension>> apply)
	{
		ListTable table = new ListTable("No extensions yet.", "Ad blockers, Dark Reader and SponsorBlock fit best: the drawer has no toolbar for extension buttons.");
		(StackPanel adder, TextBox link, TextBlock problem) = InlineField("Paste its Chrome Web Store link and press Enter.", Look.WideFieldWidth);
		table.Below.Children.Add(adder);
		bool adding = false;
		table.Add = delegate
		{
			ContextMenu menu = new ContextMenu
			{
				PlacementTarget = table.AddButton,
				Placement = PlacementMode.Bottom
			};
			MenuItem fromStore = new MenuItem
			{
				Header = Loc.T("From a Chrome Web Store link…")
			};
			fromStore.Click += delegate
			{
				adder.Visibility = Visibility.Visible;
				link.Focus();
			};
			MenuItem fromFolder = new MenuItem
			{
				Header = Loc.T("Load an unpacked folder") + "…"
			};
			fromFolder.Click += delegate
			{
				LoadFolder();
			};
			menu.Items.Add(fromStore);
			menu.Items.Add(fromFolder);
			menu.IsOpen = true;
		};
		table.Remove = delegate(int index)
		{
			IReadOnlyList<BrowserExtension> all = current();
			if (index < all.Count)
			{
				BrowserExtension gone = all[index];
				apply(all.Where((BrowserExtension e) => e.Folder != gone.Folder).ToArray());
				Task.Delay(TimeSpan.FromSeconds(3L)).ContinueWith(delegate
				{
					ExtensionInstaller.Delete(gone);
				});
				table.ShowNote(Loc.T("Removed {0}.", gone.Name));
				Fill(-1);
			}
		};
		link.TextChanged += delegate
		{
			SayProblem(problem, "");
		};
		link.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Return)
			{
				AddFromStore();
			}
			else if (e.Key == Key.Escape)
			{
				link.Text = "";
				adder.Visibility = Visibility.Collapsed;
			}
		};
		Fill(-1);
		IndexRow("Add an extension", "Paste its Chrome Web Store link. Extensions that work on the page by themselves fit best (ad blockers, Dark Reader, SponsorBlock): the drawer has no toolbar for extension buttons.", table.Card);
		return table.Card;
		async void AddFromStore()
		{
			string text = link.Text.Trim();
			if (text.Length == 0 || adding)
			{
				return;
			}
			string id = ChromeStore.ExtensionId(text);
			if (id != null && current().Any((BrowserExtension e) => e.Id == id))
			{
				SayProblem(problem, Loc.T("That extension is already added."));
				return;
			}
			adding = true;
			link.IsEnabled = false;
			table.ShowNote(Loc.T("Downloading…"));
			(BrowserExtension? extension, string message) = await Task.Run(() => ExtensionInstaller.FromStoreAsync(text));
			adding = false;
			link.IsEnabled = true;
			if ((object)extension == null)
			{
				table.ShowNote("");
				SayProblem(problem, Loc.T(message));
				return;
			}
			apply(current().Where((BrowserExtension e) => e.Id != extension.Id).Append(extension).ToArray());
			link.Text = "";
			adder.Visibility = Visibility.Collapsed;
			table.ShowNote(Loc.T("Added {0}. It works in the Web drawer from the next page it opens.", extension.Name));
			Fill(current().Count - 1);
		}
		void LoadFolder()
		{
			OpenFolderDialog dialog = new OpenFolderDialog
			{
				Title = Loc.T("Choose an unpacked extension folder")
			};
			if (dialog.ShowDialog() != true)
			{
				return;
			}
			var (extension, english) = ExtensionInstaller.FromFolder(dialog.FolderName);
			if ((object)extension == null)
			{
				table.ShowNote(Loc.T(english), error: true);
				return;
			}
			apply(current().Where((BrowserExtension e) => e.Folder != extension.Folder).Append(extension).ToArray());
			table.ShowNote(Loc.T("Added {0}.", extension.Name));
			Fill(current().Count - 1);
		}
		void Fill(int select)
		{
			List<FrameworkElement> rows = new List<FrameworkElement>();
			foreach (BrowserExtension item in current())
			{
				BrowserExtension extension = item;
				ToggleSwitch toggle = new ToggleSwitch(extension.Enabled);
				toggle.Toggled += delegate(bool on)
				{
					apply(current().Select((BrowserExtension e) => (!(e.Folder == extension.Folder)) ? e : (e with
					{
						Enabled = on
					})).ToArray());
				};
				string detail = (extension.Id.StartsWith("folder-", StringComparison.Ordinal) ? extension.Folder : Loc.T("From the Chrome Web Store"));
				rows.Add(ListRow(TintedIcon(LucideIcon.Puzzle, 14.0, Look.TextSecondary), extension.Name, detail, toggle));
			}
			table.SetRows(rows, select);
		}
	}

	// ---- Export folders (Tools) ----------------------------------------------------------------

	private static Border FoldersList(string saved, Action<string> apply)
	{
		List<string> folders = (from f in saved.Split(new char[2] { '\n', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
			where f.Length > 0
			select f).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
		ListTable table = new ListTable("No folders yet.");
		table.Add = delegate
		{
			OpenFolderDialog dialog = new OpenFolderDialog
			{
				Title = Loc.T("Choose a folder your editor exports to"),
				Multiselect = true
			};
			if (dialog.ShowDialog() == true)
			{
				int before = folders.Count;
				foreach (string folder in dialog.FolderNames)
				{
					if (!folders.Contains(folder, StringComparer.OrdinalIgnoreCase))
					{
						folders.Add(folder);
					}
				}
				if (folders.Count != before)
				{
					Save(folders.Count - 1);
				}
			}
		};
		table.Remove = delegate(int index)
		{
			folders.RemoveAt(index);
			Save(-1);
		};
		Fill(-1);
		IndexRow("Export folders", "Where your editor writes its renders. A file growing there shows in the pill with its size, speed and time, and a HUD says when it is done.", table.Card);
		return table.Card;
		void Fill(int select)
		{
			List<FrameworkElement> rows = new List<FrameworkElement>();
			foreach (string folder in folders)
			{
				string name = System.IO.Path.GetFileName(folder.TrimEnd('\\', '/'));
				rows.Add(ListRow(TintedIcon(LucideIcon.Folder, 14.0, Look.TextSecondary), (name.Length > 0) ? name : folder, folder));
			}
			table.SetRows(rows, select);
		}
		void Save(int select)
		{
			apply(string.Join("\n", folders));
			Fill(select);
		}
	}

	// ---- Ticker symbols (Prices widget) --------------------------------------------------------

	// The ticker's symbols as a list table. + opens a field (a symbol, then Enter) with popular picks
	// under it; − removes the picked symbol. Saves on every change. It sits inside the caller's card.
	private static FrameworkElement TickerRow(string title, string description, string value, Action<string> apply)
	{
		string current = value;
		ListTable table = new ListTable("No symbols yet: the strip stays hidden.", "", card: false);
		(StackPanel adder, TextBox box, TextBlock problem) = InlineField("A symbol, then Enter", 150.0);
		WrapPanel picks = new WrapPanel
		{
			Margin = new Thickness(0.0, 8.0, 0.0, 0.0)
		};
		adder.Children.Add(picks);
		table.Below.Children.Add(adder);
		table.Add = delegate
		{
			adder.Visibility = Visibility.Visible;
			box.Focus();
		};
		table.Remove = delegate(int index)
		{
			IReadOnlyList<string> tokens = TickerList.Split(current);
			if (index < tokens.Count)
			{
				Save(TickerList.Remove(current, tokens[index]), -1);
			}
		};
		box.TextChanged += delegate
		{
			SayProblem(problem, "");
		};
		box.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Return || e.Key == Key.OemComma || e.Key == Key.Space)
			{
				e.Handled = true;
				AddTyped();
			}
			else if (e.Key == Key.Escape)
			{
				box.Text = "";
				adder.Visibility = Visibility.Collapsed;
			}
		};
		box.PreviewTextInput += delegate(object _, TextCompositionEventArgs e)
		{
			if (e.Text == "," || e.Text == ";")
			{
				e.Handled = true;
				AddTyped();
			}
		};
		TextBlock name = LookText(Loc.T(title), Look.RowLabelSize, FontWeights.Normal, Look.TextPrimary, 20.0);
		TextBlock about = LookText(Loc.T(description), Look.SubtitleSize, FontWeights.Normal, Look.TextSecondary, 16.0, trim: false);
		about.Margin = new Thickness(0.0, 2.0, 0.0, 6.0);
		StackPanel panel = new StackPanel
		{
			Margin = new Thickness(0.0, Look.RowPaddingY, 0.0, 0.0),
			Children =
			{
				(UIElement)name,
				(UIElement)about,
				(UIElement)table.Card
			}
		};
		Fill(-1);
		IndexRow(title, description, panel);
		return panel;
		void AddTyped()
		{
			string text = box.Text.Trim();
			if (text.Length == 0)
			{
				return;
			}
			string next = TickerList.Add(current, text);
			if (next == current)
			{
				SayProblem(problem, TickerList.Split(current).Contains(text.ToUpperInvariant()) ? "" : Loc.T("That symbol can't be added."));
				return;
			}
			box.Text = "";
			Save(next, TickerList.Split(next).Count - 1);
		}
		void Fill(int select)
		{
			IReadOnlyList<string> tokens = TickerList.Split(current);
			List<FrameworkElement> rows = new List<FrameworkElement>();
			foreach (string token in tokens)
			{
				rows.Add(ListRow(TintedIcon(LucideIcon.TrendingUp, 14.0, Look.TextSecondary), token));
			}
			table.SetRows(rows, select);
			bool full = tokens.Count >= 20;
			table.AddButton.IsEnabled = !full;
			if (full)
			{
				adder.Visibility = Visibility.Collapsed;
			}
			picks.Children.Clear();
			foreach (string symbol in TickerSuggestions.Where((string s) => !tokens.Any((string t) => t.StartsWith(s, StringComparison.OrdinalIgnoreCase))))
			{
				string pick = symbol;
				picks.Children.Add(TickerSuggestion(pick, delegate
				{
					Save(TickerList.Add(current, pick), TickerList.Split(current).Count);
				}));
			}
			picks.Visibility = ((picks.Children.Count > 0) ? Visibility.Visible : Visibility.Collapsed);
		}
		void Save(string next, int select)
		{
			if (!(next == current))
			{
				current = next;
				apply(next);
			}
			Fill(select);
		}
	}

	// ---- Code samples (Tools) -------------------------------------------------------------------

	// Monospace lines in their own card. Lines never wrap; a wide one scrolls sideways under a thin bar.
	private static Border CodeCard(params string[] lines)
	{
		TextBox box = new TextBox
		{
			Text = string.Join(Environment.NewLine, lines),
			IsReadOnly = true,
			BorderThickness = new Thickness(0.0),
			Background = Brushes.Transparent,
			Foreground = Look.TextPrimary,
			FontFamily = Mono,
			FontSize = 12.0,
			Padding = new Thickness(0.0),
			TextWrapping = TextWrapping.NoWrap,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
			VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
			CaretBrush = Look.TextPrimary
		};
		TextBlock.SetLineStackingStrategy(box, LineStackingStrategy.BlockLineHeight);
		TextBlock.SetLineHeight(box, 18.0);
		box.Resources[SystemColors.HighlightBrushKey] = AccentPixel;
		box.Resources[typeof(ScrollBar)] = ThinScrollBarStyle();
		// The box keeps the wheel for itself; hand it on so the page still scrolls over the code.
		box.PreviewMouseWheel += delegate(object sender, MouseWheelEventArgs e)
		{
			if (!e.Handled && sender is FrameworkElement self && self.Parent is UIElement parent)
			{
				e.Handled = true;
				parent.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta)
				{
					RoutedEvent = UIElement.MouseWheelEvent,
					Source = sender
				});
			}
		};
		return new Border
		{
			Background = Look.CardFill,
			BorderBrush = Look.CardBorder,
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(Look.CardRadius),
			Padding = new Thickness(Look.CardPaddingX, 10.0, Look.CardPaddingX, 10.0),
			SnapsToDevicePixels = true,
			Child = box
		};
	}

	private static Style? _thinScrollBar;

	private static Style ThinScrollBarStyle()
	{
		if (_thinScrollBar != null)
		{
			return _thinScrollBar;
		}
		string thumb = ((SolidColorBrush)Look.TextTertiary).Color.ToString(CultureInfo.InvariantCulture);
		string xaml = "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>" + "<Setter Property='Height' Value='6'/><Setter Property='MinHeight' Value='6'/><Setter Property='Margin' Value='0,6,0,0'/>" + "<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>" + "<Track x:Name='PART_Track'><Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>" + "<Border CornerRadius='3' Background='" + thumb + "'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track>" + "</ControlTemplate></Setter.Value></Setter></Style>";
		_thinScrollBar = (Style)XamlReader.Parse(xaml);
		return _thinScrollBar;
	}

	// ---- Launcher slots (Panels) ------------------------------------------------------------------

	private static readonly Dictionary<string, ImageSource?> SlotIcons = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);

	// Six 86 px tiles in one row. An empty slot is a dashed outline with +; a filled one shows the app's
	// icon and name. Click to choose an app; × or the right-click menu empties it.
	private static Border SlotTiles(Settings state, Action<int, string> set)
	{
		UniformGrid grid = new UniformGrid
		{
			Columns = 6,
			Rows = 1,
			Margin = new Thickness(0.0, 12.0, 0.0, 12.0)
		};
		for (int i = 0; i < 6; i++)
		{
			int index = i;
			string path = ((i < state.LaunchApps.Count) ? state.LaunchApps[i] : "");
			grid.Children.Add(SlotTile(index, path, state, delegate(string chosen)
			{
				set(index, chosen);
			}));
		}
		Border card = Group(grid);
		IndexRow("Launcher slots", "Six slots: pick any app from your Start menu, or a file, folder or shortcut. An empty slot in the card opens the same list.", card);
		return card;
	}

	private static Button SlotTile(int index, string path, Settings state, Action<string> set)
	{
		string shown = path;
		string slotName = Loc.T("Slot {0}", index + 1);
		Border fill = new Border
		{
			CornerRadius = new CornerRadius(10.0)
		};
		System.Windows.Shapes.Rectangle frame = new System.Windows.Shapes.Rectangle
		{
			RadiusX = 10.0,
			RadiusY = 10.0,
			StrokeThickness = 1.0,
			SnapsToDevicePixels = true
		};
		System.Windows.Controls.Image icon = new System.Windows.Controls.Image
		{
			Width = 32.0,
			Height = 32.0,
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0),
			HorizontalAlignment = HorizontalAlignment.Center
		};
		TextBlock name = LookText("", Look.CaptionSize, FontWeights.Normal, Look.TextPrimary, 16.0);
		name.MaxWidth = 74.0;
		name.HorizontalAlignment = HorizontalAlignment.Center;
		name.TextAlignment = TextAlignment.Center;
		StackPanel face = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center,
			HorizontalAlignment = HorizontalAlignment.Center,
			Children =
			{
				(UIElement)icon,
				(UIElement)name
			}
		};
		FrameworkElement plus = TintedIcon(LucideIcon.Plus, 20.0, Look.TextSecondary);
		plus.HorizontalAlignment = HorizontalAlignment.Center;
		// An 18 px disc in a 24 px target (WCAG 2.5.8), centred where the disc always was.
		Border slotDisc = new Border
		{
			Width = 18.0,
			Height = 18.0,
			CornerRadius = new CornerRadius(9.0),
			Background = Look.SwatchRing,
			Child = Icon(LucideIcon.X, 10.0)
		};
		Button clear = new Button
		{
			Width = 24.0,
			Height = 24.0,
			Margin = new Thickness(0.0, 2.0, 2.0, 0.0),
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Top,
			Cursor = Cursors.Hand,
			Background = Brushes.Transparent,
			Foreground = Look.TextPrimary,
			Template = BareButtonTemplate(),
			HorizontalContentAlignment = HorizontalAlignment.Center,
			VerticalContentAlignment = VerticalAlignment.Center,
			Content = slotDisc,
			Visibility = Visibility.Collapsed,
			ToolTip = Loc.T("Clear")
		};
		clear.MouseEnter += delegate
		{
			slotDisc.Background = Look.ControlFillHover;
		};
		clear.MouseLeave += delegate
		{
			slotDisc.Background = Look.SwatchRing;
		};
		AutomationProperties.SetName(clear, Loc.T("Clear"));
		Grid body = new Grid
		{
			Width = 86.0,
			Height = 86.0,
			Children =
			{
				(UIElement)fill,
				(UIElement)frame,
				(UIElement)face,
				(UIElement)plus,
				(UIElement)clear
			}
		};
		Button tile = new Button
		{
			Content = body,
			Cursor = Cursors.Hand,
			HorizontalAlignment = HorizontalAlignment.Center,
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0.0),
			Padding = new Thickness(0.0),
			Template = PlainButtonTemplate(),
			FocusVisualStyle = null
		};
		tile.Click += delegate
		{
			Pick();
		};
		clear.Click += delegate(object _, RoutedEventArgs e)
		{
			e.Handled = true;
			Set("");
		};
		tile.MouseEnter += delegate
		{
			Paint();
		};
		tile.MouseLeave += delegate
		{
			Paint();
		};
		tile.GotKeyboardFocus += delegate
		{
			Paint();
		};
		tile.LostKeyboardFocus += delegate
		{
			Paint();
		};
		Show();
		return tile;
		ContextMenu Menu()
		{
			ContextMenu menu = new ContextMenu();
			MenuItem choose = new MenuItem
			{
				Header = Loc.T("Choose app") + "…"
			};
			choose.Click += delegate
			{
				Pick();
			};
			menu.Items.Add(choose);
			if (shown.Length > 0)
			{
				MenuItem empty = new MenuItem
				{
					Header = Loc.T("Clear")
				};
				empty.Click += delegate
				{
					Set("");
				};
				menu.Items.Add(empty);
			}
			return menu;
		}
		void Paint()
		{
			bool empty = shown.Length == 0;
			bool hot = tile.IsMouseOver || tile.IsKeyboardFocused;
			fill.Background = (empty ? (hot ? Look.RowHover : Brushes.Transparent) : (hot ? Look.ControlFill : Look.RowHover));
			frame.Stroke = (tile.IsKeyboardFocused ? Look.FocusRing :(empty ? (hot ? Look.TextSecondary : Look.TextTertiary) : Look.CardBorder));
			clear.Visibility = ((!empty && hot) ? Visibility.Visible : Visibility.Collapsed);
		}
		void Pick()
		{
			PickApp(state, slotName, Set);
		}
		void Set(string chosen)
		{
			set(chosen);
			shown = chosen;
			Show();
		}
		void Show()
		{
			bool empty = shown.Length == 0;
			frame.StrokeDashArray = (empty ? new DoubleCollection { 4.0, 3.0 } : null);
			plus.Visibility = (empty ? Visibility.Visible : Visibility.Collapsed);
			face.Visibility = ((!empty) ? Visibility.Visible : Visibility.Collapsed);
			string label = (empty ? "" : LaunchSlots.LabelFor(shown));
			name.Text = label;
			icon.Source = null;
			icon.Tag = shown;
			if (!empty)
			{
				LoadSlotIcon(shown, icon);
			}
			tile.ToolTip = (empty ? (slotName + ": " + Loc.T("Choose app")) : (slotName + ": " + label + "\n" + shown));
			AutomationProperties.SetName(tile, empty ? (slotName + ", " + Loc.T("Empty")) : (slotName + ", " + label));
			tile.ContextMenu = Menu();
			Paint();
		}
	}

	private static void LoadSlotIcon(string path, System.Windows.Controls.Image target)
	{
		if (SlotIcons.TryGetValue(path, out ImageSource? cached))
		{
			target.Source = cached;
			return;
		}
		OffThreadSta(target.Dispatcher, () => SlotIconNow(path), delegate(ImageSource? image)
		{
			SlotIcons[path] = image;
			if (target.Tag as string == path)
			{
				target.Source = image;
			}
		}, "Slot icon");
	}

	private static ImageSource? SlotIconNow(string path)
	{
		using SKImage? image = LaunchSlots.IconFor(path);
		if (image == null)
		{
			return null;
		}
		using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
		BitmapImage bitmap = new BitmapImage();
		bitmap.BeginInit();
		bitmap.CacheOption = BitmapCacheOption.OnLoad;
		bitmap.StreamSource = new MemoryStream(data.ToArray());
		bitmap.EndInit();
		bitmap.Freeze();
		return bitmap;
	}

	private static ControlTemplate PlainButtonTemplate()
	{
		FrameworkElementFactory content = new FrameworkElementFactory(typeof(ContentPresenter));
		return new ControlTemplate(typeof(Button))
		{
			VisualTree = content
		};
	}


	// ---- Keyboard shortcuts (Keys) -----------------------------------------------------------------

	private static readonly (string Header, string[] Actions)[] HotkeyGroups = new(string, string[])[5]
	{
		("Island", new string[6] { "toggle-card", "hide", "timer", "new-reminder", "assistant", "power-mode" }),
		("Media", new string[4] { "play-pause", "output", "audio-mixer", "mic-mute" }),
		("Capture", new string[3] { "screenshot", "screen-record", "color-pick" }),
		("OBS", new string[3] { "obs-record", "obs-stream", "chat-drawer" }),
		("Slots", new string[6] { "launch-slot-1", "launch-slot-2", "launch-slot-3", "launch-slot-4", "launch-slot-5", "launch-slot-6" })
	};

	private static void AddKeysPage(StackPanel page, Func<Settings> current, Action<Func<Settings, Settings>> update)
	{
		Settings state = current();
		List<string> leftover = (from a in HotkeyAction.All
			select a.Key into k
			where !HotkeyGroups.Any(((string Header, string[] Actions) g) => g.Actions.Contains(k))
			select k).ToList();
		foreach (var (header, actions) in HotkeyGroups)
		{
			List<UIElement> rows = new List<UIElement>();
			foreach (string action in (header == "Island") ? actions.Concat(leftover) : actions)
			{
				string label = HotkeyAction.All.FirstOrDefault(((string Key, string Label) a) => a.Key == action).Label;
				if (label != null)
				{
					rows.Add(KeyRow(action, label));
				}
			}
			if (rows.Count > 0)
			{
				page.Children.Add(Section(header));
				page.Children.Add(Group(rows.ToArray()));
			}
		}
		page.Children.Add(PageNote("Click a shortcut and press the keys: Esc cancels, Backspace clears. A shortcut another app already owns is skipped. If your keyboard types characters with AltGr and a digit, avoid Ctrl+Alt with a digit."));
		FrameworkElement KeyRow(string action, string label)
		{
			string gesture = state.Hotkeys.FirstOrDefault((HotkeyBinding h) => h.Action == action)?.Gesture ?? "";
			string title = Loc.T(label);
			string detail = "";
			if (action.StartsWith("launch-slot-", StringComparison.Ordinal) && int.TryParse(action.AsSpan("launch-slot-".Length), out var slot))
			{
				title = Loc.T("Slot {0}", slot);
				string path = ((slot - 1 < state.LaunchApps.Count) ? state.LaunchApps[slot - 1] : "");
				detail = ((path.Length > 0) ? LaunchSlots.LabelFor(path) : Loc.T("Empty"));
			}
			return ShortcutRow(label, title, detail, gesture, (string next) => Commit(action, next));
		}
		string? Commit(string action, string next)
		{
			if (next.Length > 0 && HotkeyGesture.TryParse(next, out var wanted))
			{
				foreach (HotkeyBinding binding in current().Hotkeys)
				{
					if (binding.Action != action && HotkeyGesture.TryParse(binding.Gesture, out var other) && other == wanted)
					{
						string owner = HotkeyAction.All.FirstOrDefault(((string Key, string Label) a) => a.Key == binding.Action).Label ?? binding.Action;
						return Loc.T("{0} is already used for “{1}”.", wanted.ToString(), Loc.T(owner));
					}
				}
			}
			update((Settings s) => s with
			{
				Hotkeys = SetHotkey(s.Hotkeys, action, next)
			});
			return null;
		}
	}

	// One line per action: its name on the left, a recorder (140 px or as wide as its keys) on the
	// right, and a red line under it when the keys can't be used.
	private static FrameworkElement ShortcutRow(string english, string title, string detail, string gesture, Func<string, string?> commit)
	{
		TextBlock message = LookText("", Look.CaptionSize, FontWeights.Normal, Look.Red, 16.0, trim: false);
		message.Margin = new Thickness(0.0, -2.0, 0.0, 8.0);
		message.Visibility = Visibility.Collapsed;
		TextBlock label = LookText(title, Look.RowLabelSize, FontWeights.Normal, Look.TextPrimary, 20.0);
		if (detail.Length > 0)
		{
			label.Inlines.Add(new Run("   " + detail)
			{
				Foreground = Look.TextSecondary,
				FontSize = Look.ControlTextSize
			});
		}
		FrameworkElement recorder = ShortcutRecorder(gesture, title, commit, delegate(string text, bool error)
		{
			message.Text = text;
			message.Foreground = (error ? Look.Red : Look.TextSecondary);
			message.Visibility = ((text.Length > 0) ? Visibility.Visible : Visibility.Collapsed);
		});
		Grid grid = new Grid
		{
			MinHeight = 30.0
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
		grid.Children.Add(label);
		Grid.SetColumn(recorder, 2);
		grid.Children.Add(recorder);
		StackPanel row = new StackPanel
		{
			Children =
			{
				(UIElement)grid,
				(UIElement)message
			}
		};
		IndexRow(english, "", row);
		return row;
	}

	// A macOS shortcut recorder: shows the keys as keycaps. Click it and press a combination to save it
	// at once; Esc cancels, Backspace or Delete (or the ×) clears it.
	private static FrameworkElement ShortcutRecorder(string gesture, string name, Func<string, string?> commit, Action<string, bool> say)
	{
		string saved = (HotkeyGesture.TryParse(gesture, out var parsed) ? parsed.ToString() : gesture);
		StackPanel caps = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		Border fit = new Border
		{
			Margin = new Thickness(4.0, 0.0, 4.0, 0.0),
			Child = caps
		};
		TextBlock hint = LookText("", Look.CaptionSize, FontWeights.Normal, Look.TextTertiary, 16.0);
		hint.HorizontalAlignment = HorizontalAlignment.Center;
		// The 16 px disc answers a 24 px target round it (WCAG 2.5.8); the negative margins keep the field's
		// layout as it was.
		Border clearDisc = new Border
		{
			Width = 16.0,
			Height = 16.0,
			CornerRadius = new CornerRadius(8.0),
			Background = Look.SwatchRing,
			Child = Icon(LucideIcon.X, 9.0)
		};
		Button clear = new Button
		{
			Width = 24.0,
			Height = 24.0,
			Margin = new Thickness(-4.0, -4.0, 0.0, -4.0),
			Cursor = Cursors.Hand,
			Focusable = false,
			Background = Brushes.Transparent,
			Foreground = Look.TextPrimary,
			Template = BareButtonTemplate(),
			HorizontalContentAlignment = HorizontalAlignment.Center,
			VerticalContentAlignment = VerticalAlignment.Center,
			Content = clearDisc,
			ToolTip = Loc.T("Clear"),
			VerticalAlignment = VerticalAlignment.Center
		};
		clear.MouseEnter += delegate
		{
			clearDisc.Background = Look.ControlFillHover;
		};
		clear.MouseLeave += delegate
		{
			clearDisc.Background = Look.SwatchRing;
		};
		AutomationProperties.SetName(clear, Loc.T("Clear"));
		Grid inner = new Grid();
		inner.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		inner.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		inner.Children.Add(fit);
		inner.Children.Add(hint);
		Grid.SetColumn(clear, 1);
		inner.Children.Add(clear);
		// At least 140 px, wider for a long shortcut: the keycaps keep their size instead of shrinking.
		Border field = new Border
		{
			MinWidth = 140.0,
			Height = Look.ControlHeight - 2.0,
			CornerRadius = new CornerRadius(Look.FieldRadius),
			Background = Look.FieldBackground,
			BorderBrush = Look.FieldBorder,
			BorderThickness = new Thickness(1.0),
			Focusable = true,
			FocusVisualStyle = null,
			Cursor = Cursors.Hand,
			Child = inner
		};
		KeyboardNavigation.SetIsTabStop(field, true);
		AutomationProperties.SetName(field, name);
		Border ring = new Border
		{
			CornerRadius = new CornerRadius(Look.FieldRadius + 3.0),
			BorderThickness = new Thickness(3.0),
			BorderBrush = Brushes.Transparent,
			Margin = new Thickness(-3.0),
			VerticalAlignment = VerticalAlignment.Center,
			Child = field
		};
		Show(saved);
		field.MouseLeftButtonDown += delegate(object _, MouseButtonEventArgs e)
		{
			field.Focus();
			e.Handled = true;
		};
		field.GotKeyboardFocus += delegate
		{
			ring.BorderBrush = Look.FieldRing;
			field.BorderBrush = Look.FieldFocusBorder;
			Prompt("");
		};
		field.LostKeyboardFocus += delegate
		{
			ring.BorderBrush = Brushes.Transparent;
			field.BorderBrush = Look.FieldBorder;
			Show(saved);
		};
		field.PreviewKeyUp += delegate
		{
			if (field.IsKeyboardFocused)
			{
				Prompt(Held());
			}
		};
		field.PreviewKeyDown += delegate(object _, KeyEventArgs e)
		{
			Key key = ((e.Key == Key.System) ? e.SystemKey : e.Key);
			string mods = Held();
			if (key == Key.Tab && mods.Length == 0)
			{
				return;
			}
			e.Handled = true;
			switch (key)
			{
			case Key.Escape:
				if (mods.Length == 0)
				{
					say("", false);
					Keyboard.ClearFocus();
					return;
				}
				break;
			case Key.Back:
			case Key.Delete:
				if (mods.Length == 0)
				{
					Commit("");
					return;
				}
				break;
			case Key.LWin:
			case Key.RWin:
			case Key.LeftShift:
			case Key.RightShift:
			case Key.LeftCtrl:
			case Key.RightCtrl:
			case Key.LeftAlt:
			case Key.RightAlt:
				Prompt(mods);
				return;
			}
			if (mods.Length == 0)
			{
				say(Loc.T("Hold Ctrl, Alt, Shift or Win too"), false);
				return;
			}
			string next = mods + "+" + HotkeyGesture.KeyName((uint)KeyInterop.VirtualKeyFromKey(key));
			if (!HotkeyGesture.TryParse(next, out var g))
			{
				say(Loc.T("That key cannot be bound"), true);
				return;
			}
			Commit(g.ToString());
		};
		clear.Click += delegate
		{
			Commit("");
		};
		return ring;
		void Commit(string next)
		{
			string? problem = ((next == saved) ? null : commit(next));
			if (problem != null)
			{
				say(problem, true);
				Prompt("");
				return;
			}
			saved = next;
			say("", false);
			if (field.IsKeyboardFocused)
			{
				Keyboard.ClearFocus();
			}
			Show(saved);
		}
		static string Held()
		{
			List<string> list = new List<string>(4);
			ModifierKeys modifiers = Keyboard.Modifiers;
			if (modifiers.HasFlag(ModifierKeys.Control))
			{
				list.Add("Ctrl");
			}
			if (modifiers.HasFlag(ModifierKeys.Alt))
			{
				list.Add("Alt");
			}
			if (modifiers.HasFlag(ModifierKeys.Shift))
			{
				list.Add("Shift");
			}
			if (modifiers.HasFlag(ModifierKeys.Windows))
			{
				list.Add("Win");
			}
			return string.Join("+", list);
		}
		void Prompt(string mods)
		{
			caps.Children.Clear();
			clear.Visibility = Visibility.Collapsed;
			if (mods.Length == 0)
			{
				hint.Text = Loc.T("Press keys…");
				hint.Foreground = Look.TextSecondary;
				hint.Visibility = Visibility.Visible;
				return;
			}
			hint.Visibility = Visibility.Collapsed;
			foreach (string part in mods.Split('+'))
			{
				caps.Children.Add(KeyCap(part));
			}
		}
		void Show(string g)
		{
			caps.Children.Clear();
			if (g.Length == 0)
			{
				hint.Text = Loc.T("Not set");
				hint.Foreground = Look.TextTertiary;
				hint.Visibility = Visibility.Visible;
				clear.Visibility = Visibility.Collapsed;
				return;
			}
			hint.Visibility = Visibility.Collapsed;
			clear.Visibility = Visibility.Visible;
			foreach (string part in g.Split('+', StringSplitOptions.RemoveEmptyEntries))
			{
				caps.Children.Add(KeyCap(part));
			}
		}
	}

	private static Border KeyCap(string key)
	{
		TextBlock text = LookText(KeyCapLabel(key), Look.CaptionSize, FontWeights.Normal, Look.TextPrimary, 16.0);
		text.HorizontalAlignment = HorizontalAlignment.Center;
		return new Border
		{
			Background = Look.ControlFill,
			CornerRadius = new CornerRadius(4.0),
			Padding = new Thickness(5.0, 0.0, 5.0, 0.0),
			Margin = new Thickness(1.5, 0.0, 1.5, 0.0),
			MinWidth = 18.0,
			Height = 18.0,
			Child = text
		};
	}

	private static string KeyCapLabel(string key)
	{
		return key switch
		{
			"Plus" => "+",
			"Minus" => "−",
			"Comma" => ",",
			"Period" => ".",
			"Slash" => "/",
			"Backslash" => "\\",
			"Backtick" => "`",
			"Semicolon" => ";",
			"Quote" => "'",
			"LeftBracket" => "[",
			"RightBracket" => "]",
			"PageUp" => "PgUp",
			"PageDown" => "PgDn",
			"PrintScreen" => "PrtSc",
			"Escape" => "Esc",
			"Delete" => "Del",
			"Insert" => "Ins",
			"Return" => "Enter",
			"Left" => "←",
			"Right" => "→",
			"Up" => "↑",
			"Down" => "↓",
			"MediaPlayPause" => "⏯",
			"MediaNext" => "⏭",
			"MediaPrevious" => "⏮",
			"MediaStop" => "⏹",
			"VolumeMute" => "Mute",
			"VolumeUp" => "Vol+",
			"VolumeDown" => "Vol−",
			_ => key
		};
	}

	// ---- About ---------------------------------------------------------------------------------------

	private static StackPanel AboutHero(string version)
	{
		StackPanel hero = new StackPanel
		{
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(0.0, 12.0, 0.0, 0.0)
		};
		BitmapImage? logo = LogoImage();
		if (logo != null)
		{
			System.Windows.Controls.Image icon = new System.Windows.Controls.Image
			{
				Source = logo,
				Width = 64.0,
				Height = 64.0,
				HorizontalAlignment = HorizontalAlignment.Center,
				Margin = new Thickness(0.0, 0.0, 0.0, 12.0)
			};
			RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
			hero.Children.Add(icon);
		}
		TextBlock name = LookText("Moku", Look.HeroTitleSize, FontWeights.SemiBold, Look.TextPrimary, 28.0);
		name.HorizontalAlignment = HorizontalAlignment.Center;
		hero.Children.Add(name);
		TextBlock shown = LookText(Loc.T("Version {0}", version), Look.SubtitleSize, FontWeights.Normal, Look.TextSecondary, 16.0);
		shown.HorizontalAlignment = HorizontalAlignment.Center;
		shown.Margin = new Thickness(0.0, 2.0, 0.0, 0.0);
		hero.Children.Add(shown);
		TextBlock about = LookText(Loc.T("An island at the top of your screen for music, widgets, notifications and shortcuts."), Look.CaptionSize, FontWeights.Normal, Look.TextSecondary, 16.0, trim: false);
		about.TextAlignment = TextAlignment.Center;
		about.HorizontalAlignment = HorizontalAlignment.Center;
		about.MaxWidth = 380.0;
		about.Margin = new Thickness(0.0, 12.0, 0.0, 0.0);
		hero.Children.Add(about);
		return hero;
	}

	// ---- Appearance --------------------------------------------------------------------------------

	// How fast the island moves, and how smoothly: two settings, so two rows, each with its own pop-up.
	private static Grid AnimationSpeedRow(Settings state, Action<Func<Settings, Settings>> update)
	{
		(string, string)[] speeds = new(string, string)[3]
		{
			("relaxed", Loc.T("Relaxed")),
			("normal", Loc.T("Normal")),
			("quick", Loc.T("Quick"))
		};
		string speedNow = (speeds.Any(((string, string) o) => o.Item1 == state.AnimationSpeed) ? state.AnimationSpeed : "normal");
		return SelectRow("Animation speed", "", speeds, speedNow, delegate(string key)
		{
			update((Settings s) => s with
			{
				AnimationSpeed = key
			});
		});
	}

	private static Grid SmoothnessRow(Settings state, Action<Func<Settings, Settings>> update)
	{
		(string, string)[] motions = new(string, string)[3]
		{
			("fluid", Loc.T("Fluid")),
			("balanced", Loc.T("Balanced")),
			("saver", Loc.T("Battery saver"))
		};
		string motionNow = (motions.Any(((string, string) o) => o.Item1 == state.Motion) ? state.Motion : "balanced");
		return SelectRow("Smoothness", "How fast the island moves, and how smoothly. Fluid runs at your screen's full refresh rate; Battery saver stays under 60 frames a second.", motions, motionNow, delegate(string key)
		{
			update((Settings s) => s with
			{
				Motion = key
			});
		});
	}

	// A row with a short note under it, inside the same card (the glass capture warning under Surface).
	private static StackPanel WithNote(Grid row, string english, bool show)
	{
		FrameworkElement mark = TintedIcon(LucideIcon.AlertTriangle, 12.0, Look.TextSecondary);
		mark.VerticalAlignment = VerticalAlignment.Top;
		mark.Margin = new Thickness(0.0, 2.0, 6.0, 0.0);
		TextBlock text = LookText(Loc.T(english), Look.CaptionSize, FontWeights.Normal, Look.TextSecondary, 16.0, trim: false);
		DockPanel note = new DockPanel
		{
			Margin = new Thickness(0.0, -2.0, 0.0, Look.RowPaddingY + 2.0),
			Visibility = (show ? Visibility.Visible : Visibility.Collapsed),
			LastChildFill = true,
			Tag = GlassNoteTag
		};
		DockPanel.SetDock(mark, Dock.Left);
		note.Children.Add(mark);
		note.Children.Add(text);
		return new StackPanel
		{
			Children =
			{
				(UIElement)row,
				(UIElement)note
			}
		};
	}
}
