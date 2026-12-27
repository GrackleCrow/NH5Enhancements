// "About <setting>" texts for NH5 Enhancements' rows on Options > Driving (2026-12-19).
// The game's own rows get theirs from Options_DrivingSettings.help_dict through update_help_text (called when the
// selection moves): title "About " + row id, text from the dictionary. Our rows are not in it, so a postfix on update_help_text shows ours
// through the same HelpText panel (m_help_text.SetDisplay) when one of our rows is selected. Covers every row of this plugin.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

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
			{ "Pit Road Driving", "Who drives your car on pit road. Automatic: the game drives, as in stock Heat 5. Manual + Limiter: you drive and the car is held to the pit speed. Manual: you drive and watch your own speed. In both Manual settings the game still parks the car, from just before your stall. Offline only." },
			{ "Pit Exit Driving", "Who drives out after the stop when Pit Road Driving is set to Manual or Manual + Limiter. You Drive: you get the car back in your stall. Automatic: the game drives you out and gives the car back at the end of pit road." },
			{ "Pit Exit Speeding Penalty", "On: speeding on the way out of the pits gets you one 15 second penalty, served at your next stop. Off: no penalty on the way out; speeding on the way in still counts. Only used when Pit Road Driving is Manual and Pit Exit Driving is You Drive." },
			{ "Pit Speeding Tolerance", "How far over the limit you can go before it counts as speeding. Lower is stricter; 5 MPH is Heat 5's own. The pit limit above your speedometer turns red at that point. Only used when Pit Road Driving is Manual." },
			{ "Caution Driving", "Who drives your car on the track under caution. Automatic: the game drives, as in stock Heat 5. You Drive: you keep the car when the yellow comes out. Your place in the running order is frozen until the restart. Offline, one player only." },
			{ "Restart Driving", "Who drives in the 10 seconds before a restart. Automatic: you get the car back at the green, as in stock Heat 5. Last 5 Seconds or Full 10 Seconds: you drive up to the green yourself, so hold your row and the restart speed shown above your speedometer (red = more than 5 mph over). Offline, one player only." },
			{ "Engine Power", "Engine power and torque of every car, as a percentage of Heat 5's own. Takes effect from the next session. Tire Grip, Gearing and AI Cars follow it." },
			{ "Tire Grip", "Tire grip of the cars. Auto raises it with the engine power, so the corners keep up with the straights. Stock keeps Heat 5's grip, or pick a percentage. Below Stock your car slides more, takes longer to stop and spins its tires easier, and the AI cars slow down to match. Impossible is 5x grip: the car stays planted almost whatever you do." },
			{ "Tire Breakaway", "How suddenly your tires let go past their limit. Stock: they slide but never lose more grip, as in Heat 5. Snappy and Very Snappy: past the limit the grip drops, so a slide you do not catch turns into a spin. Your car only. Takes effect from the next session." },
			{ "Tire Failures", "Tires can go flat during a race, yours and the AI's. Worn tires are likelier to go, and so are hot ones and a corner with body damage. Hitting the wall or another car can cut a tire: it may go right away or some laps later. You hear it when one goes. A flat has hardly any grip, so slow down and get to the pits: new tires fix it. A failure can leave debris and bring out a caution, if cautions are on. Rare is about 1 in a race, Some about 3, Often about 7, for the whole field, and more when there is a lot of contact. Offline races only, never under caution." },
			{ "AI Mistakes", "AI cars make mistakes now and then: they get loose in the middle of a corner, run wide, or move over when they are not clear of the car beside them, yours too. A Few is about 3 in a race, Some about 8, A Lot about 16, whatever the race length. They are rare early on and most likely in the closing laps, above all for cars under pressure near the front. Not every one ends in a wreck. Offline races only, never under caution." },
			{ "AI Aggression", "How hard the AI races for position. As the laps run down, and the closer to the front, drivers get less patient and leave less room. A car close behind pushes to catch the one ahead; once it is right there it may not lift and hits it, or lean on it door to door, yours too. One that is too far back holds its place. Low is about 2 hard moves in a race, Medium about 5, High about 10, plus the fight for the win at the end. Offline races only." },
			{ "AI Retaliation", "Drivers remember who was rough with them, you or another AI car. Blame goes to whoever was moving into the other car. Pushing one into the wall costs a lot more, and so does holding him there. Pushing a car off its line counts too. An angry driver is hard to pass: he moves over in front of you, leaves you no room beside him and stays on the power. Hit one too hard or too often and he pays you back, hardest on the short tracks, where he tries to drive right through you. That does not settle it: he stays angry, only a little less. Every driver has a character of his own, the same in every race: some are hotheads, some take a lot, some hold a grudge longer or hit back harder. The Heat 5 Driver Ratings program can set each driver's temper. They cool off slowly. One who has had enough of you stays after you until he has paid you back, and one you wrecked or put into the wall is hard to win back. After a payback he stays annoyed for the rest of the race unless you do him favors, and a caution does not make them forget. Higher levels: they take less before they act. At most 2 paybacks in a race on Low, 5 on Medium, 10 on High. In a career, what they think of you after a race is saved in it, and they write to you about it on social media. Offline races only." },
			{ "Rival Tags", "Shows what the driver ahead thinks of you, on his nameplate: from -100, Rival, who will pay you back, to +100, Friend, who mostly leaves you alone. A friend pushes you on the straights, moves over when you have a run on him and gives you more room. A rival does the opposite. Rough driving costs points. Racing close and clean earns them. So does drafting, pushing somebody, most of all on a restart or past another car, letting a faster car by, and opening the door: you pass a car and he follows you through. The tag of a driver who is after you stays up to about 330 feet away, even with cars in between. He also stands in red above your speedometer with the distance, the two closest ones, until the grudge is settled. In a career or championship they remember you: each driver starts the next race at the number of his level. In other races everybody starts at 0. Tags + Alerts also shows a card with the driver's photo above your speedometer when his opinion of you goes up or down. Needs AI Retaliation, and the names above the cars turned on in the game." },
			{ "Name Tag", "The tag over the car ahead of you. Heat 5: the game's own plate with position and name. Classic: a glowing balloon with the car number, as in older NASCAR games. With Rival Tags on, its edge shows what the driver thinks of you: blue is neutral, green is friendly, yellow is annoyed, orange to red is angry, and a blinking red glow means he is after you. Needs the names above the cars turned on in the game." },
			{ "Grille Debris", "Wrappers, leaves and bits of tire rubber collect on the nose of the cars as they run, and come off at a pit stop. Driving through a wreck adds bits of other cars, more if you hit something. Driving through grass or dirt leaves a coat of soil on the car: grille, nose, low on the sides, behind the wheels and the tail. At Bristol Dirt the clay packs on the lower front. Hard braking leaves grey brake dust and black rubber around the wheels and low on the doors: a lot at Martinsville and on road courses, hardly any on the big ovals. The crew cleans only the intake opening, the rest stays dirty, also after a caution. Tuck in close behind another car to make the loose pieces fall off. Some is about one piece every 5 miles, A Lot about three times as many. Looks only: it does not change how the car runs. Offline only." },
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
			{ "Field Size", "How many cars race, you included, in every offline session from the next one: practice, qualifying and the race. Default is Heat 5's own field (up to 40). A smaller field drops AI cars from the end of the entry list. Off in multiplayer. A track that allows fewer cars keeps its own limit." },
			{ "AI Cars", "Follow Power makes the AI drive faster to match the Engine Power setting, so it keeps up. Off keeps the AI's normal pace." },
		};

		private static MethodInfo s_sel;
		private static FieldInfo s_help, s_anim;
		private static MethodInfo s_show;
		private static int s_errors;

		public static void Install(Harmony h)
		{
			Type scr = AccessTools.TypeByName("MGI.UI.Screens.Options_DrivingSettings.Options_DrivingSettings");
			MethodInfo upd = scr == null ? null : AccessTools.Method(scr, "update_help_text");
			s_sel = scr == null ? null : AccessTools.Method(scr, "get_current_menu_selection");
			s_help = scr == null ? null : AccessTools.Field(scr, "m_help_text");
			s_anim = scr == null ? null : AccessTools.Field(scr, "m_anim_system");
			s_show = s_help == null ? null : AccessTools.Method(s_help.FieldType, "SetDisplay");
			if (upd == null || s_sel == null || s_help == null || s_anim == null || s_show == null)
			{
				Entrypoint.Log("about texts: screen code not found - no About texts for our rows");
				return;
			}
			h.Patch(upd, null, new HarmonyMethod(typeof(HelpTexts), "AfterUpdateHelp"));
			Entrypoint.Log("about texts: " + s_text.Count + " rows");
		}

		private static void AfterUpdateHelp(object __instance)
		{
			try
			{
				string id = s_sel.Invoke(__instance, null) as string;
				if (id == null) return;
				string key = id.Trim(), text;
				if (!s_text.TryGetValue(key, out text)) return;
				object panel = s_help.GetValue(__instance);
				if (panel == null) return;
				s_show.Invoke(panel, new object[] { true, "About " + key, text, s_anim.GetValue(__instance) });
			}
			catch (Exception ex) { if (s_errors++ < 3) Entrypoint.Log("about texts: " + ex.Message); }
		}
	}
}
