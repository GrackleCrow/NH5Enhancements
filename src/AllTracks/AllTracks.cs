// The track list. In Heat 5 a series can race where its league's store (LeagueDataStore: Cup, Xfinity, Truck, Dirt; every added series sits on one
// of the four) has a race. For each track a league has no race at, this makes a copy of another league's race there ("<League>_<track>-AllTracks").
// The copy is NOT put in the store's race list: career, season, multiplayer, "win at every track" awards and the other mods all read
// that list. It goes only into the store's look-up by id, and into the lists the single race track screen and the championship builder make for themselves.
// Championship builder (2026-12-28, tester): a custom championship is saved with
// its races' ids and finds them again by id, so the copies must be in the look-up before the saved ones load (BeforeCustomSeasons).
// The copy keeps its source's unlock key, so a track of a DLC that is not owned stays locked.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MGI;
using MGI.EventData;
using MGI.GameState;
using MGI.TrackData;
using MGI.Types;
using MGI.UI.Screens.Championship_NewCustomPopup;
using MGI.UI.Screens.Common_MachTrackSelection;
using UnityEngine;

namespace H5AllTracks
{
	public static class AllTracks
	{
		private const string SUFFIX = "-AllTracks", ARCA = "-ArcaDirt";   // -ArcaDirt: the track loader's own dirt races for ARCA, hidden for the other series

		private class Copy { public string track; public EventInfo ev; }

		private static readonly Dictionary<string, Copy> s_copies = new Dictionary<string, Copy>();   // by race id; kept over store reloads
		private static readonly HashSet<string> s_logged = new HashSet<string>();
		private static readonly FieldInfo s_resList = AccessTools.Field(typeof(LeagueDataStore), "m_event_res_list");
		private static readonly FieldInfo s_dict = AccessTools.Field(typeof(EventResourceList), "m_dict");
		private static int s_screen;   // > 0 while the single race track screen builds its list
		private static int s_builder;  // > 0 while the championship builder does
		private static int s_errors;

		public static void Install(Harmony h)
		{
			MethodInfo build = AccessTools.Method(typeof(TrackSelectionInfo), "ConstructTrackList");
			MethodInfo on = null;
			foreach (Type t in typeof(Common_MachTrackSelectionHandler).GetNestedTypes(BindingFlags.NonPublic | BindingFlags.Public))
				if (t.Name.StartsWith("<mach_transition_on>")) on = AccessTools.Method(t, "MoveNext");
			MethodInfo awake = AccessTools.Method(typeof(LeagueDataStore), "Awake"), idx = AccessTools.Method(typeof(SelectedEventMemory), "GetSelectedEventIdx");
			if (build == null || on == null || awake == null || idx == null || s_resList == null || s_dict == null)
			{
				Entrypoint.Log("not hooked (list " + (build != null) + ", screen " + (on != null) + ", store " + (awake != null) + ", memory " + (idx != null) + ", fields " + (s_resList != null && s_dict != null) + ")");
				return;
			}
			h.Patch(idx, new HarmonyMethod(typeof(AllTracks), "BeforeSelectedIdx"));
			h.Patch(awake, null, new HarmonyMethod(typeof(AllTracks), "AfterAwake") { priority = Priority.Last });
			h.Patch(on, new HarmonyMethod(typeof(AllTracks), "ScreenIn"), null, null, new HarmonyMethod(typeof(AllTracks), "ScreenOut"));
			h.Patch(build, null, new HarmonyMethod(typeof(AllTracks), "BeforeFilters") { priority = Priority.First });
			h.Patch(build, null, new HarmonyMethod(typeof(AllTracks), "AfterBuild") { priority = Priority.Last });   // after the loader hides ARCA's races
			Entrypoint.Log("hooked the single race track list");
			try
			{
				MethodInfo add = AccessTools.Method(typeof(Championship_NewCustomPopupTrackSelect), "AddTracksFromLeague"), load = AccessTools.Method(typeof(ChampionshipStateProvider), "init_custom_season_list");
				if (add == null || load == null) { Entrypoint.Log("championship builder not hooked (list " + (add != null) + ", saved ones " + (load != null) + ")"); return; }
				h.Patch(load, new HarmonyMethod(typeof(AllTracks), "BeforeCustomSeasons"), new HarmonyMethod(typeof(AllTracks), "AfterCustomSeasons"));   // first: nothing is offered that could not be loaded again
				h.Patch(add, new HarmonyMethod(typeof(AllTracks), "BuilderIn"), null, null, new HarmonyMethod(typeof(AllTracks), "BuilderOut"));
				Entrypoint.Log("hooked the championship builder's track list");
			}
			catch (Exception ex) { Error("championship builder", ex); }
			try
			{
				h.Patch(AccessTools.Method(typeof(Championship_NewCustomPopupTrackSelect), "AddSeasonEvent"), null, null, new HarmonyMethod(typeof(AllTracks), "ByTrack"));
				MethodBase[] lists = { AccessTools.Method(typeof(Championship_NewCustomPopup), "update_track_list"), AccessTools.Method(AccessTools.TypeByName("MGI.UI.Screens.Championship_TypePopup.Championship_TypePopup"), "update_tracks_included"),
					AccessTools.Method(AccessTools.TypeByName("MGI.UI.Screens.Championship_MachSeasonHome.Championship_MachSeasonHome"), "fill_in_event_display") };
				foreach (MethodBase m in lists) if (m != null) h.Patch(m, null, null, new HarmonyMethod(typeof(AllTracks), "ByLabel"));
				// The schedule after a race: NOT its make_event_data_element. That method returns a struct, and the game's old Mono crashes in any hooked method that does (mono puts "this" and the result's address the
				// other way round for the hook): the game hung on "race finished" of every championship (1.7-test28/29). So the finished card gets its name here.
				MethodInfo card = AccessTools.Method(AccessTools.TypeByName("MGI.UI.Screens.Championship_SeasonScheduleUpdate.Championship_SeasonScheduleUpdate"), "make_season_card_data");
				if (card != null) h.Patch(card, null, new HarmonyMethod(typeof(AllTracks), "AfterCard"));
				Entrypoint.Log("championship builder: names of tracks swapped in " + s_swapped + " places (4 expected), schedule after a race " + (card != null ? "hooked" : "NOT hooked"));
			}
			catch (Exception ex) { Error("dirt tracks in the championship builder", ex); }
		}

