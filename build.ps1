<#
Builds build\Dinbox.exe (Dinbox for Windows): one standalone file with
  - Dinbox TV:   Dinbox Reborn (https://github.com/tassadaru/Dinbox-Reborn) in Google's Android
                 Emulator, which Dinbox.exe downloads from Google on first use (Google's terms don't
                 allow shipping it);
  - Dinbox Live: the native Xtream Codes player with a built-in VLC 3, used when Dinbox TV can't run.

Uses the C# compiler that comes with Windows (.NET Framework 4.8); nothing to install.

Where the Dinbox Reborn APK comes from (first match wins):
  -Apk <file> -ApkVersionCode <n> -ApkVersionName <name>   a local APK
  -Reborn <folder>, or a .\reborn folder                    a Dinbox Reborn clone or git submodule
  otherwise                                                 Dinbox Reborn's GitHub release:
                                                            the latest, or -RebornTag v2.6.1-fix12
Every APK is checked against the SHA-256 that its Dinbox Reborn release publishes.

  .\build.ps1
  .\build.ps1 -RebornTag v2.6.1-fix12 -Version 1.0.1
  .\build.ps1 -Vlc 'C:\Program Files\VideoLAN\VLC'
  .\build.ps1 -NoVlc                  smaller exe that uses an installed VLC 3 (64-bit)

Dinbox Home (home\, opens Dinbox when Android starts) is built by home/build.sh with the Android SDK;
the GitHub workflow does that on Linux. build.ps1 embeds build\home\DinboxHome.apk, or -HomeApk <file>,
when there is one; without it Dinbox TV still works, Dinbox.exe opens Dinbox itself.
#>
param(
    [string]$Version,
    [string]$RebornTag,
    [string]$Reborn,
    [string]$Apk,
    [int]$ApkVersionCode,
    [string]$ApkVersionName,
    [string]$Vlc,
    [string]$VlcVersion = '3.0.24',
    [string]$HomeApk,
    [switch]$NoVlc
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'   # the progress bar makes Invoke-WebRequest very slow on PowerShell 5
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
foreach ($p in 'Apk', 'Reborn', 'Vlc', 'HomeApk') {   # before changing folder, so relative paths work
    $v = Get-Variable -Name $p -ValueOnly
    if ($v) { Set-Variable -Name $p -Value (Resolve-Path -LiteralPath $v).Path }
}
Set-Location -LiteralPath $PSScriptRoot
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) { throw "C# compiler not found: $csc (needs 64-bit Windows with .NET Framework 4.8)." }
$out = Join-Path $PSScriptRoot 'build'
New-Item -ItemType Directory -Path $out -Force | Out-Null
if (-not $Version) { $Version = (Get-Content -LiteralPath (Join-Path $PSScriptRoot 'VERSION') -TotalCount 1).Trim() }
# Accepts tags too: v1.0.0, 0.1.0-beta, and short forms like 0.1b (= 0.1.0-beta) or 1.2 (= 1.2.0).
$m = [regex]::Match($Version.Trim(), '^[vV]?(\d+)(?:\.(\d+))?(?:\.(\d+))?(?:[-.]?([A-Za-z][0-9A-Za-z.]*))?$')
if (-not $m.Success) { throw "Version must look like 1.0.0, 0.1.0-beta or 0.1b (got '$Version')." }
$numericVersion = '{0}.{1}.{2}' -f $m.Groups[1].Value, $(if ($m.Groups[2].Success) { $m.Groups[2].Value } else { '0' }), $(if ($m.Groups[3].Success) { $m.Groups[3].Value } else { '0' })
$suffix = $m.Groups[4].Value
if ($suffix -eq 'b') { $suffix = 'beta' } elseif ($suffix -eq 'a') { $suffix = 'alpha' }
$Version = if ($suffix) { "$numericVersion-$suffix" } else { $numericVersion }   # Windows file versions are numbers only
$prerelease = [bool]$suffix
Set-Content -LiteralPath (Join-Path $out 'version.txt') -Value $Version -Encoding ASCII

# ---- 1. Dinbox Reborn APK ----
$RebornRepo = 'tassadaru/Dinbox-Reborn'
# Each Dinbox Reborn release text carries "dinbox-reborn-update versionCode=N sha256=H" (its own updater reads it).
$marker = 'dinbox-reborn-update\s+versionCode=(\d+)(?:\s+sha256=([0-9a-fA-F]{64}))?'

function Get-RebornRelease([string]$tag) {
    $api = "https://api.github.com/repos/$RebornRepo/releases/" + $(if ($tag) { "tags/$tag" } else { 'latest' })
    $headers = @{}
    if ($env:GITHUB_TOKEN) { $headers['Authorization'] = "Bearer $env:GITHUB_TOKEN" }
    $release = Invoke-RestMethod -Uri $api -Headers $headers -UserAgent 'Dinbox-Windows-build'
    $asset = @($release.assets | Where-Object { $_.name -like 'Dinbox-*.apk' }) | Select-Object -First 1
    if (-not $asset) { throw "Dinbox Reborn $($release.tag_name) has no Dinbox-*.apk." }
    $m = [regex]::Match([string]$release.body, $marker)
    if (-not $m.Success) { throw "Dinbox Reborn $($release.tag_name) doesn't publish its versionCode." }
    $sha = $m.Groups[2].Value
    if ($asset.digest -like 'sha256:*') {
        $digest = $asset.digest.Substring(7)
        if ($sha -and $sha -ne $digest) { throw "Dinbox Reborn $($release.tag_name): the release text and GitHub disagree on the APK's SHA-256." }
        $sha = $digest
    }
    if (-not $sha) { throw "Dinbox Reborn $($release.tag_name) doesn't publish the APK's SHA-256." }
    [pscustomobject]@{ Tag = [string]$release.tag_name; Name = [string]$asset.name; Url = [string]$asset.browser_download_url
                       Code = [int]$m.Groups[1].Value; Sha256 = $sha.ToUpperInvariant() }
}

function Get-RebornLocal([string]$root) {
    $sums = Join-Path $root 'releases\SHA256SUMS'
    if (-not (Test-Path -LiteralPath $sums)) { throw "$root isn't a Dinbox Reborn checkout (no releases\SHA256SUMS)." }
    $files = @{}
    foreach ($line in Get-Content -LiteralPath $sums) {
        if ($line -match '^([0-9a-fA-F]{64})\s+\*?(\S+)\s*$') { $files[$Matches[1].ToUpperInvariant()] = Split-Path $Matches[2] -Leaf }
    }
    $best = $null
    foreach ($notes in Get-ChildItem -LiteralPath (Join-Path $root 'docs\release-notes') -Filter '*.md') {
        $m = [regex]::Match((Get-Content -LiteralPath $notes.FullName -Raw), $marker)
        if (-not $m.Success -or -not $m.Groups[2].Success) { continue }
        $sha = $m.Groups[2].Value.ToUpperInvariant()
        if (-not $files.ContainsKey($sha)) { continue }
        $file = Join-Path $root ('releases\' + $files[$sha])
        $code = [int]$m.Groups[1].Value
        if ((Test-Path -LiteralPath $file) -and (-not $best -or $code -gt $best.Code)) {
            $best = [pscustomobject]@{ Tag = 'v' + $files[$sha].Substring(7, $files[$sha].Length - 11); Name = $files[$sha]; File = $file; Code = $code; Sha256 = $sha }
        }
    }
    if (-not $best) { throw "No APK in $root\releases matches a release note with its versionCode and SHA-256." }
    $best
}

if (-not $Reborn -and -not $Apk -and (Test-Path -LiteralPath (Join-Path $PSScriptRoot 'reborn\releases\SHA256SUMS'))) {
    $Reborn = Join-Path $PSScriptRoot 'reborn'
}
if ($Apk) {
    if (-not ($ApkVersionCode -gt 0 -and $ApkVersionName)) { throw '-Apk needs -ApkVersionCode and -ApkVersionName (see scripts/build.sh in Dinbox Reborn).' }
    $src = [pscustomobject]@{ Tag = 'local'; Name = Split-Path $Apk -Leaf; File = $Apk; Code = $ApkVersionCode; Sha256 = $null }
    $apkName = $ApkVersionName
    Write-Warning "Using a local APK that no Dinbox Reborn release vouches for: $Apk"
} elseif ($Reborn) {
    $src = Get-RebornLocal $Reborn
    Write-Host "Dinbox Reborn from $Reborn" -ForegroundColor Cyan
} else {
    $src = Get-RebornRelease $RebornTag
    $file = Join-Path $out $src.Name
    if (-not ((Test-Path -LiteralPath $file) -and (Get-FileHash -Algorithm SHA256 -LiteralPath $file).Hash -eq $src.Sha256)) {
        Write-Host "Downloading $($src.Name) from Dinbox Reborn $($src.Tag) ..." -ForegroundColor Cyan
        Invoke-WebRequest -UseBasicParsing -Uri $src.Url -OutFile $file
    }
    $src | Add-Member -NotePropertyName File -NotePropertyValue $file
}
$Apk = $src.File
$apkHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $Apk).Hash
if ($src.Sha256 -and $apkHash -ne $src.Sha256) { throw "$Apk doesn't match the SHA-256 published by Dinbox Reborn $($src.Tag)." }
if (-not $apkName) { $apkName = $src.Name -replace '^Dinbox-', '' -replace '\.apk$', '' }
$apkCode = $src.Code
$rebornTagUsed = $src.Tag
Write-Host "Dinbox Reborn $apkName (versionCode $apkCode)" -ForegroundColor Green

# ---- 2. VLC 3 (64-bit) ----
$vlcZip = Join-Path $out 'vlc.zip'
$vlcHash = ''
if ($NoVlc) {
    $VlcVersion = 'installed'
} else {
    if (-not $Vlc) {
        try {
            $file = "vlc-$VlcVersion-win64.zip"
            $url = "https://download.videolan.org/pub/videolan/vlc/$VlcVersion/win64/$file"
            $zip = Join-Path $out $file
            if (-not (Test-Path -LiteralPath $zip)) {
                Write-Host "Downloading $file from VideoLAN ..." -ForegroundColor Cyan
                Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $zip
            }
            $sumFile = "$zip.sha256"
            try { Invoke-WebRequest -UseBasicParsing -Uri "$url.sha256" -OutFile $sumFile }
            catch { Invoke-WebRequest -UseBasicParsing -Uri "https://get.videolan.org/vlc/$VlcVersion/win64/$file.sha256" -OutFile $sumFile }
            $sum = [regex]::Match((Get-Content -LiteralPath $sumFile -Raw), '\b[0-9a-fA-F]{64}\b')
            if (-not $sum.Success) { throw "VideoLAN's checksum file for $file has no SHA-256." }
            if ((Get-FileHash -Algorithm SHA256 -LiteralPath $zip).Hash -ne $sum.Value.ToUpperInvariant()) {
                Remove-Item -LiteralPath $zip
                throw "$file doesn't match VideoLAN's SHA-256. Run the build again."
            }
            $unpacked = Join-Path $out 'vlc-download'
            if (Test-Path -LiteralPath $unpacked) { Remove-Item -LiteralPath $unpacked -Recurse -Force }
            [IO.Compression.ZipFile]::ExtractToDirectory($zip, $unpacked)
            $Vlc = (Get-ChildItem -LiteralPath $unpacked -Directory | Select-Object -First 1).FullName
        } catch {
            $installed = Join-Path $env:ProgramFiles 'VideoLAN\VLC'
            if (-not (Test-Path -LiteralPath (Join-Path $installed 'libvlc.dll'))) {
                throw "Couldn't get VLC $VlcVersion from VideoLAN ($($_.Exception.Message)). Install VLC 3 (64-bit) or pass -Vlc <folder>."
            }
            Write-Warning "Couldn't get VLC $VlcVersion from VideoLAN ($($_.Exception.Message)); using the installed VLC instead."
            $Vlc = $installed
        }
    }
    $libvlc = Join-Path $Vlc 'libvlc.dll'
    if (-not (Test-Path -LiteralPath $libvlc)) { throw "libvlc.dll not found in $Vlc" }
    $bytes = [IO.File]::ReadAllBytes($libvlc)
    $machine = [BitConverter]::ToUInt16($bytes, [BitConverter]::ToInt32($bytes, 0x3C) + 4)
    if ($machine -ne 0x8664) { throw "$Vlc is not 64-bit VLC. Use VLC 3 for Windows 64-bit." }
    $ver = [regex]::Match([string](Get-Item -LiteralPath $libvlc).VersionInfo.ProductVersion, '\d+(\.\d+)+')
    if ($ver.Success) { $VlcVersion = $ver.Value }
    if (-not $VlcVersion.StartsWith('3.')) { throw "Dinbox Live needs VLC 3 (found $VlcVersion in $Vlc)." }
    $sig = Get-AuthenticodeSignature -LiteralPath $libvlc
    if ($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notmatch 'VideoLAN') {
        Write-Warning "libvlc.dll in $Vlc is not validly signed by VideoLAN (status: $($sig.Status))."
    }
    Write-Host "VLC $VlcVersion from $Vlc" -ForegroundColor Green

    # Only what libVLC needs: the two DLLs and the plugins, without the Qt interface plugin and the
    # plugin cache (it would be stale). VLC's licence and source pointer travel with it.
    $stage = Join-Path $out 'vlc-stage'
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
    New-Item -ItemType Directory -Path $stage | Out-Null
    Copy-Item -LiteralPath $libvlc, (Join-Path $Vlc 'libvlccore.dll') -Destination $stage
    Copy-Item -LiteralPath (Join-Path $Vlc 'plugins') -Destination $stage -Recurse
    Remove-Item -LiteralPath (Join-Path $stage 'plugins\gui') -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath (Join-Path $stage 'plugins\plugins.dat') -Force -ErrorAction SilentlyContinue
    foreach ($f in 'COPYING.txt', 'AUTHORS.txt', 'THANKS.txt', 'README.txt') {
        $p = Join-Path $Vlc $f
        if (Test-Path -LiteralPath $p) { Copy-Item -LiteralPath $p -Destination $stage }
    }
    Set-Content -LiteralPath (Join-Path $stage 'SOURCE.txt') -Encoding ASCII -Value @(
        "These files are VLC media player $VlcVersion for Windows 64-bit by VideoLAN, unmodified.",
        'VLC is free software (GNU GPL v2 or later; libVLC under the GNU LGPL v2.1 or later). See COPYING.txt.',
        "Source code: https://download.videolan.org/pub/videolan/vlc/$VlcVersion/ and https://code.videolan.org/videolan/vlc")
    if (Test-Path -LiteralPath $vlcZip) { Remove-Item -LiteralPath $vlcZip }
    [IO.Compression.ZipFile]::CreateFromDirectory($stage, $vlcZip, [IO.Compression.CompressionLevel]::Optimal, $false)
    $vlcHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $vlcZip).Hash
}

