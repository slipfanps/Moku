using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Moku.Core.Widgets;

namespace Moku.Services;

internal sealed class CalendarService : IDisposable
{
	private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(30L);

	private static readonly TimeSpan LookAhead = TimeSpan.FromDays(7);

	private static readonly TimeSpan FullReadEvery = TimeSpan.FromHours(6);

	private const int MaxIcsChars = 33554432;

	private readonly HttpClient _http = new HttpClient
	{
		Timeout = TimeSpan.FromSeconds(15L)
	};

	private readonly Timer _timer;

	private string _source = "";

	private volatile IReadOnlyList<CalendarEvent> _events = Array.Empty<CalendarEvent>();

	private volatile string _lastError = "";

	private int _refreshing;

	private volatile int _version;

	private int _readVersion = -1;

	private EntityTagHeaderValue? _etag;

	private DateTimeOffset? _lastModified;

	private DateTime _fileWritten;

	private DateTime _readAt;

	public IReadOnlyList<CalendarEvent> Events => _events;

	public string LastError => _lastError;

	public event Action? Changed;

	public CalendarService()
	{
		_timer = new Timer(delegate(object? _)
		{
			_ = RefreshAsync();
		}, null, -1, -1);
		_http.DefaultRequestHeaders.UserAgent.ParseAdd("Moku/0.1 (+https://moku.com)");
	}

	public void SetSource(string source)
	{
		source = source.Trim();
		if (!(source == _source))
		{
			_source = source;
			_version++;
			_events = Array.Empty<CalendarEvent>();
			_lastError = "";
			if (source.Length == 0)
			{
				_timer.Change(-1, -1);
				RaiseChanged();
			}
			else
			{
				_timer.Change(TimeSpan.Zero, RefreshInterval);
			}
		}
	}

	public IReadOnlyList<CalendarEvent> Upcoming(DateTimeOffset now, int max)
	{
		return _events.Where((CalendarEvent e) => e.End > now).Take(max).ToArray();
	}

	private static string? WebAddress(string source)
	{
		if (source.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase))
		{
			return "https://" + source.Substring("webcal://".Length);
		}
		if (source.StartsWith("webcals://", StringComparison.OrdinalIgnoreCase))
		{
			return "https://" + source.Substring("webcals://".Length);
		}
		if (!source.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !source.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}
		return source;
	}

	private async Task RefreshAsync()
	{
		string source = _source;
		int version = _version;
		if (source.Length == 0 || Interlocked.Exchange(ref _refreshing, 1) == 1)
		{
			return;
		}
		try
		{
			bool full = version != _readVersion || DateTime.UtcNow - _readAt > FullReadEvery;
			if (version != _readVersion)
			{
				_etag = null;
				_lastModified = null;
				_fileWritten = default(DateTime);
			}
			string text = WebAddress(source);
			string text2 = ((text == null) ? (await ReadFileAsync(source, full)) : (await FetchAsync(text, full)));
			string text3 = text2;
			if (text3 == null)
			{
				_lastError = "";
				return;
			}
			DateTimeOffset now = DateTimeOffset.Now;
			IReadOnlyList<CalendarEvent> events = IcsCalendar.Parse(text3, now.AddDays(-1.0), now + LookAhead);
			if (version != _version)
			{
				return;
			}
			_events = events;
			_readVersion = version;
			_readAt = DateTime.UtcNow;
			_lastError = "";
		}
		catch (Exception ex)
		{
			_lastError = ex.Message;
			Log.Write("Calendar refresh failed: " + ex.Message);
		}
		finally
		{
			Interlocked.Exchange(ref _refreshing, 0);
			if (version != _version)
			{
				Task.Run((Func<Task?>)RefreshAsync);
			}
		}
		RaiseChanged();
	}

	private async Task<string?> FetchAsync(string url, bool full)
	{
		using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, url);
		if (!full && _etag != null)
		{
			request.Headers.IfNoneMatch.Add(_etag);
		}
		else if (!full)
		{
			DateTimeOffset? lastModified = _lastModified;
			if (lastModified.HasValue)
			{
				DateTimeOffset valueOrDefault = lastModified.GetValueOrDefault();
				request.Headers.IfModifiedSince = valueOrDefault;
			}
		}
		using HttpResponseMessage response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
		if (response.StatusCode == HttpStatusCode.NotModified)
		{
			return null;
		}
		response.EnsureSuccessStatusCode();
		if (response.Content.Headers.ContentLength > 33554432)
		{
			throw new InvalidDataException("the calendar is too large");
		}
		string result;
		await using (Stream stream = await response.Content.ReadAsStreamAsync())
		{
			string text = await ReadCappedAsync(new StreamReader(stream));
			_etag = response.Headers.ETag;
			_lastModified = response.Content.Headers.LastModified;
			result = text;
		}
		return result;
	}

	private async Task<string?> ReadFileAsync(string path, bool full)
	{
		DateTime written = File.GetLastWriteTimeUtc(path);
		if (!full && written == _fileWritten)
		{
			return null;
		}
		string result;
		await using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 65536, useAsync: true))
		{
			string text = await ReadCappedAsync(new StreamReader(stream));
			_fileWritten = written;
			result = text;
		}
		return result;
	}

	private static async Task<string> ReadCappedAsync(StreamReader reader)
	{
		using (reader)
		{
			StringBuilder text = new StringBuilder();
			char[] buffer = new char[16384];
			int num;
			while ((num = await reader.ReadAsync(buffer.AsMemory())) > 0)
			{
				if (text.Length + num > 33554432)
				{
					throw new InvalidDataException("the calendar is too large");
				}
				text.Append(buffer, 0, num);
			}
			return text.ToString();
		}
	}

	private void RaiseChanged()
	{
		try
		{
			this.Changed?.Invoke();
		}
		catch (Exception ex)
		{
			Log.Write("Calendar change handler: " + ex.Message);
		}
	}

	public void Dispose()
	{
		_timer.Dispose();
		_http.Dispose();
	}
}
