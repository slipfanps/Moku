using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Moku.Configuration;

// macOS's slider: a 4 px rail, the part up to the knob in the accent, a 16 px white knob, and tick
// marks under the rail when there are only a few steps.
internal sealed class GlassSlider : FrameworkElement
{
	private static readonly Brush Well = Freeze(Color.FromArgb(0x26, 255, 255, 255));

	// The filled part: #F5F5F7 in multicolour, the accent otherwise (SettingsWindow.UseControlAccent).
	private static Brush Fill = SettingsWindow.Look.SliderFill;

	// A white knob with a soft shadow under it (ThumbShade) and a hairline edge.
	private static readonly Brush Knob = Brushes.White;

	private static readonly Pen ThumbEdge = new Pen(Freeze(Color.FromArgb(0x40, 0, 0, 0)), 0.5);

	private static readonly Pen ThumbShade = new Pen(Freeze(Color.FromArgb(0x30, 0, 0, 0)), 1.5);

	private static readonly Pen FocusPen = new Pen(SettingsWindow.Look.FocusRing, 3.0);

	private static readonly Brush Tick = Freeze(Color.FromArgb(0x59, 255, 255, 255));

	private const double TrackHeight = 4.0;

	private const double ThumbRadius = 8.0;

	// Ranges with this many steps or fewer get a tick mark per step.
	private const int MaxTicks = 12;

	private readonly int _min;

	private readonly int _max;

	private int _value;

	private bool _dragging;

	public int Value
	{
		get
		{
			return _value;
		}
		set
		{
			int num = Math.Clamp(value, _min, _max);
			if (num != _value)
			{
				int before = _value;
				_value = num;
				InvalidateVisual();
				this.ValueChanged?.Invoke(num);
				if (System.Windows.Automation.Peers.UIElementAutomationPeer.FromElement(this) is SliderPeer peer)
				{
					peer.Changed(before, num);
				}
			}
		}
	}

	private double TrackLeft => ThumbRadius;

	private double TrackRight => base.ActualWidth - ThumbRadius;

	private bool Stepped => _max - _min > 0 && _max - _min <= MaxTicks;

	public event Action<int>? ValueChanged;

	// UI Automation: a slider with its range and value, so a screen reader reads "Size, slider, 100" and can
	// set it (WCAG 4.1.2). The row's title names it (SettingsWindow.NameControl does not reach a
	// FrameworkElement, so the row sets AutomationProperties.Name where it builds the slider).
	protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer()
	{
		return new SliderPeer(this);
	}

	private sealed class SliderPeer : System.Windows.Automation.Peers.FrameworkElementAutomationPeer, System.Windows.Automation.Provider.IRangeValueProvider
	{
		public SliderPeer(GlassSlider owner)
			: base(owner)
		{
		}

		private GlassSlider Slider => (GlassSlider)base.Owner;

		protected override System.Windows.Automation.Peers.AutomationControlType GetAutomationControlTypeCore()
		{
			return System.Windows.Automation.Peers.AutomationControlType.Slider;
		}

		protected override string GetClassNameCore()
		{
			return "GlassSlider";
		}

		protected override bool IsKeyboardFocusableCore()
		{
			return true;
		}

		public override object GetPattern(System.Windows.Automation.Peers.PatternInterface patternInterface)
		{
			if (patternInterface == System.Windows.Automation.Peers.PatternInterface.RangeValue)
			{
				return this;
			}
			return base.GetPattern(patternInterface);
		}

		public double Value => Slider._value;

		public double Minimum => Slider._min;

		public double Maximum => Slider._max;

		public double SmallChange => 1.0;

		public double LargeChange => Math.Max(1, (Slider._max - Slider._min) / 10);

		public bool IsReadOnly => !Slider.IsEnabled;

		public void SetValue(double value)
		{
			Slider.Value = (int)Math.Round(value);
		}

		public void Changed(int before, int after)
		{
			RaisePropertyChangedEvent(System.Windows.Automation.RangeValuePatternIdentifiers.ValueProperty, (double)before, (double)after);
		}
	}

	public static void UseAccent(Color color)
	{
		Fill = Freeze(color);
	}

	public static void UseAccent(Brush brush)
	{
		Fill = brush;
	}

