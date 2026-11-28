using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Moku.Core.Widgets;
using Moku.Core.Motion;
using Moku.Core.Rules;
using Moku.Core.Agents;
using Moku.Core.Diagnostics;
using Moku.Core.Integrations;
using Moku.Core.Deck;

namespace Moku.Tests;

public class Tier1Tests
{
    // Calculator
    [Fact] public void Calculator_Add() { var res = Calculator.Evaluate("2+2"); Assert.True(res.Ok); Assert.Equal(4.0, res.Value); }
    [Fact] public void Calculator_Subtract() { var res = Calculator.Evaluate("10-5"); Assert.True(res.Ok); Assert.Equal(5.0, res.Value); }
    [Fact] public void Calculator_Multiply() { var res = Calculator.Evaluate("3*4"); Assert.True(res.Ok); Assert.Equal(12.0, res.Value); }
    [Fact] public void Calculator_Divide() { var res = Calculator.Evaluate("10/2"); Assert.True(res.Ok); Assert.Equal(5.0, res.Value); }
    [Fact] public void Calculator_Invalid() { var res = Calculator.Evaluate("abc"); Assert.False(res.Ok); }
    [Fact] public void Calculator_Empty() { var res = Calculator.Evaluate(""); Assert.False(res.Ok); }

    // ReminderList
    [Fact] public void ReminderList_Add() { var rl = new ReminderList(); rl.Add("hello", DateTimeOffset.UtcNow.AddHours(1)); Assert.Equal(1, rl.Count); }
    [Fact] public void ReminderList_Remove() { var rl = new ReminderList(); rl.Add("hello", DateTimeOffset.UtcNow.AddHours(1)); rl.Remove(rl.Next.Id); Assert.Equal(0, rl.Count); }
    [Fact] public void ReminderList_Order() { 
        var rl = new ReminderList(); 
        var now = DateTimeOffset.UtcNow;
        rl.Add("first", now.AddHours(1)); 
        rl.Add("second", now.AddMinutes(30)); 
        Assert.Equal("second", rl.Next.Text); 
    }
    [Fact] public void ReminderList_PastDue() { 
        var rl = new ReminderList(); 
        rl.Add("past", DateTimeOffset.UtcNow.AddHours(-1)); 
        Assert.True(rl.Next.Due <= DateTimeOffset.UtcNow); 
    }
    [Fact] public void ReminderList_Update() {
        var rl = new ReminderList(); 
        rl.Add("to_update", DateTimeOffset.UtcNow.AddHours(1));
        var id = rl.Next.Id;
        rl.Remove(id);
        rl.Add("updated", DateTimeOffset.UtcNow.AddHours(2));
        Assert.Equal("updated", rl.Next.Text);
    }

    // MiniHttp
    [Fact] public void MiniHttp_ParseGet() { 
        var parsed = MiniHttp.ParseHead("GET /api HTTP/1.1\r\nHost: localhost\r\n\r\n"); 
        Assert.Equal("GET", parsed.Method); 
        Assert.Equal("/api", parsed.Path); 
    }
    [Fact] public void MiniHttp_ParsePost() { 
        var parsed = MiniHttp.ParseHead("POST /submit HTTP/1.1\r\nHost: localhost\r\n\r\n"); 
        Assert.Equal("POST", parsed.Method); 
    }
    [Fact] public void MiniHttp_ParseQuery() { 
        var parsed = MiniHttp.ParseHead("GET /api?a=1&b=2 HTTP/1.1\r\nHost: localhost\r\n\r\n"); 
        Assert.Equal("1", parsed.Query["a"]); 
        Assert.Equal("2", parsed.Query["b"]); 
    }
    [Fact] public void MiniHttp_ParseHeaders() { 
        var parsed = MiniHttp.ParseHead("GET / HTTP/1.1\r\nHost: localhost\r\nAccept: */*\r\n\r\n"); 
        Assert.Equal("*/*", parsed.Headers["accept"]); 
    }
    [Fact] public void MiniHttp_ParseInvalid() { 
        var parsed = MiniHttp.ParseHead("INVALID"); 
        Assert.Null(parsed); 
    }

    private class DummyDeckHost : IDeckHost
    {
        public string PcName => "Test";
        public string AccentHex => "#000000";
        public IReadOnlyList<DeckAction> Apps => new List<DeckAction>();
        public DeckStatus Status() => default;
        public void RunAction(string id) {}
        public void MouseMove(int dx, int dy) {}
        public void MouseClick(string button) {}
        public void MousePress(string button) {}
        public void MouseRelease(string button) {}
        public void Scroll(int amount) {}
        public void Type(string text) {}
        public void SetVolume(double level) {}
        public void Seek(double position) {}
        public byte[]? Artwork() => null;
        public byte[]? AppIcon(string id) => null;
        public IReadOnlyList<DeckAppChoice> AppChoices() => new List<DeckAppChoice>();
        public byte[]? ChoiceIcon(string id) => null;
        public void AddApp(string id) {}
        public void RemoveApp(string id) {}
    }

