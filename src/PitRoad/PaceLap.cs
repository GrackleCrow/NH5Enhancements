// Pace Lap: the field rolls a lap at pace speed before the green of a race (2026-12-30, mod users via the tester).
// The game's rolling start is 5.5 s (behind the intro film about 96 s). The engine asks the game for that time (CPitInfoProvider.CalcRollingStartTime), puts the leader so many metres before the green point and
// holds every row in its place by the clock, round the whole track. So only the time is changed here. The last row starts just past the start/finish line: nobody crosses it before the green, no lap is counted.
// Restarts have a time of their own (10 s) and stay as they are. Offline, Heat 5's engine.
using System;
using HarmonyLib;

namespace H5PitRoad
{
	internal static class PaceLapMath
	{
		internal const float CAR = 5.2009f, WIDEST = 15.3f, PAST = 40f, SHORTEST = 5.5f, LONGEST = 240f;
		// metres from the leader to the last car
		internal static float Depth(int cars, int wide, float lap, float row) { return wide == 1 ? cars * Math.Max(6.2f, Math.Min(row, 0.6f * lap / 43f)) : (cars + wide - 1) / wide * row; }
		// seconds from the start to the green; green = metres from the green point to the line
		internal static float Time(float lap, float green, float speed, int cars, int wide, float row)
		{
			if (!(lap > 200f && lap < 30000f && speed > 5f && speed < 90f) || !(green >= 0f && green < lap)) return SHORTEST;
			float from = Depth(cars, wide, lap, row) + PAST;      // no room for that: the game's own start
			return Math.Max(SHORTEST, Math.Min(LONGEST, (lap - green - from) / speed));
		}
	}

	internal static class PaceLap
	{
		public static readonly string[] Labels = { "Off", "On" }, Keys = { "off", "on" };
		private static int s_set, s_errors; private static readonly System.Reflection.FieldInfo f_len = AccessTools.Field(typeof(CPitInfoProvider), "m_track_len"), f_cars = AccessTools.Field(typeof(CPitInfoProvider), "m_num_racing_cars");
		internal static int Setting { get { return s_set; } }
		internal static bool On { get { return s_set == 1; } }
		internal static bool Due { get; set; }      // the start that is built now has one
		internal static bool Rolling;                        // the field is on it (CautionDrive)
		internal static void Set(int v) { if (v < 0 || v >= Keys.Length) return; s_set = v; if (v == 0) Due = false; StartFormation.Plain(); PitRoad.Save(); }
		internal static void Read(string val) { s_set = Math.Max(0, Array.IndexOf(Keys, val)); }
		internal static void Reset() { s_set = 0; }

		internal static void Install(Harmony h)
		{
			System.Reflection.MethodInfo m = AccessTools.Method(typeof(CPitInfoProvider), "NHostData.IPitInfoProvider.CalcRollingStartTime");
			if (m == null || f_len == null || f_cars == null) { Entrypoint.Log("pace lap: the game's start time was not found, off"); return; }
			h.Patch(m, null, new HarmonyMethod(typeof(PaceLap), "AfterTime"));
			System.Reflection.MethodInfo c = AccessTools.Method(typeof(CPitInfoProvider), "calc_pit_speed"); if (c != null) h.Patch(c, null, new HarmonyMethod(typeof(PaceLap), "AfterTrack"));
		}

		// a track is loaded: the metres between two rows are the track's own, 4 to 10 m behind a car (2026-12-30, Bristol Dirt: 15.2 m a row; with 8.1 the last 14 cars stood behind the line, showed as the first and got a lap)
		private static float s_row = PaceLapMath.WIDEST;
		private static void AfterTrack(NHostData.IValueFileObjectCollectionProvider __0)
		{
			s_row = PaceLapMath.WIDEST;
			try
			{
				object ai = __0.GetTrackInfoObject("AI"); System.Reflection.FieldInfo f = ai == null ? null : ai.GetType().GetField("ym_restart_intercar"); object v = f == null ? null : f.GetValue(ai);
				if (v is float && (float)v > 1f && (float)v < 35f) s_row = PaceLapMath.CAR + (float)v;
			}
			catch (Exception ex) { Entrypoint.Log("pace lap: metres between the rows: " + ex.Message); }
		}
		private static void AfterTime(CPitInfoProvider __instance, bool __0, ref float __result)
		{
			Due = false; if (__0 || s_set == 0 || s_errors > 2) return;                      // __0: behind the intro film
			try
			{
				if (MGIOptionsHub.IsMultiplayer() || EngineFile.Other || !CautionDrive.Racing()) return;
				NHostData.IPitInfoProvider p = __instance; float lap = (float)f_len.GetValue(__instance), green = p.GetFlagOffset(), v = p.GetPitSpeed(); int cars = (int)f_cars.GetValue(__instance);
				float t = PaceLapMath.Time(lap, green, v, cars, StartFormation.Rows, Math.Max(s_row, StartFormation.Row)); if (!(t > __result + 5f)) { Entrypoint.Log("pace lap: none here (lap " + lap + " m, green " + green + " m before the line, " + v + " m/s)"); return; }
				Entrypoint.Log("pace lap: " + t.ToString("0") + " s at " + (v / 0.44704f).ToString("0") + " mph, " + (t * v).ToString("0") + " of " + lap.ToString("0") + " m, " + cars + " cars, " + StartFormation.Rows + " wide, a row every " + Math.Max(s_row, StartFormation.Row).ToString("0.0") + " m (the game: " + __result.ToString("0.0") + " s)");
				__result = t; Due = true;
			}
			catch (Exception ex) { s_errors++; Entrypoint.Log("pace lap: " + ex); }
		}
	}
}
