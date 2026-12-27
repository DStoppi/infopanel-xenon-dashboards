# InfoPanel Corsair Xeneon Edge Dashboards

Drei Dashboards für [InfoPanel](https://github.com/habibrehmansg/infopanel) auf einem **2560 × 720** Leisten-Display (z. B. Corsair Xeneon Edge), dazu ein kleines Hilfs-Plugin.
Three dashboards for [InfoPanel](https://github.com/habibrehmansg/infopanel) on a **2560 × 720** bar display (e.g. Corsair Xeneon Edge), plus a small helper plugin.

**[Deutsch](#deutsch)** · **[English](#english)**

**Clean 2026**
![Clean 2026](images/clean-2026.png)

**Strom**
![Strom](images/strom.png)

**Bento**
![Bento](images/bento.png)

> Beispielbilder mit Demo-Werten (IP, Stadt, Lied). Neuerungen: siehe [CHANGELOG.md](CHANGELOG.md).
> Example pictures use demo values (IP, city, song). See [CHANGELOG.md](CHANGELOG.md) for what is new.
>
> **Teilweise mit KI (Claude) erstellt**: Design, Plugin-Code und Dokumentation. Ideen, Auswahl und Feedback vom Autor.
> **Partly created with AI (Claude)**: design, plugin code and documentation. Ideas, choices and feedback by the author.

---

## Deutsch

### Funktionen
- Uhr, die nicht „zappelt“ (Stunden, Minuten, Sekunden in festen Feldern)
- CPU/GPU Temperatur, Last und Leistung, RAM, Lautstärke + aktuelles Ausgabegerät, Lüfter, Netzwerk (Session MB und live MB/s), freier Speicher C:/D:, Wetter
- Geglätteter CPU/GPU-Temperaturgraph mit Skala 0 / 50 / 100 °C
- **FPS-Anzeige nur, wenn ein echtes Spiel im Vordergrund läuft** (nicht im Browser, Desktop, Launcher)
- „Läuft gerade“: Titel, Interpret und Fortschritt von Spotify, YouTube im Browser usw., mit echter Quelle (APPLE MUSIC / YOUTUBE / YOUTUBE MUSIC statt CHROME)
- **Neu in 1.1 (Clean 2026):** Tasten unter der Fortschrittsanzeige (Touch oder Maus): 👎 ⏮ ⏯ ⏭ 👍. Like/Dislike für YouTube, YouTube Music und Apple Music in Chrome (über die mitgelieferte Chrome-Erweiterung), die Daumen zeigen auch eine vorhandene Bewertung
- Statuspunkt: grün = läuft, rot = pausiert („PAUSIERT“); die Musikanzeige bleibt bei Pause stehen (nur beim Spielen ausgeblendet)
- CPU/GPU-Temperatur wird **ab 80 °C gelb** und **ab 90 °C rot**
- **Farbschein nach Albumcover** hinter dem Musikblock (8 Farben, silberblau bei grauen Covern) und ein dezenter **Equalizer** in derselben Farbe (WASAPI-Loopback der Standard-Ausgabe, keine Zusatzinstallation, aus bei Pause und beim Spielen)
- Sanfter Farbverlauf unter den Temperaturkurven, alle Beschriftungen weiß für bessere Lesbarkeit, 30 FPS
- Optional Home Assistant: Raumtemperatur, Fensterkontakt (roter/grüner Punkt), NAS-Statuspunkt, roter **blinkender Alarm-Rahmen**, wenn eine Automation läuft

### Voraussetzungen
- InfoPanel **1.3.1+**: https://github.com/habibrehmansg/infopanel (die mitgelieferten *InfoPanel.Extras*-Plugins liefern Uhr, Netzwerk, Systeminfo, Lautstärke und Wetter)
- **HWiNFO64** mit aktiviertem *Shared Memory Support*: https://www.hwinfo.com (Gratis-Version: Shared Memory endet nach 12 h)
- Plugin **InfoPanel Simple FPS** von F3NN3X / Themely.dev für die FPS: https://themely.dev (nicht enthalten)
- .NET 8 Desktop Runtime x64
- Schrift: Segoe UI (bei Windows dabei)
- Optional: Home Assistant

### Installation
1. **InfoPanel beenden** über das Tray-Symbol (Rechtsklick > Beenden). Es läuft meist als Administrator, Fenster schließen reicht nicht.
2. **Plugin**: `InfoPanel.HomeAssistant.zip` unter [Releases](../../releases) herunterladen (oder selbst bauen, siehe unten) und entpacken nach
   `C:\ProgramData\InfoPanel\plugins\InfoPanel.HomeAssistant\`. Blockiert Windows die DLLs: Rechtsklick > Eigenschaften > Zulassen.
3. Dort `config.example.ini` nach `config.ini` kopieren und ausfüllen (siehe unten).
4. InfoPanel starten. Profil **importieren**: Profile > Import > `profiles/<name>/<name>.infopanel`.
5. In den Profil-Einstellungen dein 2560 × 720 Display wählen (Position 0,0, Größe 2560 × 720), Font Scale 1 lassen, **Active** einschalten und andere Profile ausschalten.
6. Optional, für einen flüssigen Equalizer: InfoPanel-Einstellungen > Ziel-Bildrate **30**.
7. Optional, Like/Dislike in Chrome: `chrome://extensions` öffnen, **Entwicklermodus** einschalten, **Entpackte Erweiterung laden** > Ordner `chrome-extension` wählen. Offene YouTube-/Apple-Music-Tabs neu laden (F5). Die Erweiterung spricht nur mit `127.0.0.1:52817`. Die Wiedergabe-Tasten (⏮ ⏯ ⏭) gehen auch ohne. Tipps aufs Panel erkennt ein Maus-Hook; landen Touch-Eingaben auf dem falschen Monitor, unter Windows „Bildschirm für Stift- und Fingereingabe kalibrieren“ > Einrichten das Panel zuordnen.

### config.ini
| Abschnitt | Was |
|---|---|
| `[HomeAssistant]` | `Url` (z. B. `http://homeassistant.local:8123`), `Token` = langlebiger Zugangstoken (HA: dein Benutzer > Sicherheit > Langlebige Zugangstoken). Niemals weitergeben. |
| `[Room]` | `Temperatur` = Temperatursensor, `Fenster` = Fenster-/Türkontakt (`binary_sensor`) |
| `[Alert]` | `Automation` = Automation. Bei jedem Auslösen blinkt ein roter Rahmen `Dauer` Sekunden. Leer = aus. Test: leere Datei `alert-test` neben die DLL legen. |
| `[NAS]` | Zeilen `entity_id = erwarteter Zustand`; alle passen = grüner Punkt, sonst rot |
| `[Graph]` | `Glaettung` = Glättung in Sekunden; `GPU`/`CPU` = HWiNFO-Quelle `Sensor-ID:Instanz:Eintrag-ID` |
| `[Like]` | `Aktiv = nein` schaltet Like/Dislike und die Wiedergabe-Tasten aus, `Port` muss zur Chrome-Erweiterung passen (Standard 52817) |
| `[Spiele]` | Spielerkennung: bekannte Spieleordner (Steam, Epic, Xbox, GOG, Riot, EA, Ubisoft, Battle.net, Rockstar …) automatisch; `Spiele` = weitere Exe-Namen, `Ausnahmen` = nie Spiele, `Ordner` = weitere Spieleordner |

Die Datei wird automatisch neu eingelesen. Ohne Home Assistant funktioniert alles andere weiter.

### Sensoren neu zuweisen (jeder PC ist anders)
Element in InfoPanel anklicken und Sensor neu wählen, wenn `-` oder falsche Werte erscheinen. InfoPanel ordnet HWiNFO-Sensoren beim Import über den Namen zu, prüfe trotzdem:
- **CPU / GPU**: HWiNFO *CPU Package*, *CPU Package Power*, *GPU Temperature*, *GPU Core Load*, *GPU Power*
- **Netzwerk**: HWiNFO *Network: <dein Adapter>* – Total DL/UP und Current DL/UP rate. **0 KB/s = falscher Adapter.**
- **IP**: Plugin Network Info – deinen Adapter wählen (in den Dateien steht ein Platzhalter)
- **Lüfter**: AIO / GPU / Gehäuselüfter
- **Wetter**: Stadt und OpenWeatherMap-Key in `C:\Program Files (x86)\InfoPanel\plugins\InfoPanel.Extras\InfoPanel.Extras.dll.ini` eintragen, dann Temperatur, Max, Min und Symbol deiner Stadt neu wählen
- **Texte**: Auflösungen sind normaler Text, Beschriftungen nach Wunsch ändern

### Fehlerbehebung
- Netzwerk zeigt 0 KB/s → falscher Adapter
- FPS erscheinen nie → Simple FPS installiert? Spiel in bekanntem Ordner? Sonst Exe-Namen unter `Spiele` eintragen
- Raum / NAS zeigt `-` oder rot → Url, Token und Entity-IDs prüfen (HA > Entwicklerwerkzeuge > Zustände)
- Bento-Kacheln fehlen → `.infopanel`-Datei erneut importieren (Bilder stecken darin)
- Nach DLL-Austausch: InfoPanel über das Tray-Symbol beenden und neu starten
- Daumen bleiben grau / Like passiert nichts → nach Laden oder Aktualisieren der Erweiterung den Musik-Tab mit F5 neu laden; prüfen, dass unter `[Like]` nicht `Aktiv = nein` steht

### Plugin selbst bauen
Benötigt das .NET 8 SDK und ein installiertes InfoPanel (für `InfoPanel.Plugins.dll`):
```
dotnet build plugin/InfoPanel.HomeAssistant.csproj -c Release -o out
```
Anderer InfoPanel-Ordner: `-p:InfoPanelDir="D:\Pfad\zu\InfoPanel"` anhängen. Alles aus `out` in den Plugin-Ordner kopieren.

---

## English

### Features
- Clock that does not "jump" (hours, minutes and seconds are fixed-width fields)
- CPU / GPU temperature, load and power, RAM, volume + current audio device, fans, network (session MB and live MB/s), free space C:/D:, weather
- Smoothed CPU/GPU temperature graph with a 0 / 50 / 100 °C scale
- **FPS counter only while a real game is in the foreground** (hidden in browser, desktop, launchers)
- "Now playing": title, artist and progress from Spotify, YouTube in the browser and other apps (Windows media controls), shows the real source (APPLE MUSIC / YOUTUBE / YOUTUBE MUSIC instead of CHROME)
- **New in 1.1 (Clean 2026):** touch/click buttons under the progress bar: 👎 ⏮ ⏯ ⏭ 👍. Like/Dislike for YouTube, YouTube Music and Apple Music in Chrome (via the included Chrome extension) and the thumbs also show an existing rating
- Status dot: green = playing, red = paused ("PAUSIERT"); the music block stays visible while paused (hidden only during games)
- CPU/GPU temperature turns **yellow from 80 °C** and **red from 90 °C**
- **Cover colour glow** behind the music block (8 colours from the album cover, silver-blue for grey covers) and a soft **equalizer** in the same colour (WASAPI loopback of the default output, no extra install, off while paused or gaming)
- Soft gradient fill under the temperature graphs, all labels in white for better readability, 30 FPS
- Optional Home Assistant: room temperature, window contact (red/green dot), NAS status dot, red **blinking alert frame** when an automation runs

### Requirements
- InfoPanel **1.3.1+**: https://github.com/habibrehmansg/infopanel (the bundled *InfoPanel.Extras* plugins provide clock, network info, system info, volume and weather)
- **HWiNFO64** with *Shared Memory Support* enabled: https://www.hwinfo.com (free version: shared memory stops after 12 h)
- **InfoPanel Simple FPS** plugin by F3NN3X / Themely.dev for the FPS counter: https://themely.dev (not included)
- .NET 8 Desktop Runtime x64
- Font: Segoe UI (comes with Windows)
- Optional: Home Assistant

### Installation
1. **Exit InfoPanel** via its tray icon (right-click > Exit). It usually runs as administrator, so closing the window is not enough.
2. **Plugin**: download `InfoPanel.HomeAssistant.zip` from [Releases](../../releases) (or build it, see below) and extract it to
   `C:\ProgramData\InfoPanel\plugins\InfoPanel.HomeAssistant\`. If Windows blocks the DLLs: right-click > Properties > Unblock.
3. Copy `config.example.ini` to `config.ini` in that folder and fill it in (see below).
4. Start InfoPanel. **Import** a profile: Profiles > Import > `profiles/<name>/<name>.infopanel`.
5. In the profile settings choose your 2560 × 720 display (position 0,0, size 2560 × 720), keep font scale 1, switch **Active** on and other profiles off.
6. Optional, for a smooth equalizer: InfoPanel settings > target frame rate **30**.
7. Optional, Like/Dislike in Chrome: open `chrome://extensions`, switch on **Developer mode**, **Load unpacked** > choose the `chrome-extension` folder. Reload open YouTube / Apple Music tabs (F5). The extension only talks to `127.0.0.1:52817`. Media buttons (⏮ ⏯ ⏭) work without it. Clicks on the panel are detected with a mouse hook; map your touchscreen to the panel with Windows "Calibrate the screen for pen or touch input" if touches land on the wrong monitor.

### config.ini
| Section | What |
|---|---|
| `[HomeAssistant]` | `Url` (e.g. `http://homeassistant.local:8123`), `Token` = long-lived access token (HA: your user > Security > Long-lived access tokens). Never share it. |
| `[Room]` | `Temperatur` = temperature sensor entity, `Fenster` = window/door `binary_sensor` |
| `[Alert]` | `Automation` = automation entity. Each time it runs, a red frame blinks for `Dauer` seconds. Empty = off. Test: create an empty file `alert-test` next to the DLL. |
| `[NAS]` | lines `entity_id = expected state`; all match = green dot, otherwise red |
| `[Graph]` | `Glaettung` = smoothing in seconds; `GPU`/`CPU` = HWiNFO source `SensorID:Instance:EntryID` |
| `[Like]` | `Aktiv = nein` turns Like/Dislike and the media buttons off, `Port` must match the Chrome extension (default 52817) |
| `[Spiele]` | game detection: known game folders (Steam, Epic, Xbox, GOG, Riot, EA, Ubisoft, Battle.net, Rockstar …) work automatically; `Spiele` = extra exe names, `Ausnahmen` = never games, `Ordner` = extra game folders |

The file is re-read automatically. Without Home Assistant everything else still works.

### Re-assign sensors (every PC is different)
Click an item in InfoPanel and pick the sensor again if it shows `-` or wrong values. InfoPanel matches HWiNFO sensors by name on import, but check:
- **CPU / GPU**: HWiNFO *CPU Package*, *CPU Package Power*, *GPU Temperature*, *GPU Core Load*, *GPU Power*
- **Network**: HWiNFO *Network: <your adapter>* – Total DL/UP and Current DL/UP rate. **0 KB/s = wrong adapter.**
- **IP**: Network Info plugin – choose your adapter (the files contain a placeholder)
- **Fans**: your AIO / GPU / case fan
- **Weather**: set city and OpenWeatherMap key in `C:\Program Files (x86)\InfoPanel\plugins\InfoPanel.Extras\InfoPanel.Extras.dll.ini`, then re-select temperature, max, min and icon for your city
- **Texts**: resolution texts are plain text; labels are German (STUBE = living room, FENSTER = window, LÜFTER = fans, SPEICHER = storage, LEISTUNG = power, WETTER = weather, NETZ = network) – rename as you like

### Troubleshooting
- Network shows 0 KB/s → wrong adapter
- FPS never show → Simple FPS installed? Game in a known folder? Otherwise add its exe name to `Spiele`
- Room / NAS shows `-` or red → check Url, Token and entity IDs (HA > Developer tools > States)
- Bento tiles missing → import the `.infopanel` file again (images are inside)
- After replacing the DLL: exit InfoPanel via the tray icon and start it again
- Thumbs stay grey / likes do nothing → after loading or updating the extension press F5 in the music tab; check `[Like]` is not `Aktiv = nein`

### Build the plugin
Requires the .NET 8 SDK and an installed InfoPanel (for `InfoPanel.Plugins.dll`):
```
dotnet build plugin/InfoPanel.HomeAssistant.csproj -c Release -o out
```
Different InfoPanel folder: add `-p:InfoPanelDir="D:\Path\To\InfoPanel"`. Copy everything from `out` to the plugin folder.

## Lizenz / License
MIT – siehe / see [LICENSE](LICENSE). InfoPanel, HWiNFO und Simple FPS gehören ihren jeweiligen Autoren / belong to their respective authors.
