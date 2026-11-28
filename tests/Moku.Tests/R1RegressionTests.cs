using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading.Tasks;
using Xunit;
using Moku.Core.Deck;
using Moku.Core.Diagnostics;

namespace Moku.Tests;

public class R1RegressionTests
{
    private sealed class RegressionDeckHost : IDeckHost
    {
        public readonly List<string> ReleasedButtons = new();
        public readonly List<string> PressedButtons = new();
        public string PcName => "R1Host";
        public string AccentHex => "#336699";
        public IReadOnlyList<DeckAction> Apps => Array.Empty<DeckAction>();
        public DeckStatus Status() => DeckStatus.Empty;
        public void RunAction(string id) { }
        public void MouseMove(int dx, int dy) { }
        public void MouseClick(string button) { }
        public void MousePress(string button) => PressedButtons.Add(button);
        public void MouseRelease(string button) => ReleasedButtons.Add(button);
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

    private static (DeckApi Api, DeckPairing Pairing, RegressionDeckHost Host, string Token, DateTimeOffset Now, Action<TimeSpan> Advance) CreateDeck(DateTimeOffset? start = null)
    {
        DateTimeOffset clockNow = start ?? new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        var host = new RegressionDeckHost();
        var pairing = new DeckPairing(() => clockNow);
        string code = pairing.NewCode();
        string ticket = pairing.Claim(code, "Phone", "127.0.0.1")!;
        pairing.Answer(true);
        string token = pairing.Poll(ticket).Token!;
        var api = new DeckApi(host, pairing, () => new HashSet<string> { "localhost", "127.0.0.1" }, _ => null, () => clockNow, (_, _) => null!);
        return (api, pairing, host, token, clockNow, delta => clockNow += delta);
    }

    private static async Task<string> SendTlsRequestAsync(int port, string rawHttpRequest)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, port);
        await using var ssl = new SslStream(client.GetStream(), leaveInnerStreamOpen: false, (_, _, _, _) => true);
        await ssl.AuthenticateAsClientAsync("127.0.0.1");
        byte[] reqBytes = Encoding.ASCII.GetBytes(rawHttpRequest);
        await ssl.WriteAsync(reqBytes);
        await ssl.FlushAsync();

        using var ms = new MemoryStream();
        byte[] buf = new byte[4096];
        int n;
        while ((n = await ssl.ReadAsync(buf)) > 0)
        {
            ms.Write(buf, 0, n);
        }
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    // =========================================================================
    // Feature #3 Tier 1 (15 tests): M2 / R1 Stability Core Contracts
    // =========================================================================

    [Fact]
    public void R1_T1_DeckServer_StartStopDispose_IdempotentAndAssignsPort()
    {
        var (api, _, _, _, now, _) = CreateDeck();
        using X509Certificate2 cert = DeckCertificate.Load(DeckCertificate.Create(IPAddress.Loopback, "R1Host", now));
        using var server = new DeckServer(api, cert);

        server.Start(IPAddress.Loopback, 0);
        int firstPort = server.Port;
        Assert.True(firstPort > 0);

        // Second Start while already running must be a no-op
        server.Start(IPAddress.Loopback, 0);
        Assert.Equal(firstPort, server.Port);

        server.Stop();
        server.Stop();
        server.Dispose();
        server.Dispose();
    }

    [Fact]
    public void R1_T1_DeckServer_StartAfterDispose_IsNoOp()
    {
        var (api, _, _, _, now, _) = CreateDeck();
        using X509Certificate2 cert = DeckCertificate.Load(DeckCertificate.Create(IPAddress.Loopback, "R1Host", now));
        var server = new DeckServer(api, cert);
        server.Dispose();

        server.Start(IPAddress.Loopback, 0);
        Assert.Equal(0, server.Port);
    }

    [Fact]
    public void R1_T1_DeckServer_Stop_ReleasesHeldDragButtons()
    {
        var (api, _, host, token, now, _) = CreateDeck();
        using X509Certificate2 cert = DeckCertificate.Load(DeckCertificate.Create(IPAddress.Loopback, "R1Host", now));
        using var server = new DeckServer(api, cert);
        server.Start(IPAddress.Loopback, 0);

        var pressReq = new DeckRequest("POST", "/api/mouse", "localhost", "application/json", $"Bearer {token}", Encoding.UTF8.GetBytes("{\"op\":\"press\",\"button\":\"left\"}"), "127.0.0.1", "");
        Assert.Equal(200, api.Handle(pressReq).Status);
        Assert.Empty(host.ReleasedButtons);

        server.Stop();
        Assert.Equal(new[] { "left" }, host.ReleasedButtons);
    }

