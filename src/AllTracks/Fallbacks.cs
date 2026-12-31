// The race itself, only for the races All Tracks added (plus the AI line of the track loader's ARCA dirt races).
// Tester (2026-12-25): "i want to keep the same physics per series" -> every series keeps its own chassis, engine, gearbox and tires everywhere (a
// series mod's own physics too). Only what a track lacks for that series is filled in: setups, AI line, AI pace.
// 1. Cup / Xfinity / Truck cars on dirt: Heat 5's own setups for Cup cars at Bristol Dirt (setups are shares of each chassis' own range) with pavement
//    gears (longer ones where the straights are long: Jefferson, Richmond Dirt); at Jefferson, a road course, that track's setups. The tracks' only recorded AI line is the dirt cars' (without a line for its league the AI
//    crawls down the middle at 70 mph): use that at DirtAi of the pace. 0.80 (Heat 5's trucks at Eldora and Cup cars at Bristol Dirt
//    against the dirt cars) was too slow: tester, Charlotte Dirt at 100, AI leader 18.9 s a lap, then 16.6-17.5 s with the tester ahead -> 0.90;
//    then "bumped a little" -> 0.95 (100 is now what 105 was).
//    No pace car (nowhere to put one), the AI may leave its pit stall, and no more cars than the track has pit stalls.
// 2. Dirt cars on pavement: no setups and no AI skill there (the game stops with an error) -> the trucks' setups with the dirt car's own two gears, the
//    Cup cars' line and skill x PavementAi (the dirt car is the lightest, strongest car in the game). They have no restrictor-plate engine or body, so
//    they run their normal ones at superspeedways.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using D2DConvertedDataWarehouse;
using HarmonyLib;
using MGI;
using MGI.GameState;
using NHostData;
using UnityEngine;

namespace H5AllTracks
{
	public static class Fallbacks
	{
		public static float DirtAi = 0.95f, PavementAi = 1.10f;

		private enum Kind { None, OnDirt, DirtCars, ArcaDirt }

		private static int s_errors;
		private static string s_lastLog;

		public static void Install(Harmony h)
		{
			Type me = typeof(Fallbacks);
			Patch(h, AccessTools.Method(typeof(Finder), "GetTrackData"), null, new HarmonyMethod(me, "AfterFinder") { priority = Priority.Last });
			Patch(h, AccessTools.Method(AccessTools.TypeByName("DLLGameDataHelper"), "GetDefaultChassisData"), new HarmonyMethod(me, "BeforeChassis"), new HarmonyMethod(me, "AfterChassis") { priority = Priority.Last });
			Patch(h, AccessTools.Method(typeof(CarDataProvider), "get_league_track_data"), null, new HarmonyMethod(me, "AfterSetups") { priority = Priority.Last });   // after the loader's own setups for added tracks
			Patch(h, AccessTools.Method(typeof(MGIGhostDataProvider), "FindGhostDataForCurrentLeague"), null, new HarmonyMethod(me, "AfterGhost") { priority = Priority.Last });
			Patch(h, AccessTools.Method(typeof(MGIGhostDataProvider), "AdjustSkillTable"), new HarmonyMethod(me, "BeforeSkill"), null);
			Patch(h, AccessTools.Method(typeof(CarList), "should_add_pacecar"), null, new HarmonyMethod(me, "AfterPaceCar"));
			Patch(h, AccessTools.Method(typeof(AI), "SetDirtSeriesNeverPit_Fuel"), new HarmonyMethod(me, "BeforeNeverPit"), null);
			Patch(h, AccessTools.Method(typeof(CarList), "SetParticipants", new Type[] { typeof(List<CarEntry>) }), new HarmonyMethod(me, "BeforeField") { priority = Priority.Last }, null);   // after the other field sizes
			LateModelTracks.Install(h);
			Type tracks = Loader.T("H5TrackLoader.Tracks");   // added tracks' own setups (setups.txt) are per league
			MethodInfo sl = tracks == null ? null : AccessTools.Method(tracks, "SetupLeague");
			if (sl != null) Patch(h, sl, null, new HarmonyMethod(me, "AfterSetupLeague"));
			else Entrypoint.Log("the loader's track setups not found - dirt cars use the donor track's truck setup there");
		}

		private static void Patch(Harmony h, MethodInfo m, HarmonyMethod pre, HarmonyMethod post)
		{
			if (m == null) throw new MissingMethodException("a game function is missing (" + (pre ?? post).methodName + ")");
			h.Patch(m, pre, post);
		}

