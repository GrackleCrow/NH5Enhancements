# NH5 Enhancements

Extras for NASCAR Heat 5 in one H5 Core plugin:

- **Race lengths:** 30, 35, 40 ... 95 % on top of Heat 5's own lengths, in every race length menu.
- **Tire / fuel wear:** 5x up to 12x Normal.
- **All-Star qualifying:** three timed laps with a four-tire pit stop, ranked by total time (with or without a pit road speed limit).
- **Pit road speed:** Default, 35 to 150 mph, or No Limit (Options > Driving > PIT ROAD). **Start/restart speed** has its own row under RACE.
- **Pit road driving:** drive pit road yourself instead of the game taking the car, with a speeding check and penalty
  (Options > Driving > PIT ROAD, offline).
- **Driver ratings:** change how fast any driver is, per track type, with the included editor.
- **Engine power, grip and handling** (Options > Driving > ENGINE and TIRES AND HANDLING): Engine Power from 100% up to **500%**, Tire Grip, Smooth Power,
  Short Track Power, Superspeedway Stability, Handling Balance, Tire Breakaway and Tire Heat. The AI keeps up with the power.
- **AI drivers** (Options > Driving > AI DRIVERS): mistakes, aggression, paybacks, friends and rivals, also in the career.
- **Tire failures**, **caution and restart driving** (Options > Driving > RACE).
- **Dirt, debris and brake dust** on the cars and a classic name tag (Options > Driving > LOOKS).
- **All tracks for all series** in single race.
- **Draft effect:** 0x (off) up to 5x.
- **Field size** (Options > Driving > RACE): Default or 10 to 38 cars, you included, offline.

Every row this plugin adds to Options > Driving has an "About" help text, like the game's own settings.

## What's new in 1.5

Every new setting in Options > Driving starts **off** (Heat 5 as it was). Only All Tracks and damaged AI cars pitting are on from the start.

- **AI drivers** (offline races):
  - **AI Mistakes:** now and then a car gets loose, runs wide or moves over on another one, mostly late in the race.
  - **AI Aggression:** drivers push harder as the laps run down and the closer they are to the front.
  - **AI Retaliation:** drivers remember who was rough with them, you or each other, and pay it back. Draft, push and race clean to make friends.
  - **Rival Tags:** what the driver ahead thinks of you (-100 rival to +100 friend) on the nameplate, and who is after you.
- **Career and championship:** drivers remember you in the next race. In a career their opinions go into Heat 5's own friends and rivals, they write
  to you on social media accordingly, and your answers calm them down or stir them up. **This changes your career save** (only with AI Retaliation on).
- **Tire Failures:** tires can go flat, more likely when worn, hot, damaged or after a hit. A failure can bring out a debris caution.
- **Caution Driving / Restart Driving:** drive your own car under caution and up to the green.
- **Damaged AI cars pit** at the next caution (always on, offline).
- **Tire Breakaway** (Snappy, Very Snappy) and **Tire Grip below Stock** (50% to 90%) for cars that let go.
- **Looks:** grille debris, dirt and brake dust on the cars, and a **Classic** name tag (a glowing balloon with the car number).
- **All Tracks:** every installed track with every series in single race. On by default; `on = 0` in `H5TrackLoader/all_tracks.txt` turns it off.
- **Driver Ratings editor 1.2:** new look, a temper for each driver, and one click to give all drivers even skill.
- The rows in Options > Driving are now sorted under RACE, PIT ROAD, AI DRIVERS, ENGINE, TIRES AND HANDLING and LOOKS.

**Not tried in a race yet:** the career part (friends, rivals and social media), the "after you" tag at long distance, Tire Grip below Stock, and with
All Tracks: dirt cars on pavement and ARCA or IndyCar on dirt. Copy your career save before the first career race with AI Retaliation:
the `SaveData` folder in `C:\Users\<you>\NASCAR Heat 5`.

## What's new in 1.4.1

