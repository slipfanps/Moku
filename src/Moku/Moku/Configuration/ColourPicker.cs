using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Moku.Core.Widgets;

namespace Moku.Configuration;

internal sealed class ColourPicker : StackPanel
{
	private const double Size = 148.0;

	private const double MarkerSize = 16.0;

	private const double BarHeight = 14.0;

	private readonly Action<string> _picked;

	private readonly Ellipse _shade;

	private readonly Ellipse _marker;

	private readonly Canvas _wheel;

	private readonly Border _bar;

	private readonly Border _barMarker;

	private readonly Canvas _barArea;

	private readonly TextBlock _hex;

	private ColourWheel.Hsv _colour;

	// showHex: false where the caller puts an editable hex field under the wheel instead (the
	// settings window's "Other…" swatch popover).
	public ColourPicker(string startHex, Brush text, FontFamily font, Action<string> picked, bool showHex = true)
	{
		_picked = picked;
		_colour = ColourWheel.FromHex(startHex);
		base.Width = 148.0;
		_wheel = new Canvas
		{
			Width = 148.0,
			Height = 148.0,
			Background = Brushes.Transparent,
			Cursor = Cursors.Cross
		};
		Image image = new Image
		{
			Width = 148.0,
			Height = 148.0,
			Source = WheelPicture()
		};
		RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
		_shade = new Ellipse
		{
			Width = 148.0,
			Height = 148.0,
			Fill = Brushes.Black,
			IsHitTestVisible = false
		};
		_marker = NewMarker(16.0);
		_wheel.Children.Add(image);
		_wheel.Children.Add(_shade);
		_wheel.Children.Add(_marker);
		Track(_wheel, PickOnWheel);
		base.Children.Add(_wheel);
		_bar = new Border
		{
			Width = 148.0,
			Height = 14.0,
			CornerRadius = new CornerRadius(7.0),
			BorderBrush = new SolidColorBrush(Color.FromArgb(85, 128, 128, 128)),
			BorderThickness = new Thickness(1.0)
		};
		_barMarker = new Border
		{
			Width = 16.0,
			Height = 16.0,
			CornerRadius = new CornerRadius(8.0),
			BorderBrush = Brushes.White,
			BorderThickness = new Thickness(2.0),
			Background = Brushes.Transparent,
			IsHitTestVisible = false
		};
		_barArea = new Canvas
		{
			Width = 148.0,
			Height = 16.0,
			Background = Brushes.Transparent,
			Cursor = Cursors.SizeWE,
			Margin = new Thickness(0.0, 12.0, 0.0, 0.0)
		};
		Canvas.SetTop(_bar, 1.0);
		_barArea.Children.Add(_bar);
		_barArea.Children.Add(_barMarker);
		Track(_barArea, PickOnBar);
		base.Children.Add(_barArea);
		_hex = new TextBlock
		{
			Foreground = text,
			FontFamily = font,
			FontSize = 12.0,
			Margin = new Thickness(0.0, 8.0, 0.0, 0.0),
			HorizontalAlignment = HorizontalAlignment.Center,
			Visibility = (showHex ? Visibility.Visible : Visibility.Collapsed)
		};
		System.Windows.Documents.Typography.SetNumeralAlignment(_hex, FontNumeralAlignment.Tabular);
		base.Children.Add(_hex);
		Show();
	}

	private static Ellipse NewMarker(double size)
	{
		return new Ellipse
		{
			Width = size,
			Height = size,
			Stroke = Brushes.White,
			StrokeThickness = 2.0,
			IsHitTestVisible = false,
			Effect = new DropShadowEffect
			{
				BlurRadius = 3.0,
				ShadowDepth = 0.0,
				Opacity = 0.7
			}
		};
	}

	private static void Track(FrameworkElement area, Action<Point> pick)
	{
		area.MouseLeftButtonDown += delegate(object _, MouseButtonEventArgs e)
		{
			area.CaptureMouse();
			pick(e.GetPosition(area));
			e.Handled = true;
		};
		area.MouseMove += delegate(object _, MouseEventArgs e)
		{
			if (area.IsMouseCaptured)
			{
				pick(e.GetPosition(area));
			}
		};
		area.MouseLeftButtonUp += delegate
		{
			area.ReleaseMouseCapture();
		};
	}

	private void PickOnWheel(Point at)
	{
		(double Hue, double Saturation) tuple = ColourWheel.At(at.X - 74.0, at.Y - 74.0, 74.0);
		double item = tuple.Hue;
		double item2 = tuple.Saturation;
		_colour = _colour with
		{
			Hue = item,
			Saturation = item2,
			Value = ((_colour.Value < 0.05) ? 1.0 : _colour.Value)
		};
		Changed();
	}

	private void PickOnBar(Point at)
	{
		_colour = _colour with
		{
			Value = Math.Clamp(at.X / 148.0, 0.0, 1.0)
		};
		Changed();
	}

	private void Changed()
	{
		Show();
		_picked(ColourWheel.Hex(_colour));
	}

	private void Show()
	{
		var (num, num2) = ColourWheel.Position(_colour.Hue, _colour.Saturation, 74.0);
		Canvas.SetLeft(_marker, 74.0 + num - 8.0);
		Canvas.SetTop(_marker, 74.0 + num2 - 8.0);
		_shade.Opacity = 1.0 - _colour.Value;
		var (r, g, b) = ColourWheel.Rgb(_colour with
		{
			Value = 1.0
		});
		_bar.Background = new LinearGradientBrush(Colors.Black, Color.FromRgb(r, g, b), 0.0);
		Canvas.SetLeft(_barMarker, _colour.Value * 148.0 - 8.0);
		_hex.Text = ColourWheel.Hex(_colour);
	}

	private static WriteableBitmap? _wheelBitmap;

	private static WriteableBitmap WheelPicture()
	{
		if (_wheelBitmap != null)
		{
			return _wheelBitmap;
		}
		byte[] array = new byte[350464];
		double num = 148.0;
		for (int i = 0; i < 296; i++)
		{
			for (int j = 0; j < 296; j++)
			{
				double num2 = (double)j + 0.5 - num;
				double num3 = (double)i + 0.5 - num;
				double num4 = Math.Clamp(num - Math.Sqrt(num2 * num2 + num3 * num3), 0.0, 1.0);
				if (!(num4 <= 0.0))
				{
					(double Hue, double Saturation) tuple = ColourWheel.At(num2, num3, num);
					double item = tuple.Hue;
					double item2 = tuple.Saturation;
					(byte R, byte G, byte B) tuple2 = ColourWheel.Rgb(new ColourWheel.Hsv(item, item2, 1.0));
					byte item3 = tuple2.R;
					byte item4 = tuple2.G;
					byte item5 = tuple2.B;
					int num5 = (i * 296 + j) * 4;
					array[num5] = (byte)((double)(int)item5 * num4);
					array[num5 + 1] = (byte)((double)(int)item4 * num4);
					array[num5 + 2] = (byte)((double)(int)item3 * num4);
					array[num5 + 3] = (byte)(255.0 * num4);
				}
			}
		}
		WriteableBitmap writeableBitmap = new WriteableBitmap(296, 296, 96.0, 96.0, PixelFormats.Pbgra32, null);
		writeableBitmap.WritePixels(new Int32Rect(0, 0, 296, 296), array, 1184, 0);
		writeableBitmap.Freeze();
		_wheelBitmap = writeableBitmap;
		return writeableBitmap;
	}
}
