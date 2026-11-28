using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Moku.Localization;
using Moku.Services;

namespace Moku.Configuration;

// The "Sound" row of the reminder and focus timer settings: a pop-up of Alarm's tones and a Play button
// that previews the one picked, as macOS's alert sound list plays a sound when you choose it.
internal static partial class SettingsWindow
{
	private static Grid ToneRow(string title, string current, string fallbackKey, bool offerNone, Action<string> apply)
	{
		List<(string Key, string Label)> options = new List<(string, string)>();
		if (offerNone)
		{
			options.Add((Alarm.NoTone, Loc.T("None")));
		}
		options.AddRange(Alarm.Tones().Select((AlertTone t) => (t.Key, Loc.T(t.Label))));
		// A key no longer listed (a Windows sound since removed) shows the tone it falls back to.
		int index = options.FindIndex(((string Key, string Label) o) => string.Equals(o.Key, current?.Trim(), StringComparison.OrdinalIgnoreCase));
		if (index < 0)
		{
			index = Math.Max(0, options.FindIndex(((string Key, string Label) o) => o.Key == fallbackKey));
		}
		ComboBox box = PopUpButton(options);
		box.SelectedIndex = index;
		box.Tag = options[index].Key;
		Button play = SmallButton("Play", delegate
		{
			Alarm.PlayOnce(Selected(box), fallbackKey);
		});
		play.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
		AutomationProperties.SetName(play, Loc.T("Play"));
		play.IsEnabled = Selected(box) != Alarm.NoTone;
		box.SelectionChanged += delegate
		{
			string key = Selected(box);
			play.IsEnabled = key != Alarm.NoTone;
			if (!_repopulating && key.Length > 0 && key != (box.Tag as string))
			{
				box.Tag = key;
				apply(key);
			}
		};
		StackPanel control = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center,
			HorizontalAlignment = HorizontalAlignment.Right,
			Children =
			{
				(UIElement)box,
				(UIElement)play
			}
		};
		return RowShell(title, "", control);
	}
}
