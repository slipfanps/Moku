using System;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using Moku.Core.Widgets;

namespace Moku.Services;

internal sealed class PingService : IDisposable
{
	public const string DefaultHost = "1.1.1.1";

	private static readonly TimeSpan Interval = TimeSpan.FromSeconds(2L);

	private const int TimeoutMs = 1500;

	private readonly Timer _timer;

	private readonly Ping _ping = new Ping();

	private volatile string _host = "1.1.1.1";

	private volatile PingStats _stats = PingStats.Empty;

	private int _busy;

	private bool _wanted;

	public PingStats Stats => _stats;

	public string Host => _host;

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

	public PingService()
	{
		_timer = new Timer(delegate(object? _)
		{
			_ = SendAsync();
		}, null, -1, -1);
	}

	public void Configure(string? host)
	{
		string text = (string.IsNullOrWhiteSpace(host) ? "1.1.1.1" : host.Trim());
		if (!(text == _host))
		{
			_host = text;
			_stats = PingStats.Empty;
		}
	}

	private async Task SendAsync()
	{
		if (Interlocked.Exchange(ref _busy, 1) == 1)
		{
			return;
		}
		string host = _host;
		double? milliseconds = null;
		try
		{
			PingReply pingReply = await _ping.SendPingAsync(host, 1500);
			if (pingReply.Status == IPStatus.Success)
			{
				milliseconds = pingReply.RoundtripTime;
			}
		}
		catch (Exception ex) when (((ex is PingException || ex is InvalidOperationException || ex is ArgumentException) ? 1 : 0) != 0)
		{
		}
		finally
		{
			Interlocked.Exchange(ref _busy, 0);
		}
		if (!(host != _host))
		{
			_stats = _stats.Add(milliseconds);
			this.Changed?.Invoke();
		}
	}

	public void Dispose()
	{
		_timer.Dispose();
		_ping.Dispose();
	}
}
