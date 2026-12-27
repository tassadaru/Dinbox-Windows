[Română](README.md) · **English**

# Dinbox for Windows

<!-- download:start -->
### ⬇️ [Download Dinbox for Windows](https://github.com/tassadaru/Dinbox-Windows/releases/download/v0.3.8b/Dinbox.exe)

One click and the download starts: `Dinbox.exe`, version 0.3.8-beta, about 57 MB, nothing to install. Then
follow the [step-by-step guide](INSTALL.en.md). Dinbox updates itself from then on.
<!-- download:end -->

**Install and troubleshooting:** [English](INSTALL.en.md) · [Română](INSTALL.md)  
**What's new:** [version history](#version-history)

One file, `Dinbox.exe`, for watching Dinbox on a Windows PC: the **same Dinbox portal and account as on
the TV box**, in a window or full screen on the PC (**F11**). Nothing else to install: no Android emulator, no VLC.

## How it works

* `Dinbox.exe` opens the Dinbox portal in **Microsoft Edge WebView2**, the browser engine that comes with
  Windows 10 and 11, as an ordinary browser would (see [Security](#security-and-the-portals-site-protection)).
* Towards the portal, `Dinbox.exe` plays the part of the Android box: it gives the page the same
  `AndroidApp` interface the Android app has (device info, settings, video, picture shape, audio and
  subtitle tracks, remote-control keys), so the portal behaves as it does on the box.
* The video plays **under the portal's menus**, as on the box:
  * the **browser player** for most channels: hls.js for HLS, mpegts.js for MPEG-TS, the browser itself for
    the rest;
  * the **built-in VLC 3** for what the browser can't play (MPEG-2, AC-3, UDP...). Dinbox switches by
    itself, and remembers it for that channel until Dinbox closes. VLC's pictures are drawn into the page
    through shared memory, so the portal's menus still show on top.
  * **F12 → Player** chooses: *Automatic* (default), *Browser player only* or *VLC only*. The portal's
    own player setting (ExoPlayer / VLC) does the same.
* The portal is a fixed 1280×720 page, which the TV box enlarges to the screen. Dinbox does the same: it
  **enlarges the portal to fill the window** (normal, maximised or full screen), with black bars if the
  window isn't 16:9. `scale=0` in `settings.txt` turns this off.
* **Smooth films, as on a TV box:** while something plays full screen or maximised, Dinbox switches the screen
  to the film's rate when the screen offers it (23.976 Hz for most films, 50 Hz for 25 fps channels), so every
  frame stays up for the same number of refreshes, and puts it back afterwards. On a screen that can't (a
  60 Hz-only monitor), **smooth motion** draws the film itself and mixes two frames where they change, so
  motion still moves at an even pace; it steps aside for a channel the player can't keep up with (some 4K).
  Both can be turned off in F12.
* **The portal's site protection:** the portal sits behind Cloudflare, which lets a browser through for
  30 minutes after its "Verify you are human" check. When that runs out, Dinbox passes the check again in the
  background and resends the portal's turned-away calls, so the portal doesn't stop with "The authorization
  key has expired".
* **Updates itself** from this project's releases (see [Updates](#updates)).
* The **keyboard is the remote control** (see the table below). With the mouse, a click selects, the wheel scrolls the part under the pointer and a right click is Back (hovering
  doesn't move the selection; `mousehover=1` in `settings.txt` brings hovering back), and while a film fills
  the screen, moving the mouse shows a ✕ that works as Back.

## Download

<!-- download:start -->
**[⬇️ Download Dinbox.exe](https://github.com/tassadaru/Dinbox-Windows/releases/download/v0.3.8b/Dinbox.exe)** (version 0.3.8-beta, about 57 MB) or pick a version on the
**[Releases](https://github.com/tassadaru/Dinbox-Windows/releases)** page.
<!-- download:end -->
The step-by-step guide is in [Romanian](INSTALL.md) and [English](INSTALL.en.md).
Releases marked **Pre-release** are for testing. If something doesn't work, open an
[issue](https://github.com/tassadaru/Dinbox-Windows/issues) and attach
`%LOCALAPPDATA%\DinboxWindows\dinbox.log`.
The file is unsigned, so Windows may say *"Windows protected your PC"*: press **More info**, then
**Run anyway**.

### Updates

Dinbox updates itself from these releases (0.2.13-beta and newer). It looks 20 seconds after it starts and
then every 6 hours. A newer version downloads in the background and is checked (size, SHA-256, product name).
If nothing is playing, Dinbox asks whether to restart into it now; otherwise, or if you say no, it installs
when you close Dinbox. **F12 → Check for updates** looks right away; **F12 → Update automatically** turns the
automatic checks off. If `Dinbox.exe` sits in a folder that needs administrator rights, Windows asks for
permission once.

## Version history

Newest first; each version says only what it adds to the one below it, and holds everything before it. Versions
without a tag were internal tests, included in the next published one. All the details:
[CHANGELOG.md](CHANGELOG.md). Only `v0.3.8b` is still on the Releases page; older versions are described here
but no longer published.

<a name="v0.3.7"></a>
### 0.3.8-beta (`v0.3.8b`, latest published): the provider's cuts hidden, connections that climb faster

* **A reserve for the provider's cuts** (every 2 hours, 25–55 s): live channels slowly gather up to about 65 s
  of video (playing 1% slower while it grows) and play from it until the broadcast returns.
* The sound language stays after a reconnect; a picture stuck for 5 s restarts the channel; changing channel
  keeps the last picture instead of black.
* Connections start at 8, climb by 4–8 on a slow patch and drop slowly, never under 4.
* Starts in a window (at most 90% of the screen), not full screen; **F11** or `--fullscreen` for full screen.

### 0.3.7-beta (`v0.3.7b`): messages and reconnecting when the broadcast stops, the best quality, adaptive downloading

* As in Dinbox Reborn fix12: the last picture stays on screen, a message in the middle says what happened and
  counts the tries, and Dinbox asks for a fresh link by itself, for at most a minute. *The broadcast is back*
  when it works.
* **A speed test on the go:** channels with several qualities start straight at the best one the connection
  carries; **F12 → Always the highest video quality** always picks the highest.
* **Adaptive downloading:** the connections set themselves (2–32, from how fast pieces arrive, in smaller 128 KB parts), and the next 2
  pieces download ahead while the current one plays.
* **F12 → Stats on screen:** the quality, bitrate, speed, connections and cushion, on screen.

<a name="v0.3.6"></a>
### 0.3.6-beta (`v0.3.6b`): a bigger video cushion, more connections

* **A bigger cushion:** live channels play as far behind the broadcast as the provider's list allows (up to
  30 s, not 18; about 24 s on the channels tested), and the player keeps up to 60 s of video ready, so a slow
  route (a VPN) empties the cushion, not the screen.
* 256 KB parts over up to 12 connections, so a 2 MB HD piece splits too (before: 2–3 parts).

<a name="v0.3.5"></a>
### 0.3.5-beta (`v0.3.5b`): smooth 4K, even through a VPN

* **Video comes over up to 6 connections at once**, in 1 MB parts, like a speed test. Through a VPN, one
  connection carried only a few Mbit/s, too little for 4K, and the picture stopped for a few seconds.

<a name="v0.3.4"></a>
### 0.3.4-beta (internal test): 4K stops less often and starts without dropped frames

* The relay connects to the video server directly, over IPv4, and keeps its connections (since 0.3.2 it went
  through the proxy, on a new connection for every piece, and the 4K buffer ran dry).
* Smooth motion no longer starts for 4K pictures (it started and dropped frames for a few seconds).
* `dinbox.log` notes pieces of video that arrive slowly.

<a name="v0.3.3"></a>
### 0.3.3-beta (`v0.3.3b`): the mouse wheel scrolls the titles

* **The wheel scrolls the part under the pointer.** In films (VOD) it only changed the selection in the menu on
  the left, even with the mouse over the titles.

<a name="v0.3.2"></a>
### 0.3.2-beta (`v0.3.2b`): encrypted data, IPv4 only, the update shows

* **Saved data is encrypted** (DPAPI, for your Windows user): the account and password the portal saves can't be
  read from a copy of the folder, on another PC or by another user.
* **IPv4 only** for everything that goes out (portal, Cloudflare, video, updates, VLC).
* **The update shows from the start** (a note as soon as it's found), and a cut-short download carries on.

<a name="v0.3.1"></a>
### 0.3.1-beta (`v0.3.1b`): name and version under the ID

* **"Dinbox for Windows" and its version** show on the start screen, under the account number.
* **The update shows even when a channel starts right away:** a note over the picture, and the question once you
  stop watching.

<a name="v0.3.0"></a>
### 0.3.0-beta (`v0.3b`): the first public release of the new Dinbox for Windows

* Publishes everything 0.2.0–0.2.13 tested (below): the portal in a Windows window, no emulator.
* Replaces 0.1.0-beta; from here on Dinbox updates itself.

### 0.2.13-beta (internal test): updates itself

* Looks for new versions at start and every 6 hours, downloads and checks them, then installs when you agree or
  when you close Dinbox. **F12 → Check for updates** / **Update automatically**.
* The README is in Romanian (with the English one alongside).

### 0.2.12-beta (internal test): 4K without frames dropped by smooth motion

* Smooth motion turns itself off on channels the player can't keep up with; dropped frames go in the log.

### 0.2.11-beta (internal test): no more "The authorization key has expired"

* The portal's Cloudflare check (good for 30 minutes) renews itself in the background, without stopping the film.

### 0.2.10-beta (internal test): the film's clock runs to the end, smooth motion on 60 Hz

* The film's length reaches the portal in milliseconds (a 4-hour film showed as 15 seconds and the clock stopped).
* **Smooth motion** on screens without the film's rate: Dinbox mixes two frames where they change.

### 0.2.9-beta (internal test): films resume where you left off, right click = Back

* The position in a film is kept after it stops and when Dinbox closes, so the portal saves it.
* Streams go out with the same identity as the browser; **right click = Back**.

### 0.2.8-beta (internal test): the mouse selects only on a click, ✕ over the film

* Moving the mouse no longer moves the selection; a click selects. A **✕** over the film is Back.

### 0.2.7-beta (internal test): the screen switches to the film's rate

* Full screen or maximised, the screen switches to 23.976 / 24 / 50 Hz to suit the film, as a TV box does.

### 0.2.6-beta (internal test): VLC decodes on the graphics card

* VLC uses the graphics card when it can; the log notes the graphics card and the screen's refresh rates.

### 0.2.5-beta (internal test): less stutter

* Mouse moves and the portal's repeated commands no longer redraw the page for nothing; `memory.csv` also records
  how smoothly the film plays.

### 0.2.4-beta (internal test): the memory log

* `memory.csv` records memory use every 15 seconds, to spot leaks.

### 0.2.3-beta (internal test): Fit shape from the start, no password in the log

* Channels and films start with the Fit shape, not stretched.
* The log no longer holds the account, password or stream codes (and they're removed from old logs).

### 0.2.2-beta (internal test): the portal fills the window

* The portal (a fixed 1280×720 page) is enlarged to the window, as on the TV.

### 0.2.1-beta (internal test): the "Verify you are human" check no longer reloads

* Dinbox shows the site the Windows browser it really is, so the portal's check passes.

### 0.2.0-beta (internal test): the new Dinbox for Windows, no emulator

* The Dinbox portal right in a Windows window (Microsoft Edge WebView2), with the same account as on the TV box.
* Channels play under the portal's menus: the browser player for most, built-in VLC for the rest.
* The keyboard is the remote; **F11** full screen, **F12** the Dinbox menu. No Android emulator, no Dinbox Live.

### 0.1.7-beta: the emulator starts even after a failed attempt

* A process left over from the emulator no longer blocks the next start.

### 0.1.6-beta (internal test): a separately installed `adb` no longer takes over

* Dinbox uses only its own Android tools; a dropped connection no longer switches to Dinbox Live for good.

### 0.1.5-beta (internal test): other Android programs no longer interfere

* Dinbox reconnects to the emulator before every install and logs which program interferes.

### 0.1.4-beta (internal test): the emulator is found even when Windows blocks its ports

* Dinbox picks ports Windows doesn't reserve.

### 0.1.3-beta (internal test): Android opens Dinbox by itself

* *Dinbox Home* becomes the home screen of the Android in the emulator and opens Dinbox at start.

### 0.1.2-beta (internal test): the running emulator is found straight away

* Dinbox no longer waits 8 minutes for an emulator that was already running.

### 0.1.1-beta (internal test): installing on the first start

* Android no longer refuses the install on the first start; new install guides, in Romanian and English.

### 0.1.0-beta (`v0.1b`): the first version

* One `Dinbox.exe` with two modes: the Android app in an emulator on the PC, and a Windows player (Dinbox Live).

## Requirements

* Windows 10 or 11, 64-bit, with .NET Framework 4.8 (built in).
* Microsoft Edge WebView2 Runtime (built into Windows 10 and 11; if it's missing, Dinbox says so and
  opens Microsoft's download page).
* Your Dinbox account and an internet connection.

## Keys

| Key | On the remote |
| --- | --- |
| Arrows, **Enter** | Move, OK (hold Enter for a long press) |
| **Esc** or **Backspace** | Back |
| **0–9** | Channel number |
| **Page Up / Page Down** | Channel + / − |
| **Space**, media Play/Pause | Play / pause |
| **Ctrl+←** / **Ctrl+→**, media Rewind / Fast forward | Rewind / fast forward |
| Media Stop, Next, Previous | Stop, next, previous |
| **F1 F2 F3 F4** | Red, green, yellow, blue |
| **F6** / **F7** / **F8** (or the Menu key) | Guide / Info / Menu |
| **Ctrl+F** | Search |
| **F11** or **Alt+Enter** | Full screen on/off |
| **F12** | Dinbox menu: full screen, player, screen matching, smooth motion, reload, updates, log folder, about, exit |
| **Ctrl+R** or **F5** | Reload the portal |

## Command line

| Command | What it does |
| --- | --- |
| `Dinbox.exe` | Open Dinbox (full screen, unless it was in a window last time) |
| `Dinbox.exe` | Open in a window (the default) |
| `Dinbox.exe --fullscreen` | Open full screen |
| `Dinbox.exe --player auto` / `web` / `vlc` | Choose the player (remembered) |
| `Dinbox.exe --debug` | Developer tools (Ctrl+Shift+I), a copy of the portal's scripts in `portal-dump`, a longer log |
| `Dinbox.exe --portal <address>` | Open another portal address (for testing) |
| `Dinbox.exe --install-update <exe> <pid>` | Used by the updater: the new version replaces `<exe>` once process `<pid>` has closed |

## Where things are kept

All in `%LOCALAPPDATA%\DinboxWindows`:

* `WebView2\`: the portal's sign-in and data (like a browser profile).
* `settings.txt`: full screen, player, volume, matching the screen to the film (`matchrate`), smooth motion
  (`smoothmotion`), automatic updates (`autoupdate`), IPv4 only (`ipv4only`), video quality (`quality=highest`), the portal's page size (`viewport`), and this PC's device identity for the portal
  (`device.id`, `device.serial`, `device.mac`). The identity is made up at random on the first start and
  then kept, so the portal always sees the same device; the PC's real MAC address is never sent.
* `update\`: a downloaded update until it's installed.
* `portal-settings.dat`: what the portal saves on the "box" (its SettingsSet/SettingsGet: the account and
  password, when it keeps them, and its preferences), **encrypted** with Windows' data protection (DPAPI) for
  your Windows user. It can't be read from a copy of the folder, on another PC or by another Windows user. The
  old plain `portal-settings.json` (up to 0.3.1) is moved into it once, then overwritten and deleted.
* `dinbox.log` (and `dinbox.old.log`): what happened, for troubleshooting. It never holds the portal's saved
  settings (account, password) or the streams' access codes, so it's safe to attach to an issue.
* `memory.csv`: memory use every 15 seconds (Dinbox.exe with VLC, the browser's processes, the portal page's
  JavaScript heap and DOM, the player's position and buffer), to spot leaks.
* `webview2-…\`, `vlc-3.0.24-…\`: parts unpacked from `Dinbox.exe` on first use.
* `THIRD-PARTY-NOTICES.txt`: the licences of the built-in software.

Deleting the folder resets Dinbox (you sign in to the portal again).

## Security and the portal's site protection

* **IPv4 only.** Over IPv6, Dinbox sometimes runs into trouble (the portal's site protection, for one, ties
  its clearance to the address it saw). The browser, the relay and updates go through a small proxy on
  `127.0.0.1` that looks up IPv4 addresses only and connects over IPv4 only; HTTPS passes through it still
  encrypted. VLC gets `--ipv4`. If your network has IPv6 only, `ipv4only=0` in `settings.txt` turns this off.
* The browser keeps no form entries or passwords (autofill is off); anything older versions left is cleared
  once.
* The Dinbox window is a normal Edge WebView2 with its security checks on, and it keeps the browser's real
  identity. The portal learns it's on the "Android box" from Dinbox itself (its `Device.deviceKind`), not
  from a changed user agent. Pages a server sends with an error status, such as a site's "Verify you are
  human" check (HTTP 403), get nothing added by Dinbox.
* Video servers send their streams without the headers browsers need before a page may read video from
  another site (the Android app doesn't need them). The browser player reads them through a small relay
  inside `Dinbox.exe`, on `127.0.0.1` only and behind a random key, which adds those headers. VLC reads the
  streams directly.
* Only the portal's own domain opens in the Dinbox window: links to anything else open in your normal
  browser. Dinbox keeps its own browser profile, separate from Edge's.
* Cloudflare's check is passed again in a second, hidden view of the same profile, which only ever opens the
  portal's server health check (no sign-in); if Cloudflare ever wants a click, that view comes to the front.
* Updates come only from this project's GitHub releases, over HTTPS, and are checked against the size and
  SHA-256 published with the release before anything is replaced.

## Building

On Windows 10 or 11: run `build.bat` (or `.\build.ps1`). It uses the C# compiler that comes with Windows and
downloads, each checked against a pinned checksum, the WebView2 SDK (nuget.org), hls.js and mpegts.js
(npmjs.com) and VLC 3 (VideoLAN). The result is `build\Dinbox.exe`.

The GitHub workflow builds every push and runs the self-test (`tests\selftest.ps1`): the real `Dinbox.exe`
plays test streams (HLS, MPEG-TS, MPEG-2, widescreen SD) from a server without cross-site headers, through
a test page that calls it like the portal does; it also checks that a 403 check page is left alone, that
Cloudflare's check passes in the background view, smooth motion, and the updater (finding, downloading,
checking and installing a test release). The
screenshots are kept with the run. `tests/page_test.py` tests the page side
(`web/shim.js`) in Google Chrome on any system.

A tag `vX.Y.Z` (or a release published on GitHub) builds the release and attaches `Dinbox.exe` and
`dinbox-update.json` (version, SHA-256, size), which installed copies of Dinbox read to update themselves.
The release's version comes from its tag (`v0.3b` is 0.3.0-beta), and it is offered only to copies with a lower
version, so tag each release higher than the last one.

## Credits and licences

This project started from [r0gu3ptm/Dinbox-Windows](https://github.com/r0gu3ptm/Dinbox-Windows), used with
the author's permission. Since 0.2.0 it is a new design (the portal in WebView2) and no longer contains that
code; thanks to r0gu3ptm for the start.

Built in: Microsoft Edge WebView2 SDK (BSD 3-Clause), hls.js and mpegts.js (Apache 2.0), VLC 3
(LGPL/GPL). Details: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
