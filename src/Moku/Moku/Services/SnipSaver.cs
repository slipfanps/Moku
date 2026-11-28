using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Moku.Core.Integrations;

namespace Moku.Services;

internal static class SnipSaver
{
	private const uint CF_DIB = 8u;

	private static readonly TimeSpan WatchFor = TimeSpan.FromSeconds(60L);

	private static int _watching;

	[DllImport("user32.dll")]
	private static extern uint GetClipboardSequenceNumber();

	[DllImport("user32.dll")]
	private static extern bool IsClipboardFormatAvailable(uint format);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool OpenClipboard(nint owner);

	[DllImport("user32.dll")]
	private static extern bool CloseClipboard();

	[DllImport("user32.dll")]
	private static extern nint GetClipboardData(uint format);

	[DllImport("kernel32.dll")]
	private static extern nint GlobalLock(nint memory);

	[DllImport("kernel32.dll")]
	private static extern bool GlobalUnlock(nint memory);

	[DllImport("kernel32.dll")]
	private static extern nuint GlobalSize(nint memory);

	public static void Watch(Action<string> saved)
	{
		if (Interlocked.Exchange(ref _watching, 1) == 1)
		{
			return;
		}
		uint start = GetClipboardSequenceNumber();
		DateTime startedAt = DateTime.Now;
		Task.Run(async delegate
		{
			_ = 1;
			try
			{
				DateTime until = DateTime.UtcNow + WatchFor;
				while (DateTime.UtcNow < until)
				{
					await Task.Delay(250);
					if (GetClipboardSequenceNumber() != start)
					{
						if (IsClipboardFormatAvailable(8u))
						{
							await Task.Delay(1500);
							string text = Keep(startedAt);
							if (text != null)
							{
								saved(text);
							}
						}
						break;
					}
				}
			}
			catch (Exception ex)
			{
				Log.Write("Snip save: " + ex.Message);
			}
			finally
			{
				Interlocked.Exchange(ref _watching, 0);
			}
		});
	}

	private static string? Keep(DateTime since)
	{
		Directory.CreateDirectory(CaptureGallery.ScreenshotFolder);
		string text = FreeName(CaptureGallery.ScreenshotFolder, CaptureFiles.SnipName(DateTime.Now));
		string text2 = SnippingToolCopy(since);
		if (text2 != null)
		{
			File.Move(text2, Path.ChangeExtension(text, Path.GetExtension(text2)));
			Log.Write("Snip kept: " + Path.GetFileName(text));
			return Path.ChangeExtension(text, Path.GetExtension(text2));
		}
		byte[] array = ReadDib();
		if (array == null)
		{
			return null;
		}
		string text3 = text + ".part";
		using (MemoryStream stream = new MemoryStream(BitmapFile(array)))
		{
			using Bitmap bitmap = new Bitmap(stream);
			bitmap.Save(text3, ImageFormat.Png);
		}
		File.Move(text3, text);
		Log.Write("Snip saved: " + Path.GetFileName(text));
		return text;
	}

	private static string? SnippingToolCopy(DateTime since)
	{
		try
		{
			return (from f in new DirectoryInfo(CaptureGallery.ScreenshotFolder).EnumerateFiles()
				where f.CreationTime >= since.AddSeconds(-1.0) && !f.Name.StartsWith("Snip ", StringComparison.OrdinalIgnoreCase) && CaptureFiles.KindOf(f.Name, inRecordings: false).HasValue
				orderby f.CreationTime descending
				select f).FirstOrDefault()?.FullName;
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			return null;
		}
	}

	private static string FreeName(string folder, string name)
	{
		string text = Path.Combine(folder, name);
		int num = 2;
		while (File.Exists(text))
		{
			text = Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(name)} ({num}){Path.GetExtension(name)}");
			num++;
		}
		return text;
	}

	private static byte[]? ReadDib()
	{
		for (int i = 0; i < 5; i++)
		{
			if (OpenClipboard(0))
			{
				break;
			}
			if (i == 4)
			{
				return null;
			}
			Thread.Sleep(60);
		}
		try
		{
			nint clipboardData = GetClipboardData(8u);
			if (clipboardData == 0)
			{
				return null;
			}
			nint num = GlobalLock(clipboardData);
			if (num == 0)
			{
				return null;
			}
			try
			{
				int num2 = (int)GlobalSize(clipboardData);
				if (num2 < 40)
				{
					return null;
				}
				byte[] array = new byte[num2];
				Marshal.Copy(num, array, 0, num2);
				return array;
			}
			finally
			{
				GlobalUnlock(clipboardData);
			}
		}
		finally
		{
			CloseClipboard();
		}
	}

	private static byte[] BitmapFile(byte[] dib)
	{
		int num = BitConverter.ToInt32(dib, 0);
		ushort num2 = BitConverter.ToUInt16(dib, 14);
		int num3 = BitConverter.ToInt32(dib, 16);
		int num4 = BitConverter.ToInt32(dib, 32);
		int num5 = ((num == 40) ? (num3 switch
		{
			3 => 12, 
			6 => 16, 
			_ => 0, 
		}) : 0);
		int num6 = num5;
		int num7 = ((num2 <= 8) ? (((num4 > 0) ? num4 : (1 << (int)num2)) * 4) : 0);
		byte[] array = new byte[14 + dib.Length];
		array[0] = 66;
		array[1] = 77;
		BitConverter.GetBytes(array.Length).CopyTo(array, 2);
		BitConverter.GetBytes(14 + num + num6 + num7).CopyTo(array, 10);
		dib.CopyTo(array, 14);
		return array;
	}
}
