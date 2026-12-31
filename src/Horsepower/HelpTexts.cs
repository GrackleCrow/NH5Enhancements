// "About <setting>" texts for NH5 Enhancements' rows on Options > Driving (2026-12-19, tester
// ). The game's own rows get theirs from Options_DrivingSettings.help_dict through update_help_text (called when the
// selection moves): title "About " + row id, text from the dictionary. Our rows are not in it, so a postfix on update_help_text shows ours
// through the same HelpText panel (m_help_text.SetDisplay) when one of our rows is selected. Covers every row of this plugin.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MGI.UI.ElementControllers.MachElementControllers;
using UnityEngine;

namespace H5Horsepower
{
	internal static class HelpTexts
	{
		private static readonly Dictionary<string, string> s_text = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
		{
			{ "Super Speedways", "How strong the draft is at Daytona and Talladega. Lowest to High are Heat 5's own levels; the multipliers (0x, 0.25x and 0.5x to the left, 1.5x to 5x to the right) are Normal times that number - 0x is no draft, 2x is twice Normal." },
			{ "Other Tracks", "How strong the draft is at every track except Daytona and Talladega. Lowest to High are Heat 5's own levels; the multipliers (0x, 0.25x and 0.5x to the left, 1.5x to 5x to the right) are Normal times that number - 0x is no draft, 2x is twice Normal." },
			{ "Pit Road Speed", "The speed limit on pit road, for you and the AI. Default uses the track's own limit. No Limit removes it - no speeding penalties." },
			{ "Start/Restart Speed", "The pace car speed for starts and restarts. Same as Pit Road follows the Pit Road Speed setting (recommended). A different speed can cause a stall penalty on a green-flag stop, and stops under caution run at the restart speed." },
			{ "Pit Road Driving", "Who drives your car on pit road. Automatic: the game drives, as in stock Heat 5. Manual + Limiter: you drive and the car is held to the pit speed. Manual: you drive and watch your own speed. In both Manual settings the game still parks the car, from just before your stall. Offline only. Automatic greys out the pit exit and speeding settings, which only work in Manual." },
			{ "Pit Exit Driving", "Who drives out after the stop when Pit Road Driving is set to Manual or Manual + Limiter. You Drive: you get the car back in your stall. Automatic: the game drives you out and gives the car back at the end of pit road." },
			{ "Pit Exit Speeding Penalty", "On: speeding on the way out of the pits gets you one 15 second penalty, served at your next stop. Off: no penalty on the way out; speeding on the way in still counts. Only used when Pit Road Driving is Manual and Pit Exit Driving is You Drive." },
			{ "Pit Speeding Tolerance", "How far over the limit you can go before it counts as speeding. Lower is stricter; 5 MPH is Heat 5's own. The pit limit above your speedometer turns red at that point. Only used when Pit Road Driving is Manual." },
			{ "Start Formation", "How the field lines up for the start and for every restart. 2 Wide: as in stock Heat 5. Single File, 3 Wide and 4 Wide change it for every car, yours too. On a narrow track you get as many rows as fit, so 4 Wide can become 3 or 2 there. 2000s: the start is two by two, but at restarts the lead lap lines up single file on the outside and the lapped cars beside them on the inside, as in NASCAR until 2009; with 10 laps or less to go everybody is in one line, lead lap in front. The All-Star Races and the Late Models on SRX's engine keep their own restarts. It is used from the next start or restart. Offline races only." },
			{ "AI Pit Strategy", "On: the AI cars do not all pit the same way. Some make their last stop early, with just enough fuel to reach the end, others run it nearly dry. Some gamble on two tires or none to gain track position, more so when a playoff spot or the title is at stake, and under a late caution some come in for tires while others stay out. Off: as in stock Heat 5. Offline races only." },
			{ "Road Course Pole", "The side of the track the pole sitter starts on at road courses. Left: as in stock Heat 5, which lines up every track like an oval. Right: the whole grid changes sides, so P1, P3, P5 and so on are on the right, at the start and at restarts. Ovals stay as they are. Greyed out when Start Formation is Single File. Offline races only. Not with the Late Models on SRX's engine." },
			{ "Choose Rule", "Every driver chooses the inside or the outside lane for a restart, in running order. After your pit choice a screen shows the lanes filling up; when it is your turn, press left or right. If you wait too long, your crew chief chooses. All Ovals: at every restart on an oval, with Start Formation on 2 Wide. 2020 All-Star: only in that race. Offline, one player." },
			{ "Player Repairs", "How much of the damage to your own car the pit crew can repair in a race. 100%: as in stock Heat 5, everything. 75%, 50% and 25%: that much of new damage. Every further stop repairs more of what is left, but half as well as the one before: 50%, then 25%, then 12.5%. Body Only: the bodywork is repaired fully, engine and radiator damage stays. Bent wheels are always straightened and a blown engine always runs again, with less power. Practice and qualifying repair everything. Needs damage in the game's own settings. Offline races only." },
			{ "Repair After Garage", "What happens to the damage a garage repair leaves on an AI car. On: the first pit stop after the garage, under green or a caution, repairs the car fully, unless it was damaged again in the meantime. Off: that damage stays for the rest of the race. A patch from pit road always stays a patch. Needs AI DNFs and a Damage Policy that lets cars return from the garage." },
			{ "Damage Policy", "Which NASCAR rule decides whether a wrecked AI car may come back out, laps down. Pre-DVP: as before 2017, any repair on pit road or in the garage, no clock. 2017-2024 DVP: seven minutes to fix the car on pit road, and a car that needs longer or a tow is out of the race. 2025 DVP: seven minutes on pit road, then the garage with no clock; towed cars may come back too. Pit road repairs are only a patch: the car keeps part of its damage for the rest of the race and is slower. The garage repairs nearly everything, but the way there and back costs time, more with a tow. Back on track he has three green laps to reach minimum speed, or his race is over (before 2017: he goes to the garage). The minutes are scaled to the length of your race. Worse damage takes longer and is less likely to be fixed; drivers fighting for points try harder. Cars that are hurt but keep running follow the same rule at their pit stops: scrapes are fixed, bigger damage is only patched, and what needs longer than the clock goes to the garage (2017-2024: out of the race). In the lists with gaps, OFF is a car that is being repaired and OUT one that is out of the race. Needs AI DNFs. Your own car is not affected. Offline races only." },
			{ "AI DNFs", "AI cars that drop out of the race. Off: as in stock Heat 5, a wrecked AI car is repaired and carries on. Some and A Lot: badly wrecked cars may be done for the day, the worse the damage the likelier, and now and then an engine lets go in smoke, not in the first two laps; the game's own Mechanical Failures setting makes that rarer, more frequent or turns it off. They limp back to the pits and park there, or bring out a caution when the car cannot move any more, and are not in the lineup after the caution. Damage Policy decides whether a wrecked car may be repaired and come back out. Some: at most a fifth of the field, and never more than 8. A Lot: no limit, with enough big crashes only you and three AI cars are left. Your own car is not affected. Offline races only." },
			{ "Replay Length", "Short: only the main replay, up to your button press.\n\nNormal: after it the hit in slow motion and a clip from on board a car.\n\nLong: those two clips last 10 seconds each.\n\nAny button still skips it." },
			{ "On-Board Camera", "Where the on-board clip of a replay is filmed.\n\nAuto: another camera each time.\n\nIn Car: over the driver's shoulder.\n\nHelmet Cam: the driver's eyes, shaking and all.\n\nHood Cam: over the hood.\n\nBumper Cam: front or rear, it swaps toward the trouble.\n\nNot used when Replay Length is Short." },
			{ "Last Lap Wreck", "On: when cars wreck on the last lap, the replay of the finish goes on with that wreck, with the same clips as under a caution. Off: only the finish." },
			{ "Crash Limiter", "On: a hit, or being squeezed in a wreck, can no longer throw a car high into the air, tip it over at one blow or spin it like a top. Cars still slide, spin and pile up. Off: as in stock Heat 5. A car that does fly or roll comes down sooner, and only takes off once in a wreck. Your car too. Offline races only." },
			{ "Stage Laps", "What happens when the caution after a stage takes a good part of the next stage. Restored: as in stock Heat 5, that stage gets its full length back at the green, and the race gets longer by as many laps. Fixed: the stages and the race end on their planned laps, and only overtime makes the race longer. If fewer than two laps are left in the stage, it still gets two. Shows most in short races. The All-Star events have their own rules. Offline races only. Needs yellow flags and stages in Heat 5's own settings." },
			{ "Stage Cautions", "When a caution comes out close to the end of a stage, the stage ends there. Last 4 Laps: as in stock Heat 5. Last 10 Laps: already when 10 laps or fewer are left in the stage. The next stage then starts early and still ends on its planned lap. The final stage is not changed. In short races a stage may be little longer than 10 laps, so nearly every caution ends it. Offline races only. Needs yellow flags and stages in Heat 5's own settings." },
			{ "Caution Calls", "When a wreck brings out a caution. Heat 5: as in the stock game, any car in trouble, even if it drives on a moment later. Smart: race control looks first. A car that stands or crawls, or several cars in trouble together, bring the yellow; how long it may stand depends on the track and on where it is: 2 to 5 seconds on the racing line, up to 20 on a road course when it is off the track and out of the way; a car that saves it or gets going again brings none. Debris and cars that cannot move still bring one. Offline races; needs yellow flags in Heat 5's own Flags setting. Not with the Late Models." },
			{ "Racing to the Line", "On: as NASCAR did until 2003. When a caution is called everybody races back to the start/finish line first; the yellow comes out when the leader gets there, and a lapped car that beats the leader to the line gets its lap back. With 8 cars or more in a wreck the yellow comes out at once. Off: the field is frozen at once, as in stock Heat 5. Offline races; needs yellow flags in Heat 5's own Flags setting. Not with the Late Models." },
			{ "Pace Lap", "On: the field rolls at pace speed for much longer before the green flag at the start of a race: most of a lap on big tracks, about half a lap at Bristol, no more than before on the shortest. Skip the intro to see it. Restart Driving also decides who drives your car on it. Off: a few seconds, as in stock Heat 5. Offline races. Not with the Late Models." },
			{ "Last Lap Cautions", "On: as in stock Heat 5, a caution on the last lap ends the race and everybody finishes where he is. Off: once the leader starts the last lap no caution comes out, whatever happens behind him, and the race is run to the finish line. A caution before that is not changed. Offline races only. Needs yellow flags in Heat 5's own Flags setting." },
			{ "Caution Driving", "Who drives your car on the track under caution. Automatic: the game drives, as in stock Heat 5. You Drive: you keep the car when the yellow comes out. Your place in the running order is frozen until the restart. Offline, one player only. Needs yellow flags or stages in Heat 5's own settings." },
			{ "Caution Replay", "On: after you pick your pit option under caution, a replay shows what brought the yellow out and goes on up to the moment you advance to the green flag, then the hit again in slow motion and from on board the car that was thrown about the most, with a list of who was in it. When you pit, your stop is shown after it. At the end of a stage: only if there was a wreck, and your stop. After the race the finish is shown before the results (not with Cautions Only). Your own pictures and short videos for it go into H5TrackLoader\\replay_screens. Press any button to skip it. The race waits while it runs. Offline, one player only." },
			{ "Restart Driving", "Who drives in the 10 seconds before a restart. Automatic: you get the car back at the green, as in stock Heat 5. Last 5 Seconds or Full 10 Seconds: you drive up to the green yourself, so hold your row and the restart speed shown above your speedometer (red = more than 5 mph over). Offline, one player only. Needs yellow flags or stages in Heat 5's own settings." },
			{ "Engine Power", "Beta: above 100% the handling is still being worked on, most of all from about 250% and at Daytona and Talladega. Engine power and torque of every car, as a percentage of Heat 5's own. Takes effect from the next session. Tire Grip, Gearing and AI Cars follow it. At 100% Smooth Power and Short Track Power are greyed out: there is no extra power to shape." },
			{ "Tire Grip", "Tire grip of the cars. Auto raises it with the engine power, so the corners keep up with the straights. Stock keeps Heat 5's grip, or pick a percentage. Below Stock your car slides more, takes longer to stop and spins its tires easier, and the AI cars slow down to match (AI Pace fine-tunes that). Impossible is 5x grip: the car stays planted almost whatever you do." },
			{ "Tire Breakaway", "How suddenly your tires let go past their limit. Stock: they slide but never lose more grip, as in Heat 5. Snappy and Very Snappy: past the limit the grip drops, so a slide you do not catch turns into a spin. Your car only. Takes effect from the next session." },
			{ "Tire Failures", "Tires can go flat during a race, yours and the AI's. Worn tires are likelier to go, and so are hot ones and a corner with body damage. Hitting the wall or another car can cut a tire: it may go right away or some laps later. You hear it when one goes. A flat has hardly any grip, so slow down and get to the pits: new tires fix it. A failure can leave debris and bring out a caution, if cautions are on. Rare is about 1 in a race, Some about 3, Often about 7, for the whole field, and more when there is a lot of contact. Races under six minutes have fewer, and in the first two laps only a hit can cost a tire. Offline races only, never under caution." },
			{ "AI Pace", "How fast the AI cars drive, on top of the game's difficulty. 100% is normal. Each step is about 1% of speed, roughly 0.3 seconds on a 30 second lap. Raise it if you are too quick for the AI even at difficulty 105, for example with less Tire Grip or more Engine Power. Go up a few steps at a time: far above 100% the AI may miss corners. Takes effect from the next session." },
			{ "Big Wrecks", "AI cars that take a hard hit lose grip for a moment and need longer to get going again, and some of them come around, so a wreck can grow instead of the cars bouncing off each other. Cars also slide off each other less, yours too; that part counts from the next time a track loads. Drivers who come up on a wreck may lose their head: they freeze, lock up, swerve too hard or go for the gap. Light bumps and pushes in the draft change nothing, and on road courses it takes a harder hit. Some: now and then a bigger wreck. A Lot: many hard hits end in one, so expect more cautions. Like AI Mistakes it builds up over the race: early on most cars catch themselves, in the closing laps a hit is about four times as likely to turn a car around. Your car is driven as before. Offline races only." },
			{ "AI Mistakes", "AI cars make mistakes now and then: they get loose in the middle of a corner, run wide, move over when they are not clear of the car beside them, yours too, turn another AI car round at its rear corner, or save a slide too hard and shoot up the track. A Few is about 3 in a race, Some about 8, A Lot about 16; races under six minutes have fewer. They are rare early on and most likely in the closing laps, above all for cars under pressure near the front. Not every one ends in a wreck. Offline races only, never under caution." },
			{ "AI Aggression", "How hard the AI races for position. As the laps run down, and the closer to the front, drivers get less patient and leave less room. A car close behind pushes to catch the one ahead; once it is right there it may not lift and hits it, or lean on it door to door, yours too. One that is too far back holds its place. Low is about 2 hard moves in a race, Medium about 5, High about 10, plus the fight for the win at the end. In a career or championship, drivers near the cut line, in need of a win or close in the title race get desperate late, and may push you or each other out of the way. Offline races only." },
			{ "AI Retaliation", "Drivers remember who was rough with them, you or another AI car. Hitting a car, pushing it off its line, into the wall or holding it up makes the driver angry; the blame goes to whoever was moving into the other car. An angry driver is hard to pass. Hit one too hard or too often and he stays after you until he has paid you back, hardest on the short tracks. He is a little calmer after that, but favors are what wins him back, and a caution does not make him forget. Every driver has his own temper, which the Heat 5 Driver Ratings program can set. Low, Medium, High: how little it takes to set them off, and how hard they hit you. There is no limit on paybacks. In a career, what they think of you is saved and they write to you about it. Offline races only. Off also stops blocking and help from friends, and greys out Payback Cooldown, Rival Tags and Quick Race Mood." },
			{ "Payback Cooldown", "How long a driver waits after a payback attempt before he can try another one, on you or on another AI car. It counts from the end of the attempt, hit or miss. Default: about 30 seconds after going after you, 12 to 20 after a miss, 90 between two AI cars. He only tries again if he is still angry enough and close to the car." },
			{ "Quick Race Mood", "What all drivers think of you when a quick race starts. Fan Favorite: everybody at +100, and it never drops. Clean Driver: +50. Neutral: 0. Rough Driver: -50. Hocevar: everybody is after you all race long, and never cools down. With Clean Driver and Rough Driver the numbers still go up and down with what you do, and slowly come back to where they started. A change counts from the next race or restart. Needs AI Retaliation. Careers and championships are not changed." },
			{ "Rival Tags", "Shows what the driver ahead thinks of you, on his nameplate: from -100, Rival, who will pay you back, to +100, Friend, who mostly leaves you alone. A friend pushes you on the straights, moves over when you have a run on him and gives you more room. A rival does the opposite. Rough driving costs points. Racing close and clean earns them. So does drafting, pushing somebody, most of all on a restart or past another car, letting a faster car by, and opening the door: you pass a car and he follows you through. The tag of a driver who is after you stays up to about 330 feet away, even with cars in between. He also stands in red above your speedometer with the distance, the two closest ones, until the grudge is settled. Teammates start friendlier, and so do drivers of the same make, but less. In a career or championship they remember you: each driver starts the next race at the number of his level. In a quick race they start as set in Quick Race Mood. Tags + Alerts also shows a card with the driver's photo above your speedometer when his opinion of you goes up or down. Needs AI Retaliation. The tag on the nameplate also needs Heat 5's Car Identifiers." },
			{ "Name Tag", "The tag over the car ahead of you. Heat 5: the game's own plate with position and name. Classic: a glowing balloon with the car number, as in older NASCAR games. NASCAR '15: just number and name. Heat 2: the flat plate of Heat Evolution and Heat 2. Ignition: position, number, name and the gap in seconds, like the running order of that game. With Rival Tags on, the balloon's edge shows what the driver thinks of you: blue is neutral, green is friendly, yellow is annoyed, orange to red is angry, and a blinking red glow means he is after you. Needs the names above the cars turned on in the game. Needs Heat 5's Car Identifiers." },
			{ "Position Counter", "Heat 5: the game's own counter at the top right. NASCAR '15: the leader, the car ahead of you, you in red and the car behind you, with the time to each. Ignition: a table with the seven cars around you, their numbers, names and the gap in seconds. NASCAR 26: a box with your position and the number of cars." },
			{ "Lap Counter", "Off: no lap counter, for tickers that show the lap; car condition, lap times and the other pages still open as usual. Heat 5: the game's own lap counter at the top left. Thunder 2004: a card with a light in the color of the flag, your position and the lap. NASCAR 08: a card with a round logo, your position and the lap. NASCAR 26: a panel with the logo of the race, the lap and the laps of the whole race, and below it the lap of the stage or the last 10 laps to go." },
			{ "Speedometer", "Heat 5: the game's own speedometer. Thunder 2004: a dial with draft meter and fuel. NASCAR 08: a dial with lights for low fuel, heat, engine and tires. NASCAR 09: speed, gear, revs, lap and position in one panel. Heat 2: the glowing dial of Heat Evolution and Heat 2. Heat 3: a blue dial with the speed in a ring that turns red at the limit. NASCAR 21: Ignition's bent rev band with shift lights, oil and water temperature, tires and fuel. NASCAR 26: a panel with revs, gear, speed and a draft sign. NASCAR 09 takes the place of Heat 5's lap and position counters; other counters you picked stay." },
			{ "Ticker", "The running order as on TV. Most scroll through a bar at the top. NBC 2001, NBC 2015 and FOX 2016 turn pages. FOX 2018, NASCAR 2025 and FOX 2026 are towers at the left: the top 10 stay, the others turn pages below. The CW 2025 shows 25 cars at once at the top. With gaps: TNT 2004 to 2009, NBC, ESPN 2008, the towers and The CW. TNT 2001: speeds. SPEED 2008: green for places gained in the last lap, yellow for lost. In the playoffs of a season the drivers still in are marked as that network did it: yellow at NBC, TNT 2004 and ESPN, white at NASCAR 2025 and FOX 2020, blue at The CW. FOX, SPEED and the later TNT had no playoff races and no mark. The other displays move out of the way. Off: no ticker." },
			{ "Ticker Sponsor Speed", "How long the ticker shows a sponsor before the next one comes. For your own sponsors, put PNG pictures into H5TrackLoader\\hud_logos in the game folder. Greyed out with tickers that have no sponsor: FOX 2001, FOX 2013, FOX 2016, NASCAR 2025 and The CW 2025." },
			{ "Grille Debris", "Wrappers, leaves and bits of tire rubber collect on the nose of the cars as they run, and come off at a pit stop. Driving through a wreck adds bits of other cars, more if you hit something. Driving through grass or dirt leaves a coat of soil on the car: grille, nose, low on the sides, behind the wheels and the tail. At Bristol Dirt the clay packs on the lower front. Hard braking leaves grey brake dust and black rubber around the wheels and low on the doors: a lot at Martinsville and on road courses, hardly any on the big ovals. The crew cleans only the intake opening, the rest stays dirty, also after a caution. Tuck in close behind another car to make the loose pieces fall off. Some is about one piece every 5 miles, A Lot about three times as many. Looks only: it does not change how the car runs. Offline only." },
			// Options > Display: the rows of the game itself and of H5 Core (this page has no texts of its own)
			{ "Resolution", "The size of the picture the game draws, in pixels. The size of your screen gives the sharpest picture; a smaller one is easier on the graphics chip. With FSR 3 on, keep this at the size of your screen and let FSR 3 save the work." },
			{ "Fullscreen", "On: the game fills the whole screen. Off: it runs in a window of the size set under Resolution." },
			{ "VSync", "Makes the game wait for the screen before it shows the next picture, so the picture does not tear. Every VBlank: up to the refresh rate of the screen. Every other VBlank: up to half of it. During a race it is off while a Frame Cap is set." },
			{ "Screen Number", "Which screen the game opens on if you have more than one." },
			{ "Screen Adjustment", "Makes the picture smaller if its edges are cut off on a TV." },
			{ "Quality", "Sets Antialiasing, Bloom, Replay Depth of Field and Shadow Quality together: Low, Medium or High. Pick Custom to set each of them yourself. It does not change FSR 3 or Frame Cap." },
			{ "Antialiasing", "Smooths jagged edges on cars, fences and lines. FSR 3 does this itself and takes its place in a race. Can be changed when Quality is on Custom." },
			{ "Bloom", "The glow around bright things such as the sun, lights and reflections. Can be changed when Quality is on Custom." },
			{ "Replay Depth of Field", "Blurs what is far from the car in replays, as a TV camera does. It does not change the picture while you drive. Can be changed when Quality is on Custom." },
			{ "Shadow Quality", "How sharp the shadows are and how far away they are drawn. Lower is easier on the PC. Can be changed when Quality is on Custom. Shadows under H5TL Enhancements takes its place when it is on High or Ultra." },
			{ "Motion Blur", "Smears the picture with speed. Off gives a clearer view of the track." },
			{ "Sky", "Game Skies: the still sky pictures of Heat 5. Animated: a sky with moving clouds and a sun that matches the light. Animated + Day-Night: the sun also moves during the race, and evening races run into the night. Used from the next session on." },
			{ "Clouds", "How many clouds the animated sky has. Random picks something different for each session. Needs Sky on Animated." },
			{ "Cloud Movement", "How fast the clouds move across the animated sky. Needs Sky on Animated." },
			{ "Cloud Changes", "Lets the clouds get thicker or thinner during a race: not at all, a little or a lot. Needs Sky on Animated." },
			{ "Sunset", "The colors of the animated sky in the evening. Natural, a warm Golden Hour, a pink and blue Cotton Candy, or a Random one. Needs Sky on Animated." },
			{ "Shadows", "Game: the shadows as set under Shadow Quality. High and Ultra: sharper shadows around the camera and shadows that reach farther, at the cost of some speed." },
			{ "Sun Rays", "Rays of light when you look toward the sun. Off, Subtle or Strong." },
			{ "FSR 3", "AMD FSR 3 draws the race smaller and builds the full picture from several frames, for a higher frame rate. Quality draws 1.5 times smaller, Balanced 1.7, Performance 2, Ultra Performance 3 (for 1440p and 4K screens). Auto changes the size during the race so the Frame Cap is held (60 if there is no cap). For a sharp picture set Resolution to that of your screen. Native AA draws at full size and only smooths edges: better looks, no gain in speed. It replaces the game's anti-aliasing. Not used in split screen. It helps when the graphics chip is the limit; with a full field the processor often is." },
			{ "Frame Cap", "The most frames a second in a race. A cap you can hold all the time feels smoother than a higher rate that jumps, and saves battery. Match Display uses the refresh rate of your screen, 144 on a 144 Hz screen for example. With FSR 3 on Auto it is also the frame rate that Auto aims for; with Match Display it settles for a lower one if your PC cannot reach the rate of the screen. V-Sync is off while a cap is on. Menus are not capped." },
			{ "Gearing", "Auto makes the final drive longer as the engine power goes up, so the engine does not hit the rev limiter early. Stock uses the setup's own gearing." },
			{ "Smooth Power", "Keeps the full extra power for top speed but gives less of the extra torque at low revs, so the rear does not snap around when you get on the throttle off a corner. Off: torque goes up as much as the power. Mild and Strong soften it more." },
			{ "Short Track Power", "Short tracks only (Bristol, Martinsville, Richmond ...). Higher levels give the engine less of the extra power there, so the rear does not spin out on throttle. At 300%: Full 300%, Mild 228%, Strong 173%, Max 132%. The AI and the gearing follow the same power." },
			{ "Superspeedway Stability", "Daytona and Talladega only. Higher levels give the restrictor-plate engines less of the extra power and add downforce, to stop spins at very high speed. The AI follows the same power." },
			{ "Player Grip", "The AI cars drive on Heat 5's simpler tire model, which grips more than yours. Match AI gives your tires the same grip, so you can run the AI's line at its speed. Stock keeps Heat 5's." },
			{ "Player Physics", "Lite puts your car on the simple physics model the AI cars use. It is very twitchy to drive - Full Sim is recommended." },
			{ "Handling Balance", "Moves grip to the front or the rear of your car (Daytona / Talladega use Superspeedway Balance). Front: turns in more, less understeer (tight). Rear: more stable, less oversteer (loose)." },
			{ "Superspeedway Balance", "Handling Balance for Daytona and Talladega only - used there in its place. Rear plants the back of the car so it stays put flat out; Front helps it turn." },
			{ "Tire Heat", "How fast the tires heat up. Stock is Heat 5's own. Capped stops the hottest tires (usually the right rear) from heating faster than the left front normally does; Capped Low holds them lower still. Tires that already run cool stay as they are. Low and Lower cool all four tires; Auto lowers all of them as Tire Grip goes up." },
			{ "Player Setup", "Same as AI gives your car the setup the AI cars use, in place of your garage setup. Your gearing still follows the Gearing setting." },
			{ "Duplicate Cars", "What happens when a season has the same car number or the same driver twice. Allowed: the field stays as the game makes it. One Per Number, One Per Driver or One Of Each: the extra AI cars are left out, so the field can get smaller. Your car always stays. From the next session, off in multiplayer. Leave it on Allowed for multi-class races, where classes share numbers." },
			{ "Field Size", "How many cars race, you included, in every offline session from the next one: practice, qualifying and the race. Default is Heat 5's own field (up to 40). A smaller field drops AI cars from the end of the entry list. Off in multiplayer. A track that allows fewer cars keeps its own limit." },
			{ "AI Cars", "Follow Power makes the AI drive faster to match the Engine Power setting, so it keeps up. Off keeps the AI's normal pace." },
		};

