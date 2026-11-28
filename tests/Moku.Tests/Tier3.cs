using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using Moku.Core.Deck;
using Moku.Core.Diagnostics;

namespace Moku.Tests;

public class Tier3Tests
{
    private sealed class ConcurrentDeckHost : IDeckHost
    {
        public int ReleaseCalls;
        public readonly ConcurrentDictionary<string, int> ReleasedByButton = new(StringComparer.Ordinal);
        public string PcName => "ConcurrentPC";
        public string AccentHex => "#224466";
        public IReadOnlyList<DeckAction> Apps => Array.Empty<DeckAction>();
        public DeckStatus Status() => DeckStatus.Empty;
        public void RunAction(string id) { }
        public void MouseMove(int dx, int dy) { }
        public void MouseClick(string button) { }
        public void MousePress(string button) { }
        public void MouseRelease(string button)
        {
            Interlocked.Increment(ref ReleaseCalls);
            ReleasedByButton.AddOrUpdate(button, 1, (_, c) => c + 1);
        }
        public void Scroll(int amount) { }
        public void Type(string text) { }
        public void SetVolume(double level) { }
        public void Seek(double position) { }
        public byte[]? Artwork() => null;
        public byte[]? AppIcon(string id) => null;
        public IReadOnlyList<DeckAppChoice> AppChoices() => Array.Empty<DeckAppChoice>();
        public byte[]? ChoiceIcon(string id) => null;
        public void AddApp(string id) { }
        public void RemoveApp(string id) { }
    }

