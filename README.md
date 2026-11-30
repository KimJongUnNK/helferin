<p align="center"><img src="Resources/Logo/logo-256.png" width="160" alt="Helferlein-Logo: zwei papierweiße Hände auf orangem Grund"></p>

<h1 align="center">Helferlein</h1>
<p align="center"><b>Dein lokaler Sprach-Assistent für Mac und Windows.</b><br>Er fragt beim Login, ob du Hilfe brauchst, öffnet <b>jedes Programm</b> auf deinem Rechner, schreibt Briefe, Tabellen, PDFs und Präsentationen und sucht im Internet. Alles läuft lokal, nichts geht in eine Cloud.</p>

---

## Neu in 1.2: jedes Programm, Windows, schnellstes Modell

- **Jedes Programm öffnen.** Nicht mehr nur die ArtCraft-Familie: *„Öffne Spotify“*, *„Mach den Rechner auf“*, *„Starte Photoshop 2025“*, *„Kannst du Steam starten?“*. Helferlein liest alle installierten Programme ein (auf dem Mac auch System-Apps mit deutschen Namen, auf Windows Startmenü, Store-Apps und Registry) und findet sie auch bei Tippfehlern der Spracherkennung (*„Spotifei“*, *„Record Box“*).
- **Schnellweg ohne KI.** Eindeutige Öffnen-Befehle erkennt Helferlein selbst und öffnet sofort, ohne auf das Sprachmodell zu warten. Nur unklare Sätze gehen an die KI.
- **Leichtestes Modell als Standard:** `qwen2.5:0.5b` (0,4 GB statt 4,7 GB). Antwortet in Bruchteilen einer Sekunde, läuft auch auf 8 GB RAM. Wer schönere Briefe will, lädt in den Einstellungen ein größeres Modell. Wer bisher den alten Standard (7b) hatte, wird einmalig umgestellt; selbst gewählte Modelle bleiben.
- **Windows-Version.** Gleiches Helferlein für Windows 10/11: Tray-Icon, Chat, Stimme, **Strg Strg** statt ⌘⌘, Dokumente, Einstellungen.

## Download Mac (ohne Terminal)

1. Unter **[Releases](../../releases/latest)** die Datei **Helferlein.dmg** laden.
2. Öffnen und Helferlein auf **Programme** ziehen.
3. Helferlein starten. Beim ersten Mal sagt macOS, dass die App „nicht überprüft“ werden kann. Dann: **Systemeinstellungen › Datenschutz & Sicherheit › „Dennoch öffnen“**.
4. Helferlein bereitet sich einmalig selbst vor: Es lädt das KI-Programm Ollama und das Sprachmodell (0,4 GB) und findet deine Programme. Danach geht es ohne Internet.

**Voraussetzungen:** Mac mit Apple-Chip (M1 oder neuer), macOS 13 oder neuer, 8 GB RAM reichen.

## Download Windows

1. Unter **[Releases](../../releases/latest)** die Datei **Helferlein-Windows-x64.zip** laden und entpacken.
2. Den Ordner *Helferlein* dorthin legen, wo er bleiben soll (z. B. *Dokumente*), und **Helferlein.exe** starten. Bei „Der Computer wurde durch Windows geschützt“: *Weitere Informationen › Trotzdem ausführen*.
3. Helferlein installiert Ollama still für deinen Benutzer (kein Admin), lädt das Modell (0,4 GB) und liest deine Programme ein.
4. Vorname und Stil wählen. Ab dann sitzt er unten rechts im Tray und startet beim Anmelden.

**Voraussetzungen:** Windows 10 oder 11 (64 Bit), 8 GB RAM. Für Sprache: deutsche Spracherkennung (*Einstellungen › Zeit und Sprache › Sprache › Deutsch › Spracherkennung*). Ohne sie geht Tippen.

| | Mac | Windows |
|---|---|---|
| Jedes Programm öffnen | ✅ Programme, Dienstprogramme, System-Apps, Steam | ✅ Startmenü, Store-Apps, Registry (App Paths), Windows-Werkzeuge |
| Schnellweg ohne KI | ✅ | ✅ |
| Zuhören per Tastatur | ⌘ ⌘ | Strg Strg |
| Briefe, Tabellen, PDFs, Präsentationen | ✅ | ✅ (öffnet im Standardprogramm, z. B. Word/Excel) |
| Rechtschreibkorrektur von Word-Dateien | ✅ | – |
| ArtCraft-Namen (Word = WordCraft …) | ✅ | ✅ wenn installiert, sonst Microsoft Office |

