using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using Xunit;
using Moku.Core.Agents;
using Moku.Core.Deck;
using Moku.Core.Diagnostics;
using Moku.Core.Integrations;
using Moku.Core.Motion;
using Moku.Core.Rules;
using Moku.Core.Widgets;

namespace Moku.Tests;

public class Tier2Tests
{
    // Calculator
    [Fact] public void Calculator_DivideByZero() { var res = Calculator.Evaluate("1/0"); Assert.False(res.Ok); }
    [Fact] public void Calculator_HugeNumber() { var res = Calculator.Evaluate("100000000000000000000000000000000000000*1000000000000000000000000000000"); Assert.True(res.Ok); }
    [Fact] public void Calculator_NullInput() { var res = Calculator.Evaluate(null); Assert.False(res.Ok); }
    [Fact] public void Calculator_Whitespace() { var res = Calculator.Evaluate("   "); Assert.False(res.Ok); }
    [Fact] public void Calculator_TooManyOperators() { var res = Calculator.Evaluate("1+++2"); Assert.True(res.Ok); }

    // Spring
    [Fact] public void Spring_NaN_Input() { var sp = new Spring(new SpringSpec(100f, 10f), 0f); sp.Snap(float.NaN); Assert.Equal(0f, sp.Value); }
    [Fact] public void Spring_InfinityTarget() { var sp = new Spring(new SpringSpec(100f, 10f), 0f); sp.Target = float.PositiveInfinity; Assert.Equal(0f, sp.Target); }
    [Fact] public void Spring_NegativeDelta() { var sp = new Spring(new SpringSpec(100f, 10f), 0f); sp.Target = 100f; sp.Update(-1f); Assert.Equal(0f, sp.Value); }
    [Fact] public void Spring_HugeDelta() { var sp = new Spring(new SpringSpec(100f, 10f), 0f); sp.Target = 100f; sp.Update(10000f); Assert.Equal(100f, MathF.Round(sp.Value)); }
    [Fact] public void Spring_ZeroSpec() {
        var sp = new Spring(new SpringSpec(0f, 0f), 0f);
        sp.Target = 100f;
        sp.Update(0.016f);
        Assert.Equal(100f, sp.Value);
        Assert.True(sp.IsSettled);
        Assert.Equal(0f, sp.Velocity);
    }

    // SettingsRepair
    [Fact] public void SettingsRepair_TextFallback() { Assert.Equal("fallback", SettingsRepair.Text(null, "fallback")); Assert.Equal("valid", SettingsRepair.Text("valid", "fallback")); }
    [Fact] public void SettingsRepair_TextEmpty() { Assert.Equal("", SettingsRepair.Text("", "fallback")); }
    [Fact] public void SettingsRepair_ListWithNulls() { 
        var fallback = new[] { "fallback" };
        var list = new[] { "valid", null, "another" };
        var result = SettingsRepair.List<string>(list, fallback);
        Assert.Equal(2, result.Count);
        Assert.Equal("valid", result[0]);
    }
    [Fact] public void SettingsRepair_ListNull() { Assert.Single(SettingsRepair.List<string>(null, new[] { "fallback" })); }
    [Fact] public void SettingsRepair_ListEmptyFallback() { Assert.Empty(SettingsRepair.List<string>(null, Array.Empty<string>())); }

