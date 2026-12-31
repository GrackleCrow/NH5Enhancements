// NH5 Enhancements - custom championships and the save (2026-12-30, tester).
// Heat 5 never empties its list of custom championships before it reads a save: going from the 2020 to the 2022 season (another save file) added the other season's championships to the list, and the next save wrote
// them into the wrong file, again and again. A race the other season does not have became an empty entry, the game stopped with an error while saving, and the loading screen waited for that save for ever.
//   - the list is emptied before a save is read, and exact doubles from earlier saves are left out;
//   - a championship with a race that is not there now (another season, a removed track or mod) cannot stop a save any more: it is written back exactly as it was read. One that is not being raced is not shown meanwhile;
//     one that is being raced stays (without it the game would delete its progress).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MGI.GameState;

namespace H5AllTracks
{
	internal static class SavedSeasons
	{
		private class Held { public object node; public ISeasonInfo raced; public int at; public bool away; }
		private static readonly List<Held> s_held = new List<Held>();
		private static readonly Type P = typeof(ChampionshipStateProvider);
		private static readonly FieldInfo f_list = AccessTools.Field(P, "m_custom_season_list"), f_save = AccessTools.Field(P, "m_save");
		private static bool s_failed;

		public static void Install(Harmony h)
		{
			const string I = "MGI.Utility.MemCard.IMemCardSavable.";
			MethodInfo load = AccessTools.Method(P, "init_custom_season_list"), save = AccessTools.Method(P, I + "GetSaveDataGameYearDependent"), reset = AccessTools.Method(P, I + "ResetSaveDataGameYearDependent");
			if (load == null || save == null || reset == null || f_list == null || f_save == null) { Entrypoint.Log("saved championships: not as expected - left as they are"); return; }
			h.Patch(load, new HarmonyMethod(typeof(SavedSeasons), "Empty"), new HarmonyMethod(typeof(SavedSeasons), "Loaded") { priority = Priority.Last });
			h.Patch(reset, new HarmonyMethod(typeof(SavedSeasons), "Empty"));
			h.Patch(save, new HarmonyMethod(typeof(SavedSeasons), "BeforeSave"), new HarmonyMethod(typeof(SavedSeasons), "AfterSave"));
			Entrypoint.Log("saved championships: hooked");
		}

		private static void Fail(string what, Exception ex) { if (!s_failed) { s_failed = true; Entrypoint.Log("saved championships, " + what + ": " + ex); } }
		private static object Get(object o, string field) { return o == null ? null : AccessTools.Field(o.GetType(), field).GetValue(o); }
		private static string Text(object id) { return id == null ? "" : id.ToString(); }

		private static void Empty(object __instance)
		{
			try { s_held.Clear(); List<ISeasonInfo> l = f_list.GetValue(__instance) as List<ISeasonInfo>; if (l != null) l.Clear(); }
			catch (Exception ex) { Fail("emptying the list", ex); }
		}

		private static void Loaded(object __instance)
		{
			try
			{
				List<ISeasonInfo> l = f_list.GetValue(__instance) as List<ISeasonInfo>; object save = f_save.GetValue(__instance);
				IList nodes = Get(save, "customSeasons") as IList, slots = Get(save, "championshipSeasons") as IList;
				if (l == null || nodes == null || l.Count != nodes.Count) return;
				HashSet<string> raced = new HashSet<string>(); if (slots != null) foreach (object s in slots) raced.Add(Text(Get(s, "seasonId")));
				List<ISeasonInfo> keep = new List<ISeasonInfo>(); HashSet<string> seen = new HashSet<string>(); int twice = 0;
				for (int i = 0; i < l.Count; i++)
				{
					string id = Text(((CustomSeasonInfo)l[i]).id), races = "", lost = ""; IList ev = Get(nodes[i], "seasonEvents") as IList;
					if (ev != null) foreach (object e in ev) races += "|" + Text(Get(e, "id"));
					if (!seen.Add(id + races)) { twice++; continue; }
					for (int j = 0; j < l[i].seasonEventList.Count; j++)
						if (l[i].seasonEventList[j] == null || l[i].seasonEventList[j].eventInfo == null) lost += (lost == "" ? "" : ", ") + (ev != null && j < ev.Count ? Text(Get(ev[j], "id")) : "?");
					if (lost == "") { keep.Add(l[i]); continue; }
					bool now = raced.Contains(id);
					s_held.Add(new Held { node = nodes[i], raced = now ? l[i] : null });
					if (now) keep.Add(l[i]);
					Entrypoint.Log("saved championship '" + l[i].seasonName + "': no race " + lost + " in this season: kept in the save" + (now ? " (being raced)" : ", not shown"));
				}
				if (twice > 0) Entrypoint.Log("saved championships: " + twice + " doubles left out");
				l.Clear(); l.AddRange(keep);
			}
			catch (Exception ex) { Fail("reading", ex); }
		}

		private static void BeforeSave(object __instance)
		{
			try
			{
				List<ISeasonInfo> l = f_list.GetValue(__instance) as List<ISeasonInfo>; if (l == null) return;
				Back(l);      // a save that failed on the way
				for (int i = s_held.Count - 1; i >= 0; i--)
				{
					Held k = s_held[i]; if (k.raced == null) continue;
					k.at = l.IndexOf(k.raced);
					if (k.at < 0) s_held.RemoveAt(i); else { l.RemoveAt(k.at); k.away = true; }      // not in the list: the player deleted it
				}
			}
			catch (Exception ex) { Fail("before saving", ex); }
		}

		// in the reverse order of BeforeSave, so every place is right again
		private static void Back(List<ISeasonInfo> l) { foreach (Held k in s_held) if (k.away) { k.away = false; l.Insert(Math.Min(k.at, l.Count), k.raced); } }

		private static void AfterSave(object __instance)
		{
			try
			{
				if (s_held.Count == 0) return;
				List<ISeasonInfo> l = f_list.GetValue(__instance) as List<ISeasonInfo>; IList nodes = Get(f_save.GetValue(__instance), "customSeasons") as IList;
				if (l == null || nodes == null) return;
				Back(l);
				foreach (Held k in s_held) nodes.Add(k.node);
			}
			catch (Exception ex) { Fail("after saving", ex); }
		}
	}
}
