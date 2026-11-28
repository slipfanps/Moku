using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Moku.Core.Integrations;

namespace Moku.Core.Deck;

public sealed class DeckServer(DeckApi api, X509Certificate2 certificate, Action<string>? log = null, int maxConnections = 32) : IDisposable
{
	private static readonly TimeSpan HandshakeTimeout = TimeSpan.FromSeconds(10L);

	private static readonly TimeSpan IdleTimeout = TimeSpan.FromSeconds(30L);

	private static readonly TimeSpan DrainTimeout = TimeSpan.FromSeconds(1L);

	private const int DrainBufferBytes = 16384;

	private const int MaxDrainBytes = 1048576;

	private sealed class StopLease
	{
		public readonly CancellationTokenSource Cts = new CancellationTokenSource();

		public readonly CancellationToken Token;

		private int _refs = 2;

		public StopLease()
		{
			Token = Cts.Token;
		}

		public void AddRef()
		{
			Interlocked.Increment(ref _refs);
		}

		public void Release()
		{
			if (Interlocked.Decrement(ref _refs) == 0)
			{
				Cts.Dispose();
			}
		}
	}

	private readonly object _gate = new object();

	private readonly SemaphoreSlim _slots = new SemaphoreSlim(maxConnections, maxConnections);

	private TcpListener? _listener;

	private StopLease? _stop;

	private int _slotRefs = 1;

	private bool _disposed;

	public int Port { get; private set; }

	private void ReleaseSlotRef()
	{
		if (Interlocked.Decrement(ref _slotRefs) == 0)
		{
			_slots.Dispose();
		}
	}

	public void Start(IPAddress address, int port)
	{
		TcpListener startedListener;
		StopLease startedStop;
		lock (_gate)
		{
			if (_disposed || _listener != null)
			{
				return;
			}
			TcpListener listener = new TcpListener(address, port)
			{
				ExclusiveAddressUse = true
			};
			listener.Start(16);
			Port = ((IPEndPoint)listener.LocalEndpoint).Port;
			startedListener = listener;
			startedStop = new StopLease();
			_listener = listener;
			_stop = startedStop;
			Interlocked.Increment(ref _slotRefs);
		}
		try
		{
			Task.Run(() => AcceptAsync(startedListener, startedStop));
		}
		catch
		{
			startedStop.Release();
			ReleaseSlotRef();
			throw;
		}
	}

	public void Stop()
	{
		StopCore(disposing: false);
	}

	private void StopCore(bool disposing)
	{
		StopLease? stop = null;
		bool stopped = false;
		bool releaseSlot = false;
		lock (_gate)
		{
			if (disposing && !_disposed)
			{
				_disposed = true;
				releaseSlot = true;
			}
			if (_listener != null)
			{
				_listener.Stop();
				_listener = null;
				stopped = true;
			}
			stop = _stop;
			_stop = null;
		}
		if (stop != null)
		{
			stop.Cts.Cancel();
			stop.Release();
		}
		if (stopped)
		{
			api.ReleaseHeld();
		}
		if (releaseSlot)
		{
			ReleaseSlotRef();
		}
	}

	private async Task AcceptAsync(TcpListener listener, StopLease stop)
	{
		CancellationToken token = stop.Token;
		try
		{
			while (!token.IsCancellationRequested)
			{
				TcpClient client;
				try
				{
					client = await listener.AcceptTcpClientAsync(token);
				}
				catch (Exception ex) when (((ex is SocketException || ex is ObjectDisposedException || ex is OperationCanceledException || ex is InvalidOperationException) ? 1 : 0) != 0)
				{
					break;
				}
				if (!_slots.Wait(0))
				{
					log?.Invoke("PC Deck: too many connections, dropping one");
					client.Dispose();
					continue;
				}
				stop.AddRef();
				Interlocked.Increment(ref _slotRefs);
				try
				{
					Task.Run(async delegate
					{
						try
						{
							await ServeAsync(client, token);
						}
						catch (Exception ex2) when (((ex2 is IOException || ex2 is SocketException || ex2 is OperationCanceledException || ex2 is ObjectDisposedException || ex2 is AuthenticationException) ? 1 : 0) != 0)
						{
						}
						catch (Exception ex3)
						{
							log?.Invoke("PC Deck connection failed: " + ex3.Message);
						}
						finally
						{
							client.Dispose();
							_slots.Release();
							stop.Release();
							ReleaseSlotRef();
						}
					}, CancellationToken.None);
				}
				catch
				{
					client.Dispose();
					_slots.Release();
					stop.Release();
					ReleaseSlotRef();
					throw;
				}
			}
		}
		finally
		{
			stop.Release();
			ReleaseSlotRef();
		}
	}

