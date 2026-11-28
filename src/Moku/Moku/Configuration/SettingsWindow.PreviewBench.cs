using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Moku.Scene;

namespace Moku.Configuration;

// --demo-preview-bench: walks the live island preview through a list of settings changes, the
// same way the Appearance page applies them, and logs for each how long it took to show up and
// what the frames cost, saving a picture of the preview after each step to check it changed.
internal static partial class SettingsWindow
{
	private const string GlassNoteTag = "glass-note";

	private const string AccentSwatchesTag = "accent-swatches";

	private static T Tagged<T>(T element, object tag) where T : System.Windows.FrameworkElement
	{
		element.Tag = tag;
		return element;
	}

	// After a surface change on the Appearance page, updates in place what depends on the surface:
	// the glass capture note and (for the soft themes, which bring their own accent) the accent
	// swatch. The live preview has taken the change already, so the window is not rebuilt.
	private static void RefreshAppearance(System.Windows.Controls.Panel page, string surface, string? accent)
	{
		foreach (System.Windows.FrameworkElement element in Descendants(page))
		{
			if (element.Tag is GlassNoteTag)
			{
				element.Visibility = Theme.IsLiquidGlass(surface) ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
			}
			else if (accent != null && element.Tag is AccentSwatchesTag)
			{
				SelectChoice(element, accent);
			}
		}
	}

	private static IEnumerable<System.Windows.FrameworkElement> Descendants(System.Windows.DependencyObject root)
	{
		foreach (object child in System.Windows.LogicalTreeHelper.GetChildren(root))
		{
			if (child is System.Windows.FrameworkElement element)
			{
				yield return element;
				foreach (System.Windows.FrameworkElement inner in Descendants(element))
				{
					yield return inner;
				}
			}
		}
	}

	// The real path: picks a surface in the Appearance page's own pop-up, as a click does, and times how
	// long the window stays busy (until the dispatcher is idle again) and when the preview shows it.
	private static void UiSurfaceSteps(string folder, string[] surfaces, int index)
	{
		if (index >= surfaces.Length)
		{
			Log.Write("Preview bench: done");
			return;
		}
		System.Windows.Controls.ComboBox? box = null;
		if (_scroll?.Content is System.Windows.DependencyObject page)
		{
			foreach (System.Windows.FrameworkElement element in Descendants(page))
			{
				if (element is System.Windows.Controls.ComboBox comboBox && comboBox.Items.Count >= 8 && Selected(comboBox) is string current && (current == "black" || current == "graphite" || current == "rose" || current == "glass"))
				{
					box = comboBox;
					break;
				}
			}
		}
		if (box == null)
		{
			Log.Write("Preview bench: no surface pop-up found");
			return;
		}
		string key = surfaces[index];
		System.Diagnostics.Stopwatch stopwatch = System.Diagnostics.Stopwatch.StartNew();
		IslandPreview? before = null;
		IslandPreview.Latest?.TryGetTarget(out before);
		Select(box, key);
		_dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, (Action)delegate
		{
			long busy = stopwatch.ElapsedMilliseconds;
			IslandPreview? after = null;
			IslandPreview.Latest?.TryGetTarget(out after);
			DispatcherTimer settle = new DispatcherTimer(DispatcherPriority.Normal)
			{
				Interval = TimeSpan.FromMilliseconds(1200.0)
			};
			settle.Tick += delegate
			{
				settle.Stop();
				string first = "?";
				if (after != null)
				{
					first = after.TakeStats().FirstFrameMs.ToString("0");
					BitmapSource? bitmapSource = after.Snapshot();
					if (bitmapSource != null)
					{
						SavePng(bitmapSource, Path.Combine(folder, $"ui_{index:00}_surface_{key}.png"));
					}
				}
				Log.Write($"Preview bench: UI surface {key}: window busy {busy} ms, window rebuilt: {after != before}, preview frame after {first} ms");
				UiSurfaceSteps(folder, surfaces, index + 1);
			};
			settle.Start();
		});
	}

	internal static void PreviewBench(string folder)
	{
		Ui().BeginInvoke((Action)delegate
		{
			IslandPreview? preview = null;
			if (IslandPreview.Latest == null || !IslandPreview.Latest.TryGetTarget(out preview) || preview == null)
			{
				Log.Write("Preview bench: no preview on screen");
				return;
			}
			Settings current = _shared ?? _lastShow?.Item1;
			if ((object)current == null)
			{
				Log.Write("Preview bench: no settings");
				return;
			}
			List<(string Label, Func<Settings, Settings> Change)> steps = new List<(string, Func<Settings, Settings>)>
			{
				("baseline", (Settings s) => s),
				("surface graphite", (Settings s) => s with { Surface = "graphite" }),
				("surface glass", (Settings s) => s with { Surface = "glass" }),
				("surface candyglass", (Settings s) => s with { Surface = "candyglass" }),
				("surface black", (Settings s) => s with { Surface = "black" }),
				("shape island", (Settings s) => s with { Shape = IslandShape.Island }),
				("shape notch", (Settings s) => s with { Shape = IslandShape.Notch }),
				("size 70", (Settings s) => s with { Size = 70 }),
				("size 150", (Settings s) => s with { Size = 150 }),
				("size 100", (Settings s) => s with { Size = 100 }),
				("accent pink", (Settings s) => s with { Accent = "pink" }),
				("accent blue", (Settings s) => s with { Accent = "blue" }),
				("progress hearts", (Settings s) => s with { ProgressBar = "hearts" }),
				("progress simple", (Settings s) => s with { ProgressBar = "simple" }),
				("progress wave", (Settings s) => s with { ProgressBar = "wave" }),
				("background plain", (Settings s) => s with { MusicBackground = "plain" }),
				("background album", (Settings s) => s with { MusicBackground = "album" }),
				("visualizer bars", (Settings s) => s with { Visualizer = "bars" }),
				("visualizer pixels", (Settings s) => s with { Visualizer = "pixels" }),
				("corners 0", (Settings s) => s with { CornerRoundness = 0 }),
				("corners 100", (Settings s) => s with { CornerRoundness = 100 }),
				("open size 130", (Settings s) => s with { OpenSize = 130 }),
				("open size 100", (Settings s) => s with { OpenSize = 100 })
			};
			Directory.CreateDirectory(folder);
			int index = 0;
			DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Normal)
			{
				Interval = TimeSpan.FromMilliseconds(1600.0)
			};
			timer.Tick += delegate
			{
				if (index > 0)
				{
					var (frames, avg, max, first) = preview.TakeStats();
					string label = steps[index - 1].Label;
					IslandPreview? live = null;
					IslandPreview.Latest?.TryGetTarget(out live);
					Log.Write($"Preview bench: {label}: on screen after {first:0} ms; {frames} frames, avg {avg:0.0} ms, max {max:0.0} ms [{preview.Describe()}; latest is {((live == preview) ? "the same" : live?.Describe())}]");
					BitmapSource? bitmapSource = preview.Snapshot();
					if (bitmapSource != null)
					{
						SavePng(bitmapSource, Path.Combine(folder, $"preview_{index - 1:00}_{label.Replace(' ', '_')}.png"));
					}
				}
				if (index >= steps.Count)
				{
					timer.Stop();
					UiSurfaceSteps(folder, new string[4] { "graphite", "black", "rose", "black" }, 0);
					return;
				}
				Settings before = current;
				current = steps[index].Change(current);
				preview.TakeStats();
				preview.Apply(current, before);
				index++;
			};
			timer.Start();
		});
	}
}