		private static void Error(string what, Exception ex) { if (s_errors++ < 5) Entrypoint.Log(what + " failed: " + ex); }
		private static void LogOnce(string s) { if (s != s_lastLog) { s_lastLog = s; Entrypoint.Log(s); } }

		private static IEventInfo Event()
		{
			MGIOptionsHub g = MGIOptionsHub.GetGlobal();
			return g == null ? null : g.GetEventInfo();
		}

		private static Kind Now()
		{
			try
			{
				IEventInfo e = Event();
				if (e == null || e.track == null) return Kind.None;
				string id = AllTracks.Id(e);
				if (AllTracks.IsArcaDirt(id)) return Kind.ArcaDirt;
				if (!AllTracks.IsCopy(id)) return Kind.None;
				bool dirtLeague = MGIOptionsHub.GetGlobal().GetLeague() == LeagueType.DIRT, dirtTrack = AllTracks.IsDirt(e.track);
				return dirtTrack && !dirtLeague ? Kind.OnDirt : dirtLeague && !dirtTrack ? Kind.DirtCars : Kind.None;
			}
			catch (Exception) { return Kind.None; }
		}

		private static bool RoadCourse() { return ((int)Event().track.trackType & 3) == 3; }

		// ---- track data: setups, AI, tires, skill ----
		private class Data : ID2DConvertedTrackData
		{
			private readonly ID2DConvertedTrackData m_orig;
			public Data(ID2DConvertedTrackData orig) { m_orig = orig; }

			private static LeagueType Map(LeagueType lt)
			{
				Kind k = Now();
				if (k == Kind.DirtCars) return LeagueType.TRUCK;
				if (k == Kind.OnDirt) return RoadCourse() ? LeagueType.DIRT : LeagueType.TRUCK;   // the other dirt tracks give every league the same
				return lt;
			}

			// the track's grip, tire wear and fuel numbers: the series' own; pavement tracks have none for the dirt cars
			private static LeagueType Track(LeagueType lt) { return Now() == Kind.DirtCars ? LeagueType.TRUCK : lt; }

			void ID2DConvertedTrackData.TweakAI(AI o, LeagueType lt) { m_orig.TweakAI(o, Track(lt)); }
			void ID2DConvertedTrackData.TweakPhysics(D2DConvertedDataWarehouse.Physics o, LeagueType lt)
			{
				m_orig.TweakPhysics(o, Track(lt));
				Kind k = Now();
				if (k == Kind.OnDirt) CupDirtTires(o);
				if (k != Kind.DirtCars) return;
				// the track may ask for a restrictor engine or superspeedway body by name; the dirt chassis has none
				D2DConvertedDataWarehouse.Physics std = D2DConvertedDataWarehouse.Physics.MakeDefault();
				foreach (FieldInfo f in typeof(D2DConvertedDataWarehouse.Physics).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
					if (f.FieldType == typeof(string)) f.SetValue(o, f.GetValue(std));
			}

			// 1.2, tester. The dirt tracks' tire numbers are made for the light, high-downforce dirt
			// car. For its Cup cars at Bristol Dirt Heat 5 has its own: tires 40% softer (they let go slowly) with 1.5 x grip on a harder compound.
			private static void CupDirtTires(D2DConvertedDataWarehouse.Physics o)
			{
				float was = o.stiff_rr, grip = o.compound_rr * o.grip_rr, left = o.compound_lr * o.grip_lr;
				o.SetAidsAndCompounds_Dirt_BristolCup();
				if (!RoadCourse())
				{
					// what the Bristol Dirt setups are made for
					o.lcamber = 1.5f; o.rcamber = -1.5f;
					o.normal_tire_pressure_l = 8.1f; o.normal_tire_pressure_r = 9.9f;
				}
				Entrypoint.Log(string.Format(CultureInfo.InvariantCulture, "tires: Heat 5's Cup dirt tires: stiffness {0:0.00} -> {1:0.00}, grip left {2:0.00} -> {3:0.00}, right {4:0.00} -> {5:0.00}",
					was, o.stiff_rr, left, o.compound_lr * o.grip_lr, grip, o.compound_rr * o.grip_rr));
			}

			SkillTable ID2DConvertedTrackData.GetSkillTable(Skill s, LeagueType lt)
			{
				SkillTable t = m_orig.GetSkillTable(s, Now() == Kind.DirtCars ? LeagueType.CUP : Map(lt));
				return t ?? m_orig.GetSkillTable(s, LeagueType.CUP) ?? m_orig.GetSkillTable(s, LeagueType.DIRT);
			}

			ID2DLeagueSpecificTrackData ID2DConvertedTrackData.GetLeagueSpecificTrackData(LeagueType lt)
			{
				if (Now() == Kind.OnDirt && !RoadCourse()) return DirtOval();
				return m_orig.GetLeagueSpecificTrackData(Map(lt)) ?? m_orig.GetLeagueSpecificTrackData(LeagueType.CUP) ?? m_orig.GetLeagueSpecificTrackData(LeagueType.DIRT);
			}
		}

