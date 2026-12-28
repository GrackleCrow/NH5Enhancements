// AI DNFs: AI cars that are wrecked badly drop out of the race, and now and then an engine lets go.
// 2026-12-27, a mod tester.
// The engine can do it, the game hardly ever gets there (damage never ends an AI driver's race). AI +0xec0: 1 = pull off the track, 2 = stop here; once he stands, his reporter tells race control
// that he is out (slot +0x28), but only under green. A car race control has down as out is left out when the field is lined up again after a caution, and he stays out (AI +0xf5f).
// 2026-12-27 (test49), tester. So who still rolls gets a pit request instead
// (AI +0xc48 = the pit side +0xc68): he limps along the inside edge of the track (+0xc44, the engine's "pitfork" time: at pitfork_edge_time he is all the way over and slower) and into his stall. A car
// already down as out (+0xf30) has no end of the stop there (+0xbfc = -1), so he stays in it. Who cannot move any more on the way brings out a caution (tester);
// where the race has none, or he finds no pits, he stops beside the track as before.
// Under a yellow the report is made from here, before the caution is skipped, else he would be back in line, repaired. Offline races only.
using System;
using System.Runtime.InteropServices;

namespace H5PitRoad
{
	internal static class AiDnf
	{
		public static readonly string[] Labels = { "Off", "Some", "A Lot" }, Keys = { "off", "some", "lot" };
		private const int N = 64, STATE = 0x1d80, STAGE_YELLOW = 1, YELLOW = 2, FINISH = 3, GREEN = 4;
		private const int RVA_REPORTER_VT = 0x86b80, RVA_OUT = 0x611c0, REPORTER = 0xf10, WISH = 0xec0, REPORTED = 0xf30, OUT = 0xf5f, CAR = 0xf20, PITS = 0xc34, V = 0x1420, ASK = 0xc48, SIDE = 0xc68, ALLOW = 0xc4c, FORK = 0xc44, STOP_END = 0xbfc, PARKED = 0xf5d, RVA_FORK_EDGE = 0xa136c, STALL = 9;
		private static readonly float[] From = { 2f, 0.55f, 0.40f }, Zero = { 0f, 0.45f, 0.30f }, Rise = { 0f, 0.8f, 1.1f }, Failures = { 0f, 1f, 3f };      // damage that can end his race / chance = (damage - Zero) * Rise / engines in a race
		private static readonly int[] Most = { 0, 8, 16 };

