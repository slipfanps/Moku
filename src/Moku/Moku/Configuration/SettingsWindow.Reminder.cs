using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Moku.Core.Widgets;
using Moku.Localization;

namespace Moku.Configuration;

// The New reminder window, laid out like a macOS sheet: the text, then one inset card with
// pop-up buttons (When, Repeat), and, for a time of your own, a Date pop-up and hour and minute
// wheels. Under the card one line says when it will ring; Cancel and Save sit at the bottom right.
internal static partial class SettingsWindow
{
	private static Window BuildReminder(Action<Reminder> onSave, string startWith = "")
	{
		DateTimeOffset now = DateTimeOffset.Now;
		bool h24 = ClockFormat.Is24Hour(ClockFormat.Mode, CultureInfo.CurrentCulture);
		string when = "30";
		ReminderRepeat repeat = ReminderRepeat.None;
		DateTimeOffset due = now.AddMinutes(30.0);
		// Declared first: the pop-ups below refresh the summary, which reads the wheels and the button.
		WheelPicker hourWheel = null;
		WheelPicker minuteWheel = null;
		WheelPicker meridiemWheel = null;
		TextBlock summary = null;
		Button save = null;

		TextBox text = DarkTextBox(startWith, 0.0);
		text.Width = double.NaN;
		text.HorizontalAlignment = HorizontalAlignment.Stretch;
		text.FontSize = 15.0;
		text.Padding = new Thickness(5.0, 8.0, 5.0, 8.0);
		TextBlock placeholder = new TextBlock
		{
			Text = Loc.T("Remind me to…"),
			Foreground = Look.TextTertiary,
			FontFamily = Look.Font,
			FontSize = 15.0,
			Margin = new Thickness(8.0, 0.0, 0.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center,
			IsHitTestVisible = false
		};
		Grid field = new Grid();
		field.Children.Add(text);
		field.Children.Add(placeholder);
		// The placeholder is drawn, not the field's text: the field itself carries the name (WCAG 4.1.2).
		System.Windows.Automation.AutomationProperties.SetName(text, Loc.T("Remind me to…"));

		// When: the usual choices, or a date and time of your own.
		(string Key, string Label, Func<DateTimeOffset>? At)[] presets = new(string, string, Func<DateTimeOffset>)[6]
		{
			("10", Loc.T("In 10 minutes"), () => DateTimeOffset.Now.AddMinutes(10.0)),
			("30", Loc.T("In 30 minutes"), () => DateTimeOffset.Now.AddMinutes(30.0)),
			("60", Loc.T("In an hour"), () => DateTimeOffset.Now.AddHours(1.0)),
			("evening", Loc.T("This evening"), () => EveningOrTomorrow(DateTimeOffset.Now)),
			("morning", Loc.T("Tomorrow morning"), () => new DateTimeOffset(DateTime.Today.AddDays(1.0).AddHours(9.0), DateTimeOffset.Now.Offset)),
			("custom", Loc.T("A date and time…"), null)
		};
		DateTime[] days = (from i in Enumerable.Range(0, 60)
			select now.Date.AddDays(i)).ToArray();
		string dayKey = now.Date.ToString("yyyy-MM-dd");
		Grid dateRow = SelectRow("Date", "", days.Select((DateTime d) => (d.ToString("yyyy-MM-dd"), DayLabel(d, now.Date))).ToArray(), dayKey, delegate(string key)
		{
			dayKey = key;
			Refresh();
		});
		dateRow.Visibility = Visibility.Collapsed;

		// Time: hour and minute wheels (plus AM/PM for a 12-hour clock) over one shared band.
		DateTimeOffset start = now.AddMinutes(35.0);
		string[] hours = (h24 ? Enumerable.Range(0, 24).Select((int h) => h.ToString("00")) : Enumerable.Range(1, 12).Select((int h) => h.ToString())).ToArray();
		string[] minutes = (from m in Enumerable.Range(0, 12)
			select (m * 5).ToString("00")).ToArray();
		hourWheel = new WheelPicker(hours, h24 ? start.Hour : ((start.Hour + 11) % 12), cyclic: true, 56.0);
		minuteWheel = new WheelPicker(minutes, start.Minute / 5, cyclic: true, 56.0);
		meridiemWheel = h24 ? null : new WheelPicker(new string[2]
		{
			CultureInfo.CurrentCulture.DateTimeFormat.AMDesignator.Length > 0 ? CultureInfo.CurrentCulture.DateTimeFormat.AMDesignator : "AM",
			CultureInfo.CurrentCulture.DateTimeFormat.PMDesignator.Length > 0 ? CultureInfo.CurrentCulture.DateTimeFormat.PMDesignator : "PM"
		}, (start.Hour >= 12) ? 1 : 0, cyclic: false, 56.0);
		System.Windows.Automation.AutomationProperties.SetName(hourWheel, Loc.T("Hour"));
		System.Windows.Automation.AutomationProperties.SetName(minuteWheel, Loc.T("Minute"));
		if (meridiemWheel != null)
		{
			System.Windows.Automation.AutomationProperties.SetName(meridiemWheel, Loc.T("AM or PM"));
		}
		StackPanel wheels = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Center
		};
		wheels.Children.Add(hourWheel);
		wheels.Children.Add(new TextBlock
		{
			Text = ":",
			FontFamily = Look.Font,
			FontSize = 17.0,
			FontWeight = FontWeights.Medium,
			Foreground = Look.TextPrimary,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(2.0, 0.0, 2.0, 2.0)
		});
		wheels.Children.Add(minuteWheel);
		if (meridiemWheel != null)
		{
			meridiemWheel.Margin = new Thickness(10.0, 0.0, 0.0, 0.0);
			wheels.Children.Add(meridiemWheel);
		}
		// Neighbours fade out towards the top and bottom edges, as on a real wheel.
		wheels.OpacityMask = new LinearGradientBrush(new GradientStopCollection
		{
			new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.0),
			new GradientStop(Color.FromArgb(byte.MaxValue, 0, 0, 0), 0.32),
			new GradientStop(Color.FromArgb(byte.MaxValue, 0, 0, 0), 0.68),
			new GradientStop(Color.FromArgb(0, 0, 0, 0), 1.0)
		}, 90.0);
		Grid timeRow = new Grid
		{
			Margin = new Thickness(0.0, 6.0, 0.0, 6.0),
			Visibility = Visibility.Collapsed
		};
		timeRow.Children.Add(new Border
		{
			Height = WheelPicker.RowHeight,
			CornerRadius = new CornerRadius(8.0),
			Background = Look.ControlFill,
			VerticalAlignment = VerticalAlignment.Center
		});
		timeRow.Children.Add(wheels);
		hourWheel.Changed += delegate
		{
			Refresh();
		};
		minuteWheel.Changed += delegate
		{
			Refresh();
		};
		if (meridiemWheel != null)
		{
			meridiemWheel.Changed += delegate
			{
				Refresh();
			};
		}