		private static ID2DLeagueSpecificTrackData s_oval;

		// Heat 5's setups for its 2022 Cup race at Bristol Dirt
		private static ID2DLeagueSpecificTrackData DirtOval() { return s_oval ?? (s_oval = new BristolDirtDirtTrackDataDLC()); }

		// a setup's gears are the ratios themselves: they must fit the car's own gearbox
		private class Gears : ID2DLeagueSpecificTrackData, ID2DCarSetups
		{
			private readonly ID2DLeagueSpecificTrackData m_orig;
			private readonly bool m_dirtCar, m_five, m_road, m_long;
			public Gears(ID2DLeagueSpecificTrackData orig, bool dirtCar, bool five, bool road, bool fast) { m_orig = orig; m_dirtCar = dirtCar; m_five = five; m_road = road; m_long = fast; }

			private GarageSetup Fix(GarageSetup s)
			{
				if (m_dirtCar)
				{
					// two gears, 2.00 and 1.00. Its engine peaks at 6700 rpm (trucks 7466) and the car is faster: a taller final drive than the trucks'
					s.rear_end_ratio *= s.gearbox_3 * 0.85f;
					s.gearbox_0 = 2f; s.gearbox_1 = 1f; s.gearbox_2 = 1.4f; s.gearbox_3 = 1f;
				}
				// 2026-12-30, a race at Jefferson: the Cup car was on the limiter on the top straight and got too hot. The oval gears below end at 133 mph (2022
				// Cup), 147 (2020 Cup), 141 (Xfinity) and 137 (trucks), the straight is good for 140 to 150. Now Heat 5's own gears for Sonoma with a 4.00
				// final drive: 163, 163, 156, 151. The track's AI setup is the open dirt car's and has 85% grille tape, which takes nearly all the cooling.
				else if (m_road)
				{
					if (m_five) { s.gearbox_0 = 3.1f; s.gearbox_1 = 2.1f; s.gearbox_2 = 1.7f; s.gearbox_3 = 1.4f; s.gearbox_4 = 1.1f; }
					else { s.gearbox_0 = 2.35f; s.gearbox_1 = 1.9f; s.gearbox_2 = 1.45f; s.gearbox_3 = 1.1f; }
					s.rear_end_ratio = 4f; s.trim = 0f;
				}
				// Richmond Dirt, 0.73 miles: its straights are good for 145 to 150 mph. Limiter now 161 (2022 Cup), 165, 158, 154
				else if (m_long && m_five) { s.gearbox_0 = 3.4f; s.gearbox_1 = 2.1f; s.gearbox_2 = 1.6f; s.gearbox_3 = 1.4f; s.gearbox_4 = 1.2f; s.rear_end_ratio = 3.7f; }
				else if (m_long) { s.gearbox_0 = 3f; s.gearbox_1 = 2.1f; s.gearbox_2 = 1.4f; s.gearbox_3 = 1f; s.rear_end_ratio = 4.33f; }
				else if (m_five) { s.gearbox_0 = 3.4f; s.gearbox_1 = 2.1f; s.gearbox_2 = 1.6f; s.gearbox_3 = 1.4f; s.gearbox_4 = 1.2f; s.rear_end_ratio = 4.5f; }
				else { s.gearbox_0 = 3f; s.gearbox_1 = 2.1f; s.gearbox_2 = 1.4f; s.gearbox_3 = 1f; s.rear_end_ratio = 4.86f; }   // as the Bristol Dirt Cup plugin
				return s;
			}

			GarageSetup ID2DCarSetups.GetDefaultSetup() { return Fix(m_orig.GetDefaultSetup()); }
			GarageSetup ID2DCarSetups.GetAdvancedSetup() { return Fix(m_orig.GetAdvancedSetup()); }
			GarageSetup ID2DCarSetups.GetAISetup() { return Fix(m_orig.GetAISetup()); }
		}

