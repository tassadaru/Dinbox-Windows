<#
Dinbox.exe's self-test on Windows: makes test videos with ffmpeg, serves them on 127.0.0.1 (tests\serve.py) and runs
  Dinbox.exe --selftest "https://selftest.dinbox/selftest.html?media=http://127.0.0.1:8765/media/" <out>
The page plays the portal's part (DeviceInfo, settings, keys, HLS, MPEG-TS, MPEG-2 through VLC, VLC chosen) from
an address of its own, while the videos come from another server without cross-site headers, like the provider's.
At the end Dinbox.exe opens a page sent with HTTP 403 (like "Verify you are human"), which it must leave alone.
Screenshots, report.json and dinbox.log end up in <out> (default build\selftest). Exit code 0 = all passed.

Needs ffmpeg and Python 3 on PATH (the GitHub runner has Python; the workflow installs ffmpeg).
#>
param([string]$Exe = (Join-Path $PSScriptRoot '..\build\Dinbox.exe'), [string]$Out = (Join-Path $PSScriptRoot '..\build\selftest'))
$ErrorActionPreference = 'Stop'
$Exe = (Resolve-Path -LiteralPath $Exe).Path
New-Item -ItemType Directory -Path $Out -Force | Out-Null
$Out = (Resolve-Path -LiteralPath $Out).Path
$site = Join-Path $Out 'site'
$media = Join-Path $site 'media'
New-Item -ItemType Directory -Path (Join-Path $media 'hls') -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'selftest.html'), (Join-Path $PSScriptRoot 'challenge.html') -Destination $site -Force
Remove-Item -LiteralPath (Join-Path $site 'media-requests.txt'), (Join-Path $site 'clearance-visits.txt') -Force -ErrorAction SilentlyContinue

$src = @('-f', 'lavfi', '-i', 'testsrc2=size=1280x720:rate=25', '-f', 'lavfi', '-i', 'sine=frequency=440:sample_rate=48000', '-t', '12')
$jobs = @(
    @{ Out = (Join-Path $media 'hls\index.m3u8'); Args = @('-c:v', 'libx264', '-preset', 'veryfast', '-pix_fmt', 'yuv420p', '-g', '25', '-c:a', 'aac', '-f', 'hls', '-hls_time', '2', '-hls_playlist_type', 'vod') },
    @{ Out = (Join-Path $media 'h264.ts'); Args = @('-c:v', 'libx264', '-preset', 'veryfast', '-pix_fmt', 'yuv420p', '-g', '25', '-c:a', 'aac', '-f', 'mpegts') },
    @{ Out = (Join-Path $media 'mpeg2.ts'); Args = @('-c:v', 'mpeg2video', '-q:v', '4', '-c:a', 'mp2', '-f', 'mpegts') },
    @{ Out = (Join-Path $media 'sd169.ts'); Src = @('-f', 'lavfi', '-i', 'testsrc2=size=720x576:rate=25', '-f', 'lavfi', '-i', 'sine=frequency=330:sample_rate=48000', '-t', '12'); Args = @('-vf', 'setsar=64/45', '-c:v', 'mpeg2video', '-q:v', '4', '-aspect', '16:9', '-c:a', 'mp2', '-b:a', '192k', '-f', 'mpegts') }
)
foreach ($j in $jobs) {
    if (Test-Path -LiteralPath $j.Out) { continue }
    $in = if ($j.Src) { $j.Src } else { $src }
    & ffmpeg -v error -y @in @($j.Args) $j.Out
    if ($LASTEXITCODE) { throw "ffmpeg couldn't make $($j.Out)" }
}
# a stream with two qualities (180p and 720p), as a multi-quality channel
New-Item -ItemType Directory -Path (Join-Path $media 'abr') -Force | Out-Null
Push-Location $media
# a live channel's pieces: 60 s in 2 s pieces (tests\serve.py serves them as a sliding live playlist)
New-Item -ItemType Directory -Path (Join-Path $media 'live') -Force | Out-Null
Push-Location $media
try { & ffmpeg -v error -y @('-f', 'lavfi', '-i', 'testsrc2=size=640x360:rate=25', '-f', 'lavfi', '-i', 'sine=frequency=660:sample_rate=48000', '-t', '60', '-c:v', 'libx264', '-preset', 'veryfast', '-pix_fmt', 'yuv420p', '-g', '50', '-keyint_min', '50', '-sc_threshold', '0', '-c:a', 'aac', '-f', 'hls', '-hls_time', '2', '-hls_playlist_type', 'vod', '-hls_segment_filename', 'live/s%03d.ts', 'live/all.m3u8') } finally { Pop-Location }
if ($LASTEXITCODE) { throw "ffmpeg couldn't make the live pieces" }
try { & ffmpeg -v error -y @('-f', 'lavfi', '-i', 'testsrc2=size=1280x720:rate=25', '-f', 'lavfi', '-i', 'sine=frequency=440:sample_rate=48000', '-t', '12', '-filter_complex', '[0:v]split=2[a][b];[a]scale=320:180[lo];[b]scale=1280:720[hi]', '-map', '[lo]', '-map', '1:a', '-map', '[hi]', '-map', '1:a', '-c:v', 'libx264', '-preset', 'veryfast', '-pix_fmt', 'yuv420p', '-g', '25', '-b:v:0', '300k', '-b:v:1', '2500k', '-c:a', 'aac', '-f', 'hls', '-hls_time', '2', '-hls_playlist_type', 'vod', '-master_pl_name', 'master.m3u8', '-hls_segment_filename', 'abr/v%v_%03d.ts', '-var_stream_map', 'v:0,a:0 v:1,a:1', 'abr/v%v.m3u8') } finally { Pop-Location }
if ($LASTEXITCODE) { throw "ffmpeg couldn't make the two-quality stream" }


