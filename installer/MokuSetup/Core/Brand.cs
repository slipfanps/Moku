namespace MokuSetup.Core;

/// <summary>
/// Every name the installer shares with the app, in one place. The app is due to be renamed (Moku.exe to
/// Moku.exe, %APPDATA%\Moku to %APPDATA%\Moku, and so on): change the constants here and $AppExeName in
/// installer/build.ps1, and keep the old names in the Legacy lists so an upgrade still finds, closes and
/// replaces an install made before the rename.
/// </summary>
internal static class Brand
{
	/// <summary>Shortcut name and the "Apps &amp; features" name.</summary>
	public const string DisplayName = "Moku";

	public const string Publisher = "Moku";

	/// <summary>The app's exe in the install folder.</summary>
	public const string AppExe = "Moku.exe";

	/// <summary>The app's data folders: %APPDATA%\{DataFolder} and %LOCALAPPDATA%\{DataFolder} (AppPaths, ModelStore, VoiceStore).</summary>
	public const string DataFolder = "Moku";

	/// <summary>Prefix of the app's folder overrides: {EnvPrefix}DATA_DIR, {EnvPrefix}MODELS_DIR, {EnvPrefix}VOICES_DIR.</summary>
	public const string EnvPrefix = "MOKU_";

	/// <summary>The HKCU\...\Run value the app's own "Run at startup" writes (StartupRegistration in the app).</summary>
	public const string StartupValue = "Moku";

	/// <summary>The app's overlay window class; WM_CLOSE to it ends the app cleanly.</summary>
	public const string OverlayWindowClass = "Moku.Overlay";

	/// <summary>Names an older install may still use; detected, closed and cleaned up as well.</summary>
	public static readonly string[] LegacyAppExes = { "NotchPixel.exe" }; // keep-old-name

	public static readonly string[] LegacyStartupValues = { "NotchPixel" }; // keep-old-name

	public static readonly string[] LegacyOverlayClasses = { "NotchPixel.Overlay" }; // keep-old-name

	public static IEnumerable<string> AllAppExes => LegacyAppExes.Prepend(AppExe).Distinct(StringComparer.OrdinalIgnoreCase);

	public static IEnumerable<string> AllStartupValues => LegacyStartupValues.Prepend(StartupValue).Distinct(StringComparer.OrdinalIgnoreCase);

	public static IEnumerable<string> AllOverlayClasses => LegacyOverlayClasses.Prepend(OverlayWindowClass).Distinct(StringComparer.Ordinal);
}
