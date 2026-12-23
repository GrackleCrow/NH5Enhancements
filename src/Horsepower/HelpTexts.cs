// "About <setting>" texts for NH5 Enhancements' rows on Options > Driving (2026-12-19, tester
// ). The game's own rows get theirs from Options_DrivingSettings.help_dict through update_help_text (called when the
// selection moves): title "About " + row id, text from the dictionary. Our rows are not in it, so a postfix on update_help_text shows ours
// through the same HelpText panel (m_help_text.SetDisplay) when one of our rows is selected. Covers the ENGINE rows, the PIT ROAD rows and Field Size.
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
			{ "Engine Power", "Engine power and torque of every car, as a percentage of Heat 5's own. Takes effect from the next session. Tire Grip, Gearing and AI Cars follow it." },
			{ "Tire Grip", "Tire grip of every car. Auto raises it with the engine power, so the corners keep up with the straights. Stock keeps Heat 5's grip, or pick a percentage. Impossible is 5x grip: the car stays planted almost whatever you do." },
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
