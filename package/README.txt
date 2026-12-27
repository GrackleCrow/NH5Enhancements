UPDATED 2026-12-26 (V1.5) - AI DRIVERS WITH A MEMORY, TIRE FAILURES, CAUTION DRIVING, DIRT, ALL TRACKS
To update: close the game and run install.bat again.

INSTALLS THROUGH H5 CORE
========================
REQUIRES A CLEAN, UNMODDED COPY OF NASCAR HEAT 5. The installer stops if the game's code file is not the original or another
mod loader / old mods are in the folder (Steam > Verify integrity of game files, or a fresh copy). Skipped once H5 Core is in.
This package no longer puts its own winhttp.dll, doorstop_config.ini or Harmony in the game. H5 Core (folder "core") does,
and it runs every mod from <game>\Mods\<mod name>\ . install.bat installs H5 Core first if the game has none (only in the package with the folder "core"; with the GitHub download install H5 Core yourself first), then puts this
mod's files in Mods\NH5Enhancements_Heat5 . Switch the mod off: put _ in front of its folder name in Mods. Remove it: uninstall.bat.
If this mod was installed with the OLD installer, run that old package's uninstall.bat first.
What happened at game start: <game>\H5TrackLoader\core\core.log. More: core\README.txt.
Everything below is the mod's own description (its install steps there are replaced by the above).

NH5 ENHANCEMENTS V1.5 (H5 Core plugin) - 26 December 2026
========================================================
Open source (MIT licence, LICENSE.txt): https://github.com/GrackleCrow/NH5Enhancements - new versions are published there.
H5 Core and help: NASCAR Heat Modding Discord, https://discord.gg/nascar-heat-5-modding-1543811899009794070
Extras for NASCAR Heat 5 in one plugin: more race lengths, more tire / fuel wear choices (up to 12x), All-Star qualifying, a pit road
speed setting, pit road driving, driver ratings per track type, engine power / grip / handling settings, more draft effect choices, a field size setting,
AI drivers who make mistakes and hold grudges, tire failures, caution and restart driving, dirt and debris on the cars, and all tracks for all series.
Everything new in 1.5 in Options > Driving starts OFF. Only All Tracks and damaged AI cars pitting are on from the start.

1. MORE RACE LENGTHS
 Heat 5 offers 2, 3, 4, 7, 13, 25, 50 and 100 % race lengths. This adds 30, 35, 40 ... 95 %, in every race length menu (Quick Race,
 Championship, Career, multiplayer lobby). Laps are rounded half up (.5 and above up), at least 1 lap.
 Note: a race set to e.g. 30 % needs this mod - set the length back to a stock one before removing it. In an online lobby a player
 without the mod can't use 30-95 %.

1b. MORE TIRE / FUEL WEAR CHOICES
 Heat 5's Tire/Fuel Wear setting stops at 4x Normal. This adds 5x, 6x ... 12x Normal, in the same menus (race settings, Championship /
 Career settings, multiplayer lobby). The game hands the number straight to its physics, like its own 2x-4x.
 Note: as with the race lengths, set it back to Normal-4x before removing the mod. Online, a player without the mod can't use 5x-12x.
 At the high settings, tires and fuel go very fast - a run of a few laps can use up a set. Not yet tried in a race.