		private sealed class Panel { public MethodInfo sel, show; public FieldInfo help, anim; }
		private static readonly Dictionary<Type, Panel> s_panels = new Dictionary<Type, Panel>();      // Driving, and since 2026-12-27 Gameplay: built alike. Options > Display has no such panel
		private static int s_errors;

		public static void Install(Harmony h)
		{
			foreach (string name in new[] { "Options_DrivingSettings", "Options_MachAdjustSettings" })
			{
				Type scr = AccessTools.TypeByName("MGI.UI.Screens." + name + "." + name);
				MethodInfo upd = scr == null ? null : AccessTools.Method(scr, "update_help_text");
				Panel p = new Panel(); p.sel = scr == null ? null : AccessTools.Method(scr, "get_current_menu_selection"); p.help = scr == null ? null : AccessTools.Field(scr, "m_help_text"); p.anim = scr == null ? null : AccessTools.Field(scr, "m_anim_system");
				p.show = p.help == null ? null : AccessTools.Method(p.help.FieldType, "SetDisplay");
				if (upd == null || p.sel == null || p.help == null || p.anim == null || p.show == null) { Entrypoint.Log("about texts: " + name + ": screen code not found - no About texts for our rows"); continue; }
				s_panels[scr] = p; h.Patch(upd, null, new HarmonyMethod(typeof(HelpTexts), "AfterUpdateHelp"));
			}
			Entrypoint.Log("about texts: " + s_text.Count + " rows, " + s_panels.Count + " pages");
		}