    // SurfaceSafety
    [Fact] public void SurfaceSafety_Start_SeeThrough_RevertAfterCrashes() {
        var now = DateTimeOffset.UtcNow;
        var state = new SurfaceSafetyState { Crashes = new[] { now.AddMinutes(-2), now.AddMinutes(-1) } };
        var result = SurfaceSafety.Start(state, "glass", now);
        Assert.True(result.Reverted); Assert.Equal("black", result.Surface);
    }
    [Fact] public void SurfaceSafety_Tick_EndsTrial() {
        var now = DateTimeOffset.UtcNow;
        var state = new SurfaceSafetyState { TrialSurface = "glass", TrialStartedAt = now.AddSeconds(-25) };
        var result = SurfaceSafety.Tick(state, now);
        Assert.Equal("", result.TrialSurface);
    }
    [Fact] public void SurfaceSafety_Tick_KeepsTrial() {
        var now = DateTimeOffset.UtcNow;
        var state = new SurfaceSafetyState { TrialSurface = "glass", TrialStartedAt = now.AddSeconds(-5) };
        var result = SurfaceSafety.Tick(state, now);
        Assert.Equal("glass", result.TrialSurface);
    }
    [Fact] public void SurfaceSafety_EmptyCrashes() {
        var state = new SurfaceSafetyState { Crashes = Array.Empty<DateTimeOffset>() };
        var result = SurfaceSafety.Start(state, "glass", DateTimeOffset.UtcNow);
        Assert.False(result.Reverted);
    }
    [Fact] public void SurfaceSafety_OldCrashes() {
        var state = new SurfaceSafetyState { Crashes = new[] { DateTimeOffset.UtcNow.AddDays(-1) } };
        var result = SurfaceSafety.Start(state, "glass", DateTimeOffset.UtcNow);
        Assert.False(result.Reverted);
    }

    // ReminderList (boundary & corner cases)
    [Fact] public void ReminderList_CapacityCap_DropsFurthestDue() {
        var rl = new ReminderList();
        var baseTime = new DateTimeOffset(2026, 5, 1, 10, 0, 0, TimeSpan.Zero);
        for (int i = 20; i >= 1; i--)
        {
            rl.Add($"item-{i}", baseTime.AddMinutes(i));
        }
        Assert.Equal(ReminderList.Capacity, rl.Count);
        Assert.Equal("item-1", rl.Next!.Text);
        Assert.Equal("item-16", rl.Items[^1].Text);
    }

    [Fact] public void ReminderList_TakeDue_WeekdaysSkipsWeekend() {
        var rl = new ReminderList();
        // 2026-05-01 is Friday
        var friday = new DateTimeOffset(2026, 5, 1, 9, 0, 0, TimeSpan.Zero);
        rl.Add("standup", friday, ReminderRepeat.Weekdays);
        var taken = rl.TakeDue(friday.AddMinutes(1), TimeZoneInfo.Utc);
        Assert.Single(taken);
        Assert.Equal("standup", taken[0].Text);
        Assert.Equal(1, rl.Count);
        Assert.Equal(DayOfWeek.Monday, rl.Next!.Due.DayOfWeek);
        Assert.Equal(new DateTimeOffset(2026, 5, 4, 9, 0, 0, TimeSpan.Zero), rl.Next.Due);
    }

    [Fact] public void ReminderList_Parse_WhitespaceReturnsNull() {
        var now = new DateTimeOffset(2026, 5, 1, 9, 0, 0, TimeSpan.Zero);
        Assert.Null(ReminderList.Parse("   \t\r\n ", now));
    }

    [Fact] public void ReminderList_Parse_DurationOnlyDefaultsTextToReminder() {
        var now = new DateTimeOffset(2026, 5, 1, 9, 0, 0, TimeSpan.Zero);
        var parsed = ReminderList.Parse("15m", now, TimeZoneInfo.Utc);
        Assert.NotNull(parsed);
        Assert.Equal("Reminder", parsed!.Text);
        Assert.Equal(now.AddMinutes(15), parsed.Due);
    }

    [Fact] public void ReminderList_Countdown_Boundaries() {
        Assert.Equal("now", ReminderList.Countdown(TimeSpan.FromSeconds(59)));
        Assert.Equal("60m", ReminderList.Countdown(TimeSpan.FromSeconds(3600)));
        Assert.Equal("24h", ReminderList.Countdown(TimeSpan.FromSeconds(86400)));
        Assert.Equal("2d", ReminderList.Countdown(TimeSpan.FromHours(25)));
    }

    // MiniHttp (boundary & corner cases)
    [Fact] public void MiniHttp_ParseHead_UnsupportedMethodReturnsNull() {
        Assert.Null(MiniHttp.ParseHead("DELETE /api HTTP/1.1\r\nHost: localhost\r\n\r\n"));
        Assert.Null(MiniHttp.ParseHead("PUT /api HTTP/1.1\r\nHost: localhost\r\n\r\n"));
    }

