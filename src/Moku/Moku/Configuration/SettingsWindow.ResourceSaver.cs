using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Threading;
using Moku.Core.Performance;
using Moku.Localization;
using Moku.Services;

namespace Moku.Configuration;

/// <summary>
/// Settings → Gaming → Saving resources: the "Auto mode for games" switch (on by default), how readily it
/// steps in, saving on battery, apps it never steps in for, and a live line saying what it is doing now.
/// </summary>
internal static partial class SettingsWindow
{
	private static void AddResourceSaverSection(StackPanel page, Settings state, Action<Func<Settings, Settings>> update)
	{
		ResourceSaverSettings saver = (state.ResourceSaver ?? ResourceSaverSettings.Default).Normalized();
		bool auto = saver.Auto;
		void Change(Func<ResourceSaverSettings, ResourceSaverSettings> change)
		{
			update((Settings s) => s with
			{
				ResourceSaver = change((s.ResourceSaver ?? ResourceSaverSettings.Default).Normalized())
			});
		}
		List<FrameworkElement> dependents = new List<FrameworkElement>();
		Grid autoRow = Row("Auto mode for games", "", saver.Auto, delegate(bool on)
		{
			auto = on;
			Change((ResourceSaverSettings r) => r with
			{
				Auto = on
			});
			foreach (FrameworkElement dependent in dependents)
			{
				Applies(dependent, on);
			}
			return on;
		});
		Grid readilyRow = ChoiceRow("How readily", "Gentle steps in only for fullscreen games and a pegged GPU; Aggressive steps in early, for a weak PC or a laptop.", new (string, string)[3]
		{
			(SaverKeys.Gentle, "Gentle"),
			(SaverKeys.Balanced, "Balanced"),
			(SaverKeys.Aggressive, "Aggressive")
		}, saver.Aggressiveness, delegate(string key)
		{
			Change((ResourceSaverSettings r) => r with
			{
				Aggressiveness = key
			});
		});
		Grid batteryRow = Row("Save on battery", "", saver.SaveOnBattery, delegate(bool on)
		{
			Change((ResourceSaverSettings r) => r with
			{
				SaveOnBattery = on
			});
			return on;
		});
		Grid exceptionsRow = TextRow("Never for these apps", "", string.Join(", ", saver.Exceptions), delegate(string text)
		{
			string[] names = text.Split(new char[4] { ',', ';', ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
			Change((ResourceSaverSettings r) => r with
			{
				Exceptions = names
			});
		}, 260.0, placeholder: "obs64, blender");
		// Under the card, not dressed as rows: a live status line (the level now and why), then what
		// the levels change.
		TextBlock note = CardNote("");
		Run now = new Run();
		note.Inlines.Clear();
		note.Inlines.Add(now);
		note.Inlines.Add(new LineBreak());
		note.Inlines.Add(new Run(Loc.T("Economy: animations near 60 fps, the glass refreshes less often, lower priority. Minimal: near 30 fps, a flat fill instead of glass, still decorations, EcoQoS and a lower GPU priority.")));
		dependents.AddRange(new FrameworkElement[3] { readilyRow, batteryRow, exceptionsRow });
		page.Children.Add(Section("Saving resources"));
		page.Children.Add(Group(autoRow, readilyRow, batteryRow, exceptionsRow));
		page.Children.Add(note);
		foreach (FrameworkElement dependent in dependents)
		{
			Applies(dependent, saver.Auto);
		}
		DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Background)
		{
			Interval = TimeSpan.FromSeconds(1.0)
		};
		void Refresh()
		{
			ResourceSaverStatus status = ResourceSaverService.Status;
			now.Text = Loc.T("Right now") + ": " + LevelName(status.Level) + ". " + StatusLine(status, auto);
		}
		timer.Tick += delegate
		{
			Refresh();
		};
		note.Loaded += delegate
		{
			Refresh();
			timer.Start();
		};
		note.Unloaded += delegate
		{
			timer.Stop();
		};
	}

	private static string LevelName(ResourceLevel level)
	{
		return level switch
		{
			ResourceLevel.Saver => Loc.T("Economy"),
			ResourceLevel.Minimal => Loc.T("Minimal"),
			_ => Loc.T("Normal")
		};
	}

	internal static string ReasonKey(ResourceTrigger cause)
	{
		return ResourceGovernor.Primary(cause) switch
		{
			ResourceTrigger.Forced => "Pinned for a measurement",
			ResourceTrigger.ExclusiveFullscreen => "Exclusive fullscreen",
			ResourceTrigger.FullscreenGame => "Fullscreen game",
			ResourceTrigger.WindowedGame => "Game in front",
			ResourceTrigger.HeavyApp => "Heavy app in front",
			ResourceTrigger.GpuBusy => "GPU busy",
			ResourceTrigger.CpuBusy => "CPU busy",
			ResourceTrigger.LowBattery => "Low battery or Energy saver",
			ResourceTrigger.FullscreenApp => "Fullscreen app",
			ResourceTrigger.OnBattery => "On battery",
			_ => "Nothing to step down for"
		};
	}

	private static string StatusLine(ResourceSaverStatus status, bool auto)
	{
		if (!auto && status.Level == ResourceLevel.Normal)
		{
			return Loc.T("Auto mode is off.");
		}
		string reason = Loc.T(ReasonKey(status.Level == ResourceLevel.Normal ? ResourceTrigger.None : status.Cause));
		bool named = status.Process.Length > 0 && (status.Cause & (ResourceTrigger.FullscreenGame | ResourceTrigger.ExclusiveFullscreen | ResourceTrigger.WindowedGame | ResourceTrigger.HeavyApp | ResourceTrigger.FullscreenApp)) != 0 && status.Level != ResourceLevel.Normal;
		string head = (named ? (reason + " (" + status.Process + ")") : reason) + ".";
		LoadSample sample = status.Sample;
		if (!status.Watching || !sample.OthersGpu.HasValue)
		{
			return head;
		}
		CultureInfo culture = CultureInfo.CurrentCulture;
		string numbers = Loc.T("Other apps: GPU {0}%, CPU {1}%. Moku: CPU {2}%, GPU {3}%.", sample.OthersGpu.Value.ToString("0", culture), sample.OthersCpu.GetValueOrDefault().ToString("0", culture), sample.OwnCpuCores.ToString("0.0", culture), sample.OwnGpu.ToString("0.0", culture));
		return head + " " + numbers;
	}
}