		public static bool IsCopy(string id) { return s_copies.ContainsKey(id); }
		public static bool IsArcaDirt(string id) { return id.EndsWith(ARCA, StringComparison.Ordinal); }
		public static string Id(IEventInfo e) { return ((IIdResourceType<EventId>)e).id.ToString(); }

		private static void Error(string what, Exception ex) { if (s_errors++ < 5) Entrypoint.Log(what + " failed: " + ex); }

		private static void ScreenIn() { s_screen++; }
		private static void ScreenOut() { if (s_screen > 0) s_screen--; }
		// 2026-12-28, tester. The builder puts races together by the track's short name, and the dirt
		// tracks of Charlotte, Las Vegas, Richmond and Texas have the same one as the pavement tracks. No series of Heat 5 has both; with All Tracks they do. Now it goes by the track itself, and the lists say "Charlotte Dirt".
		private static int s_swapped; private static readonly HashSet<string> s_paved = new HashSet<string>();
		private static IEnumerable<CodeInstruction> ByTrack(IEnumerable<CodeInstruction> code) { return Swap(code, "TrackKey"); }
		private static IEnumerable<CodeInstruction> ByLabel(IEnumerable<CodeInstruction> code) { return Swap(code, "TrackLabel"); }
		private static IEnumerable<CodeInstruction> Swap(IEnumerable<CodeInstruction> code, string with)
		{
			MethodInfo from = AccessTools.Method(typeof(ITrackInfo), "get_trackName"), to = AccessTools.Method(typeof(AllTracks), with);
			foreach (CodeInstruction ci in code)
			{
				if (from != null && (ci.opcode == OpCodes.Call || ci.opcode == OpCodes.Callvirt) && ci.operand as MethodInfo == from) { ci.opcode = OpCodes.Call; ci.operand = to; s_swapped++; }
				yield return ci;
			}
		}
		private static readonly FieldInfo s_payload = AccessTools.Field(typeof(MGI.UI.Elements.MachElements.AMachDataElement), "m_payload"), s_label = AccessTools.Field(typeof(MGI.UI.Elements.MachElements.MachBasicListDataElement), "m_label");
		private static void AfterCard(object __result)
		{
			try
			{
				if (__result == null || s_payload == null || s_label == null) return;
				EventId id = s_payload.GetValue(__result) as EventId;   // null: the card "End of Season"
				IEventInfo e = id == null ? null : EventListUtil.GetEventInfo(id);
				if (e == null || e.track == null || s_label.GetValue(__result) as string != e.track.trackName) return;
				s_label.SetValue(__result, TrackLabel(e.track));
			}
			catch (Exception ex) { Error("track name on the schedule", ex); }
		}
		public static string TrackKey(ITrackInfo t) { return string.IsNullOrEmpty(t.resourceId) ? t.trackName : t.resourceId; }
		public static string TrackLabel(ITrackInfo t) { string n = t.trackName; return n != null && IsDirt(t) && s_paved.Contains(n) ? n + " Dirt" : n; }

