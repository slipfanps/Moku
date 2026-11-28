<#
.SYNOPSIS
    Builds the Moku installer in one go: dist/installer/MokuSetup-<version>.exe

.DESCRIPTION
    1. Publishes the app (src/Moku) self-contained for win-x64, Release, without debug symbols.
    2. Asks the published app what it can download (Moku.exe --install-models --list, run against empty
       temporary folders, so the sizes are those of a fresh PC) and writes items.tsv.
    3. Packs the app into a zip "payload": app/**, payload.json (version, sizes) and items.tsv.
    4. Publishes installer/MokuSetup self-contained, single-file, compressed.
    5. Appends the payload to MokuSetup.exe, followed by a 48-byte trailer (SHA-256 of the zip, its length,
       "MOKUPAY1"). With -Sidecar the exe stays bare and the payload is written next to it as Moku.payload.

    The version comes from src/Moku/Properties/AssemblyInfo.cs (AssemblyInformationalVersion), falling back
    to <Version> in src/Moku/Moku.csproj. Every build and app launch holds the shared
    Global\MokuBuild lock. Keep this file ASCII: Windows PowerShell 5.1 reads it as ANSI.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File installer\build.ps1
.EXAMPLE
    pwsh installer/build.ps1 -Sidecar
#>
[CmdletBinding()]
param(
    # Write MokuSetup-<version>.exe plus Moku.payload instead of a single exe.
    [switch]$Sidecar,
    # Reuse dist/installer/.work/app from an earlier run instead of publishing the app again.
    [switch]$SkipAppPublish
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 3

$repo = Split-Path -Parent $PSScriptRoot
$dotnet = Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet\dotnet.exe'
if (-not (Test-Path $dotnet)) { $dotnet = 'dotnet' }
# App names, kept in step with installer/MokuSetup/Core/Brand.cs (the app is due to be renamed to Moku).
$AppExeName = 'Moku.exe'
$EnvPrefix = 'MOKU_'   # the app's folder overrides: <prefix>DATA_DIR, MODELS_DIR, VOICES_DIR
$appProject = Join-Path $repo 'src\Moku\Moku.csproj'
$assemblyInfoPath = Join-Path $repo 'src\Moku\Properties\AssemblyInfo.cs'
$setupProject = Join-Path $repo 'installer\MokuSetup\MokuSetup.csproj'
$dist = Join-Path $repo 'dist\installer'
$work = Join-Path $dist '.work'
$appOut = Join-Path $work 'app'
$setupOut = Join-Path $work 'setup'
$zipPath = Join-Path $work 'payload.zip'

function Invoke-Locked([scriptblock]$Body) {
    $mutex = New-Object System.Threading.Mutex($false, 'Global\MokuBuild')
    try { [void]$mutex.WaitOne() } catch [System.Threading.AbandonedMutexException] { }
    try { & $Body } finally { $mutex.ReleaseMutex(); $mutex.Dispose() }
}

function Step([string]$Text) { Write-Host "==> $Text" -ForegroundColor Cyan }

# ---- Version ----
$assemblyInfo = Get-Content $assemblyInfoPath -Raw
$version = [regex]::Match($assemblyInfo, 'AssemblyInformationalVersion\("([^"]+)"\)').Groups[1].Value
$fileVersion = [regex]::Match($assemblyInfo, 'AssemblyFileVersion\("([^"]+)"\)').Groups[1].Value
$publisher = [regex]::Match($assemblyInfo, 'AssemblyCompany\("([^"]+)"\)').Groups[1].Value
if (-not $version) {
    $version = [regex]::Match((Get-Content $appProject -Raw), '<Version>([^<]+)</Version>').Groups[1].Value
}
if (-not $version) { throw 'No version in AssemblyInfo.cs or Moku.csproj' }
$numeric = [regex]::Match($version, '^\d+(\.\d+){0,3}').Value
if (-not $fileVersion) { $fileVersion = $numeric }
if (-not $publisher) { $publisher = 'Moku' }
Step "Moku $version (file version $fileVersion)"

New-Item -ItemType Directory -Force $work | Out-Null

# ---- 1. Publish the app ----
if (-not $SkipAppPublish) {
    Step 'Publishing the app (self-contained win-x64 Release)'
    # Into a fresh folder first, so a failed build keeps the last good publish for -SkipAppPublish.
    $appNew = Join-Path $work 'app.new'
    if (Test-Path $appNew) { Remove-Item $appNew -Recurse -Force }
    Invoke-Locked {
        & $dotnet publish $appProject -c Release -r win-x64 --self-contained true -o $appNew `
            -p:PublishSingleFile=false -p:DebugType=none -p:DebugSymbols=false -nologo -v:minimal -clp:ErrorsOnly
        if ($LASTEXITCODE -ne 0) { throw "App publish failed ($LASTEXITCODE)" }
    }
    if (Test-Path $appOut) { Remove-Item $appOut -Recurse -Force }
    Move-Item $appNew $appOut
}
if (-not (Test-Path (Join-Path $appOut $AppExeName))) { throw "No $AppExeName in $appOut" }

# Native debug symbols (libSkiaSharp.pdb alone is 94 MB) and API docs are not needed on a user's PC.
Get-ChildItem $appOut -Recurse -File -Include '*.pdb' | Remove-Item -Force
Get-ChildItem $appOut -File -Filter 'Microsoft.Web.WebView2.*.xml' | Remove-Item -Force

# ---- 2. What the app can download, as on a fresh PC ----
Step "Listing downloadable models and voices ($AppExeName --install-models --list)"
$fresh = Join-Path $work 'fresh'
if (Test-Path $fresh) { Remove-Item $fresh -Recurse -Force }
New-Item -ItemType Directory -Force $fresh | Out-Null
$items = Invoke-Locked {
    $psi = New-Object System.Diagnostics.ProcessStartInfo (Join-Path $appOut $AppExeName)
    $psi.Arguments = '--install-models --list'
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardInput = $true
    $psi.StandardOutputEncoding = New-Object System.Text.UTF8Encoding($false)
    $psi.EnvironmentVariables["${EnvPrefix}DATA_DIR"] = Join-Path $fresh 'data'
    $psi.EnvironmentVariables["${EnvPrefix}MODELS_DIR"] = Join-Path $fresh 'models'
    $psi.EnvironmentVariables["${EnvPrefix}VOICES_DIR"] = Join-Path $fresh 'voices'
    $p = [System.Diagnostics.Process]::Start($psi)
    $p.StandardInput.Close()
    $text = $p.StandardOutput.ReadToEnd()
    if (-not $p.WaitForExit(60000)) { $p.Kill(); throw '--install-models --list did not finish' }
    if ($p.ExitCode -ne 0) { throw "--install-models --list failed ($($p.ExitCode))" }
    $text
}
Remove-Item $fresh -Recurse -Force -ErrorAction SilentlyContinue
if ($items -notmatch '(?m)^speech:ru\t') { throw "Unexpected --install-models --list output:`n$items" }

# ---- 3. Pack the payload ----
Step 'Packing the payload'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$level = [System.IO.Compression.CompressionLevel]::Optimal
if ([enum]::GetNames([System.IO.Compression.CompressionLevel]) -contains 'SmallestSize') {
    $level = [System.IO.Compression.CompressionLevel]'SmallestSize'
}
$files = Get-ChildItem $appOut -Recurse -File
$installedBytes = ($files | Measure-Object -Property Length -Sum).Sum
$info = [ordered]@{
    version        = $version
    fileVersion    = $fileVersion
    publisher      = $publisher
    installedBytes = [long]$installedBytes
    files          = $files.Count
    built          = (Get-Date).ToString('o')
}
if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
$utf8 = New-Object System.Text.UTF8Encoding($false)
$zipStream = [System.IO.File]::Open($zipPath, [System.IO.FileMode]::CreateNew)
$zip = New-Object System.IO.Compression.ZipArchive($zipStream, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    $root = (Resolve-Path $appOut).Path.TrimEnd('\') + '\'
    foreach ($file in $files) {
        $name = 'app/' + $file.FullName.Substring($root.Length).Replace('\', '/')
        [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $file.FullName, $name, $level)
    }
    foreach ($pair in @(@('payload.json', ($info | ConvertTo-Json)), @('items.tsv', $items))) {
        $entry = $zip.CreateEntry($pair[0], $level)
        $writer = New-Object System.IO.StreamWriter($entry.Open(), $utf8)
        $writer.Write($pair[1])
        $writer.Dispose()
    }
} finally {
    $zip.Dispose()
    $zipStream.Dispose()
}
$zipLength = (Get-Item $zipPath).Length
$sha = [System.Security.Cryptography.SHA256]::Create()
$fs = [System.IO.File]::OpenRead($zipPath)
try { $hash = $sha.ComputeHash($fs) } finally { $fs.Dispose(); $sha.Dispose() }

# ---- 4. Publish the installer ----
Step 'Publishing the installer (self-contained single file)'
if (Test-Path $setupOut) { Remove-Item $setupOut -Recurse -Force }
Invoke-Locked {
    & $dotnet publish $setupProject -c Release -r win-x64 -o $setupOut -nologo -v:minimal -clp:ErrorsOnly `
        "-p:Version=$numeric" "-p:FileVersion=$fileVersion" "-p:AssemblyVersion=$fileVersion" "-p:InformationalVersion=$version"
    if ($LASTEXITCODE -ne 0) { throw "Installer publish failed ($LASTEXITCODE)" }
}
$bareExe = Join-Path $setupOut 'MokuSetup.exe'
if (-not (Test-Path $bareExe)) { throw "No MokuSetup.exe in $setupOut" }

# ---- 5. Put it together ----
Step 'Writing the installer'
$target = Join-Path $dist "MokuSetup-$version.exe"
$sidecarPath = Join-Path $dist 'Moku.payload'
foreach ($old in @($target, $sidecarPath)) { if (Test-Path $old) { Remove-Item $old -Force } }
$trailer = New-Object byte[] 48
[Array]::Copy($hash, 0, $trailer, 0, 32)
[Array]::Copy([BitConverter]::GetBytes([long]$zipLength), 0, $trailer, 32, 8)
[Array]::Copy([System.Text.Encoding]::ASCII.GetBytes('MOKUPAY1'), 0, $trailer, 40, 8)

function Write-Joined([string]$Path, [string[]]$Parts) {
    $out = [System.IO.File]::Open($Path, [System.IO.FileMode]::CreateNew)
    try {
        foreach ($part in $Parts) {
            $in = [System.IO.File]::OpenRead($part)
            try { $in.CopyTo($out, 1MB) } finally { $in.Dispose() }
        }
        $out.Write($trailer, 0, $trailer.Length)
    } finally { $out.Dispose() }
}

if ($Sidecar) {
    Copy-Item $bareExe $target
    Write-Joined $sidecarPath @($zipPath)
} else {
    Write-Joined $target @($bareExe, $zipPath)
}

$mb = { param($b) '{0:N1} MB' -f ($b / 1MB) }
Write-Host ''
Write-Host "App files:      $($files.Count) files, $(& $mb $installedBytes) unpacked"
Write-Host "Payload (zip):  $(& $mb $zipLength)"
Write-Host "Bare installer: $(& $mb (Get-Item $bareExe).Length)"
Write-Host "Output:         $target ($(& $mb (Get-Item $target).Length))"
if ($Sidecar) { Write-Host "                $sidecarPath ($(& $mb (Get-Item $sidecarPath).Length))" }
Write-Host "SHA-256:        $((Get-FileHash $target -Algorithm SHA256).Hash.ToLowerInvariant())"
