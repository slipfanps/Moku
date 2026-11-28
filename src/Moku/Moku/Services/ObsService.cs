using System;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Moku.Core.Integrations;

namespace Moku.Services;

internal sealed class ObsService : IDisposable
{
	private const int RetrySeconds = 15;

	private const int MaxRetrySeconds = 60;

	private const int MaxMessageBytes = 1048576;

	private readonly object _gate = new object();

	private readonly Func<double> _clock;

	private CancellationTokenSource? _cts;

	private ClientWebSocket? _socket;

	private int _requestId;

	private int _generation;

	private ObsState _state = ObsState.Disconnected;

	public ObsState State
	{
		get
		{
			lock (_gate)
			{
				return _state;
			}
		}
	}

	public event Action? Changed;

	public ObsService(Func<double> clock)
	{
		_clock = clock;
	}

	public void Configure(bool enabled, int port, string password)
	{
		Configure(enabled, () => (Port: port, Password: password));
	}

	public void Configure(bool enabled, Func<(int Port, string Password)> credentials)
	{
		Stop();
		if (enabled)
		{
			CancellationTokenSource cts = new CancellationTokenSource();
			_cts = cts;
			int generation = Interlocked.Increment(ref _generation);
			Task.Run(() => RunAsync(credentials, generation, cts.Token), cts.Token);
		}
	}

	public void Stop()
	{
		CancellationTokenSource cancellationTokenSource = Interlocked.Exchange(ref _cts, null);
		if (cancellationTokenSource != null)
		{
			Interlocked.Increment(ref _generation);
			cancellationTokenSource.Cancel();
			cancellationTokenSource.Dispose();
			Publish(ObsState.Disconnected, 0);
		}
	}

	public void ToggleRecord()
	{
		Send(ObsProtocol.Request("ToggleRecord", NextId()));
	}

	public void ToggleStream()
	{
		Send(ObsProtocol.Request("ToggleStream", NextId()));
	}

	private async Task RunAsync(Func<(int Port, string Password)> credentials, int generation, CancellationToken token)
	{
		int misses = 0;
		while (!token.IsCancellationRequested)
		{
			try
			{
				(int, string) tuple = credentials();
				int item = tuple.Item1;
				string item2 = tuple.Item2;
				misses = ((!(await SessionAsync(item, item2, generation, token))) ? (misses + 1) : 0);
			}
			catch (OperationCanceledException)
			{
				break;
			}
			catch (Exception ex2)
			{
				if (State.Connected)
				{
					Log.Write("OBS connection lost: " + ex2.Message);
					misses = 0;
				}
				else
				{
					misses++;
				}
			}
			Publish(ObsState.Disconnected, generation);
			try
			{
				await Task.Delay(TimeSpan.FromSeconds(RetryDelay(misses)), token);
			}
			catch (OperationCanceledException)
			{
				break;
			}
		}
	}

	private static int RetryDelay(int misses)
	{
		if (misses >= 4)
		{
			if (misses >= 8)
			{
				return 60;
			}
			return 30;
		}
		return 15;
	}

	private async Task<bool> SessionAsync(int port, string password, int generation, CancellationToken token)
	{
		using ClientWebSocket socket = new ClientWebSocket();
		await socket.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/"), token);
		lock (_gate)
		{
			if (generation != _generation)
			{
				return false;
			}
			_socket = socket;
		}
		try
		{
			ObsProtocol.Hello? hello = ObsProtocol.ParseHello((await ReceiveAsync(socket, token)) ?? "");
			if (!hello.HasValue)
			{
				throw new InvalidOperationException("no Hello from OBS");
			}
			string authentication = null;
			string challenge = hello.Value.Challenge;
			if (challenge != null)
			{
				string salt = hello.Value.Salt;
				if (salt != null)
				{
					if (password.Length == 0)
					{
						throw new InvalidOperationException("OBS asks for a password and none is set");
					}
					authentication = ObsProtocol.Authentication(password, salt, challenge);
				}
			}
			await SendAsync(socket, ObsProtocol.Identify(authentication), token);
			if (!ObsProtocol.IsIdentified((await ReceiveAsync(socket, token)) ?? ""))
			{
				throw new InvalidOperationException("OBS rejected the password");
			}
			Log.Write("OBS connected");
			Publish(ObsState.Disconnected with
			{
				Connected = true
			}, generation);
			await SendAsync(socket, ObsProtocol.Request("GetRecordStatus", NextId()), token);
			await SendAsync(socket, ObsProtocol.Request("GetStreamStatus", NextId()), token);
			await SendAsync(socket, ObsProtocol.Request("GetCurrentProgramScene", NextId()), token);
			while (!token.IsCancellationRequested)
			{
				string text = await ReceiveAsync(socket, token);
				if (text == null)
				{
					break;
				}
				ObsState obsState = ObsProtocol.Apply(State, text, _clock());
				if (obsState != State)
				{
					Publish(obsState, generation);
				}
			}
			return true;
		}
		finally
		{
			lock (_gate)
			{
				if (_socket == socket)
				{
					_socket = null;
				}
			}
		}
	}

	private void Send(string json)
	{
		ClientWebSocket socket;
		lock (_gate)
		{
			socket = _socket;
		}
		if (socket != null && socket.State == WebSocketState.Open)
		{
			SendAsync(socket, json, CancellationToken.None).ContinueWith(delegate(Task t)
			{
				Log.Write("OBS request failed: " + t.Exception?.GetBaseException().Message);
			}, TaskContinuationOptions.OnlyOnFaulted);
		}
	}

	private static Task SendAsync(ClientWebSocket socket, string json, CancellationToken token)
	{
		return socket.SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, endOfMessage: true, token);
	}

	private static async Task<string?> ReceiveAsync(ClientWebSocket socket, CancellationToken token)
	{
		byte[] buffer = new byte[16384];
		using MemoryStream text = new MemoryStream();
		WebSocketReceiveResult webSocketReceiveResult;
		do
		{
			webSocketReceiveResult = await socket.ReceiveAsync(buffer, token);
			if (webSocketReceiveResult.MessageType == WebSocketMessageType.Close)
			{
				return null;
			}
			text.Write(buffer, 0, webSocketReceiveResult.Count);
			if (text.Length > 1048576)
			{
				throw new InvalidOperationException("message too large for OBS");
			}
		}
		while (!webSocketReceiveResult.EndOfMessage);
		return Encoding.UTF8.GetString(text.ToArray());
	}

	private string NextId()
	{
		return Interlocked.Increment(ref _requestId).ToString();
	}

	private void Publish(ObsState state, int generation)
	{
		lock (_gate)
		{
			if ((generation != 0 && generation != _generation) || _state == state)
			{
				return;
			}
			_state = state;
		}
		this.Changed?.Invoke();
	}

	public void Dispose()
	{
		Stop();
	}
}