    // DeckApi
    private DeckApi CreateDeckApi(DeckPairing? pairing = null) => new DeckApi(
        new DummyDeckHost(),
        pairing ?? new DeckPairing(() => DateTimeOffset.UtcNow),
        () => new HashSet<string> { "localhost:8080" },
        _ => null,
        () => DateTimeOffset.UtcNow,
        (t, a) => null!);

    [Fact] public void DeckApi_Forbidden() { 
        var api = CreateDeckApi();
        var req = new DeckRequest("GET", "/api", "badhost", "text/plain", "", Array.Empty<byte>(), "127.0.0.1", "");
        Assert.Equal(403, api.Handle(req).Status);
    }
    [Fact] public void DeckApi_Unauthorized() { 
        var api = CreateDeckApi();
        var req = new DeckRequest("GET", "/api/deck", "localhost:8080", "text/plain", "Bearer bad", Array.Empty<byte>(), "127.0.0.1", "");
        Assert.Equal(401, api.Handle(req).Status);
    }
    [Fact] public void DeckApi_Options() { 
        var api = CreateDeckApi();
        var req = new DeckRequest("OPTIONS", "/api/deck", "localhost:8080", "text/plain", "", Array.Empty<byte>(), "127.0.0.1", "");
        var res = api.Handle(req);
        Assert.Equal(405, res.Status);
    }
    [Fact] public void DeckApi_NotFound() { 
        var api = CreateDeckApi();
        var req = new DeckRequest("GET", "/notfound", "localhost:8080", "text/plain", "", Array.Empty<byte>(), "127.0.0.1", "");
        Assert.Equal(404, api.Handle(req).Status);
    }
    [Fact] public void DeckApi_Pairing() { 
        var api = CreateDeckApi();
        var req = new DeckRequest("POST", "/api/pair", "localhost:8080", "application/json", "", Array.Empty<byte>(), "127.0.0.1", "");
        var res = api.Handle(req);
        Assert.Equal(400, res.Status);
    }
    [Fact] public void DeckApi_Pairing_ValidJson() {
        var pairing = new DeckPairing(() => DateTimeOffset.UtcNow);
        string code = pairing.NewCode();
        var api = CreateDeckApi(pairing);
        byte[] body = System.Text.Encoding.UTF8.GetBytes($"{{\"code\":\"{code}\"}}");
        var req = new DeckRequest("POST", "/api/pair", "localhost:8080", "application/json", "", body, "127.0.0.1", "iPhone Safari");
        var res = api.Handle(req);
        Assert.Equal(200, res.Status);
        using var doc = System.Text.Json.JsonDocument.Parse(res.Body);
        Assert.True(doc.RootElement.GetProperty("success").GetBoolean());
        Assert.False(string.IsNullOrEmpty(doc.RootElement.GetProperty("data").GetProperty("ticket").GetString()));
    }

    // DeckDragGuard
    [Fact] public void DeckDragGuard_PressRelease() { 
        bool rel = false; var g = new DeckDragGuard(b => rel = true, (t, a) => null!); 
        g.Pressed("left"); g.ReleaseAll(); Assert.True(rel); 
    }
    [Fact] public void DeckDragGuard_NoPressRelease() { 
        bool rel = false; var g = new DeckDragGuard(b => rel = true, (t, a) => null!); 
        g.ReleaseAll(); Assert.False(rel); 
    }
    [Fact] public void DeckDragGuard_MultiplePress() { 
        int rel = 0; var g = new DeckDragGuard(b => rel++, (t, a) => null!); 
        g.Pressed("left"); g.Pressed("right"); g.ReleaseAll(); Assert.Equal(2, rel); 
    }
    [Fact] public void DeckDragGuard_ReleaseSpecific() { 
        bool rel = false; var g = new DeckDragGuard(b => rel = true, (t, a) => null!); 
        g.Pressed("left"); g.Released("left"); Assert.False(rel); g.ReleaseAll(); Assert.False(rel); 
    }
    [Fact] public void DeckDragGuard_DuplicatePress() { 
        int rel = 0; var g = new DeckDragGuard(b => rel++, (t, a) => null!); 
        g.Pressed("left"); g.Pressed("left"); g.ReleaseAll(); Assert.Equal(1, rel); 
    }

