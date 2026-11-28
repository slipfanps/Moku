using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using Moku.Core.Widgets;

namespace Moku.Services;

internal sealed class TickerService : IDisposable
{
	private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(2L);

	private readonly HttpClient _http = new HttpClient
	{
		Timeout = TimeSpan.FromSeconds(15L)
	};

	private readonly Timer _timer;

	private string _symbols = "";

	private IReadOnlyList<PriceAlert> _alerts = Array.Empty<PriceAlert>();

	private readonly HashSet<PriceAlert> _armed = new HashSet<PriceAlert>();

	private volatile IReadOnlyList<Quote> _quotes = Array.Empty<Quote>();

	private volatile string _lastError = "";

	private volatile bool _locked;

	private volatile bool _shown = true;

	private long _fetchedAt;

	public IReadOnlyList<Quote> Quotes => _quotes;

	public string LastError => _lastError;

	public bool Enabled => _symbols.Length > 0;

	private bool Paused
	{
		get
		{
			if (!_locked)
			{
				if (!_shown)
				{
					return _alerts.Count == 0;
				}
				return false;
			}
			return true;
		}
	}

	public event Action? Changed;

	public event Action<string>? Alert;

	public TickerService()
	{
		_timer = new Timer(delegate(object? _)
		{
			_ = RefreshAsync();
		}, null, -1, -1);
		_http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 Moku/0.3 (+https://moku.com)");
		SystemEvents.SessionSwitch += OnSessionSwitch;
	}

	public void SetShown(bool shown)
	{
		if (_shown != shown)
		{
			_shown = shown;
			if (shown)
			{
				CatchUp();
			}
		}
	}

	private void OnSessionSwitch(object? sender, SessionSwitchEventArgs e)
	{
		SessionSwitchReason reason = e.Reason;
		if ((reason == SessionSwitchReason.ConsoleDisconnect || reason == SessionSwitchReason.RemoteDisconnect || reason == SessionSwitchReason.SessionLock) ? true : false)
		{
			_locked = true;
			return;
		}
		reason = e.Reason;
		if ((reason == SessionSwitchReason.ConsoleConnect || reason == SessionSwitchReason.RemoteConnect || reason == SessionSwitchReason.SessionUnlock) ? true : false)
		{
			_locked = false;
			CatchUp();
		}
	}

	private void CatchUp()
	{
		if (Paused || _symbols.Length == 0 || (double)(Environment.TickCount64 - Interlocked.Read(in _fetchedAt)) < RefreshInterval.TotalMilliseconds)
		{
			return;
		}
		try
		{
			_timer.Change(TimeSpan.Zero, RefreshInterval);
		}
		catch (ObjectDisposedException)
		{
		}
	}

	public void Configure(string text)
	{
		var (readOnlyList, text2) = PriceAlert.Parse(text.Trim());
		if (text2 == _symbols && readOnlyList.SequenceEqual(_alerts))
		{
			return;
		}
		_alerts = readOnlyList;
		lock (_armed)
		{
			_armed.Clear();
			foreach (PriceAlert item in readOnlyList)
			{
				_armed.Add(item);
			}
		}
		if (!(text2 == _symbols))
		{
			_symbols = text2;
			_quotes = Array.Empty<Quote>();
			_lastError = "";
			if (text2.Length == 0)
			{
				_timer.Change(-1, -1);
				this.Changed?.Invoke();
			}
			else
			{
				_timer.Change(TimeSpan.Zero, RefreshInterval);
			}
		}
	}

	private async Task RefreshAsync()
	{
		string symbols = _symbols;
		if (symbols.Length == 0 || Paused)
		{
			return;
		}
		Interlocked.Exchange(ref _fetchedAt, Environment.TickCount64);
		Ticker.FetchPlan plan = Ticker.Plan(symbols);
		List<Quote> quotes = new List<Quote>();
		try
		{
			if (plan.Crypto.Count > 0)
			{
				string text = string.Join(",", plan.Crypto.Select(Ticker.CoinId));
				quotes.AddRange(Ticker.ParseCoinGecko(await _http.GetStringAsync("https://api.coingecko.com/api/v3/simple/price?ids=" + text + "&vs_currencies=usd&include_24hr_change=true"), plan.Crypto));
			}
			foreach (string item in plan.Yahoo)
			{
				Quote quote = Ticker.ParseYahoo(await _http.GetStringAsync("https://query1.finance.yahoo.com/v8/finance/chart/" + Uri.EscapeDataString(item) + "?range=1d&interval=1d"));
				if ((object)quote != null)
				{
					quotes.Add(quote);
				}
			}
			_lastError = ((quotes.Count == 0) ? "No prices for those symbols" : "");
		}
		catch (Exception ex) when (((ex is HttpRequestException || ex is TaskCanceledException) ? 1 : 0) != 0)
		{
			_lastError = "Prices unavailable";
			Log.Write("Ticker fetch failed: " + ex.Message);
		}
		if (!(symbols != _symbols))
		{
			if (quotes.Count > 0 || (_lastError.Length > 0 && _quotes.Count == 0))
			{
				_quotes = quotes;
			}
			this.Changed?.Invoke();
			CheckAlerts(quotes);
		}
	}

	private void CheckAlerts(IReadOnlyList<Quote> quotes)
	{
		List<string> list = new List<string>();
		lock (_armed)
		{
			foreach (PriceAlert alert in _alerts)
			{
				Quote quote = quotes.FirstOrDefault((Quote q) => string.Equals(PriceAlert.Key(q.Symbol), alert.Symbol, StringComparison.OrdinalIgnoreCase));
				if ((object)quote != null)
				{
					bool flag = alert.IsTriggered(quote);
					if (flag && _armed.Remove(alert))
					{
						list.Add(alert.Describe(quote));
					}
					else if (!flag)
					{
						_armed.Add(alert);
					}
				}
			}
		}
		foreach (string item in list)
		{
			this.Alert?.Invoke(item);
		}
	}

	public void Dispose()
	{
		SystemEvents.SessionSwitch -= OnSessionSwitch;
		_timer.Dispose();
		_http.Dispose();
	}
}
