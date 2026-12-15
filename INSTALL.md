**Română** · [English](INSTALL.en.md)

# Cum instalezi Dinbox pentru Windows: ghid pas cu pas

**Dinbox pentru Windows** este un singur fișier, `Dinbox.exe`, cu două moduri de a te uita:

* **Dinbox TV:** aplicația Dinbox pe care o știi de pe Fire TV / Android TV (Dinbox Reborn),
  pornită într-un emulator Android pe PC. Asta se deschide în mod normal.
* **Dinbox Live:** un player simplu pentru Windows, pentru conturi Xtream Codes. Se deschide singur
  când Dinbox TV nu poate rula pe PC-ul tău, ca să te poți uita oricum.

Nu ai nevoie de cunoștințe tehnice: fă pașii în ordine. Butoanele și mesajele din Dinbox sunt în
engleză; ghidul le citează exact cum apar și le explică.

> **Versiune beta.** Dinbox pentru Windows 0.1 este o versiune de test. Dacă ceva nu merge, vezi
> [Probleme și soluții](#probleme-și-soluții), iar dacă nu te ajută,
> [cere ajutor](#cum-ceri-ajutor).

---

## Înainte să începi

| Ai nevoie de | Cum verifici |
|---|---|
| **Windows 10 sau 11, pe 64 de biți** | *Settings → System → About* (*Setări → Sistem → Despre*): la „System type” scrie *64-bit operating system* |
| Pentru Dinbox TV: **virtualizarea** pornită | *Task Manager* (Ctrl+Shift+Esc) → *Performance* → *CPU*: „Virtualization: Enabled”. Dacă scrie *Disabled*, Dinbox te ajută la [pasul 3](#3-prima-pornire) |
| Pentru Dinbox TV: **cam 12 GB liberi** pe discul C: și **8 GB de RAM** sau mai mult | *File Explorer → This PC* (*Acest PC*) |
| **Internet**; la prima pornire se descarcă o singură dată cam 2,2 GB | |
| **Contul tău Dinbox** (pentru Dinbox TV) și/sau **datele Xtream Codes** de la furnizor (pentru Dinbox Live) | |

---

## 1. Descarcă

1. Deschide pagina **[Releases](https://github.com/tassadaru/Dinbox-Windows/releases)**.
2. La cea mai nouă versiune (prima de sus), la **Assets**, apasă pe **`Dinbox.exe`** (cam 110 MB).
3. Dacă browserul avertizează că fișierul *nu este descărcat frecvent* („isn't commonly
   downloaded”):
   * **Edge:** apasă **⋯** lângă descărcare → **Keep** (*Păstrează*) → **Show more** → **Keep
     anyway** (*Păstrează oricum*).
   * **Chrome:** apasă **Keep** (*Păstrează*).

   Avertismentul apare pentru că `Dinbox.exe` este nou și nu e semnat cu un certificat plătit.

**Opțional: verifică fișierul.** În meniul Start scrie `PowerShell`, deschide-l și rulează:

```powershell
Get-FileHash "$env:USERPROFILE\Downloads\Dinbox.exe"
```

Codul lung afișat trebuie să fie același cu **SHA-256** din notele versiunii.

## 2. Pune-l într-un dosar

1. Fă un dosar, de exemplu `Documents\Dinbox`, și mută `Dinbox.exe` în el.
2. Pentru o pictogramă pe desktop: clic dreapta pe `Dinbox.exe` → **Show more options** (*Afișează
   mai multe opțiuni*, pe Windows 11) → **Send to** (*Trimite către*) → **Desktop (create
   shortcut)** (*Desktop (creare comandă rapidă)*).

## 3. Prima pornire

1. Dublu clic pe `Dinbox.exe`.
2. Dacă apare o fereastră albastră **„Windows protected your PC”** (*Windows a protejat PC-ul*):
   apasă **More info** (*Mai multe informații*) → **Run anyway** (*Rulează oricum*). Se întâmplă
   doar prima dată.
3. O fereastră mică arată cât a progresat pornirea. Butonul ei **Use Dinbox Live instead** trece
   oricând la Dinbox Live.
4. Prima dată apare **Set up Dinbox TV** (*Pregătește Dinbox TV*). Arată ce descarcă Dinbox de la
   Google (emulatorul Android, cam 2,2 GB) și termenii licenței Google. Apasă **Accept and
   download** (*Accept și descarcă*).
   * În funcție de internet durează 10–30 de minute. Fereastra arată progresul.
   * Dacă descărcarea se oprește (a căzut internetul, ai închis PC-ul), deschide Dinbox din nou:
     **continuă de unde a rămas**.
   * Nu vrei să descarci? Apasă **Use Dinbox Live** (vezi [pasul 5](#5-dinbox-live)).
5. Dacă apare **Dinbox TV needs virtualisation** (*Dinbox TV are nevoie de virtualizare*): apasă
   **Turn it on** (*Pornește-o*), apoi **Yes** (*Da*) la întrebarea de administrator, **repornește
   PC-ul** și deschide Dinbox din nou. Dacă mesajul revine, virtualizarea trebuie pornită și din
   BIOS: [vezi Probleme și soluții](#virtualizarea).
6. Dacă Windows Firewall întreabă de **qemu-system** sau de **Android Emulator**, apasă **Allow**
   (*Permite*).
7. Acum pornește Android. **Prima pornire durează câteva minute**; apoi Dinbox se instalează și se
   deschide într-o fereastră mare.

## 4. Cum folosești Dinbox TV

* **Intră în cont** cu contul tău Dinbox, ca pe televizor.
* **Comenzi:**

  | Tasta | Ca pe telecomandă |
  |---|---|
  | Săgețile | săgețile |
  | Enter | OK |
  | Esc | Înapoi (Back) |

  Merge și mouse-ul: un clic e ca o atingere. Bara subțire de lângă fereastră are butoanele
  **Înapoi (◁)**, **Acasă (○)** și volum.
* **Dinbox se deschide singur** de fiecare dată când pornește Android și revine când apeși **Acasă
  (○)**, ca pe un TV box. Dacă Dinbox se închide imediat de două ori la rând, apare un ecran închis
  la culoare cu butoanele **Open Dinbox** și **Android settings**.
* **Ca să oprești:** închide fereastra emulatorului cu **X**.
* **Următoarele porniri** durează cam un minut: deschide din nou `Dinbox.exe`.
* **Actualizări:** Dinbox din Dinbox TV se actualizează singur, ca pe televizor. Când apare un
  `Dinbox.exe` nou pe pagina Releases, descarcă-l și înlocuiește fișierul vechi. Contul și setările
  rămân.

## 5. Dinbox Live

Dinbox Live se deschide:

* **singur**, când Dinbox TV nu poate rula pe acest PC (un mesaj spune de ce);
* când apeși **Use Dinbox Live instead** în fereastra de pornire;
* dintr-o comandă rapidă: clic dreapta pe ea → **Properties** (*Proprietăți*) → la sfârșitul
  câmpului **Target** (*Țintă*) adaugă un spațiu și `--live` → **OK**.

**Intrarea în cont:**

1. Apasă **Xtream Codes** (butonul portocaliu).
2. Completează datele primite de la furnizor:
   * **Server URL including port** (adresa serverului, cu port), de exemplu
     `http://tv.exemplu.ro:8080`
   * **Xtream username** (numele de utilizator)
   * **Xtream password** (parola)
   * **Live stream format**: lasă **Automatic**.
3. Bifează **Save login and sign in automatically on this PC** (*Ține minte datele și intră
   automat pe acest PC*) dacă nu vrei să le scrii din nou; se păstrează criptate cu contul tău de
   Windows.
4. Apasă **Sign in** (*Intră*).

**Folosirea:** alege un canal și apasă **Enter**. **Search channels** (*Caută canale*) filtrează
lista. **★ Toggle favourite** adaugă sau scoate un canal la favorite. **Programme guide** arată ce
rulează. **More options** (*Mai multe opțiuni*) are *Favourites only* (*Doar favorite*), *Sign out
and forget login* (*Ieși și uită datele*) și **Try Dinbox TV (Android)**, care te întoarce la
Dinbox TV.

## 6. Cum dezinstalezi

1. Închide Dinbox și fereastra emulatorului.
2. Șterge `Dinbox.exe` (și comanda rapidă de pe desktop).
3. Apasă **Windows + R**, scrie `%LOCALAPPDATA%` și apasă **Enter**. Șterge dosarele
   **DinboxWindows** și **DinboxLive**.

---

## Probleme și soluții

Caută mesajul sau problema pe care o vezi. Mesajele sunt citate exact cum le arată Dinbox (în
engleză), cu traducerea alături.

### Pornirea lui Dinbox.exe

| Problema | Ce faci |
|---|---|
| **„Windows protected your PC”** (*Windows a protejat PC-ul*) | **More info** → **Run anyway**. |
| Antivirusul șterge sau blochează `Dinbox.exe` | E o alarmă falsă, pentru că fișierul e nou și nesemnat. Scoate-l din carantina antivirusului și adaugă o excepție, sau [verifică întâi fișierul](#1-descarcă). Descarcă-l doar de pe pagina Releases. |
| **„This app can't run on your PC”** (*Aplicația nu poate rula pe PC*) | Dinbox are nevoie de Windows 10 sau 11 pe 64 de biți. |
| Un mesaj despre **.NET Framework** | Instalează *.NET Framework 4.8* de pe site-ul Microsoft sau rulează Windows Update, apoi încearcă din nou. |
| La dublu clic nu se întâmplă nimic | Așteaptă 10 secunde (fișierul e mare). Verifică să nu fie Dinbox deja deschis (uită-te în bara de activități). |

### Pregătirea Dinbox TV (descărcarea)

| Mesajul sau problema | Ce faci |
|---|---|
| **„Dinbox TV couldn't reach Google's download server (dl.google.com)”** (*nu a putut ajunge la serverul Google*) | Verifică internetul. Într-o rețea de firmă sau școală, `dl.google.com` poate fi blocat: încearcă altă rețea. |
| **„Setting up the Android emulator stopped”** (*pregătirea s-a oprit*) | Deschide Dinbox din nou: descărcarea continuă de unde a rămas. |
| **„Dinbox TV needs about … GB free on drive C:”** (*are nevoie de … GB liberi*) | Fă loc pe disc (golește Coșul de reciclare, *Settings → System → Storage → Cleanup recommendations*), apoi deschide Dinbox din nou. |
| Descărcarea merge foarte încet | Are cam 2,2 GB și se face o singură dată. Între timp poți apăsa **Use Dinbox Live instead**; descărcarea continuă data viitoare când deschizi Dinbox. |
| Ai ales **Use Dinbox Live** și acum vrei Dinbox TV | În Dinbox Live: **More options → Try Dinbox TV (Android)**. |

### Virtualizarea

Mesajul **„Dinbox TV needs virtualisation”** sau **„Dinbox TV can't run on this PC until
virtualisation is on”** (*Dinbox TV nu poate rula până nu pornești virtualizarea*):

1. În mesaj apasă **Turn it on** → **Yes** → repornește PC-ul. Apoi deschide Dinbox din nou.
2. Dacă tot spune la fel, pornește virtualizarea din **BIOS/UEFI** (ecranul de configurare al
   PC-ului):
   * Repornește PC-ul. Imediat ce pornește, apasă de mai multe ori tasta de configurare, de obicei
     **F2**, **Del**, **F10** sau **Esc**; apare scurt pe ecran sau în manualul PC-ului. Pe
     Windows 11 poți merge și la *Settings → System → Recovery → Advanced startup → Restart now →
     Troubleshoot → Advanced options → UEFI Firmware Settings*.
   * Caută opțiunea numită **Intel Virtualization Technology**, **VT-x**, **SVM Mode** sau
     **AMD-V** (de obicei la *Advanced*, *CPU Configuration* sau *Security*) și pune-o pe
     **Enabled**.
   * **Save & Exit** (deseori F10). Windows pornește normal.
3. Verifică în *Task Manager → Performance → CPU* că la **Virtualization** scrie **Enabled**,
   apoi deschide Dinbox din nou.
4. Alte emulatoare Android sau mașini virtuale (BlueStacks, LDPlayer, Nox, VirtualBox, VMware) pot
   încurca. Închide-le; versiunile foarte vechi pot să nu mai meargă cu *Windows Hypervisor
   Platform* pornit, așa că actualizează-le.

### Android pornește, dar Dinbox nu se deschide

| Mesajul sau problema | Ce faci |
|---|---|
| **„Android didn't finish starting within 8 minutes”** (*Android nu a terminat pornirea în 8 minute*) | Închide fereastra emulatorului și deschide Dinbox din nou. Prima pornire e cea mai lentă, mai ales pe un hard disk (nu SSD). Pe laptop, pune-l la încărcat. Dacă ai alte emulatoare Android (Nox, LDPlayer, BlueStacks), închide-le întâi. |
| **„The Android emulator closed before Android finished starting”** (*emulatorul s-a închis înainte să pornească Android*) | Fereastra emulatorului a fost închisă (sau s-a oprit) în timpul pornirii. Deschide Dinbox din nou și lasă-l să termine; fereastra arată Dinbox singură. |
| **„The Android emulator stopped (exit code …)”** (*emulatorul s-a oprit*) | Repornește PC-ul și încearcă din nou. Actualizează driverul plăcii video. Verifică [virtualizarea](#virtualizarea). |
| **„Port … is already used by another Android emulator”** (*portul e folosit de alt emulator*) | Închide celelalte emulatoare Android (Android Studio, BlueStacks, …) și deschide Dinbox din nou. |
| **„This Android emulator image can't run ARM apps…”** (*nu poate rula aplicații ARM*) | Dinbox TV nu poate merge cu această versiune de emulator; se deschide Dinbox Live. Te rog [raportează](#cum-ceri-ajutor), cu `startup.log`. |
| **„Replace the Dinbox app?”** (*Înlocuiești aplicația Dinbox?*) | Emulatorul are deja alt Dinbox (probabil cel original). **Replace it** (*Înlocuiește-l*) instalează Dinbox Reborn; vei intra din nou în cont. **Keep the current app** (*Păstrează aplicația*) îl lasă cum e. |
| **„Android refused to install Dinbox: …”** sau **„Android didn't accept the Dinbox app and gave no reason”** (*Android nu a acceptat aplicația Dinbox*) | Deschide Dinbox din nou: la prima pornire Android e adesea încă ocupat, iar pornirea următoare continuă de acolo (nu se descarcă nimic din nou). Dacă se repetă, [raportează](#cum-ceri-ajutor) cu `startup.log`. |
| **„Dinbox didn't open”** sau **„Dinbox closed while it was starting”** (*Dinbox nu s-a deschis / s-a închis la pornire*) | Deschide Dinbox din nou. Dacă se repetă, [raportează](#cum-ceri-ajutor). |
| Fereastra emulatorului e neagră sau înghețată | Închide-o și deschide Dinbox din nou. Actualizează driverul plăcii video. |

### În Dinbox TV

| Problema | Ce faci |
|---|---|
| Nu se aude | Verifică volumul și dispozitivul de ieșire din Windows (iconița difuzorului din bara de activități) și butoanele de volum de pe bara de lângă emulator. |
| Fereastra e prea mare sau prea mică | Trage de marginea ei, sau fă o comandă rapidă cu `--maximize-only` la sfârșitul câmpului **Target** și folosește-o cât timp Dinbox TV e deschis. |
| Imaginea sacadează | Închide alte programe grele. Pe laptop, pune-l la încărcat. |
| Un canal nu merge | Încearcă-l și pe televizor. Dacă acolo merge și aici nu, [raportează](#cum-ceri-ajutor). |

### Dinbox deschide direct Dinbox Live

Se întâmplă după ce Dinbox TV nu a putut rula pe acest PC (de exemplu fără virtualizare) sau după
ce ai refuzat descărcarea. După ce ai rezolvat cauza: în Dinbox Live alege **More options → Try
Dinbox TV (Android)**.

### Dinbox Live

| Mesajul sau problema | Ce faci |
|---|---|
| **„The VLC player in … could not start”** (*playerul VLC nu a pornit*) | Închide Dinbox. Apasă **Windows + R**, scrie `%LOCALAPPDATA%\DinboxWindows`, **Enter**, și șterge dosarele care încep cu `vlc-`. Deschide Dinbox din nou. Dacă antivirusul a blocat fișiere din acel dosar, permite-le. |
| **„Could not load Xtream data. Check the address, port and connection.”** (*Nu s-au putut încărca datele Xtream*) | Verifică adresa serverului exact cum ți-a dat-o furnizorul, cu `http://` sau `https://` și portul (`:8080`), plus utilizatorul și parola. |
| **„Automatic sign-in failed. Choose Xtream Codes to reconnect.”** (*Intrarea automată a eșuat*) | Apasă **Xtream Codes** și intră din nou. |
| **„Unable to open this channel. Check access and connection.”** (*Canalul nu se poate deschide*) | Intră din nou prin **Xtream Codes** și pune **Live stream format** pe **MPEG-TS**; dacă nu ajută, pe **HLS**. |

### Cum o iei de la capăt

* **Resetezi doar dispozitivul Android** (se pierd contul Dinbox și setările din Dinbox TV):
  închide Dinbox și emulatorul, deschide `%LOCALAPPDATA%\DinboxWindows` (Windows + R) și șterge
  dosarul **avd**.
* **Resetezi tot** (descărcarea de 2,2 GB se face din nou): șterge tot dosarul **DinboxWindows**.

### Cum ceri ajutor

Deschide o problemă (*issue*) la
**[github.com/tassadaru/Dinbox-Windows/issues](https://github.com/tassadaru/Dinbox-Windows/issues)**
(ai nevoie de un cont GitHub gratuit) și pune:

1. Fișierele **`startup.log`** și **`emulator.log`**: apasă **Windows + R**, scrie
   `%LOCALAPPDATA%\DinboxWindows`, apasă **Enter** și atașează-le pe amândouă de acolo.
2. Versiunea Dinbox pentru Windows (din titlul versiunii, de exemplu *0.1.0-beta*) și versiunea de
   Windows (*Settings → System → About*).
3. Ce ai făcut și ce mesaj ai văzut (o captură de ecran ajută: **Windows + Shift + S**).

---

## Mic dicționar

* **Emulator:** un program care imită un dispozitiv Android în Windows, ca aplicațiile Android să
  poată rula pe PC.
* **Virtualizare:** o funcție a procesorului de care emulatorul are nevoie ca să meargă repede.
  Uneori e oprită din fabrică.
* **BIOS / UEFI:** ecranul de configurare al PC-ului, care apare înainte să pornească Windows.
* **Xtream Codes:** un mod standard prin care furnizorii TV dau acces la canale; furnizorul îți dă
  o adresă de server, un nume de utilizator și o parolă.
* **SmartScreen:** protecția Windows care avertizează despre programe noi („Windows protected your
  PC”).
