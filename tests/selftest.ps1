<#
Dinbox.exe's self-test on Windows: makes test videos with ffmpeg, serves tests\selftest.html on 127.0.0.1 and runs
  Dinbox.exe --selftest http://127.0.0.1:8765/selftest.html <out>
The page plays the portal's part (DeviceInfo, settings, keys, HLS, MPEG-TS, MPEG-2 through VLC, VLC chosen).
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
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'selftest.html') -Destination $site -Force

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

$server = Start-Process -FilePath python -ArgumentList @('-m', 'http.server', '8765', '--bind', '127.0.0.1', '--directory', "`"$site`"") -PassThru -WindowStyle Hidden
try {
    Start-Sleep -Seconds 2
    $log = Join-Path $env:LOCALAPPDATA 'DinboxWindows\dinbox.log'
    if (Test-Path -LiteralPath $log) { Remove-Item -LiteralPath $log -Force }
    Write-Host "Running $Exe --selftest ..."
    $p = Start-Process -FilePath $Exe -ArgumentList @('--selftest', 'http://127.0.0.1:8765/selftest.html', "`"$Out`"") -PassThru
    if (-not $p.WaitForExit(300000)) { $p.Kill(); throw 'Dinbox.exe --selftest did not finish in 5 minutes.' }
    $code = $p.ExitCode
} finally {
    Stop-Process -Id $server.Id -Force -ErrorAction SilentlyContinue
    if (Test-Path -LiteralPath $log) { Copy-Item -LiteralPath $log -Destination $Out -Force }
}

$reportFile = Join-Path $Out 'report.json'
if (Test-Path -LiteralPath $reportFile) {
    $report = Get-Content -LiteralPath $reportFile -Raw | ConvertFrom-Json
    foreach ($r in $report.results) { Write-Host ("{0} {1}: {2}" -f $(if ($r.ok) { 'PASS' } else { 'FAIL' }), $r.name, $r.detail) }
}
Write-Host "Exit code $code. Screenshots, report.json and dinbox.log: $Out"
exit $code
