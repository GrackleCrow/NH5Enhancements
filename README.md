# NH5 Enhancements

Extras for NASCAR Heat 5 in one H5 Core plugin:

- **Race lengths:** 30, 35, 40 ... 95 % and 125 to 200 % on top of Heat 5's own lengths, in every race length menu.
- **Tire / fuel wear:** 5x up to 12x Normal.
- **All-Star qualifying:** three timed laps with a four-tire pit stop, ranked by total time (with or without a pit road speed limit).
- **Pit road speed:** Default, 35 to 150 mph, or No Limit (Options > Driving). **Start/restart speed** has its own row in Options > Gameplay.
- **Pit road driving:** drive pit road yourself instead of the game taking the car, with a speeding check and penalty
  (Options > Driving > PIT ROAD AND CAUTIONS, offline).
- **Driver ratings:** change how fast any driver is, per track type, and any driver's name, with the included editor.
- **Engine power, grip and handling** (Options > Driving > ENGINE and TIRES AND HANDLING): Engine Power (**beta**) from 100% up to **500%**, Tire Grip, Smooth Power,
  Short Track Power, Superspeedway Stability, Handling Balance, Tire Breakaway and Tire Heat. The AI keeps up with the power.
- **AI drivers** (Options > Driving > AI SETTINGS): pace, mistakes, aggression, paybacks, friends and rivals, also in the career.
- **Wrecks and starts** (Options > Gameplay > RACE SETTINGS): big wrecks, a crash limiter, cars that drop out, tire failures, 1 to 4 wide starts, no caution on the last lap.
- **Caution and restart driving** (Options > Driving > PIT ROAD AND CAUTIONS), smarter cautions, racing back to the line, and a pace lap (Options > Gameplay).
- **FSR 3 upscaling and a frame cap** (Options > Display).
- **Replays** of cautions, the finish and a last lap wreck (Options > Display > REPLAYS).
- **Special events:** the Daytona Duels, the Busch Clash and the 2015 and 2020 All-Star Races with their real formats.
- **Pit strategy and damage rules:** AI cars gamble on fuel and tires, and wrecked cars can come back out laps down.
- **Late Models:** most of it also works in races of the separate Late Model mod.
- **Displays** (Options > Display > LOOKS): TV style tickers, lap counters, position counters, speedometers and name tags.
- **Dirt, debris and brake dust** on the cars (Options > Display > LOOKS).
- **All tracks for all series** in single race and in championships you build.
- **Draft effect:** 0x (off) up to 5x.
- **Field size** (Options > Gameplay): Default or 10 to 38 cars, you included, offline.

Every row this plugin adds has an "About" help text, like the game's own settings.

## What's new in 1.8.5

- **Engine Power is now marked as beta.** The setting works as before, but handling above 100% is still being worked on, most of all from about 250% and at Daytona and Talladega. At 100% with the normal Draft Effect, cars handle as before.
- **Daytona and Talladega with more power or draft:** the tires no longer give out under the extra load, for you and the AI. Above 200 mph the plugin takes over part of the cornering force, which should stop the wiggle in the turns. Wrecks still happen, and there is no limit on their size.
- **Big Wrecks** above 205 mph: a light touch turns fewer cars around.
- **Racing to the Line:** with 8 or more cars in a wreck, the yellow comes out at once.
- **Stage Laps** (new setting, Options > Gameplay): after a long stage caution, Heat 5 gives the next stage its full length back, which makes the race longer. Restored keeps that and is the default. Fixed ends the stages and the race on their planned laps.
- **Fixed: tickers stuck on 2 TO GO** in races with stages.
- **Jefferson and Richmond Dirt** (All Tracks): longer gears for cars that hit the rev limiter on the straights. At Jefferson they should also overheat less. A garage setup you saved there keeps the old gears until you load the default setup once.

**Please note:** the last fix for the wiggle hasn't been driven yet; it was only checked by calculation. Earlier versions of these handling changes were driven at Talladega at 500% power and still had spins and wrecks. Stage Laps, the ticker fix and the new gears haven't been tried in a race either. If something goes wrong, please send `H5TrackLoader/pit_road.log` and `H5TrackLoader/horsepower.log`.

## What's new in 1.8.1