		[UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void OutFn(IntPtr reporter, int tick);
		private static OutFn s_tell; private static IntPtr s_base;
		private static readonly Random s_rnd = new Random();
		private static readonly bool[] s_dnf = new bool[N], s_told = new bool[N], s_parked = new bool[N]; private static readonly string[] s_why = new string[N];      // his race is over / race control was told in this yellow / the game has him parked
		private static readonly float[] s_luck = new float[N]; private static readonly int[] s_hurtAt = new int[N], s_sentAt = new int[N], s_call = new int[N];      // step + 1 a caution was asked for / drawn once per wreck, 0 = not hurt / step the damage was seen first / step he was sent off the track
		private static readonly bool[] s_home = new bool[N], s_in = new bool[N]; private static readonly int[] s_still = new int[N]; private static readonly float[] s_worst = new float[N]; private static int s_called = -9999; private static float s_top;      // on his way to the pits / stands in his stall / half seconds without moving; fastest AI car, m/s
		private static int s_set, s_errors, s_tick = -1, s_next, s_flag = -1, s_flagAt, s_cautions, s_count, s_lap; private static bool s_off, s_after;

		internal static int Setting { get { return s_set; } }
		internal static void Set(int v) { if (v < 0 || v >= Keys.Length) return; s_set = v; PitRoad.Save(); }
		internal static void Read(string val) { s_set = Math.Max(0, Array.IndexOf(Keys, val)); }
		internal static void Reset() { s_set = 0; }
		internal static int Asked { get { return s_called; } set { s_called = value; } }      // step of the last caution asked for a car that stands, shared with LineUp
		internal static bool IsOut(int num) { return num >= 0 && num < N && s_dnf[num]; }      // Damage Pits leaves him alone

		// before every physics step. b = physimpl.dll (checked), live = an offline race that runs, h = the only player's hybrid driver or 0
		internal static void Step(IntPtr b, bool live, IntPtr h)
		{
			if (s_off || s_errors > 3 || b == IntPtr.Zero || !live || h == IntPtr.Zero || (s_set <= 0 && s_count == 0)) return;
			try { Run(b, h); }
			catch (Exception ex) { s_errors++; Say("step failed" + (s_errors > 3 ? " (part is off now)" : "") + ": " + ex); }
		}

		private static void Run(IntPtr b, IntPtr h)
		{
			IntPtr rc = Marshal.ReadIntPtr(b, AiMistakes.RVA_RACE_CONTROL);
			if (!CautionDrive.Known(b, rc)) return;                                             // also while the field is built again after a caution: nothing is forgotten
			int tick = PitRoad.Tick(), flag = Marshal.ReadInt32(rc, STATE + 0x18), cautions = CautionDrive.Cautions(b, rc), lap = Leader(b);
			if (tick == s_tick) return;                                                         // paused
			if (cautions < s_cautions || lap < s_lap - 1 || (cautions == 0 && tick < s_tick && flag != STAGE_YELLOW && flag != YELLOW)) Clear();      // another race, or this one again
			if (tick < s_tick) { s_next = 0; s_called = -9999; s_flagAt = tick; for (int i = 0; i < N; i++) s_hurtAt[i] = s_sentAt[i] = tick; }
			s_tick = tick; s_cautions = cautions; s_lap = lap;
			bool yellow = flag == STAGE_YELLOW || flag == YELLOW;
			if (flag != s_flag) { if (yellow) Array.Clear(s_told, 0, N); if (flag == GREEN) s_after = s_count > 0; s_flag = flag; s_flagAt = tick; }
			if (flag == GREEN && s_count > 0) Limp(b, h);
			if ((!yellow && flag != GREEN) || tick < s_next) return;
			s_next = tick + 30;                                                                 // twice a second
			if (s_base != b && !Find(b)) return;
			Look(b, h, tick, yellow, flag == GREEN);
		}

		private static void Look(IntPtr b, IntPtr h, int tick, bool yellow, bool green)
		{
			IntPtr mine = Marshal.ReadIntPtr(h, 0x18), myCar = Marshal.ReadIntPtr(h, 0x48); int field = 0, since = tick - s_flagAt, draw = -1, left = Left();
			for (int i = 0; i < AiMistakes.MAX_AI; i++) { IntPtr ai = Marshal.ReadIntPtr(b, AiMistakes.RVA_AI + i * 8); if (ai != IntPtr.Zero && ai != mine && AiMistakes.IsAi(b, ai)) field++; }
			int most = s_set <= 0 ? 0 : Math.Min(Most[s_set], field * (s_set == 1 ? 1 : 2) / 5);
			float time = Math.Max(120f, AiMistakes.RaceTime());
			if (green && since > 600 && left >= 2 && s_set > 0 && field > 0 && s_rnd.NextDouble() < Failures[s_set] * 0.5f / time) draw = s_rnd.Next(field);
			string parked = ""; int k = -1;
			for (int i = 0; i < AiMistakes.MAX_AI; i++)
			{
				IntPtr ai = Marshal.ReadIntPtr(b, AiMistakes.RVA_AI + i * 8);
				if (ai == IntPtr.Zero || ai == mine || !AiMistakes.IsAi(b, ai)) continue;
				k++;
				IntPtr car = Marshal.ReadIntPtr(ai, CAR); int num = car == IntPtr.Zero || car == myCar ? -1 : TireFailures.Number(car);
				if (num < 0) continue;
				bool gone = Marshal.ReadByte(ai, OUT) != 0, pits = (uint)Marshal.ReadInt32(ai, PITS) >= 2; float v = PitRoad.F(car, V); if (green && !gone && !s_dnf[num] && v > s_top && v < 115f) s_top = v;
				if (s_dnf[num])
				{
					if (gone) { if (!s_parked[num]) { s_parked[num] = true; parked += (parked == "" ? "" : ", ") + "car " + num; } continue; }
					if (yellow) { if (!s_told[num]) s_told[num] = Tell(ai, num, tick); if (s_told[num]) s_home[num] = false; continue; }      // the game puts him away itself when the field is lined up again: do not send him off from there
					if (s_home[num] && Home(ai, num, tick, v)) continue;
					if (since < 60 || Marshal.ReadByte(ai, REPORTED) != 0) continue;                        // he stands and race control knows
					int wish = Marshal.ReadInt32(ai, WISH);
					if (wish == 0) { Marshal.WriteInt32(ai, WISH, v < 3f ? 2 : 1); s_sentAt[num] = tick; Say("car " + num + " is on the track again: sent off it"); }
					else if (wish == 1 && tick - s_sentAt[num] > 1500) { Marshal.WriteInt32(ai, WISH, 2); Say("car " + num + " found no way off the track in 25 s: stops where he is"); }
					continue;
				}
				if (gone || s_count >= most) continue;
				if (k == draw && !pits) { s_why[num] = "engine"; Retire(ai, car, num, tick, v, yellow); continue; }
				string what; float hurt = DamagePits.Hurt(car, num, out what);
				if (hurt < 0.12f) { s_luck[num] = 0f; continue; }                                               // whole, or repaired
				if (s_luck[num] <= 0f) { s_luck[num] = (float)Math.Max(0.0001, s_rnd.NextDouble()); s_hurtAt[num] = tick; s_worst[num] = hurt; }
				else if (hurt > s_worst[num] + 0.1f) { s_worst[num] = hurt; s_hurtAt[num] = tick; }                // hit again
				if (hurt < From[s_set] || tick - s_hurtAt[num] < (yellow ? 60 : 180) || pits) continue;           // a wreck may still be going on
				if (s_luck[num] >= (hurt - Zero[s_set]) * Rise[s_set]) continue;
				s_why[num] = what; Retire(ai, car, num, tick, v, yellow);
			}
			if (parked != "") Say("out of the race for good, not in the lineup: " + parked);
			if (green && s_after && since > 120)
			{
				s_after = false; string back = ""; for (int n = 0; n < N; n++) if (s_dnf[n] && !s_parked[n]) back += " " + n;
				Say("green again, " + s_count + " out so far" + (back == "" ? "" : ", not parked by the game:" + back));
			}
		}

		private static void Retire(IntPtr ai, IntPtr car, int num, int tick, float v, bool yellow)
		{
			s_dnf[num] = true; s_count++; s_sentAt[num] = tick;
			Say("car " + num + " in P" + AiRacing.Position(ai) + " is out (" + s_why[num] + "), " + (v * 2.25f).ToString("0") + " mph, " + Left() + " laps left, DNF " + s_count);
			s_still[num] = s_call[num] = 0; s_in[num] = false; s_home[num] = Marshal.ReadInt32(ai, SIDE) != 0;
			if (s_home[num]) { Send(ai); Say("car " + num + " limps to the pits, at most " + (Slow(num) * 2.25f).ToString("0") + " mph"); }
			else { Marshal.WriteInt32(ai, ASK, 0); Marshal.WriteInt32(ai, WISH, v < 3f ? 2 : 1); }
			if (yellow && (s_told[num] = Tell(ai, num, tick))) s_home[num] = false;
		}

		private static void Send(IntPtr ai)
		{
			Marshal.WriteInt32(ai, WISH, 0); Marshal.WriteByte(ai, ALLOW, 1); Marshal.WriteInt32(ai, ASK, Marshal.ReadInt32(ai, SIDE));
			Marshal.WriteByte(ai, REPORTED, 1);                                                  // the crew does not send him out again; race control hears it when he stands in his stall
		}

		// twice a second under green. false = he does not make it: off the track as he is
		private static bool Home(IntPtr ai, int num, int tick, float v)
		{
			int stage = Marshal.ReadInt32(ai, PITS);
			if (stage == STALL)
			{
				if (PitRoad.F(ai, STOP_END) != -1f) AiMistakes.Put(ai, STOP_END, -1f);
				Marshal.WriteByte(ai, PARKED, 1);
				if (!s_in[num]) { s_in[num] = true; Say("car " + num + " is in his stall after " + ((tick - s_sentAt[num]) / 60) + " s and stays there"); }
				if (!s_told[num]) s_told[num] = Tell(ai, num, tick);
				return true;
			}
			s_still[num] = v < 2f ? s_still[num] + 1 : 0;
			if (stage < 2)
			{
				if (s_still[num] >= 16 && s_call[num] == 0)                                       // 8 s; the yellow comes 5 s after it is asked for
				{
					s_call[num] = tick + 1; bool other = tick - s_called < 600, asked = !other && TireFailures.Stranded(s_base, Marshal.ReadIntPtr(ai, CAR));
					if (asked) s_called = tick;
					if (asked) CautionReplay.Stuck(s_hurtAt[num] > 0 && s_why[num] != "engine" ? Math.Max(480, tick - s_hurtAt[num] + 10) : 600);
					Say("car " + num + " cannot move any more: " + (other ? "a caution is asked for already" : asked ? "caution asked for" : "no caution in this race or on this lap"));
				}
				if (Marshal.ReadInt32(ai, SIDE) != 0 && s_still[num] < 40 && tick - s_sentAt[num] < 18000) { if (Marshal.ReadInt32(ai, ASK) == 0 || Marshal.ReadInt32(ai, WISH) != 0) Send(ai); return true; }
				Say("car " + num + (s_still[num] >= 40 ? " cannot move any more" : " has not found the pits") + ": stops beside the track");
			}
			else if (s_still[num] < 60 && tick - s_sentAt[num] < 25200) return true;
			else Say("car " + num + " stands on pit road (stage " + stage + ") and does not reach his stall: stays there");
			s_home[num] = false; Marshal.WriteInt32(ai, ASK, 0); Marshal.WriteByte(ai, REPORTED, 0); s_sentAt[num] = tick;
			Marshal.WriteInt32(ai, WISH, v < 3f ? 2 : 1); return true;
		}

		private static float Slow(int num) { return Math.Max(22f, (s_why[num] == "engine" ? 0.5f : 0.6f) * (s_top > 30f ? s_top : 60f)); }

		// every step under green: a hurt car on its way in keeps to the edge and does not run at race speed
		private static void Limp(IntPtr b, IntPtr h)
		{
			float edge = PitRoad.F(b, RVA_FORK_EDGE);
			for (int i = 0; i < AiMistakes.MAX_AI; i++)
			{
				IntPtr ai = Marshal.ReadIntPtr(b, AiMistakes.RVA_AI + i * 8); if (ai == IntPtr.Zero || ai == Marshal.ReadIntPtr(h, 0x18) || !AiMistakes.IsAi(b, ai) || Marshal.ReadByte(ai, OUT) != 0) continue;
				IntPtr car = Marshal.ReadIntPtr(ai, CAR); if (car == IntPtr.Zero || car == Marshal.ReadIntPtr(h, 0x48) || (uint)Marshal.ReadInt32(ai, PITS) >= 2 || Marshal.ReadInt32(ai, ASK) == 0) continue;
				int num = TireFailures.Number(car); if (num < 0 || num >= N || !s_dnf[num] || !s_home[num]) continue;
				float v = PitRoad.F(car, V), most = Slow(num), fork = PitRoad.F(ai, FORK);
				if (edge > 0f && edge < 30f && fork > edge) AiMistakes.Put(ai, FORK, Math.Max(edge, fork - 0.1f));      // over in about a second or two, not at once
				if (!(v > most) || v > 130f) continue;
				float less = Math.Min(v - most, (2.5f + 5f * Math.Max(0f, Math.Min(1f, PitRoad.F(ai, 0xbec))) * Math.Max(0f, 1f - v / 95f)) / 60f), k = 1f - less / v;      // rolls out: 2.5 m/s each second, and what his engine puts in
				for (int n = 0; n < 3; n++) AiMistakes.Put(car, 0xcc + n * 4, PitRoad.F(car, 0xcc + n * 4) * k);
				Marshal.WriteInt32(car, AiMistakes.DIRTY, Marshal.ReadInt32(car, AiMistakes.DIRTY) | AiMistakes.DIRTY_VEL);
			}
		}

		private static bool Tell(IntPtr ai, int num, int tick)
		{
			IntPtr r = Marshal.ReadIntPtr(ai, REPORTER);
			if (r == IntPtr.Zero || Marshal.ReadIntPtr(r) != At(s_base, RVA_REPORTER_VT)) { return false; }      // asked again half a second later
			s_tell(r, tick); Marshal.WriteByte(ai, REPORTED, 1);
			Say("race control told that car " + num + " is out");
			return true;
		}

		private static int Left() { MGIGameMaster gm = MGIGameMaster.GetGlobal(); return gm == null || gm.IsContestTimeLimited() ? 0 : Math.Max(0, gm.GetNumLaps() - s_lap); }
		private static int Leader(IntPtr b)
		{
			PhysType.LPlaceList p; PhysDLL.LMPhysicsGetPlaceList(out p); if (p.car_by_place == null || p.cnt < 1) return s_lap;
			PhysDLL.LMPhysicsGetCarStats(s_stats, p.car_by_place[0]); return s_stats.cur_lap;
		}
		private static readonly PhysType.LCarStats s_stats = new PhysType.LCarStats();

		private static void Clear()
		{
			Array.Clear(s_dnf, 0, N); Array.Clear(s_told, 0, N); Array.Clear(s_parked, 0, N); Array.Clear(s_luck, 0, N); Array.Clear(s_hurtAt, 0, N); Array.Clear(s_sentAt, 0, N); Array.Clear(s_home, 0, N); Array.Clear(s_in, 0, N); Array.Clear(s_still, 0, N); Array.Clear(s_call, 0, N); s_top = 0f; s_called = -9999;
			s_count = s_next = 0; s_after = false; s_flag = -1;
		}

		private static bool Find(IntPtr b)
		{
			if (Marshal.ReadIntPtr(At(b, RVA_REPORTER_VT), 0x28) != At(b, RVA_OUT) || !TireFailures.Is(b, RVA_OUT, "488b49104885c97407488b0148ff6020"))
			{ s_off = true; Say("this physimpl.dll is not the one this part knows: off"); return false; }
			s_tell = (OutFn)Marshal.GetDelegateForFunctionPointer(At(b, RVA_OUT), typeof(OutFn)); s_base = b;
			return true;
		}

		private static IntPtr At(IntPtr p, int off) { return new IntPtr(p.ToInt64() + off); }
		private static void Say(string what) { Entrypoint.Log("dnf: " + what); }
	}
}