		private static string s_gears;      // not LogOnce: the two lines would take turns
		private static void AfterSetups(ref ID2DLeagueSpecificTrackData __result)
		{
			if (__result == null || __result is Gears) return;
			Kind k = Now();
			if (k == Kind.DirtCars) __result = new Gears(__result, true, false, false, false);
			else if (k == Kind.OnDirt)
			{
				bool five = MGIOptionsHub.GetGlobal().GetLeague() == LeagueType.CUP && N22Leagues.RealFuture(), road = RoadCourse(), fast = AllTracks.Id(Event()).IndexOf("RichmondDirt", StringComparison.Ordinal) >= 0;
				__result = new Gears(__result, false, five, road, fast); GarageSetup s = ((ID2DCarSetups)__result).GetAISetup();
				string line = string.Format(CultureInfo.InvariantCulture, "gears on dirt{0}: {1} speed, top gear {2:0.00} x {3:0.00}, grille tape {4:0}%", road ? ", road course" : fast ? ", long straights" : "", five ? 5 : 4, five ? s.gearbox_4 : s.gearbox_3, s.rear_end_ratio, 100f * s.trim); if (line != s_gears) { s_gears = line; Entrypoint.Log(line); }
			}
		}

		private static void AfterFinder(ref ID2DConvertedTrackData __result)
		{
			if (__result == null || __result is Data) return;
			Kind k = Now();
			if (k != Kind.OnDirt && k != Kind.DirtCars) return;
			__result = new Data(__result);
			LogOnce("race " + AllTracks.Id(Event()) + ": " + (k == Kind.DirtCars ? "dirt cars on pavement, truck setups with their own gears" : RoadCourse() ? "dirt road course, the track's setups with pavement gears" : "on dirt, Cup setups of Bristol Dirt"));
		}

		private static void AfterSetupLeague(ref string __result)
		{
			if (__result == "DIRT" && Now() == Kind.DirtCars) __result = "TRUCK";
		}

		// ---- chassis ---- the league's own. Eldora names the dirt-truck chassis for every pavement league; the dirt car has a road course version
		private static void BeforeChassis(ref string chassis_name, ref string dirt_chassis_name)
		{
			Kind k = Now();
			if (k == Kind.OnDirt) chassis_name = null;
			else if (k == Kind.DirtCars && RoadCourse()) dirt_chassis_name = "DirtRoad";
		}

		private static void AfterChassis(PhysicsObjects.ICarPhysicsData __result)
		{
			Kind k = Now();
			if (__result != null && (k == Kind.OnDirt || k == Kind.DirtCars)) LogOnce("physics: " + __result.FriendlyName() + " (" + MGIOptionsHub.GetGlobal().GetLeague() + "'s own)");
		}

		// ---- the AI's line and pace ----
		private static MGIGhostData Ghost(params LeagueType[] order)
		{
			MGIProviderManager pm = MGIProviderManager.GetGlobal();
			if (pm == null || pm.transform.parent == null) return null;
			MGIGhostData[] all = pm.transform.parent.GetComponentsInChildren<MGIGhostData>(true);
			foreach (LeagueType lt in order)
				foreach (MGIGhostData g in all) if (g.GetLeague() == lt) return g;
			return null;
		}

		private static void AfterGhost(ref MGIGhostData __result)
		{
			try
			{
				Kind k = Now();
				if (k == Kind.None) return;
				if (k == Kind.DirtCars)
				{
					MGIGhostData t = Ghost(LeagueType.CUP, LeagueType.XFINITY, LeagueType.TRUCK);
					if (t != null) __result = t;
				}
				else if (__result == null) __result = Ghost(LeagueType.TRUCK, LeagueType.DIRT);
			}
			catch (Exception ex) { Error("AI line", ex); }
		}

		private static MethodInfo s_find;

		private static void BeforeSkill(SkillTable __0, ref LeagueType __1)
		{
			try
			{
				Kind k = Now();
				if (k == Kind.None || __0 == null) return;
				if (k == Kind.DirtCars)
				{
					__1 = LeagueType.CUP;   // the game's own factor from the line's league to Cup
					// at a superspeedway top speed counts, not cornering
					Scale(__0, ((int)Event().track.trackType & 3) == 2 ? 1f + (PavementAi - 1f) * 0.3f : PavementAi, "AI pace on the Cup cars' line");
					return;
				}
				if (s_find == null) s_find = AccessTools.Method(typeof(MGIGhostDataProvider), "FindGhostDataForCurrentLeague");
				MGIGhostData g = s_find.Invoke(null, null) as MGIGhostData;
				if (g == null) { LogOnce("no AI line at " + Event().track.resourceId + " - the AI will be slow"); return; }
				if (k == Kind.ArcaDirt && g.GetLeague() != LeagueType.DIRT) return;
				__1 = g.GetLeague();                                              // no pavement factor on top
				if (k == Kind.ArcaDirt) Scale(__0, 0.80f, "ARCA AI pace on the dirt cars' line");   // dirt-truck chassis: the trucks' pace
				else if (g.GetLeague() == LeagueType.DIRT) Scale(__0, DirtAi, "AI pace on the dirt cars' line");
				else Scale(__0, DirtAi * 20.03f / 15.90f, "AI pace on the dirt trucks' line");   // Eldora: the same pace, from the 395 hp trucks' slower line
			}
			catch (Exception ex) { Error("AI pace", ex); }
		}