- **Fixed: stuck on the loading screen after a race.** This is a Heat 5 bug: switching between the 2020 and 2022 seasons mixed up their custom championships, and a championship with a race that isn't in the current season (or whose track was removed) crashed the save. It is now kept in the save, and hidden while the race is missing, unless you are racing it.
- **Daytona Duels in championships:** the Duels + 500 can be picked at Daytona when you build a Cup championship. Only the 500 gives points. Don't remove the plugin while such a championship is running.
- **Dirt tracks, cars that are out:** AI cars that are out pull off to the inside, or stop in their stall where the track has pit stops. Then they lose contact and disappear. A repaired car comes back. Offline.
- **Dirt tracks, rivals:** drivers no longer get angry over normal sliding, and rubbing counts half. Spinning somebody or putting them in the wall counts as before.
- **INVOLVED box:** on dirt it could list nearly the whole field after a caution. Now it only shows the cars that were part of the wreck. The list can be shorter on paved tracks too.
- **2022 driver photos** on the mood card are no longer cut off at the chin.
- **Laps led** in the race results: a new LED column shows how many laps each driver led.
- **Road Course Pole** (Options > Gameplay, below Start Formation): put the pole sitter on the right side at road courses. Left, as in stock Heat 5, is the default.
- **Short races:** races under six minutes get fewer blown tires, blown engines, AI mistakes and hard moves, and nothing breaks by itself in the first two laps.
- **Dirt tracks, AI drivers:** they only panic over wrecks close ahead, slow down when a tire goes, and a car that is out stays solid and visible while it pulls off.
- **Changing the season** (2020 or 2022) should load faster.

