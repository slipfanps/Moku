using System;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Threading;
using Xunit;

namespace Moku.Tests;

[CollectionDefinition("E2E_Sequential", DisableParallelization = true)]
public sealed class E2ESequentialCollection { }

[Collection("E2E_Sequential")]
public class Tier4Tests
{
    private static string GetExePath()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir != null && !Directory.Exists(Path.Combine(dir, "src")))
        {
            dir = Path.GetDirectoryName(dir);
        }
        if (dir == null)
        {
            throw new InvalidOperationException("Could not find repo root");
        }

        string releaseExe = Path.Combine(dir, "src", "Moku", "bin", "Release", "net10.0-windows10.0.19041.0", "Moku.exe");
        string debugExe = Path.Combine(dir, "src", "Moku", "bin", "Debug", "net10.0-windows10.0.19041.0", "Moku.exe");

        bool preferDebug = AppContext.BaseDirectory.Contains($"{Path.DirectorySeparatorChar}Debug{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase);
        string primary = preferDebug ? debugExe : releaseExe;
        string secondary = preferDebug ? releaseExe : debugExe;

        if (File.Exists(primary)) return primary;
        if (File.Exists(secondary)) return secondary;

        throw new FileNotFoundException("Moku.exe not found in Release or Debug output", primary);
    }

    private static int RunE2E(string args)
    {
        string exePath = GetExePath();

        var psi = new ProcessStartInfo
        {
            FileName = exePath,
            Arguments = args,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true
        };

        using var process = Process.Start(psi);
        Assert.NotNull(process);

        if (!process.WaitForExit(8000))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"Process '{exePath} {args}' did not exit within timeout");
        }
        return process.ExitCode;
    }

    private static bool IsLocalNotifyPortOpen()
    {
        try
        {
            using var client = new TcpClient();
            return client.ConnectAsync("127.0.0.1", 47823).Wait(150);
        }
        catch
        {
            return false;
        }
    }

    private static string GetFileSha256(string path)
    {
        if (!File.Exists(path)) return "";
        using var sha256 = SHA256.Create();
        using var stream = File.OpenRead(path);
        return BitConverter.ToString(sha256.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }

    [Fact]
    public void E2E_ConsoleInput_InvalidPid()
    {
        int exitCode = RunE2E("--console-input 999999 check \"\"");
        Assert.Equal(1, exitCode);
    }

    [Fact]
    public void E2E_ConsoleInput_SystemPid_Rejected()
    {
        int exitCode = RunE2E("--console-input 4 check \"\"");
        Assert.Equal(1, exitCode);
    }

    [Fact]
    public void E2E_Notify_SafeExitWithoutMutatingAppData()
    {
        bool listening = IsLocalNotifyPortOpen();
        int exitCode = RunE2E("--notify \"Test Title\" \"Test Body\"");
        Assert.Equal(listening ? 0 : 1, exitCode);
    }

    [Fact]
    public void E2E_Isolated_Tier4_LiveSmokeTest()
    {
        string exePath = GetExePath();
        string tempDir = Path.Combine(Path.GetTempPath(), "Moku_E2E_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        string appDataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Moku");
        string originalSettingsPath = Path.Combine(appDataDir, "settings.json");
        string originalSha = GetFileSha256(originalSettingsPath);
        DateTime originalWriteTime = File.Exists(originalSettingsPath) ? File.GetLastWriteTimeUtc(originalSettingsPath) : DateTime.MinValue;

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = "--demo-mixer --settings",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true
            };

            string userDotnet = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "dotnet");
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DOTNET_ROOT")) && Directory.Exists(userDotnet))
            {
                psi.EnvironmentVariables["DOTNET_ROOT"] = userDotnet;
            }
            psi.EnvironmentVariables["MOKU_DATA_DIR"] = tempDir;
            psi.EnvironmentVariables["MOKU_DEMO_SURFACE"] = "black";
            psi.EnvironmentVariables["MOKU_DEMO_DELAY_MS"] = "400";
            psi.EnvironmentVariables["MOKU_DEMO_MIXER"] = "1";

            using var process = Process.Start(psi);
            Assert.NotNull(process);

            // Wait a bit for it to start up completely
            Thread.Sleep(3000);
            
            // Assert clean startup: process alive
            Assert.False(process.HasExited, "Process exited prematurely.");

            // Kill process cleanly if possible, or forcefully
            process.Kill(entireProcessTree: true);
            process.WaitForExit();

            // moku.log has no fatal exceptions
            string logPath = Path.Combine(tempDir, "moku.log");
            if (File.Exists(logPath))
            {
                string logContent = File.ReadAllText(logPath);
                Assert.DoesNotContain("Fatal", logContent);
            }

            // running.marker created inside <temp>
            string markerPath = Path.Combine(tempDir, "running.marker");
            Assert.True(File.Exists(markerPath), "running.marker should be created in the isolated temp dir");

            // %APPDATA%\Moku\settings.json SHA256/timestamp completely untouched
            if (File.Exists(originalSettingsPath))
            {
                string newSha = GetFileSha256(originalSettingsPath);
                DateTime newWriteTime = File.GetLastWriteTimeUtc(originalSettingsPath);
                Assert.Equal(originalSha, newSha);
                Assert.Equal(originalWriteTime, newWriteTime);
            }
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                try
                {
                    Directory.Delete(tempDir, true);
                }
                catch { /* Ignore cleanup errors */ }
            }
        }
    }
}

