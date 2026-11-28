using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Moku.Configuration;

// A wheel picker as on iOS and in macOS date pickers: the chosen value sits in the middle, its
// neighbours fade and shrink above and below, and it turns with the mouse wheel, a drag (with a
// fling), a click on a neighbour or the arrow keys, always settling on a whole item. The selection
// band behind it is drawn by the container, so several wheels can share one band.
internal sealed class WheelPicker : FrameworkElement
{
	public const double RowHeight = 32.0;

	private const int VisibleRows = 5;

	private readonly IReadOnlyList<string> _items;

	private readonly bool _cyclic;

	private readonly TextBlock[] _labels = new TextBlock[VisibleRows + 2];

	private readonly ScaleTransform[] _scales = new ScaleTransform[VisibleRows + 2];

	private readonly Stopwatch _clock = Stopwatch.StartNew();

	// Position in items: the middle row shows item _offset. _target is where it is gliding to.
	private double _offset;

	private double _target;

	private double _lastTick;

	private bool _hooked;

	private bool _dragging;

	private double _dragStartY;

	private double _dragStartOffset;

	private double _lastY;

	private double _lastMoveAt;

	private double _velocity;

	private int _wheelRest;

	private int _reported;

	public event Action<int>? Changed;

	public int SelectedIndex => Wrap((int)Math.Round(_target));

	public WheelPicker(IReadOnlyList<string> items, int selected, bool cyclic, double width)
	{
		_items = items;
		_cyclic = cyclic && items.Count > VisibleRows;
		base.Width = width;
		base.Height = RowHeight * (double)VisibleRows;
		base.Focusable = true;
		base.ClipToBounds = true;
		base.Cursor = Cursors.Hand;
		FocusVisualStyle = null;
		for (int i = 0; i < _labels.Length; i++)
		{
			_scales[i] = new ScaleTransform(1.0, 1.0);
			_labels[i] = new TextBlock
			{
				FontFamily = SettingsWindow.Look.Font,
				FontSize = 17.0,
				TextAlignment = TextAlignment.Center,
				Width = width,
				VerticalAlignment = VerticalAlignment.Center,
				RenderTransformOrigin = new Point(0.5, 0.5),
				RenderTransform = _scales[i],
				IsHitTestVisible = false
			};
			AddVisualChild(_labels[i]);
		}
		_offset = (_target = Math.Clamp(selected, 0, Math.Max(0, items.Count - 1)));
		_reported = SelectedIndex;
		base.Unloaded += delegate
		{
			Hook(on: false);
		};
	}

	// Moves to an item; for a looping wheel, the nearest turn that shows it.
	public void Select(int index, bool animate = true)
	{
		int count = _items.Count;
		double goal = index;
		if (_cyclic)
		{
			double turns = Math.Round((_target - (double)index) / (double)count);
			goal = (double)index + turns * (double)count;
		}
		GlideTo(goal, animate);
	}

	protected override int VisualChildrenCount => _labels.Length;

	protected override Visual GetVisualChild(int index)
	{
		return _labels[index];
	}

	protected override Size MeasureOverride(Size availableSize)
	{
		TextBlock[] labels = _labels;
		foreach (TextBlock textBlock in labels)
		{
			textBlock.Measure(new Size(base.Width, RowHeight));
		}
		return new Size(base.Width, base.Height);
	}

	protected override Size ArrangeOverride(Size finalSize)
	{
		Place();
		return finalSize;
	}

	// Hit testing needs something painted; the band and the fade belong to the container. With the
	// keyboard focus, a 2 px ring in the focus colour goes round the middle row (WCAG 2.4.7), the one the
	// arrow keys change.
	protected override void OnRender(DrawingContext drawingContext)
	{
		drawingContext.DrawRectangle(Brushes.Transparent, null, new Rect(base.RenderSize));
		if (base.IsKeyboardFocused)
		{
			Pen pen = new Pen(SettingsWindow.Look.FocusRing, 2.0);
			Rect middle = new Rect(1.0, base.Height / 2.0 - RowHeight / 2.0 + 1.0, Math.Max(0.0, base.Width - 2.0), RowHeight - 2.0);
			drawingContext.DrawRoundedRectangle(null, pen, middle, 7.0, 7.0);
		}
	}

	protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
	{
		base.OnGotKeyboardFocus(e);
		InvalidateVisual();
	}

	protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
	{
		base.OnLostKeyboardFocus(e);
		InvalidateVisual();
	}

	// The shown value, for UI Automation: a screen reader hears "Hour, 09" and each change.
	public string SelectedText => (_items.Count == 0) ? "" : _items[SelectedIndex];

	protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer()
	{
		return new WheelPeer(this);
	}

	private sealed class WheelPeer : System.Windows.Automation.Peers.FrameworkElementAutomationPeer, System.Windows.Automation.Provider.IValueProvider
	{
		public WheelPeer(WheelPicker owner)
			: base(owner)
		{
		}

		private WheelPicker Wheel => (WheelPicker)base.Owner;

		protected override System.Windows.Automation.Peers.AutomationControlType GetAutomationControlTypeCore()
		{
			return System.Windows.Automation.Peers.AutomationControlType.Spinner;
		}

		protected override string GetClassNameCore()
		{
			return "WheelPicker";
		}

		protected override bool IsKeyboardFocusableCore()
		{
			return true;
		}

		public override object? GetPattern(System.Windows.Automation.Peers.PatternInterface patternInterface)
		{
			if (patternInterface == System.Windows.Automation.Peers.PatternInterface.Value)
			{
				return this;
			}
			return base.GetPattern(patternInterface);
		}

		public bool IsReadOnly => false;

		public string Value => Wheel.SelectedText;

		public void SetValue(string value)
		{
			for (int i = 0; i < Wheel._items.Count; i++)
			{
				if (string.Equals(Wheel._items[i], value, StringComparison.CurrentCultureIgnoreCase))
				{
					Wheel.Select(i);
					return;
				}
			}
			throw new ArgumentException(value);
		}

		public void Changed(string before, string after)
		{
			RaisePropertyChangedEvent(System.Windows.Automation.ValuePatternIdentifiers.ValueProperty, before, after);
		}
	}

	private void Place()
	{
		double middle = base.Height / 2.0 - RowHeight / 2.0;
		int first = (int)Math.Floor(_offset);
		double fraction = _offset - (double)first;
		int half = _labels.Length / 2;
		for (int i = 0; i < _labels.Length; i++)
		{
			int row = i - half;
			int index = first + row;
			double y = middle + ((double)row - fraction) * RowHeight;
			TextBlock textBlock = _labels[i];
			bool shown = _cyclic || (index >= 0 && index < _items.Count);
			textBlock.Visibility = (shown ? Visibility.Visible : Visibility.Hidden);
			if (shown)
			{
				textBlock.Text = _items[Wrap(index)];
				double distance = Math.Abs((double)row - fraction);
				textBlock.Opacity = Math.Clamp(1.0 - distance * 0.34, 0.0, 1.0);
				double scale = 1.0 - Math.Min(distance, 3.0) * 0.075;
				_scales[i].ScaleX = scale;
				_scales[i].ScaleY = scale;
				textBlock.Foreground = (distance < 0.5) ? SettingsWindow.Look.TextPrimary : SettingsWindow.Look.TextSecondary;
				textBlock.FontWeight = (distance < 0.5) ? FontWeights.Medium : FontWeights.Normal;
			}
			textBlock.Arrange(new Rect(0.0, y, base.Width, RowHeight));
		}
	}

	private int Wrap(int index)
	{
		int count = _items.Count;
		if (count == 0)
		{
			return 0;
		}
		if (_cyclic)
		{
			return (index % count + count) % count;
		}
		return Math.Clamp(index, 0, count - 1);
	}

	private double Clamp(double goal)
	{
		if (!_cyclic)
		{
			return Math.Clamp(goal, 0.0, (double)Math.Max(0, _items.Count - 1));
		}
		return goal;
	}

	private void GlideTo(double goal, bool animate = true)
	{
		_target = Clamp(Math.Round(goal));
		// Moku's own Reduce Motion (or Windows' animations being off) settles at once.
		if (!animate || !SystemParameters.ClientAreaAnimation || SmoothScroll.ReduceMotion)
		{
			_offset = _target;
			Place();
			Report();
			return;
		}
		Hook(on: true);
		Report();
	}

	private void Report()
	{
		int selectedIndex = SelectedIndex;
		if (selectedIndex != _reported)
		{
			string before = (_items.Count == 0) ? "" : _items[_reported];
			_reported = selectedIndex;
			this.Changed?.Invoke(selectedIndex);
			if (System.Windows.Automation.Peers.UIElementAutomationPeer.FromElement(this) is WheelPeer peer)
			{
				peer.Changed(before, SelectedText);
			}
		}
	}