$server = Start-Process -FilePath python -ArgumentList @("`"$(Join-Path $PSScriptRoot 'serve.py')`"", "`"$site`"", '8765') -PassThru -WindowStyle Hidden
try {
    Start-Sleep -Seconds 2
    $log = Join-Path $env:LOCALAPPDATA 'DinboxWindows\dinbox.log'
    Remove-Item -LiteralPath (Join-Path $env:LOCALAPPDATA 'DinboxWindows\memory.csv') -Force -ErrorAction SilentlyContinue
    # A big "video piece" (5.5 MB) for the relay to fetch in parts (Relay.cs, Parallel)
    $big = New-Object byte[] 5767168
    (New-Object Random 7).NextBytes($big)
    [IO.File]::WriteAllBytes((Join-Path $site 'media\big.ts'), $big)
    # The portal settings as Dinbox up to 0.3.1 kept them, in plain text: moved into the encrypted file, then wiped.
    $dataDir = Join-Path $env:LOCALAPPDATA 'DinboxWindows'
    New-Item -ItemType Directory -Path $dataDir -Force | Out-Null
    Remove-Item -LiteralPath (Join-Path $dataDir 'portal-settings.dat') -Force -ErrorAction SilentlyContinue
    Set-Content -LiteralPath (Join-Path $dataDir 'portal-settings.json') -Encoding ASCII -Value '{"legacy.key":"selftest-legacy-secret"}'
    # A log as Dinbox 0.2.0-0.2.2 left it: the saved settings and a stream token must go, the rest stays.
    New-Item -ItemType Directory -Path (Split-Path $log) -Force | Out-Null
    Set-Content -LiteralPath $log -Encoding UTF8 -Value @(
        '2026-01-01 00:00:00.000 page: CallSub _settingsset("settings", "%7B%22password%22%3A%22selftest-secret-old%22%7D")',
        '2026-01-01 00:00:00.001 page: play hls: http://example.invalid/live/index.m3u8?token=selftest-token-old',
        '2026-01-01 00:00:00.002 an old line that stays')
    Write-Host "Running $Exe --selftest ..."
    $p = Start-Process -FilePath $Exe -ArgumentList @('--selftest', '"https://selftest.dinbox/selftest.html?media=http://127.0.0.1:8765/media/"', "`"$Out`"") -PassThru
    if (-not $p.WaitForExit(300000)) { $p.Kill(); throw 'Dinbox.exe --selftest did not finish in 5 minutes.' }
    $code = $p.ExitCode

    # The updater: a "release" on the test server with a newer version (this same Dinbox.exe) is found,
    # downloaded and checked; then the download replaces a stand-in Dinbox.exe once a stand-in old Dinbox (a
    # short sleep) has closed, the way --install-update does after you agree to update.
    $upd = Join-Path $site 'update'
    New-Item -ItemType Directory -Path $upd -Force | Out-Null
    Copy-Item -LiteralPath $Exe -Destination (Join-Path $upd 'Dinbox.exe') -Force
    $exeHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $Exe).Hash.ToLowerInvariant()
    $info = [ordered]@{ version = '99.0.0-test'; file = 'Dinbox.exe'; sha256 = $exeHash; size = (Get-Item -LiteralPath $Exe).Length }
    Set-Content -LiteralPath (Join-Path $upd 'dinbox-update.json') -Encoding ASCII -Value ($info | ConvertTo-Json)
    $base = 'http://127.0.0.1:8765/update'
    Set-Content -LiteralPath (Join-Path $upd 'releases.json') -Encoding ASCII -Value ('[{"tag_name":"v0.1b","draft":false,"assets":[{"name":"Dinbox.exe","browser_download_url":"' + $base + '/Dinbox.exe"}]},' +
        '{"tag_name":"v99","draft":false,"prerelease":true,"html_url":"https://example.invalid/v99","assets":[{"name":"Dinbox.exe","browser_download_url":"' + $base + '/Dinbox.exe"},{"name":"dinbox-update.json","browser_download_url":"' + $base + '/dinbox-update.json"}]}]')
    $downloaded = Join-Path $env:LOCALAPPDATA 'DinboxWindows\update\Dinbox-99.0.0-test.exe'
    Remove-Item -LiteralPath $downloaded -Force -ErrorAction SilentlyContinue
    # half a download left by a Dinbox closed while it downloaded: it carries on from there
    New-Item -ItemType Directory -Path (Split-Path $downloaded) -Force | Out-Null
    $bytes = [IO.File]::ReadAllBytes($Exe)
    $half = New-Object byte[] ([int]($bytes.Length / 2))
    [Array]::Copy($bytes, $half, $half.Length)
    [IO.File]::WriteAllBytes("$downloaded.part", $half)
    $u = Start-Process -FilePath $Exe -ArgumentList @('--update-check', "$base/releases.json") -PassThru -Wait
    $updateFound = ($u.ExitCode -eq 0) -and (Test-Path -LiteralPath $downloaded) -and ((Get-FileHash -Algorithm SHA256 -LiteralPath $downloaded).Hash.ToLowerInvariant() -eq $exeHash)
    $updateDetail = "exit code $($u.ExitCode)"
    $installed = $false
    if ($updateFound) {
        $target = Join-Path $Out 'install-test\Dinbox.exe'
        New-Item -ItemType Directory -Path (Split-Path $target) -Force | Out-Null
        Set-Content -LiteralPath $target -Value 'the old Dinbox.exe' -Encoding ASCII
        $old = Start-Process -FilePath powershell -ArgumentList @('-NoProfile', '-Command', 'Start-Sleep -Seconds 3') -PassThru -WindowStyle Hidden
        $started = Get-Date
        $i = Start-Process -FilePath $downloaded -ArgumentList @('--install-update', "`"$target`"", "$($old.Id)") -PassThru -Wait
        $waited = [int]((Get-Date) - $started).TotalSeconds
        $installed = ($i.ExitCode -eq 0) -and $old.HasExited -and ((Get-FileHash -Algorithm SHA256 -LiteralPath $target).Hash.ToLowerInvariant() -eq $exeHash)
        $installDetail = "exit code $($i.ExitCode), waited $waited s for the old Dinbox to close"
    }
} finally {
    Stop-Process -Id $server.Id -Force -ErrorAction SilentlyContinue
    if (Test-Path -LiteralPath $log) { Copy-Item -LiteralPath $log -Destination $Out -Force }
    $mem = Join-Path $env:LOCALAPPDATA 'DinboxWindows\memory.csv'
    if (Test-Path -LiteralPath $mem) { Copy-Item -LiteralPath $mem -Destination $Out -Force }
}

# The log must not hold the portal's saved settings (account, password) or stream tokens.
$logCopy = Join-Path $Out 'dinbox.log'
if ((Test-Path -LiteralPath $logCopy) -and (Select-String -LiteralPath $logCopy -Pattern 'selftest-secret|selftest-token' -Quiet)) {
    Write-Host 'FAIL The log holds a saved setting or a stream token'
    if ($code -eq 0) { $code = 1 }
} elseif ((Test-Path -LiteralPath $logCopy) -and -not (Select-String -LiteralPath $logCopy -Pattern 'an old line that stays' -SimpleMatch -Quiet)) {
    Write-Host 'FAIL Cleaning the old log removed too much'
    if ($code -eq 0) { $code = 1 }
} else { Write-Host 'PASS The log holds no saved settings or stream tokens, old entries included' }

# memory.csv: a row every 15 s, with the page's JavaScript heap while the self-test page was open.
$memCopy = Join-Path $Out 'memory.csv'
$rows = @(if (Test-Path -LiteralPath $memCopy) { Import-Csv -LiteralPath $memCopy })
$withPage = @($rows | Where-Object { $_.page_js_mb -and $_.page_dom_nodes })
if ($rows.Count -ge 2 -and $withPage.Count -ge 1) { Write-Host "PASS Memory is recorded: $($rows.Count) rows, last: Dinbox $($rows[-1].dinbox_private_mb) MB, WebView2 $($rows[-1].webview2_total_mb) MB, page JS $($withPage[-1].page_js_mb) MB" }
else { Write-Host "FAIL Memory is recorded: $($rows.Count) rows, $($withPage.Count) with page values"; if ($code -eq 0) { $code = 1 } }

# Dinbox.exe's background view met the check page (403), passed it and got the answer (200).
$visits = Join-Path $site 'clearance-visits.txt'
$seen = @(if (Test-Path -LiteralPath $visits) { Get-Content -LiteralPath $visits })
if (($seen -join ' ') -match '403.*200') { Write-Host "PASS Cloudflare's check page passed in the background view: $($seen -join ' then ')" }
else { Write-Host "FAIL Cloudflare's check page passed in the background view: $($seen -join ' then ')"; if ($code -eq 0) { $code = 1 } }

# Every video request (browser, relay, VLC) went out with the browser's identity, never an Android one.
$requests = Join-Path $site 'media-requests.txt'
$agents = @(if (Test-Path -LiteralPath $requests) { Get-Content -LiteralPath $requests | Sort-Object -Unique })
if ($agents.Count -and -not ($agents | Where-Object { $_ -match 'Android' })) { Write-Host "PASS Video requests use the browser's identity: $($agents -join ' | ')" }
else { Write-Host "FAIL Video requests use the browser's identity: $($agents -join ' | ')"; if ($code -eq 0) { $code = 1 } }

# The portal settings: encrypted on disk, the old plain file gone, no secret readable in the file
$dat = Join-Path $env:LOCALAPPDATA 'DinboxWindows\portal-settings.dat'
$plainGone = -not (Test-Path -LiteralPath (Join-Path $env:LOCALAPPDATA 'DinboxWindows\portal-settings.json'))
$datText = if (Test-Path -LiteralPath $dat) { [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($dat)) + [Text.Encoding]::Unicode.GetString([IO.File]::ReadAllBytes($dat)) } else { '' }
$sealed = $datText.StartsWith('DINBOX-DPAPI-1') -and ($datText -notmatch 'selftest-(legacy-)?secret|legacy\.key|selftest\.key')
$moved = (Test-Path -LiteralPath $logCopy) -and (Select-String -LiteralPath $logCopy -Pattern 'moved into the encrypted portal-settings.dat' -SimpleMatch -Quiet)
if ($plainGone -and $sealed -and $moved) { Write-Host "PASS The portal settings are encrypted on disk (the old plain file moved in and wiped)" }
else { Write-Host "FAIL The portal settings are encrypted on disk: plain file gone $plainGone, encrypted without readable secrets $sealed, moved $moved"; if ($code -eq 0) { $code = 1 } }

# IPv4 only: plain HTTP (the relay's way) and HTTPS (the browser's way) through the IPv4 proxy
$httpOk = (Test-Path -LiteralPath $logCopy) -and (Select-String -LiteralPath $logCopy -Pattern 'IPv4 proxy test (plain HTTP): passed' -SimpleMatch -Quiet)
$httpsLine = if (Test-Path -LiteralPath $logCopy) { (Select-String -LiteralPath $logCopy -Pattern 'IPv4: example\.com:443 via (\d+\.\d+\.\d+\.\d+)' | Select-Object -First 1).Line } else { $null }
if ($httpOk -and $httpsLine) { Write-Host "PASS Everything goes out over IPv4: $($httpsLine -replace '^.*IPv4: ', '')" }
else { Write-Host "FAIL Everything goes out over IPv4: plain HTTP $httpOk, browser HTTPS '$httpsLine'; $((Select-String -LiteralPath $logCopy -Pattern 'IPv4' -SimpleMatch | Select-Object -First 4 | ForEach-Object { $_.Line }) -join ' | ')"; if ($code -eq 0) { $code = 1 } }

$relayTests = @(if (Test-Path -LiteralPath $logCopy) { Select-String -LiteralPath $logCopy -Pattern 'relay over IPv4 test' -SimpleMatch | ForEach-Object { $_.Line -replace '^.*relay over IPv4 test ', '' } })
if ($relayTests.Count -eq 2 -and -not ($relayTests -match 'failed')) { Write-Host "PASS The relay fetches over IPv4, keeping its connections: $($relayTests -join '; ')" }
else { Write-Host "FAIL The relay fetches over IPv4, keeping its connections: $($relayTests -join '; ')"; if ($code -eq 0) { $code = 1 } }

$partsLine = if (Test-Path -LiteralPath $logCopy) { (Select-String -LiteralPath $logCopy -Pattern 'relay in parts test' -SimpleMatch | Select-Object -First 1).Line } else { '' }
if ($partsLine -match 'passed') { Write-Host "PASS The relay fetches a video piece over several connections: $($partsLine -replace '^.*test: ', '')" }
else { Write-Host "FAIL The relay fetches a video piece over several connections: $partsLine"; if ($code -eq 0) { $code = 1 } }

# The relay adapts: the next pieces fetched ahead, the number of connections set from how fast pieces come,
# and the network's real speed reaches the page
$aheadOk = (Test-Path -LiteralPath $logCopy) -and (Select-String -LiteralPath $logCopy -Pattern 'the next pieces are fetched ahead' -SimpleMatch -Quiet)
$adaptLine = if (Test-Path -LiteralPath $logCopy) { (Select-String -LiteralPath $logCopy -Pattern 'connections at once (a ' -SimpleMatch | Select-Object -First 1).Line } else { '' }
$speedLine = if (Test-Path -LiteralPath $logCopy) { (Select-String -LiteralPath $logCopy -Pattern 'download speed:' -SimpleMatch | Select-Object -First 1).Line } else { '' }
if ($aheadOk -and $adaptLine -and $speedLine) { Write-Host "PASS The relay fetches ahead and adapts its connections: $($adaptLine -replace '^.*relay: ', ''); $($speedLine -replace '^.*page: ', '')" }
else { Write-Host "FAIL The relay fetches ahead and adapts its connections: ahead $aheadOk, adapt '$adaptLine', speed '$speedLine'"; if ($code -eq 0) { $code = 1 } }

# The updater (see above)
if ((Test-Path -LiteralPath $logCopy) -and (Select-String -LiteralPath $logCopy -Pattern 'version comparison test: passed' -SimpleMatch -Quiet)) { Write-Host 'PASS The updater compares versions' }
else { Write-Host "FAIL The updater compares versions: $((Select-String -LiteralPath $logCopy -Pattern 'version comparison test' -SimpleMatch | Select-Object -First 1).Line)"; if ($code -eq 0) { $code = 1 } }
$resumed = (Test-Path -LiteralPath $logCopy) -and (Select-String -LiteralPath $logCopy -Pattern 'update: carrying on from' -SimpleMatch -Quiet)
$updateDetail += $(if ($resumed) { ', carried on from a half download' } else { ', did NOT carry on from the half download' })
$updateFound = $updateFound -and $resumed
if ($updateFound) { Write-Host "PASS The updater finds, downloads and checks a newer release: $updateDetail" }
else { Write-Host "FAIL The updater finds, downloads and checks a newer release: $updateDetail; $((Select-String -LiteralPath $logCopy -Pattern 'update' -SimpleMatch | Select-Object -Last 2 | ForEach-Object { $_.Line }) -join ' | ')"; if ($code -eq 0) { $code = 1 } }
if ($installed) { Write-Host "PASS The update replaces Dinbox.exe once the old one has closed: $installDetail" }
else { Write-Host "FAIL The update replaces Dinbox.exe once the old one has closed: $installDetail"; if ($code -eq 0) { $code = 1 } }

# The choice of refresh rate for typical screens (switching itself needs a real screen).
if ((Test-Path -LiteralPath $logCopy) -and (Select-String -LiteralPath $logCopy -Pattern 'rate choice test: passed' -SimpleMatch -Quiet)) { Write-Host 'PASS The screen rate chosen for films' }
else { Write-Host "FAIL The screen rate chosen for films: $((Select-String -LiteralPath $logCopy -Pattern 'rate choice test' -SimpleMatch | Select-Object -First 1).Line)"; if ($code -eq 0) { $code = 1 } }

# For information: the decoder the browser picked and the smoothness figures.
if (Test-Path -LiteralPath $logCopy) { Select-String -LiteralPath $logCopy -Pattern ' media|gpu|screen |VLC says|film frame rate|film ' | Select-Object -First 14 | ForEach-Object { Write-Host "INFO $($_.Line)" } }
$withFrames = @($rows | Where-Object { $_.decoded_frames })
if ($withFrames.Count) { $f = $withFrames[-1]; Write-Host "INFO smoothness: film $($f.video_fps) fps, screen $($f.screen_hz) Hz, decoded $($f.decoded_frames), dropped $($f.dropped_frames), late $($f.late_frames), held for 1/2/3/4+ refreshes $($f.frame_holds), uneven $($f.uneven_frames)" }

$reportFile = Join-Path $Out 'report.json'
if (Test-Path -LiteralPath $reportFile) {
    $report = Get-Content -LiteralPath $reportFile -Raw | ConvertFrom-Json
    foreach ($r in $report.results) { Write-Host ("{0} {1}: {2}" -f $(if ($r.ok) { 'PASS' } else { 'FAIL' }), $r.name, $r.detail) }
}
Write-Host "Exit code $code. Screenshots, report.json and dinbox.log: $Out"
exit $code
