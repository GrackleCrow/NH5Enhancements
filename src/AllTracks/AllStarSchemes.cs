// The schemes of the 2020 All-Star Race (2026-12-29, tester). In that race the door numbers sat back at the rear wheel; the game's own DLC cars drawn
// like that are 23 of these 24 (found by looking at the paint of all 355 Cup 2020 schemes; the game ties only three of them to its unused event Cup_Charlotte-AllStar, and two of its July schemes for that event are the ones
// planned before the numbers moved). Johnson, Truex, Kurt Busch, Kenseth and the rest have none and keep what they have. AI cars only: the player picks their own scheme. Only what the player has unlocked, as the game decides it.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MGI;

namespace H5AllTracks
{
	internal static class AllStarSchemes
	{
		private static readonly HashSet<string> Rear = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
		{
			"OCTO001_c17_alex_bowman", "OCTO001_c17_aric_almirola", "OCTO001_c17_austin_dillon", "OCTO001_c17_brad_keselowski", "OCTO001_c17_chase_elliott", "OCTO001_c17_chris_buescher", "OCTO001_c17_cole_custer",
			"OCTO001_c17_daniel_suarez", "OCTO001_c17_darrell_wallace_jr", "OCTO001_c17_denny_hamlin", "OCTO001_c17_erik_jones", "OCTO001_c17_joey_logano", "OCTO001_c17_kyle_busch", "OCTO001_c17_matt_dibenedetto",
			"OCTO001_c17_michael_mcdowell", "OCTO001_c17_ricky_stenhouse_jr", "OCTO001_c17_ryan_blaney", "OCTO001_c17_ryan_newman", "OCTO001_c17_ryan_preece", "OCTO001_c17_tyler_reddick", "OCTO001_c17_william_byron",
			"OCTO002_c17_clint_bowyer", "OCTO002_c17_john_hunter_nemechek", "SEPTFREE1_c17_kevin_harvick",      // Busch Light Apple with the number in its normal place: the All-Star one (OCTOFREE1) is on the disc, but not in the game's list
		};
		private static string s_said;

		// a new list with copies of the cars that change: the caller's cars may be used again for another race
		internal static List<CarEntry> Put(List<CarEntry> field)
		{
			Dictionary<PersonaId, CarAppearanceMappingContainer> map = AccessTools.Field(typeof(CarAppearanceManager), "m_container_map") == null || CarAppearanceManager.Instance == null ? null : AccessTools.Field(typeof(CarAppearanceManager), "m_container_map").GetValue(CarAppearanceManager.Instance) as Dictionary<PersonaId, CarAppearanceMappingContainer>;
			MethodInfo open = AccessTools.Method(typeof(CarAppearanceManager), "check_and_maybe_unlock_appearance"); if (map == null || open == null) { Entrypoint.Log("all-star schemes: the game's list was not found"); return field; }
			List<CarEntry> l = new List<CarEntry>(field); int n = 0, locked = 0; string who = "";
			for (int i = 0; i < l.Count; i++)
			{
				CarEntry e = l[i]; if (e == null || e.IsPaceCar() || e.IsPlayerCar() || e.IsNetCar() || e.passport.persona_id == null || e.passport.appearance_id == null) continue;
				if (e.passport.appearance_id.ToString().IndexOf("_c17_", StringComparison.OrdinalIgnoreCase) < 0) continue;      // a custom car or a car of an added series
				CarAppearanceMappingContainer c; if (!map.TryGetValue(e.passport.persona_id, out c) || c == null || c.appearanceInfoList == null) continue;
				foreach (CarAppearanceManagerInfo a in c.appearanceInfoList)
				{
					if (a == null || a.id == null || !Rear.Contains(a.id.ToString())) continue;
					if (!(bool)open.Invoke(null, new object[] { a }) || CarAppearanceManager.FixupAgeRestrictedCarAppearance(a.id, e.passport.persona_id) != a.id) { locked++; break; }
					CarEntry k = e.Clone(); k.passport.appearance_id = a.id; k.pitstall_idx = e.pitstall_idx; k.persona = e.persona; k.driver_name = e.driver_name; l[i] = k; n++; who += (who == "" ? "" : ", ") + SpecialEvents.Name(k); break;
				}
			}
			string msg = "all-star schemes: " + n + " cars" + (locked > 0 ? ", " + locked + " not unlocked" : "") + (n > 0 ? ": " + who : ""); if (msg != s_said) { s_said = msg; Entrypoint.Log(msg); }
			return n > 0 ? l : field;
		}
	}
}
