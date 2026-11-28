using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using Moku.Platform;

namespace Moku.Services;

internal static class Screenshot
{
	private const int SM_XVIRTUALSCREEN = 76;

	private const int SM_YVIRTUALSCREEN = 77;

	private const int SM_CXVIRTUALSCREEN = 78;

	private const int SM_CYVIRTUALSCREEN = 79;

	public static string Capture(string folder)
	{
		Directory.CreateDirectory(folder);
		int systemMetrics = GetSystemMetrics(76);
		int systemMetrics2 = GetSystemMetrics(77);
		int width = Math.Max(1, GetSystemMetrics(78));
		int height = Math.Max(1, GetSystemMetrics(79));
		using Bitmap bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
		using (Graphics graphics = Graphics.FromImage(bitmap))
		{
			graphics.CopyFromScreen(systemMetrics, systemMetrics2, 0, 0, bitmap.Size);
		}
		string text = Path.Combine(folder, $"Screenshot {DateTime.Now:yyyy-MM-dd HH-mm-ss}");
		string text2 = text + ".png";
		int num = 2;
		while (File.Exists(text2))
		{
			text2 = $"{text} ({num}).png";
			num++;
		}
		bitmap.Save(text2, ImageFormat.Png);
		return text2;
	}

	public static void Snip()
	{
		ShellKeys.Press(91, 16, 83);
	}

	[DllImport("user32.dll")]
	private static extern int GetSystemMetrics(int index);
}