## So fühlt es sich an

1. **Einloggen.** Rechts oben unter der Menüleiste geht ein Fenster auf, und Helferlein fragt: *„Brauchst du heute Hilfe?“*
2. **Reden oder tippen.** Mit **Enter** wird er still und du schreibst. Mit **„Sprechen“** oder **⌘⌘** redest du wieder.
3. **Er erledigt es.** *„Öffne Spotify“* öffnet sofort Spotify, egal welches Programm. Brief in **Word**, Tabelle in **Excel**, Folien in **PowerPoint**, PDF in **PDF Acrobat**, Suche in **Brave**.
4. **Stille?** Nach 7 Sekunden fragt er: *„\<Vorname\>, hörst du mich?“* Bleibt es still, wartet er oben in der Menüleiste.

## Einrichtung beim ersten Start

| Schritt       | Auswahl |
|---------------|---------|
| **Vorname**   | So spricht er dich an. |
| **Wofür**     | Briefe & Formulare, Arbeit, Schule & Studium, Verein, Privates & Hobby, Einkaufen & Rezepte, oder in eigenen Worten. |
| **Programme** | Die ganze ArtCraft-Familie (siehe unten) und das Internet. Installierte Programme sind vorausgewählt. Was du abwählst, fasst er nicht an. Alle anderen Programme öffnet er sowieso. |
| **Stil**      | 😊 **Casual** · 🧘 **Ruhig & genau** · 😄 **Witzig** · 😈 **Ehrenlos** (frech, roastet liebevoll; Dokumente bleiben seriös). Jeden Stil kannst du mit 🔊 probehören. |

## Jedes Programm öffnen

Sag oder schreib, was du willst. So erkennt Helferlein es:

| Du sagst | Was passiert |
|---|---|
| *„Öffne Spotify“*, *„Starte Discord“*, *„Mach mal den Rechner auf“*, *„Kannst du Steam starten?“* | **Schnellweg:** sofort geöffnet, ohne KI (unter 0,1 s) |
| *„Öffne orf punkt at“* | Webseite direkt im Browser |
| *„Ich will Musik hören, mach mir das Ding auf“* | KI versteht's und öffnet das Programm |
| *„Öffne meinen Brief an die Gemeinde“* | sucht die **Datei** und öffnet sie |
| *„Starte Fortnite“* (nicht installiert) | sagt ehrlich, dass es das Programm nicht gibt |

Er findet Programme auch über Spitznamen (*Taschenrechner*, *Einstellungen*, *VS Code*, *Explorer* auf dem Mac = Finder, *Finder* auf Windows = Explorer), deutsche und englische Namen und Tippfehler der Spracherkennung. Neu installierte Programme findet er automatisch. Die Erkennung ist auf Mac und Windows identisch und wird mit denselben Testfällen geprüft ([`Tests/Fixtures`](Tests/Fixtures)).

## Die Programme: ArtCraft-Familie