    private sealed class TrackingDisposable : IDisposable
    {
        private int _disposed;
        private readonly Action _onDispose;
        public TrackingDisposable(Action onDispose) => _onDispose = onDispose;
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                _onDispose();
            }
        }
    }

    [Fact]
    public async Task Concurrency_DeckServer_TlsStormAndLifecycle()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var host = new ConcurrentDeckHost();
        var pairing = new DeckPairing(() => now);
        string code = pairing.NewCode();
        string ticket = pairing.Claim(code, "Phone", "127.0.0.1")!;
        pairing.Answer(true);
        string token = pairing.Poll(ticket).Token!;

        var api = new DeckApi(host, pairing, () => new HashSet<string> { "127.0.0.1", "localhost" }, _ => null, () => now, (_, _) => null!);
        var serverLogs = new ConcurrentQueue<string>();
        using X509Certificate2 cert = DeckCertificate.Load(DeckCertificate.Create(IPAddress.Loopback, "ConcurrentPC", now));

        // Phase A: 24 concurrent TLS requests against a running DeckServer
        using (var server = new DeckServer(api, cert, msg => serverLogs.Enqueue(msg), maxConnections: 64))
        {
            server.Start(IPAddress.Loopback, 0);
            int port = server.Port;
            Assert.True(port > 0);

            byte[] reqBytes = Encoding.ASCII.GetBytes($"GET /api/deck HTTP/1.1\r\nHost: 127.0.0.1\r\nAuthorization: Bearer {token}\r\nConnection: close\r\n\r\n");
            Task<string>[] tasks = Enumerable.Range(0, 24).Select(async _ =>
            {
                using var client = new TcpClient();
                await client.ConnectAsync(IPAddress.Loopback, port);
                await using var ssl = new SslStream(client.GetStream(), false, (_, _, _, _) => true);
                await ssl.AuthenticateAsClientAsync("127.0.0.1");
                await ssl.WriteAsync(reqBytes);
                await ssl.FlushAsync();

                using var ms = new MemoryStream();
                byte[] buf = new byte[4096];
                int read;
                while ((read = await ssl.ReadAsync(buf)) > 0)
                {
                    ms.Write(buf, 0, read);
                }
                return Encoding.UTF8.GetString(ms.ToArray());
            }).ToArray();

            string[] responses = await Task.WhenAll(tasks);
            Assert.All(responses, r => Assert.StartsWith("HTTP/1.1 200 OK\r\n", r));
        }

        // Phase B: Concurrent Start / Stop / Dispose + TLS clients connecting mid-shutdown
        var lifecycleErrors = new ConcurrentQueue<Exception>();
        for (int round = 0; round < 5; round++)
        {
            using var server = new DeckServer(api, cert, msg => serverLogs.Enqueue(msg), maxConnections: 16);
            server.Start(IPAddress.Loopback, 0);
            int port = server.Port;

            var workers = new List<Task>();
            for (int t = 0; t < 8; t++)
            {
                int workerId = t;
                workers.Add(Task.Run(async () =>
                {
                    try
                    {
                        if (workerId % 3 == 0)
                        {
                            server.Start(IPAddress.Loopback, 0);
                            server.Stop();
                        }
                        else if (workerId % 3 == 1)
                        {
                            server.Stop();
                            server.Dispose();
                        }
                        else
                        {
                            try
                            {
                                using var client = new TcpClient();
                                using var cts = new CancellationTokenSource(500);
                                await client.ConnectAsync(IPAddress.Loopback, port, cts.Token);
                                await using var ssl = new SslStream(client.GetStream(), false, (_, _, _, _) => true);
                                await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = "127.0.0.1" }, cts.Token);
                            }
                            catch (Exception ex) when (ex is IOException || ex is SocketException || ex is AuthenticationException || ex is OperationCanceledException)
                            {
                                // Expected client-side disconnect when server stops mid-handshake
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        lifecycleErrors.Enqueue(ex);
                    }
                }));
            }

            await Task.WhenAll(workers);
            server.Dispose();
        }

        Assert.Empty(lifecycleErrors);
        Assert.DoesNotContain(serverLogs, m => m.Contains("ObjectDisposed", StringComparison.OrdinalIgnoreCase) || m.Contains("connection failed", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Concurrency_DeckPairing_StateTransitions()
    {
        DateTimeOffset now = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        var pairing = new DeckPairing(() => now);

        // Pre-authorize one sentinel device that must remain valid throughout
        string sentinelCode = pairing.NewCode();
        string sentinelTicket = pairing.Claim(sentinelCode, "Sentinel", "127.0.0.1")!;
        pairing.Answer(true);
        string sentinelToken = pairing.Poll(sentinelTicket).Token!;

        var errors = new ConcurrentQueue<Exception>();
        var approvedTokens = new ConcurrentBag<string>();

        Parallel.For(0, 16, worker =>
        {
            try
            {
                for (int i = 0; i < 60; i++)
                {
                    switch ((worker + i) % 6)
                    {
                        case 0:
                            string c = pairing.NewCode();
                            string? t = pairing.Claim(c, $"Phone-{worker}", $"10.0.0.{worker + 1}");
                            if (t != null)
                            {
                                pairing.Answer(true);
                                var poll = pairing.Poll(t);
                                if (poll.State == DeckPollState.Approved && poll.Token != null)
                                {
                                    approvedTokens.Add(poll.Token);
                                }
                            }
                            break;
                        case 1:
                            _ = pairing.CodeActive;
                            _ = pairing.TypedCode;
                            _ = pairing.Pending;
                            break;
                        case 2:
                            pairing.Answer(i % 2 == 0);
                            break;
                        case 3:
                            var snapshot = pairing.Devices;
                            foreach (var dev in snapshot)
                            {
                                Assert.False(string.IsNullOrEmpty(dev.Id));
                            }
                            break;
                        case 4:
                            Assert.NotNull(pairing.Authorize(sentinelToken));
                            break;
                        case 5:
                            pairing.EndCode();
                            break;
                    }
                }
            }
            catch (Exception ex)
            {
                errors.Enqueue(ex);
            }
        });

        Assert.Empty(errors);
        Assert.NotNull(pairing.Authorize(sentinelToken));
        Assert.True(pairing.Devices.Count >= 1);
        foreach (string tok in approvedTokens)
        {
            Assert.NotNull(pairing.Authorize(tok));
        }
    }

    [Fact]
    public void Concurrency_DeckDragGuard_PressMoveRelease()
    {
        var host = new ConcurrentDeckHost();
        int createdTimers = 0;
        int disposedTimers = 0;

        var guard = new DeckDragGuard(
            host.MouseRelease,
            (_, _) =>
            {
                Interlocked.Increment(ref createdTimers);
                return new TrackingDisposable(() => Interlocked.Increment(ref disposedTimers));
            });

        string[] buttons = { "left", "right", "middle" };
        var errors = new ConcurrentQueue<Exception>();

        Parallel.For(0, 16, worker =>
        {
            try
            {
                for (int i = 0; i < 200; i++)
                {
                    string btn = buttons[(worker + i) % buttons.Length];
                    switch (i % 5)
                    {
                        case 0:
                        case 1:
                            guard.Pressed(btn);
                            break;
                        case 2:
                            guard.Moved();
                            break;
                        case 3:
                            guard.Released(btn);
                            break;
                        case 4:
                            if (worker % 4 == 0)
                            {
                                guard.ReleaseAll();
                            }
                            break;
                    }
                }
            }
            catch (Exception ex)
            {
                errors.Enqueue(ex);
            }
        });

        Assert.Empty(errors);

        // Drain any remaining held buttons
        guard.ReleaseAll();
        int afterDrain = Volatile.Read(ref host.ReleaseCalls);

        // A second ReleaseAll must find zero held buttons left
        guard.ReleaseAll();
        Assert.Equal(afterDrain, Volatile.Read(ref host.ReleaseCalls));
        Assert.Equal(Volatile.Read(ref createdTimers), Volatile.Read(ref disposedTimers));
    }

    [Fact]
    public void Concurrency_DeckApi_HandleAndRateLimiterEviction()
    {
        DateTimeOffset now = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        var host = new ConcurrentDeckHost();
        var pairing = new DeckPairing(() => now);
        string code = pairing.NewCode();
        string ticket = pairing.Claim(code, "Phone", "127.0.0.1")!;
        pairing.Answer(true);
        string token = pairing.Poll(ticket).Token!;

        var api = new DeckApi(host, pairing, () => new HashSet<string> { "localhost" }, _ => null, () => now, (_, _) => new TrackingDisposable(() => { }));
        var errors = new ConcurrentQueue<Exception>();
        var statuses = new ConcurrentBag<int>();

        byte[] badPair = Encoding.UTF8.GetBytes("{\"code\":\"bad\"}");
        byte[] pressLeft = Encoding.UTF8.GetBytes("{\"op\":\"press\",\"button\":\"left\"}");
        byte[] moveMouse = Encoding.UTF8.GetBytes("{\"op\":\"move\",\"dx\":10,\"dy\":-5}");
        byte[] releaseLeft = Encoding.UTF8.GetBytes("{\"op\":\"release\",\"button\":\"left\"}");

        // 16 threads x 30 distinct IPs = 480 distinct IPs (> 256 eviction threshold) + concurrent deck & mouse requests
        Parallel.For(0, 16, worker =>
        {
            try
            {
                for (int i = 0; i < 30; i++)
                {
                    string ip = $"192.168.{worker}.{i}";
                    var pairRes = api.Handle(new DeckRequest("POST", "/api/pair", "localhost", "application/json", "", badPair, ip, "Android"));
                    statuses.Add(pairRes.Status);

                    var deckRes = api.Handle(new DeckRequest("GET", "/api/deck", "localhost", "", $"Bearer {token}", Array.Empty<byte>(), ip, ""));
                    statuses.Add(deckRes.Status);

                    var pressRes = api.Handle(new DeckRequest("POST", "/api/mouse", "localhost", "application/json", $"Bearer {token}", pressLeft, ip, ""));
                    statuses.Add(pressRes.Status);

                    var moveRes = api.Handle(new DeckRequest("POST", "/api/mouse", "localhost", "application/json", $"Bearer {token}", moveMouse, ip, ""));
                    statuses.Add(moveRes.Status);

                    if (i % 2 == 0)
                    {
                        var relRes = api.Handle(new DeckRequest("POST", "/api/mouse", "localhost", "application/json", $"Bearer {token}", releaseLeft, ip, ""));
                        statuses.Add(relRes.Status);
                    }
                }
            }
            catch (Exception ex)
            {
                errors.Enqueue(ex);
            }
        });

        Assert.Empty(errors);
        Assert.All(statuses, s => Assert.True(s is 200 or 403 or 429, $"Unexpected HTTP status {s}"));
        api.ReleaseHeld();
        int releasesAfter = Volatile.Read(ref host.ReleaseCalls);
        api.ReleaseHeld();
        Assert.Equal(releasesAfter, Volatile.Read(ref host.ReleaseCalls));
    }

    [Fact]
    public void Concurrency_FrameRateMeter_RecordMeasureClear()
    {
        const long tps = 1_000_000;
        var meter = new FrameRateMeter(tps);
        var errors = new ConcurrentQueue<Exception>();
        var measuredRates = new ConcurrentBag<FrameRate>();
        int[] candidates = { 1001, 1002, 1003, 1004 };

        Parallel.For(0, 16, worker =>
        {
            try
            {
                int pid = candidates[worker % candidates.Length];
                ulong swapchain = (ulong)(worker % 2 + 1);
                for (int i = 1; i <= 300; i++)
                {
                    long ts = i * (tps / 60);
                    meter.Record(pid, swapchain, ts);

                    if (i % 15 == 0)
                    {
                        FrameRate? rate = meter.Measure(candidates, ts);
                        if (rate.HasValue)
                        {
                            measuredRates.Add(rate.Value);
                        }
                        _ = meter.Tracked;
                    }

                    if (worker == 0 && i % 100 == 0)
                    {
                        meter.Clear();
                    }
                }
            }
            catch (Exception ex)
            {
                errors.Enqueue(ex);
            }
        });

        Assert.Empty(errors);
        Assert.NotEmpty(measuredRates);
        Assert.All(measuredRates, r =>
        {
            Assert.Contains(r.Pid, candidates);
            Assert.True(double.IsFinite(r.Fps) && r.Fps > 0.0, $"Invalid FPS: {r.Fps}");
        });

        meter.Clear();
        Assert.Equal(0, meter.Tracked);
    }
}
