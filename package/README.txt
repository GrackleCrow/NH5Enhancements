UPDATED 2026-12-31 (V1.8.5) - ENGINE POWER IS NOW BETA, HIGH-POWER HANDLING, STAGE LAPS, TICKER FIX
To update: close the game and run install.bat again. Your settings are kept.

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

NH5 ENHANCEMENTS V1.8.5 (H5 Core plugin) - 31 December 2026
==========================================================
Open source (MIT licence, LICENSE.txt): https://github.com/GrackleCrow/NH5Enhancements - new versions are published there.
H5 Core and help: NASCAR Heat Modding Discord, https://discord.gg/nascar-heat-5-modding-1543811899009794070
Extras for NASCAR Heat 5 in one plugin: more race lengths, more tire / fuel wear choices (up to 12x), All-Star qualifying, a pit road
speed setting, pit road driving, driver ratings per track type, engine power / grip / handling settings, more draft effect choices, a field size setting,
AI drivers who make mistakes and hold grudges, tire failures, caution and restart driving, dirt and debris on the cars, all tracks for all series, wrecks, starts, replays, tickers and other displays, FSR 3 upscaling and a frame cap.
Most of it starts OFF or as in stock Heat 5. ON from the start: AI Pit Strategy, Crash Limiter, All Tracks. Always there, no setting: the special events
(12), the As They Run page, damaged AI cars pitting and the repaired restart line-up.

