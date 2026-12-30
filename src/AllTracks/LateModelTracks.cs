// 2026-12-29, tester The Late Model mod brings 17 short tracks. Each has races, setups and an AI line for Cup, Xfinity
// and Truck cars too, but the mod takes them out of the other series' track lists (after TrackSelectionInfo.ConstructTrackList). All Tracks puts them back; the mod's files are not touched.
// They have few pit stalls: the mod keeps its own field to max_cars.txt there, and Fallbacks.BeforeField uses the same number for the other series.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using MGI.UI.Screens.Common_MachTrackSelection;

namespace H5AllTracks
{
	internal static class LateModelTracks
	{
		private static bool s_looked; private static FieldInfo s_ids; private static MethodInfo s_selected;

		private static bool There()
		{
			if (!s_looked)
			{
				s_looked = true;
				Type t = AccessTools.TypeByName("H5LateModel.LateModelTracks"), lm = AccessTools.TypeByName("H5LateModel.LateModel");
				if (t != null) s_ids = AccessTools.Field(t, "s_ids");
				if (lm != null) s_selected = AccessTools.Method(lm, "get_Selected");
				if (t != null && (s_ids == null || s_selected == null)) Entrypoint.Log("Late Model mod: its track list is not the one known here - its tracks stay hidden");
			}
			return s_ids != null && s_selected != null;
		}

		// the Late Model series' own logo, read from the player's copy of the mod; null = another series runs (tester 2026-12-29: the ticker showed the Truck Series, whose place the Late Models take)
		internal static string LogoFile()
		{
			try
			{
				if (!There() || !(bool)s_selected.Invoke(null, null)) return null;
				string f = Path.Combine(Path.Combine(Path.GetDirectoryName(Entrypoint.Dir()), "H5LateModel"), "latemodel_series_logo.png"); return File.Exists(f) ? f : null;
			}
			catch (Exception) { return null; }
		}

		// the other series are the ones to help; the Late Models see their tracks anyway
		private static ICollection<string> Hidden()
		{
			try { return There() && !(bool)s_selected.Invoke(null, null) ? s_ids.GetValue(null) as ICollection<string> : null; }
			catch (Exception ex) { s_ids = null; Entrypoint.Log("Late Model mod's tracks stay hidden: " + ex.Message); return null; }
		}

		// full = the list before the mod's filter
		internal static int PutBack(List<TrackSelectionInfo> full, List<TrackSelectionInfo> shown, HashSet<string> ids)
		{
			ICollection<string> theirs = full == null ? null : Hidden();
			if (theirs == null) return 0;
			int n = 0;
			foreach (TrackSelectionInfo i in full)
				if (i.trackInfo != null && theirs.Contains(i.trackInfo.resourceId) && ids.Add(i.trackInfo.resourceId)) { shown.Add(i); n++; }
			return n;
		}

		// 2026-12-29, tester's Cup race at Bowman Gray: black screen, the engine stopped with "pitlane lonidx seems to go in reverse...?" and made no cars. The mod's tracks run in Martinsville's slot, whose own
		// AI settings ask for a track line with a point every 1 m (5 m at most); beside Bowman Gray's pit road, up to 86 m from the track, the place along the lap then steps back by more than the 5 points the
		// engine allows. Heat 5's normal spacing (3 / 3 / 10 m, also the mod's for its own cars) is fine. Tried on the real engine file with all 17 tracks: only this one stops, and not with these numbers.
		internal static void Install(Harmony h)
		{
			try
			{
				MethodInfo m = AccessTools.Method(typeof(MGIProviderManager), "adjust_ai_settings");
				if (m == null || m.ReturnType != typeof(void)) { Entrypoint.Log("Bowman Gray's track line: adjust_ai_settings is not the one known here - not changed"); return; }
				h.Patch(m, null, new HarmonyMethod(typeof(LateModelTracks), "AfterAi"));
			}
			catch (Exception ex) { Entrypoint.Log("Bowman Gray's track line not hooked: " + ex.Message); }
		}

		private static void AfterAi(object __0)
		{
			try
			{
				MGIOptionsHub g = MGIOptionsHub.GetGlobal(); IEventInfo e = g == null ? null : g.GetEventInfo();
				if (__0 == null || e == null || e.track == null || e.track.resourceId != "BowmanGray") return;
				ICollection<string> theirs = Hidden(); if (theirs == null || !theirs.Contains("BowmanGray")) return;      // the Late Models have their own engine and numbers
				string s = "";
				foreach (KeyValuePair<string, float> k in new[] { new KeyValuePair<string, float>("cl_forcible_min_dist", 3f), new KeyValuePair<string, float>("cl_desired_dist", 3f), new KeyValuePair<string, float>("cl_max_point_dist", 10f) })
				{
					FieldInfo f = AccessTools.Field(__0.GetType(), k.Key); if (f == null || f.FieldType != typeof(float)) { s += " " + k.Key + " not found"; continue; }
					s += " " + k.Key + " " + f.GetValue(__0) + " -> " + k.Value; f.SetValue(__0, k.Value);
				}
				Entrypoint.Log("Bowman Gray's track line:" + s);
			}
			catch (Exception ex) { Entrypoint.Log("Bowman Gray's track line: " + ex.Message); }
		}

		// 0 = not one of theirs, or no limit
		internal static int MaxCars(string track)
		{
			ICollection<string> theirs = string.IsNullOrEmpty(track) ? null : Hidden();
			if (theirs == null || !theirs.Contains(track)) return 0;
			string f = Path.Combine(Path.Combine(Path.Combine(Path.Combine(Path.GetDirectoryName(Entrypoint.Dir()), "H5LateModel"), "tracks"), track.ToLowerInvariant()), "max_cars.txt");
			int n;
			return File.Exists(f) && int.TryParse(File.ReadAllText(f).Trim(), out n) && n >= 2 ? n : 0;
		}
	}
}
