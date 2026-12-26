# Shturman

*Штурман – Russian for "navigator", and the boss on Woods.*

Live map and raid tracker for Escape from Tarkov and Tarkov Arena. Shturman runs as a small local service on your
PC and shows the map in your browser, or on your phone and tablet in the same Wi-Fi.

It only reads EFT's log files and screenshot file names. No memory reading, no network sniffing, no injection.

![Shturman in a raid on Woods: your path from screenshots, time left, extracts and boss spawns](docs/screens/map.jpg)

**Pick your keys, get a route.** It updates with every screenshot you take.

![Key route on Customs: four keys are picked, the route appears and follows the player](docs/screens/key-route.gif)

| Raid start | Raid end |
|---|---|
| ![The loading screen turns into a dark scene of Customs, then into the map](docs/screens/raid-start.gif) | ![The map fades into a dark scene of Woods, then into the raid overview](docs/screens/raid-end.gif) |

**See what your squad brings** while the raid is loading.

![Loading screen with the loadouts of two group members, including ammo, bags and secure container](docs/screens/lobby.jpg)

| | |
|---|---|
| ![Active quests on this map with items to bring](docs/screens/quests.jpg) | ![Toggleable map layers](docs/screens/map-layers.jpg) |
| ![Raid history](docs/screens/history.jpg) | ![Income from flea market, quests and insurance](docs/screens/income.jpg) |

**Every map has its own scene** behind the interface, by day, at dusk or at night.

![Twelve of the map scenes, from Customs to Icebreaker](docs/screens/scenes.jpg)

| Tarkov Arena | Phone |
|---|---|
| <img src="docs/screens/arena.jpg" width="560" alt="Tarkov Arena match tracking"> | <img src="docs/screens/phone.jpg" width="200" alt="Shturman on a phone"> |

*Player names and numbers in these pictures are made up.*

## Download