**Tested in races:** the changes for dirt tracks and short races, laps led and the INVOLVED box, at Eldora and Charlotte Dirt. **Not tried in the game yet:** the save fix (checked outside the game with the game's own save code), the Duels in a championship, Road Course Pole on Right and the faster season change. If something goes wrong, please send `H5TrackLoader/pit_road.log` and `H5TrackLoader/all_tracks.log`.

## What's new in 1.8

- **FSR 3** (Options > Display, below Shadow Quality): AMD's upscaler draws the race smaller and rebuilds the full picture, for more frames a second when the graphics card is the limit. Native AA, Quality, Balanced, Performance, Ultra Performance, or **Auto**, which picks the size that holds your Frame Cap. It isn't tied to AMD cards; it needs DirectX 11. If a card can't run it, the game draws its normal picture and the help text says why.
- **Frame Cap:** 30 to 144, or **Match Display** for the refresh rate of your screen. Races only.
- **Daytona Duels + 500** (single race, Cup, Cycle Event at Daytona): qualifying sets the front row, you race your Duel at night, and the results line up the 500. Drivers remember in the 500 how you raced them in the Duel.
- **Caution Calls: Smart.** Race control looks before it throws the yellow. A car that saves it or gets going again brings none, and a stuck car on a road course gets longer when it is out of the way.
- **Racing to the Line:** as before 2003, the field races back to the line when a caution is called. A lapped car that beats the leader there gets its lap back.
- **Pace Lap:** a long roll at pace speed before the green: most of a lap on big tracks, about half a lap at Bristol. Only at the start of a race; skip the intro to see it.
- **Driver names:** rename any driver with the Driver Ratings editor (1.3), the separate program in the download.
- **Ticker Sponsor Speed:** 3 to 60 seconds for each sponsor on the tickers.
- **Help texts on Options > Display** for every row there, also Heat 5's own.
- **Bristol Dirt:** fewer cautions in the 2020 Cup race. A light rub no longer spins a car, drivers make fewer mistakes there, and one car in trouble isn't enough for a yellow. Offline, always on.
- **Pre-race stories:** in the Duels and the All-Star Races, story boxes could show "This is a Title" instead of a story. Now all three get one (not raced yet).

Every new setting starts **off**, or as in stock Heat 5. Your settings are kept. The new race settings work offline, and not in Late Model races.

**In the works:** I'm working on FSR 4 support, for graphics cards that can run it. It isn't in 1.8, and there is no date yet.

**Tested in races:** the Duels from qualifying into the 500, FSR 3 at most sizes and on Auto, Frame Cap, and Pace Lap, Racing to the Line and Smart cautions at Bristol Dirt. All of it on one PC with an AMD chip. **Not tried in a race yet:** the final FSR 3 shaders (changed so that older cards can run them; checked on the graphics chip, not in the game), NVIDIA, Intel and older graphics cards, Match Display, renamed drivers, moods going from the Duel into the 500, stages in the 500, a caution on the last lap with Racing to the Line, and Pace Lap and Smart cautions at other tracks. If something goes wrong, please send `H5TrackLoader/pit_road.log`.

## What's new in 1.7

- **Special events** (single race, Cup): the **Busch Clash** at Daytona, the **2015 All-Star Race** at Charlotte and the **2020 All-Star Race** at Bristol, with their real formats. With qualifying on, the best 19 make the All-Star Races and a fan vote picks the last car.
- **AI Pit Strategy:** early or late last stops, two tires or none for track position. Drivers fighting for the playoffs or the title gamble more.
- **Damage Policy:** wrecked AI cars can come back out laps down, by the rules before 2017, of 2017-2024 or of 2025. **Repair After Garage** goes with it. **AI DNFs** on A Lot now goes down to you and three AI cars.
- **Player Repairs:** how much of your own damage the crew can fix (100% down to Body Only).
- **Choose Rule:** pick your lane before a restart. **Start Formation 2000s:** a double-file start, then restarts as NASCAR had them until 2009: the lead lap single file on the outside, lapped cars on the inside. **Stage Cautions:** a caution in the last 10 laps of a stage can end it.
- **Duplicate Cars:** leave out cars with the same number or driver.
- **Displays:** eight more tickers (FOX 2001, NBC 2001, NBC 2005, ESPN 2011, FOX 2018, NASCAR 2025, The CW 2025, FOX 2026), some with playoff marks, **Heat 2, Heat 3 and NASCAR 21 speedometers**, and Lap Counter Off.
- **Replays:** choose the on-board camera (in car, helmet, hood, bumper). Damage and tire marks appear when they happen, and wrecks that end a stage get a replay too.
- **Race lengths** of 125, 150, 175 and 200 %.
- **Late Models:** with the separate Late Model mod, pit road, caution and restart driving, AI mistakes, rivals, tire failures and DNFs now work in its races (not Pit Road Speed, Stage Cautions, Last Lap Cautions or Grille Debris), and its tracks are open to every series.
- **Start calls:** a tool takes "Boogity, boogity, boogity" and the tire sounds out of **your own** copy of NASCAR '15 (`tools/Nascar15Sounds`). No sounds are included.
- **AI drivers** may panic near a wreck, get desperate late in a title race, and like their teammates better.
- **Fixed:** a driver who got loose and hit you was angry at you for it. A speeding penalty after sliding onto pit road. A pit stop that didn't happen when you came in too far beside your stall. **Wrong values written into the physics engine in Late Model races** (1.6.1 and older).

Offline races only, except the race lengths. **AI Pit Strategy is on from the start** and changes when AI cars stop; the other new settings start as in stock Heat 5. Your settings are kept.

**If a championship uses added tracks:** until it is finished, don't turn All Tracks off, remove this mod or uninstall one of its tracks. Heat 5 can't find the race any more then.

**Tested in races:** the 2020 All-Star Race from qualifying to the finish, AI pit strategy, cars coming back from the garage, Player Repairs, Choose Rule, 2000s restarts, Stage Cautions, Duplicate Cars, and several Late Model races. **Not tried in a race yet:** the Busch Clash, a green-white-checkered finish in the All-Star Race, races over 100 %, the last 10 laps with 2000s restarts, most of the new tickers, the Heat 2 and Heat 3 speedometers, and AI DNFs and damaged cars pitting in Late Model races. If something goes wrong, please send `H5TrackLoader/pit_road.log`.

## What's new in 1.6.1

- **Fixed:** solid blocks instead of numbers in the speedometers, lap counters and tickers.
- **Fixed:** the tracks that All Tracks adds were missing when you build your own championship. While a championship uses such a race: don't turn All Tracks off, remove this mod (or go back to 1.6), or uninstall one of its tracks. Heat 5 can't find the race any more then.
- **Fixed:** with a small Field Size the game could stop at a black screen just before the race (seen at Charlotte with 20 cars).
- **Fixed: tickers.** The FOX 2020 ticker showed the 2019 number for some drivers instead of the 2020 one. Overtime says 2 TO GO, then FINAL LAP. The laps to go on the NBC 2015 ticker were one too low.
- **Fixed: a win now gets you into the playoffs or the next round in a championship of your own** that has a Round of 8 or more. Heat 5 stores those rounds in the wrong order and went by points alone. As in the game's own seasons, you also have to be high enough in points. Championships you already started are corrected when the game loads them.
- **Fixed: As They Run page.** In those championships the cut line was in the wrong place, and after flipping through the pages the names could be wrong.
- **Fixed: white box on the results screen** where the playoff logo belongs, in a championship of your own.

Tested: the black screen fix worked in a race with 20 cars at Charlotte, and an already started championship was corrected as it should. **Not seen in a race yet:** the ticker changes, the playoff logo, and a championship race at one of the added tracks. The blocks never showed up here, so that fix comes from a player's photo.

## What's new in 1.6

Everything new starts **off**, or as in stock Heat 5, except the **Crash Limiter** (on). The new page with the points and the repairs to the
restart line-up have no setting and are always there.

- **Replays** (Options > Display > REPLAYS):
  - **Caution Replay:** after you pick your pit option, a replay shows what brought the yellow out, then the hit in slow motion and from on board,
    with a list of the cars involved. When you pit, your stop comes after it. Set to On (not Cautions Only) it also shows the finish before the results.
  - **Replay Length** (Short, Normal, Long) and **Last Lap Wreck**: a wreck on the last lap follows the replay of the finish.
  - Your own pictures or short videos between the parts: `H5TrackLoader/replay_screens`.
- **Displays** (Options > Display > LOOKS), each one its own setting:
  - **Ticker:** the running order at the top of the screen as on TV, in 11 looks from 2001 to 2020.
  - **Lap Counter, Position Counter, Speedometer:** in the style of older and newer NASCAR games.
  - **Name Tag:** three more styles.
- **As They Run:** in a career or championship, one more page on the button for the lap times and the leaderboard. It shows the points as the cars
  run now, with the playoff bubble or the title race.
- **Racing** (Options > Gameplay > RACE SETTINGS, offline):
  - **Big Wrecks:** AI cars that are hit hard lose control instead of bouncing off, more so late in the race.
  - **Crash Limiter:** cars that are hit or squeezed no longer fly through the air or spin like a top.
  - **AI DNFs:** wrecked cars and blown engines drop out. They limp to the pits, or bring out a caution when they can't move.
  - **Start Formation:** Single File, 2, 3 or 4 Wide, for starts and restarts.
  - **Road Course Pole:** the pole sitter on the left (stock) or the right side at road courses.
  - **Last Lap Cautions:** turn them off and the race is run to the line.
- **AI drivers** (Options > Driving > AI SETTINGS):
  - **AI Pace** (90% to 115%): when the AI is too slow or too fast even at the end of the difficulty scale. The AI also slows down less with
    Tire Grip below Stock.
  - **Payback Cooldown** and **Quick Race Mood**, from Fan Favorite to Hocevar.
  - Paybacks have no limit per race any more. Drivers also get angry when a slower or lapped car holds them up.
  - More messages from the drivers on the career's social media.
- **Fixed:** cars that stood see-through or dead on the track after a restart.
- **The settings moved.** They are now next to Heat 5's own on three pages: Options > Gameplay, Options > Driving and Options > Display. Your settings are kept.
  Rows that need another setting are grey until that one is on.

**Not tried in a race yet:** the As They Run page, Quick Race Mood, AI Pace together with low Tire Grip, 3 Wide on a short track, the caution for a car that
can't move, and some of the ticker looks. The career part of 1.5 hasn't been driven in a career race either: copy your career save (the `SaveData`
folder in `C:\Users\<you>\NASCAR Heat 5`) before the first one with AI Retaliation.

## What's new in 1.5

The rows have moved since then, see 1.6.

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
- **All Tracks:** every installed track with every series in single race (since 1.6.1 also in championships you build). On by default; `on = 0` in `H5TrackLoader/all_tracks.txt` turns it off.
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
2. Download `NH5Enhancements_Heat5_V1.8.5_without_H5Core.zip` from the [releases page](https://github.com/GrackleCrow/NH5Enhancements/releases)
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
| `tools/Nascar15Sounds/` | takes start calls and tire sounds out of your own copy of NASCAR '15 (no sounds included) |
| `tools/fsr3/` | builds the FSR 3 shaders in `src/PitRoad/Fsr3.bin` (only needed to change them) |
| `package/` | the installer scripts and the README that come in the download |

## Licence

By GrackleCrow, under the [MIT licence](LICENSE). The plugin uses Harmony (MIT) by Andreas Pardeike through H5 Core.
FSR 3 is AMD FidelityFX Super Resolution 3.1 (MIT, © 2024 Advanced Micro Devices, Inc.), based on [FSR3Unity](https://github.com/ndepoel/FSR3Unity) by
Nico de Poel (MIT): [licenses/FSR3_LICENSE.txt](licenses/FSR3_LICENSE.txt).
Written with AI assistance (Anthropic's Claude, in Claude Code).

This is a fan project. It isn't affiliated with or endorsed by NASCAR or the makers of NASCAR Heat 5.
