using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using Moku.Configuration;
using Moku.Platform;
using Moku.Services;
using Moku.Rendering;

namespace Moku.Tests;

public class M1M2RegressionTests
{
    // ==========================================
    // AppPaths.MOKU_DATA_DIR isolation
    // ==========================================
    [Fact]
    public void AppPaths_ResolveDataDirectory_WithOverride_ReturnsFullPath()
    {
        string overrideDir = "C:\\Temp\\MokuOverride";
        string result = AppPaths.ResolveDataDirectory(overrideDir);
        Assert.Equal(Path.GetFullPath(overrideDir), result);
    }

    [Fact]
    public void AppPaths_ResolveDataDirectory_WithoutOverride_ReturnsAppData()
    {
        string expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Moku");
        string result = AppPaths.ResolveDataDirectory(null);
        Assert.Equal(expected, result);

        result = AppPaths.ResolveDataDirectory("   ");
        Assert.Equal(expected, result);
    }

    [Fact]
    public void AppPaths_ResolveLegacyDirectory_WithOverride_ReturnsSubdir()
    {
        string overrideDir = "C:\\Temp\\MokuOverride";
        string dataDir = "C:\\DataDir";
        string result = AppPaths.ResolveLegacyDirectory(overrideDir, dataDir);
        Assert.Equal(Path.Combine(dataDir, "legacy"), result);
    }

    // ==========================================
    // SenderIcons bounded LRU
    // ==========================================
    [Fact]
    public async Task SenderIcons_BoundedLRU_EvictsOldest()
    {
        using var senderIcons = new SenderIcons();
        for (int i = 0; i < 55; i++)
        {
            await senderIcons.ForAsync(null!, "appId" + i, "AppName");
        }

        var iconsField = typeof(SenderIcons).GetField("_icons", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var lruField = typeof(SenderIcons).GetField("_lru", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        var icons = (System.Collections.IDictionary)iconsField.GetValue(senderIcons);
        var lru = (System.Collections.ICollection)lruField.GetValue(senderIcons);

        Assert.Equal(50, icons.Count);
        Assert.Equal(50, lru.Count);
        Assert.False(icons.Contains("appId0"));
        Assert.True(icons.Contains("appId54"));
    }

    // ==========================================
    // ForegroundWatcher snapshot
    // ==========================================
    [Fact]
    public void ForegroundWatcher_Snapshot_SafelyReturns()
    {
        using var watcher = new ForegroundWatcher();
        var snapshot = watcher.ReadSnapshot();
        Assert.NotNull(snapshot.ForegroundProcess);
    }

    // ==========================================
    // WallpaperBackdrop lease/shutdown/Under() safety
    // ==========================================
    [Fact]
    public void WallpaperBackdrop_Shutdown_SafeToCallMultipleTimes()
    {
        WallpaperBackdrop.Shutdown();
        WallpaperBackdrop.Shutdown(); // Multiple calls are safe
    }

    [Fact]
    public void WallpaperBackdrop_Lease_IsThreadSafeAndDisposablesAreHandled()
    {
        using var image = SkiaSharp.SKImage.Create(new SkiaSharp.SKImageInfo(10, 10));
        var realBackdrop = new Moku.Rendering.GlassBackdrop(image, new SkiaSharp.SKPointI(0, 0), 0.5f);

        var bag = new System.Collections.Concurrent.ConcurrentBag<IDisposable>();

        Parallel.For(0, 100, i =>
        {
            var cropped = WallpaperBackdrop.Under(realBackdrop, new SkiaSharp.SKRectI(0, 0, 5, 5));
            Assert.NotNull(cropped);

            var lease = WallpaperBackdrop.LeaseStill();
            if (lease != null)
            {
                if (i % 2 == 0)
                    bag.Add(lease);
                else
                    lease.Dispose();
            }
        });

        foreach (var lease in bag)
        {
            lease?.Dispose();
        }
    }
}
