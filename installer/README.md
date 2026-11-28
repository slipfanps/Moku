# Moku installer

`MokuSetup-<version>.exe` installs Moku for the current user, without administrator rights, and downloads what the
app needs on a new PC. Russian first, English on request (`--lang en` or the switch in the window).

## Build

```powershell
powershell -ExecutionPolicy Bypass -File installer\build.ps1            # one exe
powershell -ExecutionPolicy Bypass -File installer\build.ps1 -Sidecar   # exe + Moku.payload
```

The script publishes `src/Moku` self-contained for win-x64 (Release, no debug symbols), asks the published
app what it can download (`Moku.exe --install-models --list`, against empty folders), zips the app, publishes
`installer/MokuSetup` self-contained single-file with compression, and writes `dist/installer/MokuSetup-<version>.exe`.
The version is `AssemblyInformationalVersion` from `src/Moku/Properties/AssemblyInfo.cs`. Every build and app
launch holds the `Global\MokuBuild` lock.

## Payload: appended to the exe

The published app (about 300 MB, 540 files) is a zip of about 110 MB. It is appended to the end of `MokuSetup.exe`
followed by a 48-byte trailer: SHA-256 of the zip, its length, `MOKUPAY1`. The installer reads the zip straight out
of its own file and checks the SHA-256 before unpacking. This was chosen over an embedded .NET resource, which the
single-file host would decompress into memory at start (110 MB of RAM and a slow start), and over a sidecar file,
which users lose when they copy only the exe. A single 170 MB exe is fine for any download host. `-Sidecar` still
writes `Moku.payload` next to a bare exe (same format) for hosts with a size limit; the installer looks for the
appended payload first, then `Moku.payload`, then `--payload <file>`.

## What it installs and where

| What | Where |
| --- | --- |
| The app (`Moku.exe` and its runtime) | `%LOCALAPPDATA%\Programs\Moku` (changeable on the Location page) |
| `MokuUninstall.exe`, `moku-install.json` (the file list) | same folder |
| Shortcuts «Моку» | Start menu; desktop (optional) |
| Apps entry | `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\Moku` |
| Start at sign-in (optional) | `HKCU\...\Run`, value `Moku`, the same entry the app's own setting writes |
| Settings, logs | `%APPDATA%\Moku` (the app's; untouched unless the uninstaller is asked to delete it) |
| Speech models, voices | `%LOCALAPPDATA%\Moku\Assistant` (the app's ModelStore/VoiceStore folders) |

No VC++ redistributable is needed: the app is self-contained, and its native DLLs (sherpa-onnx, onnxruntime,
piper-phonemize, SkiaSharp, HarfBuzz) link the C runtime statically; libvosk brings its MinGW runtime DLLs along.
The only system prerequisite is the WebView2 Runtime, offered only when it is missing and installed per user with
Microsoft's Evergreen bootstrapper, whose Microsoft signature is checked first.

## Downloads

Models and voices are downloaded by the installed app itself, through a small switch in
`src/Moku/Moku/Program.cs`:

```
Moku.exe --install-models --list               # id, bytes missing, ready, name, Russian name, licence
Moku.exe --install-models speech:ru piper:irina  # progress/ok/fail lines; "cancel" on stdin stops it
```

So URLs, archive layout and folders stay the app's own (ModelStore, VoiceStore), and the MOKU_DATA_DIR,
MOKU_MODELS_DIR and MOKU_VOICES_DIR overrides apply. The installer shows bytes, speed and time left,
retries each item three times, then offers Try again / Skip, and can stop the download. A retry skips the models
that already finished.

## Renaming the app

All names shared with the app live in `MokuSetup/Core/Brand.cs` (exe name, data folder, `MOKU_` override
prefix, startup value, overlay window class, display name, publisher) and in `$AppExeName` / `$EnvPrefix` at the top
of `build.ps1`. Old names stay in the `Legacy*` lists, so an upgrade still detects, closes and replaces an install
made before the rename. Closing the running app matches any process whose exe lies in the install folder, so it
does not depend on the exe name.

## Command line

```
MokuSetup.exe [--lang ru|en] [--payload <file>] [--log <file>] [--dir <folder>]
MokuSetup.exe --quiet [--dir <folder>] [--components speech,voices,silero,webview2,piper:irina,...|none]
              [--no-desktop-shortcut] [--no-autostart] [--launch]
MokuUninstall.exe [--quiet] [--delete-data] [--delete-downloads]     (or MokuSetup.exe --uninstall)
```

Exit codes: 0 done, 1 failed, 2 installed but some downloads skipped, 3 cancelled. Logs go to `%TEMP%\MokuSetup`.
Development helpers: `--render-pages <folder>` (PNG of every page), `--check-webview2-download` (downloads and
verifies the WebView2 bootstrapper, never runs it), `MOKUSETUP_PRETEND_NO_WEBVIEW2=1`, `MOKUSETUP_DRAWN_CAPTION=1`.
