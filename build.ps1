<#
Builds build\Dinbox.exe (Dinbox for Windows): one standalone file with
  - the Windows side of the Dinbox portal (Program.cs, MainForm.cs, Bridge.cs, Vlc.cs, Relay.cs, MemoryLog.cs, DisplayRate.cs, Clearance.cs, Updater.cs, SecureStore.cs, Ipv4Proxy.cs);
  - web\shim.js: the Android box's interface (AndroidApp) that the portal page talks to;
  - hls.js and mpegts.js: the browser player for HLS and MPEG-TS streams;
  - the Microsoft Edge WebView2 SDK (the WebView2 runtime itself comes with Windows 10 and 11);
  - VLC 3 (64-bit) for the streams the browser can't play.

Uses the C# compiler that comes with Windows (.NET Framework 4.8); nothing to install. Downloads, each checked
against a pinned SHA-512 (or VideoLAN's SHA-256): the WebView2 SDK from nuget.org, hls.js and mpegts.js from
npmjs.com, VLC from VideoLAN.

  .\build.ps1
  .\build.ps1 -Version 0.2.0-beta
  .\build.ps1 -Vlc 'C:\Program Files\VideoLAN\VLC'
  .\build.ps1 -NoVlc                  smaller exe that uses an installed VLC 3 (64-bit)
#>
param(
    [string]$Version,
    [string]$Vlc,
    [string]$VlcVersion = '3.0.24',
    [switch]$NoVlc
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'   # the progress bar makes Invoke-WebRequest very slow on PowerShell 5
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
if ($Vlc) { $Vlc = (Resolve-Path -LiteralPath $Vlc).Path }   # before changing folder, so relative paths work
Set-Location -LiteralPath $PSScriptRoot
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

# Pinned downloads: name, version, URL, SHA-512.
$WebView2Version = '1.0.4402.50'
$deps = @(
    @{ Name = 'Microsoft.Web.WebView2'; Version = $WebView2Version; File = "microsoft.web.webview2.$WebView2Version.nupkg"
       Url = "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$WebView2Version/microsoft.web.webview2.$WebView2Version.nupkg"
       Sha512 = 'E36E2B9865345BE9BBE06DC733AB3E32F3C365AF2119D22C53CEEF4605439332A0EBBAB91E9DADEEABB37445D6AA1D4A9287D41E4720C078F6759B6CD5F0D1D1' },
    @{ Name = 'hls.js'; Version = '1.7.5'; File = 'hls.js-1.7.5.tgz'
       Url = 'https://registry.npmjs.org/hls.js/-/hls.js-1.7.5.tgz'
       Sha512 = '41E13BF9E0B87D0E4BA1E51B7E0F3AB5FE8CE4DAFD2CC3CCB51091378D92B0A33B0002868CD50B1459567CA94D643B416C5066C10F1533FA4A21CC7B4EF344E6' },
    @{ Name = 'mpegts.js'; Version = '1.8.2'; File = 'mpegts.js-1.8.2.tgz'
       Url = 'https://registry.npmjs.org/mpegts.js/-/mpegts.js-1.8.2.tgz'
       Sha512 = '71960C6B99AE0121F9E70AD2E892B9206914AA7080F7A7347FE59D9D6F758C82BDB3F37A3738E64D00C935883D039BBF1B64399E3D9BDF0D59C33CDEFFD82EC4' }
)

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) { throw "C# compiler not found: $csc (needs 64-bit Windows with .NET Framework 4.8)." }
$out = Join-Path $PSScriptRoot 'build'
New-Item -ItemType Directory -Path $out -Force | Out-Null
if (-not $Version) { $Version = (Get-Content -LiteralPath (Join-Path $PSScriptRoot 'VERSION') -TotalCount 1).Trim() }
# Accepts tags too: v1.0.0, 0.2.0-beta, and short forms like 0.2b (= 0.2.0-beta) or 1.2 (= 1.2.0).
$m = [regex]::Match($Version.Trim(), '^[vV]?(\d+)(?:\.(\d+))?(?:\.(\d+))?(?:[-.]?([A-Za-z][0-9A-Za-z.]*))?$')
if (-not $m.Success) { throw "Version must look like 1.0.0, 0.2.0-beta or 0.2b (got '$Version')." }
$numericVersion = '{0}.{1}.{2}' -f $m.Groups[1].Value, $(if ($m.Groups[2].Success) { $m.Groups[2].Value } else { '0' }), $(if ($m.Groups[3].Success) { $m.Groups[3].Value } else { '0' })
$suffix = $m.Groups[4].Value
if ($suffix -eq 'b') { $suffix = 'beta' } elseif ($suffix -eq 'a') { $suffix = 'alpha' }
$Version = if ($suffix) { "$numericVersion-$suffix" } else { $numericVersion }   # Windows file versions are numbers only
$prerelease = [bool]$suffix
Set-Content -LiteralPath (Join-Path $out 'version.txt') -Value $Version -Encoding ASCII

# ---- 1. WebView2 SDK, hls.js, mpegts.js ----
$depDir = Join-Path $out 'deps'
New-Item -ItemType Directory -Path $depDir -Force | Out-Null
foreach ($d in $deps) {
    $file = Join-Path $depDir $d.File
    if (-not ((Test-Path -LiteralPath $file) -and (Get-FileHash -Algorithm SHA512 -LiteralPath $file).Hash -eq $d.Sha512)) {
        Write-Host "Downloading $($d.Name) $($d.Version) ..." -ForegroundColor Cyan
        Invoke-WebRequest -UseBasicParsing -Uri $d.Url -OutFile $file
        if ((Get-FileHash -Algorithm SHA512 -LiteralPath $file).Hash -ne $d.Sha512) {
            Remove-Item -LiteralPath $file
            throw "$($d.File) doesn't match its pinned SHA-512."
        }
    }
    $dir = Join-Path $depDir ($d.Name + '-' + $d.Version)
    if (-not (Test-Path -LiteralPath $dir)) {
        New-Item -ItemType Directory -Path $dir | Out-Null
        if ($d.File.EndsWith('.nupkg')) { [IO.Compression.ZipFile]::ExtractToDirectory($file, $dir) }
        else { & tar.exe -xzf $file -C $dir; if ($LASTEXITCODE) { throw "Couldn't unpack $($d.File)." } }
    }
    $d.Dir = $dir
}
$wv2 = $deps[0].Dir
$wv2Core = Join-Path $wv2 'lib\net462\Microsoft.Web.WebView2.Core.dll'
$wv2WinForms = Join-Path $wv2 'lib\net462\Microsoft.Web.WebView2.WinForms.dll'
$wv2Loader = Join-Path $wv2 'runtimes\win-x64\native\WebView2Loader.dll'
$hlsJs = Join-Path $deps[1].Dir 'package\dist\hls.min.js'
$mpegtsJs = Join-Path $deps[2].Dir 'package\dist\mpegts.js'
foreach ($f in $wv2Core, $wv2WinForms, $wv2Loader, $hlsJs, $mpegtsJs) { if (-not (Test-Path -LiteralPath $f)) { throw "Missing $f" } }
Write-Host "WebView2 SDK $WebView2Version, hls.js $($deps[1].Version), mpegts.js $($deps[2].Version)" -ForegroundColor Green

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
    if (-not $VlcVersion.StartsWith('3.')) { throw "Dinbox needs VLC 3 (found $VlcVersion in $Vlc)." }
    $sig = Get-AuthenticodeSignature -LiteralPath $libvlc
    if ($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notmatch 'VideoLAN') {
        Write-Warning "libvlc.dll in $Vlc is not validly signed by VideoLAN (status: $($sig.Status))."
    }
    Write-Host "VLC $VlcVersion from $Vlc" -ForegroundColor Green

    # Only what libVLC needs: the two DLLs, the plugins (without the Qt interface and the stale plugin cache) and
    # vlc-cache-gen.exe, which rebuilds the cache once VLC is unpacked. VLC's licence and source pointer travel with it.
    $stage = Join-Path $out 'vlc-stage'
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
    New-Item -ItemType Directory -Path $stage | Out-Null
    Copy-Item -LiteralPath $libvlc, (Join-Path $Vlc 'libvlccore.dll') -Destination $stage
    $cacheGen = Join-Path $Vlc 'vlc-cache-gen.exe'
    if (Test-Path -LiteralPath $cacheGen) { Copy-Item -LiteralPath $cacheGen -Destination $stage }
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

# ---- 3. Build info and compile ----
$info = @"
// Generated by build.ps1. Do not edit.
using System.Reflection;
[assembly: AssemblyTitle("Dinbox for Windows")]
[assembly: AssemblyProduct("Dinbox for Windows")]
[assembly: AssemblyDescription("The Dinbox portal in a Windows window, with VLC for the streams the browser can't play")]
[assembly: AssemblyVersion("$numericVersion.0")]
[assembly: AssemblyFileVersion("$numericVersion.0")]
[assembly: AssemblyInformationalVersion("$Version (WebView2 SDK $WebView2Version, VLC $VlcVersion)")]
static class BuildInfo {
 internal const string AppVersion="$Version";
 internal const string WebView2Version="$WebView2Version";
 internal const string VlcVersion="$VlcVersion";
 internal const string VlcSha256="$vlcHash";
}
"@
Set-Content -LiteralPath (Join-Path $out 'BuildInfo.cs') -Value $info -Encoding UTF8

$exe = Join-Path $out 'Dinbox.exe'
$cscArgs = @('/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/win32icon:Dinbox.ico',
    '/r:System.Web.Extensions.dll', '/r:System.Web.dll', '/r:System.Management.dll', '/r:System.Security.dll', '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll',
    "/r:$wv2Core", "/r:$wv2WinForms",
    "/resource:$wv2Core,wv2core", "/resource:$wv2WinForms,wv2winforms", "/resource:$wv2Loader,wv2loader",
    '/resource:web\shim.js,shim', "/resource:$hlsJs,hls", "/resource:$mpegtsJs,mpegts", '/resource:THIRD-PARTY-NOTICES.md,notices')
if (-not $NoVlc) { $cscArgs += "/resource:$vlcZip,vlc" }
$cscArgs += @("/out:$exe", 'Program.cs', 'MainForm.cs', 'Bridge.cs', 'Vlc.cs', 'Relay.cs', 'MemoryLog.cs', 'DisplayRate.cs', 'Clearance.cs', 'Updater.cs', 'SecureStore.cs', 'Ipv4Proxy.cs', (Join-Path $out 'BuildInfo.cs'))
Write-Host 'Compiling ...' -ForegroundColor Cyan
& $csc @cscArgs
if ($LASTEXITCODE) { throw 'Compilation failed.' }

$size = [math]::Round((Get-Item -LiteralPath $exe).Length / 1MB)
$hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $exe).Hash
# What Dinbox's updater reads from a release (Updater.cs): the version, the file and how to check it.
$updateInfo = [ordered]@{ version = $Version; file = 'Dinbox.exe'; sha256 = $hash.ToLowerInvariant(); size = (Get-Item -LiteralPath $exe).Length }
Set-Content -LiteralPath (Join-Path $out 'dinbox-update.json') -Value ($updateInfo | ConvertTo-Json) -Encoding ASCII
$repoUrl = if ($env:GITHUB_REPOSITORY) { "https://github.com/$env:GITHUB_REPOSITORY" } else { 'https://github.com/tassadaru/Dinbox-Windows' }
# This version's section of CHANGELOG.md ("## <version>" up to the next "## ") goes into the notes.
$changes = @()
$changelog = Join-Path $PSScriptRoot 'CHANGELOG.md'
if (Test-Path -LiteralPath $changelog) {
    $inside = $false
    foreach ($line in [IO.File]::ReadAllLines($changelog, [Text.Encoding]::UTF8)) {
        if ($line -match '^## ') {
            if ($inside) { break }
            $inside = ($line.Trim() -match ('^## ' + [regex]::Escape($Version) + '( |$)'))   # "## 0.3.8-beta" or "## 0.3.8-beta (`v0.3.8b`)"
            continue
        }
        if ($inside) { $changes += $line }
    }
}
$changesText = ($changes -join "`r`n").Trim()
if (-not $changesText) { Write-Warning "CHANGELOG.md has no '## $Version' section." }
$vlcLine = if ($NoVlc) { 'VLC: uses the installed VLC 3 (64-bit)' } else { "VLC $VlcVersion (built in)" }
# The release's own Dinbox.exe, one click away (the tag is known when the workflow builds a release)
$releaseTag = if ($env:RELEASE_TAG) { $env:RELEASE_TAG } elseif ($env:GITHUB_REF_TYPE -eq 'tag') { $env:GITHUB_REF_NAME } else { '' }
$notes = @(
    "**Dinbox for Windows $Version**",
    '',
    $(if ($releaseTag) { "### ⬇️ [Descarcă / Download Dinbox.exe]($repoUrl/releases/download/$releaseTag/Dinbox.exe)`r`n`r`nUn clic și descărcarea pornește; nimic de instalat. / One click and the download starts; nothing to install.`r`n" } else { '' }),
    "### Cum îl folosești",
    '',
    "1. Descarcă **Dinbox.exe** (butonul de mai sus) și pune-l unde vrei, de exemplu pe Desktop. Nu se instalează nimic.",
    "2. Dă dublu clic pe el. Dacă Windows arată **`„Windows protected your PC`”**, apasă **More info** (*Mai multe informații*) → **Run anyway** (*Rulează oricum*). Programul nu e semnat cu un certificat plătit; se întâmplă o singură dată.",
    "3. Se deschide portalul Dinbox într-o fereastră. **Intră cu contul tău Dinbox**, ca pe TV box. Datele de autentificare se păstrează criptate, doar pentru utilizatorul tău de Windows.",
    "4. Alege un canal. **F11** = tot ecranul / fereastră, **F12** = meniul Dinbox (calitate, statistici pe ecran, actualizări), **Esc** sau **Backspace** = înapoi.",
    "5. **Actualizările vin singure:** la pornire și apoi la 6 ore, Dinbox caută o versiune nouă, o descarcă în fundal și te întreabă dacă o instalezi acum; dacă spui **Nu**, se instalează când închizi Dinbox.",
    '',
    "**Ai deja o versiune mai veche?** Acceptă actualizarea din aplicație sau pornește noul Dinbox.exe în locul celui vechi. Contul și setările rămân.",
    '',
    "### How to use it",
    '',
    "1. Download **Dinbox.exe** (the button above) and put it anywhere, for example on the Desktop. Nothing gets installed.",
    "2. Double-click it. If Windows shows **""Windows protected your PC""**, click **More info** → **Run anyway**. The program isn't signed with a paid certificate; it happens only once.",
    "3. The Dinbox portal opens in a window. **Sign in with your Dinbox account**, as on the TV box. Your login is stored encrypted, for your Windows user only.",
    "4. Pick a channel. **F11** = full screen / window, **F12** = the Dinbox menu (quality, stats on screen, updates), **Esc** or **Backspace** = back.",
    "5. **Updates come by themselves:** at startup and then every 6 hours, Dinbox looks for a new version, downloads it in the background and asks whether to install it now; if you say **No**, it installs when you close Dinbox.",
    '',
    "**Already have an older version?** Accept the update in the app, or start the new Dinbox.exe instead of the old one. Your account and settings stay.",
    '',
    "**Ghid complet și rezolvarea problemelor / Full guide and troubleshooting:** [Română]($repoUrl/blob/main/INSTALL.md) · [English]($repoUrl/blob/main/INSTALL.en.md)",
    '',
    $(if ($prerelease) { "Aceasta este o versiune de test. Dacă ceva nu merge, [deschide un issue]($repoUrl/issues) și atașează ``%LOCALAPPDATA%\DinboxWindows\dinbox.log``. / This is a test release. If something doesn't work, [open an issue]($repoUrl/issues) and attach ``%LOCALAPPDATA%\DinboxWindows\dinbox.log``.`n" } else { '' }),
    $(if ($changesText) { "### Ce e nou / What's new`r`n`r`n$changesText`r`n`r`nToate versiunile / All versions: [CHANGELOG.md]($repoUrl/blob/main/CHANGELOG.md)`r`n" } else { '' }),
    "### Ce conține / What's inside",
    '',
    "* The Dinbox portal in Microsoft Edge WebView2 (SDK $WebView2Version; the runtime comes with Windows 10 and 11)",
    "* Browser player: hls.js $($deps[1].Version), mpegts.js $($deps[2].Version)",
    "* $vlcLine, for the streams the browser can't play",
    '',
    "SHA-256 of ``Dinbox.exe``: ``$hash``")
# without a byte-order mark, which would show as a stray character at the start of the release page
[IO.File]::WriteAllText((Join-Path $out 'release-notes.md'), ($notes -join "`r`n") + "`r`n", (New-Object Text.UTF8Encoding($false)))
Write-Host ''
Write-Host "Built $exe ($size MB)" -ForegroundColor Green
Write-Host "  Dinbox for Windows ${Version}: WebView2 SDK $WebView2Version, VLC $VlcVersion"
Write-Host "  SHA-256 $hash"