	private void Hook(bool on)
	{
		if (on != _hooked)
		{
			_hooked = on;
			if (on)
			{
				_lastTick = _clock.Elapsed.TotalSeconds;
				CompositionTarget.Rendering += OnFrame;
			}
			else
			{
				CompositionTarget.Rendering -= OnFrame;
			}
		}
	}

	private void OnFrame(object? sender, EventArgs e)
	{
		double totalSeconds = _clock.Elapsed.TotalSeconds;
		double num = Math.Clamp(totalSeconds - _lastTick, 0.0, 0.05);
		_lastTick = totalSeconds;
		if (_dragging)
		{
			return;
		}
		// A critically damped glide: quick to start, soft to land, about 0.25 s for one step.
		_offset += (_target - _offset) * (1.0 - Math.Exp((0.0 - num) * 16.0));
		if (Math.Abs(_target - _offset) < 0.002)
		{
			_offset = _target;
			Hook(on: false);
		}
		Place();
	}

	protected override void OnMouseWheel(MouseWheelEventArgs e)
	{
		base.OnMouseWheel(e);
		e.Handled = true;
		// One item per notch; precision touchpads send small deltas, so they add up first.
		_wheelRest += e.Delta;
		int steps = _wheelRest / 120;
		if (steps == 0 && Math.Abs(_wheelRest) >= 40)
		{
			steps = Math.Sign(_wheelRest);
		}
		if (steps != 0)
		{
			_wheelRest = 0;
			GlideTo(_target - (double)steps);
		}
	}

	protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
	{
		base.OnMouseLeftButtonDown(e);
		Focus();
		CaptureMouse();
		_dragging = true;
		_dragStartY = (_lastY = e.GetPosition(this).Y);
		_dragStartOffset = _offset;
		_lastMoveAt = _clock.Elapsed.TotalSeconds;
		_velocity = 0.0;
		e.Handled = true;
	}

	protected override void OnMouseMove(MouseEventArgs e)
	{
		base.OnMouseMove(e);
		if (_dragging)
		{
			double y = e.GetPosition(this).Y;
			double totalSeconds = _clock.Elapsed.TotalSeconds;
			double num = Math.Max(0.001, totalSeconds - _lastMoveAt);
			_velocity = _velocity * 0.6 + (0.0 - (y - _lastY) / RowHeight / num) * 0.4;
			_lastY = y;
			_lastMoveAt = totalSeconds;
			_offset = _dragStartOffset - (y - _dragStartY) / RowHeight;
			if (!_cyclic)
			{
				_offset = Math.Clamp(_offset, -0.4, (double)(_items.Count - 1) + 0.4);
			}
			Place();
		}
	}

	protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
	{
		base.OnMouseLeftButtonUp(e);
		if (!_dragging)
		{
			return;
		}
		_dragging = false;
		ReleaseMouseCapture();
		double y = e.GetPosition(this).Y;
		if (Math.Abs(y - _dragStartY) < 3.0)
		{
			// A click on a neighbour brings it to the middle.
			double row = Math.Round((y - base.Height / 2.0) / RowHeight);
			GlideTo(Math.Round(_offset) + row);
		}
		else
		{
			if (_clock.Elapsed.TotalSeconds - _lastMoveAt > 0.08)
			{
				_velocity = 0.0;
			}
			GlideTo(_offset + Math.Clamp(_velocity * 0.2, -12.0, 12.0));
		}
		e.Handled = true;
	}

	// Up and Down step one item, Page Up and Page Down four, Home and End go to the first and last (on a
	// looping wheel, the nearest turn that shows them).
	protected override void OnKeyDown(KeyEventArgs e)
	{
		base.OnKeyDown(e);
		switch (e.Key)
		{
		case Key.Up:
			GlideTo(_target - 1.0);
			break;
		case Key.Down:
			GlideTo(_target + 1.0);
			break;
		case Key.Prior:
			GlideTo(_target - 4.0);
			break;
		case Key.Next:
			GlideTo(_target + 4.0);
			break;
		case Key.Home:
			Select(0);
			break;
		case Key.End:
			Select(Math.Max(0, _items.Count - 1));
			break;
		default:
			return;
		}
		e.Handled = true;
	}
}