    [Fact]
    public async Task R1_T1_DeckServer_HttpsLoopback_ServesAuthorizedDeckJson()
    {
        var (api, _, _, token, now, _) = CreateDeck();
        using X509Certificate2 cert = DeckCertificate.Load(DeckCertificate.Create(IPAddress.Loopback, "R1Host", now));
        using var server = new DeckServer(api, cert);
        server.Start(IPAddress.Loopback, 0);

        string req = $"GET /api/deck HTTP/1.1\r\nHost: 127.0.0.1\r\nAuthorization: Bearer {token}\r\nConnection: close\r\n\r\n";
        string resp = await SendTlsRequestAsync(server.Port, req);

        Assert.StartsWith("HTTP/1.1 200 OK\r\n", resp);
        Assert.Contains("X-Content-Type-Options: nosniff", resp);
        Assert.Contains("\"pc\":\"R1Host\"", resp);
    }

    [Fact]
    public void R1_T1_DeckApi_PhoneSeen_FiresOnlyOnAuthorizedRequest()
    {
        var (api, _, _, token, _, _) = CreateDeck();
        int seenCount = 0;
        api.PhoneSeen += () => seenCount++;

        var unauth = new DeckRequest("GET", "/api/deck", "localhost", "", "Bearer wrong", Array.Empty<byte>(), "127.0.0.1", "");
        Assert.Equal(401, api.Handle(unauth).Status);
        Assert.Equal(0, seenCount);

        var authed = new DeckRequest("GET", "/api/deck", "localhost", "", $"Bearer {token}", Array.Empty<byte>(), "127.0.0.1", "");
        Assert.Equal(200, api.Handle(authed).Status);
        Assert.Equal(1, seenCount);
    }

    [Fact]
    public void R1_T1_DeckApi_ReleaseHeld_ReleasesOnlyCurrentlyHeldButtonsOnce()
    {
        var (api, _, host, token, _, _) = CreateDeck();
        var pressLeft = new DeckRequest("POST", "/api/mouse", "localhost", "application/json", $"Bearer {token}", Encoding.UTF8.GetBytes("{\"op\":\"press\",\"button\":\"left\"}"), "127.0.0.1", "");
        var pressRight = new DeckRequest("POST", "/api/mouse", "localhost", "application/json", $"Bearer {token}", Encoding.UTF8.GetBytes("{\"op\":\"press\",\"button\":\"right\"}"), "127.0.0.1", "");

        Assert.Equal(200, api.Handle(pressLeft).Status);
        Assert.Equal(200, api.Handle(pressRight).Status);
        api.ReleaseHeld();
        Assert.Equal(2, host.ReleasedButtons.Count);
        Assert.Contains("left", host.ReleasedButtons);
        Assert.Contains("right", host.ReleasedButtons);

        api.ReleaseHeld();
        Assert.Equal(2, host.ReleasedButtons.Count);
    }

    [Fact]
    public void R1_T1_FrameRateMeter_RecordAndMeasure_ComputesExpected60Fps()
    {
        const long tps = 10_000_000;
        var meter = new FrameRateMeter(tps);
        long step = tps / 60;
        for (int i = 0; i <= 60; i++)
        {
            meter.Record(101, 1UL, i * step);
        }

        FrameRate? rate = meter.Measure(new[] { 101 }, 60 * step);
        Assert.NotNull(rate);
        Assert.Equal(101, rate!.Value.Pid);
        Assert.InRange(rate.Value.Fps, 59.0, 61.0);
    }

    [Fact]
    public void R1_T1_FrameRateMeter_Measure_PicksHighestFpsCandidate()
    {
        const long tps = 10_000_000;
        var meter = new FrameRateMeter(tps);
        for (int i = 0; i <= 30; i++)
        {
            meter.Record(201, 1UL, i * (tps / 30));
        }
        for (int i = 0; i <= 120; i++)
        {
            meter.Record(202, 2UL, i * (tps / 120));
        }

        FrameRate? rate = meter.Measure(new[] { 201, 202 }, tps);
        Assert.NotNull(rate);
        Assert.Equal(202, rate!.Value.Pid);
        Assert.Equal(2UL, rate.Value.Swapchain);
        Assert.True(rate.Value.Fps > 100.0);
    }

