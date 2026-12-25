# InfoPanel Xenon Edge Dashboards

Three dashboards for [InfoPanel](https://github.com/habibrehmansg/infopanel) on a **2560 × 720** bar display (e.g. Xenon Edge), plus a small helper plugin.

**[English](#english)** · **[Deutsch](#deutsch)**

**Clean 2026**
![Clean 2026](images/clean-2026.png)

**Strom**
![Strom](images/strom.png)

**Bento**
![Bento](images/bento.png)

> Example pictures use demo values (IP, city, song).
>
> **Partly created with AI (Claude)**: design, plugin code and documentation. Ideas, choices and feedback by the author.

---

## English

### Features
- Clock that does not "jump" (hours, minutes and seconds are fixed-width fields)
- CPU / GPU temperature, load and power, RAM, volume + current audio device, fans, network (session MB and live MB/s), free space C:/D:, weather
- Smoothed CPU/GPU temperature graph with a 0 / 50 / 100 °C scale
- **FPS counter only while a real game is in the foreground** (hidden in browser, desktop, launchers)
- "Now playing": title, artist and progress from Spotify, YouTube in the browser and other apps (Windows media controls)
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

### config.ini
| Section | What |
|---|---|
| `[HomeAssistant]` | `Url` (e.g. `http://homeassistant.local:8123`), `Token` = long-lived access token (HA: your user > Security > Long-lived access tokens). Never share it. |
| `[Room]` | `Temperatur` = temperature sensor entity, `Fenster` = window/door `binary_sensor` |
| `[Alert]` | `Automation` = automation entity. Each time it runs, a red frame blinks for `Dauer` seconds. Empty = off. Test: create an empty file `alert-test` next to the DLL. |
| `[NAS]` | lines `entity_id = expected state`; all match = green dot, otherwise red |
| `[Graph]` | `Glaettung` = smoothing in seconds; `GPU`/`CPU` = HWiNFO source `SensorID:Instance:EntryID` |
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

### Build the plugin
Requires the .NET 8 SDK and an installed InfoPanel (for `InfoPanel.Plugins.dll`):
```
dotnet build plugin/InfoPanel.HomeAssistant.csproj -c Release -o out
```
Different InfoPanel folder: add `-p:InfoPanelDir="D:\Path\To\InfoPanel"`. Copy everything from `out` to the plugin folder.

---

## Deutsch

### Funktionen
- Uhr, die nicht „zappelt“ (Stunden, Minuten, Sekunden in festen Feldern)
- CPU/GPU Temperatur, Last und Leistung, RAM, Lautstärke + aktuelles Ausgabegerät, Lüfter, Netzwerk (Session MB und live MB/s), freier Speicher C:/D:, Wetter
- Geglätteter CPU/GPU-Temperaturgraph mit Skala 0 / 50 / 100 °C
- **FPS-Anzeige nur, wenn ein echtes Spiel im Vordergrund läuft** (nicht im Browser, Desktop, Launcher)
- „Läuft gerade“: Titel, Interpret und Fortschritt von Spotify, YouTube im Browser usw.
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

### config.ini
| Abschnitt | Was |
|---|---|
| `[HomeAssistant]` | `Url` (z. B. `http://homeassistant.local:8123`), `Token` = langlebiger Zugangstoken (HA: dein Benutzer > Sicherheit > Langlebige Zugangstoken). Niemals weitergeben. |
| `[Room]` | `Temperatur` = Temperatursensor, `Fenster` = Fenster-/Türkontakt (`binary_sensor`) |
| `[Alert]` | `Automation` = Automation. Bei jedem Auslösen blinkt ein roter Rahmen `Dauer` Sekunden. Leer = aus. Test: leere Datei `alert-test` neben die DLL legen. |
| `[NAS]` | Zeilen `entity_id = erwarteter Zustand`; alle passen = grüner Punkt, sonst rot |
| `[Graph]` | `Glaettung` = Glättung in Sekunden; `GPU`/`CPU` = HWiNFO-Quelle `Sensor-ID:Instanz:Eintrag-ID` |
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

### Plugin selbst bauen
Benötigt das .NET 8 SDK und ein installiertes InfoPanel (für `InfoPanel.Plugins.dll`):
```
dotnet build plugin/InfoPanel.HomeAssistant.csproj -c Release -o out
```
Anderer InfoPanel-Ordner: `-p:InfoPanelDir="D:\Pfad\zu\InfoPanel"` anhängen. Alles aus `out` in den Plugin-Ordner kopieren.

> **Teilweise mit KI (Claude) erstellt**: Design, Plugin-Code und Dokumentation. Ideen, Auswahl und Feedback vom Autor.

## License
MIT – see [LICENSE](LICENSE). InfoPanel, HWiNFO and Simple FPS belong to their respective authors.