		private static void BuilderIn() { s_builder++; }
		private static void BuilderOut() { if (s_builder > 0) s_builder--; }

		private static void BeforeCustomSeasons() { try { Sync(Stores()); } catch (Exception ex) { Error("races of saved championships", ex); } }

		private static void AfterCustomSeasons(List<ISeasonInfo> ___m_custom_season_list)
		{
			try
			{
				if (___m_custom_season_list == null) return;
				foreach (ISeasonInfo s in ___m_custom_season_list)
				{
					if (s == null || s.seasonEventList == null) continue;
					int ours = 0, lost = 0;
					foreach (SeasonEvent e in s.seasonEventList)
						if (e == null || e.eventInfo == null) lost++; else if (IsCopy(Id(e.eventInfo))) ours++;
					if (ours + lost > 0) Entrypoint.Log("saved championship '" + s.seasonName + "' (" + s.leagueType + "): " + s.seasonEventList.Count + " races, " + ours + " at added tracks" + (lost > 0 ? ", " + lost + " NOT FOUND (track or mod removed?)" : ""));
				}
			}
			catch (Exception ex) { Error("reading saved championships", ex); }
		}

		// remembers which of a track's races was picked last; only knows the tracks of the league's own track list
		private static bool BeforeSelectedIdx(TrackId track_id, Dictionary<TrackId, int> ___m_dict, ref int __result)
		{
			if (___m_dict == null || track_id == null || ___m_dict.ContainsKey(track_id)) return true;
			__result = 0;
			return false;
		}

		private class Store { public LeagueDataStore store; public LeagueType league; public string prefix; public EventList list; }

		private static List<Store> Stores()
		{
			List<Store> r = new List<Store>();
			foreach (LeagueDataStore s in Resources.FindObjectsOfTypeAll<LeagueDataStore>())
			{
				EventList l = ((ILeagueDataProvider)s).eventList;   // null: the store has not started
				if (l == null || l.Count == 0) continue;
				string id = Id(l[0]);
				int u = id.IndexOf('_');
				if (u <= 0) continue;
				string p = id.Substring(0, u), low = p.ToLowerInvariant();
				LeagueType lt;
				if (low.StartsWith("cup")) lt = LeagueType.CUP;
				else if (low.StartsWith("xfinity")) lt = LeagueType.XFINITY;
				else if (low.StartsWith("truck")) lt = LeagueType.TRUCK;
				else if (low.StartsWith("dirt")) lt = LeagueType.DIRT;
				else { if (s_logged.Add("prefix " + p)) Entrypoint.Log("unknown league store " + s.name + " (" + id + ")"); continue; }
				r.Add(new Store { store = s, league = lt, prefix = p, list = l });
			}
			return r;
		}

		// whose race is copied, best first: the closest cars on pavement; on dirt the trucks' (Eldora) or the dirt cars' own race
		private static LeagueType[] Sources(LeagueType to, bool dirtTrack)
		{
			if (dirtTrack) return new LeagueType[] { LeagueType.TRUCK, LeagueType.DIRT, LeagueType.XFINITY, LeagueType.CUP };
			if (to == LeagueType.CUP) return new LeagueType[] { LeagueType.XFINITY, LeagueType.TRUCK };
			if (to == LeagueType.XFINITY) return new LeagueType[] { LeagueType.CUP, LeagueType.TRUCK };
			return new LeagueType[] { to == LeagueType.TRUCK ? LeagueType.XFINITY : LeagueType.TRUCK, to == LeagueType.TRUCK ? LeagueType.CUP : LeagueType.XFINITY, LeagueType.CUP };
		}