# ---- 3. Dinbox Home (optional) ----
if (-not $HomeApk -and (Test-Path -LiteralPath (Join-Path $out 'home\DinboxHome.apk'))) { $HomeApk = Join-Path $out 'home\DinboxHome.apk' }
$homeCode = 0
if ($HomeApk) {
    $codeFile = [IO.Path]::ChangeExtension($HomeApk, '.txt')
    $homeCode = if (Test-Path -LiteralPath $codeFile) { [int](Get-Content -LiteralPath $codeFile -TotalCount 1).Trim() } else { 1 }
    Write-Host "Dinbox Home from $HomeApk (versionCode $homeCode)" -ForegroundColor Green
} else {
    Write-Warning 'No Dinbox Home APK (build it with home/build.sh): Android will not open Dinbox by itself after it starts.'
}

# ---- 4. Build info and compile ----
$info = @"
// Generated by build.ps1. Do not edit.
using System.Reflection;
[assembly: AssemblyTitle("Dinbox for Windows")]
[assembly: AssemblyProduct("Dinbox for Windows")]
[assembly: AssemblyDescription("Dinbox TV (Dinbox Reborn in the Android emulator), with Dinbox Live as the fallback")]
[assembly: AssemblyVersion("$numericVersion.0")]
[assembly: AssemblyFileVersion("$numericVersion.0")]
[assembly: AssemblyInformationalVersion("$Version (Dinbox Reborn $apkName, VLC $VlcVersion)")]
static class BuildInfo {
 internal const string AppVersion="$Version";
 internal const string ApkSha256="$apkHash";
 internal const int ApkCode=$apkCode;
 internal const string ApkName="$apkName";
 internal const string VlcVersion="$VlcVersion";
 internal const string VlcSha256="$vlcHash";
 internal const int HomeCode=$homeCode;
}
"@
Set-Content -LiteralPath (Join-Path $out 'BuildInfo.cs') -Value $info -Encoding UTF8