		// 2026-12-30 tester: Options > Display has no such panel. All option pages are open at the same time, so it gets a copy of the one of Gameplay (or Driving),
		// in the same place (the lists are equally wide). The page calls nothing when the selection moves: asked on every frame by DrivingRow.RowWatcher.
		private static Component s_copy; private static string s_last; private static int s_madeAt, s_tries, s_failed; private static float s_shownAt, s_tryAt;
		private static bool s_told, s_missing;

		internal static void Poll(MachBasicVerticalListController ctrl, Type screen)
		{
			if (Time.unscaledTime < s_tryAt) return;
			try
			{
				if (s_copy == null)
				{
					s_tryAt = Time.unscaledTime + 1f; s_last = null; s_shownAt = 0f;
					s_copy = Copy(ctrl.GetComponentInParent(screen)); s_madeAt = Time.frameCount; if (s_copy != null) s_tryAt = 0f;
					if (s_copy == null && ++s_tries >= 5 && !s_missing) { s_missing = true; Entrypoint.Log("about texts: display: no panel to copy yet"); }
					return;
				}
				if (Time.frameCount <= s_madeAt + 1) return;      // its animator needs a frame
				if (!s_told && s_shownAt > 0f && Time.unscaledTime > s_shownAt + 1.5f) { s_told = true; Tell(ctrl, ctrl.GetComponentInParent(screen).transform); }
				string id = ctrl.GetCurrentSelectedID();
				if (string.IsNullOrEmpty(id) || id == s_last) return;      // empty: another page is in front
				Component scr = ctrl.GetComponentInParent(screen); Panel p = Any(); if (scr == null || p == null) return;
				object anim = AccessTools.Field(screen, "m_anim_system").GetValue(scr); if (anim == null) return;
				string key = id.Trim(), text; bool have = Find(key, out text);
				p.show.Invoke(s_copy, new object[] { have, have ? "About " + key : "", have ? text : "", anim });
				s_last = id;
				if (have && s_shownAt == 0f) s_shownAt = Time.unscaledTime;
			}
			catch (Exception ex) { s_tryAt = Time.unscaledTime + 1f; if (s_failed++ < 3) Entrypoint.Log("about texts: display: " + (ex.InnerException ?? ex).Message); }
		}

