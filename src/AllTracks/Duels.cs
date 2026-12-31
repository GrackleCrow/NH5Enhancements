// The Daytona Duels (2026-12-29, tester): one special event of three loads of the track. Qualifying with the whole field; the player's Duel (odd places in qualifying the first, even ones the
// second; 60 laps, no stages, at night, half of the cars); the Daytona 500 with everybody, first row from qualifying, the inside from Duel 1, the outside from Duel 2. The Duel without the player is worked out
// (DuelMath.cs). The loading itself is the fan vote's (FanVote.cs): its race menu hook makes the first change, its coroutine asks Next when a race is left.
// Without qualifying the starting places are drawn. A Duel that is left before its end ends the event, as leaving any race does.
// Logo and trophy of the Duels: the ones the game still has from its own Duels ("refs/..." in its resources), read from the player's game; special_events/daytona_duels.png goes first.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MGI;
using MGI.EventData;
using MGI.GameState;
using UnityEngine;

namespace H5AllTracks
{
	internal static class Duels
	{
		internal const string KEY = "daytona_duels";
		internal const int NONE = 0, QUALIFYING = 1, DUEL = 2, RACE = 3;
		internal static int Now;                                                                // which of the loads is on
		private const int LAPS = 60, RACE_LAPS = 200, LEAST = 6;
		private static readonly System.Random s_rnd = new System.Random();
		private static MethodInfo s_season; private static bool s_hooked; private static int s_errors;

		private static List<CarEntry> s_all; private static int[] s_time;                      // the field by its place in qualifying
		private static List<int>[] s_duel; private static int s_mine; private static bool s_drawn;
		private static List<int> s_on, s_finish;                                               // who is on the track, in the order of the car list, and how they finished
		private static List<int>[] s_end;                                                      // both Duels
		private static List<int> s_grid;
		private static H5PitRoad.AiAnger.Moods s_moods; internal static H5PitRoad.AiAnger.Moods Moods { get { return Now == RACE ? s_moods : null; } }      // what the drivers thought of each other when the Duel was over

		// the race's data, three ways
		private static Sprite s_duelLogo, s_raceLogo; private static UnityEngine.Object s_duelTrophy, s_raceTrophy;
		private static Dictionary<string, object> s_day, s_night;

		private static void Error(string what, Exception ex) { if (s_errors++ < 8) Entrypoint.Log("duels: " + what + " failed: " + ex); }

		internal static void Install(Harmony h)
		{
			MethodInfo over = AccessTools.Method(typeof(MGIGameMaster), "NotifyContestOver", new Type[] { typeof(bool) }); s_season = AccessTools.Method(AccessTools.TypeByName("MGI.UI.UIRaceEntryPoint"), "get_current_season_info");
			if (over == null) { Entrypoint.Log("duels: the end of a race not found, the event is the Daytona 500 only"); return; }
			h.Patch(over, null, new HarmonyMethod(typeof(Duels), "AfterOver")); s_hooked = true; Entrypoint.Log("duels: hooked");
		}

		private static Dictionary<string, object> Times(EventInfo e)
		{
			Dictionary<string, object> d = new Dictionary<string, object>();
			foreach (FieldInfo f in typeof(EventInfo).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public))
				if (f.Name == "_timeOfDay" || f.Name.EndsWith("Hour", StringComparison.Ordinal) || f.Name.EndsWith("SkyIdx", StringComparison.Ordinal) || f.Name.EndsWith("SunOverride", StringComparison.Ordinal)) d[f.Name] = f.GetValue(e);
			return d;
		}
		private static object Get(object o, string field) { FieldInfo f = AccessTools.Field(o.GetType(), field); return f == null ? null : f.GetValue(o); }
		private static UnityEngine.Object Refs(EventInfo e) { return Get(e, "_refs") as UnityEngine.Object; }

