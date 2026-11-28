using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Moku.Configuration;
using Moku.Core.Integrations;
using SkiaSharp;

namespace Moku.Services;

internal static class SiteLogos
{
	private const int MaxPage = 800000;

	private const int MaxImage = 2000000;

	private const int MaxTries = 6;

	private const int Enough = 96;

	private const int Saved = 128;

	public const int Small = 48;

	private static readonly HttpClient Http = CreateClient();

	public static string Folder => Path.Combine(AppPaths.DataDirectory, "webicons");

	private static HttpClient CreateClient()
	{
		HttpClient httpClient = new HttpClient(new SocketsHttpHandler
		{
			AutomaticDecompression = DecompressionMethods.All,
			ConnectTimeout = TimeSpan.FromSeconds(5L),
			UseCookies = false
		});
		httpClient.Timeout = TimeSpan.FromSeconds(8L);
		httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0 Safari/537.36");
		return httpClient;
	}

	public static async Task<string?> FetchAsync(string pageUrl, int atLeast, CancellationToken cancel = default(CancellationToken))
	{
		bool flag = !Uri.TryCreate(pageUrl, UriKind.Absolute, out Uri page);
		if (!flag)
		{
			string scheme = page.Scheme;
			bool flag2 = ((scheme == "http" || scheme == "https") ? true : false);
			flag = !flag2;
		}
		if (flag)
		{
			return null;
		}
		List<SiteIcons.Candidate> candidates = new List<SiteIcons.Candidate>();
		try
		{
			using HttpResponseMessage response = await Http.GetAsync(page, HttpCompletionOption.ResponseHeadersRead, cancel);
			if (response.IsSuccessStatusCode)
			{
				Uri final = response.RequestMessage?.RequestUri ?? page;
				string html = await ReadText(response, 800000, cancel);
				candidates.AddRange(SiteIcons.FromHtml(html, final));
				Uri manifest = SiteIcons.ManifestUrl(html, final);
				flag = (object)manifest != null;
				string json = default(string);
				if (flag)
				{
					json = await GetText(manifest, cancel);
					flag = json != null;
				}
				if (flag)
				{
					candidates.AddRange(SiteIcons.FromManifest(json, manifest));
				}
				page = final;
			}
		}
		catch (Exception ex) when (((ex is HttpRequestException || ex is TaskCanceledException || ex is IOException) ? 1 : 0) != 0)
		{
			Log.Write($"Site logo: {page.Host} page unreachable ({ex.Message})");
		}
		candidates.AddRange(SiteIcons.Defaults(page));
		SKBitmap best = null;
		try
		{
			foreach (SiteIcons.Candidate item in candidates.OrderByDescending((SiteIcons.Candidate c) => c.Score).DistinctBy((SiteIcons.Candidate c) => c.Url).Take(6))
			{
				SKBitmap sKBitmap = await GetImage(item.Url, cancel);
				if (sKBitmap != null)
				{
					if (best == null || Math.Min(sKBitmap.Width, sKBitmap.Height) > Math.Min(best.Width, best.Height))
					{
						best?.Dispose();
						best = sKBitmap;
					}
					else
					{
						sKBitmap.Dispose();
					}
					if (Math.Min(best.Width, best.Height) >= 96)
					{
						break;
					}
				}
			}
			if (best == null || Math.Min(best.Width, best.Height) <= atLeast)
			{
				return null;
			}
			return Save(best, page.Host);
		}
		finally
		{
			best?.Dispose();
		}
	}

	private static async Task<string?> GetText(Uri url, CancellationToken cancel)
	{
		_ = 1;
		try
		{
			using HttpResponseMessage response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancel);
			return (!response.IsSuccessStatusCode) ? null : (await ReadText(response, 800000, cancel));
		}
		catch (Exception ex) when (((ex is HttpRequestException || ex is TaskCanceledException || ex is IOException) ? 1 : 0) != 0)
		{
			return null;
		}
	}

	private static async Task<SKBitmap?> GetImage(Uri url, CancellationToken cancel)
	{
		_ = 1;
		try
		{
			using HttpResponseMessage response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancel);
			if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > 2000000)
			{
				return null;
			}
			byte[] array = await ReadBytes(response, 2000000, cancel);
			if (array.Length == 0)
			{
				return null;
			}
			SKBitmap sKBitmap = SKBitmap.Decode(array);
			if (sKBitmap == null || sKBitmap.Width < 8 || sKBitmap.Height < 8)
			{
				sKBitmap?.Dispose();
				return null;
			}
			return sKBitmap;
		}
		catch (Exception ex) when (((ex is HttpRequestException || ex is TaskCanceledException || ex is IOException) ? 1 : 0) != 0)
		{
			return null;
		}
	}

	private static string? Save(SKBitmap bitmap, string host)
	{
		try
		{
			float num = MathF.Min(1f, 128f / (float)Math.Max(bitmap.Width, bitmap.Height));
			using SKBitmap sKBitmap = ((num < 1f) ? bitmap.Resize(new SKImageInfo((int)MathF.Round((float)bitmap.Width * num), (int)MathF.Round((float)bitmap.Height * num)), new SKSamplingOptions(SKCubicResampler.Mitchell)) : bitmap.Copy());
			if (sKBitmap == null)
			{
				return null;
			}
			using SKImage sKImage = SKImage.FromBitmap(sKBitmap);
			using SKData sKData = sKImage.Encode(SKEncodedImageFormat.Png, 100);
			Directory.CreateDirectory(Folder);
			string text = Path.Combine(Folder, $"{host}-logo-{DateTime.Now:yyyyMMddHHmmss}.png");
			using FileStream target = File.Create(text);
			sKData.SaveTo(target);
			return text;
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			Log.Write("Site logo not saved: " + ex.Message);
			return null;
		}
	}

	private static async Task<string> ReadText(HttpResponseMessage response, int max, CancellationToken cancel)
	{
		byte[] bytes = await ReadBytes(response, max, cancel);
		return Encoding.UTF8.GetString(bytes);
	}

	private static async Task<byte[]> ReadBytes(HttpResponseMessage response, int max, CancellationToken cancel)
	{
		byte[] result;
		await using (Stream body = await response.Content.ReadAsStreamAsync(cancel))
		{
			using MemoryStream buffer = new MemoryStream();
			byte[] chunk = new byte[16384];
			int read = default(int);
			while (true)
			{
				bool flag = buffer.Length < max;
				if (flag)
				{
					int num;
					read = (num = await body.ReadAsync(chunk.AsMemory(0, (int)Math.Min(chunk.Length, max - buffer.Length)), cancel));
					flag = num > 0;
				}
				if (!flag)
				{
					break;
				}
				buffer.Write(chunk, 0, read);
			}
			result = buffer.ToArray();
		}
		return result;
	}
}