$exe = Join-Path $out 'Dinbox.exe'
$cscArgs = @('/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/win32icon:Dinbox.ico',
    '/r:System.Net.Http.dll', '/r:System.Web.Extensions.dll', '/r:System.Security.dll', '/r:System.Management.dll',
    '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll', '/r:System.Xml.Linq.dll',
    '/resource:config.ini,config', "/resource:$Apk,app")
if (-not $NoVlc) { $cscArgs += "/resource:$vlcZip,vlc" }
if ($HomeApk) { $cscArgs += "/resource:$HomeApk,home" }
$cscArgs += @("/out:$exe", 'Program.cs', 'Tv.cs', 'Sdk.cs', 'Player.cs', 'Xtream.cs', 'Live.cs', (Join-Path $out 'BuildInfo.cs'))
Write-Host 'Compiling ...' -ForegroundColor Cyan
& $csc @cscArgs
if ($LASTEXITCODE) { throw 'Compilation failed.' }

$size = [math]::Round((Get-Item -LiteralPath $exe).Length / 1MB)
$hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $exe).Hash
$rebornLink = if ($rebornTagUsed -eq 'local') { "Dinbox Reborn $apkName (local APK)" } else { "[Dinbox Reborn $apkName](https://github.com/$RebornRepo/releases/tag/$rebornTagUsed)" }
$repoUrl = if ($env:GITHUB_REPOSITORY) { "https://github.com/$env:GITHUB_REPOSITORY" } else { 'https://github.com/tassadaru/Dinbox-Windows' }
# This version's section of CHANGELOG.md ("## <version>" up to the next "## ") goes into the notes.
$changes = @()
$changelog = Join-Path $PSScriptRoot 'CHANGELOG.md'
if (Test-Path -LiteralPath $changelog) {
    $inside = $false
    foreach ($line in [IO.File]::ReadAllLines($changelog, [Text.Encoding]::UTF8)) {
        if ($line -match '^## ') {
            if ($inside) { break }
            $inside = ($line.Trim() -eq "## $Version")
            continue
        }
        if ($inside) { $changes += $line }
    }
}
$changesText = ($changes -join "`r`n").Trim()
if (-not $changesText) { Write-Warning "CHANGELOG.md has no '## $Version' section." }
$vlcLine = if ($NoVlc) { 'VLC: uses the installed VLC 3 (64-bit)' } else { "VLC $VlcVersion (built in)" }
Set-Content -LiteralPath (Join-Path $out 'release-notes.md') -Encoding UTF8 -Value @(
    "**Dinbox for Windows $Version**",
    '',
    "**How to install and fix problems / Cum instalezi și rezolvi problemele:** [Română]($repoUrl/blob/main/INSTALL.md) · [English]($repoUrl/blob/main/INSTALL.en.md)",
    '',
    $(if ($prerelease) { "This is a test release. If something doesn't work, [open an issue]($repoUrl/issues) and attach ``%LOCALAPPDATA%\DinboxWindows\startup.log``.`n" } else { '' }),
    $(if ($changesText) { "### Ce e nou / What's new`r`n`r`n$changesText`r`n`r`nAll versions / Toate versiunile: [CHANGELOG.md]($repoUrl/blob/main/CHANGELOG.md)`r`n" } else { '' }),
    "### Ce conține / What's inside",
    '',
    "* Dinbox TV: $rebornLink (versionCode $apkCode) in Google's Android Emulator, downloaded from Google on first use",
    "* Dinbox Live: the native Xtream Codes player, $vlcLine; opens by itself when Dinbox TV can't run",
    '',
    "SHA-256 of ``Dinbox.exe``: ``$hash``")
Write-Host ''
Write-Host "Built $exe ($size MB)" -ForegroundColor Green
Write-Host "  Dinbox for Windows ${Version}: Dinbox Reborn $apkName ($rebornTagUsed), VLC $VlcVersion"
Write-Host "  SHA-256 $hash"