		Grid whenRow = SelectRow("When", "", presets.Select<(string, string, Func<DateTimeOffset>), (string, string)>(((string Key, string Label, Func<DateTimeOffset> At) p) => (p.Key, p.Label)).ToArray(), when, delegate(string key)
		{
			when = key;
			bool custom = key == "custom";
			dateRow.Visibility = (custom ? Visibility.Visible : Visibility.Collapsed);
			timeRow.Visibility = (custom ? Visibility.Visible : Visibility.Collapsed);
			if (custom)
			{
				// Start the wheels from the time picked so far, so switching keeps it.
				DateTimeOffset at = due.AddMinutes(4.0);
				hourWheel.Select(h24 ? at.Hour : ((at.Hour + 11) % 12), animate: false);
				minuteWheel.Select(at.Minute / 5, animate: false);
				meridiemWheel?.Select((at.Hour >= 12) ? 1 : 0, animate: false);
			}
			Refresh();
		});
		Grid repeatRow = SelectRow("Repeat", "", new (string, string)[4]
		{
			("none", Loc.T("Never")),
			("daily", Loc.T("Every day")),
			("weekdays", Loc.T("Weekdays")),
			("weekly", Loc.T("Every week"))
		}, "none", delegate(string key)
		{
			repeat = key switch
			{
				"daily" => ReminderRepeat.Daily,
				"weekdays" => ReminderRepeat.Weekdays,
				"weekly" => ReminderRepeat.Weekly,
				_ => ReminderRepeat.None,
			};
			Refresh();
		});
		Border card = Group(whenRow, dateRow, timeRow, repeatRow);
		card.Margin = new Thickness(0.0, 14.0, 0.0, 0.0);

		summary = new TextBlock
		{
			FontFamily = Look.Font,
			FontSize = 12.0,
			Foreground = Look.TextSecondary,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(Look.TextInset, 10.0, Look.TextInset, 0.0)
		};
		// When it will ring (or why it can't) is read out as it changes.
		System.Windows.Automation.AutomationProperties.SetLiveSetting(summary, System.Windows.Automation.AutomationLiveSetting.Polite);

