**Română** · [English](README.en.md)

# Dinbox pentru Windows

<!-- download:start -->
### ⬇️ [Descarcă Dinbox pentru Windows](https://github.com/tassadaru/Dinbox-Windows/releases/download/v0.3.5b/Dinbox.exe)

Un clic și descărcarea pornește: `Dinbox.exe`, versiunea 0.3.5-beta, cam 57 MB, nimic de instalat. Apoi
urmează [ghidul pas cu pas](INSTALL.md). Dinbox se actualizează singur de acolo încolo.
<!-- download:end -->

**Instalare și probleme:** [Română](INSTALL.md) · [English](INSTALL.en.md)  
**Ce e nou:** [istoricul versiunilor](#istoricul-versiunilor)

Un singur fișier, `Dinbox.exe`, ca să te uiți la Dinbox pe un PC cu Windows: **același portal Dinbox și
același cont ca pe TV box**, pe tot ecranul PC-ului. Nu mai instalezi nimic: nici emulator Android, nici VLC.

## Cum funcționează

* `Dinbox.exe` deschide portalul Dinbox în **Microsoft Edge WebView2**, motorul de browser care vine cu
  Windows 10 și 11, cum l-ar deschide orice browser (vezi [Siguranță](#siguranță-și-protecția-site-ului-portalului)).
* Pentru portal, `Dinbox.exe` joacă rolul TV box-ului Android: îi dă paginii aceeași interfață `AndroidApp`
  pe care o are aplicația Android (datele dispozitivului, setări, video, forma imaginii, pistele de sunet și
  subtitrare, tastele telecomenzii), așa că portalul se poartă ca pe TV box.
* Imaginea rulează **sub meniurile portalului**, ca pe TV box:
  * **playerul browserului** pentru majoritatea canalelor: hls.js pentru HLS, mpegts.js pentru MPEG-TS,
    browserul însuși pentru rest;
  * **VLC 3, inclus**, pentru ce nu poate reda browserul (MPEG-2, AC-3, UDP...). Dinbox trece singur pe VLC
    și ține minte asta pentru acel canal până închizi Dinbox. Imaginile VLC ajung în pagină prin memorie
    partajată, așa că meniurile portalului se văd în continuare deasupra.
  * **F12 → Player** alege: *Automatic* (obișnuit), *Browser player only* (doar browserul) sau *VLC only*
    (doar VLC). Setarea de player din portal (ExoPlayer / VLC) face același lucru.
* Portalul este o pagină fixă de 1280×720, pe care TV box-ul o mărește cât ecranul. Dinbox face la fel:
  **mărește portalul cât fereastra** (normală, mărită sau pe tot ecranul), cu benzi negre dacă fereastra nu
  are forma 16:9. `scale=0` în `settings.txt` oprește asta.
* **Filme fluente, ca pe un TV box:** cât rulează ceva pe tot ecranul sau în fereastra mărită, Dinbox trece
  ecranul pe frecvența filmului, dacă ecranul o are (23,976 Hz pentru majoritatea filmelor, 50 Hz pentru
  canalele de 25 de cadre pe secundă), ca fiecare cadru să stea pe ecran la fel de mult, apoi o pune înapoi.
  Pe un ecran care nu o are (un monitor doar de 60 Hz), **mișcarea fluentă** (*smooth motion*) desenează
  filmul chiar Dinbox și amestecă două cadre acolo unde se schimbă, așa că mișcarea merge tot în ritm egal;
  se dă la o parte pentru un canal cu care playerul nu ține pasul (unele 4K). Amândouă se pot opri din F12.
* **Protecția site-ului portalului:** portalul stă în spatele Cloudflare, care lasă un browser să treacă
  30 de minute după verificarea „Verify you are human”. Când expiră, Dinbox trece verificarea din nou în
  fundal și retrimite apelurile respinse ale portalului, ca portalul să nu se oprească cu „The authorization
  key has expired”.
* **Se actualizează singur** din versiunile publicate ale acestui proiect (vezi [Actualizări](#actualizări)).
* **Tastatura e telecomanda** (vezi tabelul de mai jos). Cu mouse-ul, un clic alege, rotița derulează partea de sub cursor și clicul dreapta
  înseamnă Înapoi (simpla trecere cu mouse-ul nu mută selecția; `mousehover=1` în `settings.txt` o aduce
  înapoi), iar cât un film umple ecranul, mișcarea mouse-ului arată un ✕ care e tot Înapoi.

## Descărcare

<!-- download:start -->
**[⬇️ Descarcă Dinbox.exe](https://github.com/tassadaru/Dinbox-Windows/releases/download/v0.3.5b/Dinbox.exe)** (versiunea 0.3.5-beta, cam 57 MB) sau alege o versiune de pe pagina
**[Releases](https://github.com/tassadaru/Dinbox-Windows/releases)**.
<!-- download:end -->
Ghidul pas cu pas e în [română](INSTALL.md) și [engleză](INSTALL.en.md).
Versiunile marcate **Pre-release** sunt de test. Dacă ceva nu merge, deschide o
[problemă (issue)](https://github.com/tassadaru/Dinbox-Windows/issues) și atașează
`%LOCALAPPDATA%\DinboxWindows\dinbox.log`.
Fișierul nu e semnat, așa că Windows poate spune *„Windows protected your PC”*: apasă **More info**, apoi
**Run anyway**.

### Actualizări

Dinbox se actualizează singur din aceste versiuni (de la 0.2.13-beta încolo). Caută la 20 de secunde după
pornire și apoi la fiecare 6 ore. O versiune mai nouă se descarcă în fundal și se verifică (mărime, SHA-256,
numele produsului). Dacă nu rulează nimic, Dinbox te întreabă dacă vrei să repornească acum în ea; altfel,
sau dacă spui nu, se instalează când închizi Dinbox. **F12 → Check for updates** caută imediat;
**F12 → Update automatically** oprește căutarea automată. Dacă `Dinbox.exe` stă într-un dosar care cere
drepturi de administrator, Windows cere o dată permisiunea.

## Istoricul versiunilor

De la cea mai nouă la cea mai veche. Fiecare versiune conține tot ce au cele de sub ea. Detalii pentru
fiecare versiune de test: [CHANGELOG.md](CHANGELOG.md).

<a name="v0.3.5"></a>
### 0.3.5-beta (cea mai nouă): 4K fluid și printr-un VPN

* **Canalele 4K nu se mai opresc.** Bucățile de video vin acum în părți, pe până la 6 conexiuni deodată, ca la
  un test de viteză. Printr-un VPN, o singură conexiune ducea doar câțiva Mbit/s, prea puțin pentru 4K, iar
  imaginea se oprea câteva secunde. Releul se conectează direct la serverul video, tot doar prin IPv4.
* **4K pornește fără cadre pierdute:** mișcarea fluentă nu mai pornește pentru imagini 4K.

<a name="v0.3.3"></a>
### 0.3.3-beta: rotița mouse-ului derulează titlurile

* **Rotița derulează partea de sub cursor.** La filme (VOD), rotița schimba doar selecția din meniul din
  stânga, chiar cu mouse-ul deasupra titlurilor. Acum derulează titlurile (sau orice parte e sub cursor).

<a name="v0.3.2"></a>
### 0.3.2-beta: date criptate, doar IPv4, actualizarea se vede

* **Datele salvate sunt criptate** cu protecția datelor din Windows (DPAPI), pentru utilizatorul tău de
  Windows: contul și parola salvate de portal nu se pot citi dintr-o copie a dosarului, pe alt PC sau de alt
  utilizator. Fișierul vechi, necriptat, e mutat o dată și apoi șters.
* **Doar IPv4.** Peste IPv6, Dinbox avea uneori probleme mari. Acum totul (portalul, verificarea Cloudflare,
  fluxurile, actualizările, VLC) merge doar prin IPv4.
* **Actualizarea se vede de la început:** o notă apare imediat ce e găsită o versiune nouă, iar o descărcare
  întreruptă continuă de unde a rămas.

<a name="v0.3.1"></a>
### 0.3.1-beta: numele și versiunea sub ID, actualizarea nu mai trece neobservată

* **„Dinbox for Windows” și versiunea** apar pe ecranul de start, sub numărul contului.
* **Actualizarea se vede și când pornește direct un canal:** o notă peste imagine, iar întrebarea vine când te
  oprești din privit.

<a name="v0.3.0"></a>
### 0.3.0-beta: prima versiune publică a noului Dinbox pentru Windows

* **Portalul Dinbox direct într-o fereastră Windows** (Microsoft Edge WebView2), fără emulator Android, cu
  același cont ca pe TV box. Înlocuiește 0.1.0-beta.
* **Playerul browserului** pentru majoritatea canalelor și **VLC inclus** pentru restul, ales singur.
* **Mișcare fluentă:** ecranul trece pe frecvența filmului când o are; pe un monitor doar de 60 Hz, Dinbox
  amestecă cadrele ca mișcarea să meargă în ritm egal. Decodare video pe placa video.
* **Fără „The authorization key has expired”:** verificarea Cloudflare se reface singură în fundal.
* **Filmele reiau de unde ai rămas;** ceasul și bara filmului merg până la capăt.
* **Mouse:** clic = alege, clic dreapta = Înapoi, ✕ peste film = Înapoi. Tastatura e telecomanda.
* **Se actualizează singur** din pagina Releases.

### 0.1.0-beta: prima versiune (cu emulator Android)

* Dinbox rula într-un emulator Android pe Windows. Înlocuită de 0.3.0-beta.

## Ce îți trebuie

* Windows 10 sau 11, pe 64 de biți, cu .NET Framework 4.8 (inclus).
* Microsoft Edge WebView2 Runtime (inclus în Windows 10 și 11; dacă lipsește, Dinbox îți spune și deschide
  pagina de descărcare a Microsoft).
* Contul tău Dinbox și internet.

## Taste

| Tasta | Pe telecomandă |
| --- | --- |
| Săgețile, **Enter** | Mișcare, OK (ține Enter apăsat pentru apăsare lungă) |
| **Esc** sau **Backspace** | Înapoi |
| **0–9** | Numărul canalului |
| **Page Up / Page Down** | Canal + / − |
| **Space**, tasta media Play/Pause | Pauză / continuă |
| **Ctrl+←** / **Ctrl+→**, tastele media de derulare | Derulare înapoi / înainte |
| Tastele media Stop, Next, Previous | Stop, următorul, anteriorul |
| **F1 F2 F3 F4** | Roșu, verde, galben, albastru |
| **F6** / **F7** / **F8** (sau tasta Meniu) | Ghid TV / Info / Meniu |
| **Ctrl+F** | Căutare |
| **F11** sau **Alt+Enter** | Tot ecranul / fereastră |
| **F12** | Meniul Dinbox: tot ecranul, player, potrivirea ecranului, mișcare fluentă, reîncărcare, actualizări, dosarul jurnalului, despre, ieșire |
| **Ctrl+R** sau **F5** | Reîncarcă portalul |

## Linie de comandă

| Comanda | Ce face |
| --- | --- |
| `Dinbox.exe` | Deschide Dinbox (pe tot ecranul, dacă nu l-ai lăsat ultima dată în fereastră) |
| `Dinbox.exe --windowed` | Deschide în fereastră |
| `Dinbox.exe --player auto` / `web` / `vlc` | Alege playerul (se ține minte) |
| `Dinbox.exe --debug` | Unelte de dezvoltator (Ctrl+Shift+I), o copie a scripturilor portalului în `portal-dump`, jurnal mai detaliat |
| `Dinbox.exe --portal <adresă>` | Deschide altă adresă de portal (pentru teste) |
| `Dinbox.exe --install-update <exe> <pid>` | Folosită de actualizare: versiunea nouă îl înlocuiește pe `<exe>` după ce procesul `<pid>` s-a închis |

## Unde se păstrează lucrurile

Toate în `%LOCALAPPDATA%\DinboxWindows`:

* `WebView2\`: conectarea la portal și datele lui (ca un profil de browser).
* `settings.txt`: tot ecranul, playerul, volumul, potrivirea ecranului cu filmul (`matchrate`), mișcarea
  fluentă (`smoothmotion`), actualizarea automată (`autoupdate`), doar IPv4 (`ipv4only`), mărimea paginii portalului (`viewport`) și
  identitatea de dispozitiv a acestui PC pentru portal (`device.id`, `device.serial`, `device.mac`).
  Identitatea e generată la întâmplare la prima pornire și apoi păstrată, ca portalul să vadă mereu același
  dispozitiv; adresa MAC reală a PC-ului nu e trimisă niciodată.
* `update\`: o actualizare descărcată, până se instalează.
* `portal-settings.dat`: ce salvează portalul pe „box” (SettingsSet/SettingsGet: contul și parola, când le
  ține minte, și preferințele), **criptat** cu protecția datelor din Windows (DPAPI) pentru utilizatorul tău de
  Windows. Nu se poate citi dintr-o copie a dosarului, pe alt PC sau de alt utilizator Windows. Fișierul vechi,
  necriptat, `portal-settings.json` (până la 0.3.1) e mutat în el o dată, apoi suprascris și șters.
* `dinbox.log` (și `dinbox.old.log`): ce s-a întâmplat, pentru depanare. Nu conține niciodată setările
  salvate ale portalului (cont, parolă) sau codurile de acces ale fluxurilor, așa că îl poți atașa liniștit la
  o problemă.
* `memory.csv`: memoria folosită, la fiecare 15 secunde (Dinbox.exe cu VLC, procesele browserului, memoria
  JavaScript și DOM ale paginii portalului, poziția și bufferul playerului, cadrele pierdute), ca să se vadă
  scurgerile de memorie.
* `webview2-…\`, `vlc-3.0.24-…\`: părți despachetate din `Dinbox.exe` la prima folosire.
* `THIRD-PARTY-NOTICES.txt`: licențele programelor incluse.

Dacă ștergi dosarul, Dinbox e ca nou (intri din nou în portal).

## Siguranță și protecția site-ului portalului

* **Doar IPv4.** Peste IPv6, Dinbox are uneori probleme (de exemplu, protecția site-ului portalului leagă
  verificarea de adresa pe care a văzut-o). Browserul, releul și actualizările trec printr-un mic proxy pe
  `127.0.0.1`, care caută doar adrese IPv4 și se conectează doar prin IPv4; HTTPS trece prin el tot criptat.
  VLC primește `--ipv4`. Dacă rețeaua ta are doar IPv6, `ipv4only=0` în `settings.txt` oprește asta.
* Browserul nu ține minte ce scrii în formulare și nici parole (completarea automată e oprită); ce rămăsese de
  la versiuni mai vechi se șterge o dată.
* Fereastra Dinbox este un Edge WebView2 obișnuit, cu verificările de securitate pornite, și păstrează
  identitatea reală a browserului. Portalul află că rulează pe „TV box-ul Android” de la Dinbox (din
  `Device.deviceKind`), nu dintr-un user agent schimbat. Paginilor trimise de un server cu stare de eroare,
  cum e verificarea „Verify you are human” a unui site (HTTP 403), Dinbox nu le adaugă nimic.
* Serverele video trimit fluxurile fără antetele de care au nevoie browserele ca o pagină să citească video
  de pe alt site (aplicația Android nu are nevoie de ele). Playerul browserului le citește printr-un mic
  releu din `Dinbox.exe`, doar pe `127.0.0.1` și cu o cheie aleatorie, care adaugă acele antete. VLC citește
  fluxurile direct. Toate cererile pleacă cu identitatea browserului.
* În fereastra Dinbox se deschide doar domeniul portalului: legăturile spre altceva se deschid în browserul
  tău obișnuit. Dinbox are profilul lui de browser, separat de cel din Edge.
* Verificarea Cloudflare se reface într-o a doua fereastră de browser, ascunsă, cu același profil, care
  deschide doar verificarea de funcționare a serverului portalului (fără conectare); dacă vreodată
  Cloudflare cere un clic, fereastra aceea vine în față.
* Actualizările vin doar din versiunile publicate pe GitHub ale acestui proiect, prin HTTPS, și sunt
  verificate după mărimea și SHA-256 publicate cu versiunea, înainte să fie înlocuit ceva.

## Construire

Pe Windows 10 sau 11: rulează `build.bat` (sau `.\build.ps1`). Folosește compilatorul C# care vine cu
Windows și descarcă, fiecare verificat după un checksum fixat, WebView2 SDK (nuget.org), hls.js și
mpegts.js (npmjs.com) și VLC 3 (VideoLAN). Rezultatul este `build\Dinbox.exe`.

Fluxul de lucru GitHub construiește la fiecare push și rulează testul automat (`tests\selftest.ps1`):
`Dinbox.exe` adevărat redă fluxuri de test (HLS, MPEG-TS, MPEG-2, SD pe ecran lat) de pe un server fără
antete pentru alte site-uri, printr-o pagină de test care îl apelează cum o face portalul; verifică și că
o pagină de verificare 403 rămâne neatinsă, că verificarea Cloudflare trece în fereastra din fundal,
mișcarea fluentă și actualizarea (găsirea, descărcarea, verificarea și instalarea unei versiuni de test).
Capturile de ecran rămân la rulare. `tests/page_test.py` testează partea din pagină (`web/shim.js`) în
Google Chrome, pe orice sistem.

Un tag `vX.Y.Z` (sau o versiune publicată pe GitHub) construiește versiunea și îi atașează `Dinbox.exe` și
`dinbox-update.json` (versiune, SHA-256, mărime), pe care îl citesc copiile instalate ca să se actualizeze.
Versiunea vine din tag (`v0.3b` înseamnă 0.3.0-beta) și e oferită doar copiilor cu o versiune mai mică, așa că
fiecare versiune nouă trebuie să aibă un tag mai mare decât cea dinainte.

## Mulțumiri și licențe

Proiectul a pornit de la [r0gu3ptm/Dinbox-Windows](https://github.com/r0gu3ptm/Dinbox-Windows), folosit cu
permisiunea autorului. De la 0.2.0 este o construcție nouă (portalul în WebView2) și nu mai conține acel
cod; mulțumiri lui r0gu3ptm pentru început.

Incluse: Microsoft Edge WebView2 SDK (BSD 3-Clause), hls.js și mpegts.js (Apache 2.0), VLC 3 (LGPL/GPL).
Detalii: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
