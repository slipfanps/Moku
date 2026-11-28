using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Moku.Core.Widgets;

namespace Moku.Services;

internal sealed class SiteChecker : IDisposable
{
	private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1L);

	private readonly HttpClient _http = new HttpClient(new SocketsHttpHandler
	{
		AllowAutoRedirect = true,
		MaxAutomaticRedirections = 5
	})
	{
		Timeout = TimeSpan.FromSeconds(10L)
	};

	private readonly Timer _timer;

	private volatile IReadOnlyList<SiteStatus> _sites = Array.Empty<SiteStatus>();

	private int _busy;

	private bool _wanted;

	public IReadOnlyList<SiteStatus> Sites => _sites;

	public bool Wanted
	{
		get
		{
			return _wanted;
		}
		set
		{
			if (_wanted != value)
			{
				_wanted = value;
				_timer.Change(value ? TimeSpan.Zero : Timeout.InfiniteTimeSpan, value ? Interval : Timeout.InfiniteTimeSpan);
			}
		}
	}

	public event Action? Changed;

	public SiteChecker()
	{
		_timer = new Timer(delegate(object? _)
		{
			_ = CheckAllAsync();
		}, null, -1, -1);
		_http.DefaultRequestHeaders.UserAgent.ParseAdd("Moku/0.1 (+https://moku.com)");
	}

	public void Configure(IReadOnlyList<Uri> sites)
	{
		IReadOnlyList<SiteStatus> known = _sites;
		if (known.Select((SiteStatus s) => s.Site).SequenceEqual(sites))
		{
			return;
		}
		List<SiteStatus> list = new List<SiteStatus>();
		list.AddRange(sites.Select((Uri site) => known.FirstOrDefault((SiteStatus k) => k.Site == site) ?? new SiteStatus(site, Array.Empty<SiteCheck>())));
		_sites = new global::_003C_003Ez__ReadOnlyList<SiteStatus>(list);
		if (_wanted)
		{
			_timer.Change(TimeSpan.Zero, Interval);
		}
		this.Changed?.Invoke();
	}

	private async Task CheckAllAsync()
	{
		if (Interlocked.Exchange(ref _busy, 1) == 1)
		{
			return;
		}
		try
		{
			IReadOnlyList<SiteStatus> sites = _sites;
			SiteCheck[] checks = await Task.WhenAll(sites.Select((SiteStatus s) => CheckAsync(s.Site)));
			SiteChecker siteChecker = this;
			List<SiteStatus> list = new List<SiteStatus>();
			list.AddRange(_sites.Select(delegate(SiteStatus s)
			{
				int num = sites.Select((SiteStatus x) => x.Site).ToList().IndexOf(s.Site);
				return (num < 0) ? s : s.Add(checks[num]);
			}));
			siteChecker._sites = new global::_003C_003Ez__ReadOnlyList<SiteStatus>(list);
			this.Changed?.Invoke();
		}
		finally
		{
			Interlocked.Exchange(ref _busy, 0);
		}
	}

	private async Task<SiteCheck> CheckAsync(Uri site)
	{
		Stopwatch clock = Stopwatch.StartNew();
		try
		{
			using HttpResponseMessage head = await _http.SendAsync(new HttpRequestMessage(HttpMethod.Head, site), HttpCompletionOption.ResponseHeadersRead);
			HttpResponseMessage httpResponseMessage = head;
			HttpResponseMessage httpResponseMessage2 = null;
			int statusCode = (int)head.StatusCode;
			if ((statusCode == 405 || statusCode == 501) ? true : false)
			{
				httpResponseMessage = (httpResponseMessage2 = await _http.SendAsync(new HttpRequestMessage(HttpMethod.Get, site), HttpCompletionOption.ResponseHeadersRead));
			}
			using (httpResponseMessage2)
			{
				int statusCode2 = (int)httpResponseMessage.StatusCode;
				return new SiteCheck(statusCode2 < 400, statusCode2, clock.Elapsed.TotalMilliseconds, DateTimeOffset.Now);
			}
		}
		catch (Exception ex) when (((ex is HttpRequestException || ex is TaskCanceledException || ex is InvalidOperationException) ? 1 : 0) != 0)
		{
			return new SiteCheck(Up: false, null, null, DateTimeOffset.Now);
		}
	}

	public void Dispose()
	{
		_timer.Dispose();
		_http.Dispose();
	}
}
