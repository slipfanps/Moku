using System.Windows;
using System.Windows.Media;

namespace Moku.Configuration;

// Design tokens for the settings window, after macOS Sequoia's System Settings (dark).
// Everything that draws settings UI takes its type, colour and spacing from here, so the look is
// changed in one place. Full spec: reports/settings-design-spec.md.
internal static partial class SettingsWindow
{
	internal static class Look
	{
		// Type: Inter 4.1 (SIL OFL, bundled in Assets/Fonts), the closest free face to SF Pro with full
		// Cyrillic; Inter Display for titles of 20 px and up. Segoe UI Variable is the fallback.
		public static readonly FontFamily Font = Bundled("Inter", "Segoe UI Variable Text, Segoe UI");

		public static readonly FontFamily DisplayFont = Bundled("Inter Display", "Segoe UI Variable Display, Segoe UI");

		private static FontFamily Bundled(string family, string fallback)
		{
			try
			{
				string folder = Moku.Scene.BrandFonts.Folder;
				if (System.IO.File.Exists(System.IO.Path.Combine(folder, "Inter-Regular.ttf")))
				{
					return new FontFamily(new System.Uri(folder.TrimEnd('\\') + "\\"), "./#" + family + ", " + fallback);
				}
			}
			catch (System.Exception ex)
			{
				Log.Write("Settings font " + family + ": " + ex.Message);
			}
			return new FontFamily(fallback);
		}

		public const double ToolbarTitleSize = 15.0;

		public const double HeroTitleSize = 22.0;

		public const double GroupTitleSize = 13.0;

		public const double RowLabelSize = 14.0;

		public const double SubtitleSize = 12.0;

		public const double ControlTextSize = 13.0;

		public const double CaptionSize = 12.0;

		public const double SidebarTextSize = 14.0;

		// Layout, on a 4 px grid.
		public const double SidebarWidth = 240.0;

		public const double ContentMaxWidth = 600.0;

		public const double ContentMargin = 20.0;

		public const double ToolbarHeight = 52.0;

		public const double CardRadius = 10.0;

		public const double CardPaddingX = 12.0;

		public const double RowPaddingY = 8.0;

		public const double RowMinHeight = 40.0;

		public const double RowMinHeightWithSubtitle = 54.0;

		public const double RowControlGap = 16.0;

		public const double HeaderToCard = 6.0;

		public const double CardToFooter = 6.0;

		public const double BlockGap = 20.0;

		public const double ControlHeight = 26.0;

		public const double ControlRadius = 6.0;

		public const double SidebarItemHeight = 32.0;

		public const double SidebarItemRadius = 6.0;

		public const double SidebarGroupGap = 12.0;

		public const double IconTileSize = 20.0;

		public const double IconTileRadius = 5.0;

		public const double SwitchWidth = 32.0;

		public const double SwitchHeight = 18.0;

		public const double SliderWidth = 200.0;

		public const double ValueColumnWidth = 40.0;

		public const double FieldWidth = 200.0;

		public const double WideFieldWidth = 280.0;

		public const double NumberFieldWidth = 56.0;

		// A row's subtitle is one short line, never cut: an English description longer than this (or of
		// more than one sentence) is help, not a subtitle, and opens from an (i) beside the title. A
		// translation too long for the row's width does the same.
		public const double SubtitleMaxChars = 56.0;

		// Colour swatches (accent, chat, desktop clock): 16 px circles 8 px apart; the chosen one gets a
		// 2 px ring 2 px out.
		public const double SwatchSize = 16.0;

		public const double SwatchGap = 8.0;

		public const double SwatchRingGap = 2.0;

		public const double SwatchRingWidth = 2.0;

		// Gaps between push buttons that sit side by side.
		public const double ButtonGap = 8.0;

		// Colour (dark), after Apple's dark system colours, checked against WCAG 2.2 (1.4.3 text 4.5:1,
		// 1.4.11 state indicators 3:1 against what is next to them). Ratios are against the card.
		public static readonly Brush ContentBackground = Solid(0x1C, 0x1C, 0x1E);

		public static readonly Brush SidebarFallback = Solid(0x23, 0x23, 0x25);

		public static readonly Color CardColor = Color.FromRgb(0x2C, 0x2C, 0x2E);

		public static readonly Brush CardFill = Solid(0x2C, 0x2C, 0x2E);

		public static readonly Brush CardBorder = Solid(0xFF, 0xFF, 0xFF, 0x14);

		public static readonly Brush Separator = Solid(0x54, 0x54, 0x58, 0x99);