		private static bool Find(string key, out string text)
		{
			if (!s_text.TryGetValue(key, out text)) return false;
			string no = key == "FSR 3" ? H5PitRoad.Fsr3.Problem : null; if (no != null) text = "Not available on this PC. " + no;
			return true;
		}

		private static Panel Any() { foreach (Panel p in s_panels.Values) return p; return null; }

		private static Component Copy(Component screen)
		{
			if (screen == null) return null;
			foreach (string name in new[] { "Options_MachAdjustSettings", "Options_DrivingSettings" })
				foreach (KeyValuePair<Type, Panel> kv in s_panels)
				{
					if (kv.Key.Name != name) continue;
					foreach (UnityEngine.Object o in Resources.FindObjectsOfTypeAll(kv.Key))
					{
						Component from = kv.Value.help.GetValue(o) as Component;
						if (from == null || !from.gameObject.scene.isLoaded) continue;
						GameObject g = UnityEngine.Object.Instantiate(from.gameObject, screen.transform, false);
						g.name = "HelpText (NH5 Enhancements)"; g.transform.SetAsFirstSibling();      // below the list and the button prompts, as on the other pages
						Component c = g.GetComponent(from.GetType());
						TMPro.TMP_Text head = AccessTools.Field(from.GetType(), "m_about_title").GetValue(c) as TMPro.TMP_Text, body = AccessTools.Field(from.GetType(), "m_help_text").GetValue(c) as TMPro.TMP_Text;
						if (head == null || body == null) { UnityEngine.Object.Destroy(g); continue; }
						head.text = body.text = "";
						foreach (Transform t in g.transform) if (!body.transform.IsChildOf(t)) t.gameObject.SetActive(false);      // Gameplay's difficulty ring (m_container is the panel itself)
						g.SetActive(true);
						Entrypoint.Log("about texts: display: panel copied from " + name);
						return c;
					}
				}
			return null;
		}