		// the event was made from the 500: its data and the Duels' beside it. own = the player's own logo
		internal static void Made(EventInfo ev, EventInfo src, IEnumerable races, Sprite own)
		{
			UnityEngine.Object r = Refs(src), d = Resources.Load("refs/cup_daytona-event1_qualifyingrace1_refs");
			s_raceLogo = Get(r, "_eventLogo") as Sprite; s_raceTrophy = Get(r, "_trophy") as UnityEngine.Object;
			s_duelLogo = own ?? (d == null ? null : Get(d, "_eventLogo") as Sprite) ?? s_raceLogo; s_duelTrophy = (d == null ? null : Get(d, "_trophy") as UnityEngine.Object) ?? s_raceTrophy;
			s_day = Times(src); s_night = null; string from = "none, by day";
			foreach (object o in races) { EventInfo e = o as EventInfo; if (e == null || e.track == null || e.track.resourceId != src.track.resourceId || e.timeOfDay != TimeOfDay.NIGHT) continue; s_night = Times(e); from = AllTracks.Id(e); break; }
			Entrypoint.Log("duels: logo " + (own != null ? "of the player" : d != null ? "of the game's own Duels" : "of the 500") + ", night of " + from); Look(ev, NONE);
		}
		private static void Look(EventInfo e, int now)
		{
			if (e == null || s_day == null) return; bool duel = now == DUEL;
			AllTracks.Set(e, "_eventName", duel ? (s_duel == null ? "Daytona Duels" : "Daytona Duel " + (s_mine + 1)) : now == RACE ? "Daytona 500" : "Daytona Duels + 500");
			AllTracks.Set(e, "_laps", duel ? LAPS : RACE_LAPS);
			foreach (KeyValuePair<string, object> t in duel && s_night != null ? s_night : s_day) AllTracks.Set(e, t.Key, t.Value);
			UnityEngine.Object r = Refs(e); if (r == null) return;
			AllTracks.Set(r, "_eventLogo", now == RACE || (now == QUALIFYING && s_raceLogo != null) ? s_raceLogo : s_duelLogo); if (s_raceTrophy != null) AllTracks.Set(r, "_trophy", duel ? s_duelTrophy : s_raceTrophy);
		}
		private static EventInfo Event() { MGIOptionsHub g = MGIOptionsHub.GetGlobal(); EventInfo e = g == null ? null : g.GetEventInfo() as EventInfo; return e != null && AllTracks.Id(e).EndsWith("-Special-" + KEY, StringComparison.Ordinal) ? e : null; }
		private static void Go(int now) { Now = now; Look(Event(), now); }

		// a race starts from the menus
		internal static void New(int cars)
		{
			End(); if (Event() == null || !s_hooked || !FanVote.Ready) return; s_scored = Scored();
			if (cars < LEAST) { Entrypoint.Log("duels: " + cars + " cars are too few, only the 500"); Go(RACE); return; }
			if (FanVote.PracticeOnly) return;
			Go(QUALIFYING); Entrypoint.Log("duels: " + cars + " cars in the event");
		}
		internal static void End()
		{
			s_all = null; s_duel = s_end = null; s_on = s_finish = s_grid = null; s_drawn = false; s_mine = 0; s_moods = null;
			try { Go(NONE); } catch (Exception ex) { Now = NONE; Error("back to the event", ex); }
		}
		internal static void Before() { Look(Event(), DUEL); }                                 // the loading screen of the Duel is made before the field is known
		internal static void Alone() { Go(RACE); Entrypoint.Log("duels: no Duels, all cars start in the 500"); }

		// after qualifying. field = all cars by their place, time = as the engine has it, 0 = none
		internal static bool Choose(List<CarEntry> field, List<int> time)
		{
			if (field.Count < LEAST || field.Count > 48) return false;
			s_drawn = time.TrueForAll(t => t <= 0);
			if (s_drawn) for (int i = field.Count - 1; i > 0; i--) { int k = s_rnd.Next(i + 1); CarEntry e = field[i]; field[i] = field[k]; field[k] = e; }
			s_all = field; s_time = time.ToArray(); List<int> players = new List<int>(); for (int i = 0; i < field.Count; i++) if (field[i].IsPlayerCar()) players.Add(i);
			s_duel = DuelMath.Split(field.Count, players); s_mine = players.Count > 0 && s_duel[1].Contains(players[0]) ? 1 : 0;
			Entrypoint.Log("duels: " + (s_drawn ? "no qualifying, places drawn" : "qualified") + ": " + Names(Count(field.Count)));
			for (int d = 0; d < 2; d++) Entrypoint.Log("duels: Duel " + (d + 1) + (d == s_mine ? " (the player's)" : "") + ": " + Names(s_duel[d]));
			Go(DUEL); Put(s_duel[s_mine]); return true;
		}
		private static List<int> Count(int n) { List<int> l = new List<int>(); for (int i = 0; i < n; i++) l.Add(i); return l; }
		private static void Put(List<int> who)
		{
			s_on = who; s_finish = null; List<CarEntry> l = new List<CarEntry>(); List<int> t = new List<int>(); foreach (int i in who) { l.Add(s_all[i]); t.Add(s_drawn ? 0 : s_time[i]); }
			FanVote.Grid(l, t);
		}
		private static string Names(List<int> l) { string s = ""; for (int i = 0; i < l.Count; i++) s += (i == 0 ? "" : ", ") + (i + 1) + " " + SpecialEvents.Name(s_all[l[i]]); return s; }

