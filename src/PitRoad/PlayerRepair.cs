// NH5 Enhancements - Player Repairs (2026-12-28, tester).
//
// physimpl.dll, read from its code: car +0x2b0 = damage by zone, 0..1 (radiator, engine, front, rear, left side, right side); drag and lift (0x26730, when byte +0x320 is set), engine power (0x22470) and cooling
// come from it, and the car condition page shows it. The crew's repair (0x1d000) sets all of it to 0, engine state (+0x1194) and blown engine (+0x1192) too, and straightens the wheels.
// Here: a stop repairs the chosen part of new damage, and of older damage half as much with every repair it has had; when the game has repaired everything, the rest is written back. Wheels are always
// straightened and a blown engine always runs again, with what is left of its damage: else the race would be over. Offline races only; practice and qualifying repair as ever.
using System;
using System.Runtime.InteropServices;

namespace H5PitRoad
{
	internal static class PlayerRepair
	{
		public static readonly string[] Labels = { "Body Only", "25%", "50%", "75%", "100%" }, Keys = { "body", "25", "50", "75", "100" };
		private const int FLAG_STAGE = 1, FLAG_CAUTION = 2, ENGINE = 1, SETTLE = 120;      // 2 s: a field built again gets its damage back first
		private static readonly string[] Names = { "radiator", "engine", "front", "rear", "left side", "right side" };
		private static readonly RepairMath s_math = new RepairMath(); private static readonly float[] s_now = new float[RepairMath.ZONES];
		private static int s_set = RepairMath.FULL, s_errors, s_tick = -1, s_settle, s_cautions, s_lap;
		private static IntPtr s_car, s_rc;

		internal static int Setting { get { return s_set; } }
		internal static void Set(int v) { if (v < 0 || v >= Keys.Length) return; s_set = v; s_math.Clear(); PitRoad.Save(); }
		internal static void Read(string val) { int i = Array.IndexOf(Keys, val.Replace("%", "").Trim()); s_set = i < 0 ? RepairMath.FULL : i; }
		internal static void Switch() { s_math.Clear(); s_car = s_rc = IntPtr.Zero; s_tick = -1; s_cautions = s_lap = 0; }      // another physics engine (Late Models)
		internal static void Reset() { s_set = RepairMath.FULL; }

		// before every physics step. b = physimpl.dll (checked), live = an offline race that runs, h = the only player's hybrid driver or 0
		internal static void Step(IntPtr b, bool live, IntPtr h)
		{
			if (s_set == RepairMath.FULL || s_errors > 3 || b == IntPtr.Zero || !live || h == IntPtr.Zero) return;
			try { Run(b, h); }
			catch (Exception ex) { s_errors++; Say("step failed" + (s_errors > 3 ? " (part is off now)" : "") + ": " + ex); }
		}

		private static void Run(IntPtr b, IntPtr h)
		{
			IntPtr rc = Marshal.ReadIntPtr(b, AiMistakes.RVA_RACE_CONTROL), car = Marshal.ReadIntPtr(h, 0x48);
			if (!CautionDrive.Known(b, rc) || car == IntPtr.Zero || Marshal.ReadInt32(b, Eng.RaceMode) != 2) return;      // also while the field is built again after a caution
			int tick = PitRoad.Tick(), flag = CautionDrive.Flag(rc), cautions = CautionDrive.Cautions(b, rc), lap = tick % 30 == 0 || tick < s_tick ? AiDnf.Leader(s_lap) : s_lap;
			if (tick == s_tick) return;                                                         // paused
			if (cautions < s_cautions || lap < s_lap - 1 || (cautions == 0 && tick < s_tick && flag != FLAG_STAGE && flag != FLAG_CAUTION)) s_math.Clear();      // another race, or this one again
			if (tick < s_tick || tick > s_tick + 60 || car != s_car || rc != s_rc) s_settle = tick + SETTLE;
			s_tick = tick; s_cautions = cautions; s_lap = lap; s_car = car; s_rc = rc;
			if (tick < s_settle) return;
			for (int k = 0; k < RepairMath.ZONES; k++) s_now[k] = PitRoad.F(car, Eng.Damage + k * 4);
			int state = Marshal.ReadInt32(car, Eng.EngineState); s_now[ENGINE] = Math.Max(s_now[ENGINE], state <= 0 ? 0f : state == 1 ? 0.25f : state == 2 ? 0.5f : 1f);      // as the car condition page does (0x1d430)
			string had = ""; for (int k = 0; k < RepairMath.ZONES; k++) if (s_math.last[k] >= 0.02f) had += " " + Names[k] + " " + Pct(s_math.last[k]);
			if (!s_math.Step(s_now, s_set)) return;
			string left = "";
			for (int k = 0; k < RepairMath.ZONES; k++)
			{
				float keep = s_math.Left(k); if (PitRoad.F(car, Eng.Damage + k * 4) < keep) AiMistakes.Put(car, Eng.Damage + k * 4, keep);
				if (keep >= 0.02f) left += " " + Names[k] + " " + Pct(keep);
			}
			DamagePits.NewBody(car);
			if (had != "") Say("your car, repairs " + Labels[s_set] + ": had" + had + ", still broken" + (left == "" ? " nothing" : left));
		}

		private static string Pct(float f) { return (f * 100f).ToString("0") + "%"; }
		private static void Say(string what) { Entrypoint.Log("repair: " + what); }
	}
}
