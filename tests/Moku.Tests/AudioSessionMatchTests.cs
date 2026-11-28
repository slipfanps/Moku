using System;
using Xunit;
using Moku.Core.Media;

namespace Moku.Tests;

public class AudioSessionMatchTests
{
    [Fact] public void Matches_ExactProcessName() { Assert.True(AudioSessionMatch.Matches("test", "test", "test.exe")); }
    [Fact] public void Matches_EmptyProcessName() { Assert.False(AudioSessionMatch.Matches("test", "", "test.exe")); }
    [Fact] public void Matches_FirefoxAlias() { Assert.True(AudioSessionMatch.Matches("308046b0af4a39cb", "firefox", "firefox.exe")); }
    [Fact] public void Matches_EdgeAlias() { Assert.True(AudioSessionMatch.Matches("microsoft.microsoftedge", "msedge", "msedge.exe")); }
    [Fact] public void Matches_ArcAlias() { Assert.True(AudioSessionMatch.Matches("thebrowsercompany.arc", "arc", "arc.exe")); }
    [Fact] public void Matches_CaseInsensitive() { Assert.True(AudioSessionMatch.Matches("TEST", "test", "TEST.EXE")); }
}
