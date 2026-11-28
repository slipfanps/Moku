using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Moku.Configuration;

// Eased wheel scrolling for a ScrollViewer. A notch moves a target; the offset glides there with a
// frame-rate independent exponential ease (about 90% of the way in 120 ms), so a flick of the wheel
// reads as one continuous motion instead of 48 px jumps. Touchpads send many small deltas and get the
// same treatment, which keeps them smooth without adding lag.
internal static class SmoothScroll
{
	private sealed class Glide
	{
		public double Target;

		public double Set = double.NaN;

		public long Last;

		public bool Running;

		public int Frames;

		public double WorstGapMs;

		public long Started;

		public EventHandler? Tick;
	}

	// Pixels per wheel line. WPF's own is 16; a little more travel per notch suits the easing.
	private const double LinePixels = 20.0;

	// 1/s: how fast the offset closes on the target.
	private const double Sharpness = 19.0;

	private static readonly ConditionalWeakTable<ScrollViewer, Glide> Glides = new ConditionalWeakTable<ScrollViewer, Glide>();

	private static int _gliding;

	public static bool ReduceMotion { get; set; }

	// True while any view is mid-glide, so costly redraws elsewhere in the window can wait a moment.
	public static bool Gliding => _gliding > 0;

	public static Action<string>? Trace { get; set; }

	public static void Attach(ScrollViewer scroll)
	{
		if (Glides.TryGetValue(scroll, out Glide? _))
		{
			return;
		}
		Glide glide = new Glide();
		Glides.Add(scroll, glide);
		scroll.PreviewMouseWheel += OnWheel;
		scroll.ScrollChanged += delegate(object _, ScrollChangedEventArgs e)
		{
			// Something else moved the view (a page switch, the keyboard, a jump to a search hit):
			// follow it rather than pulling the view back to an old target.
			if (glide.Running && (e.ExtentHeightChange != 0.0 || (!double.IsNaN(glide.Set) && Math.Abs(scroll.VerticalOffset - glide.Set) > 1.0)))
			{
				Stop(scroll, glide);
			}
			if (!glide.Running)
			{
				glide.Target = scroll.VerticalOffset;
			}
		};
		scroll.Unloaded += delegate
		{
			Stop(scroll, glide);
		};
	}

	public static void ScrollBy(ScrollViewer scroll, double pixels)
	{
		if (!Glides.TryGetValue(scroll, out Glide? glide))
		{
			scroll.ScrollToVerticalOffset(scroll.VerticalOffset + pixels);
			return;
		}
		double from = (glide.Running ? glide.Target : scroll.VerticalOffset);
		glide.Target = Math.Clamp(from + pixels, 0.0, Math.Max(0.0, scroll.ScrollableHeight));
		if (ReduceMotion)
		{
			scroll.ScrollToVerticalOffset(glide.Target);
			return;
		}
		Start(scroll, glide);
	}

	private static void OnWheel(object sender, MouseWheelEventArgs e)
	{
		if (e.Handled || !(sender is ScrollViewer scroll) || e.Delta == 0)
		{
			return;
		}
		if ((Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) != 0)
		{
			return;
		}
		if (InnerTakesWheel(e.OriginalSource as DependencyObject, scroll, e.Delta))
		{
			return;
		}
		if (scroll.ScrollableHeight <= 0.0)
		{
			return;
		}
		int lines = SystemParameters.WheelScrollLines;
		double pixels = ((lines < 0) ? scroll.ViewportHeight : ((double)Math.Max(1, lines) * LinePixels));
		e.Handled = true;
		ScrollBy(scroll, (0.0 - (double)e.Delta) / 120.0 * pixels);
	}

	// True when something under the pointer scrolls on its own: a nested list that can still move in
	// that direction, an open drop-down, a multi-line text box.
	private static bool InnerTakesWheel(DependencyObject? node, ScrollViewer outer, int delta)
	{
		while (node != null && node != outer)
		{
			switch (node)
			{
			case Popup:
				return true;
			case ComboBox { IsDropDownOpen: not false }:
				return true;
			case TextBoxBase { IsReadOnly: false } textBox when textBox.VerticalScrollBarVisibility != ScrollBarVisibility.Disabled && textBox.ExtentHeight > textBox.ViewportHeight:
				return true;
			case ScrollViewer inner when inner.ScrollableHeight > 0.0:
				if ((delta > 0) ? (inner.VerticalOffset > 0.0) : (inner.VerticalOffset < inner.ScrollableHeight))
				{
					return true;
				}
				break;
			}
			node = Parent(node);
		}
		return false;
	}

	private static DependencyObject? Parent(DependencyObject node)
	{
		if (node is Visual || node is System.Windows.Media.Media3D.Visual3D)
		{
			DependencyObject parent = VisualTreeHelper.GetParent(node);
			if (parent != null)
			{
				return parent;
			}
		}
		return LogicalTreeHelper.GetParent(node) ?? (node as FrameworkElement)?.TemplatedParent;
	}

	private static void Start(ScrollViewer scroll, Glide glide)
	{
		if (glide.Running)
		{
			return;
		}
		glide.Running = true;
		_gliding++;
		glide.Last = Stopwatch.GetTimestamp();
		glide.Set = scroll.VerticalOffset;
		glide.Frames = 0;
		glide.WorstGapMs = 0.0;
		glide.Started = glide.Last;
		if (glide.Tick != null)
		{
			return;
		}
		glide.Tick = delegate
		{
			if (!glide.Running)
			{
				Unhook(glide);
				return;
			}
			long timestamp = Stopwatch.GetTimestamp();
			double seconds = Math.Min(Stopwatch.GetElapsedTime(glide.Last, timestamp).TotalSeconds, 0.05);
			if (glide.Frames > 0)
			{
				glide.WorstGapMs = Math.Max(glide.WorstGapMs, Stopwatch.GetElapsedTime(glide.Last, timestamp).TotalMilliseconds);
			}
			glide.Frames++;
			glide.Last = timestamp;
			double offset = scroll.VerticalOffset;
			double target = Math.Clamp(glide.Target, 0.0, Math.Max(0.0, scroll.ScrollableHeight));
			double gap = target - offset;
			double next = ((Math.Abs(gap) < 0.5) ? target : (offset + gap * (1.0 - Math.Exp((0.0 - Sharpness) * seconds))));
			glide.Set = next;
			scroll.ScrollToVerticalOffset(next);
			if (next == target)
			{
				Finish(glide);
			}
		};
		CompositionTarget.Rendering += glide.Tick;
	}

	private static void Unhook(Glide glide)
	{
		if (glide.Tick != null)
		{
			CompositionTarget.Rendering -= glide.Tick;
			glide.Tick = null;
		}
	}

	private static void Stop(ScrollViewer scroll, Glide glide)
	{
		if (glide.Running)
		{
			Finish(glide);
		}
		glide.Target = scroll.VerticalOffset;
	}

	private static void Finish(Glide glide)
	{
		if (glide.Running)
		{
			_gliding = Math.Max(0, _gliding - 1);
		}
		glide.Running = false;
		glide.Set = double.NaN;
		Unhook(glide);
		Action<string>? trace = Trace;
		if (trace != null && glide.Frames > 1)
		{
			double totalMilliseconds = Stopwatch.GetElapsedTime(glide.Started).TotalMilliseconds;
			trace($"Scroll glide: {glide.Frames} frames in {totalMilliseconds:0} ms (avg {totalMilliseconds / (double)glide.Frames:0.0} ms), worst gap {glide.WorstGapMs:0} ms");
		}
	}
}
