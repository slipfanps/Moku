using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Moku.Core.Media;

namespace Moku.Services;

internal sealed class LyricsService : IDisposable
{
	public sealed record Result(string Key, LyricSheet? Sheet, bool Pending, bool Failed = false);

	private sealed class Lookup
	{
		public readonly Dictionary<string, string?> Answers = new Dictionary<string, string>();

		public int Requests;
	}

	private static readonly TimeSpan Debounce = TimeSpan.FromSeconds(1.5);

	private static readonly TimeSpan ErrorQuiet = TimeSpan.FromSeconds(30L);

	private static readonly TimeSpan TooManyQuiet = TimeSpan.FromMinutes(2L);

	private const int CacheSize = 60;

	private const string Api = "https://lrclib.net/api/";

	private readonly HttpClient _http = new HttpClient
	{
		Timeout = TimeSpan.FromSeconds(15L)
	};

	private readonly object _gate = new object();

	private readonly Dictionary<string, LyricSheet> _cache = new Dictionary<string, LyricSheet>();

	private readonly LinkedList<string> _order = new LinkedList<string>();

	private CancellationTokenSource? _pending;

	private DateTimeOffset _quietUntil = DateTimeOffset.MinValue;

	private bool _enabled;

	private string _requested = "";

	private volatile Result _current = new Result("", null, Pending: false);

	public Result Current => _current;

	public event Action? Changed;

	public LyricsService()
	{
		string text = typeof(LyricsService).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";
		_http.DefaultRequestHeaders.UserAgent.ParseAdd("Moku/" + text + " (+https://moku.com)");
	}

	public void Configure(bool enabled)
	{
		lock (_gate)
		{
			if (_enabled == enabled)
			{
				return;
			}
			_enabled = enabled;
			if (enabled)
			{
				return;
			}
			CancelPending();
			_requested = "";
			_current = new Result("", null, Pending: false);
		}
		this.Changed?.Invoke();
	}

	public void Request(string key, string artist, string title, string album, TimeSpan duration)
	{
		CancellationTokenSource cancellationTokenSource = null;
		lock (_gate)
		{
			if (!_enabled || key == _requested)
			{
				return;
			}
			_requested = key;
			CancelPending();
			if (_cache.TryGetValue(key, out LyricSheet value))
			{
				_current = new Result(key, value, Pending: false);
			}
			else
			{
				bool failed = _current.Key == key && _current.Failed;
				_current = new Result(key, null, Pending: true, failed);
				cancellationTokenSource = (_pending = new CancellationTokenSource());
			}
		}
		this.Changed?.Invoke();
		if (cancellationTokenSource != null)
		{
			LookUpAsync(key, artist, title, album, duration, cancellationTokenSource);
		}
	}

	private void CancelPending()
	{
		try
		{
			_pending?.Cancel();
		}
		catch (ObjectDisposedException)
		{
		}
		_pending = null;
	}

	private async Task LookUpAsync(string key, string artist, string title, string album, TimeSpan duration, CancellationTokenSource cts)
	{
		try
		{
			await LookUpCoreAsync(key, artist, title, album, duration, cts.Token);
		}
		finally
		{
			lock (_gate)
			{
				if (_pending == cts)
				{
					_pending = null;
				}
			}
			cts.Dispose();
		}
	}

	private async Task LookUpCoreAsync(string key, string artist, string title, string album, TimeSpan duration, CancellationToken ct)
	{
		LyricSheet sheet = null;
		bool failed = false;
		try
		{
			await Task.Delay(Debounce, ct);
			bool flag;
			lock (_gate)
			{
				flag = DateTimeOffset.UtcNow < _quietUntil;
			}
			if (flag)
			{
				failed = true;
			}
			else
			{
				Lookup lookup = new Lookup();
				string value;
				(sheet, value) = await FindAsync(lookup, artist, title, album, duration, ct);
				Log.Write($"Lyrics: {(((object)sheet == null) ? "none found" : $"{sheet.Lines.Count} lines, {value}")} after {lookup.Requests} request(s), length {duration.TotalSeconds:0} s");
			}
		}
		catch (OperationCanceledException) when (ct.IsCancellationRequested)
		{
			return;
		}
		catch (Exception ex2)
		{
			Log.Write("Lyrics: " + ex2.Message);
			failed = true;
			lock (_gate)
			{
				if (_quietUntil < DateTimeOffset.UtcNow + ErrorQuiet)
				{
					_quietUntil = DateTimeOffset.UtcNow + ErrorQuiet;
				}
			}
		}
		lock (_gate)
		{
			if (_requested != key || _current.Key != key || !_current.Pending)
			{
				return;
			}
			if ((object)sheet != null)
			{
				Remember(key, sheet);
			}
			_current = new Result(key, sheet, Pending: false, failed);
			if (failed)
			{
				_requested = "";
			}
		}
		this.Changed?.Invoke();
	}