WHERE THE SETTINGS ARE. Rows that need another setting are grey until that one is on.
 The five advanced rows (Gearing, Player Grip, Player Physics, Player Setup, AI Cars; see 5) are in Options > Driving too.
 Options > Gameplay, RACE SETTINGS   Field Size, Duplicate Cars, Pace Lap, Start Formation, Road Course Pole, Choose Rule, Start/Restart Speed, Tire Failures, AI DNFs, Damage Policy,
                                     Repair After Garage, Player Repairs, Big Wrecks, Crash Limiter, Caution Calls, Racing to the Line, Stage Cautions, Stage Laps, Last Lap Cautions
 Options > Driving, AI SETTINGS      AI Pace, AI Mistakes, AI Aggression, AI Retaliation, Payback Cooldown, Quick Race Mood, AI Pit Strategy
   PIT ROAD AND CAUTIONS             Pit Road Speed, Pit Road Driving, Pit Exit Driving, Pit Speeding Tolerance, Pit Exit Speeding Penalty, Caution Driving, Restart Driving
   ENGINE                            Engine Power (Beta), Smooth Power, Short Track Power
   TIRES AND HANDLING                Tire Grip, Tire Breakaway, Tire Heat, Handling Balance, Superspeedway Balance, Superspeedway Stability
 Options > Display, LOOKS            Name Tag, Rival Tags, Lap Counter, Position Counter, Speedometer, Ticker, Ticker Sponsor Speed, Grille Debris
   QUALITY (Heat 5's own heading)    FSR 3, Frame Cap
   REPLAYS                           Caution Replay, Replay Length, On-Board Camera, Last Lap Wreck

1. MORE RACE LENGTHS
 Heat 5 offers 2, 3, 4, 7, 13, 25, 50 and 100 % race lengths. This adds 30, 35, 40 ... 95 %, in every race length menu (Quick Race,
 Championship, Career, multiplayer lobby), and 125, 150, 175 and 200 % (new in 1.7; never more than 1000 laps). Laps are rounded half up (.5 and above up), at least 1 lap.
 Note: a race set to e.g. 30 % needs this mod - set the length back to a stock one before removing it. In an online lobby a player
 without the mod can't use 30-95 % or more than 100 %. No race longer than 100 % has been tried yet.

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
 Options > Driving, heading PIT ROAD AND CAUTIONS, and Options > Gameplay (Start/Restart Speed):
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

3b. PIT ROAD DRIVING - Options > Driving, heading PIT ROAD AND CAUTIONS
   Pit Road Driving           Automatic (Heat 5's own way, THE DEFAULT): the game drives your car on pit road.
                              Manual + Limiter: you drive, the car is held to the pit speed.
                              Manual: you drive and watch your own speed.
   Pit Exit Driving           You Drive (default) or Automatic: who drives out after the stop, in both Manual settings.
   Pit Exit Speeding Penalty  On (default) or Off: whether speeding on the way out counts. Only with Manual and You Drive.
   Pit Speeding Tolerance     1, 2, 3, 5, 7, 10, 15 or 20 mph over the limit before it is speeding. 5 (default) is Heat 5's own. Only with Manual.
 In both Manual settings the game still parks the car: it takes over about 16 m before your stall. The adjustments menu (fuel, tires,
 repair ...) opens while you drive in during a race, the speedometer stays on, and "PIT LIMIT" shows above it (red = over your tolerance).
 SPEEDING in Manual gives one 15 second penalty, served in your stall at this stop. Speeding on the way out, or without making a stop, is served at your next one.
 If you slide onto pit road in a spin, your speed on the way in isn't checked (new in 1.7).
 If you come in too far beside your stall, the game keeps trying to park the car until the stall is behind you (new in 1.7).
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
 a temper per driver (how fast they get annoyed, used by AI Retaliation) and "Even skill": one click makes all drivers equally fast
 (in a multi-class race it also removes the speed gap between the classes).
 driverratings.txt: one line per driver, "persona_id = 80" (all track types) or "persona_id = short,intermediate,superspeedway,road,dirt"
 with - for "the game's own". You can edit it by hand.
 DRIVER NAMES (new in 1.8): double-click a name in the editor (or press F2) and type the new one; empty it to get the game's own back. The first word is the first name, the
 rest the last name. Saved in <game>\H5TrackLoader\drivernames.txt. Names painted on the cars stay as they are.
 Verified in game: a driver set to 100 led a Charlotte race from a 22/100 rating. Special event categories (A-E) are not changed.

5. ENGINE POWER, GRIP AND HANDLING - Options > Driving, headings ENGINE and TIRES AND HANDLING
 Every row has an "About" help text on the right, like the game's own settings. Saved in <game>\H5TrackLoader\horsepower.txt.
   Engine Power (Beta)        100% (stock), 105 ... 200%, 250%, 300%, 400% or 500%. Every car gets it; the AI keeps up.
                              Still being worked on above 100%. 400% and 500%: expect very high speeds and wrecks, use them with
                              Tire Grip Auto, 300% or Impossible (and Short Track Power / Superspeedway Stability to tame Bristol and Daytona).
   Tire Grip                  Auto (grows with the power so the cars can still turn), Stock, 110% ... 300%, or Impossible (5x).
                              50% ... 90% for less grip than Heat 5 (your car slides, the AI slows down to match; not tried in a race yet).
   Tire Breakaway             Stock, Snappy or Very Snappy: past the limit your tires lose grip, so a slide can turn into a spin.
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

6. MORE DRAFT EFFECT CHOICES - Options > Driving, DRAFT EFFECT (Super Speedways / Other Tracks)
 0x (Off), 0.25x, 0.5x, Lowest, Low, Normal, High, 1.5x, 2x, 2.5x, 3x, 4x, 5x. The multipliers are Normal times that number.
 Single player only (the online lobby keeps Heat 5's four). Set both rows back to a stock choice before removing the mod. Not tried in a race yet.

7. FIELD SIZE - Options > Gameplay
 Field Size: Default (Heat 5's own field, up to 40 cars) or 10, 12 ... 38 Cars, you included. Applies to practice, qualifying and the
 race offline, from the next session. A smaller field drops AI cars from the end of the entry list (never your car). Off in multiplayer.
 A track that allows fewer cars keeps its own limit. Saved in <game>\H5TrackLoader\field_size.txt (field = 0 for Default, or 2-40).
 Tried in game: a 30-car race at Monza ("field: 40 -> 30 cars" in field_size.log).
 Duplicate Cars (new in 1.7): Allowed (default), One Per Number, One Per Driver or One Of Each. When a season has a car number or a driver twice, the extra AI
 cars are left out. Your car always stays. Leave it on Allowed for multi-class races, where classes share numbers.

8. AI DRIVERS - Options > Driving, heading AI SETTINGS. Offline races only, OFF until you turn them on, except AI Pit Strategy.
   AI Pace          90% to 115%, 100% = normal: how fast the AI drives on top of the difficulty. One step is about 0.3 seconds on a 30 second
                    lap. For when you are too quick for the AI at 105, for example with less Tire Grip. Takes effect from the next session.
   AI Mistakes      Off / A Few / Some / A Lot: about 3 / 8 / 16 times in a race a car gets loose, runs wide or moves over when it isn't clear.
                    Rare early on, most likely in the closing laps and for cars under pressure near the front.
   AI Aggression    Off / Low / Medium / High: drivers leave less room and lean on others as the laps run down and the closer to the front.
   AI Retaliation   Off / Low / Medium / High: drivers remember who was rough with them (hits, squeezing into the wall, pushing off the line), you or
                    another AI car, and pay it back (no limit per race any more since 1.6). A slower or lapped car that holds them up makes them angry too. Every driver has a character of their own. Drafting, pushing,
                    letting faster cars by and clean racing make friends, who push you and give you room.
   Rival Tags       Off / Tags Only / Tags + Alerts (default, but nothing shows while AI Retaliation is off): the number and word on the nameplate of the car ahead (-100 Rival ... 0 Neutral ... +100 Friend),
                    who is after you and how far away. Alerts adds a card when a driver's opinion of you changes. Needs AI Retaliation.
   Payback Cooldown Default (about 30 seconds) or 5 seconds to 5 minutes: how long a driver waits before he tries again. Needs AI Retaliation.
   Quick Race Mood  what everybody thinks of you when a quick race starts: Fan Favorite (+100, never drops), Clean Driver (+50), Neutral (default),
                    Rough Driver (-50) or Hocevar (all of them after you, all race long). Needs AI Retaliation.
   AI Pit Strategy  (new in 1.7) On (THE DEFAULT) or Off (stock): AI cars make their last stop early or late, and gamble with two or no tires for track position,
                    more so when a playoff spot or the title is at stake. Under a late caution some come in for tires while others stay out.
   (Rival Tags is in Options > Display, LOOKS.)
 DESPERATION (new in 1.7, part of AI Aggression): late in a career or championship race, drivers near the cut line, in need of a win or close in the title race
 take more risks, and may push you or each other out of the way.
 TEAMMATES (new in 1.7, part of AI Retaliation) start friendlier, and so do drivers of the same make, but less.
 A driver who gets loose and slides into somebody is no longer angry at the car he hit (new in 1.7).
 CAREER AND CHAMPIONSHIP: drivers remember you. The level at the end of a race decides the number they start the next one with:
   Rival -80, Angry -60, Annoyed -25, Neutral 0, Friendly +40, Friend +80.
 In a career Heat 5's own friends and rivals get the numbers of the race, the drivers' social media messages follow from their level (whoever still
 owes you a payback always sends a mean one), and your answers count: a kind one +25, a rude one -20 or -40.
 THIS CHANGES YOUR CAREER SAVE, only with AI Retaliation on. NOT TRIED IN A CAREER RACE YET: copy the folder SaveData in
 C:\Users\<you>\NASCAR Heat 5 first. Championships keep the numbers in <game>\H5TrackLoader\rivals.txt.
 Damaged AI cars pit for repairs at the next caution. Offline, always on, no setting.

9. RACE - Options > Gameplay, under Heat 5's own race settings. Offline only.
   Pace Lap          (new in 1.8) Off (default) or On: the field rolls at pace speed for much longer before the green at the start of a race: most of a lap on big
                     tracks, about half a lap at Bristol, no more than before on the shortest. Skip the intro to see it. Restart Driving also decides who drives your car on it.
   Start Formation   2 Wide (default), Single File, 3 Wide or 4 Wide, for the start and every restart, as many rows as fit the track.
                     2000s (new in 1.7): two by two at the start; at restarts the lead lap lines up single file on the outside and the lapped cars on the inside, as in
                     NASCAR until 2009. The free pass and waved-around cars get a lap back: to the tail when that puts them on the lead lap, else to the inside. With 10 laps or less to go everybody is in one line, lead lap in front.
                     The All-Star Races and Late Model races keep their own restarts.
   Road Course Pole  Left (default, as in stock Heat 5) / Right: the side the pole sitter starts on at road courses; the whole grid changes sides. Not with Single File.
   Big Wrecks        Off (default) / Some / A Lot: AI cars that are hit hard lose control instead of bouncing off, so a wreck can grow. It builds up
                     over the race. Expect more cautions. New in 1.7: drivers who come up on a wreck may panic (freeze, lock up, swerve or go for the gap).
   Crash Limiter     On (THE DEFAULT) or Off (stock): a hit or a squeeze can't throw a car high into the air or spin it like a top. Your car too.
                     New in 1.7: a car that does fly or roll comes down sooner, and only once in a wreck.
   AI DNFs           Off (default) / Some / A Lot: badly wrecked cars and blown engines drop out. They limp to the pits, or bring out a caution when they can't move,
                     and are not in the line-up after it. Some: at most a fifth of the field, never more than 8. A Lot: no limit any more (new in 1.7), down to
                     you and three AI cars. Heat 5's own Mechanical Failures setting makes blown engines rarer, more frequent or turns them off.
   Damage Policy     (new in 1.7) which NASCAR rule decides whether a wrecked AI car may come back out, laps down. Needs AI DNFs.
                       2025 DVP (default): seven minutes on pit road, then the garage with no clock.
                       2017-2024 DVP: seven minutes on pit road; a car that needs longer or a tow is out.
                       Pre-DVP: any repair, no clock.
                     The minutes are scaled to the length of your race. Repairs on pit road are a patch: part of the damage stays. Back on track a car has three green laps
                     to reach minimum speed, or his race is over (Pre-DVP: back to the garage). In the lists with gaps, OFF is a car being repaired and OUT one that is out of the race.
   Repair After Garage (new in 1.7) On (default) or Off: the first stop after the garage repairs the rest, unless the car was hit again.
   Player Repairs    (new in 1.7) 100% (default, stock), 75%, 50%, 25% or Body Only: how much of your own car's damage the crew can repair in a race. Another stop repairs
                     more, but half as well as the one before. Needs damage in Heat 5's own settings.
   Choose Rule       (new in 1.7) 2020 All-Star (default: only in that race), All Ovals or Off: before a restart every driver chooses the inside or the outside lane.
                     When it is your turn, press left or right. All Ovals needs Start Formation on 2 Wide.
   Caution Calls     (new in 1.8) Heat 5 (default, stock) or Smart: race control looks first. A car that stands or crawls, or several in trouble together, bring the yellow:
                     after 2 to 5 seconds on the racing line, up to 20 on a road course when it is off the track and out of the way. A car that saves it or gets
                     going again brings none. Debris and cars that can't move still bring one.
   Racing to the Line (new in 1.8) Off (default) or On, as NASCAR did it until 2003: when a caution is called everybody races back to the line, and the yellow comes out when the
                     leader gets there. A lapped car that beats the leader to the line gets its lap back.
   Stage Cautions    (new in 1.7) Last 4 Laps (default, stock) or Last 10 Laps: a caution that close to the end of a stage ends the stage there. In a short race that is
                     nearly every caution.
   Stage Laps        (new in 1.8.5) Restored (default, stock) or Fixed: after a long stage caution Heat 5 gives the next stage its full length back, which makes the race longer.
                     Fixed = the stages and the race end on their planned laps; only overtime makes the race longer. A stage still gets at least two laps.
   Last Lap Cautions On (default) or Off: Off = no caution once the leader is on the last lap.
   Tire Failures     Off (default) / Rare / Some / Often: about 1 / 3 / 7 flat tires in a race for the whole field. Worn, hot or damaged tires and hits make
                     them likelier. A flat has hardly any grip: get to the pits. A failure can bring out a debris caution, if cautions are on.
                     In a race without pit stops your own tires are spared (new in 1.7).
                     The bang is made from the game's own sounds. A tire_blow.wav of your own in <game>\H5TrackLoader\sounds is used instead,
                     and a tire_flap.wav there is played while you drive on a flat (.mp3 and .ogg work too). See also 13.
   BRISTOL DIRT (new in 1.8): in the 2020 Cup race on the dirt it takes one more car in trouble for a yellow, light rubs no longer spin cars, and AI mistakes,
                     debris yellows and anger over a rub are rarer. Offline, always on.
   (The next two are in Options > Driving, PIT ROAD AND CAUTIONS.)
   Caution Driving   Automatic (default) or You Drive: you keep the car when the yellow comes out.
   Restart Driving   Automatic (default), Last 5 Seconds or Full 10 Seconds: you drive up to the green yourself, with the restart speed above the speedometer.

10. LOOKS, FSR 3 AND REPLAYS - Options > Display (new in 1.8: this page has "About" texts too, also for Heat 5's own rows)
   FSR 3             (new in 1.8) Off (default), Native AA, Quality, Balanced, Performance, Ultra Performance or Auto. AMD's upscaler draws the race smaller (1.5, 1.7, 2 or 3 times)
                     and builds the full picture from several frames, for more frames a second when the graphics card is the limit. With a full field the processor often
                     is, and then it gains little. Set Resolution to that of your screen. Native AA only smooths edges. Auto changes the size during the race so that the Frame Cap is
                     held (60 without a cap). Races only, not in split screen. Works on AMD, NVIDIA and Intel cards with full DirectX 11 (tried on AMD only so far); if yours
                     can't, the game draws its own picture and the About text says why. Upscaling only: it makes no extra frames.
   Frame Cap         (new in 1.8) Off (default), 30, 40, 45, 50, 60, 72, 75, 90, 120, 144 or Match Display (the refresh rate of your screen). Races only. V-Sync is off meanwhile.
   Name Tag          Heat 5 (default), Classic (a glowing balloon with the car number), Ignition, NASCAR '15 or Heat 2. With Rival Tags its edge or strip shows what
                     the driver thinks of you. Needs Heat 5's Car Identifiers.
   Lap Counter       Heat 5 (default), NASCAR 26, NASCAR 08, Thunder 2004 or Off (new in 1.7, for tickers that show the lap; the other pages still open).
   Position Counter  Heat 5 (default), NASCAR 26 (your position), NASCAR '15 (leader, car ahead, you, car behind) or Ignition (the seven cars around you).
   Speedometer       Heat 5 (default), NASCAR 26, NASCAR 09, NASCAR 08, Thunder 2004, and new in 1.7: Heat 2, Heat 3 and NASCAR 21.
   Ticker            Off (default) or the running order at the top of the screen as on TV: TNT 2001, 2004, 2007, 2009, 2013, SPEED 2008, ESPN 2008,
                     FOX 2013, 2016, 2020 or NBC 2015. New in 1.7: FOX 2001, NBC 2001, NBC 2005, ESPN 2011, The CW 2025, and as towers at the left
                     FOX 2018, NASCAR 2025 and FOX 2026. In the playoffs of a season the drivers still in are marked, as far as that network did it. Shows the logo of your series and the sponsors in your game. Only in races over laps.
   Ticker Sponsor Speed (new in 1.8) 3, 5, 10 (default), 15, 20, 30 or 60 seconds for each sponsor on the ticker.
   Grille Debris     Off (default) / Some / A Lot: wrappers, leaves and rubber on the nose, dirt after a trip through the grass, clay at Bristol Dirt, brake
                     dust around the wheels. Looks only.
   Caution Replay    Off (default), On or Cautions Only: after your pit choice a replay shows what brought the yellow out, up to the moment you advance to the
                     green, then the hit in slow motion and from on board, with the cars involved. When you pit, your stop comes after it. On also shows the finish before
                     the results. Any button skips it. One player, offline. New in 1.7: also at the end of a stage when there was a wreck; damage and tire marks appear when they
                     happened; working gauges on board; the other cars on pit road at your stop.
   Replay Length     Short (main replay only), Normal (default) or Long (slow motion and on board last 10 seconds each).
   On-Board Camera   (new in 1.7) Auto (default, another one each time), In Car, Helmet Cam, Hood Cam or Bumper Cam (front or rear, wherever the trouble is).
   Last Lap Wreck    On (default) or Off: a wreck on the last lap is shown after the replay of the finish. Only with Caution Replay on On.
 YOUR OWN PICTURES: .png, .jpg, .webm or .mp4 files in <game>\H5TrackLoader\replay_screens are shown between the parts of a replay instead of the loading screen (see
 READ ME.txt there; settings.txt is for videos with see-through parts). Round .png logos in <game>\H5TrackLoader\hud_logos join the ones on the NASCAR 08 lap card and
 the ticker. Make the folder hud_logos yourself.
 AS THEY RUN: in a career or championship the button for the lap times and the leaderboard has one more page: the points as the cars run now, with the
 playoff bubble near the end of the regular season and in each round, or the title race when there are no playoffs.

11. ALL TRACKS - every installed track with every series, on the single race track screen and in the
 championships you build yourself. Career, Heat 5's own championship schedules and multiplayer stay as they are.
 While a championship uses such a race: don't turn All Tracks off, remove this mod (or go back to 1.6), or uninstall one of its tracks. Heat 5 can't find the race any more then.
 Charlotte, Las Vegas, Richmond and Texas have a paved and a dirt track: two tracks in the builder, and the lists say "Charlotte Dirt" and so on.
 Dirt tracks have room for 24 cars (Eldora 32): in a championship the drivers lowest in the points stay home there. Not tried in a championship race yet.
 No row in the menu: it is on; <game>\H5TrackLoader\all_tracks.txt, on = 0 turns it off (game restart). dirt_ai = the pace of pavement AI cars on dirt.
 Raced: Cup cars at Jefferson, Red Ridge, Eldora, Solebury and Charlotte Dirt (24 to 32 cars). Not raced yet: dirt cars on pavement tracks, trucks at
 Jefferson, ARCA and IndyCar on dirt.
 With the separate Late Model mod installed, its 17 tracks are there for the other series too (new in 1.7). Raced: Cup cars at Hickory, Bowman Gray and Walnut Creek.

12. SPECIAL EVENTS (new in 1.7) - single race, Cup: further events at Daytona, Charlotte and Bristol (the game's own Cycle Event button)
   Daytona Duels + 500    (new in 1.8) qualifying with the whole field, then your Duel (60 laps, at night), then the 500 (200 laps). The two fastest qualifiers start the 500 in the first
                          row, Duel 1 fills the inside line and Duel 2 the outside line. The Duel you are not in is simulated. The race loads again between the parts. Leaving
                          during the Duel ends the event. What drivers think of you goes on from the Duel into the 500.
                          New in 1.8.1: also in Cup championships you build (Daytona). Only the 500 gives points.
   Busch Clash            75 laps at Daytona in two parts (25 + 50), 18 cars.
   2015 All-Star Race     Charlotte at night, 25 + 25 + 25 + 25 + 10 laps. After the fourth part the field is put in the order of the average finish and everybody
                          has to stop for four tires; the order off pit road is the order of the last restart. Only green laps count in the last part.
   2020 All-Star Race     Bristol, 55 + 35 + 35 + 15 laps, with the choose rule and the drivers' All-Star paint schemes. Only green laps count in the last part, with as many
                          green-white-checkered tries as it takes.
 At other race lengths the parts are scaled. FAN VOTE: with qualifying on, the whole field qualifies for both All-Star Races, the fastest 19 are in, and one more is
 drawn as the fan vote (you, if you miss the 19). The race loads once more after qualifying. A logo of your own: busch_clash.png, all_star_2015.png or all_star_2020.png in
 <game>\H5TrackLoader\special_events.

13. SOUNDS FROM YOUR OWN NASCAR '15 (new in 1.7, optional)
 tools\Nascar15Sounds takes "Boogity, boogity, boogity" for the green flag, the tire pop and the flat tire flapping out of your own copy of NASCAR '15 (PC). No sound of that
 game is in this download. How: the README.txt there. Your own recordings work too (calls.txt in H5TrackLoader\sounds\start_call). start_call = off in pit_road.txt turns the calls off.

14. LATE MODELS (new in 1.7) - with the separate Late Model mod, whose cars run on SRX Racing's physics engine
 Works there: pit road, caution and restart driving, AI mistakes, rivals and contact, tire failures, AI DNFs and repairs. AI Pit Strategy works under caution only.
 Not there: Pace Lap, Smart cautions, Racing to the Line, Pit Road Speed, Last Lap Cautions, Stage Cautions, Grille Debris, the caution for a car that can't move. FSR 3 has not been tried there.
 V1.6.1 and older could change the wrong values in those races, so update if you race Late Models.

WHAT IS IN HERE
 - files\H5TrackLoader\plugins\NH5Enhancements.dll   the plugin (H5 Core starts it)
 - tools\Heat5DriverRatings\                           the rating editor (copy it anywhere; it is not installed into the game)
 - tools\Nascar15Sounds\                              gets the start calls and tire sounds out of your own NASCAR '15 (see 13)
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

V1.8.5 - 31 December 2026
  - Changed: Engine Power is marked as BETA. It works as before, but handling above 100% is still being worked on, most of all from about 250% and at Daytona and Talladega.
    At 100% with the normal Draft Effect, cars handle as before.
  - Changed: at Daytona / Talladega with more power or draft the tires no longer give out under the extra load, for you and the AI. Above 200 mph the plugin takes over part of
    the cornering force, which should stop the wiggle in the turns. "hold_up = off" in horsepower.txt switches these handling changes off.
  - Changed: Big Wrecks above 205 mph: a light touch turns fewer cars around.
  - Changed: Racing to the Line: with 8 or more cars in a wreck, the yellow comes out at once.
  - New: Stage Laps (Options > Gameplay), Restored (default) or Fixed.
  - Fixed: the tickers could stay on 2 TO GO in races with stages.
  - Changed: longer gears at Jefferson and Richmond Dirt (All Tracks). A garage setup you saved there keeps the old gears until you load the default setup once.
  - Not driven yet: the last fix for the wiggle (checked by calculation only). Earlier versions still had spins and wrecks at 500% at Talladega. Not tried in a race yet: Stage Laps, the ticker fix, the new gears.

V1.8.1 - 30 December 2026
  - Fixed: stuck on the loading screen after a race. A Heat 5 bug: switching between the 2020 and 2022 seasons mixed up their custom championships, and one with a race that is not in the current season (or whose
    track was removed) crashed the save. It is now kept in the save, and hidden while the race is missing, unless you are racing it.
  - New: Daytona Duels + 500 in Cup championships you build (Daytona). Only the 500 gives points. Do not remove the plugin while such a championship is running.
  - Dirt tracks, offline: AI cars that are out pull off to the inside, or stop in their stall where the track has pit stops. Then they lose contact and disappear. A repaired car comes back.
  - Dirt tracks: drivers no longer get angry over normal sliding, and rubbing counts half.
  - Fixed: the INVOLVED box could list nearly the whole field on dirt. The list can be shorter on paved tracks too.
  - Fixed: 2022 driver photos on the mood card were cut off at the chin.
  Added to the 1.8.1 download later on 30 December:
  - New: laps led in the race results (column LED).
  - New: Road Course Pole (Options > Gameplay): Left (default, as in stock Heat 5) or Right, the side the pole sitter starts on at road courses. Offline.
  - Changed: races under six minutes have fewer blown tires, blown engines, AI mistakes and hard moves; nothing breaks by itself in the first two laps (a hit can still cost a tire).
  - Changed: on dirt, AI drivers only panic over wrecks close ahead and slow down when a tire goes; a car that is out stays solid and visible while it pulls off.
  - Changed: changing between the 2020 and 2022 seasons should load faster.
  - Not tried in the game yet: the save fix (checked outside the game with the game's own save code), the Duels in a championship, Road Course Pole on Right and the faster season change.

V1.8 - 30 December 2026
  - New: FSR 3 upscaling and Frame Cap (Options > Display, below Shadow Quality).
  - New: special event Daytona Duels + 500 (see 12).
  - New: Caution Calls Smart, Racing to the Line and Pace Lap (Options > Gameplay).
  - New: Ticker Sponsor Speed. "About" texts on Options > Display.
  - Driver Ratings editor 1.3: change the names of drivers (see 4).
  - Changed: fewer cautions in the 2020 Cup race on the Bristol dirt.
  - Fixed: pre-race stories in the Duels and the All-Star Races: a box could show "This is a Title" instead of a story (fixed in the 1.8 download later on 30 December, not raced yet).
  - In the works: FSR 4 support, for graphics cards that can run it. Not in 1.8, no date yet.
  - Not tried in a race yet: the final FSR 3 shaders (changed for older cards), NVIDIA, Intel and older graphics cards, Match Display, renamed drivers, moods going from the Duel into the 500, stages in the 500, a caution
    on the last lap with Racing to the Line, Pace Lap and Smart cautions at other tracks than Bristol Dirt.

V1.7 - 29 December 2026
  - New: special events: the Busch Clash and the 2015 and 2020 All-Star Races with their real formats and a fan vote (see 12).
  - New: AI Pit Strategy (on by default), Damage Policy, Repair After Garage, Player Repairs, Choose Rule, Stage Cautions, Duplicate Cars, On-Board Camera.
  - New: Start Formation 2000s: double-file start, single-file restarts with the lapped cars on the inside.
  - New: eight more tickers, some with playoff marks, Speedometer Heat 2, Heat 3 and NASCAR 21, Lap Counter Off.
  - New: race lengths 125, 150, 175 and 200 %.
  - New: works with the separate Late Model mod (see 14), and its tracks are open to every series.
  - New: start calls, with a tool that takes them out of your own NASCAR '15 (see 13).
  - Changed: AI DNFs on A Lot goes down to you and three AI cars; wrecked cars can come back out laps down. Drivers may panic near a wreck, get desperate late in a title race,
    and like their teammates better.
  - Changed: replays show damage and tire marks when they happen, working gauges on board and the other cars on pit road, and come after a wreck at a stage end too.
  - Fixed: a driver who got loose and hit you was angry at you for it.
  - Fixed: a speeding penalty after sliding onto pit road; a stop that didn't happen when you came in too far beside the stall; settings that need another one
    of the game's own are grey now.
  - Fixed: wrong values written into the physics engine in Late Model races.
  - Not tried in a race yet: the Busch Clash, a green-white-checkered finish in the All-Star Race, races over 100 %, the last 10 laps with 2000s restarts, most of the new tickers, the Heat 2 and Heat 3
    dials, and in Late Model races AI DNFs and damaged cars pitting.

V1.6.1 - 29 December 2026
  - Fixed: solid blocks instead of numbers in the speedometers, lap counters and tickers. The font is now checked and put back while you drive.
  - Fixed: the tracks All Tracks adds were missing when you build your own championship (see 11, with a warning).
  - Fixed: with a small Field Size the game could stop at a black screen just before the race (seen at Charlotte with 20 cars).
  - Fixed: tickers: the 2019 number instead of the 2020 one for some drivers (FOX 2020), laps to go in overtime (2 TO GO, then FINAL LAP) and on NBC 2015.
  - Fixed: in a championship of your own with a Round of 8 or more, a win now gets you into the playoffs / the next round if you are high enough in points.
    Heat 5 stores those rounds in the wrong order. Championships you already started are corrected when the game loads them.
  - Fixed: As They Run page: cut line in the wrong place in those championships, wrong names after flipping through the pages.
  - Fixed: white box on the results screen where the playoff logo belongs, in a championship of your own.

V1.6 - 27 December 2026
  - New: Caution Replay, Replay Length and Last Lap Wreck (Options > Display > REPLAYS), with your own pictures and short videos.
  - New: Ticker, Lap Counter, Position Counter and Speedometer styles, and three more Name Tags (Options > Display > LOOKS).
  - New: Big Wrecks, Crash Limiter (on by default), AI DNFs, Start Formation and Last Lap Cautions (Options > Gameplay).
  - New: AI Pace, Payback Cooldown and Quick Race Mood (Options > Driving > AI SETTINGS). As They Run page in a career or championship.
  - Changed: no limit on paybacks any more; drivers also get angry at slower and lapped cars that hold them up; more career messages.
  - Changed: with Tire Grip below Stock the AI slows down less than in 1.5.
  - Changed: the rows are now on three pages, next to Heat 5's own settings (see WHERE THE SETTINGS ARE). Your settings are kept.
  - Fixed: see-through or dead cars on the track after a restart.
  - Not tried in a race yet: As They Run, Quick Race Mood, AI Pace with low Tire Grip, 3 Wide on a short track, the caution for a car that can't move, some tickers.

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
            FSR 3: AMD FidelityFX Super Resolution 3.1 (MIT), based on FSR3Unity by Nico de Poel (MIT), see licenses\FSR3_LICENSE.txt.
            Harmony (MIT, licenses\) by Andreas Pardeike. H5 Core and the H5 Core modder's guide: the NASCAR Heat Modding community.
            NASCAR Heat 5: 704Games / Motorsport Games. A fan project, not affiliated with or endorsed by NASCAR or the game's makers.