    // Spring
    [Fact] public void Spring_UpdateForward() { var sp = new Spring(new SpringSpec(100f, 10f), 0f); sp.Target = 100f; sp.Update(0.1f); Assert.True(sp.Value > 0f); }
    [Fact] public void Spring_UpdateBackward() { var sp = new Spring(new SpringSpec(100f, 10f), 100f); sp.Target = 0f; sp.Update(0.1f); Assert.True(sp.Value < 100f); }
    [Fact] public void Spring_Resting() { var sp = new Spring(new SpringSpec(100f, 10f), 50f); sp.Target = 50f; sp.Update(0.1f); Assert.Equal(50f, sp.Value); }
    [Fact] public void Spring_ZeroDamping() { var sp = new Spring(new SpringSpec(100f, 0f), 0f); sp.Target = 100f; sp.Update(0.1f); Assert.True(sp.Value > 0f); }
    [Fact] public void Spring_HighTension() { var sp = new Spring(new SpringSpec(1000f, 10f), 0f); sp.Target = 100f; sp.Update(0.01f); Assert.True(sp.Value > 0f); }

    // RuleSet
    [Fact] public void RuleSet_MatchExact() { var rs = new RuleSet(new (string?, RuleBehaviour)[] { ("a.exe", RuleBehaviour.Hide) }); Assert.Equal(RuleBehaviour.Hide, rs.Match("a.exe")); }
    [Fact] public void RuleSet_MatchNull() { var rs = new RuleSet(new (string?, RuleBehaviour)[] { ("a.exe", RuleBehaviour.Hide) }); Assert.Null(rs.Match("b.exe")); }
    [Fact] public void RuleSet_MatchEmpty() { var rs = new RuleSet(new (string?, RuleBehaviour)[0]); Assert.Null(rs.Match("a.exe")); }
    [Fact] public void RuleSet_MatchMultiple() { var rs = new RuleSet(new (string?, RuleBehaviour)[] { ("a.exe", RuleBehaviour.Hide), ("b.exe", RuleBehaviour.Normal) }); Assert.Equal(RuleBehaviour.Normal, rs.Match("b.exe")); }
    [Fact] public void RuleSet_MatchCaseInsensitive() { var rs = new RuleSet(new (string?, RuleBehaviour)[] { ("a.exe", RuleBehaviour.Hide) }); Assert.Equal(RuleBehaviour.Hide, rs.Match("A.EXE")); }

    // AgentTranscript
    [Fact] public void AgentTranscript_Start1() { Assert.True(AgentTranscript.StartsTurn("{\"type\":\"event_msg\",\"payload\":{\"type\":\"user_message\",\"message\":\"hi\"}}")); }
    [Fact] public void AgentTranscript_Start2() { Assert.False(AgentTranscript.StartsTurn("{\"type\":\"other\"}")); }
    [Fact] public void AgentTranscript_Start3() { Assert.False(AgentTranscript.StartsTurn("invalid")); }
    [Fact] public void AgentTranscript_Start4() { Assert.False(AgentTranscript.StartsTurn("")); }
    [Fact] public void AgentTranscript_Start5() { Assert.False(AgentTranscript.StartsTurn("{}")); }

    // SurfaceSafety
    [Fact] public void SurfaceSafety_Safe1() { var r = SurfaceSafety.Start(new SurfaceSafetyState(), "black", DateTimeOffset.UtcNow); Assert.Equal("black", r.Surface); }
    [Fact] public void SurfaceSafety_Safe2() { var r = SurfaceSafety.Start(new SurfaceSafetyState(), "white", DateTimeOffset.UtcNow); Assert.Equal("white", r.Surface); }
    [Fact] public void SurfaceSafety_Safe3() { var s = new SurfaceSafetyState(); SurfaceSafety.Start(s, "black", DateTimeOffset.UtcNow); var r = SurfaceSafety.Start(s, "black", DateTimeOffset.UtcNow.AddSeconds(1)); Assert.Equal("black", r.Surface); }
    [Fact] public void SurfaceSafety_Safe4() { var r = SurfaceSafety.Start(new SurfaceSafetyState(), null, DateTimeOffset.UtcNow); Assert.Null(r.Surface); }
    [Fact] public void SurfaceSafety_Safe5() { var r = SurfaceSafety.Start(new SurfaceSafetyState(), "black", DateTimeOffset.UtcNow); Assert.False(r.Reverted); }

    // SettingsRepair
    [Fact] public void SettingsRepair_PortNormal() { Assert.Equal(2000, SettingsRepair.Port(2000, 3000)); }
    [Fact] public void SettingsRepair_PortLow() { Assert.Equal(3000, SettingsRepair.Port(10, 3000)); }
    [Fact] public void SettingsRepair_PortHigh() { Assert.Equal(3000, SettingsRepair.Port(70000, 3000)); }
    [Fact] public void SettingsRepair_PortBoundMin() { Assert.Equal(1024, SettingsRepair.Port(1024, 3000)); }
    [Fact] public void SettingsRepair_PortBoundMax() { Assert.Equal(65535, SettingsRepair.Port(65535, 3000)); }
}