    [Fact]
    public void R1_T1_FrameRateMeter_Clear_RemovesAllTrackedRings()
    {
        var meter = new FrameRateMeter(1_000_000);
        meter.Record(10, 1UL, 100_000);
        meter.Record(11, 2UL, 100_000);
        Assert.Equal(2, meter.Tracked);

        meter.Clear();
        Assert.Equal(0, meter.Tracked);
        Assert.Null(meter.Measure(new[] { 10, 11 }, 200_000));
    }

    [Fact]
    public void R1_T1_SurfaceSafety_TrialLifecycle_BeginTickAndCleanExit()
    {
        var t0 = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        var s1 = SurfaceSafety.BeginTrial(new SurfaceSafetyState(), "glass", t0);
        Assert.Equal("glass", s1.TrialSurface);
        Assert.Equal(t0, s1.RunningSince);

        var s2 = SurfaceSafety.Tick(s1, t0.AddSeconds(10));
        Assert.Equal("glass", s2.TrialSurface);

        var s3 = SurfaceSafety.Tick(s2, t0.AddSeconds(20));
        Assert.Equal("", s3.TrialSurface);
        Assert.Null(s3.TrialStartedAt);

        var s4 = SurfaceSafety.CleanExit(s3);
        Assert.Null(s4.RunningSince);
        Assert.Null(s4.LastAliveAt);
    }

    [Fact]
    public void R1_T1_SurfaceSafety_Start_UnfinishedTrialRevertsToBlack()
    {
        var now = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        var state = new SurfaceSafetyState { TrialSurface = "acrylic", TrialStartedAt = now.AddSeconds(-5) };
        var res = SurfaceSafety.Start(state, "acrylic", now);

        Assert.True(res.Reverted);
        Assert.Equal("black", res.Surface);
        Assert.Equal("acrylic", res.State.RevertedFrom);
    }

    [Fact]
    public void R1_T1_SurfaceSafety_Start_HealthyRunDoesNotCountAsCrash()
    {
        var now = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        var state = new SurfaceSafetyState
        {
            RunningSince = now.AddMinutes(-4),
            LastAliveAt = now.AddSeconds(-30) // 3m30s >= HealthyRun (3m)
        };
        var res = SurfaceSafety.Start(state, "glass", now);

        Assert.False(res.Reverted);
        Assert.Equal("glass", res.Surface);
        Assert.Empty(res.State.Crashes);
    }

    [Fact]
    public void R1_T1_SettingsRepair_RecoveryCandidates_OrdersTmpThenBak()
    {
        string path = @"C:\fake\settings.json";
        var both = SettingsRepair.RecoveryCandidates(path, p => p != path);
        Assert.Equal(new[] { path + ".tmp", path + ".bak" }, both);

        var tmpOnly = SettingsRepair.RecoveryCandidates(path, p => p == path + ".tmp");
        Assert.Equal(new[] { path + ".tmp" }, tmpOnly);

        var primaryExists = SettingsRepair.RecoveryCandidates(path, _ => true);
        Assert.Empty(primaryExists);
    }

    [Fact]
    public void R1_T1_SettingsRepair_TempIsNewer_StrictGreaterComparison()
    {
        var t = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        Assert.True(SettingsRepair.TempIsNewer(t, t.AddSeconds(1)));
        Assert.False(SettingsRepair.TempIsNewer(t, t));
        Assert.False(SettingsRepair.TempIsNewer(t, t.AddSeconds(-1)));
    }

    [Fact]
    public void R1_T1_SettingsRepair_BadCopyPath_FormatsUtcStamp()
    {
        var dt = new DateTime(2026, 6, 1, 9, 5, 7, DateTimeKind.Utc);
        Assert.Equal(@"C:\fake\settings.json.bad-20260601-090507", SettingsRepair.BadCopyPath(@"C:\fake\settings.json", dt));
    }

    // =========================================================================
    // Feature #3 Tier 2 (10 tests): R1 Boundary & Failure-Mode Regressions
    // =========================================================================

    [Fact]
    public async Task R1_T2_DeckServer_MalformedHttpHeadOverTls_Returns400()
    {
        var (api, _, _, _, now, _) = CreateDeck();
        using X509Certificate2 cert = DeckCertificate.Load(DeckCertificate.Create(IPAddress.Loopback, "R1Host", now));
        using var server = new DeckServer(api, cert);
        server.Start(IPAddress.Loopback, 0);

        string resp = await SendTlsRequestAsync(server.Port, "GARBAGE\r\n\r\n");
        Assert.StartsWith("HTTP/1.1 400 Bad Request\r\n", resp);
    }

