// 2026-12-07 (tester): the All-Star formats as choices of Heat 5's own qualify setting in
// the race settings screen (Options_MachAdjustSettings): after "Quick Qualify" and "Quick Qualify / Race" come
//   "Quick Qualify - All-Star", "Quick Qualify - All-Star, no pit limit", "Quick Qualify / Race - All-Star", "... - All-Star, no pit limit"
// Each carries the game's own value (PRACTICE_QUICK_QUALIFY / QUICK_QUALIFY), so the game sees a normal Quick Qualify setting; the loader
// tells them apart by their choice id and writes "format = ..." into H5TrackLoader\qualifying.txt (read by AllStarQualifying / QualifyLaps).
// First try (a row of its own) crashed the screen: its visual rows are pre-made (ArgumentOutOfRangeException in update_visual_element
// when mach_init hid a row) - choices inside an existing row do not change the row count.
//   - choices: postfix on create_session_nodes (the list for the Quick Race / Championship / Career qualify rows)
//   - shown as selected: postfix on GameSettings.DetermineAppropriateSession(PQRSetting) - our choice when qualifying.txt has an All-Star
//     format and the setting is a Quick Qualify
//   - read back: the row elements are kept as MakeVListSubDataElement builds them; get_gamesettings (applies the screen) -> postfix reads the
//     Quick Race row's selected choice id (m_values[m_selected_idx]) and saves the format
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MGI.GameState;
using MGI.UI.Elements.MachElements;

namespace H5AllStarQualifying
{
	public static class QualifyFormatSetting
	{
		private const string PFX = "h5tl_qf_";
		private const string ROW_ID = "Quick Race Qualify Setting";
		private static MachVListSubDataElement s_row;

		public static void Install(Harmony h)
		{
			Type t = AccessTools.TypeByName("MGI.UI.Screens.Options_MachAdjustSettings.Options_MachAdjustSettings");
			Type gs = AccessTools.TypeByName("MGI.UI.Screens.Options_MachAdjustSettings.GameSettings");
			MethodInfo nodes = t == null ? null : AccessTools.Method(t, "create_session_nodes");
			MethodInfo get = t == null ? null : AccessTools.Method(t, "get_gamesettings");
			MethodInfo det = gs == null ? null : AccessTools.Method(gs, "DetermineAppropriateSession");
			MethodInfo mk = AccessTools.Method(typeof(MachDataElementUtil), "MakeVListSubDataElement",
				new Type[] { typeof(string), typeof(string), typeof(List<MachVListBasicControlNode>), typeof(string) });
			if (nodes == null || get == null || det == null || mk == null)
			{
				Entrypoint.Log("qualifying format setting: race settings code not found - no All-Star choices there (qualifying.txt still works)");
				return;
			}
			h.Patch(nodes, null, new HarmonyMethod(typeof(QualifyFormatSetting), "AfterNodes"));
			h.Patch(det, null, new HarmonyMethod(typeof(QualifyFormatSetting), "AfterDetermine"));
			h.Patch(mk, null, new HarmonyMethod(typeof(QualifyFormatSetting), "AfterMakeRow"));
			h.Patch(get, null, new HarmonyMethod(typeof(QualifyFormatSetting), "AfterGetSettings"));
			Entrypoint.Log("qualifying format setting: hooked (All-Star choices in race settings' qualify setting)");
		}

		private static string Id(Settings.PQRSetting s, string format)
		{
			return PFX + (int)s + "_" + format;
		}

		private static void AfterNodes(ref List<MachVListBasicControlNode> __result)
		{
			try
			{
				if (__result == null || __result.Any(n => n.id != null && n.id.StartsWith(PFX)))
				{
					return;
				}
				var add = new List<KeyValuePair<int, MachVListBasicControlNode>>();
				for (int i = 0; i < __result.Count; i++)
				{
					object p = __result[i].payload;
					if (!(p is Settings.PQRSetting))
					{
						continue;
					}
					Settings.PQRSetting s = (Settings.PQRSetting)p;
					if (s != Settings.PQRSetting.PRACTICE_QUICK_QUALIFY && s != Settings.PQRSetting.QUICK_QUALIFY)
					{
						continue;
					}
					string lbl = __result[i].label;
					add.Add(new KeyValuePair<int, MachVListBasicControlNode>(i, new MachVListBasicControlNode(Id(s, "allstar"), lbl + " - All-Star", s)));
					add.Add(new KeyValuePair<int, MachVListBasicControlNode>(i, new MachVListBasicControlNode(Id(s, "allstar_nolimit"),
						lbl + " - All-Star, no pit limit", s)));
				}
				// right after each Quick Qualify choice: pairs from the back (the earlier indexes stay right), each pair in its order
				for (int k = add.Count - 2; k >= 0; k -= 2)
				{
					__result.Insert(add[k].Key + 1, add[k].Value);
					__result.Insert(add[k].Key + 2, add[k + 1].Value);
				}
			}
			catch (Exception ex)
			{
				Entrypoint.Log("qualifying format setting: choices not added: " + ex.Message);
			}
		}