		// once: where it stands, for the log
		private static void Tell(MachBasicVerticalListController ctrl, Transform page)
		{
			Vector3[] a = new Vector3[4], b = new Vector3[4];
			(s_copy.transform as RectTransform).GetWorldCorners(a); (ctrl.transform as RectTransform).GetWorldCorners(b);
			for (int i = 0; i < 4; i++) { a[i] = page.InverseTransformPoint(a[i]); b[i] = page.InverseTransformPoint(b[i]); }      // in the page's own units: 1920 x 1080 with 0, 0 in the middle
			float alpha = 1f; foreach (CanvasGroup c in s_copy.GetComponentsInChildren<CanvasGroup>()) alpha = Mathf.Min(alpha, c.alpha);
			Entrypoint.Log(string.Format("about texts: display: panel x {0:0} to {1:0}, top {2:0}, list x {3:0} to {4:0}, top {5:0}, picture {6} x {7}, opacity {8:0.00}, first text \"{9}\"", a[0].x, a[2].x, a[1].y, b[0].x, b[2].x, b[1].y, Screen.width, Screen.height, alpha, s_last));
		}

		private static void AfterUpdateHelp(object __instance)
		{
			try
			{
				Panel p; if (!s_panels.TryGetValue(__instance.GetType(), out p)) return;
				string id = p.sel.Invoke(__instance, null) as string;
				if (id == null) return;
				string key = id.Trim(), text;
				if (!Find(key, out text)) return;
				object panel = p.help.GetValue(__instance);
				if (panel == null) return;
				p.show.Invoke(panel, new object[] { true, "About " + key, text, p.anim.GetValue(__instance) });
			}
			catch (Exception ex) { if (s_errors++ < 3) Entrypoint.Log("about texts: " + ex.Message); }
		}
	}
}