		// MGIGameMaster.NotifyContestOver: a session is over (false) or given up (true; also before a restart). A player who is out: the race as it stands
		private static void AfterOver(bool __0)
		{
			try
			{
				if (Now != DUEL || s_on == null || PhysDLL.GetRaceMode() != PhysType.RaceMode.RM_RACE) return;
				if (__0) { if (s_finish != null) Entrypoint.Log("duels: the Duel is run again"); s_finish = null; s_moods = null; return; }
				CRecordProvider rec = MGIProviderManager.GetGlobal().GetRecordProvider(); bool whole = rec.HasConsolidated(); PhysType.LPlaceList p = new PhysType.LPlaceList(); if (!whole) PhysDLL.LMPhysicsGetPlaceList(out p);
				List<int> f = new List<int>(); int n = whole ? s_on.Count : Math.Min(p.cnt, p.car_by_place.Length);
				for (int i = 0; i < n; i++) { int car = whole ? rec.GetCarByPlace(i) : p.car_by_place[i]; if (car >= 0 && car < s_on.Count && !f.Contains(s_on[car])) f.Add(s_on[car]); }
				foreach (int i in s_on) if (!f.Contains(i)) f.Add(i);
				try { s_moods = H5PitRoad.AiAnger.Take(); } catch (Exception ex) { s_moods = null; Error("moods", ex); }
				s_finish = f; Entrypoint.Log("duels: Duel " + (s_mine + 1) + " finished" + (whole ? "" : ", the player is out") + ": " + Names(f));
			}
			catch (Exception ex) { Error("result", ex); }
		}

		// Championship: the game gives points for every race that is over, also for the Duel, with half of the field, and goes on to the next event. Only the 500 counts, so the Duel's result is taken back
		// before the 500 is loaded, as the game does it itself when a race is run again. A Duel given up was never handed in: the championship stays at Daytona.
		private static int s_scored = -1;                                                        // races in the championship before this event, -1 = none on
		private static int Scored() { ISeasonProgress p = GSProxy.GetCurrentGameMode() == GSProxy.GameMode.CHAMPIONSHIP ? GSProxy.gameState.GetSeasonProgress() : null; return p == null ? -1 : p.IsSeasonFinished() ? p.GetSeasonInfo().seasonEventList.Count : p.GetCurrentEventIdx(); }      // the index stays on the last race when the season is over
		private static void Unscore()
		{
			if (s_scored < 0) return; int now = Scored(); if (now <= s_scored) return;
			GSProxy.gameState.GetStandingsResultsHandler().RemoveLastSubmittedRaceResults(Event()); int left = Scored();
			Entrypoint.Log("duels: championship: the Duel's points taken back, race " + (left + 1) + " again" + (left == s_scored ? "" : ", expected race " + (s_scored + 1)));
		}

		// a race has been left: true = one more to load
		internal static bool Next()
		{
			if (Now != DUEL) return false;
			Unscore();
			if (s_finish == null) { Entrypoint.Log("duels: the Duel was left before its end, no 500"); return false; }
			s_end = new List<int>[2]; s_end[s_mine] = s_finish; s_end[1 - s_mine] = DuelMath.Simulate(s_duel[1 - s_mine], s_rnd);
			Entrypoint.Log("duels: Duel " + (2 - s_mine) + ", worked out: " + Names(s_end[1 - s_mine]));
			s_grid = DuelMath.Grid(s_all.Count, s_end[0], s_end[1]); Entrypoint.Log("duels: the 500 starts: " + Names(s_grid));
			Go(RACE); Put(s_grid); return true;
		}

		// what the winner gets: the game loads it once per event. null = leave it
		internal static IEnumerator Trophy()
		{
			if (Now == NONE || !MGI.TrophyManager.TrophyManager.isInstantiated) return null;
			return MGI.TrophyManager.TrophyManager.LoadTrophies(Event(), s_season == null ? null : s_season.Invoke(null, null) as ISeasonInfo);
		}

		// the race's menu opens: where the player starts and why, in the game's own pre-race stories
		internal static bool NoPole { get { return Now == DUEL || s_drawn; } }
		internal static void Story()
		{
			if ((Now != DUEL && Now != RACE) || s_on == null) return; if (FanStory.There()) return;
			CarList l = CarList.GetGlobal(); int me = -1; for (int i = 0; i < l.Count() && me < 0; i++) if (!l[i].IsPaceCar() && l[i].IsPlayerCar()) me = i;
			if (Now == DUEL)
			{
				if (me >= 0 && me < s_on.Count) FanStory.Tell(me, "Daytona Duel " + (s_mine + 1), (s_drawn ? "You drew the" : "You qualified") + " " + Place(s_on[me]) + (s_drawn ? " spot" : "") + " and start " + Place(me) + ". " + (s_on[me] < 2 ? "You are already on the front row of the 500." : "Your finish sets your spot in the 500."));
				return;
			}
			if (s_end == null) return;
			int won = s_on.IndexOf(s_end[1 - s_mine][0]); if (won >= 0) FanStory.Tell(won, "Duel Winner!", "[NAME] won Duel " + (2 - s_mine) + " and starts " + Place(won) + " today.");
			if (me >= 0 && me < s_on.Count) { int at = s_finish == null ? s_end[s_mine].IndexOf(s_on[me]) : s_finish.IndexOf(s_on[me]); FanStory.Tell(me, at == 0 ? "You won your Duel!" : "The Daytona 500", (at == 0 ? "You" : "You finished " + Place(at) + " in Duel " + (s_mine + 1) + " and") + " start " + Place(me) + (s_on[me] < 2 ? ", on the front row from " + (s_drawn ? "the draw." : "qualifying.") : ".")); }
		}
		private static string Place(int i) { return (i + 1) + FanStory.Th(i + 1); }
	}
}
