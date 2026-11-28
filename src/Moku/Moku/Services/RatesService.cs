using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Moku.Core.Widgets;

namespace Moku.Services;

internal sealed class RatesService : IDisposable
{
	private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

	private readonly HttpClient _http = new HttpClient
	{
		Timeout = TimeSpan.FromSeconds(15L)
	};

	private readonly Timer _timer;

	private volatile RatesSnapshot _snapshot = RatesSnapshot.Empty;

	private (string Base, IReadOnlyList<string> Targets) _watch = (Base: "USD", Targets: Array.Empty<string>());

	private bool _wanted;

	public RatesSnapshot Snapshot => _snapshot;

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

	public RatesService()
	{
		_timer = new Timer(delegate(object? _)
		{
			_ = RefreshAsync();
		}, null, -1, -1);
		_http.DefaultRequestHeaders.UserAgent.ParseAdd("Moku/0.1 (+https://moku.com)");
	}

	public void Configure(string? watch)
	{
		(string, IReadOnlyList<string>) watch2 = WatchLists.ParseCurrencies(watch);
		if (!(watch2.Item1 == _watch.Base) || !watch2.Item2.SequenceEqual(_watch.Targets))
		{
			_watch = watch2;
			_snapshot = new RatesSnapshot(watch2.Item1, Array.Empty<RateLine>(), null, (watch2.Item2.Count == 0) ? "none" : "loading");
			if (_wanted)
			{
				_timer.Change(TimeSpan.Zero, Interval);
			}
			this.Changed?.Invoke();
		}
	}

	private async Task RefreshAsync()
	{
		string b;
		IReadOnlyList<string> targets;
		(b, targets) = _watch;
		if (targets.Count == 0)
		{
			return;
		}
		try
		{
			string value = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-9.0)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
			string requestUri = $"https://api.frankfurter.dev/v1/{value}..?base={b}&symbols={string.Join(",", targets)}";
			using JsonDocument jsonDocument = JsonDocument.Parse(await _http.GetStringAsync(requestUri));
			List<(DateOnly Day, JsonElement Rates)> list = (from d in jsonDocument.RootElement.GetProperty("rates").EnumerateObject()
				select (Day: DateOnly.ParseExact(d.Name, "yyyy-MM-dd", CultureInfo.InvariantCulture), Rates: d.Value) into d
				orderby d.Day
				select d).ToList();
			if (list.Count == 0)
			{
				throw new InvalidDataException("no rates in the answer");
			}
			List<RateLine> list2 = new List<RateLine>();
			foreach (string code in targets)
			{
				JsonElement value2;
				List<double> list3 = (from d in list
					where d.Rates.TryGetProperty(code, out value2)
					select d.Rates.GetProperty(code).GetDouble()).ToList();
				if (list3.Count == 0)
				{
					continue;
				}
				double? obj;
				if (list3.Count > 1)
				{
					if (list3[list3.Count - 2] > 0.0)
					{
						obj = (list3[list3.Count - 1] - list3[list3.Count - 2]) / list3[list3.Count - 2] * 100.0;
						goto IL_02ad;
					}
				}
				obj = null;
				goto IL_02ad;
				IL_02ad:
				double? changePercent = obj;
				list2.Add(new RateLine(code, list3[list3.Count - 1], changePercent, list3));
			}
			IReadOnlyList<string> readOnlyList = targets;
			var (text, readOnlyList2) = _watch;
			if (b != text || readOnlyList != readOnlyList2)
			{
				return;
			}
			_snapshot = new RatesSnapshot(b, list2, list[list.Count - 1].Item1, (list2.Count == 0) ? "unknown" : "");
		}
		catch (Exception ex)
		{
			Log.Write("Currency rates refresh failed: " + ex.Message);
			if (_snapshot.Lines.Count == 0)
			{
				_snapshot = _snapshot with
				{
					Note = "offline"
				};
			}
		}
		this.Changed?.Invoke();
	}

	public void Dispose()
	{
		_timer.Dispose();
		_http.Dispose();
	}
}
