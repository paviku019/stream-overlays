# Streaming-Overlays von PaViKu

[English](README.md) | **Deutsch**

Zwei kostenlose OBS-Overlays für Streamer: eins für **Hunt: Showdown 1896** und eins für **Path of Exile 2**.
Jedes ist eine einzelne Windows-App mit eigenem Fenster. Ohne Installation, auf Deutsch, Englisch und Spanisch.

Live auf Twitch: [twitch.tv/paviku019](https://www.twitch.tv/paviku019)

## Herunterladen

Nimm nur das Programm, das du brauchst:

| Programm | Spiel | Download |
|---|---|---|
| **Hunt Showdown Streaming Overlay** | Hunt: Showdown 1896 | [.exe herunterladen](https://github.com/paviku019/stream-overlays/releases/latest/download/Hunt.Showdown.Streaming.Overlay.exe) |
| **Path of Exile 2 Streaming Overlay** | Path of Exile 2 | [.exe herunterladen](https://github.com/paviku019/stream-overlays/releases/latest/download/Path.of.Exile.2.Streaming.Overlay.exe) |

Du brauchst Windows 10 oder 11 (64 Bit), OBS Studio und das Spiel.

**Windows zeigt eine Warnung?** Die Programme sind nicht signiert, deshalb kann „Der Computer wurde durch Windows geschützt“ erscheinen. Klick auf **Weitere Informationen** und dann auf **Trotzdem ausführen**.

## Hunt Showdown Streaming Overlay

Zeigt deinen Zuschauern auf einem Blatt, womit du heute deine Kills gemacht hast.

<img src="bilder/hunt-fenster-de.png" alt="Fenster zum Eintragen der Kills" width="300"> <img src="bilder/hunt-blatt-de.png" alt="Blatt im Stream" width="300">

- Blinkt in der Taskleiste, wenn eine Runde vorbei ist
- Linksklick zählt einen Kill dazu, Rechtsklick nimmt ihn wieder weg
- Zählt auch Headshots, Bosse und Extracts
- Fängt jeden Tag um 6 Uhr neu an

Die Kills trägst du selbst ein, denn Hunt schreibt sie in keine Datei.

### Einrichtung

1. Starte das Programm und öffne **Einrichtung**. Deinen Hunt-Ordner findet es meistens von selbst.
2. Klick auf **Datei-Pfad kopieren**.
3. Klick in OBS bei Quellen auf **+** und wähl **Browser**.
4. Setz den Haken bei **Lokale Datei**, klick auf **Durchsuchen** und füg den Pfad bei „Dateiname“ ein.
5. Stell Breite **500** und Höhe **800** ein.

Lass das Programm beim Streamen offen.

## Path of Exile 2 Streaming Overlay

Vergleicht deinen aktuellen Charakter mit deinem besten: Level, Akt, Spielzeit und Tode.

<img src="bilder/poe2-overlay-de.png" alt="Overlay im Stream" width="700">

<img src="bilder/poe2-fenster-de.png" alt="Fenster des Programms" width="300">

- Liest Level, Tode und Spielzeit automatisch mit
- Einblendungen für Level-up, neuen Rekord und Tod
- Softcore, Hardcore und SSF
- Vier Farbkombis

Das Spiel muss auf Englisch oder Deutsch laufen.

### Einrichtung

1. Starte das Programm und öffne **Einrichtung**. Das Spiel findet es meistens von selbst.
2. Klick auf **Adresse kopieren**.
3. Klick in OBS bei Quellen auf **+** und wähl **Browser**.
4. Lass **Lokale Datei** ohne Haken und füg die Adresse bei **URL** ein.
5. Stell Breite **900** und Höhe **120** ein.

Lass das Programm beim Streamen offen. Hast du es mal vergessen, rechnet es die Zeit beim nächsten Start nach.

## Fragen

**Kann ich dafür gebannt werden?**
Beide Programme lesen nur eine Textdatei mit, die das Spiel selbst schreibt: `USER\Game.log` bei Hunt und `logs\Client.txt` bei Path of Exile 2. Sie lesen keinen Arbeitsspeicher aus und verändern nichts am Spiel. Eine offizielle Freigabe der Hersteller gibt es nicht, die Nutzung ist auf eigene Verantwortung.

**Wo liegen meine Daten?**
Nur auf deinem PC, in `%LOCALAPPDATA%\Hunt Showdown Streaming Overlay` und `%APPDATA%\PoE2-Overlay`. Das Path of Exile 2 Overlay lädt in OBS eine Schriftart von Google Fonts.

**Etwas klappt nicht?**
Schreib ein [Issue](https://github.com/paviku019/stream-overlays/issues) und beschreib, was du gemacht hast und was passiert ist.

## Selbst bauen

Du brauchst nur Windows, der Compiler ist schon dabei.

```powershell
powershell -ExecutionPolicy Bypass -File hunt-overlay\Quelle\bauen.ps1
powershell -ExecutionPolicy Bypass -File poe2-overlay\Quelle\bauen.ps1
```

Die fertige .exe liegt danach in `hunt-overlay` oder `poe2-overlay`.

## Lizenz

© 2026 PaViKu. Alle Rechte vorbehalten.

- **Erlaubt:** kostenlos nutzen, unverändert weitergeben, den Quelltext ansehen und unverändert für dich selbst bauen
- **Nur mit meiner Erlaubnis:** verändern, nachbauen (auch mit KI), veränderte Versionen weitergeben, verkaufen

Der genaue Text steht in [LICENSE](LICENSE).

Zikade, Papierhintergrund und Hunt-Logo: Hunt: Showdown Fan-Kit, © Crytek GmbH.
Kein offizielles Produkt von Crytek oder Grinding Gear Games. Namen und Zahlen auf den Bildern sind Beispiele.
