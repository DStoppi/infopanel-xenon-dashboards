# Changelog

## 1.1.4 – 2026-12-27
- Clean 2026: NETZ- und SPEICHER/LEISTUNG-Blöcke mittig zwischen Rand und Equalizer / NETZ and SPEICHER/LEISTUNG block pairs centred between edge and equalizer

## 1.1.3 – 2026-12-27
- Clean 2026: SPEICHER und LEISTUNG wieder am alten Platz, dafür NETZ · SESSION und NETZ · LIVE 200 px zur Mitte gerückt / SPEICHER and LEISTUNG back in place; NETZ · SESSION and NETZ · LIVE moved 200 px towards the centre for symmetry

## 1.1.2 – 2026-12-27
- Clean 2026: Equalizer-Balken stehen jetzt auf der Trennlinie und schlagen nur nach oben aus / equalizer bars now stand on the divider line and only rise upwards

## 1.1.1 – 2026-12-27
- Clean 2026: SPEICHER und LEISTUNG nach rechts verschoben, spiegelbildlich zu NETZ / SPEICHER and LEISTUNG moved right, mirroring NETZ · SESSION / NETZ · LIVE

## 1.1.0 – 2026-12-27

Clean-2026-Profil und Plugin. Strom und Bento sind unverändert. / Clean 2026 profile and plugin. Strom and Bento are unchanged.

**Deutsch**
- Wiedergabe-Tasten unter der Fortschrittsanzeige: zurück, Play/Pause, vor (Touch oder Maus am Panel)
- Like / Dislike für YouTube, YouTube Music und Apple Music in Chrome über die neue Chrome-Erweiterung (`chrome-extension`, Version 1.0.3); die Daumen zeigen auch eine vorhandene Bewertung
- Statuspunkt vor „LÄUFT GERADE“: grün beim Abspielen, rot und „PAUSIERT“ bei Pause
- Echte Quelle statt „CHROME“: APPLE MUSIC, YOUTUBE, YOUTUBE MUSIC
- Musikanzeige bleibt bei Pause stehen, ausgeblendet nur beim Spielen
- CPU/GPU-Temperatur: gelb ab 80 °C, rot ab 90 °C
- Farbschein hinter dem Musikblock nach dem Albumcover (8 Farben, silberblau bei grauen oder fehlenden Covern), beim Spielen aus
- Equalizer: 28 dezente Balken hinter dem Musikblock in der Farbe des Scheins, WASAPI-Loopback der Standard-Ausgabe, keine Zusatzinstallation, aus bei Pause und beim Spielen
- Sanfter Farbverlauf unter den Temperaturkurven
- Alle grauen Beschriftungen sind jetzt weiß (gleiche Schriftgrößen)
- Empfohlene InfoPanel-Bildrate: 30 FPS
- Plugin: neuer config-Abschnitt `[Like]`, neue Sensoren `music/like`, `music/dislike`, `music/playstate`, `music/glow`, `eq/*`

**English**
- Media buttons under the progress bar: previous, play/pause, next (touch or mouse on the panel)
- Like / Dislike for YouTube, YouTube Music and Apple Music in Chrome, via the new Chrome extension (`chrome-extension`, version 1.0.3); the thumbs also show an existing rating
- Status dot before "LÄUFT GERADE": green while playing, red and "PAUSIERT" while paused
- Real source instead of "CHROME": APPLE MUSIC, YOUTUBE, YOUTUBE MUSIC
- Music block stays visible while paused; hidden only while a game runs
- CPU/GPU temperature: yellow from 80 °C, red from 90 °C
- Colour glow behind the music block from the album cover (8 colours, silver-blue for grey or missing covers), off while gaming
- Equalizer: 28 soft bars behind the music block in the glow colour, WASAPI loopback of the default output, no extra install, off while paused or gaming
- Soft gradient under the temperature graphs
- All grey labels are now white (same font sizes)
- Recommended InfoPanel frame rate: 30 FPS
- Plugin: new config section `[Like]`, new sensors `music/like`, `music/dislike`, `music/playstate`, `music/glow`, `eq/*`

## 1.0.0 – 2026-12-25
Erste Veröffentlichung: Dashboards Clean 2026, Strom und Bento sowie das Hilfs-Plugin. / Initial release: Clean 2026, Strom and Bento dashboards and the helper plugin.