		private static void AfterDetermine(Settings.PQRSetting __0, ref string __result)
		{
			try
			{
				if (__0 != Settings.PQRSetting.PRACTICE_QUICK_QUALIFY && __0 != Settings.PQRSetting.QUICK_QUALIFY)
				{
					return;
				}
				string f = AllStarQualifying.Read(false).format;
				if (f == "allstar" || f == "allstar_nolimit")
				{
					__result = Id(__0, f);
				}
			}
			catch (Exception)
			{
			}
		}

		private static void AfterMakeRow(string id, MachVListSubDataElement __result)
		{
			if (id == ROW_ID)
			{
				s_row = __result;
			}
		}

		private static void AfterGetSettings()
		{
			try
			{
				if (s_row == null)
				{
					return;
				}
				var vals = (List<MachVListBasicControlNode>)AccessTools.Field(typeof(MachVListSubDataElement), "m_values").GetValue(s_row);
				int sel = (int)AccessTools.Field(typeof(MachVListSubDataElement), "m_selected_idx").GetValue(s_row);
				if (vals == null || sel < 0 || sel >= vals.Count)
				{
					return;
				}
				string cid = vals[sel].id ?? "";
				string format = "classic";
				if (cid.StartsWith(PFX))
				{
					format = cid.Substring(cid.IndexOf('_', PFX.Length) + 1);
				}
				Save(format);
			}
			catch (Exception ex)
			{
				Entrypoint.Log("qualifying format setting: choice not read: " + ex.Message);
			}
		}

		// 2026-12-07 a new qualifying.txt gets every setting with its explanation (a package release must not ship only "format = ...")
		private static readonly string[] TEMPLATE = {
			"# Qualifying (quick / classic single-car qualifying) - H5 All-Star Qualifying / H5 Track Loader. Read when a track loads and when qualifying starts.",
			"# A track's slot.txt can override any line for that track: qualify_format, qualify_laps, qualify_pit_loss, ...",
			"#",
			"# format = classic          Heat 5's own: your best lap counts",
			"# format = allstar          All-Star style: 3 timed laps + a four-tire pit stop, total time counts, pit road speed limit as usual",
			"# format = allstar_nolimit  the same with NO pit road speed limit during qualifying (the race keeps its limit)",
			"format = classic",
			"#",
			"# laps = 0 : classic -> Heat 5's own (1 lap, 2 at Daytona / Talladega); allstar -> 3.   laps = 1..20 : that many laps",
			"laps = 0",
			"#",
			"# All-Star only. The AI's totals = laps x their qualifying lap + this pit loss (+ crew / lap spread). allstar_qualifying.log (plugin) or loader.log tells you",
			"# what your own stop cost after each run - set these to about that (seconds).",
			"pit_loss = 47.5",
			"pit_loss_nolimit = 27.5",
			"# the two values above are measured at this AI difficulty (Custom AI 85-105); the AI's stop scales by it / your setting",
			"# (105 -> 0.90x, 85 -> 1.12x). 0 = no scaling. Auto AI modes are never scaled.",
			"pit_loss_difficulty = 95",
			"crew_spread = 1.0",
			"# 1 = no time without a four-tire stop in the counted laps (you start at the back); 0 = any stop counts",
			"require_four_tires = 1"
		};

		// "format = ..." in qualifying.txt, the rest of the file as it is
		private static void Save(string format)
		{
			string f = Path.Combine(Path.GetDirectoryName(Entrypoint.LogPath()), "qualifying.txt");
			List<string> lines = File.Exists(f) ? File.ReadAllLines(f).ToList() : new List<string>(TEMPLATE);   // new file: every setting, explained
			int i = lines.FindIndex(x => x.Trim().StartsWith("format") && x.Contains("="));
			string want = "format = " + format;
			if (i >= 0 && lines[i].Trim() == want)
			{
				return;
			}
			if (i >= 0)
			{
				lines[i] = want;
			}
			else
			{
				lines.Add(want);
			}
			File.WriteAllLines(f, lines.ToArray());
			Entrypoint.Log("qualifying format setting: " + format + " (saved to qualifying.txt)");
		}
	}
}
