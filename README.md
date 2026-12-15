# Dinbox for Windows

**Install and troubleshooting / Instalare și probleme:** [Română](INSTALL.md) · [English](INSTALL.en.md)  
**What's new / Ce e nou:** [CHANGELOG.md](CHANGELOG.md)

One file, `Dinbox.exe`, for watching Dinbox on a Windows PC. It contains:

* **Dinbox TV:** [Dinbox Reborn](https://github.com/tassadaru/Dinbox-Reborn), the patched Dinbox
  app for Fire TV / Android TV, running in Google's Android Emulator in a large 16:9 window.
* **Dinbox Live:** a native Windows player for Xtream Codes accounts, with VLC 3 built in. It's the
  **fallback**: it opens by itself whenever Dinbox TV can't run on the PC.

Nothing else needs installing by hand: no Android Studio, no VLC.

This is a separate project from Dinbox Reborn. It doesn't contain Reborn's code: each build of
`Dinbox.exe` embeds one published Dinbox Reborn release, checked against the SHA-256 that release
publishes. Inside Dinbox TV, Dinbox Reborn then keeps updating itself from its own releases, as on a
TV.

Based on [r0gu3ptm/Dinbox-Windows](https://github.com/r0gu3ptm/Dinbox-Windows), used with the
author's permission.

## Download

Open **Releases** and download `Dinbox.exe`; the step-by-step guide is in [Romanian](INSTALL.md) and
[English](INSTALL.en.md). Each release says which Dinbox Reborn version is inside.
Releases marked **Pre-release** (like 0.1.1-beta) are for testing: Dinbox Live is tested
automatically on every build, Dinbox TV still needs testing on real PCs. If something doesn't work,
open an issue and attach `%LOCALAPPDATA%\DinboxWindows\startup.log`.
The file is unsigned, so Windows may say *"Windows protected your PC"*: press **More info**, then
**Run anyway**.

## How it starts

1. **Dinbox TV first.** On the first run Dinbox.exe offers to download Google's Android Emulator
   (about 2.2 GB, once) from dl.google.com and shows Google's licence terms to accept. Google's
   terms don't allow the emulator to be shipped inside Dinbox.exe. An Android Studio SDK that
   already has the same parts is used instead of downloading. Downloads resume if interrupted.
2. It checks that the PC can run the emulator (virtualisation) and that the emulator image can run
   ARM apps. Then it starts Android, installs Dinbox Reborn from inside Dinbox.exe and opens it.
   It also installs **Dinbox Home** (`home/`), a tiny home-screen app, so Android opens Dinbox by
   itself every time it starts, like a TV box.
   The first start takes a few minutes; later starts take about a minute.
3. **Dinbox Live takes over** when any of that fails, and at any time if you press **Use Dinbox Live
   instead** in the start window.
   * If Dinbox TV can't work on this PC at all, for example no virtualisation, or you decline the
     download, Dinbox opens Dinbox Live straight away next time. To try again: **More options → Try
     Dinbox TV (Android)**, or run `Dinbox.exe --tv`.
   * A one-off problem, like a dropped download or a slow start, only falls back this once.

If virtualisation is off, Dinbox offers to turn on **Windows Hypervisor Platform** (asks for
administrator permission; restart afterwards). Virtualisation (Intel VT-x / AMD-V) may also need
turning on in the BIOS/UEFI.

The launcher never puts an older Dinbox Reborn back over a newer one that updated itself. If the
emulator already has the **original** Dinbox (different signature), it asks before replacing it,
because replacing it means signing in again.

## Requirements

* Windows 10 or 11, 64-bit, with .NET Framework 4.8 (built in).
* For Dinbox TV: a CPU with virtualisation, 8 GB RAM or more recommended, and about 12 GB free disk
  space for the first setup.
* Dinbox Live only needs an Xtream Codes account from your provider.

## Command line

| Command | What it does |
| --- | --- |
| `Dinbox.exe` | Dinbox TV, or Dinbox Live if Dinbox TV can't run |
| `Dinbox.exe --tv` | Dinbox TV, even after an earlier fallback |
| `Dinbox.exe --live` | Dinbox Live |
| `Dinbox.exe --xtream` | Dinbox Live, straight to the Xtream Codes sign-in |
| `Dinbox.exe --maximize-only` | Resize an open Dinbox TV window to the screen |

## Where things are kept

All under `%LOCALAPPDATA%`:

* `DinboxWindows\sdk`: the Android emulator Dinbox downloaded.
* `DinboxWindows\avd`: the Android device, with the Dinbox login and favourites inside it.
* `DinboxWindows\vlc-…`: the built-in VLC, unpacked on first use of Dinbox Live.
* `DinboxWindows\startup.log`: what the last Dinbox TV start did. Useful when asking for help.
* `DinboxLive`: Dinbox Live's optional saved login (Windows-encrypted) and favourites.

If the Windows user name has letters outside A–Z (for example ș, ă), the emulator files go to
`C:\ProgramData\DinboxWindows` instead, because the emulator can't handle such paths.

To remove everything, close Dinbox and the emulator window, delete `Dinbox.exe` and the folders
above.

## Building

In PowerShell, in this folder, run `.\build.ps1`, or double-click `build.bat`. It uses the C#
compiler that comes with Windows, and:

1. Gets the Dinbox Reborn APK and checks it against the SHA-256 that its release publishes. The
   first of these that applies is used:
   * `-Apk <file> -ApkVersionCode <n> -ApkVersionName <name>`: a local APK, e.g.
     `-Apk C:\x\Dinbox-2.6.1-fix12.apk -ApkVersionCode 2060128 -ApkVersionName 2.6.1-fix12`
   * `-Reborn <folder>`, or a `reborn` folder here: a Dinbox Reborn clone. The newest APK in its
     `releases` folder that a release note vouches for is used. To link it as a submodule:
     `git submodule add https://github.com/tassadaru/Dinbox-Reborn reborn`
   * Otherwise: the latest Dinbox Reborn GitHub release, or the one given with
     `-RebornTag v2.6.1-fix12`.
2. Downloads VLC 3.0.24 (64-bit zip) from VideoLAN and checks VideoLAN's SHA-256. If that fails, it
   uses an installed VLC 3. To choose a folder: `-Vlc 'C:\Program Files\VideoLAN\VLC'`. `-NoVlc`
   builds a smaller exe that uses an installed VLC 3 instead.
3. Embeds Dinbox Home if `build\home\DinboxHome.apk` exists (or `-HomeApk <file>`). It's built by
   `home/build.sh`, which needs the Android SDK; the GitHub workflow builds it on Linux. Without it,
   Dinbox TV still works, but Android doesn't open Dinbox by itself after it starts.
4. Builds `build\Dinbox.exe` (about 100 MB) and `build\release-notes.md`.

The version comes from the `VERSION` file, or `-Version 1.0.1` (a suffix like `-beta` is allowed).
The release notes include that version's section of [CHANGELOG.md](CHANGELOG.md) (`## 1.0.1`, in
Romanian and English), so add it before publishing a release.

### Releases on GitHub

`.github/workflows/build.yml` builds `Dinbox.exe` on Windows for every push and keeps it as a
downloadable artifact. To publish a release, push a tag:

```
git tag v1.0.0
git push origin v1.0.0
```

Or on GitHub: **Releases → Draft a new release**, type a new tag such as `v0.1.0-beta`, target
`main`, and publish. The workflow then builds `Dinbox.exe` and adds it, with the notes, to that
release. A tag with a suffix, like `v0.1.0-beta`, is published as a **pre-release**.

The release gets `Dinbox.exe` and notes that link the Dinbox Reborn release inside it. To build in
a specific Dinbox Reborn release, run the workflow by hand (**Actions → Build → Run workflow**) and
enter its tag. `Dinbox.exe` is too big to commit (GitHub's limit is 100 MB per file), so it only
goes into releases (limit 2 GB).

## Testing

* Dinbox Live: with Python 3 and FFmpeg, after building, run `python test.py`. It tests playback,
  mock sign-in, favourites, the guide and catch-up links against a loopback server with fictional
  accounts. The GitHub workflow runs it too.
* Dinbox TV: after a normal first run (emulator set up), `Dinbox.exe --test-tv` starts it without a
  window. Exit code 0 means Dinbox opened; details are in `startup.log`.

## Licences

* Dinbox.TV and its icon belong to their rights holders. Dinbox Reborn is a patched build of it,
  published at https://github.com/tassadaru/Dinbox-Reborn.
* VLC is free software by VideoLAN (GPL v2+, libVLC LGPL v2.1+). Its licence and source links are
  inside the built-in VLC folder (`COPYING.txt`, `SOURCE.txt`).
* The Android Emulator, platform-tools and system image come from Google under Google's licence,
  shown before download. They aren't part of Dinbox.exe.
