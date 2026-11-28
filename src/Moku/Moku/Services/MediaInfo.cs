using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Moku.Core.Activities;
using Windows.Storage;
using Windows.Storage.FileProperties;

namespace Moku.Services;

internal static class MediaInfo
{
	private static readonly string[] Video = new string[10] { ".mp4", ".mov", ".mkv", ".avi", ".webm", ".m4v", ".mxf", ".mpg", ".mpeg", ".wmv" };

	private static readonly string[] Image = new string[20]
	{
		".png", ".jpg", ".jpeg", ".jfif", ".jpe", ".tif", ".tiff", ".psd", ".dng", ".webp",
		".heic", ".gif", ".bmp", ".cr2", ".cr3", ".nef", ".arw", ".raf", ".orf", ".rw2"
	};

	public static bool IsMedia(string path)
	{
		if (!IsVideo(path))
		{
			return IsImage(path);
		}
		return true;
	}

	private static bool IsVideo(string path)
	{
		return Video.Any((string e) => path.EndsWith(e, StringComparison.OrdinalIgnoreCase));
	}

	private static bool IsImage(string path)
	{
		return Image.Any((string e) => path.EndsWith(e, StringComparison.OrdinalIgnoreCase));
	}

	public static async Task<string> DescribeAsync(string path)
	{
		_ = 3;
		try
		{
			StorageFile file = await StorageFile.GetFileFromPathAsync(path);
			string size = DownloadTracker.FormatSize((long)(await file.GetBasicPropertiesAsync()).Size);
			List<string> parts = new List<string>();
			if (IsVideo(path))
			{
				VideoProperties videoProperties = await file.Properties.GetVideoPropertiesAsync();
				if (videoProperties.Width != 0)
				{
					parts.Add($"{videoProperties.Width}x{videoProperties.Height}");
				}
				if (videoProperties.Duration > TimeSpan.Zero)
				{
					parts.Add(ExportTracker.FormatElapsed(videoProperties.Duration.TotalSeconds));
				}
				if (videoProperties.Bitrate != 0)
				{
					parts.Add($"{(double)videoProperties.Bitrate / 1000000.0:0.#} Mbps");
				}
			}
			else
			{
				ImageProperties imageProperties = await file.Properties.GetImagePropertiesAsync();
				if (imageProperties.Width != 0)
				{
					parts.Add($"{imageProperties.Width}x{imageProperties.Height}");
					double num = (double)imageProperties.Width * (double)imageProperties.Height / 1000000.0;
					if (num >= 1.0)
					{
						parts.Add($"{num:0.#} MP");
					}
				}
				if (!string.IsNullOrWhiteSpace(imageProperties.CameraModel))
				{
					parts.Add(imageProperties.CameraModel.Trim());
				}
			}
			parts.Add(size);
			return string.Join(", ", parts);
		}
		catch (Exception ex)
		{
			Log.Write("Media info unavailable for " + path + ": " + ex.Message);
			return "";
		}
	}
}
