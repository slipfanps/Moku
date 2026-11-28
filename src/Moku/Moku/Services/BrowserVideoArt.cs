using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Automation;
using Moku.Core.Integrations;
using SkiaSharp;

namespace Moku.Services;

internal static class BrowserVideoArt
{
	private delegate bool EnumWindowsProc(nint window, nint data);

	private const string BrowserWindowClass = "Chrome_WidgetWin_1";

	private const int LetterboxSamples = 24;

	private const byte NearBlack = 22;

	private static readonly TimeSpan RetryAfter = TimeSpan.FromSeconds(10L);

	private static readonly HttpClient Http = CreateClient();

	private static readonly object Sync = new object();

	private static string _title = "";

	private static byte[]? _picture;

	private static DateTime _triedAt;

	private static bool _busy;

	private static (string Id, byte[] Picture)? _lastVideo;

	public static byte[]? Better(string? appId, string? title, byte[]? browserPicture, Action ready)
	{
		if (!VideoThumbnail.IsBrowser(appId) || string.IsNullOrWhiteSpace(title))
		{
			return null;
		}
		if (browserPicture != null && !IsSmall(browserPicture))
		{
			return null;
		}
		lock (Sync)
		{
			if (title == _title)
			{
				if (_picture != null)
				{
					return _picture;
				}
				if (_busy || DateTime.UtcNow - _triedAt < RetryAfter)
				{
					return null;
				}
			}
			_title = title;
			_picture = null;
			_triedAt = DateTime.UtcNow;
			_busy = true;
		}
		Task.Run(async delegate
		{
			byte[] found = null;
			try
			{
				found = await LookUpAsync(title);
			}
			catch (Exception ex)
			{
				Log.Write("Video picture: " + ex.Message);
			}
			lock (Sync)
			{
				_busy = false;
				if (title != _title)
				{
					return;
				}
				_picture = found;
			}
			if (found != null)
			{
				ready();
			}
		});
		return null;
	}

	private static async Task<byte[]?> LookUpAsync(string title)
	{
		string id = VideoThumbnail.YouTubeId(ReadAddress(title));
		if (id == null)
		{
			return null;
		}
		(string, byte[])? lastVideo = _lastVideo;
		if (lastVideo.HasValue)
		{
			(string, byte[]) valueOrDefault = lastVideo.GetValueOrDefault();
			if (valueOrDefault.Item1 == id)
			{
				return valueOrDefault.Item2;
			}
		}
		foreach (string item in VideoThumbnail.Addresses(id))
		{
			using HttpResponseMessage response = await Http.GetAsync(item).ConfigureAwait(continueOnCapturedContext: false);
			if (response.IsSuccessStatusCode)
			{
				byte[] array = WithoutBars(await response.Content.ReadAsByteArrayAsync().ConfigureAwait(continueOnCapturedContext: false));
				if (array != null)
				{
					_lastVideo = (id, array);
					return array;
				}
			}
		}
		return null;
	}

	private static string? ReadAddress(string title)
	{
		foreach (nint item in BrowserWindows())
		{
			if (VideoThumbnail.TitleMatches(WindowText(item), title))
			{
				AutomationElement automationElement = AutomationElement.FromHandle(item).FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit));
				if ((object)automationElement != null && automationElement.TryGetCurrentPattern(ValuePattern.Pattern, out var patternObject))
				{
					return ((ValuePattern)patternObject).Current.Value;
				}
			}
		}
		return null;
	}

	private static bool IsSmall(byte[] picture)
	{
		try
		{
			using SKData data = SKData.CreateCopy(picture);
			using SKCodec sKCodec = SKCodec.Create(data);
			return sKCodec == null || VideoThumbnail.IsSmall(sKCodec.Info.Width, sKCodec.Info.Height);
		}
		catch (Exception ex) when (((ex is ArgumentException || ex is InvalidOperationException) ? 1 : 0) != 0)
		{
			return true;
		}
	}

	private static byte[]? WithoutBars(byte[] jpeg)
	{
		using SKBitmap sKBitmap = SKBitmap.Decode(jpeg);
		if (sKBitmap == null)
		{
			return null;
		}
		int num = sKBitmap.Width * 9 / 16;
		int num2 = (sKBitmap.Height - num) / 2;
		if (num2 < 8 || !Dark(sKBitmap, 0, num2) || !Dark(sKBitmap, sKBitmap.Height - num2, sKBitmap.Height))
		{
			return jpeg;
		}
		using SKBitmap sKBitmap2 = new SKBitmap(sKBitmap.Width, num);
		if (!sKBitmap.ExtractSubset(sKBitmap2, SKRectI.Create(0, num2, sKBitmap.Width, num)))
		{
			return jpeg;
		}
		using SKImage sKImage = SKImage.FromBitmap(sKBitmap2);
		using SKData sKData = sKImage.Encode(SKEncodedImageFormat.Jpeg, 90);
		return sKData?.ToArray() ?? jpeg;
	}

	private static bool Dark(SKBitmap bitmap, int top, int bottom)
	{
		for (int i = 0; i < 24; i++)
		{
			int x = (int)(((double)i + 0.5) * (double)bitmap.Width / 24.0);
			int value = top + (bottom - top) * (i % 4 + 1) / 5;
			SKColor pixel = bitmap.GetPixel(x, Math.Clamp(value, 0, bitmap.Height - 1));
			if (pixel.Red > 22 || pixel.Green > 22 || pixel.Blue > 22)
			{
				return false;
			}
		}
		return true;
	}

	private static HttpClient CreateClient()
	{
		HttpClient httpClient = new HttpClient();
		httpClient.Timeout = TimeSpan.FromSeconds(6L);
		httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Moku");
		return httpClient;
	}

	[DllImport("user32.dll")]
	private static extern bool EnumWindows(EnumWindowsProc callback, nint data);

	[DllImport("user32.dll")]
	private static extern bool IsWindowVisible(nint window);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetClassNameW(nint window, StringBuilder name, int size);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetWindowTextW(nint window, StringBuilder text, int size);

	private static List<nint> BrowserWindows()
	{
		List<nint> found = new List<nint>();
		EnumWindows(delegate(nint window, nint _)
		{
			if (!IsWindowVisible(window))
			{
				return true;
			}
			StringBuilder stringBuilder = new StringBuilder(64);
			GetClassNameW(window, stringBuilder, stringBuilder.Capacity);
			if (stringBuilder.ToString() == "Chrome_WidgetWin_1")
			{
				found.Add(window);
			}
			return true;
		}, 0);
		return found;
	}

	private static string WindowText(nint window)
	{
		StringBuilder stringBuilder = new StringBuilder(512);
		GetWindowTextW(window, stringBuilder, stringBuilder.Capacity);
		return stringBuilder.ToString();
	}
}