	private async Task<(LyricSheet? Sheet, string Form)> FindAsync(Lookup lookup, string artist, string title, string album, TimeSpan duration, CancellationToken ct)
	{
		foreach (LyricsQuery query in Lyrics.Queries(artist, title, album))
		{
			LyricSheet lyricSheet = ((query.Kind != 0) ? (await SearchAsync(lookup, query, duration, ct)) : (await GetAsync(lookup, query, duration, ct)));
			LyricSheet lyricSheet2 = lyricSheet;
			if ((object)lyricSheet2 != null)
			{
				return (Sheet: lyricSheet2, Form: query.Form);
			}
		}
		return (Sheet: null, Form: "");
	}

	private async Task<LyricSheet?> GetAsync(Lookup lookup, LyricsQuery query, TimeSpan duration, CancellationToken ct)
	{
		string text = await AskAsync(lookup, query.PathFor(duration), ct);
		if (text != null)
		{
			LyricSheet sheet = Lyrics.ParseLrclib(text);
			if ((object)sheet != null && Lyrics.IsUsable(sheet, duration))
			{
				if (!Lyrics.EndsEarly(sheet, duration))
				{
					return sheet;
				}
				LyricSheet lyricSheet = await SearchAsync(lookup, query with
				{
					Kind = LyricsQueryKind.Search,
					Album = ""
				}, duration, ct);
				return ((object)lyricSheet != null && Lyrics.TailGap(lyricSheet, duration) < Lyrics.TailGap(sheet, duration)) ? lyricSheet : sheet;
			}
		}
		return null;
	}

	private async Task<LyricSheet?> SearchAsync(Lookup lookup, LyricsQuery query, TimeSpan duration, CancellationToken ct)
	{
		string text = await AskAsync(lookup, query.PathFor(duration), ct);
		return (text == null) ? null : Lyrics.ParseLrclibSearch(text, duration, query.Match);
	}

	private async Task<string?> AskAsync(Lookup lookup, string query, CancellationToken ct)
	{
		if (lookup.Answers.TryGetValue(query, out string value))
		{
			return value;
		}
		string text = await SendAsync(lookup, query, ct);
		lookup.Answers[query] = text;
		return text;
	}

	private async Task<string?> SendAsync(Lookup lookup, string query, CancellationToken ct)
	{
		lookup.Requests++;
		HttpResponseMessage httpResponseMessage = await _http.GetAsync("https://lrclib.net/api/" + query, ct);
		if (httpResponseMessage.StatusCode == HttpStatusCode.ServiceUnavailable)
		{
			httpResponseMessage.Dispose();
			await Task.Delay(TimeSpan.FromSeconds(1.5), ct);
			lookup.Requests++;
			httpResponseMessage = await _http.GetAsync("https://lrclib.net/api/" + query, ct);
		}
		using (httpResponseMessage)
		{
			if (httpResponseMessage.StatusCode == HttpStatusCode.NotFound)
			{
				return null;
			}
			int statusCode = (int)httpResponseMessage.StatusCode;
			if (statusCode >= 400 && statusCode < 500 && httpResponseMessage.StatusCode != HttpStatusCode.TooManyRequests)
			{
				Log.Write($"Lyrics: LRCLIB refused a {query.Substring(0, query.IndexOf('?'))} request ({httpResponseMessage.StatusCode})");
				return null;
			}
			if (httpResponseMessage.StatusCode == HttpStatusCode.TooManyRequests || httpResponseMessage.StatusCode >= HttpStatusCode.InternalServerError)
			{
				TimeSpan timeSpan = TimeSpan.FromSeconds(Math.Clamp(((httpResponseMessage.StatusCode != HttpStatusCode.TooManyRequests) ? ErrorQuiet : (httpResponseMessage.Headers.RetryAfter?.Delta ?? TooManyQuiet)).TotalSeconds, 10.0, 600.0));
				lock (_gate)
				{
					_quietUntil = DateTimeOffset.UtcNow + timeSpan;
				}
				throw new HttpRequestException($"LRCLIB answered {httpResponseMessage.StatusCode}; trying again in {timeSpan.TotalSeconds:0} s");
			}
			httpResponseMessage.EnsureSuccessStatusCode();
			return await httpResponseMessage.Content.ReadAsStringAsync(ct);
		}
	}

	private void Remember(string key, LyricSheet sheet)
	{
		if (_cache.ContainsKey(key))
		{
			_order.Remove(key);
		}
		_cache[key] = sheet;
		_order.AddFirst(key);
		while (_order.Count > 60)
		{
			_cache.Remove(_order.Last.Value);
			_order.RemoveLast();
		}
	}

	public void Dispose()
	{
		lock (_gate)
		{
			CancelPending();
		}
		_http.Dispose();
	}
}