		public static bool IsDirt(ITrackInfo t) { return ((int)t.trackType & 0x10000) != 0; }

		private static void AfterAwake()
		{
			try { Sync(Stores()); } catch (Exception ex) { Error("adding races", ex); }
		}

		// makes the missing races and puts them in each league's look-up by id. Runs at every store start (the game reloads the stores) and before the
		// track screen shows, so a race stays known in the race itself, on a restart and back in the menu.
		private static void Sync(List<Store> stores)
		{
			// every track, with each league's race there (a day race before a night one)
			Dictionary<string, Dictionary<LeagueType, EventInfo>> all = new Dictionary<string, Dictionary<LeagueType, EventInfo>>();
			foreach (Store s in stores)
				foreach (object o in (IEnumerable)s.list)
				{
					EventInfo e = o as EventInfo;
					if (e == null || e.track == null || IsArcaDirt(Id(e))) continue;
					Dictionary<LeagueType, EventInfo> by;
					if (!IsDirt(e.track) && e.track.trackName != null) s_paved.Add(e.track.trackName);
					if (!all.TryGetValue(e.track.resourceId, out by)) all[e.track.resourceId] = by = new Dictionary<LeagueType, EventInfo>();
					EventInfo have;
					if (!by.TryGetValue(s.league, out have) || (have.timeOfDay != TimeOfDay.DAY && e.timeOfDay == TimeOfDay.DAY)) by[s.league] = e;
				}
			foreach (Store s in stores)
			{
				object res = s_resList.GetValue(s.store);
				IDictionary<EventId, IEventInfo> dict = res == null ? null : s_dict.GetValue(res) as IDictionary<EventId, IEventInfo>;
				if (dict == null) continue;
				if (s.league == LeagueType.CUP) SpecialEvents.Add(s.prefix, s.list, dict);
				// known ones first: they must not wait until the league they come from is loaded again
				foreach (KeyValuePair<string, Copy> k in s_copies) if (k.Key.StartsWith(s.prefix + "_", StringComparison.Ordinal) && Alive(k.Value)) dict[((IIdResourceType<EventId>)k.Value.ev).id] = k.Value.ev;
				int made = 0, n = 0;
				foreach (KeyValuePair<string, Dictionary<LeagueType, EventInfo>> t in all)
				{
					if (t.Value.ContainsKey(s.league)) continue;
					string id = s.prefix + "_" + t.Key + SUFFIX;
					Copy c;
					if (!s_copies.TryGetValue(id, out c) || !Alive(c))
					{
						EventInfo src = null;
						foreach (LeagueType from in Sources(s.league, IsDirt(First(t.Value).track)))
							if (t.Value.TryGetValue(from, out src)) break;
						if (src == null) continue;
						EventInfo fresh = Make(src, id, s.league);
						if (c != null && c.ev != null) Renew(c.ev, fresh);      // a championship under way holds on to this very object
						else s_copies[id] = c = new Copy { track = t.Key, ev = fresh };
						made++;
					}
					dict[((IIdResourceType<EventId>)c.ev).id] = c.ev;
					n++;
				}
				if (made > 0) Entrypoint.Log(s.league + ": " + n + " tracks without a race of their own (" + made + " races made)");
			}
		}

		private static bool Alive(Copy c) { return c.ev != null && (c.ev.track as UnityEngine.Object) != null; }

		// the track behind a copy was unloaded with its store: the same copy gets the new one's data
		internal static void Renew(EventInfo old, EventInfo fresh)
		{
			foreach (FieldInfo f in typeof(EventInfo).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)) f.SetValue(old, f.GetValue(fresh));
			UnityEngine.Object.Destroy(fresh);
		}

		private static EventInfo First(Dictionary<LeagueType, EventInfo> d) { foreach (EventInfo e in d.Values) return e; return null; }

		internal static void Set(object o, string name, object v)
		{
			FieldInfo f = AccessTools.Field(o.GetType(), name);
			if (f == null) throw new MissingFieldException(o.GetType().Name, name);
			f.SetValue(o, v);
		}