    [Fact]
    public async Task R1_T2_DeckServer_OversizedContentLengthOverTls_Returns413()
    {
        var (api, _, _, token, now, _) = CreateDeck();
        using X509Certificate2 cert = DeckCertificate.Load(DeckCertificate.Create(IPAddress.Loopback, "R1Host", now));
        using var server = new DeckServer(api, cert);
        server.Start(IPAddress.Loopback, 0);

        string payload = new string('x', 5000);
        string req = $"POST /api/type HTTP/1.1\r\nHost: 127.0.0.1\r\nAuthorization: Bearer {token}\r\nContent-Type: application/json\r\nContent-Length: {payload.Length}\r\nConnection: close\r\n\r\n{payload}";
        string resp = await SendTlsRequestAsync(server.Port, req);
        Assert.StartsWith("HTTP/1.1 413 Payload Too Large\r\n", resp);
    }

    [Fact]
    public void R1_T2_DeckApi_RateLimiter_BlocksAfter10AndEvictsAbove256Ips()
    {
        var (api, _, _, _, _, _) = CreateDeck();
        byte[] badBody = Encoding.UTF8.GetBytes("{\"code\":\"wrong\"}");

        for (int i = 0; i < DeckApi.MaxPairAttemptsPerMinute; i++)
        {
            var r = api.Handle(new DeckRequest("POST", "/api/pair", "localhost", "application/json", "", badBody, "10.0.0.1", ""));
            Assert.Equal(403, r.Status);
        }

        // 11th attempt from same IP within 1 minute is rate-limited
        var blocked = api.Handle(new DeckRequest("POST", "/api/pair", "localhost", "application/json", "", badBody, "10.0.0.1", ""));
        Assert.Equal(429, blocked.Status);

        // Sending from 257 distinct IPs triggers >256 eviction, resetting 10.0.0.1
        for (int i = 0; i < 257; i++)
        {
            string ip = $"10.1.{i / 256}.{i % 256}";
            var r = api.Handle(new DeckRequest("POST", "/api/pair", "localhost", "application/json", "", badBody, ip, ""));
            Assert.Equal(403, r.Status);
        }

        var afterEviction = api.Handle(new DeckRequest("POST", "/api/pair", "localhost", "application/json", "", badBody, "10.0.0.1", ""));
        Assert.Equal(403, afterEviction.Status);
    }

    [Fact]
    public void R1_T2_DeckApi_RateLimiter_ResetsAfterOneMinuteWindow()
    {
        var (api, _, _, _, _, advance) = CreateDeck();
        byte[] badBody = Encoding.UTF8.GetBytes("{\"code\":\"wrong\"}");

        for (int i = 0; i < DeckApi.MaxPairAttemptsPerMinute; i++)
        {
            Assert.Equal(403, api.Handle(new DeckRequest("POST", "/api/pair", "localhost", "application/json", "", badBody, "10.0.0.99", "")).Status);
        }
        Assert.Equal(429, api.Handle(new DeckRequest("POST", "/api/pair", "localhost", "application/json", "", badBody, "10.0.0.99", "")).Status);

        advance(TimeSpan.FromMinutes(1));
        Assert.Equal(403, api.Handle(new DeckRequest("POST", "/api/pair", "localhost", "application/json", "", badBody, "10.0.0.99", "")).Status);
    }