    [Fact] public void MiniHttp_ParseHead_RelativePathWithoutLeadingSlashReturnsNull() {
        Assert.Null(MiniHttp.ParseHead("GET api/deck HTTP/1.1\r\nHost: localhost\r\n\r\n"));
    }

    [Fact] public void MiniHttp_ParseHead_UnsupportedHttpVersionReturnsNull() {
        Assert.Null(MiniHttp.ParseHead("GET /api HTTP/2.0\r\nHost: localhost\r\n\r\n"));
        Assert.Null(MiniHttp.ParseHead("GET /api\r\nHost: localhost\r\n\r\n"));
    }

    [Fact] public void MiniHttp_ParseForm_PlusPercentAndEmptyKeyHandled() {
        var form = MiniHttp.ParseForm("a=hello+world&b=a%26b&=skip&flag");
        Assert.Equal("hello world", form["a"]);
        Assert.Equal("a&b", form["b"]);
        Assert.Equal("", form["flag"]);
        Assert.Equal(3, form.Count);
    }

    [Fact] public void MiniHttp_MultipartBoundary_Bounds() {
        var quoted = new HttpHead("POST", "/", new Dictionary<string, string>(), new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["content-type"] = "multipart/form-data; boundary=\"abc123\"" });
        Assert.Equal("abc123", quoted.MultipartBoundary());