		internal static EventInfo Make(EventInfo src, string id, LeagueType league)
		{
			EventInfo ev = UnityEngine.Object.Instantiate(src);
			ev.name = id;
			ev.hideFlags = HideFlags.DontUnloadUnusedAsset;   // no DontDestroyOnLoad: not a GameObject -> error log -> the game's ErrorHandler quits
			UnityEngine.Object ida = UnityEngine.Object.Instantiate((UnityEngine.Object)AccessTools.Field(typeof(EventInfo), "_id_asset").GetValue(src));
			ida.hideFlags = HideFlags.DontUnloadUnusedAsset;
			EventId eid = new EventId();
			Set(eid, "m_val", id);
			Set(ida, "m_id", eid);
			Set(ev, "_id_asset", ida);
			foreach (string k in new string[] { "SIX_TRACK", "TWELVE_TRACK", "SHORT_TRACK", "SPEEDWAY", "SUPERSPEEDWAY", "ROADCOURSE" })
			{
				FieldInfo f = AccessTools.Field(typeof(EventInfo), "_multiplayerEventSet_" + k);
				if (f != null) f.SetValue(ev, false);
			}
			// the dirt series has no stages and no pace car
			if (league == LeagueType.DIRT) foreach (string k in new string[] { "_stage1EndLap", "_stage2EndLap", "_stage3EndLap" }) Set(ev, k, 0);
			return ev;
		}

		private static List<TrackSelectionInfo> s_full;
		private static void BeforeFilters(List<TrackSelectionInfo> __result) { s_full = (s_screen == 0 && s_builder == 0) || __result == null ? null : new List<TrackSelectionInfo>(__result); }

		private static void AfterBuild(IEventList el, List<TrackSelectionInfo> __result)
		{
			List<TrackSelectionInfo> full = s_full; s_full = null;
			if ((s_screen == 0 && s_builder == 0) || __result == null || el == null) return;
			try
			{
				List<Store> stores = Stores();
				Store cur = null;
				foreach (Store s in stores) if (ReferenceEquals(s.list, el)) cur = s;
				if (cur == null) return;   // a multiplayer event set, not a league's list
				Sync(stores);
				// in championships only the Duels, where everybody starts the 500: the small fields of the others would leave most drivers without points
				if (cur.league == LeagueType.CUP) SpecialEvents.Show(cur.prefix, cur.list, __result, s_builder > 0);
				bool y2022 = N22Leagues.RealFuture();
				HashSet<string> shown = new HashSet<string>();
				foreach (TrackSelectionInfo i in __result) if (i.trackInfo != null) shown.Add(i.trackInfo.resourceId);
				int late = LateModelTracks.PutBack(full, __result, shown), added = late;
				foreach (KeyValuePair<string, Copy> c in s_copies)
				{
					if (!c.Key.StartsWith(cur.prefix + "_", StringComparison.Ordinal) || !Alive(c.Value) || shown.Contains(c.Value.track)) continue;
					// the 2022 season swaps Bristol Dirt's pit road and walls for its Cup-only ones: nothing there for another series
					if (y2022 && c.Value.track == "BristolDirt") continue;
					if (cur.list.GetById(((IIdResourceType<EventId>)c.Value.ev).id) == null) continue;
					if (s_builder > 0 && EventListUtil.GetEventInfo(((IIdResourceType<EventId>)c.Value.ev).id) == null) continue;   // the builder asks the current league, and stops on a race it can't find
					__result.Add(new TrackSelectionInfo(c.Value.ev.track, ((IIdResourceType<EventId>)c.Value.ev).id));
					shown.Add(c.Value.track);
					added++;
				}
				if (added == 0) return;
				__result.Sort((a, b) => string.Compare(a.trackInfo.fullName, b.trackInfo.fullName));
				string msg = (s_builder > 0 ? "championship builder, " : "track screen, ") + cur.league + (y2022 ? " 2022" : "") + ": " + added + " tracks added" + (late > 0 ? " (" + late + " of the Late Model mod)" : "") + ", " + __result.Count + " in all";
				if (s_logged.Add(msg)) Entrypoint.Log(msg);
			}
			catch (Exception ex) { Error("track screen", ex); }
		}
	}
}
