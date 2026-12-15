# Changelog / Istoricul versiunilor

**Limba / Language:** fiecare versiune are textul în română, apoi în engleză · each version has
Romanian, then English text.

Toate versiunile rămân aici, cea mai nouă prima. Fiecare versiune conține tot ce au cele de sub ea.
Descărcări: pagina **[Releases](https://github.com/tassadaru/Dinbox-Windows/releases)**.
All versions stay here, newest first. Each version contains everything from the ones below it.
Downloads: the **[Releases](https://github.com/tassadaru/Dinbox-Windows/releases)** page.

| Versiune / Version | Data / Date | Dinbox Reborn | VLC | Stare / Status |
|---|---|---|---|---|
| 0.1.1-beta | 15 Dec 2026 | 2.6.1-fix12 | 3.0.24 | **cea mai nouă, în test / latest, in testing** |
| 0.1.0-beta (`v0.1b`) | 15 Dec 2026 | 2.6.1-fix12 | 3.0.24 | înlocuită de 0.1.1-beta / superseded by 0.1.1-beta |

Ghid de instalare și probleme / Install and troubleshooting guide: [Română](INSTALL.md) ·
[English](INSTALL.en.md)

---

## 0.1.1-beta

**Română**

* **Repară instalarea la prima pornire.** La prima pornire, Android anunța că a pornit înainte să
  poată instala aplicații, iar Dinbox TV se oprea cu *„Android refused to install Dinbox”* și
  deschidea Dinbox Live (văzut pe un PC real). Acum Dinbox așteaptă până când Android poate instala
  aplicații și încearcă de până la trei ori.
* Play Protect nu mai verifică aplicația instalată de Dinbox în emulatorul lui (îl putea întârzia
  sau bloca). Restul Androidului nu e atins.
* Dacă Android refuză totuși instalarea, mesajul spune motivul exact, sau ce ai de făcut când
  Android nu dă niciun motiv.
* **Ghiduri noi** de instalare și rezolvare a problemelor, în română și engleză, cu fiecare mesaj
  explicat; notele versiunilor trimit la ele.

**English**

* **Fixes installing on the first start.** On a first start, Android reported that it had started
  before it could install apps, so Dinbox TV stopped with *"Android refused to install Dinbox"*
  and opened Dinbox Live (seen on a real PC). Dinbox now waits until Android can install apps and
  tries up to three times.
* Play Protect no longer checks the app Dinbox installs in its own emulator (it could delay or
  block it). The rest of Android is unchanged.
* If Android still refuses, the message gives its exact reason, or what to do when Android gives
  none.
* **New guides** for installing and fixing problems, in Romanian and English, explaining every
  message; release notes link to them.

## 0.1.0-beta

Prima versiune de test, publicată ca `v0.1b`. / First test release, published as `v0.1b`.

**Română**

* **Un singur fișier, `Dinbox.exe`**, cu două moduri de a te uita:
  * **Dinbox TV:** Dinbox Reborn 2.6.1-fix12 (aplicația de pe Fire TV / Android TV) într-un emulator
    Android pe PC, într-o fereastră mare 16:9.
  * **Dinbox Live:** player Windows pentru conturi Xtream Codes, cu VLC 3.0.24 inclus. Se deschide
    singur când Dinbox TV nu poate rula pe PC, și oricând cu **Use Dinbox Live instead**.
* **Prima pornire pregătește totul:** descarcă emulatorul Android de la Google (cam 2,2 GB, o
  singură dată), după ce arată licența Google; descărcarea continuă de unde a rămas și fiecare
  fișier e verificat. Dacă emulatorul există deja în Android Studio, îl folosește pe acela.
* Verifică virtualizarea și se oferă să pornească *Windows Hypervisor Platform*.
* Nu pune niciodată un Dinbox Reborn mai vechi peste unul mai nou care s-a actualizat singur; întreabă
  înainte să înlocuiască Dinbox-ul original.
* Când Dinbox TV nu poate rula deloc pe acest PC, deschide direct Dinbox Live data viitoare; **More
  options → Try Dinbox TV (Android)** încearcă din nou.
* Pornit din proiectul [r0gu3ptm/Dinbox-Windows](https://github.com/r0gu3ptm/Dinbox-Windows), cu
  permisiunea autorului.

**English**

* **One file, `Dinbox.exe`**, with two ways to watch:
  * **Dinbox TV:** Dinbox Reborn 2.6.1-fix12 (the Fire TV / Android TV app) in an Android emulator on
    the PC, in a large 16:9 window.
  * **Dinbox Live:** a Windows player for Xtream Codes accounts, with VLC 3.0.24 built in. It opens
    by itself when Dinbox TV can't run on the PC, and any time with **Use Dinbox Live instead**.
* **The first start sets everything up:** it downloads the Android emulator from Google (about
  2.2 GB, once) after showing Google's licence; the download resumes where it stopped and every file
  is checked. If Android Studio already has the emulator, that one is used.
* Checks virtualisation and offers to turn on *Windows Hypervisor Platform*.
* Never puts an older Dinbox Reborn back over a newer one that updated itself; asks before replacing
  the original Dinbox.
* When Dinbox TV can't run on this PC at all, Dinbox Live opens straight away next time; **More
  options → Try Dinbox TV (Android)** tries again.
* Started from [r0gu3ptm/Dinbox-Windows](https://github.com/r0gu3ptm/Dinbox-Windows), with the
  author's permission.

**Problemă cunoscută / Known issue:** la prima pornire, instalarea putea eșua cu *„Android refused
to install Dinbox”*; reparat în 0.1.1-beta. / On a first start the install could fail with
*"Android refused to install Dinbox"*; fixed in 0.1.1-beta.
