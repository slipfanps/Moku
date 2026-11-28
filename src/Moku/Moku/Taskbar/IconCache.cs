using System;
using System.IO;
using Moku.Configuration;
using Moku.Core.Taskbar;
using SkiaSharp;

namespace Moku.Taskbar;

internal static class IconCache
{
	private static readonly string Folder = Path.Combine(AppPaths.DataDirectory, "icon-cache");

	private static readonly TimeSpan KeepFor = TimeSpan.FromDays(90);

	private static bool _pruned;

	public static SKImage? Read(string source, int pixels)
	{
		string text = PathFor(source, pixels);
		try
		{
			if (!File.Exists(text))
			{
				return null;
			}
			using SKBitmap sKBitmap = SKBitmap.Decode(text);
			if (sKBitmap == null || sKBitmap.Width <= 0)
			{
				return null;
			}
			return SKImage.FromPixelCopy(sKBitmap.Info, sKBitmap.GetPixels(), sKBitmap.RowBytes);
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			Log.Write("Taskbar: a kept icon could not be read: " + ex.Message);
			return null;
		}
	}

	public static bool Write(string source, int pixels, SKImage image)
	{
		string text = PathFor(source, pixels);
		try
		{
			using SKData sKData = image.Encode(SKEncodedImageFormat.Png, 100);
			if (sKData == null)
			{
				return false;
			}
			byte[] array = sKData.ToArray();
			if (File.Exists(text) && ((ReadOnlySpan<byte>)File.ReadAllBytes(text).AsSpan()).SequenceEqual((ReadOnlySpan<byte>)array))
			{
				File.SetLastWriteTimeUtc(text, DateTime.UtcNow);
				return false;
			}
			Directory.CreateDirectory(Folder);
			string text2 = text + ".tmp";
			File.WriteAllBytes(text2, array);
			File.Move(text2, text, overwrite: true);
			return true;
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			Log.Write("Taskbar: an icon could not be kept: " + ex.Message);
			return false;
		}
	}

	public static void Prune()
	{
		if (_pruned)
		{
			return;
		}
		_pruned = true;
		try
		{
			if (!Directory.Exists(Folder))
			{
				return;
			}
			DateTime dateTime = DateTime.UtcNow - KeepFor;
			foreach (string item in Directory.EnumerateFiles(Folder))
			{
				if (File.GetLastWriteTimeUtc(item) < dateTime || item.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
				{
					File.Delete(item);
				}
			}
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			Log.Write("Taskbar: old kept icons could not be removed: " + ex.Message);
		}
	}

	private static string PathFor(string source, int pixels)
	{
		return Path.Combine(Folder, IconQueue.CacheFileName(source, pixels));
	}
}