	public GlassSlider(int value, int min, int max)
	{
		_min = min;
		_max = max;
		_value = Math.Clamp(value, min, max);
		base.Width = SettingsWindow.Look.SliderWidth;
		base.Height = Stepped ? 26.0 : 20.0;
		base.Focusable = true;
		base.Cursor = Cursors.Hand;
		base.FocusVisualStyle = null;
		foreach (Pen pen in new Pen[3] { ThumbEdge, ThumbShade, FocusPen })
		{
			if (!pen.IsFrozen)
			{
				pen.Freeze();
			}
		}
		base.IsEnabledChanged += delegate
		{
			base.Opacity = (base.IsEnabled ? 1.0 : SettingsWindow.Look.DisabledOpacity);
		};
	}

	private void SetFromX(double x)
	{
		double num = Math.Clamp((x - TrackLeft) / Math.Max(1.0, TrackRight - TrackLeft), 0.0, 1.0);
		Value = (int)Math.Round((double)_min + num * (double)(_max - _min));
	}

	protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
	{
		Focus();
		_dragging = true;
		CaptureMouse();
		SetFromX(e.GetPosition(this).X);
		e.Handled = true;
	}

	protected override void OnMouseMove(MouseEventArgs e)
	{
		if (_dragging)
		{
			SetFromX(e.GetPosition(this).X);
		}
	}

	protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
	{
		_dragging = false;
		ReleaseMouseCapture();
		e.Handled = true;
	}

	protected override void OnLostMouseCapture(MouseEventArgs e)
	{
		_dragging = false;
		base.OnLostMouseCapture(e);
	}

	protected override void OnKeyDown(KeyEventArgs e)
	{
		int num = ((!Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) ? 1 : 10);
		switch (e.Key)
		{
		case Key.Left:
		case Key.Down:
			Value -= num;
			e.Handled = true;
			break;
		case Key.Up:
		case Key.Right:
			Value += num;
			e.Handled = true;
			break;
		case Key.Home:
			Value = _min;
			e.Handled = true;
			break;
		case Key.End:
			Value = _max;
			e.Handled = true;
			break;
		}
	}

	protected override void OnRender(DrawingContext dc)
	{
		double num = (Stepped ? 10.0 : (base.ActualHeight / 2.0));
		double trackLeft = TrackLeft;
		double trackRight = TrackRight;
		double num2 = (double)(_value - _min) / (double)Math.Max(1, _max - _min);
		double num3 = trackLeft + num2 * (trackRight - trackLeft);
		double half = TrackHeight / 2.0;
		dc.DrawRectangle(Brushes.Transparent, null, new Rect(0.0, 0.0, base.ActualWidth, base.ActualHeight));
		if (Stepped)
		{
			int steps = _max - _min;
			for (int i = 0; i <= steps; i++)
			{
				double x = Math.Round(trackLeft + (trackRight - trackLeft) * i / steps) - 0.5;
				dc.DrawRectangle(Tick, null, new Rect(x, num + ThumbRadius + 2.0, 1.0, 4.0));
			}
		}
		dc.DrawRoundedRectangle(Well, null, new Rect(trackLeft, num - half, trackRight - trackLeft, TrackHeight), half, half);
		if (num3 > trackLeft)
		{
			dc.DrawRoundedRectangle(Fill, null, new Rect(trackLeft, num - half, num3 - trackLeft, TrackHeight), half, half);
		}
		if (base.IsKeyboardFocused)
		{
			dc.DrawEllipse(null, FocusPen, new Point(num3, num), ThumbRadius + 1.5, ThumbRadius + 1.5);
		}
		dc.DrawEllipse(null, ThumbShade, new Point(num3, num + 0.75), ThumbRadius - 0.5, ThumbRadius - 0.5);
		dc.DrawEllipse(Knob, ThumbEdge, new Point(num3, num), ThumbRadius, ThumbRadius);
	}

	protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
	{
		InvalidateVisual();
		base.OnGotKeyboardFocus(e);
	}

	protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
	{
		InvalidateVisual();
		base.OnLostKeyboardFocus(e);
	}

	private static Brush Freeze(Color color)
	{
		SolidColorBrush solidColorBrush = new SolidColorBrush(color);
		solidColorBrush.Freeze();
		return solidColorBrush;
	}
}