    [Fact]
    public void R1_T2_FrameRateMeter_Constructor_NonPositiveTicksThrows()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new FrameRateMeter(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FrameRateMeter(-100));
    }

    [Fact]
    public void R1_T2_FrameRateMeter_Measure_ForgetsStaleRingsAfter5Seconds()
    {
        const long tps = 1_000_000;
        var meter = new FrameRateMeter(tps);
        meter.Record(301, 1UL, 0);
        meter.Record(301, 1UL, 500_000);
        Assert.Equal(1, meter.Tracked);

        // 6 seconds after newest timestamp (500_000): forget threshold = 6_500_000 - 5_000_000 = 1_500_000 > 500_000
        FrameRate? rate = meter.Measure(new[] { 301 }, 6_500_000);
        Assert.Null(rate);
        Assert.Equal(0, meter.Tracked);
    }

    [Fact]
    public void R1_T2_FrameRateMeter_RingWrapAround_Exceeds1024FramesAccurately()
    {
        const long tps = 1_000_000;
        var meter = new FrameRateMeter(tps);
        // 2500 frames at 100 FPS (10_000 ticks apart) wraps 1024-slot ring more than twice
        long step = tps / 100;
        for (int i = 0; i < 2500; i++)
        {
            meter.Record(401, 1UL, i * step);
        }

        FrameRate? rate = meter.Measure(new[] { 401 }, 2499 * step);
        Assert.NotNull(rate);
        Assert.InRange(rate!.Value.Fps, 98.0, 102.0);
    }

    [Fact]
    public void R1_T2_FrameRateMeter_SingleOrDuplicateTimestamp_ReturnsFinitePositiveFps()
    {
        const long tps = 1_000_000;
        var meter = new FrameRateMeter(tps);
        meter.Record(501, 1UL, 1_000_000);
        meter.Record(501, 1UL, 1_000_000);

        FrameRate? rate = meter.Measure(new[] { 501 }, 1_000_000);
        Assert.NotNull(rate);
        Assert.True(double.IsFinite(rate!.Value.Fps));
        Assert.True(rate.Value.Fps > 0.0);
    }

    [Fact]
    public void R1_T2_SurfaceSafety_CrashWindowBoundary_PrunesExpiredCrashes()
    {
        var now = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        // First crash is 5m01s ago (outside CrashWindow), second is 1m ago -> only 1 recent crash -> no revert
        var state = new SurfaceSafetyState
        {
            Crashes = new[] { now - SurfaceSafety.CrashWindow - TimeSpan.FromSeconds(1), now.AddMinutes(-1) }
        };
        var res = SurfaceSafety.Start(state, "candyglass", now);
        Assert.False(res.Reverted);
        Assert.Equal("candyglass", res.Surface);
        Assert.Single(res.State.Crashes);
    }

    [Fact]
    public void R1_T2_SettingsRepair_List_KeepPredicateFiltersAndPreservesReference()
    {
        string[] allValid = { "alpha", "beta" };
        IReadOnlyList<string> same = SettingsRepair.List<string>(allValid, Array.Empty<string>(), s => !string.IsNullOrWhiteSpace(s));
        Assert.Same(allValid, same);

        string?[] dirty = { "alpha", "   ", null, "beta" };
        IReadOnlyList<string> cleaned = SettingsRepair.List<string>(dirty, Array.Empty<string>(), s => !string.IsNullOrWhiteSpace(s));
        Assert.Equal(new[] { "alpha", "beta" }, cleaned);
    }

    // CLDR plural forms used by Loc.Plural: Russian and Ukrainian one|few|many, Polish, Czech, English one|other.
    [Theory]
    [InlineData("ru", 1, 0)]
    [InlineData("ru", 21, 0)]
    [InlineData("ru", 101, 0)]
    [InlineData("ru", 11, 2)]
    [InlineData("ru", 2, 1)]
    [InlineData("ru", 4, 1)]
    [InlineData("ru", 22, 1)]
    [InlineData("ru", 12, 2)]
    [InlineData("ru", 14, 2)]
    [InlineData("ru", 5, 2)]
    [InlineData("ru", 0, 2)]
    [InlineData("ru", 111, 2)]
    [InlineData("uk", 3, 1)]
    [InlineData("pl", 1, 0)]
    [InlineData("pl", 21, 2)]
    [InlineData("pl", 23, 1)]
    [InlineData("cs", 3, 1)]
    [InlineData("cs", 5, 2)]
    [InlineData("en", 1, 0)]
    [InlineData("en", 0, 1)]
    [InlineData("en", 7, 1)]
    [InlineData("ja", 7, 0)]
    public void Audit_PluralForm_FollowsCldr(string language, int count, int form)
    {
        Assert.Equal(form, Moku.Localization.Loc.PluralForm(language, count));
    }

    // WCAG 1.4.4: the window text size reaches 200 %; Windows' 225 % is held at 200 %.
    [Fact]
    public void Audit_TextScale_ReachesDoubleSize()
    {
        Assert.Equal(2.0, Moku.Core.Accessibility.AccessibilityPrefs.TextScale(2.0, 100));
        Assert.Equal(2.0, Moku.Core.Accessibility.AccessibilityPrefs.TextScale(0.0, 225));
        Assert.Equal(1.25, Moku.Core.Accessibility.AccessibilityPrefs.TextScale(0.0, 125));
        Assert.Equal(1.0, Moku.Core.Accessibility.AccessibilityPrefs.TextScale(0.5, 100));
    }
}
