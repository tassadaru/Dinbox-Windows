# Temporary: download a release of r0gu3ptm/Dinbox-TV and check it on a clean Windows runner.
$ErrorActionPreference = 'Continue'
$out = Join-Path $PWD 'out'; New-Item -ItemType Directory -Force $out | Out-Null
$dl = 'C:\dtv-dl'; New-Item -ItemType Directory -Force $dl | Out-Null
function Note($s) { Write-Host $s; Add-Content -LiteralPath (Join-Path $out 'report.txt') -Value $s }
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
function Shot($name) {
  try { $b = [System.Windows.Forms.SystemInformation]::VirtualScreen; $bmp = New-Object System.Drawing.Bitmap $b.Width, $b.Height
    $g = [System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($b.Left, $b.Top, 0, 0, $bmp.Size)
    $bmp.Save((Join-Path $out "$name.png")); $g.Dispose(); $bmp.Dispose(); Note "screenshot $name.png" } catch { Note "screenshot $name failed: $_" }
}
function Windows($procName) {
  Get-Process -Name $procName -ErrorAction SilentlyContinue | ForEach-Object { Note ("  process {0} pid {1}, window '{2}', {3:N0} MB" -f $_.Name, $_.Id, $_.MainWindowTitle, ($_.WorkingSet64/1MB)) }
}
Note "== Release $env:TAG of r0gu3ptm/Dinbox-TV"
$rel = gh api "repos/r0gu3ptm/Dinbox-TV/releases/tags/$env:TAG" | ConvertFrom-Json
Note ("name: {0}; published {1}; prerelease {2}; target {3}" -f $rel.name, $rel.published_at, $rel.prerelease, $rel.target_commitish)
foreach ($a in $rel.assets) { Note ("asset: {0}  {1:N0} bytes  downloads {2}" -f $a.name, $a.size, $a.download_count) }
$rel.body | Set-Content -LiteralPath (Join-Path $out 'release-notes.md')
gh release download $env:TAG -R r0gu3ptm/Dinbox-TV -D $dl --clobber
Get-ChildItem $dl | ForEach-Object { Note ("downloaded {0} {1:N0}" -f $_.Name, $_.Length) }

Note "`n== Checksums"
$sums = Get-ChildItem $dl -Filter 'SHA256SUMS*' | Select-Object -First 1
if ($sums) {
  Copy-Item $sums.FullName $out
  foreach ($line in Get-Content $sums.FullName) {
    if ($line -match '^([0-9a-fA-F]{64})\s+\*?(.+)$') { $f = Join-Path $dl $Matches[2].Trim()
      if (Test-Path -LiteralPath $f) { $h = (Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash
        Note ("{0}: {1}" -f $Matches[2].Trim(), $(if ($h -eq $Matches[1].ToUpper()) { 'OK' } else { "MISMATCH (got $h)" })) } else { Note "$($Matches[2]): listed but not in the release" } }
  }
} else { Note 'no SHA256SUMS file' }

Note "`n== Signatures and file versions"
Get-ChildItem $dl -Filter *.exe | ForEach-Object { $s = Get-AuthenticodeSignature $_.FullName; $v = $_.VersionInfo
  Note ("{0}: signature {1}; product '{2}' {3}; file {4}" -f $_.Name, $s.Status, $v.ProductName, $v.ProductVersion, $v.FileVersion) }

Note "`n== Microsoft Defender scan"
$mp = "$env:ProgramFiles\Windows Defender\MpCmdRun.exe"
if (Test-Path $mp) { $r = & $mp -Scan -ScanType 3 -File $dl -DisableRemediation 2>&1 | Out-String; Note $r.Trim() } else { Note 'Defender not present' }

Note "`n== Standalone DinboxTV.exe --check-bundle (offline self-check; first run unpacks the bundle)"
$exe = Join-Path $dl 'DinboxTV.exe'
$t = [Diagnostics.Stopwatch]::StartNew()
$p = Start-Process -FilePath $exe -ArgumentList '--check-bundle' -PassThru -RedirectStandardOutput (Join-Path $out 'check-bundle.out.txt') -RedirectStandardError (Join-Path $out 'check-bundle.err.txt')
if (-not $p.WaitForExit(900000)) { Note 'check-bundle did not finish in 15 min'; $p.Kill() } else { Note ("exit code {0} after {1:N0} s" -f $p.ExitCode, $t.Elapsed.TotalSeconds) }
Get-Content (Join-Path $out 'check-bundle.out.txt'), (Join-Path $out 'check-bundle.err.txt') -ErrorAction SilentlyContinue | Select-Object -First 40 | ForEach-Object { Note "  $_" }
$cache = Get-ChildItem "$env:TEMP\.net", "$env:LOCALAPPDATA\Temp\.net" -Directory -ErrorAction SilentlyContinue | Select-Object -First 1
if ($cache) { $sz = (Get-ChildItem $cache.FullName -Recurse -File -ErrorAction SilentlyContinue | Measure-Object Length -Sum).Sum; Note ("bundle cache {0}: {1:N0} MB" -f $cache.FullName, ($sz/1MB)) }
$t.Restart()
$p = Start-Process -FilePath $exe -ArgumentList '--check-bundle' -PassThru -Wait
Note ("second run (cache reused): exit {0} after {1:N1} s" -f $p.ExitCode, $t.Elapsed.TotalSeconds)

Note "`n== Standalone: normal start (no account; welcome screen)"
$t.Restart()
$p = Start-Process -FilePath $exe -PassThru
Start-Sleep -Seconds 25; Windows 'DinboxTV'; Shot 'standalone-25s'
Start-Sleep -Seconds 20; Windows 'DinboxTV'; Shot 'standalone-45s'
Note ("still running: {0}" -f (-not $p.HasExited))
Get-Process -Name DinboxTV, msedgewebview2 -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep 3
$prof = "$env:LOCALAPPDATA\SignalTV"
if (Test-Path $prof) {
  Get-ChildItem $prof -Recurse -File -ErrorAction SilentlyContinue | Where-Object { $_.FullName -notmatch '\\(EBWebView|WebView2|Browser)[^\\]*\\' } | Select-Object -First 30 | ForEach-Object { Note ("  profile file {0} {1:N0}" -f $_.FullName.Substring($prof.Length), $_.Length) }
  Get-ChildItem $prof -File -Filter *.log -ErrorAction SilentlyContinue | ForEach-Object { Copy-Item $_.FullName (Join-Path $out ("profile-" + $_.Name)) }
  Get-ChildItem $prof -File -Filter *.json -ErrorAction SilentlyContinue | ForEach-Object { Copy-Item $_.FullName (Join-Path $out ("profile-" + $_.Name)) }
} else { Note "no profile folder at $prof" }

Note "`n== Online installer (portable, into an empty folder)"
$setup = Join-Path $dl 'DinboxTV-OnlineSetup.exe'
$dir = 'C:\dtv-online'
$t.Restart()
$p = Start-Process -FilePath $setup -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/PORTABLE=auto',"/DIR=$dir","/LOG=$out\online-setup.log" -PassThru
if (-not $p.WaitForExit(1500000)) { Note 'setup did not finish in 25 min'; $p.Kill() } else { Note ("setup exit {0} after {1:N0} s" -f $p.ExitCode, $t.Elapsed.TotalSeconds) }
if (Test-Path "$dir\DinboxTV.exe") {
  $sz = (Get-ChildItem $dir -Recurse -File | Measure-Object Length -Sum).Sum; Note ("installed {0:N0} MB in {1}" -f ($sz/1MB), $dir)
  Get-ChildItem $dir | Select-Object -First 30 | ForEach-Object { Note "  $($_.Name)" }
  $p = Start-Process -FilePath "$dir\DinboxTV.exe" -ArgumentList '--check-bundle' -PassThru -RedirectStandardOutput (Join-Path $out 'online-check.out.txt') -RedirectStandardError (Join-Path $out 'online-check.err.txt')
  if ($p.WaitForExit(600000)) { Note "online edition --check-bundle exit $($p.ExitCode)" } else { Note 'online check timed out'; $p.Kill() }
  Get-Content (Join-Path $out 'online-check.out.txt'), (Join-Path $out 'online-check.err.txt') -ErrorAction SilentlyContinue | Select-Object -First 20 | ForEach-Object { Note "  $_" }
  $p = Start-Process -FilePath "$dir\DinboxTV.exe" -PassThru; Start-Sleep 30; Windows 'DinboxTV'; Shot 'online-30s'
  Get-Process -Name DinboxTV, msedgewebview2 -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
} else { Note 'no DinboxTV.exe after setup'; Get-Content "$out\online-setup.log" -Tail 30 -ErrorAction SilentlyContinue | ForEach-Object { Note "  $_" } }
Note "`n== done"
exit 0