- Fixed: the Driver Ratings editor said the "H5 Driver Ratings plugin" must be installed. There is no separate plugin: driver ratings are
  part of NH5 Enhancements. Only the editor's text changed; the plugin itself is the same file as in 1.4.

## What's new in 1.4

- **Pit Road Driving:** Automatic (Heat 5's own way, the default), Manual + Limiter (you drive, the car is held to the pit speed) or
  Manual (you drive and watch your own speed). The game still parks the car, from just before your stall. The adjustments menu opens
  while you drive in, and the pit limit shows above the speedometer.
- **Speeding penalty in Manual:** one 15 second penalty, served in your stall, also with flags off. **Pit Speeding Tolerance** sets how
  far over the limit counts (1 to 20 mph, default 5 like the game).
- **Pit Exit Driving:** drive out yourself, or let the game do it. **Pit Exit Speeding Penalty:** on or off.
- Pit road driving works offline only. Tested in races at Charlotte with Manual; Manual + Limiter, Automatic exit, exit penalty Off and
  tolerances other than 5 mph haven't been tried in a race yet.

## What's new in 1.3

- **Field Size:** Default (Heat 5's own field, up to 40 cars) or 10, 12 ... 38 cars. Smaller fields drop AI cars from the end of the
  entry list. Off in multiplayer.
- **Engine Power 250%, 400% and 500%.** 400% and 500% haven't been tried in a race yet: use them with Tire Grip on Auto, 300% or Impossible.
- Fixed: at Daytona / Talladega the automatic gearing followed the full Engine Power instead of the smaller plate-engine power, so
  the cars were geared too long there.
- Now open source under the MIT licence.

## Install

You need NASCAR Heat 5 on PC and **H5 Core**, the mod loader that starts the plugin. H5 Core is a separate mod and isn't included in
the GitHub download: get it from the [NASCAR Heat Modding Discord](https://discord.gg/nascar-heat-5-modding-1543811899009794070).

1. Close the game.
2. Download `NH5Enhancements_Heat5_V1.5_without_H5Core.zip` from the [releases page](https://github.com/GrackleCrow/NH5Enhancements/releases)
   and unpack it.
3. Run `install.bat`. It finds the game through Steam and puts the mod in `<game>\Mods\NH5Enhancements_Heat5`. H5 Core puts it in
   place the next time the game starts. You can also use NH5 Mod Manager > Mods Folder... > Add zip..., or copy the folder into
   `<game>\Mods` yourself.

To update, close the game and run the new `install.bat`. To switch the mod off, put `_` in front of its folder name in `<game>\Mods`.
To remove it, run `uninstall.bat`. Before removing it, set race lengths, tire wear and draft effect back to one of Heat 5's own choices.

Settings and logs are in `<game>\H5TrackLoader\` (`horsepower.txt`, `field_size.txt`, `pit_speed.txt`, `pit_road.txt`, `driverratings.txt`,
`qualifying.txt`, `all_tracks.txt`, `rivals.txt` and a `.log` file per part). The full description of every setting is in [package/README.txt](package/README.txt).

## Build

On Linux with Mono:

```bash
./build.sh                          # NH5Enhancements.dll; needs the game and H5 Core installed
tools/Heat5DriverRatings/build.sh   # Heat5DriverRatings.exe (the driver ratings editor)
```

`build.sh` builds against your own copy of the game (`GAME=` if it isn't in the default Steam library). If another mod has patched
the game's `Assembly-CSharp.dll`, point `ACS=` at an unmodified copy.

| Folder | What it holds |
|---|---|
| `src/` | the plugin, one folder per part |
| `tools/Heat5DriverRatings/` | the driver ratings editor (Windows Forms; on Linux it runs with Mono) |
| `package/` | the installer scripts and the README that come in the download |

## Licence

By GrackleCrow, under the [MIT licence](LICENSE). The plugin uses Harmony (MIT) by Andreas Pardeike through H5 Core.
Written with AI assistance (Anthropic's Claude, in Claude Code).

This is a fan project. It isn't affiliated with or endorsed by NASCAR or the makers of NASCAR Heat 5.
