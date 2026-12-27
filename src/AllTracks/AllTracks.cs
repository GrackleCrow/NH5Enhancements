// The track list. In Heat 5 a series can race where its league's store (LeagueDataStore: Cup, Xfinity, Truck, Dirt; every added series sits on one
// of the four) has a race. For each track a league has no race at, this makes a copy of another league's race there ("<League>_<track>-AllTracks").
// The copy is NOT put in the store's race list: career, season, custom season, multiplayer, "win at every track" awards and the other mods all read
// that list. It goes only into the store's look-up by id, and into the list the single race track screen builds for itself.
// The copy keeps its source's unlock key, so a track of a DLC that is not owned stays locked.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MGI;
using MGI.EventData;
using MGI.GameState;
using MGI.TrackData;
using MGI.Types;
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
			h.Patch(build, null, new HarmonyMethod(typeof(AllTracks), "AfterBuild") { priority = Priority.Last });   // after the loader hides ARCA's races
			Entrypoint.Log("hooked the single race track list");
		}

		public static bool IsCopy(string id) { return s_copies.ContainsKey(id); }
		public static bool IsArcaDirt(string id) { return id.EndsWith(ARCA, StringComparison.Ordinal); }
		public static string Id(IEventInfo e) { return ((IIdResourceType<EventId>)e).id.ToString(); }

		private static void Error(string what, Exception ex) { if (s_errors++ < 5) Entrypoint.Log(what + " failed: " + ex); }

		private static void ScreenIn() { s_screen++; }
		private static void ScreenOut() { if (s_screen > 0) s_screen--; }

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
					if (!all.TryGetValue(e.track.resourceId, out by)) all[e.track.resourceId] = by = new Dictionary<LeagueType, EventInfo>();
					EventInfo have;
					if (!by.TryGetValue(s.league, out have) || (have.timeOfDay != TimeOfDay.DAY && e.timeOfDay == TimeOfDay.DAY)) by[s.league] = e;
				}
			foreach (Store s in stores)
			{
				object res = s_resList.GetValue(s.store);
				IDictionary<EventId, IEventInfo> dict = res == null ? null : s_dict.GetValue(res) as IDictionary<EventId, IEventInfo>;
				if (dict == null) continue;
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
						s_copies[id] = c = new Copy { track = t.Key, ev = Make(src, id, s.league) };
						made++;
					}
					dict[((IIdResourceType<EventId>)c.ev).id] = c.ev;
					n++;
				}
				if (made > 0) Entrypoint.Log(s.league + ": " + n + " tracks without a race of their own (" + made + " races made)");
			}
		}

		private static bool Alive(Copy c) { return c.ev != null && (c.ev.track as UnityEngine.Object) != null; }

		private static EventInfo First(Dictionary<LeagueType, EventInfo> d) { foreach (EventInfo e in d.Values) return e; return null; }

		private static void Set(object o, string name, object v)
		{
			FieldInfo f = AccessTools.Field(o.GetType(), name);
			if (f == null) throw new MissingFieldException(o.GetType().Name, name);
			f.SetValue(o, v);
		}

		private static EventInfo Make(EventInfo src, string id, LeagueType league)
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

		private static void AfterBuild(IEventList el, List<TrackSelectionInfo> __result)
		{
			if (s_screen == 0 || __result == null || el == null) return;
			try
			{
				List<Store> stores = Stores();
				Store cur = null;
				foreach (Store s in stores) if (ReferenceEquals(s.list, el)) cur = s;
				if (cur == null) return;   // a multiplayer event set, not a league's list
				Sync(stores);
				bool y2022 = N22Leagues.RealFuture();
				HashSet<string> shown = new HashSet<string>();
				foreach (TrackSelectionInfo i in __result) if (i.trackInfo != null) shown.Add(i.trackInfo.resourceId);
				int added = 0;
				foreach (KeyValuePair<string, Copy> c in s_copies)
				{
					if (!c.Key.StartsWith(cur.prefix + "_", StringComparison.Ordinal) || !Alive(c.Value) || shown.Contains(c.Value.track)) continue;
					// the 2022 season swaps Bristol Dirt's pit road and walls for its Cup-only ones: nothing there for another series
					if (y2022 && c.Value.track == "BristolDirt") continue;
					if (cur.list.GetById(((IIdResourceType<EventId>)c.Value.ev).id) == null) continue;
					__result.Add(new TrackSelectionInfo(c.Value.ev.track, ((IIdResourceType<EventId>)c.Value.ev).id));
					shown.Add(c.Value.track);
					added++;
				}
				if (added == 0) return;
				__result.Sort((a, b) => string.Compare(a.trackInfo.fullName, b.trackInfo.fullName));
				string msg = "track screen, " + cur.league + (y2022 ? " 2022" : "") + ": " + added + " tracks added, " + __result.Count + " in all";
				if (s_logged.Add(msg)) Entrypoint.Log(msg);
			}
			catch (Exception ex) { Error("track screen", ex); }
		}
	}
}