2. ALL-STAR QUALIFYING (as at Charlotte's All-Star race: three timed laps with a four-tire pit stop, ranked by total time)
 In the race settings, the qualifying row has four new choices after Heat 5's own "Quick Qualify" and "Quick Qualify / Race":
   Quick Qualify - All-Star                   3 laps + a four-tire stop, total time counts, pit road speed limit as usual
   Quick Qualify - All-Star, no pit limit     the same with NO pit road speed limit during qualifying (the race keeps its limit)
   Quick Qualify / Race - All-Star            ... and the same two for "Quick Qualify / Race"
 Make your four-tire stop during the three counted laps. On lap 2 your spotter calls "pit this lap for tires". No four-tire stop in the
 counted laps = no time (you start at the back). AI times = their qualifying lap x 3 + a pit stop + a little crew spread.
 Settings: <game>\H5TrackLoader\qualifying.txt (made the first time you pick a choice; every line explained in the file).

3. PIT ROAD SPEED AND START/RESTART SPEED
 Options > Driving, headings PIT ROAD and RACE (Start/Restart Speed):
   Pit Road Speed         Default (the track's own limit), 35, 45, 55, 65, 75, 85, 100, 125, 150 mph, or No Limit
   Start/Restart Speed    Same as Pit Road (THE DEFAULT), Track Default, 35 ... 150 mph
 It applies in practice, qualifying and races, from the next time the race screen opens, and changes the number on the HUD, the speed the
 AI drives pit road at, and the limit the game itself enforces. Saved in <game>\H5TrackLoader\pit_speed.txt (pit_speed = ..., restart_speed = same).

 COMBINED (default, "Same as Pit Road"): Heat 5 itself has ONE speed for pit road and the pace car (starts, restarts, cautions). Combined
 keeps it that way: both follow Pit Road Speed. Note: with Pit Road Speed = No Limit, the pace car has no limit either.

 SPLIT (any other Start/Restart choice) - KNOWN ISSUE: because the game has only one limit, the plugin switches it with the flag (green =
 Pit Road Speed, yellow = Start/Restart Speed). That works for the speeds you see, but:
   - a pit stop under GREEN can end in "Assessing Penalty" (the car is held in its stall) - not fixed yet;
   - pit stops under CAUTION run at the Start/Restart Speed, not the Pit Road Speed.
 If that happens, set Start/Restart Speed back to "Same as Pit Road". pit_speed.log says when the split is on.

 Use either this setting or the "no pit limit" All-Star choice, not both at once.

3b. PIT ROAD DRIVING (new in 1.4) - Options > Driving, heading PIT ROAD
   Pit Road Driving           Automatic (Heat 5's own way, THE DEFAULT): the game drives your car on pit road.
                              Manual + Limiter: you drive, the car is held to the pit speed.
                              Manual: you drive and watch your own speed.
   Pit Exit Driving           You Drive (default) or Automatic: who drives out after the stop, in both Manual settings.
   Pit Exit Speeding Penalty  On (default) or Off: whether speeding on the way out counts. Only with Manual and You Drive.
   Pit Speeding Tolerance     1, 2, 3, 5, 7, 10, 15 or 20 mph over the limit before it is speeding. 5 (default) is Heat 5's own. Only with Manual.
 In both Manual settings the game still parks the car: it takes over about 16 m before your stall. The adjustments menu (fuel, tires,
 repair ...) opens while you drive in during a race, the speedometer stays on, and "PIT LIMIT" shows above it (red = over your tolerance).
 SPEEDING in Manual gives one 15 second penalty, served in your stall at this stop. Speeding on the way out, or without making a stop, is served at your next one.
 This also works with the race's flags off. Turning Pit Exit Speeding Penalty off drops one still waiting from an earlier exit.
 Offline only: online the game drives as usual. Saved in <game>\H5TrackLoader\pit_road.txt; what happened on each visit: pit_road.log.
 Tried in game: Manual in races at Charlotte (clean stops, a penalty from the way in and one from the way out). Not tried in a race yet:
 Manual + Limiter, Pit Exit Driving Automatic, Pit Exit Speeding Penalty Off, and tolerances other than 5 mph.

4. DRIVER RATINGS - change how fast any driver is, per track type
 Heat 5 rates every driver separately for short tracks, intermediates, superspeedways, road courses and dirt, and the AI's skill in a race
 comes from that rating. This part lets you change them: a rating 0-100 (100 = the best driver of that race's field, 0 = the worst) per
 driver and track type. Your own car is never changed. It works for every driver of every series mod (Heat 5's own, 2026 Xfinity/Truck,
 older Cup years, IndyCar, dirt ...) and together with the Multi-Class mod.
 THE EDITOR: tools\Heat5DriverRatings\Heat5DriverRatings.exe (Windows: double-click; Linux: mono, or heat5-driverratings). Pick the Heat 5
 folder, filter by series, find a driver, type a rating in the track-type columns (blank = the game's own), or select drivers and use "Set
 the selected drivers". Save writes <game>\H5TrackLoader\driverratings.txt; Turn off renames it. The editor shows each driver's own rating
 ("Game's own" column) from <game>\H5TrackLoader\driverratings_roster.txt, which the plugin fills when you open a race setup (and with every
 race); IndyCar drivers are also read from the IndyCar mod's own roster file. Changes apply from the next race.
 New in 1.5: a temper per driver (how fast they get annoyed, used by AI Retaliation) and "Even skill": one click makes all drivers equally fast
 (in a multi-class race it also removes the speed gap between the classes).
 driverratings.txt: one line per driver, "persona_id = 80" (all track types) or "persona_id = short,intermediate,superspeedway,road,dirt"
 with - for "the game's own". You can edit it by hand.
 Verified in game: a driver set to 100 led a Charlotte race from a 22/100 rating. Special event categories (A-E) are not changed.

5. ENGINE POWER, GRIP AND HANDLING (new in 1.1, reworked in 1.2) - Options > Driving, headings ENGINE and TIRES AND HANDLING
 Every row has an "About" help text on the right, like the game's own settings. Saved in <game>\H5TrackLoader\horsepower.txt.
   Engine Power               100% (stock), 105 ... 200%, 250%, 300%, 400% or 500%. Every car gets it; the AI keeps up.
                              400% and 500% are new in 1.3 and not tried in a race yet: expect very high speeds, use them with
                              Tire Grip Auto, 300% or Impossible (and Short Track Power / Superspeedway Stability to tame Bristol and Daytona).
   Tire Grip                  Auto (grows with the power so the cars can still turn), Stock, 110% ... 300%, or Impossible (5x).
                              New in 1.5: 50% ... 90% for less grip than Heat 5 (your car slides, the AI slows down to match; not tried in a race yet).
   Tire Breakaway             (new in 1.5) Stock, Snappy or Very Snappy: past the limit your tires lose grip, so a slide can turn into a spin.
   Smooth Power               Off / Mild / Strong: the full extra power at the top end, less of the extra torque at low revs - the rear
                              does not snap round when you get on the throttle off a corner.
   Short Track Power          Full / Mild / Strong / Max: less of the extra power on short tracks (Bristol, Martinsville, Richmond ...).
   Superspeedway Stability    Off / Mild / Strong / Max: at Daytona / Talladega the plate engines get less of the extra power and more downforce.
   Handling Balance           Rear +3 ... Front +3: moves grip to the rear or the front (every track but Daytona / Talladega).
                              Tip: Rear +2 at Bristol with high power.
   Superspeedway Balance      Rear +3 ... Front +3 (default Rear +2): the same for Daytona / Talladega.
   Tire Heat                  Stock, Capped (the hottest tires - usually the right rear - heat no faster than the left front), Capped Low,
                              Auto, Low, Lower.
 ADVANCED (horsepower.txt, "advanced = on" + game restart shows these rows too): Gearing (auto: longer final drive to match the power),
 Player Grip (Match AI: your tires get the AI cars' grip), Player Physics, Player Setup, AI Cars (follow: the AI's pace grows with the power).
 Also in horsepower.txt only: stiff = half (tire stiffness rises with the square root of the grip - full made the car snap round), cg = stock.
 Changes apply from the next session. Tried in game at Bristol, Auto Club and Talladega at 200-300%.

6. MORE DRAFT EFFECT CHOICES (new in 1.1) - Options > Driving, DRAFT EFFECT (Super Speedways / Other Tracks)
 0x (Off), 0.25x, 0.5x, Lowest, Low, Normal, High, 1.5x, 2x, 2.5x, 3x, 4x, 5x. The multipliers are Normal times that number.
 Single player only (the online lobby keeps Heat 5's four). Set both rows back to a stock choice before removing the mod. Not tried in a race yet.

7. FIELD SIZE (new in 1.3) - Options > Driving, heading RACE
 Field Size: Default (Heat 5's own field, up to 40 cars) or 10, 12 ... 38 Cars, you included. Applies to practice, qualifying and the
 race offline, from the next session. A smaller field drops AI cars from the end of the entry list (never your car). Off in multiplayer.
 A track that allows fewer cars keeps its own limit. Saved in <game>\H5TrackLoader\field_size.txt (field = 0 for Default, or 2-40).
 Tried in game: a 30-car race at Monza ("field: 40 -> 30 cars" in field_size.log).

8. AI DRIVERS (new in 1.5) - Options > Driving, heading AI DRIVERS. Offline races only, OFF until you turn them on.
   AI Mistakes      Off / A Few / Some / A Lot: about 3 / 8 / 16 times in a race a car gets loose, runs wide or moves over when it isn't clear.
                    Rare early on, most likely in the closing laps and for cars under pressure near the front.
   AI Aggression    Off / Low / Medium / High: drivers leave less room and lean on others as the laps run down and the closer to the front.
   AI Retaliation   Off / Low / Medium / High: drivers remember who was rough with them (hits, squeezing into the wall, pushing off the line), you or
                    another AI car, and pay it back: at most 2 / 5 / 10 paybacks in a race. Every driver has a character of their own. Drafting, pushing,
                    letting faster cars by and clean racing make friends, who push you and give you room.
   Rival Tags       Off / Tags Only / Tags + Alerts (default, but nothing shows while AI Retaliation is off): the number and word on the nameplate of the car ahead (-100 Rival ... 0 Neutral ... +100 Friend),
                    who is after you and how far away. Alerts adds a card when a driver's opinion of you changes. Needs AI Retaliation.
 CAREER AND CHAMPIONSHIP: drivers remember you. The level at the end of a race decides the number they start the next one with:
   Rival -80, Angry -60, Annoyed -25, Neutral 0, Friendly +40, Friend +80.
 In a career Heat 5's own friends and rivals get the numbers of the race, the drivers' social media messages follow from their level (whoever still
 owes you a payback always sends a mean one), and your answers count: a kind one +25, a rude one -20 or -40.
 THIS CHANGES YOUR CAREER SAVE, only with AI Retaliation on. NOT TRIED IN A CAREER RACE YET: copy the folder SaveData in
 C:\Users\<you>\NASCAR Heat 5 first. Championships keep the numbers in <game>\H5TrackLoader\rivals.txt.
 Damaged AI cars pit for repairs at the next caution. Offline, always on, no setting.

9. RACE (new in 1.5) - Options > Driving, heading RACE. Offline only.
   Tire Failures     Off (default) / Rare / Some / Often: about 1 / 3 / 7 flat tires in a race for the whole field. Worn, hot or damaged tires and hits make
                     them likelier. A flat has hardly any grip: get to the pits. A failure can bring out a debris caution, if cautions are on.
                     The bang is made from the game's own sounds. A tire_blow.wav of your own in <game>\H5TrackLoader\sounds is used instead,
                     and a tire_flap.wav there is played while you drive on a flat.
   Caution Driving   Automatic (default) or You Drive: you keep the car when the yellow comes out.
   Restart Driving   Automatic (default), Last 5 Seconds or Full 10 Seconds: you drive up to the green yourself, with the restart speed above the speedometer.

10. LOOKS (new in 1.5) - Options > Driving, heading LOOKS
   Name Tag          Heat 5 (default) or Classic: a glowing balloon with the car number. With Rival Tags its edge shows what the driver thinks of you.
   Grille Debris     Off (default) / Some / A Lot: wrappers, leaves and rubber on the nose, dirt after a trip through the grass, clay at Bristol Dirt, brake
                     dust around the wheels. Looks only.

11. ALL TRACKS (new in 1.5) - every installed track with every series, on the single race track screen. Career, championship and multiplayer stay as they are.
 No row in the menu: it is on; <game>\H5TrackLoader\all_tracks.txt, on = 0 turns it off (game restart). dirt_ai = the pace of pavement AI cars on dirt.
 Raced: Cup cars at Jefferson, Red Ridge, Eldora, Solebury and Charlotte Dirt (24 to 32 cars). Not raced yet: dirt cars on pavement tracks, trucks at
 Jefferson, ARCA and IndyCar on dirt.

WHAT IS IN HERE
 - files\H5TrackLoader\plugins\NH5Enhancements.dll   the plugin (H5 Core starts it)
 - tools\Heat5DriverRatings\                           the rating editor (copy it anywhere; it is not installed into the game)
 - source\                                              the plugin's source code and build script (editor source in tools\...\source)

INSTALL     install.bat (installs H5 Core first if the game has none and the package has "core", then this mod into <game>\Mods\NH5Enhancements_Heat5).
            Or: NH5 Mod Manager > Mods Folder... > Add zip..., or copy this folder into <game>\Mods.
TURN OFF    put _ in front of the mod's folder name in <game>\Mods. REMOVE: uninstall.bat.
NEEDS       H5 Core (the installer brings it; the GitHub download has no "core" folder - install H5 Core first, from the
            NASCAR Heat Modding Discord: https://discord.gg/nascar-heat-5-modding-1543811899009794070).

REPLACES    The separate All-Star Qualifying mod. Remove it when you install this one. If an old stand-alone plugin file of a part (H5RaceLength.dll,
            H5AllStarQualifying.dll, H5PitSpeed.dll, H5Horsepower.dll) is still in the plugins folder, this plugin leaves that part to it - nothing runs twice.

WITH OTHER MODS
 - Brings no track loader: it adds to whatever H5 Core runs. The track loader (every track and series mod) has All-Star qualifying built in
   since 7 December 2026; a loader from 12 December 2026 on hands it to this plugin, an older one keeps running it itself and that part
   stays off here (allstar_qualifying.log says so). Either way you get it exactly once.
 - Driver Ratings and the Multi-Class mod work together: the ratings are set first, then Multi-Class deals the classes.

LOGS        <game>\H5TrackLoader\race_length.log, tire_wear.log, allstar_qualifying.log, pit_speed.log, pit_road.log, driver_ratings.log, race_settings.log, horsepower.log, draft_effect.log, field_size.log, all_tracks.log (this plugin; pit_road.log also has the AI drivers, tires and career);
            H5TrackLoader\loader.log (track loader); H5TrackLoader\core\core.log (what H5 Core installed).

V1.5 - 26 December 2026
  - New: AI Mistakes, AI Aggression, AI Retaliation and Rival Tags (Options > Driving > AI DRIVERS).
  - New: drivers remember you in a career and championship; the career's friends, rivals and social media follow from it (changes the career save).
  - New: Tire Failures, Caution Driving and Restart Driving (Options > Driving > RACE). Damaged AI cars pit at the next caution.
  - New: Tire Breakaway, and Tire Grip 50% to 90%.
  - New: Grille Debris (debris, dirt, brake dust) and Name Tag (Options > Driving > LOOKS).
  - New: All Tracks: every installed track with every series in single race.
  - Changed: the rows in Options > Driving are sorted under new headings. Field Size and Start/Restart Speed are now under RACE.
  - Driver Ratings editor 1.2: new look, a temper for each driver, one click for even skill.
  - Not tried in a race yet: the career part, the "after you" tag at long distance, Tire Grip below Stock, and some All Tracks combinations (see 11).

V1.4.1 - 24 December 2026
  - Fixed: the Driver Ratings editor said the "H5 Driver Ratings plugin" must be installed. There is no separate plugin: driver ratings
    are part of NH5 Enhancements. Only the editor's text changed; the plugin itself is the same file as in 1.4.

V1.4 - 23 December 2026
  - New: Pit Road Driving (Options > Driving > PIT ROAD): drive pit road yourself, with or without the speed limiter.
  - New: Pit Exit Driving, Pit Exit Speeding Penalty and Pit Speeding Tolerance, each with an "About" text.
  - New: the pit limit above the speedometer, and the speedometer stays on with the pit adjustments menu, while you drive pit road.

V1.3 - 22 December 2026
  - New: Field Size (Options > Driving > FIELD): Default or 10 to 38 cars.
  - New: Engine Power 250%, 400% and 500%.
  - Fixed: at Daytona / Talladega the Gearing (auto) followed the full Engine Power, not the smaller power the plate engines get
    with Superspeedway Stability, so the cars were geared too long there.
  - The installer of the download without H5 Core accepts an H5 Core that was installed another way.
  - Now open source under the MIT licence: https://github.com/GrackleCrow/NH5Enhancements

V1.2 - 19 December 2026
  - New: Smooth Power, Short Track Power, Tire Grip 300% and Impossible, Tire Heat Capped / Capped Low.
  - Changed: tire stiffness rises less with grip (the car snapped round on throttle at Bristol and Auto Club).
  - Changed: the ENGINE heading has 8 rows; Gearing, Player Grip, Player Physics, Player Setup and AI Cars come back with advanced = on.

V1.1 - 19 December 2026
  - New: Engine Power, Tire Grip, Gearing, Superspeedway Stability / Balance, Handling Balance, Tire Heat, Player Grip, Player Setup and
    AI Cars settings (Options > Driving > ENGINE).
  - New: Draft Effect choices 0x, 0.25x, 0.5x and 1.5x to 5x.
  - New: "About" help texts for the Pit Road Speed, Start/Restart Speed, Draft Effect and ENGINE rows.

V1.0.1 - 15 December 2026
  - Fixed: NASCAR Heat 5 could fail to start on a normal H5 Core install. The plugin now waits until the game has loaded.

V1.0 - 14 December 2026
 First release: race lengths, tire / fuel wear up to 12x, All-Star qualifying and pit road + start/restart speed (combined by default, can be split) in one plugin,
 plus the new Driver Ratings. Brings no track loader.
 Driver Ratings tested in game (a rating applied in a Charlotte race); the pit road speed setting and the combined plugin as one dll have
 not been run in game yet.

CREDITS     By GrackleCrow, MIT licence (LICENSE.txt). Written with AI assistance (Anthropic's Claude, in Claude Code).
            Harmony (MIT, licenses\) by Andreas Pardeike. H5 Core and the H5 Core modder's guide: the NASCAR Heat Modding community.
            NASCAR Heat 5: 704Games / Motorsport Games. A fan project, not affiliated with or endorsed by NASCAR or the game's makers.