Grab the latest `Shturman-x.y.z-win-x64.zip` from the
[releases page](https://github.com/HeadEyeEnjoyer/ShturmanTracker/releases/latest), unzip it anywhere and start
`Shturman.exe`. No installation and no .NET download needed. Your browser opens `http://localhost:5123`.

Only download Shturman from this page. Each release lists the SHA-256 checksum of the zip file.

## Features

- **All maps** from tarkov.dev, as abstract SVG map or satellite view, with floors. The floor follows your position.
- **Toggleable layers**: extracts (PMC/Scav/shared), transits, spawns (PMC/Scav/sniper/boss), containers, loose loot
  (search, minimum value, categories), locks with keys, switches, stationary weapons, BTR stops, mines and sniper
  zones, artillery, quest objectives, place names
- **Raid detection from the logs**: search, match found (with sound), raid start and end, search and loading time,
  server, raid ID, PvP/PvE. The map switches to the raid map automatically.
- **Your position**: press the screenshot key in raid. EFT writes position and view direction into the file name.
- **Your spawn**: shown without a screenshot whenever EFT writes it to the log (not in every raid)
- **Key route**: pick the keys you are bringing. Once your position is known, Shturman draws the shortest route through
  all of them, around mines, water and rocks, and updates it with every screenshot. Stops behind an unavoidable danger zone get a warning.
- **Backgrounds**: every map has its own dark 3D scene, by day, at dusk or at night, with rain or snow. In group raids the time of
  day follows the raid time you picked. The weather is decoration, EFT does not write it to the logs.
- **Raid start**: a short walk through that scene, which clears into the map. Click or Esc skips it, and its sound can be
  turned off in the settings.
- **Raid end screen**: the map fades into the same scene, followed by an overview of the raid, your day and new quests or sales.
- **Squad loadouts** on the loading screen: as soon as a group member is ready, you see their weapons, armor, ammo and
  bags with item pictures, the approximate value and hints such as low ammo. EFT writes this to your log. It is never
  saved by Shturman
- **Loading screen** while searching: group with level, side and ready state, estimated wait, bosses and your quests
  on that map
- **Quests** from the logs (started, completed, failed), separate for PvP and PvE, with objectives, keys and items to bring
- **Raid history**, **income** (flea sales, quest rewards, insurance) and **events** with sounds per category
- **Tarkov Arena**: Shturman switches to the Arena tab by itself. Match found sound, Discord status and a match
  history with matches per day, play time, search and loading time per map and mode.
- **Discord status**: friends see whether you are in the menu, searching or in raid, with map and time left
- **Phone and tablet**: pair with a QR code, only paired devices get in
- **Interface in your game's language**, or pick one in the settings

## Settings worth knowing

- **Screenshot folder**: change it if your Documents folder lives somewhere else (e.g. OneDrive)
- **Delete screenshots after raid**: moves the position screenshots of a raid to the recycle bin
- **Debug output**: prints what Shturman detects to the console window (game start, search, raids, Arena, quests,
  positions, Discord status). The same lines go to `%LOCALAPPDATA%\Shturman\logs\shturman.log`
  ("Open log folder"), with your user folder replaced by `%USERPROFILE%`. Please attach it to bug reports.

Shturman only listens on `localhost` until you turn on phone access, so Windows does not ask for firewall
access on the first start. It checks GitHub for a newer release on start and shows a link in the settings.

## Command line options

| Option | Effect |
|---|---|
| `--port 5200` | use another port |
| `--logs "D:\EFT\Logs"` | EFT log folder, if it is not found automatically |
| `--arena-logs "PATH"` | Arena log folder, if it is not found automatically |
| `--screenshots "PATH"` | other screenshot folder |
| `--data "PATH"` | own data folder for cache, settings and history (e.g. for tests) |
| `--no-browser` | do not open the browser on start |

Your data lives in `%LOCALAPPDATA%\Shturman` (history, chosen keys, settings, cache). Delete that folder to reset Shturman.

## Limits

Because Shturman only reads logs and screenshot file names, there is

- no continuous live position, only one per screenshot,
- no enemies and no actually spawned loot, only possible spawn points,
- quest status only for quests that appear in the logs you still have (EFT deletes old logs).

Shturman is an unofficial third-party tool and not affiliated with Battlestate Games. Use it at your own risk; the
authors take no responsibility for bans or other account actions.

## Building from source

Requires the .NET 10 SDK.

```
dotnet run -c Release
```

Release build (self-contained, single file):

```
dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o publish
```

## Project layout

- `Services/LogWatcher.cs`: EFT logs (application, backend, output, push notifications)
- `Services/ArenaWatcher.cs`: Tarkov Arena lifecycle log
- `Services/ScreenshotWatcher.cs`: position from screenshot file names
- `Services/TarkovData.cs`: data from json.tarkov.dev, cached for 6 hours
- `Services/EventHub.cs`: live state and server-sent events to the browser
- `Services/DiscordPresence.cs`: Discord status over the local Discord IPC pipe
- `tools/scenes/`: 3D scenes behind the map (GLSL) and the script that renders them to `wwwroot/scenes/`
- `wwwroot/route.js`: walkable grid from the SVG map, path finding and stop order for the key route
- `wwwroot/`: interface (Leaflet), texts in `wwwroot/lang/<code>.json`

## License

Shturman is free software under the [GNU General Public License v3.0](LICENSE). You may use, change and share it;
changed versions must stay open source under the same license.

## Credits and licenses

- Map, item and quest data: [tarkov.dev](https://tarkov.dev) / [the-hideout](https://github.com/the-hideout)
- SVG maps: [tarkov-dev-svg-maps](https://github.com/the-hideout/tarkov-dev-svg-maps), CC BY-NC-SA 4.0 (non-commercial)
- Coordinate conversion after tarkov.dev (MIT), screenshot file name format after TarkovMonitor
- [Leaflet](https://leafletjs.com) (BSD-2), [QRCoder](https://github.com/codebude/QRCoder) (MIT),
  [Clipper2](https://github.com/AngusJohnson/Clipper2) (Boost), full texts in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt)

Community and bug reports: [Discord](https://discord.gg/DBBNZa57jM) ·
Support the project: [Buy me a coffee](https://buymeacoffee.com/shturmantracker)

Escape from Tarkov is a trademark of Battlestate Games.
