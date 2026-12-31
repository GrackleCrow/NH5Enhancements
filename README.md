# NH5 Enhancements

One plugin for NASCAR Heat 5 on PC that adds the race rules, AI behaviour, TV style displays and handling options the game doesn't have.
Nearly everything is a setting in the game's own Options menu, with a help text next to it.

**[Download the latest version](https://github.com/GrackleCrow/NH5Enhancements/releases/latest)** ·
[What's new](CHANGELOG.md) · [Every setting explained](package/README.txt) · [Discord](https://discord.gg/nascar-heat-5-modding-1543811899009794070)

**Contents:** [Install](#install) · [Features](#features) · [Good to know](#good-to-know) · [New in 1.8.5](#new-in-185) · [Problems](#problems) · [Build](#build) · [Licence](#licence)

## Install

You need NASCAR Heat 5 on PC and **H5 Core**, the mod loader that starts the plugin. H5 Core is a separate mod and isn't in the GitHub download:
get it from the [NASCAR Heat Modding Discord](https://discord.gg/nascar-heat-5-modding-1543811899009794070).

1. Close the game.
2. Download the zip from the [latest release](https://github.com/GrackleCrow/NH5Enhancements/releases/latest) and unpack it.
3. Run `install.bat`. It finds the game through Steam and puts the mod in `<game>\Mods\NH5Enhancements_Heat5`.
4. Start the game. H5 Core puts the plugin in place.

You can also use NH5 Mod Manager > Mods Folder... > Add zip..., or copy the folder into `<game>\Mods` yourself.

- **Update:** close the game and run the new `install.bat`. Your settings are kept.
- **Switch off:** put `_` in front of the mod's folder name in `<game>\Mods`.
- **Remove:** first set race lengths, tire wear and draft effect back to one of Heat 5's own choices, then run `uninstall.bat`.

## Features

### Race weekend

| Feature | What it does |
|---|---|
| Race lengths | 30 to 95% in steps of 5, plus 125, 150, 175 and 200%, in every race length menu |
| Tire / fuel wear | 5x to 12x Normal |
| Field Size | 10 to 38 cars, you included. Duplicate Cars can leave out cars with the same number or driver |
| All-Star qualifying | Three timed laps with a four-tire stop, with or without a pit road speed limit |
| Special events | Daytona Duels + 500, the Busch Clash, and the 2015 and 2020 All-Star Races with their real formats |
| All Tracks | Every installed track with every series, in single races and championships you build |

### Starts, cautions and stages

| Feature | What it does |
|---|---|
| Start Formation | Single file, 2, 3 or 4 wide, or the 2000s rules with lapped cars on the inside |
| Pace Lap | A longer roll at pace speed before the green |
| Road Course Pole | Puts the pole sitter on the left or the right |
| Choose Rule | Pick your lane before a restart |
| Caution Calls: Smart | Race control looks before it throws the yellow |
| Racing to the Line | The field races back to the line when a caution is called, as before 2003 |
| Stage Cautions, Stage Laps | A late caution can end the stage, and stages can keep their planned length |
| Last Lap Cautions | Turn them off to race to the finish |
| Caution and restart driving | Drive your own car under caution and up to the green |

### Pit road and damage

| Feature | What it does |
|---|---|
| Pit Road Driving | Drive pit road yourself, with a speeding check and penalty |
| Pit Road Speed | 35 to 150 mph, or no limit. Start/Restart Speed has its own setting |
| AI Pit Strategy | AI cars gamble on fuel, two tires or none |
| Damage Policy | Wrecked AI cars can come back out laps down, by the rules before 2017, of 2017-2024 or of 2025 |
| Player Repairs | How much of your own damage the crew can fix |

### AI drivers and wrecks

| Feature | What it does |
|---|---|
| AI Pace, Mistakes, Aggression | How fast the AI is, how often it slips up, and how hard it races |
| AI Retaliation, Rival Tags | Drivers remember how you race them, from -100 (rival) to +100 (friend), also in the career |
| Big Wrecks, Crash Limiter | AI cars lose control when hit hard, without flying through the air |
| AI DNFs, Tire Failures | Cars drop out and tires go flat, more often when worn or damaged |
| Driver Ratings editor | A separate program to change a driver's speed per track type, temper and name |

### Handling and power

| Feature | What it does |
|---|---|
| **Engine Power (beta)** | 100% to 500% for every car; the AI keeps up. Handling above 100% is still being worked on, most of all from about 250% and at Daytona and Talladega |
| Smooth Power, Short Track Power | Tame the extra power |
| Tire Grip, Breakaway, Heat | More or less grip, and how suddenly a car lets go |
| Handling Balance | Looser or tighter, with separate settings for superspeedways |
| Draft Effect | 0x (off) to 5x |

### Displays, replays and graphics

| Feature | What it does |
|---|---|
| Tickers | 19 TV style looks from 2001 to 2026 |
| Lap and position counters, speedometers, name tags | In the style of older and newer NASCAR games |
| Replays | What caused a caution, the finish and a last lap wreck, with a choice of on-board cameras |
| Dirt, debris and brake dust | Build up on the cars during a race |
| FSR 3 and Frame Cap | AMD's upscaler for more frames a second, and a frame cap from 30 to 144 or matched to your screen |
| As They Run, Laps Led | Live points in a career or championship, and laps led in the race results |

### Where the settings are

| Menu | Headings |
|---|---|
| Options > Gameplay | RACE SETTINGS: field, starts, cautions, stages, wrecks, damage |
| Options > Driving | AI SETTINGS, PIT ROAD AND CAUTIONS, ENGINE, TIRES AND HANDLING |
| Options > Display | LOOKS, QUALITY (FSR 3, Frame Cap), REPLAYS |

Rows that need another setting are grey until that one is on.

## Good to know

- **Most settings start off,** or as in stock Heat 5. On from the start: AI Pit Strategy, Crash Limiter and All Tracks. Damaged AI cars pitting has no setting and is always on.
- **Most of it works in offline races only.** The added race lengths and tire wear also show up in online lobbies, but everybody there needs the mod.
- **Late Models:** most of it also works in races of the separate Late Model mod.
- **Career saves:** AI Retaliation writes to your career save. Copy the `SaveData` folder in `C:\Users\<you>\NASCAR Heat 5` before the first career race with it.
- **Championships with added tracks or the Duels:** until it is finished, don't turn All Tracks off, remove this mod or uninstall one of its tracks.
- **No sounds from other games are included.** `tools/Nascar15Sounds` in the download takes the start calls and tire sounds out of your own copy of NASCAR '15.

## New in 1.8.5

- **Engine Power is now marked as beta.** It works as before.
- **Daytona and Talladega with more power or draft:** the tires no longer give out under the extra load, and a new fix should stop the wiggle in the turns above 200 mph.
- **Stage Laps:** stages and the race can end on their planned laps after a long stage caution.
- **Fixed:** tickers stuck on 2 TO GO in races with stages.
- **Longer gears** at Jefferson and Richmond Dirt, calmer light touches above 205 mph, and a quicker yellow for big wrecks with Racing to the Line.

The wiggle fix hasn't been driven yet, and Stage Laps, the ticker fix and the gears haven't been raced. Details and all older versions are in the [changelog](CHANGELOG.md).

**In the works:** FSR 4 support, for graphics cards that can run it. No date yet.

## Problems

Tell us in the [Discord](https://discord.gg/nascar-heat-5-modding-1543811899009794070) or open an [issue](https://github.com/GrackleCrow/NH5Enhancements/issues), and add `pit_road.log` from `<game>\H5TrackLoader\`.
For handling and power add `horsepower.log`, for added tracks `all_tracks.log`. The logs start over each time the game starts, so copy them before you play again.

The settings are saved in the `.txt` files in the same folder.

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
| `tools/Nascar15Sounds/` | takes start calls and tire sounds out of your own copy of NASCAR '15 (no sounds included) |
| `tools/fsr3/` | builds the FSR 3 shaders in `src/PitRoad/Fsr3.bin` (only needed to change them) |
| `package/` | the installer scripts and the README that come in the download |

## Licence

By GrackleCrow, under the [MIT licence](LICENSE). The plugin uses Harmony (MIT) by Andreas Pardeike through H5 Core.
FSR 3 is AMD FidelityFX Super Resolution 3.1 (MIT, © 2024 Advanced Micro Devices, Inc.), based on [FSR3Unity](https://github.com/ndepoel/FSR3Unity) by
Nico de Poel (MIT): [licenses/FSR3_LICENSE.txt](licenses/FSR3_LICENSE.txt).
Written with AI assistance (Anthropic's Claude, in Claude Code).

This is a fan project. It isn't affiliated with or endorsed by NASCAR or the makers of NASCAR Heat 5.
