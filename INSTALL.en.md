[Română](INSTALL.md) · **English**

# Installing Dinbox for Windows: step-by-step guide

**Dinbox for Windows** is one file, `Dinbox.exe`. It opens on your PC **the same Dinbox portal you have
on the TV box**, with the same account, full screen. The keyboard is the remote control.

No technical knowledge needed: follow the steps in order. The guide quotes Dinbox's buttons and messages
exactly as they appear. The portal itself looks the same as on the TV box.

> **Beta version.** Dinbox for Windows 0.3 is a test version (the newest: 0.3.8-beta). If something doesn't work, see
> [Troubleshooting](#troubleshooting), and if that doesn't help, [ask for help](#asking-for-help).

---

## Before you start

| You need | How to check |
|---|---|
| **Windows 10 or 11, 64-bit** | *Settings → System → About*: "System type" says *64-bit operating system* |
| **Microsoft Edge WebView2 Runtime** (comes with Windows 10 and 11) | Nothing to do: if it's missing, Dinbox tells you when it starts and opens the download page ([see below](#starting)) |
| **Internet** | |
| **Your Dinbox account** (the same as on the TV box) | |

---

## 1. Download

<!-- download:start -->
1. Click here: **[⬇️ Download Dinbox.exe](https://github.com/tassadaru/Dinbox-Windows/releases/download/v0.3.8b/Dinbox.exe)** (version 0.3.8-beta, about 57 MB). The download starts
   right away, into your *Downloads* folder.
<!-- download:end -->
2. If the link doesn't work: open the **[Releases](https://github.com/tassadaru/Dinbox-Windows/releases)**
   page and, under the newest version (the top one), under **Assets**, click **`Dinbox.exe`**. Whichever
   version you take, Dinbox updates itself to the newest.
3. If the browser warns that the file *"isn't commonly downloaded"*:
   * **Edge:** click **⋯** next to the download → **Keep** → **Show more** → **Keep anyway**.
   * **Chrome:** click **Keep**.

   The warning appears because `Dinbox.exe` is new and not signed with a paid certificate.

**Optional: check the file.** In the Start menu type `PowerShell`, open it and run:

```powershell
Get-FileHash "$env:USERPROFILE\Downloads\Dinbox.exe"
```

The long code it shows must match the **SHA-256** in the release notes.

## 2. Put it in a folder

1. Make a folder, for example `Documents\Dinbox`, and move `Dinbox.exe` into it.
2. For a desktop icon: right-click `Dinbox.exe` → **Show more options** (Windows 11) → **Send to** →
   **Desktop (create shortcut)**.

## 3. First start

1. Double-click `Dinbox.exe`.
2. If Windows says **"Windows protected your PC"**: click **More info**, then **Run anyway**. This happens
   once.
3. Dinbox opens **in a window** with the Dinbox portal. **Sign in with your Dinbox account**, as on the TV
   box. Next time you're already signed in.
4. A "Verify you are human" page may show for a few seconds: it's Cloudflare's protection of the portal's
   website, and it usually passes by itself. If it asks, tick the box. After that, Dinbox renews it by itself,
   in the background, every 30 minutes; there's nothing to do.

For full screen press **F11** (F11 again for a window). Dinbox always starts in a window; to start full
screen, add `--fullscreen` to the shortcut. The portal grows with the window; if the window isn't TV-shaped (16:9), black bars stay at the
edges.

## 4. Using Dinbox

You watch exactly as on the TV box. The keyboard is the remote:

| Key | On the remote |
|---|---|
| Arrows, **Enter** | Move, OK (hold Enter for a "long press") |
| **Esc** or **Backspace** | Back |
| **0–9** | Channel number |
| **Page Up / Page Down** | Next / previous channel |
| **Space**, the media Play/Pause key | Pause / continue |
| **Ctrl+←** / **Ctrl+→**, the media rewind / fast-forward keys | Rewind / fast forward |
| **F1 F2 F3 F4** | Red, green, yellow, blue buttons |
| **F6** / **F7** / **F8** (or the Menu key) | TV guide / Info / Menu |
| **Ctrl+F** | Search |
| **F11** or **Alt+Enter** | Full screen / window |
| **F12** | The Dinbox menu (see below) |
| **Ctrl+R** or **F5** | Reload the portal |

The mouse works too: **a click selects** what's under the pointer (just moving over things doesn't move the
selection), and a **right click** or the mouse's "back" button (if it has one) is **Back**. While a film plays full size, move the
mouse: a **✕** appears top right that takes you out of the film (like **Back**). The pointer and the button
disappear after 3 seconds without movement. Change the volume in Windows (the keyboard's
volume keys or the speaker icon).

**The Dinbox menu (F12)**, with the arrows and Enter:

* **Full screen**: on / off.
* **Player**: what plays the channels:
  * **Automatic: browser, VLC when needed**, the usual choice. Most channels play in the browser's player;
    the ones the browser can't play move to **VLC**, which is built into Dinbox, by themselves. The first
    time VLC is needed, getting it ready takes a few seconds.
  * **Browser player only**.
  * **VLC only**: every channel through VLC. Try it if a channel stutters or has no sound.
* **Match the screen to the film**: while something plays full screen or in a maximised window, the screen
  switches to the film's rate (23.976 Hz, for example) so that motion is smooth. The screen goes dark for a
  moment when it switches. On from the start.
* **Smooth motion when the screen can't match the film**: on a screen without the film's rate (a 60 Hz-only
  monitor and a 24 fps film, for example), Dinbox mixes two frames where they change, so that motion moves
  at an even pace. On from the start.
* **Reload Dinbox**.
* **Check for updates**: Dinbox looks for a new version on the Releases page. It also looks by itself when it
  starts and every 6 hours; a new version downloads in the background and installs when you agree or when
  you close Dinbox.
* **Always the highest video quality**: on channels with several qualities, starts and stays at the highest.
  Unticked (from the start), Dinbox picks the best quality the connection carries, measured as it plays (the
  speed shows in brackets).
* **Stats on screen**: a small panel in the corner of the picture with the player, the quality and bitrate,
  the network speed and connections, how much video is ready, dropped frames and the last quality changes (the
  panel flashes yellow on a change). Off from the start.
* **Update automatically**: on from the start; untick it to look only when you choose.
* **Open the log folder**: `dinbox.log` is there, useful when you ask for help.
* **About Dinbox for Windows**: the version and this device's code.
* **Exit**. **Alt+F4** works too.

**The picture shape** is Fit from the start; another (zoom, stretch, 16:9, 4:3) is chosen in the portal's
settings, as on the TV box.

## 5. Updates

Dinbox updates itself (from version 0.2.13-beta on):

1. When it starts and then every 6 hours, it looks on the **Releases** page for a newer version.
2. If there is one, it downloads it in the background and checks it. It doesn't disturb you while you watch.
3. If nothing is playing, it asks: **"Dinbox for Windows … is ready … Update now?"**
   * **Yes**: Dinbox closes and opens again, updated, in a few seconds.
   * **No**: it updates when you close Dinbox; next time you start it, you have the new version.
4. If `Dinbox.exe` sits in a protected folder (*Program Files*, for example), Windows asks for permission
   once (**Yes**).

From **F12** you can look right away (**Check for updates**) or turn the automatic checks off (**Update
automatically**). Your version is in **F12 → About**.

## 6. Removing Dinbox

1. Close Dinbox (**Alt+F4**).
2. Delete `Dinbox.exe` (and the desktop shortcut).
3. Press **Windows + R**, type `%LOCALAPPDATA%` and press **Enter**. Delete the **DinboxWindows** folder
   (it holds the portal sign-in, the settings and the log).

---

## Troubleshooting

Look for the message or problem you see. Messages are quoted exactly as Dinbox shows them.

### Starting

| What you see | What to do |
|---|---|
| **"Windows protected your PC"** | **More info** → **Run anyway**. `Dinbox.exe` isn't signed with a paid certificate. |
| The antivirus blocks or moves `Dinbox.exe` | Add `Dinbox.exe` to the antivirus exceptions and download it again from the Releases page. |
| **"Dinbox needs Microsoft Edge WebView2 Runtime, which comes with Windows 10 and 11 but is missing here."** | Click **Yes**: Microsoft's page opens. Download the **Evergreen Bootstrapper**, install it, then start Dinbox again. |
| **"Dinbox couldn't open its window (Microsoft Edge WebView2)."** | Restart the PC. If it still appears, install the WebView2 Runtime again as above and [ask for help](#asking-for-help) with `dinbox.log`. |
| **"Dinbox couldn't prepare its files in …"** | Drive C: is full, or an antivirus blocks the `%LOCALAPPDATA%\DinboxWindows` folder. Free some space or add the folder to the exceptions. |
| Double-clicking `Dinbox.exe` opens nothing new | Dinbox is already open: its window comes to the front. If you don't see it, look for **Dinbox** in the taskbar. |

### The portal

| What you see | What to do |
|---|---|
| The **"Dinbox nu se poate conecta / Dinbox can't connect to the portal"** page | Check the internet connection. Dinbox retries every 15 seconds by itself; you can also press **Reîncearcă / Retry**. |
| A black screen, or the portal is stuck | Press **Ctrl+R** (reload). If that doesn't help: **Alt+F4** and start Dinbox again. |
| A page asks you to confirm you're **human** | It usually passes by itself in a few seconds; if not, tick the box. It's Cloudflare's protection of the portal's website. If it asks while you're watching, the page shows over the portal until you're through. |
| The check page ("Verify you are human") reloads by itself before you can tick it | Use **Dinbox 0.2.1-beta** or newer (0.2.0 had this problem). If it still happens: close Dinbox, delete the `%LOCALAPPDATA%\DinboxWindows\WebView2` folder and start again. |
| The portal asks you to sign in every time | An antivirus or cleaning program deletes `%LOCALAPPDATA%\DinboxWindows\WebView2`. Add the folder to its exceptions. |
| The portal says you have too many devices | To the portal, the PC is a **new device** (model *Windows PC*). Remove an old device from your Dinbox account or ask the provider. The device code is in **F12 → About**. |
| Keys don't respond | Click once inside the Dinbox window (the window has to be active). |
| The portal asks for the account again after you moved the `DinboxWindows` folder to another PC or Windows account | That's expected: the portal's saved settings are encrypted for the Windows user who saved them and can't be read anywhere else. Sign in again. |
| **"Dinbox can't connect"** although the internet works in the browser, and your network has IPv6 only | Dinbox uses IPv4 only. Close Dinbox, open `%LOCALAPPDATA%\DinboxWindows\settings.txt` in Notepad, add the line `ipv4only=0`, save and start Dinbox again. |

### Channels

| What you see | What to do |
|---|---|
| A channel stays black or shows an error | Dinbox tries VLC by itself too. If it still doesn't work: **F12 → Player → VLC only**, then open the channel again. If it works on the TV box but not in Dinbox, [ask for help](#asking-for-help) with `dinbox.log` and the channel's name. |
| Picture without sound, or sound without picture | **F12 → Player → VLC only**. |
| "The authorization key has expired and needs to be refreshed" (about every 30 minutes) | Use **Dinbox 0.2.11-beta** or newer: it passes Cloudflare's check again by itself, in the background. |
| The film's time stops at 00:00:15 and the bar shows it finished | Use **Dinbox 0.2.10-beta** or newer. |
| The picture stutters (motion isn't smooth) | Use **Dinbox 0.2.7-beta** or newer, full screen (**F11**) or maximised: the screen switches to the film's rate (23.976 Hz, for example) if it offers it. Check in **F12** that **Match the screen to the film** is ticked. On a monitor without 23/24 Hz, use **Dinbox 0.2.10-beta** or newer (*Smooth motion*) or move the window to the TV. |
| The picture is squashed or cut off | Dinbox starts with the Fit shape. Choose another in the portal's settings (fit / zoom / stretch / 16:9 / 4:3). |
| The portal is small, in a corner of the window | Use **Dinbox 0.2.2-beta** or newer: the portal grows with the window. Black bars at the edges are normal when the window isn't 16:9. |
| A 4K channel stutters or drops frames | Use **Dinbox 0.2.12-beta** or newer: smooth motion turns itself off for channels the player can't keep up with. If it still stutters, [ask for help](#asking-for-help) with `dinbox.log` (it notes the dropped frames) and the channel's name. |
| A 4K channel stops for a few seconds now and then (especially through a VPN) | Use **Dinbox 0.3.5-beta** or newer: it fetches video over several connections at once. If it still stops, [ask for help](#asking-for-help) with `dinbox.log`: its `relay: slow` lines show how fast the video arrives. |
| The sound is too quiet | The Windows volume (volume keys or the speaker icon). |

### Updates

| What you see | What to do |
|---|---|
| **"Dinbox couldn't check for updates."** | Check the internet and try again later from **F12 → Check for updates**. Dinbox carries on as before. |
| **"Dinbox couldn't update itself in …"** | The folder can't be written to (or you refused permission). The message shows where the downloaded new version is: copy it over the old `Dinbox.exe`, or move `Dinbox.exe` to a folder of your own (`Documents\Dinbox`, for example). |
| No update shows up although Releases has a new version | **F12 → Check for updates**. Automatic updates work from 0.2.13-beta on; from an older version, download `Dinbox.exe` from Releases once. |

### Starting over

Close Dinbox, press **Windows + R**, type `%LOCALAPPDATA%\DinboxWindows`, press **Enter** and delete
everything in the folder. Dinbox then starts as new: you sign in again and, to the portal, the PC is a new
device.

### Asking for help

Open an issue at
**[github.com/tassadaru/Dinbox-Windows/issues](https://github.com/tassadaru/Dinbox-Windows/issues)**
(you need a free GitHub account) with:

1. The **`dinbox.log`** file (and `dinbox.old.log`, if there is one): **F12 → Open the log folder**, or
   **Windows + R**, type `%LOCALAPPDATA%\DinboxWindows`, press **Enter** and attach them from there.
2. The Dinbox for Windows version (**F12 → About**, for example *0.2.13-beta*) and the Windows version
   (*Settings → System → About*).
3. What you did, which channel, and what message you saw (a screenshot helps: **Windows + Shift + S**).

---

## Small dictionary

* **Portal:** the Dinbox page with the channels, the guide and the settings; it's the same on the TV box and
  on the PC.
* **WebView2:** Microsoft Edge's browser engine, part of Windows. Dinbox uses it to show the portal.
* **VLC:** a well-known video player, built into Dinbox for the channels the browser can't play.
* **SmartScreen:** the Windows protection that warns about new programs ("Windows protected your PC").
