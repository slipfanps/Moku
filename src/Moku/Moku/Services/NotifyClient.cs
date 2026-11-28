using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;

namespace Moku.Services;

internal static class NotifyClient
{
	public static bool Send(string title, string body, int port = 47823)
	{
		return Get($"http://127.0.0.1:{port}/notify?title={Uri.EscapeDataString(title)}&body={Uri.EscapeDataString(body)}");
	}

	public static bool Tile(string id, string title, string value, string detail, string state, int port = 47823)
	{
		return Get($"http://127.0.0.1:{port}/tile?id={Uri.EscapeDataString(id)}&title={Uri.EscapeDataString(title)}&value={Uri.EscapeDataString(value)}&detail={Uri.EscapeDataString(detail)}&state={Uri.EscapeDataString(state)}");
	}

	public static bool Shelf(string path, int port = 47823)
	{
		return Get($"http://127.0.0.1:{port}/shelf?path={Uri.EscapeDataString(Path.GetFullPath(path))}");
	}

	public static bool Web(string site, int port = 47823)
	{
		return Get($"http://127.0.0.1:{port}/web?site={Uri.EscapeDataString(site)}");
	}

	public static bool Untile(string id, int port = 47823)
	{
		return Get($"http://127.0.0.1:{port}/tile?id={Uri.EscapeDataString(id)}&remove=1");
	}

	private static bool Get(string url)
	{
		try
		{
			using HttpClient httpClient = new HttpClient
			{
				Timeout = TimeSpan.FromSeconds(3L)
			};
			using HttpResponseMessage httpResponseMessage = httpClient.GetAsync(url).GetAwaiter().GetResult();
			if (httpResponseMessage.IsSuccessStatusCode)
			{
				return true;
			}
			Console.Error.WriteLine($"Moku refused the request: {httpResponseMessage.StatusCode}");
			return false;
		}
		catch (Exception ex) when (((ex is HttpRequestException || ex is TaskCanceledException) ? 1 : 0) != 0)
		{
			Console.Error.WriteLine("Moku is not running, or the notify endpoint is off in its settings.");
			return false;
		}
	}
}
