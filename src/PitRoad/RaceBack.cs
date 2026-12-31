// Racing to the Line: as NASCAR did until September 2003, a caution does not freeze the field, everybody races back to the start/finish line first (2026-12-30 tester).
// The yellow the engine has called is held (observer +0x4934, the step it comes out at, see SmartCaution.cs) until the first car starts the next lap; a lapped car that gets there before the leader has its lap back.
// On the last lap that is the finish. Stage ends are not touched. Meanwhile: a sign above the speedometer, the ticker under yellow. Offline, Heat 5's engine.
using System;
using System.Runtime.InteropServices;
using PhysType;

namespace H5PitRoad
{
	internal static class RaceBack
	{
		public static readonly string[] Labels = { "Off", "On" }, Keys = { "off", "on" };
		private const int CALLED = 0x4934, KIND = 0x4938, NEAR = 12, AHEAD = 30, LONGEST = 150 * 60;
		private static int s_set, s_errors, s_from, s_lead, s_at; private static bool s_done, s_final; private static readonly int[] s_report = new int[4];
		internal static int Setting { get { return s_set; } }
		internal static bool Holding { get; private set; }
		internal static float Waited { get; private set; }      // seconds the last yellow was held, for the replay
		internal static void Set(int v) { if (v < 0 || v >= Keys.Length) return; s_set = v; PitRoad.Save(); }
		internal static void Read(string val) { s_set = Math.Max(0, Array.IndexOf(Keys, val)); }
		internal static void Reset() { s_set = 0; }
		internal static bool Pending { get { return (Holding && !s_final) || s_done; } }
		internal static void Stop() { Holding = s_done = false; s_from = -1; }

		// before every physics step, after SmartCaution. obs = the detector (checked)
		internal static void Step(IntPtr obs, bool green)
		{
			if (!green || s_errors > 3 || (s_set == 0 && !Holding)) { if (Holding) Say("another flag came first"); Stop(); return; }
			if (s_from == -1) { s_from = 0; Waited = 0f; }                                        // a new green
			try
			{
				int now = PitRoad.Tick(), at = Marshal.ReadInt32(obs, CALLED);
				if (!Holding)
				{
					if (at < 0) { s_done = false; return; }
					if (s_done || !SmartCaution.Settled(Marshal.ReadInt32(obs, KIND))) return;
					for (int i = 0; i < 4; i++) s_report[i] = Marshal.ReadInt32(obs, KIND + 4 * i);
					s_final = LastLap.Leader();
					if (!s_final && AiWrecks.InWreck >= WreckChain.HUGE) { s_done = true; if (at < now + 2) Marshal.WriteInt32(obs, CALLED, now + 2); Say("yellow at once, " + AiWrecks.InWreck + " cars are in the wreck"); return; }
					Holding = true; s_from = now; s_at = at; s_lead = SegmentRace.Lead(obs); if (at < now + AHEAD) Marshal.WriteInt32(obs, CALLED, now + AHEAD);
					Say("yellow, car " + s_report[2] + ": they race to the line, the leaders are on lap " + s_lead + (s_final ? " (the last: to the finish)" : "")); return;
				}
				int lead = SegmentRace.Lead(obs), waited = now - s_from; bool late = waited > LONGEST && !s_final, huge = !s_final && AiWrecks.InWreck >= WreckChain.HUGE;      // 2026-12-30: 9 cars drove into a wreck of 26 at 280 mph on their way to the line, the yellow came after 33 s
				if (s_set != 0 && lead <= s_lead && !late && !huge && waited >= 0) { if (at < now + NEAR) Marshal.WriteInt32(obs, CALLED, now + AHEAD); return; }
				if (s_final && s_set != 0) { if (at < now + NEAR) Marshal.WriteInt32(obs, CALLED, now + AHEAD); return; }      // the race is run to its end
				for (int i = 0; i < 4; i++) Marshal.WriteInt32(obs, KIND + 4 * i, s_report[i]);      // what it was called for, not what was reported since
				Marshal.WriteInt32(obs, CALLED, Math.Max(now + 2, Math.Min(s_at, now + 180)));      // never sooner than the engine meant it
				 Holding = false; s_done = true; Waited = Math.Max(0, waited) / 60f;
				Say((huge && lead <= s_lead ? AiWrecks.InWreck + " cars are in the wreck" : late ? "nobody got to the line" : "at the line, lap " + lead) + ": yellow out after " + Waited.ToString("0.0") + " s");
			}
			catch (Exception ex) { s_errors++; Holding = false; Say("" + ex); }
		}
		// every change of the flag, for the log: who is where, on which lap
		private static readonly LCarStats s_stats = new LCarStats();
		internal static string Order()
		{
			try
			{
				LPlaceList p; PhysDLL.LMPhysicsGetPlaceList(out p); if (p.car_by_place == null) return "?"; System.Text.StringBuilder s = new System.Text.StringBuilder(); int lap = int.MinValue;
				for (int i = 0; i < p.cnt && i < p.car_by_place.Length; i++)
				{
					int c = p.car_by_place[i]; if (c < 0) continue; PhysDLL.LMPhysicsGetCarStats(s_stats, c);
					if (s_stats.cur_lap != lap) { lap = s_stats.cur_lap; s.Append(" [lap ").Append(lap).Append("]"); } s.Append(' ').Append(c);
				}
				return s.ToString();
			}
			catch (Exception ex) { return ex.Message; }
		}
		private static void Say(string s) { Entrypoint.Log("race to the line: " + s); }
	}
}
