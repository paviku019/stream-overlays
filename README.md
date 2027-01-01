# Streaming Overlays by PaViKu

**English** | [Deutsch](README.de.md)

Two free OBS overlays for streamers: one for **Hunt: Showdown 1896** and one for **Path of Exile 2**.
Each one is a single Windows app with its own window. No installation, available in English, German and Spanish.

Live on Twitch: [twitch.tv/paviku019](https://www.twitch.tv/paviku019)

## Download

Pick only the one you need:

| Program | Game | Download |
|---|---|---|
| **Hunt Showdown Streaming Overlay** | Hunt: Showdown 1896 | [Download .exe](https://github.com/paviku019/stream-overlays/releases/latest/download/Hunt.Showdown.Streaming.Overlay.exe) |
| **Path of Exile 2 Streaming Overlay** | Path of Exile 2 | [Download .exe](https://github.com/paviku019/stream-overlays/releases/latest/download/Path.of.Exile.2.Streaming.Overlay.exe) |

You need Windows 10 or 11 (64-bit), OBS Studio and the game.

**Windows shows a warning?** The programs are not signed, so Windows may say that it protected your PC. Click **More info**, then **Run anyway**.

## Hunt Showdown Streaming Overlay

Shows your viewers on a sheet of paper which weapons you got your kills with today.

<img src="bilder/hunt-fenster-en.png" alt="Window for entering kills" width="300"> <img src="bilder/hunt-blatt-en.png" alt="Sheet on stream" width="300">

- Flashes in the taskbar when a match is over
- Left click adds a kill, right click removes it
- Also counts headshots, bosses and extracts
- Starts fresh every day at 6 am

You enter the kills yourself, because Hunt does not write them to any file.

### Setup

1. Start the program and open **Setup**. It usually finds your Hunt folder on its own.
2. Click **Copy file path**.
3. In OBS, click **+** under Sources and choose **Browser**.
4. Tick **Local file**, click **Browse** and paste the path as the file name.
5. Set width **500** and height **800**.

Keep the program open while you stream.

## Path of Exile 2 Streaming Overlay

Compares your current character with your best one: level, act, playtime and deaths.

<img src="bilder/poe2-overlay-en.png" alt="Overlay on stream" width="700">

<img src="bilder/poe2-fenster-en.png" alt="Program window" width="300">

- Tracks level, deaths and playtime automatically
- Effects for level-ups, new records and deaths
- Softcore, Hardcore and SSF
- Four colour themes

The game must run in English or German.

### Setup

1. Start the program and open **Setup**. It usually finds the game on its own.
2. Click **Copy address**.
3. In OBS, click **+** under Sources and choose **Browser**.
4. Leave **Local file** unticked and paste the address into **URL**.
5. Set width **900** and height **120**.

Keep the program open while you stream. If you forget it once, it adds the missing time on the next start.

## Questions

**Can I get banned for this?**
Both programs only read a text file that the game writes itself: `USER\Game.log` for Hunt and `logs\Client.txt` for Path of Exile 2. They do not read the game's memory and change nothing in the game. There is no official approval from the developers, so you use them at your own risk.

**Where is my data?**
Only on your PC, in `%LOCALAPPDATA%\Hunt Showdown Streaming Overlay` and `%APPDATA%\PoE2-Overlay`. The Path of Exile 2 overlay loads a font from Google Fonts in OBS.

**Something does not work?**
Open an [issue](https://github.com/paviku019/stream-overlays/issues) and describe what you did and what happened.

## Build it yourself

You only need Windows, the compiler is already included.

```powershell
powershell -ExecutionPolicy Bypass -File hunt-overlay\Quelle\bauen.ps1
powershell -ExecutionPolicy Bypass -File poe2-overlay\Quelle\bauen.ps1
```

The finished .exe is then in `hunt-overlay` or `poe2-overlay`. `Quelle` means source, `bauen` means build.

## License

© 2026 PaViKu. All rights reserved.

- **Allowed:** use it for free, share it unmodified, read the source code and build it unmodified for yourself
- **Only with my permission:** modifying or rebuilding it (including with AI), sharing modified versions, selling it

See [LICENSE](LICENSE) for the full text.

Cicada, paper background and Hunt logo: Hunt: Showdown fan kit, © Crytek GmbH.
Not an official product of Crytek or Grinding Gear Games. The names and numbers in the pictures are examples.
