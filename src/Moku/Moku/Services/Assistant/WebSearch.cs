using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace Moku.Services.Assistant;

internal sealed record SearchHit(string Title, string Url, string Snippet);

/// <summary>Short web answers through Tavily, Brave or a SearXNG instance, and opening results in the user's browser.</summary>
internal sealed class WebSearch : IDisposable
{
	private readonly HttpClient _http = new HttpClient
	{
		Timeout = TimeSpan.FromSeconds(12.0)
	};

	public WebSearch()
	{
		_http.DefaultRequestHeaders.UserAgent.ParseAdd("Moku-Assistant/1.0");
	}

	public static bool Configured(AssistantSettings s)
	{
		return s.SearchProvider switch
		{
			"tavily" => s.SearchKey.Length > 0,
			"brave" => s.SearchKey.Length > 0,
			"searxng" => s.SearchUrl.Trim().Length > 0,
			_ => false,
		};
	}

	/// <summary>(answer if the service wrote one, hits). Keys arrive unprotected.</summary>
	public async Task<(string Answer, IReadOnlyList<SearchHit> Hits)> Search(AssistantSettings s, string key, string query, CancellationToken cancel)
	{
		switch (s.SearchProvider)
		{
		case "tavily":
		{
			JsonObject jsonObject = new JsonObject
			{
				["query"] = query,
				["max_results"] = 5,
				["include_answer"] = true,
				["search_depth"] = "basic"
			};
			using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, "https://api.tavily.com/search")
			{
				Content = new StringContent(jsonObject.ToJsonString(), Encoding.UTF8, "application/json")
			};
			request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
			using HttpResponseMessage response = await _http.SendAsync(request, cancel).ConfigureAwait(continueOnCapturedContext: false);
			string text = await response.Content.ReadAsStringAsync(cancel).ConfigureAwait(continueOnCapturedContext: false);
			response.EnsureSuccessStatusCode();
			JsonNode? jsonNode = JsonNode.Parse(text);
			return (S(jsonNode?["answer"]), Hits(jsonNode?["results"] as JsonArray, "title", "url", "content"));
		}
		case "brave":
		{
			using HttpRequestMessage request2 = new HttpRequestMessage(HttpMethod.Get, "https://api.search.brave.com/res/v1/web/search?count=5&q=" + Uri.EscapeDataString(query));
			request2.Headers.TryAddWithoutValidation("X-Subscription-Token", key);
			request2.Headers.Accept.ParseAdd("application/json");
			using HttpResponseMessage response2 = await _http.SendAsync(request2, cancel).ConfigureAwait(continueOnCapturedContext: false);
			string text2 = await response2.Content.ReadAsStringAsync(cancel).ConfigureAwait(continueOnCapturedContext: false);
			response2.EnsureSuccessStatusCode();
			return ("", Hits(JsonNode.Parse(text2)?["web"]?["results"] as JsonArray, "title", "url", "description"));
		}
		case "searxng":
		{
			string requestUri = s.SearchUrl.Trim().TrimEnd('/') + "/search?format=json&q=" + Uri.EscapeDataString(query) + "&language=" + ((s.Language == "en") ? "en" : "ru");
			string text3 = await _http.GetStringAsync(requestUri, cancel).ConfigureAwait(continueOnCapturedContext: false);
			JsonNode? jsonNode2 = JsonNode.Parse(text3);
			string item = ((jsonNode2?["answers"] is JsonArray jsonArray && jsonArray.Count > 0) ? S(jsonArray[0]) : "");
			return (item, Hits(jsonNode2?["results"] as JsonArray, "title", "url", "content"));
		}
		default:
			return ("", Array.Empty<SearchHit>());
		}
	}

	private static string S(JsonNode? node)
	{
		try
		{
			return node?.GetValue<string>() ?? "";
		}
		catch (InvalidOperationException)
		{
			return "";
		}
	}

	private static IReadOnlyList<SearchHit> Hits(JsonArray? array, string title, string url, string snippet)
	{
		if (array == null)
		{
			return Array.Empty<SearchHit>();
		}
		return (from n in array.Take(5)
			select new SearchHit(StripTags(S(n?[title])), S(n?[url]), StripTags(S(n?[snippet]))) into h
			where h.Url.Length > 0
			select h).ToArray();
	}

	private static string StripTags(string text)
	{
		return System.Text.RegularExpressions.Regex.Replace(text, "<[^>]+>", "").Trim();
	}

	/// <summary>Opens a URL or a search for <paramref name="queryOrUrl"/> in the browser, profile and window the user chose.</summary>
	public static void Open(AssistantSettings s, string queryOrUrl)
	{
		string text = queryOrUrl.Trim();
		string text2 = ((text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || text.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) ? text : ((s.Language == "en" || s.Browser == "chrome") ? ("https://www.google.com/search?q=" + Uri.EscapeDataString(text)) : ("https://yandex.ru/search/?text=" + Uri.EscapeDataString(text))));
		try
		{
			string text3 = ((s.Browser == "default") ? null : BrowserExe(s.Browser));
			if (text3 == null)
			{
				Process.Start(new ProcessStartInfo(text2)
				{
					UseShellExecute = true
				})?.Dispose();
				return;
			}
			ProcessStartInfo processStartInfo = new ProcessStartInfo(text3)
			{
				UseShellExecute = false
			};
			if (s.Browser == "firefox")
			{
				if (s.BrowserProfile.Trim().Length > 0)
				{
					processStartInfo.ArgumentList.Add("-P");
					processStartInfo.ArgumentList.Add(s.BrowserProfile.Trim());
				}
				processStartInfo.ArgumentList.Add(s.BrowserNewWindow ? "-new-window" : "-new-tab");
			}
			else
			{
				if (s.BrowserProfile.Trim().Length > 0)
				{
					processStartInfo.ArgumentList.Add("--profile-directory=" + s.BrowserProfile.Trim());
				}
				if (s.BrowserNewWindow)
				{
					processStartInfo.ArgumentList.Add("--new-window");
				}
			}
			processStartInfo.ArgumentList.Add(text2);
			Process.Start(processStartInfo)?.Dispose();
		}
		catch (Exception ex)
		{
			Log.Write("Assistant: could not open the browser: " + ex.Message);
		}
	}

	internal static string? BrowserExe(string browser)
	{
		string text = browser switch
		{
			"chrome" => "chrome.exe",
			"edge" => "msedge.exe",
			"firefox" => "firefox.exe",
			"brave" => "brave.exe",
			"yandex" => "browser.exe",
			_ => "",
		};
		if (text.Length == 0)
		{
			return null;
		}
		RegistryKey[] array = new RegistryKey[2]
		{
			Registry.CurrentUser,
			Registry.LocalMachine
		};
		foreach (RegistryKey registryKey in array)
		{
			try
			{
				using RegistryKey registryKey2 = registryKey.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\App Paths\\" + text);
				if (registryKey2?.GetValue(null) is string text2 && File.Exists(text2.Trim('"')))
				{
					return text2.Trim('"');
				}
			}
			catch (Exception)
			{
			}
		}
		string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
		string folderPath2 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
		string folderPath3 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
		string[] array2 = browser switch
		{
			"yandex" => new string[1] { Path.Combine(folderPath, "Yandex", "YandexBrowser", "Application", "browser.exe") },
			"chrome" => new string[2]
			{
				Path.Combine(folderPath2, "Google", "Chrome", "Application", "chrome.exe"),
				Path.Combine(folderPath, "Google", "Chrome", "Application", "chrome.exe")
			},
			"edge" => new string[1] { Path.Combine(folderPath3, "Microsoft", "Edge", "Application", "msedge.exe") },
			"brave" => new string[1] { Path.Combine(folderPath2, "BraveSoftware", "Brave-Browser", "Application", "brave.exe") },
			"firefox" => new string[1] { Path.Combine(folderPath2, "Mozilla Firefox", "firefox.exe") },
			_ => Array.Empty<string>(),
		};
		return array2.FirstOrDefault(File.Exists);
	}

	public void Dispose()
	{
		_http.Dispose();
	}
}