		// #F5F5F7, 12.8:1; #EBEBF5 at 60 %, 5.3:1. Tertiary text (placeholders, empty lists, hints) is at 55 %,
		// 4.7:1 on the card and 5.2:1 on the window, so it still passes WCAG 1.4.3; Apple's 30 % (2.4:1) is
		// kept only for disabled text, which 1.4.3 exempts. Slightly cool, as Apple's labels are, not pure grey.
		public static readonly Brush TextPrimary = Solid(0xF5, 0xF5, 0xF7);

		public static readonly Brush TextSecondary = Solid(0xEB, 0xEB, 0xF5, 0x99);

		public static readonly Brush TextTertiary = Solid(0xEB, 0xEB, 0xF5, 0x8C);

		public static readonly Brush TextDisabled = Solid(0xEB, 0xEB, 0xF5, 0x4D);

		// Text on a light fill (the white primary button), 17:1 on #F5F5F7.
		public static readonly Color InkColor = Color.FromRgb(0x1D, 0x1D, 0x1F);

		// The control accent. With a colourful island accent, as in macOS, that one colour is the default
		// button, the selection, switches, sliders and the focus ring (SettingsWindow.UseControlAccent).
		// With Moku's default White (or any near-grey) the window goes "multicolour" instead, as macOS
		// does: a white primary button, green switches, a cyan focus ring, blue links, and the sidebar
		// selection in each page's own tile colour. On the settings thread these are live brushes, so a
		// new accent recolours open windows at once.
		public static readonly Color GraphiteAccent = Color.FromRgb(0x8E, 0x8E, 0x93);

		public static Color AccentColor = Color.FromRgb(0xF5, 0xF5, 0xF7);

		public static bool Multicolour = true;

		public static Brush Accent = Solid(0xF5, 0xF5, 0xF7);

		public static Brush AccentHover = Solid(0xFF, 0xFF, 0xFF);

		public static Brush AccentPressed = Solid(0xE5, 0xE5, 0xEA);

		public static Brush OnAccent = Solid(0x1D, 0x1D, 0x1F);

		// Switch on: systemGreen, 6.9:1 against the card, with a white knob.
		public static Brush SwitchOn = Solid(0x30, 0xD1, 0x58);

		public static Brush SliderFill = Solid(0xF5, 0xF5, 0xF7);

		// A selected row in a list table: systemGray2 with #F5F5F7 text in multicolour, else the accent.
		public static Brush Selection = Solid(0x63, 0x63, 0x66);

		// Keyboard focus: systemCyan at 70 %, 7:1; a text field's ring is the same colour at 45 %, with
		// a 1 px border in the full colour.
		public static Brush FocusRing = Solid(0x64, 0xD2, 0xFF, 0xB3);

		public static Brush FieldRing = Solid(0x64, 0xD2, 0xFF, 0x73);

		public static Brush FieldFocusBorder = Solid(0x64, 0xD2, 0xFF);

		// Links and other text in the accent: #409CFF, 4.9:1.
		public static Brush Link = Solid(0x40, 0x9C, 0xFF);

		// tertiaryFill (#767680 at 24 %); a little more on hover.
		public static readonly Brush ControlFill = Solid(0x76, 0x76, 0x80, 0x3D);

		public static readonly Brush ControlFillHover = Solid(0x76, 0x76, 0x80, 0x52);

		public static readonly Brush FieldBackground = Solid(0x1C, 0x1C, 0x1E);

		// A field's edge is what tells it apart from the card: white at 40 % over the field, 3.1:1 against
		// the card (WCAG 1.4.11).
		public static readonly Brush FieldBorder = Solid(0xFF, 0xFF, 0xFF, 0x66);

		// The hairline round a sheet, a popover or a lifted card (white at 12 %): decoration, not a control's edge.
		public static readonly Brush PanelEdge = Solid(0xFF, 0xFF, 0xFF, 0x1F);

		public const double FieldRadius = 7.0;

		public static readonly Brush SegmentTrack = Solid(0x76, 0x76, 0x80, 0x3D);

		// systemGray2 with #F5F5F7 text (5.5:1). The thumb alone is only 1.8:1 against the track, so it
		// carries a hairline of white at 45 %, 3.6:1 (WCAG 1.4.11: the selected state must show at 3:1).
		public static readonly Brush SegmentThumb = Solid(0x63, 0x63, 0x66);

		public static readonly Brush SegmentThumbEdge = Solid(0xFF, 0xFF, 0xFF, 0x73);

