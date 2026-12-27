**Română** · [English](INSTALL.en.md)

# Cum instalezi Dinbox pentru Windows: ghid pas cu pas

**Dinbox pentru Windows** este un singur fișier, `Dinbox.exe`. Deschide pe PC **același portal Dinbox
pe care îl ai pe TV box**, cu același cont, pe tot ecranul. Tastatura ține loc de telecomandă.

Nu ai nevoie de cunoștințe tehnice: fă pașii în ordine. Meniul și mesajele lui Dinbox sunt în engleză;
ghidul le citează exact cum apar și le explică. Portalul în sine arată ca pe TV box.

> **Versiune beta.** Dinbox pentru Windows 0.3 este o versiune de test (cea mai nouă: 0.3.8-beta). Dacă ceva nu merge, vezi
> [Probleme și soluții](#probleme-și-soluții), iar dacă nu te ajută,
> [cere ajutor](#cum-ceri-ajutor).

---

## Înainte să începi

| Ai nevoie de | Cum verifici |
|---|---|
| **Windows 10 sau 11, pe 64 de biți** | *Settings → System → About* (*Setări → Sistem → Despre*): la „System type” scrie *64-bit operating system* |
| **Microsoft Edge WebView2 Runtime** (vine cu Windows 10 și 11) | Nu trebuie să faci nimic: dacă lipsește, Dinbox îți spune la pornire și te duce la pagina de descărcare ([vezi mai jos](#pornirea)) |
| **Internet** | |
| **Contul tău Dinbox** (același ca pe TV box) | |

---

## 1. Descarcă

<!-- download:start -->
1. Apasă aici: **[⬇️ Descarcă Dinbox.exe](https://github.com/tassadaru/Dinbox-Windows/releases/download/v0.3.8b/Dinbox.exe)** (versiunea 0.3.8-beta, cam 57 MB). Descărcarea
   pornește imediat, în dosarul *Downloads* (*Descărcări*).
<!-- download:end -->
2. Dacă linkul nu merge: deschide pagina **[Releases](https://github.com/tassadaru/Dinbox-Windows/releases)**
   și, la cea mai nouă versiune (prima de sus), la **Assets**, apasă pe **`Dinbox.exe`**. Orice versiune ai
   lua, Dinbox se actualizează singur la cea mai nouă.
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

1. Dă dublu clic pe `Dinbox.exe`.
2. Dacă Windows spune **„Windows protected your PC”** (*Windows v-a protejat PC-ul*): apasă **More
   info** (*Mai multe informații*), apoi **Run anyway** (*Rulează oricum*). Se întâmplă o singură dată.
3. Dinbox se deschide **într-o fereastră** cu portalul Dinbox. **Intră cu contul tău Dinbox**, ca pe TV
   box. Data viitoare ești deja conectat.
4. Poate apărea câteva secunde o pagină „Verify you are human” (*Confirmă că ești om*): e protecția
   Cloudflare a site-ului portalului și de obicei trece singură. Dacă îți cere, bifează căsuța. După aceea,
   Dinbox o reface singur, în fundal, la fiecare 30 de minute; nu trebuie să faci nimic.

Pentru tot ecranul apasă **F11** (din nou F11 pentru fereastră). Dinbox pornește mereu în fereastră; ca să
pornească direct pe tot ecranul, adaugă `--fullscreen` la scurtătură. Portalul se mărește cât fereastra; dacă fereastra nu are forma unui televizor (16:9), rămân
benzi negre pe margini.

## 4. Cum folosești Dinbox

Te uiți exact ca pe TV box. Tastatura este telecomanda:

| Tasta | Pe telecomandă |
|---|---|
| Săgețile, **Enter** | Mișcare, OK (ține Enter apăsat pentru „apăsare lungă”) |
| **Esc** sau **Backspace** | Înapoi |
| **0–9** | Numărul canalului |
| **Page Up / Page Down** | Canalul următor / anterior |
| **Space** (bara de spațiu), tasta media Play/Pause | Pauză / continuă |
| **Ctrl+←** / **Ctrl+→**, tastele media de derulare | Derulare înapoi / înainte |
| **F1 F2 F3 F4** | Butoanele roșu, verde, galben, albastru |
| **F6** / **F7** / **F8** (sau tasta Meniu) | Ghid TV / Info / Meniu |
| **Ctrl+F** | Căutare |
| **F11** sau **Alt+Enter** | Tot ecranul / fereastră |
| **F12** | Meniul Dinbox (vezi mai jos) |
| **Ctrl+R** sau **F5** | Reîncarcă portalul |

Merge și mouse-ul: **un clic alege** ce e sub cursor (simpla trecere cu mouse-ul nu mută selecția), iar
**clicul dreapta** și butonul „înapoi” al mouse-ului (dacă îl are) sunt **Înapoi**. Cât rulează un film pe tot ecranul, mișcă
mouse-ul: apare un **✕** în dreapta sus, care te scoate din film (ca **Înapoi**). Cursorul și butonul dispar
după 3 secunde fără mișcare. Volumul îl schimbi din Windows (tastele de
volum ale tastaturii sau pictograma de difuzor).

**Meniul Dinbox (F12)**, cu săgețile și Enter:

* **Full screen** (*Tot ecranul*): pornit / oprit.
* **Player**: cine redă canalele:
  * **Automatic: browser, VLC when needed** (*Automat: browserul, VLC la nevoie*), varianta obișnuită.
    Majoritatea canalelor merg în playerul browserului; cele pe care browserul nu le poate reda trec singure
    pe **VLC**, care e inclus în Dinbox. Prima dată când e nevoie de VLC, pregătirea durează câteva secunde.
  * **Browser player only** (*Doar playerul browserului*).
  * **VLC only** (*Doar VLC*): toate canalele prin VLC. Încearcă-l dacă un canal sacadează sau nu are sunet.
* **Match the screen to the film** (*Potrivește ecranul cu filmul*): cât rulează ceva pe tot ecranul sau în
  fereastra mărită, ecranul trece pe frecvența filmului (de exemplu 23,976 Hz), ca mișcarea să fie fluentă.
  Ecranul se întunecă o clipă la schimbare. Pornit din start.
* **Smooth motion when the screen can't match the film** (*Mișcare fluentă când ecranul nu se potrivește cu
  filmul*): pe un ecran care nu are frecvența filmului (de exemplu un monitor doar de 60 Hz și un film de
  24 de cadre), Dinbox amestecă două cadre la schimbarea lor, ca mișcarea să meargă în ritm egal. Pornit din
  start.
* **Reload Dinbox** (*Reîncarcă Dinbox*).
* **Check for updates** (*Caută actualizări*): Dinbox caută o versiune nouă pe pagina Releases. Oricum caută
  singur la pornire și apoi la fiecare 6 ore; versiunea nouă se descarcă în fundal și se instalează când
  accepți sau când închizi Dinbox.
* **Always the highest video quality** (*Mereu cea mai bună calitate video*): la canalele cu mai multe calități,
  pornește și rămâne la cea mai înaltă. Debifat (din start), Dinbox alege cea mai bună calitate pe care o duce
  conexiunea, măsurată din mers (viteza apare în paranteză).
* **Stats on screen** (*Statistici pe ecran*): un panou mic în colțul imaginii cu playerul, calitatea și
  bitrate-ul, viteza rețelei și conexiunile, cât video e pregătit, cadrele pierdute și ultimele schimbări de
  calitate (panoul clipește galben la o schimbare). Oprit din start.
* **Update automatically** (*Actualizează automat*): pornit din start; debifează-l ca să cauți doar când vrei tu.
* **Open the log folder** (*Deschide dosarul cu jurnalul*): acolo e `dinbox.log`, util când ceri ajutor.
* **About Dinbox for Windows** (*Despre*): versiunea și codul acestui dispozitiv.
* **Exit** (*Ieșire*). Merge și **Alt+F4**.

**Forma imaginii** este „Potrivit” (Fit) din start; alta (mărit, întins, 16:9, 4:3) se alege din setările
portalului, ca pe TV box.

## 5. Actualizări

Dinbox se actualizează singur (de la versiunea 0.2.13-beta):

1. La pornire și apoi la fiecare 6 ore, caută pe pagina **Releases** o versiune mai nouă.
2. Dacă găsește, o descarcă în fundal și o verifică. Nu te deranjează cât te uiți la ceva.
3. Dacă nu rulează nimic, te întreabă: **„Dinbox for Windows … is ready … Update now?”** (*Versiunea nouă e
   gata. Actualizezi acum?*).
   * **Yes** (*Da*): Dinbox se închide și se deschide din nou, actualizat, în câteva secunde.
   * **No** (*Nu*): se actualizează când închizi Dinbox; la pornirea următoare ai versiunea nouă.
4. Dacă `Dinbox.exe` stă într-un dosar protejat (de exemplu *Program Files*), Windows îți cere o dată
   permisiunea (**Yes**).

Din **F12** poți căuta imediat (**Check for updates**) sau poți opri căutarea automată (**Update
automatically**). Versiunea pe care o ai e în **F12 → About**.

## 6. Cum dezinstalezi

1. Închide Dinbox (**Alt+F4**).
2. Șterge `Dinbox.exe` (și comanda rapidă de pe desktop).
3. Apasă **Windows + R**, scrie `%LOCALAPPDATA%` și apasă **Enter**. Șterge dosarul **DinboxWindows**
   (acolo sunt conectarea la portal, setările și jurnalul).

---

## Probleme și soluții

Caută mesajul sau problema pe care o vezi. Mesajele sunt citate exact cum le arată Dinbox (în engleză),
cu traducerea alături.

### Pornirea

| Ce vezi | Ce faci |
|---|---|
| **„Windows protected your PC”** (*Windows v-a protejat PC-ul*) | **More info** → **Run anyway**. `Dinbox.exe` nu e semnat cu un certificat plătit. |
| Antivirusul blochează sau mută `Dinbox.exe` | Adaugă `Dinbox.exe` la excepțiile antivirusului și descarcă-l din nou de pe pagina Releases. |
| **„Dinbox needs Microsoft Edge WebView2 Runtime, which comes with Windows 10 and 11 but is missing here.”** (*Dinbox are nevoie de WebView2 Runtime, care lipsește*) | Apasă **Yes**: se deschide pagina Microsoft. Descarcă **Evergreen Bootstrapper**, instalează-l, apoi pornește Dinbox din nou. |
| **„Dinbox couldn't open its window (Microsoft Edge WebView2).”** (*Dinbox nu și-a putut deschide fereastra*) | Repornește PC-ul. Dacă tot apare, instalează din nou WebView2 Runtime ca mai sus și [cere ajutor](#cum-ceri-ajutor) cu `dinbox.log`. |
| **„Dinbox couldn't prepare its files in …”** (*Dinbox nu și-a putut pregăti fișierele*) | Discul C: e plin sau un antivirus blochează dosarul `%LOCALAPPDATA%\DinboxWindows`. Fă loc pe disc sau adaugă dosarul la excepții. |
| Dublu clic pe `Dinbox.exe` nu deschide nimic nou | Dinbox e deja deschis: fereastra lui vine în față. Dacă nu o vezi, caută **Dinbox** în bara de activități. |

### Portalul

| Ce vezi | Ce faci |
|---|---|
| Pagina **„Dinbox nu se poate conecta / Dinbox can't connect to the portal”** | Verifică internetul. Dinbox reîncearcă singur la 15 secunde; poți apăsa și **Reîncearcă / Retry**. |
| Ecran negru sau portalul s-a blocat | Apasă **Ctrl+R** (reîncarcă). Dacă nu ajută: **Alt+F4** și pornește Dinbox din nou. |
| O pagină cere să confirmi că **ești om** | De obicei trece singură în câteva secunde; dacă nu, bifează căsuța. E protecția Cloudflare a site-ului portalului. Dacă cere asta în timp ce te uiți, pagina apare peste portal până treci de ea. |
| Pagina de verificare („Verify you are human”) se reîncarcă singură înainte să apuci să bifezi | Folosește **Dinbox 0.2.1-beta** sau mai nou (0.2.0 avea această problemă). Dacă tot se întâmplă: închide Dinbox, șterge dosarul `%LOCALAPPDATA%\DinboxWindows\WebView2` și pornește din nou. |
| Portalul cere din nou contul la fiecare pornire | Antivirusul sau un program de curățare șterge `%LOCALAPPDATA%\DinboxWindows\WebView2`. Adaugă dosarul la excepții. |
| Portalul spune că ai prea multe dispozitive | Pentru portal, PC-ul este un **dispozitiv nou** (model *Windows PC*). Scoate un dispozitiv vechi din contul tău Dinbox sau întreabă furnizorul. Codul dispozitivului e în **F12 → About**. |
| Tastele nu răspund | Dă un clic în fereastra Dinbox (fereastra trebuie să fie activă). |
| Portalul cere din nou contul după ce ai mutat dosarul `DinboxWindows` pe alt PC sau în alt cont Windows | E normal: setările salvate ale portalului sunt criptate pentru utilizatorul Windows care le-a salvat și nu se pot citi în altă parte. Intră din nou în cont. |
| **„Dinbox nu se poate conecta”**, deși internetul merge în browser, iar rețeaua ta are doar IPv6 | Dinbox folosește doar IPv4. Închide Dinbox, deschide `%LOCALAPPDATA%\DinboxWindows\settings.txt` în Notepad, adaugă rândul `ipv4only=0`, salvează și pornește Dinbox din nou. |

### Canalele

| Ce vezi | Ce faci |
|---|---|
| Un canal rămâne negru sau dă eroare | Dinbox încearcă singur și VLC. Dacă tot nu merge: **F12 → Player → VLC only**, apoi deschide canalul din nou. Dacă merge pe TV box, dar nu în Dinbox, [cere ajutor](#cum-ceri-ajutor) cu `dinbox.log` și numele canalului. |
| Imagine fără sunet sau sunet fără imagine | **F12 → Player → VLC only**. |
| „The authorization key has expired and needs to be refreshed” (la circa 30 de minute) | Folosește **Dinbox 0.2.11-beta** sau mai nou: trece singur verificarea Cloudflare în fundal. |
| Timpul filmului se oprește la 00:00:15 și bara arată filmul terminat | Folosește **Dinbox 0.2.10-beta** sau mai nou. |
| Imaginea sacadează (mișcarea nu e fluentă) | Folosește **Dinbox 0.2.7-beta** sau mai nou, pe tot ecranul (**F11**) sau cu fereastra mărită: ecranul trece pe frecvența filmului (de exemplu 23,976 Hz), dacă o oferă. Verifică în **F12** că **Match the screen to the film** e bifat. Pe un monitor fără 23/24 Hz, folosește **Dinbox 0.2.10-beta** sau mai nou (*Smooth motion*) sau mută fereastra pe televizor. |
| Imaginea e turtită sau tăiată | Dinbox pornește cu forma „Potrivit” (Fit). Altă formă se alege din setările portalului (potrivit / mărit / întins / 16:9 / 4:3). |
| Portalul e mic, într-un colț al ferestrei | Folosește **Dinbox 0.2.2-beta** sau mai nou: portalul se mărește cu fereastra. Benzile negre de pe margini sunt normale când fereastra nu are forma 16:9. |
| Un canal 4K sacadează sau pierde cadre | Folosește **Dinbox 0.2.12-beta** sau mai nou: mișcarea fluentă se oprește singură pentru canalele cu care playerul nu ține pasul. Dacă tot sacadează, [cere ajutor](#cum-ceri-ajutor) cu `dinbox.log` (notează cadrele pierdute) și numele canalului. |
| Un canal 4K se oprește din când în când câteva secunde (mai ales printr-un VPN) | Folosește **Dinbox 0.3.5-beta** sau mai nou: aduce video pe mai multe conexiuni deodată. Dacă tot se oprește, [cere ajutor](#cum-ceri-ajutor) cu `dinbox.log`: liniile `relay: slow` arată cât de repede vine video. |
| Sunetul e prea încet | Volumul Windows (tastele de volum sau pictograma de difuzor). |

### Actualizările

| Ce vezi | Ce faci |
|---|---|
| **„Dinbox couldn't check for updates.”** (*Dinbox n-a putut căuta actualizări*) | Verifică internetul și încearcă mai târziu din **F12 → Check for updates**. Dinbox merge mai departe ca înainte. |
| **„Dinbox couldn't update itself in …”** (*Dinbox nu s-a putut actualiza în dosarul …*) | Dosarul nu se poate scrie (sau ai refuzat permisiunea). Mesajul arată unde e versiunea nouă descărcată: copiaz-o peste vechiul `Dinbox.exe`, sau mută `Dinbox.exe` într-un dosar al tău (de exemplu `Documents\Dinbox`). |
| Nu apare nicio actualizare, deși pe Releases e o versiune nouă | **F12 → Check for updates**. Actualizarea automată merge de la 0.2.13-beta; dintr-o versiune mai veche, descarcă `Dinbox.exe` de pe Releases o singură dată. |

### Cum o iei de la capăt

Închide Dinbox, apasă **Windows + R**, scrie `%LOCALAPPDATA%\DinboxWindows`, apasă **Enter** și șterge tot
ce e în dosar. La pornire Dinbox e ca nou: intri din nou cu contul și, pentru portal, PC-ul va fi un
dispozitiv nou.

### Cum ceri ajutor

Deschide o problemă (*issue*) la
**[github.com/tassadaru/Dinbox-Windows/issues](https://github.com/tassadaru/Dinbox-Windows/issues)**
(ai nevoie de un cont GitHub gratuit) și pune:

1. Fișierul **`dinbox.log`** (și `dinbox.old.log`, dacă există): **F12 → Open the log folder**, sau
   **Windows + R**, scrie `%LOCALAPPDATA%\DinboxWindows`, apasă **Enter** și atașează-le de acolo.
2. Versiunea Dinbox pentru Windows (**F12 → About**, de exemplu *0.2.13-beta*) și versiunea de Windows
   (*Settings → System → About*).
3. Ce ai făcut, ce canal și ce mesaj ai văzut (o captură de ecran ajută: **Windows + Shift + S**).

---

## Mic dicționar

* **Portal:** pagina Dinbox cu canalele, ghidul și setările; e aceeași pe TV box și pe PC.
* **WebView2:** motorul de browser al lui Microsoft Edge, inclus în Windows. Dinbox îl folosește ca să
  afișeze portalul.
* **VLC:** un player video cunoscut, inclus în Dinbox pentru canalele pe care browserul nu le poate reda.
* **SmartScreen:** protecția Windows care avertizează despre programe noi („Windows protected your PC”).
