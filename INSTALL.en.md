[Română](INSTALL.md) · **English**

# Installing Dinbox for Windows: step-by-step guide

**Dinbox for Windows** is one file, `Dinbox.exe`, with two ways to watch:

* **Dinbox TV:** the Dinbox app you know from Fire TV / Android TV (Dinbox Reborn), running inside
  an Android emulator on your PC. This is what opens normally.
* **Dinbox Live:** a simple Windows player for Xtream Codes accounts. It opens by itself when
  Dinbox TV can't run on your PC, so you can still watch.

No technical knowledge needed: do the steps in order. Buttons and messages in Dinbox are in
English; this guide quotes them exactly as they appear.

> **Beta version.** Dinbox for Windows 0.1 is a test version. If something doesn't work, see
> [Troubleshooting](#troubleshooting) and, if that doesn't help,
> [ask for help](#asking-for-help).

---

## Before you start

| You need | How to check |
|---|---|
| **Windows 10 or 11, 64-bit** | *Settings → System → About*: "System type" says *64-bit operating system* |
| For Dinbox TV: **virtualisation** turned on | *Task Manager* (Ctrl+Shift+Esc) → *Performance* → *CPU*: "Virtualization: Enabled". If it says *Disabled*, Dinbox helps you in [step 3](#3-first-start) |
| For Dinbox TV: **about 12 GB free** on drive C: and **8 GB RAM** or more | *File Explorer → This PC* |
| An **internet connection**; the first start downloads about 2.2 GB once | |
| Your **Dinbox account** (for Dinbox TV) and/or the **Xtream Codes details** from your provider (for Dinbox Live) | |

---

## 1. Download

1. Open the **[Releases](https://github.com/tassadaru/Dinbox-Windows/releases)** page.
2. At the newest release (at the top), under **Assets**, click **`Dinbox.exe`** (about 110 MB).
3. If the browser warns that the file *isn't commonly downloaded*:
   * **Edge:** click **⋯** next to the download → **Keep** → **Show more** → **Keep anyway**.
   * **Chrome:** click **Keep**.

   The warning appears because `Dinbox.exe` is new and not signed with a paid certificate.

**Optional: check the file.** In the Start menu type `PowerShell`, open it and run:

```powershell
Get-FileHash "$env:USERPROFILE\Downloads\Dinbox.exe"
```

The long code it shows must match the **SHA-256** in the release notes.

## 2. Put it in a folder

1. Create a folder, for example `Documents\Dinbox`, and move `Dinbox.exe` into it.
2. For a desktop icon: right-click `Dinbox.exe` → **Show more options** (Windows 11) → **Send to** →
   **Desktop (create shortcut)**.

## 3. First start

1. Double-click `Dinbox.exe`.
2. If a blue window says **"Windows protected your PC"**: click **More info** → **Run anyway**.
   This only happens the first time.
3. A small window shows how far the start has got. Its **Use Dinbox Live instead** button switches
   to Dinbox Live at any moment.
4. **Set up Dinbox TV** appears the first time. It lists what Dinbox downloads from Google (the
   Android emulator, about 2.2 GB) and Google's licence terms. Click **Accept and download**.
   * Depending on your connection this takes 10–30 minutes. The window shows progress.
   * If the download stops (internet drop, PC turned off), just open Dinbox again: it **continues
     where it stopped**.
   * Prefer not to download? Click **Use Dinbox Live** (see [step 5](#5-dinbox-live)).
5. If **Dinbox TV needs virtualisation** appears: click **Turn it on**, then **Yes** in the
   administrator prompt, **restart the PC** and open Dinbox again. If the message comes back,
   virtualisation also has to be turned on in the BIOS:
   [see Troubleshooting](#virtualisation).
6. If Windows Firewall asks about **qemu-system** or the **Android Emulator**, click **Allow**.
7. Android now starts. **The first start takes a few minutes**; then Dinbox installs and opens in a
   large window.

## 4. Using Dinbox TV

* **Sign in** with your Dinbox account, as on the TV.
* **Controls:**

  | Key | Like the remote's |
  |---|---|
  | Arrows | arrows |
  | Enter | OK |
  | Esc | Back |

  The mouse works too: a click is a tap. The thin bar next to the window has **Back (◁)**, **Home
  (○)** and volume buttons.
* **Dinbox opens by itself** whenever Android starts, and comes back when you press **Home (○)**,
  like on a TV box. If Dinbox closes straight away twice in a row, a dark screen with **Open
  Dinbox** and **Android settings** appears instead.
* **To stop:** close the emulator window with **X**.
* **Next starts** take about a minute: open `Dinbox.exe` again.
* **Updates:** Dinbox inside Dinbox TV updates itself, as on the TV. When a new `Dinbox.exe`
  appears on the Releases page, download it and replace the old file. Your login and settings are
  kept.

## 5. Dinbox Live

Dinbox Live opens:

* **by itself** when Dinbox TV can't run on this PC (a message says why);
* when you click **Use Dinbox Live instead** in the start window;
* from a shortcut: right-click the shortcut → **Properties** → at the end of **Target** add a space
  and `--live` → **OK**.

**Signing in:**

1. Click **Xtream Codes** (the orange button).
2. Fill in the details from your provider:
   * **Server URL including port**, e.g. `http://tv.example.com:8080`
   * **Xtream username**
   * **Xtream password**
   * **Live stream format**: leave **Automatic**.
3. Tick **Save login and sign in automatically on this PC** if you don't want to type them again
   (they're stored encrypted with your Windows account).
4. Click **Sign in**.

**Using it:** choose a channel and press **Enter**. **Search channels** filters the list.
**★ Toggle favourite** adds or removes a favourite. **Programme guide** shows what's on.
**More options** has *Favourites only*, *Sign out and forget login* and **Try Dinbox TV (Android)**,
which goes back to Dinbox TV.

## 6. Removing Dinbox

1. Close Dinbox and the emulator window.
2. Delete `Dinbox.exe` (and its desktop shortcut).
3. Press **Windows + R**, type `%LOCALAPPDATA%` and press **Enter**. Delete the folders
   **DinboxWindows** and **DinboxLive**.

---

## Troubleshooting

Find the message or problem you see. Messages are quoted as Dinbox shows them.

### Starting Dinbox.exe

| Problem | What to do |
|---|---|
| **"Windows protected your PC"** | **More info** → **Run anyway**. |
| The antivirus deletes or blocks `Dinbox.exe` | It's a false alarm caused by the file being new and unsigned. Restore it from the antivirus quarantine and add an exception, or [check the file](#1-download) first. Download it only from the Releases page. |
| **"This app can't run on your PC"** | Dinbox needs 64-bit Windows 10 or 11. |
| A message about **.NET Framework** | Install *.NET Framework 4.8* from Microsoft's site, or run Windows Update, then try again. |
| Nothing happens on double-click | Wait 10 seconds (the file is large). Make sure Dinbox isn't already open (check the taskbar). |

### Setting up Dinbox TV (the download)

| Message or problem | What to do |
|---|---|
| **"Dinbox TV couldn't reach Google's download server (dl.google.com)"** | Check the internet connection. On a work or school network, `dl.google.com` may be blocked: try another network. |
| **"Setting up the Android emulator stopped"** | Open Dinbox again: the download continues where it stopped. |
| **"Dinbox TV needs about … GB free on drive C:"** | Free up space (empty the Recycle Bin, *Settings → System → Storage → Cleanup recommendations*), then open Dinbox again. |
| The download is very slow | It's about 2.2 GB and only happens once. You can use **Use Dinbox Live instead** meanwhile; the download continues next time you open Dinbox. |
| You chose **Use Dinbox Live** and now want Dinbox TV | In Dinbox Live: **More options → Try Dinbox TV (Android)**. |

### Virtualisation

Message **"Dinbox TV needs virtualisation"** or **"Dinbox TV can't run on this PC until
virtualisation is on"**:

1. In the message click **Turn it on** → **Yes** → restart the PC. Then open Dinbox again.
2. If it still says the same, turn on virtualisation in the **BIOS/UEFI** (the PC's setup screen):
   * Restart the PC. As soon as it starts, press repeatedly the setup key, usually **F2**,
     **Del**, **F10** or **Esc**; it's shown briefly on screen or in the PC's manual. On Windows
     11 you can also go to *Settings → System → Recovery → Advanced startup → Restart now →
     Troubleshoot → Advanced options → UEFI Firmware Settings*.
   * Find the option called **Intel Virtualization Technology**, **VT-x**, **SVM Mode** or
     **AMD-V** (often under *Advanced*, *CPU Configuration* or *Security*) and set it to
     **Enabled**.
   * **Save & Exit** (often F10). Windows starts normally.
3. Check in *Task Manager → Performance → CPU* that **Virtualization** says **Enabled**, then open
   Dinbox again.
4. Other Android emulators or virtual machines (BlueStacks, LDPlayer, Nox, VirtualBox, VMware)
   can get in the way. Close them; very old versions may stop working with *Windows Hypervisor
   Platform* turned on, so update them.

### Android starts but Dinbox doesn't open

| Message or problem | What to do |
|---|---|
| **"Android didn't finish starting within 8 minutes"** | Close the emulator window and open Dinbox again. The first start is the slowest, especially on a hard disk (not SSD). On a laptop, plug in the charger. If you have other Android emulators (Nox, LDPlayer, BlueStacks), close them first. |
| **"The Android emulator closed before Android finished starting"** | The emulator window was closed (or crashed) during the start. Open Dinbox again and let it finish; the window shows Dinbox by itself. |
| **"The Android emulator stopped (exit code …)"** | Restart the PC and try again. Update the graphics card driver. Check [virtualisation](#virtualisation). |
| **"Port … is already used by another Android emulator"** | Close other Android emulators (Android Studio, BlueStacks, …) and open Dinbox again. |
| **"This Android emulator image can't run ARM apps…"** | Dinbox TV can't work with this version of the emulator; Dinbox Live opens instead. Please [report it](#asking-for-help), with `startup.log`. |
| **"Replace the Dinbox app?"** | The emulator already has another Dinbox (probably the original). **Replace it** installs Dinbox Reborn; you'll sign in again. **Keep the current app** leaves it as it is. |
| **"Android refused to install Dinbox: …"** or **"Android didn't accept the Dinbox app and gave no reason"** | Open Dinbox again: Android is often still busy on its very first start, and the next start continues from there (nothing is downloaded again). If it keeps happening, [report it](#asking-for-help) with `startup.log`. |
| **"Dinbox didn't open"** or **"Dinbox closed while it was starting"** | Open Dinbox again. If it keeps happening, [report it](#asking-for-help). |
| Black or frozen emulator window | Close it and open Dinbox again. Update the graphics card driver. |

### Inside Dinbox TV

| Problem | What to do |
|---|---|
| No sound | Check the Windows volume and output device (speaker icon on the taskbar), and the volume buttons on the bar next to the emulator. |
| The window is too big or too small | Drag its edge, or make a shortcut whose **Target** ends with `--maximize-only` and use it while Dinbox TV is open. |
| Stuttering picture | Close other heavy programs. On a laptop, plug in the charger. |
| A channel doesn't work | Try it on the TV too. If it works there but not here, [report it](#asking-for-help). |

### Dinbox opens Dinbox Live straight away

That happens after Dinbox TV couldn't run on this PC (for example no virtualisation) or after you
declined the download. Once you've fixed the cause: in Dinbox Live choose **More options → Try
Dinbox TV (Android)**.

### Dinbox Live

| Message or problem | What to do |
|---|---|
| **"The VLC player in … could not start"** | Close Dinbox. Press **Windows + R**, type `%LOCALAPPDATA%\DinboxWindows`, **Enter**, and delete the folders starting with `vlc-`. Open Dinbox again. If the antivirus blocked files in that folder, allow them. |
| **"Could not load Xtream data. Check the address, port and connection."** | Check the server address exactly as the provider gave it, including `http://` or `https://` and the port (`:8080`), and the username and password. |
| **"Automatic sign-in failed. Choose Xtream Codes to reconnect."** | Click **Xtream Codes** and sign in again. |
| **"Unable to open this channel. Check access and connection."** | Sign in again via **Xtream Codes** and set **Live stream format** to **MPEG-TS**; if that doesn't help, to **HLS**. |

### Starting over

* **Reset only the Android device** (Dinbox login and settings inside Dinbox TV are lost): close
  Dinbox and the emulator, open `%LOCALAPPDATA%\DinboxWindows` (Windows + R) and delete the **avd**
  folder.
* **Reset everything** (the 2.2 GB download happens again): delete the whole **DinboxWindows**
  folder.

### Asking for help

Open an issue at **[github.com/tassadaru/Dinbox-Windows/issues](https://github.com/tassadaru/Dinbox-Windows/issues)**
(you need a free GitHub account) and include:

1. The files **`startup.log`** and **`emulator.log`**: press **Windows + R**, type
   `%LOCALAPPDATA%\DinboxWindows`, press **Enter**, and attach both from there.
2. The Dinbox for Windows version (from the release title, e.g. *0.1.0-beta*) and your Windows
   version (*Settings → System → About*).
3. What you did and what message you saw (a screenshot helps: **Windows + Shift + S**).

---

## Small dictionary

* **Emulator:** a program that imitates an Android device inside Windows, so Android apps can run
  on the PC.
* **Virtualisation:** a processor feature the emulator needs to run fast. It's sometimes turned off
  from the factory.
* **BIOS / UEFI:** the PC's setup screen, shown before Windows starts.
* **Xtream Codes:** a standard way for TV providers to give access to their channels; the provider
  gives you a server address, username and password.
* **SmartScreen:** the Windows protection that warns about new programs ("Windows protected your
  PC").
