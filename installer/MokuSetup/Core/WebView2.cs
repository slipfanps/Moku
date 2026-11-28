using System.Diagnostics;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Win32;

namespace MokuSetup.Core;

/// <summary>
/// The Microsoft Edge WebView2 Runtime, which the app's web player and web tiles need. Windows 11 ships it and
/// most Windows 10 PCs have it; when it is missing, Microsoft's Evergreen bootstrapper installs it. Run without
/// elevation, the bootstrapper installs per user, so no administrator rights are needed.
/// </summary>
internal static class WebView2
{
	/// <summary>Microsoft's official Evergreen bootstrapper link.</summary>
	public const string BootstrapperUrl = "https://go.microsoft.com/fwlink/p/?LinkId=2124703";

	/// <summary>The bootstrapper (about 2 MB) then downloads the runtime itself; this is only a rough figure for the UI.</summary>
	public const long ApproxBytes = 2_000_000;

	private const string ClientKey = @"Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}";

	/// <summary>The installed runtime's version, or null (Microsoft's documented registry check).</summary>
	public static string? InstalledVersion()
	{
		if (Environment.GetEnvironmentVariable("MOKUSETUP_PRETEND_NO_WEBVIEW2") == "1")
		{
			return null;
		}
		foreach ((RegistryKey hive, string path) in new[]
		{
			(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\" + ClientKey),
			(Registry.LocalMachine, @"SOFTWARE\" + ClientKey),
			(Registry.CurrentUser, @"Software\" + ClientKey)
		})
		{
			try
			{
				using RegistryKey? key = hive.OpenSubKey(path);
				if (key?.GetValue("pv") is string pv && pv.Length > 0 && pv != "0.0.0.0")
				{
					return pv;
				}
			}
			catch (Exception)
			{
			}
		}
		return null;
	}

	public static bool IsInstalled => InstalledVersion() != null;

	/// <summary>Downloads the bootstrapper and checks that Microsoft signed it.</summary>
	public static async Task<string> DownloadBootstrapper(Action<long, long> progress, Action<string> log, CancellationToken cancel)
	{
		string path = Path.Combine(Paths.TempDir, "MicrosoftEdgeWebview2Setup.exe");
		if (File.Exists(path))
		{
			File.Delete(path);
		}
		await Downloader.Download(BootstrapperUrl, path, null, progress, log, cancel).ConfigureAwait(false);
		if (!Native.HasValidSignature(path))
		{
			File.Delete(path);
			throw new InvalidDataException(Loc.T("У загруженного установщика WebView2 нет действительной подписи.", "The downloaded WebView2 installer has no valid signature."));
		}
		string subject = "";
		try
		{
#pragma warning disable SYSLIB0057
			using X509Certificate certificate = X509Certificate.CreateFromSignedFile(path);
#pragma warning restore SYSLIB0057
			subject = certificate.Subject;
		}
		catch (Exception)
		{
		}
		if (!subject.Contains("O=Microsoft Corporation", StringComparison.Ordinal))
		{
			File.Delete(path);
			throw new InvalidDataException(Loc.T("Установщик WebView2 подписан не Microsoft: ", "The WebView2 installer is not signed by Microsoft: ") + subject);
		}
		log("WebView2 bootstrapper signature OK: " + subject);
		return path;
	}

	/// <summary>Runs the bootstrapper silently and waits for it. True when the runtime is there afterwards.</summary>
	public static async Task<bool> RunBootstrapper(string path, Action<string> log, CancellationToken cancel)
	{
		using Process process = Process.Start(new ProcessStartInfo(path, "/silent /install") { UseShellExecute = false, CreateNoWindow = true }) ?? throw new IOException("The WebView2 installer did not start");
		using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
		timeout.CancelAfter(TimeSpan.FromMinutes(15));
		try
		{
			await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
		}
		catch (OperationCanceledException)
		{
			log("WebView2 installer still running; no longer waiting for it");
			throw;
		}
		log("WebView2 installer exit code " + process.ExitCode);
		try
		{
			File.Delete(path);
		}
		catch (Exception)
		{
		}
		return IsInstalled;
	}
}