Helferlein nennt die kostenlosen Open-Source-Apps von [ArtCraft](https://github.com/storytold) so, wie man sie kennt:

| Helferlein sagt | App | Was er damit macht |
|---|---|---|
| **Word** | WordCraft | Briefe, Listen, Texte **erstellen**, Rechtschreibung **korrigieren**, öffnen |
| **Excel** | GridCraft | Tabellen **erstellen** (Haushaltsbuch, Listen mit Summen), öffnen |
| **PowerPoint** | DeckCraft | Präsentationen **erstellen**, öffnen |
| **PDF Acrobat** | PdfCraft | PDFs **erstellen**, öffnen |
| **Photoshop** | PhotoCraft | starten, Bilder öffnen |
| **Lightroom** | LightCraft | starten, RAW-Fotos öffnen |
| **Illustrator** | VectorCraft | starten, SVG/AI öffnen |
| **InDesign** | DesignCraft | starten, Layouts öffnen |
| **Premiere** | FilmCraft | starten, Videos öffnen |
| **After Effects** | EffectCraft | starten |
| **Pro Tools** | SoundCraft | starten, Audio öffnen |
| **AutoCAD** | CADCraft | starten, DWG/DXF öffnen |
| **Figma** | FigCraft | starten |
| **Internet** | Brave Browser | suchen (Brave Search), Webseiten öffnen |

Am einfachsten installierst du alles über den [ArtCraft Launcher](https://github.com/storytold/craft-launcher). Manche Apps (z. B. DeckCraft bei .pptx) nehmen Dateien nur über ihren eigenen „Öffnen“-Dialog an. Dann öffnet Helferlein die Datei darüber. Dafür braucht er einmalig die Erlaubnis **Bedienungshilfen** (Zahnrad › „Dateien automatisch öffnen“).

## Word auf Deutsch (WordCraft mit deutscher Rechtschreibprüfung)

WordCraft prüft von sich aus Englisch, Polnisch, Portugiesisch, Italienisch, Kroatisch, Türkisch, Russisch und Tschechisch, aber kein Deutsch. Deutscher Text ohne Sprachangabe wird deshalb als **US-Englisch** rot markiert. Das **Deutsch-Paket** behebt das:

- Es fügt Deutsch als echte Prüfsprache ein, mit Komposita („Haustürschlüssel“) und Vorschlägen („Gebutstag“ → „Geburtstag“).
- Es lädt die deutschen Wörterbücher (Österreich, Deutschland, Schweiz; igerman98) nach `~/Library/Spelling`.
- WordCraft startet danach auf Deutsch, und neue Dokumente sind Deutsch.

**Installieren:** In Helferlein **Zahnrad › „Word auf Deutsch“ › Installieren**, oder im Terminal:

```bash
~/helferlein/extras/wordcraft-deutsch/install.sh            # installieren / nach WordCraft-Update erneut
~/helferlein/extras/wordcraft-deutsch/install.sh --restore  # Original zurück
```

Das Skript nimmt die fertig gebaute Version aus den Releases. Ist keine erreichbar, baut es WordCraft selbst aus dem Quellcode (Rust wird dann nur für deinen Benutzer installiert). Den Patch selbst findest du unter [`extras/wordcraft-deutsch/wordcraft-deutsch.patch`](extras/wordcraft-deutsch/wordcraft-deutsch.patch).

Zusätzlich kann Helferlein jedes Word-Dokument mit der deutschen Rechtschreibprüfung von macOS korrigieren. Sag einfach *„Korrigier meinen Brief“*. Er speichert dann eine korrigierte Kopie und zeigt dir jede Änderung.

## ⌘ zweimal drücken

In **jedem Programm**: zweimal kurz die Befehlstaste **⌘** drücken. Helferlein springt auf, sagt „Ja?“ und hört zu. Beim ersten Start fragt macOS einmal nach der Erlaubnis **Bedienungshilfen**, die braucht das. Ohne sie geht ⌘⌘ nur, wenn Helferlein vorne ist. Ein- und ausschalten kannst du das unter Einstellungen › Zuhören & Mikrofon.

## Einstellungen

Das Zahnrad im Fenster (oder ein Rechtsklick aufs Menüleisten-Symbol) öffnet das Einstellungsfenster:

| Bereich | Was du einstellen kannst |
|---|---|
| **Profil & Stil** | Vorname, wofür du Helferlein brauchst, Sprechstil (Casual, Ruhig & genau, Witzig, Ehrenlos) mit Probehören, Einrichtung neu durchgehen |
| **Programme** | Jedes ArtCraft-Programm ein/aus, gefundene App mit Pfad, eigene App wählen, „Testen“; Suchmaschine (Brave, DuckDuckGo, Startpage, Ecosia, Google) und Browser; **Word auf Deutsch** installieren/wiederherstellen |
| **Stimme** | Stimme wählen (alle deutschen Stimmen mit Qualität), Probehören, Tempo (vom Stil oder eigenes), Tonhöhe, Lautstärke |
| **Zuhören & Mikrofon** | Mikrofon wählen und mit Pegel testen, ⌘⌘ an/aus, Pause bis Satzende, Sekunden bis zur Nachfrage, wie oft nachfragen, beim Login begrüßen, mit Sprechen oder Tippen starten |
| **KI-Modell** | Aktives Modell (Standard: qwen2.5:0.5b, das schnellste), größere Modelle mit Fortschritt laden (qwen2.5 1.5b/3b/7b, gemma2), Kreativität, Antwortlänge, Modelle löschen, Ollama-Adresse |
| **Dokumente** | Speicherort, Sprache der Dokumente (Österreich/Deutschland/Schweiz/automatisch), Schriftart und -größe, erstellte Dateien gleich öffnen |
| **System & Rechte** | Autostart, Status und Knöpfe für Mikrofon, Spracherkennung und Bedienungshilfen, Offline-Diktat |
| **Wartung & Hilfe** | **Alles neu starten**, Gespräch löschen, Einstellungen zurücksetzen, Einstellungs-Ordner, Version, nach Updates suchen, deinstallieren |

## Installation für Entwickler (aus dem Quellcode)

```bash
git clone https://github.com/KimJongUnNK/helferin.git ~/helferlein
~/helferlein/scripts/install.sh     # Ollama, Modell, Python-venv, App bauen, starten
~/helferlein/scripts/selftest.sh    # Dokument-Werkzeug, Swift-Build, Modell-Aktionen, Stimme
```

`install.sh` braucht die Xcode Command Line Tools (`xcode-select --install`). Es installiert nur für den aktuellen Account.

**Technik:** `~/Library/Application Support/Helferlein/config.json` (optional):

```json
{ "model": "qwen2.5:0.5b", "apps": { "powerpoint": "DeckCraft" }, "speechRate": 0,
  "voiceName": "", "noSpeechSeconds": 7, "maxReprompts": 1 }
```

## Aufbau

```
Sources/Helferlein/
  HelferleinApp.swift / AppDelegate.swift   Start, nur eine Instanz, Menüleiste, Enter = leise
  Setup.swift / SetupView.swift             Vorbereitung: Ollama, Modell (mit Fortschritt), Programme
  Profile.swift / OnboardingView.swift      Profil, ArtCraft-Programme, 4 Stile, Einrichtung
  ChatView.swift / Orb.swift                Chat, Startkarten, animierte Status-Kugel
  SettingsWindow.swift / LoginItem.swift    Einstellungen, Autostart, Neustart, Word auf Deutsch
  Assistant.swift                           Gesprächsablauf, Nachfragen bei Stille, Aktionen
  Speech.swift / AudioDevices.swift         Stimme, Zuhören, Mikrofon-Wahl und -Pegel
  Ollama.swift / Prompt.swift               lokales Modell mit erzwungener JSON-Antwort
  Actions.swift / Proofreader.swift         Dateien bauen/öffnen/finden, Brave, Rechtschreibkorrektur
  AppCatalog.swift / AppMatcher.swift       jedes Programm finden (inkl. Spitznamen), Schnellweg ohne KI
Tests/HelferleinTests/                      swift test: Programm-Suche, Schnellweg, Modell-Umstellung
windows/Helferlein.Core/                    Windows-Kern (plattformunabhängig, unter Linux testbar):
                                            AppMatcher, QuickIntent, Agent, Ollama, Prompt, Settings, Profile
windows/Helferlein.Core.Tests/              dotnet test: >90 Tests inkl. KI-Ablauf mit Ollama-Attrappe
windows/Helferlein/                         Windows-App: Tray, Chat, Stimme, Strg-Strg, Setup, Einstellungen,
                                            Programm-Index (Startmenü, Store, Registry), --selftest
Tests/Fixtures/                             gemeinsame Testfälle Mac + Windows
helper/craftdocs.py                         .docx / .pdf / .pptx / .xlsx erzeugen (mit Tests)
extras/wordcraft-deutsch/                   Deutsch-Patch + Installer für WordCraft
.github/workflows/build.yml                 baut DMG, Windows-ZIP (+ Selbsttest auf echtem Windows), WordCraft-Deutsch
```

## Windows aus dem Quellcode

```powershell
git clone https://github.com/KimJongUnNK/helferin.git
cd helferin\windows
dotnet test Helferlein.Core.Tests
dotnet run --project Helferlein
```

Braucht das .NET 8 SDK. Für Dokumente: `python` mit `pip install -r helper\requirements.txt` neben die `Helferlein.exe` legen (Ordner `python\` + `craftdocs.py`), so wie es die CI für das ZIP macht. Prüfen auf einem echten Windows: `Helferlein.exe --selftest bericht.txt`.

## Deinstallieren

Für die DMG-Version: die App in den Papierkorb legen. Windows: Rechtsklick aufs Tray-Symbol › Beenden, Ordner löschen. Bei der Entwickler-Installation: `~/helferlein/scripts/uninstall.sh`. Deine Dokumente in `~/Documents/Helferlein` bleiben erhalten.
