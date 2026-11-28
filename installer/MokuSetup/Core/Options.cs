namespace MokuSetup.Core;

/// <summary>
/// Command line. With no arguments the installer opens its window.
/// <code>
/// MokuSetup.exe [--lang ru|en] [--payload &lt;file&gt;] [--log &lt;file&gt;]
///   --quiet                  install without a window; with
///     --dir &lt;folder&gt;         install folder (default %LOCALAPPDATA%\Programs\Moku)
///     --components &lt;list&gt;   comma-separated: speech, voices (all Piper + Supertonic), silero, webview2,
///                            or item ids such as piper:irina; "none" for the app only (default: speech, webview2 if missing)
///     --no-desktop-shortcut  --no-autostart  --launch
/// MokuSetup.exe --uninstall [--quiet] [--dir &lt;folder&gt;] [--delete-data] [--delete-downloads]
/// MokuUninstall.exe          same as --uninstall (the copy in the install folder)
/// </code>
/// Exit codes: 0 done, 1 failed, 2 installed but some downloads were skipped, 3 cancelled.
/// </summary>
internal sealed class Options
{
	public bool Uninstall { get; private set; }

	public bool Quiet { get; private set; }

	public bool? Russian { get; private set; }

	public string? Payload { get; private set; }

	public string? Log { get; private set; }

	public string? Dir { get; private set; }

	public string? Components { get; private set; }

	public bool DesktopShortcut { get; private set; } = true;

	public bool Autostart { get; private set; } = true;

	public bool Launch { get; private set; }

	public bool DeleteData { get; private set; }

	public bool DeleteDownloads { get; private set; }

	/// <summary>Development: render every page to PNG files in this folder and exit.</summary>
	public string? RenderPages { get; private set; }

	/// <summary>Diagnostics: download the WebView2 bootstrapper, check Microsoft's signature, delete it, exit. Never runs it.</summary>
	public bool CheckWebView2Download { get; private set; }

	public static Options Parse(string[] args)
	{
		Options o = new Options();
		string self = Path.GetFileNameWithoutExtension(Environment.ProcessPath ?? "");
		o.Uninstall = self.StartsWith("MokuUninstall", StringComparison.OrdinalIgnoreCase);
		for (int i = 0; i < args.Length; i++)
		{
			string a = args[i].ToLowerInvariant();
			string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException("Missing value after " + args[i]);
			switch (a)
			{
				case "--uninstall":
				case "/uninstall":
					o.Uninstall = true;
					break;
				case "--quiet":
				case "/quiet":
				case "/s":
				case "--silent":
					o.Quiet = true;
					break;
				case "--lang":
					o.Russian = !Next().StartsWith("en", StringComparison.OrdinalIgnoreCase);
					break;
				case "--payload":
					o.Payload = Next();
					break;
				case "--log":
					o.Log = Next();
					break;
				case "--dir":
					o.Dir = Next();
					break;
				case "--components":
					o.Components = Next();
					break;
				case "--no-desktop-shortcut":
					o.DesktopShortcut = false;
					break;
				case "--desktop-shortcut":
					o.DesktopShortcut = true;
					break;
				case "--no-autostart":
					o.Autostart = false;
					break;
				case "--autostart":
					o.Autostart = true;
					break;
				case "--launch":
					o.Launch = true;
					break;
				case "--delete-data":
					o.DeleteData = true;
					break;
				case "--delete-downloads":
					o.DeleteDownloads = true;
					break;
				case "--render-pages":
					o.RenderPages = Next();
					break;
				case "--check-webview2-download":
					o.CheckWebView2Download = true;
					o.Quiet = true;
					break;
				default:
					throw new ArgumentException("Unknown option " + args[i]);
			}
		}
		return o;
	}
}
