# Stream-Overlays von PaViKu

Zwei kostenlose Overlays für OBS: eins für **Hunt: Showdown 1896** und eins für **Path of Exile 2**.
Jedes ist eine einzelne Windows-App mit eigenem Fenster auf Deutsch, Englisch und Spanisch.

**Herunterladen (jedes Programm einzeln):**

- [Hunt Overlay herunterladen](https://github.com/paviku019/stream-overlays/releases/latest/download/Hunt.Showdown.Streaming.Overlay.exe)
- [PoE2 Overlay herunterladen](https://github.com/paviku019/stream-overlays/releases/latest/download/PoE2.Overlay.exe)

Live auf Twitch: [twitch.tv/paviku019](https://www.twitch.tv/paviku019)

*English: two free OBS overlays for Hunt: Showdown 1896 and Path of Exile 2. Each one is a single Windows app in German, English and Spanish. Build it with `bauen.ps1`, start the .exe and follow the setup page.*

## Hunt Showdown Streaming Overlay

Zeigt auf einem Blatt, womit du heute deine Kills gemacht hast.

<img src="bilder/hunt-fenster.png" alt="Fenster zum Eintragen der Kills" width="300"> <img src="bilder/hunt-blatt.png" alt="Blatt im Stream" width="300">

- Meldet sich in der Taskleiste, wenn eine Runde vorbei ist
- Linksklick zählt einen Kill dazu, Rechtsklick nimmt ihn wieder weg
- Zählt Headshots, Bosse und Extracts mit
- Fängt jeden Tag um 6 Uhr neu an

Die Kills trägst du selbst ein, denn Hunt schreibt sie in keine Datei.

**In OBS:** Browserquelle, Haken bei „Lokale Datei“, Breite 500, Höhe 800. Den Dateipfad kopierst du im Programm unter „Einrichtung“.

## PoE2 Overlay

Vergleicht deinen aktuellen Charakter mit deinem besten: Level, Akt, Spielzeit und Tode.

- Liest Level, Tode und Spielzeit automatisch mit
- Einblendungen für Level-up, Rekord und Tod
- Softcore, Hardcore und SSF
- Vier Farbkombis

Das Spiel muss auf Englisch oder Deutsch laufen.

**In OBS:** Browserquelle mit der Adresse aus dem Programm, Breite 900, Höhe 120.

## Was die Programme lesen

Beide lesen nur eine Textdatei mit, die das Spiel selbst schreibt: `USER\Game.log` bei Hunt und `logs\Client.txt` bei Path of Exile 2. Sie lesen keinen Arbeitsspeicher aus und verändern nichts am Spiel. Eine offizielle Freigabe der Hersteller gibt es nicht, die Nutzung ist auf eigene Verantwortung.

Deine Daten bleiben auf deinem PC unter `%LOCALAPPDATA%\Hunt Showdown Streaming Overlay` und `%APPDATA%\PoE2-Overlay`. Das PoE2 Overlay lädt in OBS eine Schriftart von Google Fonts.

## Selbst bauen

Du brauchst nur Windows 10 oder 11 (64 Bit), der nötige Compiler ist schon dabei.

```powershell
powershell -ExecutionPolicy Bypass -File hunt-overlay\Quelle\bauen.ps1
powershell -ExecutionPolicy Bypass -File poe2-overlay\Quelle\bauen.ps1
```

Die fertige .exe liegt danach in `hunt-overlay` oder `poe2-overlay`.

Die Programme sind nicht signiert. Zeigt Windows eine Warnung, klickst du auf „Weitere Informationen“ und dann auf „Trotzdem ausführen“.

## Lizenz

© 2026 PaViKu. Alle Rechte vorbehalten.

- **Erlaubt:** kostenlos nutzen, unverändert weitergeben, den Quelltext ansehen und unverändert für dich selbst bauen
- **Nur mit meiner Erlaubnis:** verändern, nachbauen (auch mit KI), veränderte Versionen weitergeben, verkaufen

Der genaue Text auf Deutsch und Englisch steht in [LICENSE](LICENSE).

Zikade, Papierhintergrund und Hunt-Logo stammen aus dem Hunt: Showdown Fan-Kit, © Crytek GmbH.
Kein offizielles Produkt von Crytek oder Grinding Gear Games.