		private static void Scale(SkillTable t, float f, string what)
		{
			float was = t.speed_factor;
			t.AdjustSkillFactor(f);
			if (f > 1f) t.max_adjusted_skill *= f;
			if (t.speedrating_laptime_override > 0f) t.speedrating_laptime_override /= f;   // the lap time that counts as speed rating 100
			Entrypoint.Log(what + ": " + was.ToString("0.000", CultureInfo.InvariantCulture) + " -> " + t.speed_factor.ToString("0.000", CultureInfo.InvariantCulture));
		}

		// ---- pace car, pit stalls, field ----
		private static void AfterPaceCar(ref bool __result) { if (__result && Now() == Kind.OnDirt) __result = false; }

		private static bool BeforeNeverPit(AI __instance)
		{
			if (Now() != Kind.OnDirt) return true;
			__instance.fuel_per_lap = 0.07333334f;   // as SetDirtSeriesNeverPit_Fuel, but can_pit stays on: else the AI never leaves its stall in practice
			return false;
		}

		// a new, shorter list replaces the argument: the caller's may be a reused roster
		private static void BeforeField(ref List<CarEntry> __0)
		{
			try
			{
				List<CarEntry> l = __0;
				if (l == null || MGIOptionsHub.IsMultiplayer()) return;
				IEventInfo now = Event();
				if (now == null || now.track == null) return;
				int max = LateModelTracks.MaxCars(now.track.resourceId), racing = 0;
				if (Now() == Kind.OnDirt) max = now.track.resourceId == "Eldora" ? 32 : 24;
				if (max <= 0) return;
				//   // pit stalls: Eldora 33, the others 24 or 25
				foreach (CarEntry e in l) if (e != null && !e.IsPaceCar()) racing++;
				int drop = racing - max;
				if (drop <= 0) return;
				Dictionary<int, int> places = Places();
				List<CarEntry> kept = new List<CarEntry>(l);
				if (places != null)
				{
					// a championship: the lowest in the points stay home
					List<CarEntry> ai = new List<CarEntry>();
					foreach (CarEntry e in l) if (e != null && !e.IsPlayerCar() && !e.IsPaceCar() && !e.IsNetCar()) ai.Add(e);
					Dictionary<CarEntry, int> rank = new Dictionary<CarEntry, int>();
					for (int i = 0; i < ai.Count; i++) { int p; ParticipantId id = ai[i].passport.participant_id; rank[ai[i]] = (id != null && places.TryGetValue(id.m_val, out p) ? p : 999) * 1000 + i; }
					ai.Sort((a, b) => rank[b].CompareTo(rank[a]));
					for (int i = 0; i < ai.Count && drop > 0; i++) { kept.Remove(ai[i]); drop--; }
				}
				for (int i = kept.Count - 1; i >= 0 && drop > 0; i--)
				{
					CarEntry e = kept[i];
					if (e == null || e.IsPlayerCar() || e.IsPaceCar() || e.IsNetCar()) continue;
					kept.RemoveAt(i);
					drop--;
				}
				__0 = kept;
				Entrypoint.Log("field: " + racing + " -> " + (max + drop) + " cars (pit stalls at " + Event().track.resourceId + (places == null ? "" : ", the lowest in the points left out") + ")");
			}
			catch (Exception ex) { Error("field size", ex); }
		}

		// each driver's place in a championship's points; null: no championship, or nobody has points yet
		private static Dictionary<int, int> Places()
		{
			try
			{
				if (GSProxy.GetCurrentGameMode() != GSProxy.GameMode.CHAMPIONSHIP) return null;
				ISeasonProgress p = GSProxy.gameState == null ? null : GSProxy.gameState.GetSeasonProgress();
				ISPParticipantStandingsInfo[] t = p == null || p.GetCurrentEventIdx() <= 0 ? null : p.GetCurrentStandingsInfo();
				if (t == null) return null;
				Dictionary<int, int> d = new Dictionary<int, int>();
				for (int i = 0; i < t.Length; i++) if (t[i] != null && t[i].participantId != null) d[t[i].participantId.m_val] = i;
				return d;
			}
			catch (Exception ex) { Error("championship places", ex); return null; }
		}
	}
}