	private async Task ServeAsync(TcpClient client, CancellationToken stop)
	{
		client.NoDelay = true;
		string address = (client.Client.RemoteEndPoint as IPEndPoint)?.Address.ToString() ?? "";
		await using SslStream tls = new SslStream(client.GetStream(), leaveInnerStreamOpen: false);
		using (CancellationTokenSource handshake = CancellationTokenSource.CreateLinkedTokenSource(stop))
		{
			handshake.CancelAfter(HandshakeTimeout);
			await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
			{
				ServerCertificate = certificate
			}, handshake.Token);
		}
		byte[] buffer = new byte[16384];
		int filled = 0;
		while (!stop.IsCancellationRequested)
		{
			using (CancellationTokenSource handshake = CancellationTokenSource.CreateLinkedTokenSource(stop))
			{
				handshake.CancelAfter(IdleTimeout);
				int end = -1;
				while (true)
				{
					if (end < 0)
					{
						end = ((ReadOnlySpan<byte>)buffer.AsSpan(0, filled)).IndexOf((ReadOnlySpan<byte>)MiniHttp.HeadTerminator);
						if (end < 0)
						{
							if (filled == buffer.Length)
							{
								await WriteAsync(tls, ErrorResponse(400), keepAlive: false, stop);
								break;
							}
							int num = await tls.ReadAsync(buffer.AsMemory(filled), handshake.Token);
							if (num == 0)
							{
								break;
							}
							filled += num;
							continue;
						}
					}
					HttpHead head = MiniHttp.ParseHead(Encoding.UTF8.GetString(buffer, 0, end));
					int bodyStart = end + MiniHttp.HeadTerminator.Length;
					if ((object)head == null || head.ContentLength < 0)
					{
						await WriteAsync(tls, ErrorResponse(400), keepAlive: false, stop);
						break;
					}
					if (head.ContentLength > 4096)
					{
						await WriteAsync(tls, ErrorResponse(413), keepAlive: false, stop);
						await DrainAsync(tls, stop);
						break;
					}
					byte[] body = new byte[head.ContentLength];
					int have = Math.Min(filled - bodyStart, body.Length);
					buffer.AsSpan(bodyStart, have).CopyTo(body);
					while (true)
					{
						if (have < body.Length)
						{
							int num2 = await tls.ReadAsync(body.AsMemory(have), handshake.Token);
							if (num2 == 0)
							{
								goto end_IL_0317;
							}
							have += num2;
							continue;
						}
						int num3 = bodyStart + body.Length;
						int num4 = Math.Max(0, filled - num3);
						if (num4 > 0)
						{
							buffer.AsSpan(num3, num4).CopyTo(buffer);
						}
						filled = num4;
						DeckResponse response = api.Handle(new DeckRequest(head.Method, head.Path, HeaderOf(head, "host"), head.ContentType, HeaderOf(head, "authorization"), body, address, HeaderOf(head, "user-agent")));
						bool keepAlive = !HeaderOf(head, "connection").Equals("close", StringComparison.OrdinalIgnoreCase);
						await WriteAsync(tls, response, keepAlive, stop);
						if (!keepAlive)
						{
							goto end_IL_0317;
						}
						break;
					}
					goto IL_0773;
					continue;
					end_IL_0317:
					break;
				}
			}
			break;
			IL_0773:;
		}
	}

	private static async Task DrainAsync(Stream stream, CancellationToken stop)
	{
		using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
		limit.CancelAfter(DrainTimeout);
		byte[] buffer = new byte[16384];
		int left = 1048576;
		try
		{
			while (left > 0)
			{
				int num = await stream.ReadAsync(buffer, limit.Token);
				if (num == 0)
				{
					break;
				}
				left -= num;
			}
		}
		catch (Exception ex) when (((ex is OperationCanceledException || ex is IOException) ? 1 : 0) != 0)
		{
		}
	}

	private static string HeaderOf(HttpHead head, string name)
	{
		return head.Headers.GetValueOrDefault(name, "");
	}

	private static DeckResponse ErrorResponse(int status)
	{
		return new DeckResponse(status, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes(MiniHttp.Reason(status) + "\n"), "no-store");
	}

	private static async Task WriteAsync(Stream stream, DeckResponse response, bool keepAlive, CancellationToken stop)
	{
		string s = $"HTTP/1.1 {response.Status} {MiniHttp.Reason(response.Status)}\r\nContent-Type: {response.ContentType}\r\nContent-Length: {response.Body.Length}\r\nCache-Control: {response.Cache}\r\n{"Content-Security-Policy: default-src 'self'; img-src 'self' blob:; base-uri 'none'; form-action 'none'; frame-ancestors 'none'\r\nX-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer\r\n"}Connection: {(keepAlive ? "keep-alive" : "close")}\r\n\r\n";
		await stream.WriteAsync(Encoding.ASCII.GetBytes(s), stop);
		if (response.Body.Length != 0)
		{
			await stream.WriteAsync(response.Body, stop);
		}
		await stream.FlushAsync(stop);
	}

	public void Dispose()
	{
		StopCore(disposing: true);
	}
}