        var unquotedWithParam = new HttpHead("POST", "/", new Dictionary<string, string>(), new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["content-type"] = "multipart/form-data; boundary=xyz789; charset=utf-8" });
        Assert.Equal("xyz789", unquotedWithParam.MultipartBoundary());

        var tooLong = new HttpHead("POST", "/", new Dictionary<string, string>(), new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["content-type"] = "multipart/form-data; boundary=" + new string('x', 71) });
        Assert.Null(tooLong.MultipartBoundary());

        var empty = new HttpHead("POST", "/", new Dictionary<string, string>(), new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["content-type"] = "multipart/form-data; boundary=" });
        Assert.Null(empty.MultipartBoundary());

        var missing = new HttpHead("POST", "/", new Dictionary<string, string>(), new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["content-type"] = "application/json" });
        Assert.Null(missing.MultipartBoundary());
    }

    // DeckApi (boundary & corner cases)
    private sealed class RecordingDeckHost : IDeckHost
    {
        public int LastMoveDx { get; private set; }
        public int LastMoveDy { get; private set; }
        public int LastScroll { get; private set; }
        public double LastVolume { get; private set; } = -1;
        public List<string> Released { get; } = new();
        public string PcName => "TestPC";
        public string AccentHex => "#112233";
        public IReadOnlyList<DeckAction> Apps => Array.Empty<DeckAction>();
        public DeckStatus Status() => DeckStatus.Empty;
        public void RunAction(string id) { }
        public void MouseMove(int dx, int dy) { LastMoveDx = dx; LastMoveDy = dy; }
        public void MouseClick(string button) { }
        public void MousePress(string button) { }
        public void MouseRelease(string button) { Released.Add(button); }
        public void Scroll(int amount) { LastScroll = amount; }
        public void Type(string text) { }
        public void SetVolume(double level) { LastVolume = level; }
        public void Seek(double position) { }
        public byte[]? Artwork() => null;
        public byte[]? AppIcon(string id) => null;
        public IReadOnlyList<DeckAppChoice> AppChoices() => Array.Empty<DeckAppChoice>();
        public byte[]? ChoiceIcon(string id) => null;
        public void AddApp(string id) { }
        public void RemoveApp(string id) { }
    }

    private static (DeckApi Api, string Token, RecordingDeckHost Host) CreateAuthedDeckApi()
    {
        var now = new DateTimeOffset(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);
        var host = new RecordingDeckHost();
        var pairing = new DeckPairing(() => now);
        string code = pairing.NewCode();
        string ticket = pairing.Claim(code, "Phone", "127.0.0.1")!;
        pairing.Answer(true);
        string token = pairing.Poll(ticket).Token!;
        var api = new DeckApi(host, pairing, () => new HashSet<string> { "localhost:8080" }, _ => null, () => now, (_, _) => null!);
        return (api, token, host);
    }

    [Fact] public void DeckApi_PostPayloadTooLarge_Returns413() {
        var (api, token, _) = CreateAuthedDeckApi();
        var req = new DeckRequest("POST", "/api/type", "localhost:8080", "application/json", $"Bearer {token}", new byte[DeckApi.MaxBodyBytes + 1], "127.0.0.1", "");
        Assert.Equal(413, api.Handle(req).Status);
    }

    [Fact] public void DeckApi_PostWrongContentType_Returns415() {
        var (api, token, _) = CreateAuthedDeckApi();
        var req = new DeckRequest("POST", "/api/type", "localhost:8080", "text/plain", $"Bearer {token}", Encoding.UTF8.GetBytes("{\"text\":\"hi\"}"), "127.0.0.1", "");
        Assert.Equal(415, api.Handle(req).Status);
    }

    [Fact] public void DeckApi_PostJsonArrayInsteadOfObject_Returns400() {
        var (api, token, _) = CreateAuthedDeckApi();
        var req = new DeckRequest("POST", "/api/type", "localhost:8080", "application/json", $"Bearer {token}", Encoding.UTF8.GetBytes("[1,2,3]"), "127.0.0.1", "");
        Assert.Equal(400, api.Handle(req).Status);
    }

    [Fact] public void DeckApi_VolumeBoundaries_AcceptedAndOutOfRangeRejected() {
        var (api, token, host) = CreateAuthedDeckApi();
        var over = new DeckRequest("POST", "/api/volume", "localhost:8080", "application/json", $"Bearer {token}", Encoding.UTF8.GetBytes("{\"level\":1.01}"), "127.0.0.1", "");
        var under = new DeckRequest("POST", "/api/volume", "localhost:8080", "application/json", $"Bearer {token}", Encoding.UTF8.GetBytes("{\"level\":-0.01}"), "127.0.0.1", "");
        var minOk = new DeckRequest("POST", "/api/volume", "localhost:8080", "application/json", $"Bearer {token}", Encoding.UTF8.GetBytes("{\"level\":0.0}"), "127.0.0.1", "");
        var maxOk = new DeckRequest("POST", "/api/volume", "localhost:8080", "application/json", $"Bearer {token}", Encoding.UTF8.GetBytes("{\"level\":1.0}"), "127.0.0.1", "");
        Assert.Equal(400, api.Handle(over).Status);
        Assert.Equal(400, api.Handle(under).Status);
        Assert.Equal(200, api.Handle(minOk).Status);
        Assert.Equal(0.0, host.LastVolume);
        Assert.Equal(200, api.Handle(maxOk).Status);
        Assert.Equal(1.0, host.LastVolume);
    }

    [Fact] public void DeckApi_MouseMoveAndScroll_ClampedToBounds() {
        var (api, token, host) = CreateAuthedDeckApi();
        var move = new DeckRequest("POST", "/api/mouse", "localhost:8080", "application/json", $"Bearer {token}", Encoding.UTF8.GetBytes("{\"op\":\"move\",\"dx\":99999,\"dy\":-99999}"), "127.0.0.1", "");
        var scroll = new DeckRequest("POST", "/api/mouse", "localhost:8080", "application/json", $"Bearer {token}", Encoding.UTF8.GetBytes("{\"op\":\"scroll\",\"amount\":-500}"), "127.0.0.1", "");
        Assert.Equal(200, api.Handle(move).Status);
        Assert.Equal(DeckApi.MaxMove, host.LastMoveDx);
        Assert.Equal(-DeckApi.MaxMove, host.LastMoveDy);
        Assert.Equal(200, api.Handle(scroll).Status);
        Assert.Equal(-DeckApi.MaxScroll, host.LastScroll);
    }

    // DeckDragGuard (boundary & corner cases)
    private sealed class DummyTimer : IDisposable
    {
        public bool Disposed { get; private set; }
        public void Dispose() => Disposed = true;
    }

    [Fact] public void DeckDragGuard_MovedResetsActivityWithoutReleasing() {
        var released = new List<string>();
        var guard = new DeckDragGuard(b => released.Add(b), (_, _) => new DummyTimer());
        guard.Pressed("left");
        guard.Moved();
        Assert.Empty(released);
        guard.ReleaseAll();
        Assert.Equal(new[] { "left" }, released);
    }

    [Fact] public void DeckDragGuard_ExpireBeforeMaxIdle_RearmsTimerInsteadOfReleasing() {
        var released = new List<string>();
        var callbacks = new List<Action>();
        var timers = new List<DummyTimer>();
        var guard = new DeckDragGuard(b => released.Add(b), (_, cb) => {
            callbacks.Add(cb);
            var t = new DummyTimer();
            timers.Add(t);
            return t;
        });
        guard.Pressed("left");
        Assert.Single(callbacks);
        // Fire immediately (< 20s MaxIdle): should rearm instead of releasing
        callbacks[0]();
        Assert.Empty(released);
        Assert.Equal(2, timers.Count);
        Assert.True(timers[0].Disposed);
        guard.ReleaseAll();
        Assert.Equal(new[] { "left" }, released);
    }

    [Fact] public void DeckDragGuard_ReleaseSpecific_OnlyReleasesRemainingButtons() {
        var released = new List<string>();
        var guard = new DeckDragGuard(b => released.Add(b), (_, _) => new DummyTimer());
        guard.Pressed("left");
        guard.Pressed("right");
        guard.Released("left");
        guard.ReleaseAll();
        Assert.Equal(new[] { "right" }, released);
    }

    [Fact] public void DeckDragGuard_ReleaseUnknownOnEmpty_DoesNotThrowOrRelease() {
        var released = new List<string>();
        var guard = new DeckDragGuard(b => released.Add(b), (_, _) => new DummyTimer());
        guard.Moved();
        guard.Released("middle");
        guard.ReleaseAll();
        Assert.Empty(released);
    }

    // RuleSet (boundary & corner cases)
    [Fact] public void RuleSet_Match_NullEmptyWhitespace_ReturnsNull() {
        var rs = new RuleSet(new (string?, RuleBehaviour)[] { ("notepad.exe", RuleBehaviour.Hide) });
        Assert.Null(rs.Match(null));
        Assert.Null(rs.Match(""));
        Assert.Null(rs.Match("   \t  "));
    }

    [Fact] public void RuleSet_Match_StripsFullWindowsAndUnixPathsAndExe() {
        var rs = new RuleSet(new (string?, RuleBehaviour)[] { ("code", RuleBehaviour.Hide) });
        Assert.Equal(RuleBehaviour.Hide, rs.Match(@"C:\Program Files\Microsoft VS Code\Code.EXE"));
        Assert.Equal(RuleBehaviour.Hide, rs.Match("/usr/bin/code"));
    }

    [Fact] public void RuleSet_DuplicateNormalizedKeys_FirstWins() {
        var rs = new RuleSet(new (string?, RuleBehaviour)[] { ("Code.exe", RuleBehaviour.Hide), ("code", RuleBehaviour.Normal) });
        Assert.Equal(1, rs.Count);
        Assert.Equal(RuleBehaviour.Hide, rs.Match("CODE"));
    }

    [Fact] public void RuleSet_BlankRulesIgnored() {
        var rs = new RuleSet(new (string?, RuleBehaviour)[] { (null, RuleBehaviour.Hide), ("", RuleBehaviour.Normal), ("   ", RuleBehaviour.Hide) });
        Assert.Equal(0, rs.Count);
    }

    [Fact] public void RuleSet_Match_ExeOnlyInput_ReturnsNull() {
        var rs = new RuleSet(new (string?, RuleBehaviour)[] { ("app.exe", RuleBehaviour.Hide) });
        Assert.Null(rs.Match(".exe"));
    }

    // AgentTranscript (boundary & corner cases)
    [Fact] public void AgentTranscript_Summarize_EmptyAndMalformedLines_Safe() {
        var summary = AgentTranscript.Summarize(new[] { "", "   ", "{not json", "[]", "{\"type\":\"unknown\"}" });
        Assert.Equal("", summary.Title);
        Assert.Equal("", summary.Prompt);
        Assert.Equal("", summary.Reply);
        Assert.Empty(summary.Steps!);
    }

    [Fact] public void AgentTranscript_StartsTurn_FiltersMetaSidechainAndXml() {
        Assert.False(AgentTranscript.StartsTurn("{\"type\":\"user\",\"isMeta\":true,\"message\":{\"content\":\"hi\"}}"));
        Assert.False(AgentTranscript.StartsTurn("{\"type\":\"user\",\"isSidechain\":true,\"message\":{\"content\":\"hi\"}}"));
        Assert.False(AgentTranscript.StartsTurn("{\"type\":\"user\",\"message\":{\"content\":\"<command-name>/help</command-name>\"}}"));
        Assert.False(AgentTranscript.StartsTurn("{\"type\":\"user\",\"message\":{\"content\":\"[Request interrupted by user]\"}}"));
        Assert.False(AgentTranscript.StartsTurn("{\"type\":\"user\",\"message\":{\"content\":[{\"type\":\"tool_result\",\"text\":\"ok\"}]}}"));
        Assert.True(AgentTranscript.StartsTurn("{\"type\":\"user\",\"message\":{\"content\":\"real question\"}}"));
    }

    [Fact] public void AgentTranscript_StartsTurn_Utf8Span_MatchesBehavior() {
        byte[] valid = Encoding.UTF8.GetBytes("{\"type\":\"event_msg\",\"payload\":{\"type\":\"item_completed\",\"item\":{\"type\":\"UserMessage\",\"content\":[{\"text\":\"hello\"}]}}}");
        byte[] invalid = Encoding.UTF8.GetBytes("{bad json \"user_message\"");
        Assert.True(AgentTranscript.StartsTurn(valid.AsSpan()));
        Assert.False(AgentTranscript.StartsTurn(invalid.AsSpan()));
        Assert.False(AgentTranscript.StartsTurn(ReadOnlySpan<byte>.Empty));
    }

    [Fact] public void AgentTranscript_Summarize_CapsStepsAt12AndClipsLongPrompt() {
        var lines = new List<string>();
        string longPrompt = new string('p', 500);
        lines.Add(JsonSerializer.Serialize(new { type = "event_msg", payload = new { type = "user_message", message = longPrompt } }));
        for (int i = 0; i < 15; i++)
        {
            lines.Add(JsonSerializer.Serialize(new
            {
                type = "assistant",
                message = new
                {
                    content = new object[]
                    {
                        new { type = "tool_use", name = "Read", input = new { file_path = $"C:\\src\\File{i}.cs" } }
                    }
                }
            }));
        }
        var summary = AgentTranscript.Summarize(lines);
        Assert.Equal(400, summary.Prompt.Length);
        Assert.EndsWith("…", summary.Prompt);
        Assert.Equal(12, summary.Steps!.Count);
        Assert.Equal("File3.cs", summary.Steps![0].Target);
        Assert.Equal("File14.cs", summary.Steps![^1].Target);
        Assert.Equal(15, summary.Activity.Reads);
    }

    [Fact] public void AgentTranscript_Summarize_DeduplicatesEditedFilesAndCountsTodos() {
        string[] lines =
        {
            "{\"type\":\"custom-title\",\"customTitle\":\"Fix bug\"}",
            "{\"type\":\"user\",\"message\":{\"content\":\"fix foo\"}}",
            "{\"type\":\"assistant\",\"message\":{\"content\":[{\"type\":\"tool_use\",\"name\":\"Edit\",\"input\":{\"file_path\":\"C:\\\\repo\\\\Foo.cs\"}},{\"type\":\"tool_use\",\"name\":\"Edit\",\"input\":{\"file_path\":\"C:\\\\repo\\\\Foo.cs\"}},{\"type\":\"tool_use\",\"name\":\"TodoWrite\",\"input\":{\"todos\":[{\"status\":\"completed\"},{\"status\":\"pending\"}]}}]}}"
        };
        var summary = AgentTranscript.Summarize(lines);
        Assert.Equal("Fix bug", summary.Title);
        Assert.Single(summary.Activity.EditedFiles);
        Assert.Equal("Foo.cs", summary.Activity.EditedFiles[0]);
        Assert.Equal(1, summary.TodoDone);
        Assert.Equal(2, summary.TodoTotal);
    }
}
