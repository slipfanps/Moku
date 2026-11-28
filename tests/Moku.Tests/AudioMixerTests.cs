using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Moku.Core.Media;
using Moku.Services;
using Moku.Platform;
using Xunit;

namespace Moku.Tests;

public class AudioMixerTests
{
    // ==========================================
    // Tier 1
    // ==========================================
    
    [Theory]
    [InlineData("Spotify.exe", false, "spotify")]
    [InlineData("C:\\Program Files\\App.EXE", false, "app")]
    [InlineData("   browser  ", false, "browser")]
    [InlineData("sys", true, AudioMixerLogic.SystemSoundsKey)]
    public void AudioMixerLogic_NormalizeProcessKey_StripsExeAndLowercases(string input, bool isSystem, string expected)
    {
        Assert.Equal(expected, AudioMixerLogic.NormalizeProcessKey(input, isSystem));
    }

    [Fact]
    public void AudioMixerLogic_GroupSessions_MergesSameProcessByMaxPeakAndAvgOrLatestVolume()
    {
        var input = new[]
        {
            new AudioMixerEntry("app", "App", 0.5f, false, 0.1f, false, false),
            new AudioMixerEntry("app", "App 2", 0.8f, true, 0.9f, true, false)
        };

        var grouped = AudioMixerLogic.GroupSessions(input);
        Assert.Single(grouped);
        var entry = grouped[0];
        Assert.Equal("app", entry.Key);
        Assert.Equal("App", entry.Name); // Keeps first non-empty name
        Assert.Equal(0.8f, entry.Volume); // Max volume
        Assert.Equal(0.9f, entry.Peak); // Max peak
        Assert.False(entry.Muted); // Only muted if ALL are muted
        Assert.True(entry.IsActive);
    }

    [Fact]
    public void AudioMixerLogic_SortEntries_ActiveBeforeInactiveThenSystemSoundsLastOrOrdered()
    {
        var entries = new[]
        {
            new AudioMixerEntry("app_inactive", "A", 0.5f, false, 0f, false, false),
            new AudioMixerEntry("sys", "System", 0.5f, false, 0f, true, true),
            new AudioMixerEntry("app_active", "B", 0.5f, false, 0f, true, false)
        };

        var sorted = AudioMixerLogic.SortEntries(entries);
        Assert.Equal(3, sorted.Count);
        Assert.Equal("app_active", sorted[0].Key); // Active non-system
        Assert.Equal("app_inactive", sorted[1].Key); // Inactive non-system
        Assert.Equal("sys", sorted[2].Key); // System sounds always last among non-systems, or ordered by IsSystemSounds
    }

    [Theory]
    [InlineData(0.5f, 0.5f)]
    [InlineData(-0.1f, 0f)]
    [InlineData(1.5f, 1f)]
    public void AudioMixerLogic_ClampVolume_ClampsToZeroOneRange(float input, float expected)
    {
        Assert.Equal(expected, AudioMixerLogic.ClampVolume(input));
    }

    [Theory]
    [InlineData(5, 10, 5, 5)] // maxOffset = 10-5 = 5. offset 5 -> 5
    [InlineData(10, 10, 5, 5)] // maxOffset 5. offset 10 -> 5
    [InlineData(-2, 10, 5, 0)] // min 0
    public void AudioMixerLogic_ClampScrollOffset_StaysWithinContentBounds(int offset, int totalCount, int visibleRows, int expected)
    {
        Assert.Equal(expected, AudioMixerLogic.ClampScrollOffset(offset, totalCount, visibleRows));
    }

    // ==========================================
    // Tier 2
    // ==========================================

    [Fact]
    public void AudioMixerLogic_GroupSessions_EmptyInputReturnsEmpty()
    {
        Assert.Empty(AudioMixerLogic.GroupSessions(null));
        Assert.Empty(AudioMixerLogic.GroupSessions(Array.Empty<AudioMixerEntry>()));
    }

    [Fact]
    public void AudioMixerLogic_GroupSessions_SeparatesSystemSoundsFromApps()
    {
        var input = new[]
        {
            new AudioMixerEntry("app", "App", 0.5f, false, 0.1f, false, false),
            new AudioMixerEntry(AudioMixerLogic.SystemSoundsKey, "Sys", 0.5f, false, 0.1f, false, true)
        };

        var grouped = AudioMixerLogic.GroupSessions(input);
        Assert.Equal(2, grouped.Count);
        Assert.Contains(grouped, e => e.IsSystemSounds);
        Assert.Contains(grouped, e => !e.IsSystemSounds);
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void AudioMixerLogic_ClampVolume_NaNAndInfinityHandledSafely(float input)
    {
        float clamped = AudioMixerLogic.ClampVolume(input);
        Assert.True(float.IsFinite(clamped));
        Assert.InRange(clamped, 0f, 1f);
        if (!float.IsFinite(input)) Assert.Equal(0f, clamped);
    }

    [Fact]
    public void AudioMixerLogic_ClampScrollOffset_ZeroVisibleRowsOrFewerThanPageReturnsZero()
    {
        Assert.Equal(0, AudioMixerLogic.ClampScrollOffset(5, 10, 0));
        Assert.Equal(0, AudioMixerLogic.ClampScrollOffset(5, 5, 10)); // maxOffset = 5-10 < 0 -> 0
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AudioMixerLogic_NormalizeProcessKey_NullAndWhitespaceHandled(string? input)
    {
        Assert.Equal("", AudioMixerLogic.NormalizeProcessKey(input));
    }

    // ==========================================
    // Service tests
    // ==========================================

    [Fact]
    public void AudioMixerService_SeedDemoEntries_SetsDemoModeAndPopulatesEntries()
    {
        using var service = new AudioMixerService();
        service.SeedDemoEntries();
        Assert.NotEmpty(service.Entries);
        // Toggle watching should have no effect on demo mode
        service.SetWatching(true);
        Assert.NotEmpty(service.Entries);
    }

    [Fact]
    public void AudioMixerService_SetWatching_TogglesWatchingState()
    {
        using var service = new AudioMixerService();
        service.SetWatching(true);
        Assert.True(service.IsWatching);
        service.SetWatching(false);
        Assert.False(service.IsWatching);
    }

    [Fact]
    public void AudioMixerService_SetVolume_UpdatesEntryWhenInDemoMode()
    {
        using var service = new AudioMixerService();
        service.SeedDemoEntries();
        var entry = service.Entries.First();
        
        service.SetVolume(entry.Key, 0.2f);
        var updatedEntry = service.Entries.First(e => e.Key == entry.Key);
        
        Assert.Equal(0.2f, updatedEntry.Volume);
    }

    [Fact]
    public void AudioMixerService_ToggleMute_UpdatesEntryWhenInDemoMode()
    {
        using var service = new AudioMixerService();
        service.SeedDemoEntries();
        var entry = service.Entries.First();
        bool initialMute = entry.Muted;
        
        service.ToggleMute(entry.Key);
        var updatedEntry = service.Entries.First(e => e.Key == entry.Key);
        
        Assert.NotEqual(initialMute, updatedEntry.Muted);
    }
}