		Window window = new Window
		{
			Title = Loc.T("New reminder"),
			Width = 420.0,
			SizeToContent = SizeToContent.Height,
			ShowInTaskbar = false,
			WindowStartupLocation = WindowStartupLocation.CenterScreen,
			Topmost = true,
			FontFamily = Look.Font,
			Icon = AppIcon()
		};
		save = WideButton("Save", primary: true);
		save.IsDefault = true;
		save.Click += delegate
		{
			Commit();
		};
		Button cancel = WideButton("Cancel", primary: false);
		cancel.IsCancel = true;
		cancel.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
		cancel.Click += delegate
		{
			window.Close();
		};
		StackPanel buttons = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Right,
			Margin = new Thickness(0.0, 18.0, 0.0, 0.0)
		};
		buttons.Children.Add(cancel);
		buttons.Children.Add(save);

		TextBlock heading = new TextBlock
		{
			Text = Loc.T("New reminder"),
			FontFamily = Look.DisplayFont,
			FontSize = 15.0,
			FontWeight = FontWeights.SemiBold,
			Foreground = Look.TextPrimary,
			Margin = new Thickness(2.0, 0.0, 0.0, 12.0)
		};
		Grid top = new Grid
		{
			Background = Brushes.Transparent
		};
		top.Children.Add(heading);
		top.MouseLeftButtonDown += delegate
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
			Margin = new Thickness(20.0, 18.0, 20.0, 20.0)
		};
		content.Children.Add(top);
		content.Children.Add(field);
		content.Children.Add(card);
		content.Children.Add(summary);
		content.Children.Add(buttons);

		text.TextChanged += delegate
		{
			Refresh();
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
			_reminderWindow = null;
		};
		Frame(window, content, 16.0, resizable: false, clearGlass: false, islandGlass: false);
		window.SourceInitialized += delegate
		{
			ApplyIcon(window);
		};
		window.Loaded += delegate
		{
			text.Focus();
			text.CaretIndex = text.Text.Length;
			Refresh();
		};
		return window;

		DateTimeOffset Picked()
		{
			DateTime date = (DateTime.TryParse(dayKey, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsed) ? parsed.Date : DateTime.Today);
			int hour = (h24 ? hourWheel.SelectedIndex : ((hourWheel.SelectedIndex + 1) % 12 + ((meridiemWheel?.SelectedIndex == 1) ? 12 : 0)));
			int minute = minuteWheel.SelectedIndex * 5;
			return new DateTimeOffset(date.AddHours(hour).AddMinutes(minute), DateTimeOffset.Now.Offset);
		}

		void Refresh()
		{
			placeholder.Visibility = ((text.Text.Length != 0) ? Visibility.Collapsed : Visibility.Visible);
			Func<DateTimeOffset> at = presets.First<(string, string, Func<DateTimeOffset>)>(((string Key, string Label, Func<DateTimeOffset> At) p) => p.Key == when).Item3;
			due = ((at != null) ? at() : Picked());
			TimeSpan left = due - DateTimeOffset.Now;
			if (left <= TimeSpan.Zero)
			{
				Say(Loc.T("That time has passed. Pick a later one."));
				summary.Foreground = Look.Red;
				save.IsEnabled = false;
				return;
			}
			string day = ((due.Date == DateTimeOffset.Now.Date) ? Loc.T("Today") : ((due.Date == DateTimeOffset.Now.Date.AddDays(1.0)) ? Loc.T("Tomorrow") : due.ToString("ddd d MMM")));
			string then = repeat switch
			{
				ReminderRepeat.Daily => Loc.T("then every day"),
				ReminderRepeat.Weekdays => Loc.T("then every weekday"),
				ReminderRepeat.Weekly => Loc.T("then every {0}", due.ToString("dddd")),
				_ => "",
			};
			string line = Loc.T("{0} at {1}", day, ClockFormat.Time(due)) + " · " + Loc.T("in {0}", Spell(left));
			Say((then.Length > 0) ? (line + ", " + then) : line);
			summary.Foreground = Look.TextSecondary;
			save.IsEnabled = true;
		}

		void Say(string sentence)
		{
			if (summary.Text == sentence)
			{
				return;
			}
			summary.Text = sentence;
			if (System.Windows.Automation.Peers.AutomationPeer.ListenerExists(System.Windows.Automation.Peers.AutomationEvents.LiveRegionChanged))
			{
				System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(summary)?.RaiseAutomationEvent(System.Windows.Automation.Peers.AutomationEvents.LiveRegionChanged);
			}
		}

		void Commit()
		{
			Refresh();
			if (due > DateTimeOffset.Now)
			{
				string title = text.Text.Trim();
				onSave(new Reminder("", (title.Length > 0) ? title : Loc.T("Reminder"), due, repeat));
				window.Close();
			}
		}
	}
}