		// Switch off: #787880 at 36 %, white knob, and a 1 px edge of #EBEBF5 at 45 % (3.6:1 on the card)
		// so the track, and where the knob sits in it, stays visible.
		public static readonly Brush SwitchOff = Solid(0x78, 0x78, 0x80, 0x5C);

		public static readonly Brush SwitchOffEdge = Solid(0xEB, 0xEB, 0xF5, 0x73);

		public static readonly Brush RowHover = Solid(0xFF, 0xFF, 0xFF, 0x0A);

		public static readonly Brush SwatchRing = Solid(0xFF, 0xFF, 0xFF, 0x26);

		// A sidebar tile's inner ring, so an accent-coloured tile stays a tile on the selection fill.
		public static readonly Brush TileRing = Solid(0xFF, 0xFF, 0xFF, 0x40);

		// Checkbox and radio outline when off: #EBEBF5 at 50 %, 1.5 px, 4.2:1 on the card.
		public static readonly Brush CheckOutline = Solid(0xEB, 0xEB, 0xF5, 0x80);

		public static readonly Brush Green = Solid(0x30, 0xD1, 0x58);

		// Apple's accessible dark red (#FF6961): errors are text, and systemRed is only 4.1:1 on the card;
		// this one is 4.9:1.
		public static readonly Brush Red = Solid(0xFF, 0x69, 0x61);

		public static readonly Brush Warning = Solid(0xFF, 0x9F, 0x0A);

		// Pop-up menus (the open list of a pop-up button).
		public static readonly Brush MenuFill = Solid(0x2C, 0x2C, 0x2E);

		public static readonly Brush MenuBorder = Solid(0xFF, 0xFF, 0xFF, 0x1A);

		// A push button's hover and pressed overlays, laid over whatever fill it has.
		public static readonly Brush HoverOverlay = Solid(0xFF, 0xFF, 0xFF, 0x0F);

		public static readonly Brush PressedOverlay = Solid(0x00, 0x00, 0x00, 0x26);

		// Where headers, footers and intros start: the card's 1 px border plus its padding, so they line
		// up with the row text inside the card.
		public const double TextInset = CardPaddingX + 1.0;

		public const double DisabledOpacity = 0.4;

		// A colour the user picked that reads as a colour (not white, grey or black): switches and
		// sliders may wear it instead of the system blue.
		public static bool IsRealColour(Color c)
		{
			byte max = System.Math.Max(c.R, System.Math.Max(c.G, c.B));
			byte min = System.Math.Min(c.R, System.Math.Min(c.G, c.B));
			return max >= 64 && (max - min) / (double)max >= 0.3;
		}

		// Sidebar icon tiles (Sequoia style: white glyph on a coloured rounded square).
		public static Color TileColour(string page)
		{
			return page switch
			{
				"General" => Color.FromRgb(0x8E, 0x8E, 0x93),
				"Accessibility" => Color.FromRgb(0x0A, 0x84, 0xFF),
				"Appearance" => Color.FromRgb(0x5E, 0x5C, 0xE6),
				"Island" => Color.FromRgb(0x3A, 0x3A, 0x3C),
				"Taskbar" => Color.FromRgb(0x30, 0xB0, 0xC7),
				"Panels" => Color.FromRgb(0xFF, 0x9F, 0x0A),
				"Widgets" => Color.FromRgb(0xFF, 0xCC, 0x00),
				"Calls" => Color.FromRgb(0x30, 0xD1, 0x58),
				"Streaming" => Color.FromRgb(0xBF, 0x5A, 0xF2),
				"Gaming" => Color.FromRgb(0xFF, 0x45, 0x3A),
				"AI agents" => Color.FromRgb(0xFF, 0x37, 0x5F),
				"Assistant" => Color.FromRgb(0x00, 0xC7, 0xBE),
				"Tools" => Color.FromRgb(0xAC, 0x8E, 0x68),
				"Keys" => Color.FromRgb(0x63, 0x63, 0x66),
				"About" => Color.FromRgb(0x8E, 0x8E, 0x93),
				_ => Color.FromRgb(0x63, 0x63, 0x66)
			};
		}

		public static void Text(System.Windows.Controls.TextBlock block, double size, FontWeight weight, Brush brush, double lineHeight)
		{
			block.FontFamily = (size >= 20.0) ? DisplayFont : Font;
			block.FontSize = size;
			block.FontWeight = weight;
			block.Foreground = brush;
			block.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
			block.LineHeight = lineHeight;
		}

		private static Brush Solid(byte r, byte g, byte b, byte a = byte.MaxValue)
		{
			SolidColorBrush solidColorBrush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
			solidColorBrush.Freeze();
			return solidColorBrush;
		}
	}
}
