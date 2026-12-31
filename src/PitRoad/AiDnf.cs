// AI DNFs: AI cars that are wrecked badly drop out of the race, and now and then an engine lets go.
// 2026-12-27, a mod tester.
// The engine can do it, the game hardly ever gets there (damage never ends an AI driver's race). AI +0xec0: 1 = pull off the track, 2 = stop here; once he stands, his reporter tells race control
// that he is out (slot +0x28), but only under green. A car race control has down as out is left out when the field is lined up again after a caution, and he stays out (AI +0xf5f, OUT below, is only the pace car's mark).
// 2026-12-27 (test49), tester. So who still rolls gets a pit request instead
// (AI +0xc48 = the pit side +0xc68): he limps along the inside edge of the track (+0xc44, the engine's "pitfork" time: at pitfork_edge_time he is all the way over and slower) and into his stall. A car
// already down as out (+0xf30) has no end of the stop there (+0xbfc = -1), so he stays in it. Who cannot move any more on the way brings out a caution (tester);
// where the race has none, or he finds no pits, he stops beside the track as before.
// 2026-12-28, a mod tester: A Lot has no limit any more, only the last KEEP AI cars always go on, so
// there is a race and a lineup left. Some keeps its limit.
// 2026-12-28, tester. physimpl.dll: a timer (0x4d390, 30 s to some minutes whatever the race length, AI table
// hog_f = the game's row Mechanical Failures: None / Infrequent x 0.5 / Normal / Frequent x 2) with a deck of 100 draws, most of them blanks, picks an AI car and calls 0x11380(ai, kind, yellow, dnf): kind 0 and 1 =
// a tire on the right, 2 = the engine (only with damage on): oil, water and engine at 450 K, +0x1192 = blown, radiator broken; the car smokes while +0x1154 is above 387 K. So our engine failures are that
// one (kind 2 never asks for a yellow by itself), as often as the game's row says, and a car the game's own timer takes the engine or the race from is out as well.
// 2026-12-28, tester: who dropped out with damage from a wreck may be sent out once more (Comeback.cs: chance, laps he sits; more
// likely and sooner with something at stake). While he sits he is out as before, also in a lineup after a caution: the engine then puts a reported car in his stall itself (0x8390: stage 4, parked, no end of the stop).
// "Out" is three marks and can be taken back: his reporter's "said it" (+0x30), his closed mail box (+0x10 of the box) and bit 4 of his entry in the observer (no laps counted while it is set). Then the crew does a full
// service (0x265a0, the engine's own, with its own time) and the game sends him off like after any stop.
// Under a yellow the report is made from here, before the caution is skipped, else he would be back in line, repaired. Offline races only.
using System;
using System.Runtime.InteropServices;
using MGI.GameState;

namespace H5PitRoad
{
	internal static class AiDnf
	{
		public static readonly string[] Labels = { "Off", "Some", "A Lot" }, Keys = { "off", "some", "lot" };
		private const int N = 64, STAGE_YELLOW = 1, YELLOW = 2, FINISH = 3, GREEN = 4;
		private const int STALL = 9;
		private static readonly float[] From = { 2f, 0.55f, 0.40f }, Zero = { 0f, 0.45f, 0.30f }, Rise = { 0f, 0.8f, 1.1f }, Failures = { 0f, 1f, 3f };      // damage that can end his race / chance = (damage - Zero) * Rise / engines in a race
		private const int MOST_SOME = 8, KEEP = 3;      // Some: at most so many, and a fifth of the field / A Lot: AI cars that are never taken out

		[UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void OutFn(IntPtr reporter, int tick);
		private const int RVA_FAIL = 0x11380, RVA_DAMAGE = 0xa3a90, ENGINE = 2;      // Heat 5's engine only
		private const float BOILING = 450f, HOT = 440f;      // K
		[UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void FailFn(IntPtr ai, int kind, byte yellow, byte dnf);
		[UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void EngineFn(IntPtr car); private static EngineFn s_srxEngine;
		[UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void SrxServiceFn(IntPtr car, IntPtr tasks); private static SrxServiceFn s_srxService;
		private static FailFn s_fail; private static float s_often = -1f; private static readonly bool[] s_smokes = new bool[N];      // the game's row Mechanical Failures: 0, 0.5, 1, 2; -1 = not read in this race
		private static OutFn s_tell; private static IntPtr s_base;
		private static readonly Random s_rnd = new Random();
		private static readonly bool[] s_dnf = new bool[N], s_told = new bool[N], s_parked = new bool[N]; private static readonly string[] s_why = new string[N];      // his race is over / race control was told in this yellow / the game has him parked
		private static readonly float[] s_luck = new float[N]; private static readonly int[] s_hurtAt = new int[N], s_sentAt = new int[N], s_call = new int[N];      // step + 1 a caution was asked for / drawn once per wreck, 0 = not hurt / step the damage was seen first / step he was sent off the track
		private static readonly bool[] s_home = new bool[N], s_in = new bool[N]; private static readonly int[] s_still = new int[N]; private static readonly float[] s_worst = new float[N]; private static int s_called = -9999; private static float s_top;      // on his way to the pits / stands in his stall / half seconds without moving; fastest AI car, m/s
		private static int s_set, s_errors, s_tick = -1, s_next, s_flag = -1, s_flagAt, s_cautions, s_count, s_lap; private static bool s_off, s_after;

		// the comeback
		private const int LEAVES = 4, O_CARS = 0x10, O_SIZE = 0x170;
		[UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void ServiceFn(IntPtr car, IntPtr tasks, int zero);
		private static ServiceFn s_service;
		private static readonly bool[] s_wreck = new bool[N], s_once = new bool[N]; private static readonly float[] s_roll = new float[N], s_pace = new float[N]; private static readonly int[] s_outLap = new int[N], s_plan = new int[N], s_late = new int[N];      // out with damage / had his comeback / fixed for this wreck / lap of the leader / lap + 1 he goes out on as written to the log, -1 = not / half seconds on top

		// patched on pit road: car +0x2b0 = damage by zone, 0..1 (radiator, engine, front, rear, left, right). The engine makes drag and lift (0x26730, when +0x320 is set) and power (0x22470) from it. What a patch leaves
		// broken stays broken for the rest of the race: the game's stops, which repair everything, do not get below it
		private const int ZONES = 6;
		private static readonly float[] s_dam = new float[N * ZONES], s_keeps = new float[N * ZONES], s_left = new float[N]; private static readonly bool[] s_road = new bool[N]; private static bool s_anyLeft;      // when he dropped out / after the patch / worst of it, 0 = whole / his comeback is a patch
		// minimum speed after a comeback: being checked / his lap number / laps too slow in a row / this lap is under green and off pit road from the start / the patch does not hold / goes to the garage now
		private static readonly bool[] s_check = new bool[N], s_clean = new bool[N], s_bodged = new bool[N], s_garage = new bool[N]; private static readonly float[] s_first = new float[N]; private static readonly int[] s_onLap = new int[N], s_tries = new int[N];
		// 2026-12-28, the row Repair After Garage, tester:
		// what the garage left broken is repaired at the next stop, unless he was hit again before
		public static readonly string[] FinishLabels = { "Off", "On" }, FinishKeys = { "off", "on" };
		private const float AGAIN = 0.05f;      // so much more in a zone is new damage; light scrapes are less
		private static int s_finish = 1; private static readonly bool[] s_may = new bool[N], s_fresh = new bool[N];      // out of the garage and not hit since / has not been on the track since his comeback
		internal static int Finish { get { return s_finish; } }
		internal static void SetFinish(int v) { if (v < 0 || v >= FinishKeys.Length) return; s_finish = v; PitRoad.Save(); }
		internal static void ReadFinish(string val) { s_finish = val == "off" ? 0 : 1; }
		internal static bool Garage { get { return s_set > 0 && s_policy != Comeback.CLOCK; } }      // somebody may come back from there
		// 2026-12-28, the row Damage Policy
		public static readonly string[] PolicyLabels = { "Pre-DVP", "2017-2024 DVP", "2025 DVP" }, PolicyKeys = { "pre", "2017", "2025" };
		// 2026-12-28, tester: the policy also for cars that were hurt but kept running (until 1.7-test31 their stop repaired everything): damage seen last on the track / quick or slow crew for this wreck / the field was
		// built again: its damage comes back within 2 s
		private static readonly float[] s_seen = new float[N * ZONES], s_crew = new float[N]; private static int s_settle; private static IntPtr s_rc; private const int SETTLE = 120;
		private static int s_policy = Comeback.GARAGE; private static readonly bool[] s_towed = new bool[N];
		internal static int Policy { get { return s_policy; } }
		internal static void SetPolicy(int v) { if (v < 0 || v >= PolicyKeys.Length) return; s_policy = v; PitRoad.Save(); }
		internal static void ReadPolicy(string val) { int k = Array.IndexOf(PolicyKeys, val); s_policy = k < 0 ? Comeback.GARAGE : k; }

		internal static int Setting { get { return s_set; } }
		internal static void Set(int v) { if (v < 0 || v >= Keys.Length) return; s_set = v; PitRoad.Save(); }
		internal static void Read(string val) { s_set = Math.Max(0, Array.IndexOf(Keys, val)); }
		internal static void Reset() { s_set = 0; s_policy = Comeback.GARAGE; s_finish = 1; }
		internal static int Asked { get { return s_called; } set { s_called = value; } }      // step of the last caution asked for a car that stands, shared with LineUp
		// for the lists with gaps, tester. null = he is racing
		internal static string Off(int num)
		{
			if (!IsOut(num)) return null; PhysType.RaceMode m = PhysDLL.GetRaceMode(); if (m != PhysType.RaceMode.RM_RACE && m != PhysType.RaceMode.VRM_BURNOUT_MODE) return null;
			return s_plan[num] > 0 || (s_plan[num] == 0 && s_wreck[num] && !s_once[num] && !(s_policy == Comeback.CLOCK && Comeback.TooMuch(s_worst[num], 0f, s_pace[num], s_policy))) ? "OFF" : "OUT";      // 0 = not decided yet: on his way in
		}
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
			int tick = PitRoad.Tick(), flag = CautionDrive.Flag(rc), cautions = CautionDrive.Cautions(b, rc), lap = Leader(b);
			if (tick == s_tick) return;                                                         // paused
			if (cautions < s_cautions || lap < s_lap - 1 || (cautions == 0 && tick < s_tick && flag != STAGE_YELLOW && flag != YELLOW)) Clear();      // another race, or this one again
			if (tick < s_tick) { s_next = 0; s_called = -9999; s_flagAt = tick; for (int i = 0; i < N; i++) s_hurtAt[i] = s_sentAt[i] = tick; }
			if (tick < s_tick || tick > s_tick + 60 || rc != s_rc) s_settle = tick + SETTLE;
			s_tick = tick; s_cautions = cautions; s_lap = lap; s_rc = rc;
			bool yellow = flag == STAGE_YELLOW || flag == YELLOW;
			if (flag != s_flag) { if (yellow && s_flag != STAGE_YELLOW && s_flag != YELLOW) Array.Clear(s_told, 0, N); if (flag == GREEN) s_after = s_count > 0; s_flag = flag; s_flagAt = tick; }
			if (flag == GREEN && s_count > 0) Limp(b, h);
			if (flag == GREEN && s_anyLeft) Drag(b, h);
			if ((!yellow && flag != GREEN) || tick < s_next) return;
			s_next = tick + 30;                                                                 // twice a second
			if (s_base != b && !Find(b)) return;
			Look(b, h, tick, yellow, flag == GREEN);
		}

		private static void Look(IntPtr b, IntPtr h, int tick, bool yellow, bool green)
		{
			IntPtr mine = Marshal.ReadIntPtr(h, 0x18), myCar = Marshal.ReadIntPtr(h, 0x48); int field = 0, going = 0, since = tick - s_flagAt, draw = -1, left = Left();
			for (int i = 0; i < AiMistakes.MAX_AI; i++) { IntPtr ai = Marshal.ReadIntPtr(b, Eng.Table + i * 8); if (ai == IntPtr.Zero || ai == mine || !AiMistakes.IsAi(b, ai)) continue; field++; IntPtr c = Marshal.ReadIntPtr(ai, Eng.Car); int n = c == IntPtr.Zero || c == myCar ? -1 : TireFailures.Number(c); if (n >= 0 && n < N) s_field[n] = true; if (n >= 0 && n < N && !s_dnf[n] && Marshal.ReadByte(ai, Eng.Out) == 0) going++; }
			int more = s_set <= 0 ? 0 : s_set == 1 ? Math.Min(MOST_SOME, field / 5) - s_count : going - KEEP;      // so many may still drop out
			float time = Math.Max(120f, AiMistakes.RaceTime());
			if (green && since > 600 && left >= 2 && s_set > 0 && field > 0 && s_lap >= AiMistakes.EARLY && s_rnd.NextDouble() < Failures[s_set] * Often() * AiMistakes.Short(time) * 0.5f / time) draw = s_rnd.Next(field);
			string parked = ""; int k = -1;
			for (int i = 0; i < AiMistakes.MAX_AI; i++)
			{
				IntPtr ai = Marshal.ReadIntPtr(b, Eng.Table + i * 8);
				if (ai == IntPtr.Zero || ai == mine || !AiMistakes.IsAi(b, ai)) continue;
				k++;
				IntPtr car = Marshal.ReadIntPtr(ai, Eng.Car); int num = car == IntPtr.Zero || car == myCar ? -1 : TireFailures.Number(car);
				if (num < 0 || num >= N) continue;
				bool gone = Marshal.ReadByte(ai, Eng.Out) != 0, pits = (uint)Marshal.ReadInt32(ai, Eng.Stage) >= 2; float v = PitRoad.F(car, Eng.V); if (green && !gone && !s_dnf[num] && v > s_top && v < 115f) s_top = v;
				if (s_dnf[num])
				{
					if (s_smokes[num] && !gone && !s_in[num] && PitRoad.F(car, Eng.Heated) < HOT) AiMistakes.Put(car, Eng.Heated, BOILING);      // smokes until he is in his stall
					if (gone) { if (!s_parked[num]) { s_parked[num] = true; parked += (parked == "" ? "" : ", ") + "car " + num; } continue; }
					if (yellow) { s_check[num] = false; if (!s_told[num]) s_told[num] = Tell(ai, num, tick); if (s_told[num]) s_home[num] = false; continue; }      // the game puts him away itself when the field is lined up again: do not send him off from there
					if (green && Back(b, ai, car, num, since, v)) continue;
					if (!s_dnf[num]) continue;
					if (s_home[num] && Home(ai, num, tick, v)) continue;
					if (since < 60 || Marshal.ReadByte(ai, Eng.Reported) != 0) continue;                        // he stands and race control knows
					int wish = Marshal.ReadInt32(ai, Eng.Wish);
					if (wish == 0) { Marshal.WriteInt32(ai, Eng.Wish, v < 3f ? 2 : 1); s_sentAt[num] = tick; Say("car " + num + " is on the track again: sent off it"); }
					else if (wish == 1 && tick - s_sentAt[num] > 1500) { Marshal.WriteInt32(ai, Eng.Wish, 2); Say("car " + num + " found no way off the track in 25 s: stops where he is"); }
					continue;
				}
				if (gone) continue;
				bool calm = tick >= s_settle; if (s_left[num] > 0f && calm) Broken(car, num, pits);
				if (s_set > 0 && calm && !pits) Stopped(car, num, more > 0);
				if (more <= 0) s_check[num] = false;
				if (s_check[num] && !UpToSpeed(ai, num, green && !pits))
				{
					s_check[num] = false; s_why[num] = "below minimum speed"; s_garage[num] = s_policy == Comeback.PRE && s_road[num]; s_wreck[num] = s_garage[num]; if (s_garage[num]) { s_once[num] = false; s_worst[num] = s_first[num]; }      // before 2017: from the patch to the garage, once
					Retire(ai, car, num, tick, v, yellow); more--; continue;
				}
				string his = s_set > 0 && !pits ? Game(ai, car) : null;                              // the game's own timer got him
				if (his != null && (more > 0 || Marshal.ReadByte(ai, Eng.Reported) != 0)) { s_why[num] = his; s_smokes[num] = Boils(car); s_told[num] = Marshal.ReadByte(ai, Eng.Reported) != 0; Retire(ai, car, num, tick, v, yellow); more--; continue; }
				if (more <= 0) continue;
				if (k == draw && !pits) { s_why[num] = "engine"; s_smokes[num] = Fail(b, ai, car); Retire(ai, car, num, tick, v, yellow); more--; continue; }
				string what; float hurt = DamagePits.Hurt(car, num, out what);
				if (hurt < 0.12f) { s_luck[num] = 0f; continue; }                                               // whole, or repaired
				if (s_luck[num] <= 0f) { s_luck[num] = (float)Math.Max(0.0001, s_rnd.NextDouble()); s_hurtAt[num] = tick; s_worst[num] = hurt; s_crew[num] = (float)s_rnd.NextDouble(); }
				else if (hurt > s_worst[num] + 0.1f) { s_worst[num] = hurt; s_hurtAt[num] = tick; s_crew[num] = (float)s_rnd.NextDouble(); if (s_once[num] || s_left[num] > 0f) s_luck[num] = (float)Math.Max(0.0001, s_rnd.NextDouble()); }                // hit again
				if (yellow && calm && !pits && left >= 3 && tick - s_hurtAt[num] >= 60 && (s_left[num] <= 0f || hurt >= s_left[num] + Comeback.LIGHT) && Comeback.TooMuch(hurt, Desperation.Need(num), s_crew[num], s_policy))      // he can drive, but it is no job for pit road
				{
					s_why[num] = what + ", too much for a patch on pit road"; s_worst[num] = s_first[num] = hurt; s_wreck[num] = !s_once[num]; Retire(ai, car, num, tick, v, yellow); s_pace[num] = s_crew[num]; more--; continue;
				}
				if (hurt < From[s_set] || tick - s_hurtAt[num] < (yellow ? 60 : 180) || pits) continue;           // a wreck may still be going on
				if (s_luck[num] >= (hurt - Zero[s_set]) * Rise[s_set]) continue;
				s_why[num] = what; s_worst[num] = s_first[num] = hurt; s_wreck[num] = !s_once[num]; Retire(ai, car, num, tick, v, yellow); more--;
			}
			if (parked != "") Say("out of the race for good, not in the lineup: " + parked);
			if (green && s_after && since > 120)
			{
				s_after = false; string back = ""; for (int n = 0; n < N; n++) if (s_dnf[n]) back += " " + n;
				Say("green again, " + s_count + " out:" + back);
			}
		}

		private static float Often()
		{
			if (s_often >= 0f) return s_often;
			s_often = 1f;
			try
			{
				PhysType.AIMechanicalFailures f = MGI.CompetitionMode.IsCompetitionModeEnabled() ? PhysType.AIMechanicalFailures.Low : GSProxy.playerState.GetSettingsData().aiMechanicalFailures;
				s_often = f == PhysType.AIMechanicalFailures.None ? 0f : f == PhysType.AIMechanicalFailures.Low ? 0.5f : f == PhysType.AIMechanicalFailures.High ? 2f : 1f;
				Say("the game's Mechanical Failures: " + f + ", about " + (Failures[s_set] * s_often * AiMistakes.Short(AiMistakes.RaceTime())).ToString("0.#") + " engines in this race, from lap " + AiMistakes.EARLY + " on");
			}
			catch (Exception ex) { Say("the game's Mechanical Failures not read, Normal it is: " + ex.Message); }
			return s_often;
		}

		private static bool Boils(IntPtr car) { return Marshal.ReadByte(car, Eng.EngineBlown) != 0 && PitRoad.F(car, Eng.Heated) > HOT; }
		// what the game's own failure did to this car, null = nothing. A blown tire alone is a pit stop; with the race taken from him (+0xf30) he is out
		private static string Game(IntPtr ai, IntPtr car)
		{
			if (Boils(car)) return "engine, the game's own failure";
			if (Marshal.ReadByte(ai, Eng.Reported) == 0) return null;
			for (int i = 0; i < 4; i++) if (Marshal.ReadByte(car, Eng.Wheel + i * Eng.WheelSize + Eng.Flat) != 0) return "tire, the game's own failure";
			return null;
		}
		// the game's engine failure; false = not with damage off (it would take a tire instead, and may bring a yellow): then he just gives up
		private static bool Fail(IntPtr b, IntPtr ai, IntPtr car)
		{
			if (EngineFile.Other) { if (s_srxEngine == null) return false; s_srxEngine(car); return Boils(car); }      // SRX's own AI failure never takes an engine (its kind 2 is turned into a tire), but the call is still there
			if (s_fail == null || Marshal.ReadInt32(b, RVA_DAMAGE) == 0) return false;
			s_fail(ai, ENGINE, 0, 0);
			return Boils(car);
		}

		private static void Retire(IntPtr ai, IntPtr car, int num, int tick, float v, bool yellow)
		{
			for (int k = 0; k < ZONES; k++) s_dam[num * ZONES + k] = PitRoad.F(car, Eng.Damage + k * 4);
			s_dnf[num] = true; s_count++; s_sentAt[num] = tick; s_fork[num] = 0f; s_outLap[num] = s_lap; s_plan[num] = 0; s_roll[num] = (float)s_rnd.NextDouble(); s_pace[num] = (float)s_rnd.NextDouble(); s_late[num] = s_rnd.Next(30);
			Say("car " + num + " in P" + AiRacing.Position(ai) + " is out (" + s_why[num] + (s_smokes[num] ? ", smoking" : "") + "), " + (v * 2.25f).ToString("0") + " mph, " + Left() + " laps left, DNF " + s_count);
			s_towed[num] = v < 2f || Marshal.ReadInt32(ai, Eng.Side) == 0; s_still[num] = s_call[num] = 0; s_in[num] = false; s_home[num] = Marshal.ReadInt32(ai, Eng.Side) != 0;
			if (s_home[num]) { Send(ai); Say("car " + num + " limps to the pits, at most " + (Slow(num) * 2.25f).ToString("0") + " mph"); }
			else { Marshal.WriteInt32(ai, Eng.Ask, 0); Marshal.WriteInt32(ai, Eng.Wish, v < 3f ? 2 : 1); }
			if (yellow && (s_told[num] || (s_told[num] = Tell(ai, num, tick)))) s_home[num] = false;
		}

		private static void Send(IntPtr ai)
		{
			Marshal.WriteInt32(ai, Eng.Wish, 0); Marshal.WriteByte(ai, Eng.Allow, 1); Marshal.WriteInt32(ai, Eng.Ask, Marshal.ReadInt32(ai, Eng.Side));
			Marshal.WriteByte(ai, Eng.Reported, 1);                                                  // the crew does not send him out again; race control hears it when he stands in his stall
		}

		// twice a second under green. false = he does not make it: off the track as he is
		private static bool Home(IntPtr ai, int num, int tick, float v)
		{
			int stage = Marshal.ReadInt32(ai, Eng.Stage);
			if (stage == STALL)
			{
				if (PitRoad.F(ai, Eng.StopEnd) != -1f) AiMistakes.Put(ai, Eng.StopEnd, -1f);
				Marshal.WriteByte(ai, Eng.Parked, 1);
				if (!s_in[num]) { s_in[num] = true; s_towed[num] = false; Say("car " + num + " is in his stall after " + ((tick - s_sentAt[num]) / 60) + " s and stays there"); }
				if (!s_told[num] && Plan(num) < 0) s_told[num] = Tell(ai, num, tick);      // who comes out again is only reported when a caution comes
				return true;
			}
			s_still[num] = v < 2f ? s_still[num] + 1 : 0;
			if (stage < 2)
			{
				if (s_still[num] >= 16 && s_call[num] == 0 && s_still[num] >= SmartCaution.Still(Marshal.ReadIntPtr(ai, Eng.Car), num))                                       // 8 s; the yellow comes 5 s after it is asked for
				{
					s_towed[num] = true; s_call[num] = tick + 1; bool other = tick - s_called < 600, asked = !other && TireFailures.Stranded(s_base, Marshal.ReadIntPtr(ai, Eng.Car));
					if (asked) s_called = tick;
					if (asked) CautionReplay.Stuck(s_hurtAt[num] > 0 && s_luck[num] > 0f && !s_smokes[num] ? Math.Max(480, tick - s_hurtAt[num] + 10) : 600);
					Say("car " + num + " cannot move any more: " + (other ? "a caution is asked for already" : asked ? "caution asked for" : "no caution in this race or on this lap"));
				}
				if (Marshal.ReadInt32(ai, Eng.Side) != 0 && s_still[num] < 40 && tick - s_sentAt[num] < 18000) { if (Marshal.ReadInt32(ai, Eng.Ask) == 0 || Marshal.ReadInt32(ai, Eng.Wish) != 0) Send(ai); return true; }
				Say("car " + num + (s_still[num] >= 40 ? " cannot move any more" : " has not found the pits") + ": stops beside the track");
			}
			else if (s_still[num] < 60 && tick - s_sentAt[num] < 25200) return true;
			else Say("car " + num + " stands on pit road (stage " + stage + ") and does not reach his stall: stays there");
			s_home[num] = false; s_towed[num] = true; Marshal.WriteInt32(ai, Eng.Ask, 0); if (!s_told[num]) Marshal.WriteByte(ai, Eng.Reported, 0); s_sentAt[num] = tick;
			Marshal.WriteInt32(ai, Eng.Wish, v < 3f ? 2 : 1); return true;
		}

		private static float Slow(int num) { return Math.Max(22f, (s_why[num].StartsWith("engine", StringComparison.Ordinal) && s_why[num].IndexOf('%') < 0 ? 0.5f : 0.6f) * (s_top > 30f ? s_top : 60f)); }

		// every step under green: a hurt car on its way in keeps to the edge and does not run at race speed
		private static void Limp(IntPtr b, IntPtr h)
		{
			float edge = PitRoad.F(b, Eng.ForkEdge);
			for (int i = 0; i < AiMistakes.MAX_AI; i++)
			{
				IntPtr ai = Marshal.ReadIntPtr(b, Eng.Table + i * 8); if (ai == IntPtr.Zero || ai == Marshal.ReadIntPtr(h, 0x18) || !AiMistakes.IsAi(b, ai) || Marshal.ReadByte(ai, Eng.Out) != 0) continue;
				IntPtr car = Marshal.ReadIntPtr(ai, Eng.Car); if (car == IntPtr.Zero || car == Marshal.ReadIntPtr(h, 0x48) || (uint)Marshal.ReadInt32(ai, Eng.Stage) >= 2) continue;
				int num = TireFailures.Number(car); if (num < 0 || num >= N || !s_dnf[num]) continue;
				if (Marshal.ReadInt32(ai, Eng.Side) == 0) { Ease(ai, num, edge); continue; }
				if (Marshal.ReadInt32(ai, Eng.Ask) == 0 || !s_home[num]) continue;
				float v = PitRoad.F(car, Eng.V), most = Slow(num), fork = PitRoad.F(ai, Eng.Fork);
				if (edge > 0f && edge < 30f && fork > edge) AiMistakes.Put(ai, Eng.Fork, Math.Max(edge, fork - 0.1f));      // over in about a second or two, not at once
				AiMistakes.RollOut(ai, car, most);
			}
		}

		// a race without pit stops: the engine takes who pulls off (wish 1) to the inside edge at once, across everybody; here he takes 3 s for it
		private const float EASE = 180f; private static readonly float[] s_fork = new float[N];
		private static void Ease(IntPtr ai, int num, float edge)
		{
			int t = s_tick - s_sentAt[num]; if (t < 0 || t >= EASE || Marshal.ReadInt32(ai, Eng.Wish) != 1 || !(edge > 0f && edge < 30f)) return;
			float fork = PitRoad.F(ai, Eng.Fork); if (s_fork[num] <= 0f) s_fork[num] = fork;
			float want = s_fork[num] - (s_fork[num] - edge) * t / EASE; if (s_fork[num] > edge && fork < want) AiMistakes.Put(ai, Eng.Fork, want);
		}

		// the lap of the leader he goes out again on, -1 = he does not
		private static int Plan(int num)
		{
			if (s_plan[num] < 0) return -1;                                                       // out is out: until 1.7-test32 it was worked out again at every caution, and with more cars out he came back after all
			if (!s_wreck[num] || s_once[num] || (s_service == null && s_srxService == null) || s_set <= 0) { s_plan[num] = -1; return -1; }
			MGIGameMaster gm = MGIGameMaster.GetGlobal(); if (gm == null || gm.IsContestTimeLimited()) { s_plan[num] = -1; return -1; }
			int others = 0; for (int n = 0; n < N; n++) if (n != num && s_dnf[n]) others++;
			Comeback.Facts f = new Comeback.Facts { hurt = s_worst[num], need = Desperation.Need(num), roll = s_roll[num], pace = s_pace[num], laps = gm.GetNumLaps(), outLap = s_outLap[num], others = others, policy = s_policy, towed = s_towed[num], again = s_garage[num] };
			Comeback.Plan p = Comeback.Make(f); int lap = p.lap, was = s_plan[num] - 1;
			if (s_plan[num] == 0 && lap >= 0 && Left() < 3) lap = -1;                             // decided after a long caution: his lap may have gone by
			if (s_plan[num] > 0 && (lap < 0 || lap > was)) return was;                            // decided: sooner is possible, not later, not never
			if (s_plan[num] == 0 || (lap < 0) != (s_plan[num] < 0))
				Say("car " + num + " (" + s_why[num] + (f.need > 0f ? ", at stake " + (f.need * 100f).ToString("0") + "%" : "") + "), " + PolicyLabels[s_policy] + ": " + p.how + (p.minutes > 0f ? ", " + p.minutes.ToString("0") + " minutes of a full race" : "") + ", chance to come out again " + (p.chance * 100f).ToString("0") + "%, " + (lap < 0 ? "stays out" : "goes out again on lap " + lap + ", now lap " + s_lap));
			s_plan[num] = lap < 0 ? -1 : lap + 1; s_road[num] = p.patched;
			return lap;
		}

		// twice a second under green: he stands in his stall. true = he waits, or is on his way again
		private static bool Back(IntPtr b, IntPtr ai, IntPtr car, int num, int since, float v)
		{
			if (!s_wreck[num] || s_once[num] || v > 0.5f || Marshal.ReadByte(ai, Eng.Reported) == 0 || Marshal.ReadByte(ai, Eng.Parked) == 0) return false;
			int stage = Marshal.ReadInt32(ai, Eng.Stage);
			if (!(stage == STALL && (s_in[num] || since > 300)) && !(stage == LEAVES && since > 300)) return false;      // 300 = the line has gone past the pits after a restart
			int lap = Plan(num);
			if (lap < 0) return false;
			if (s_lap < lap || s_late[num]-- > 0) { AiMistakes.Put(ai, Eng.StopEnd, -1f); return true; }
			if (Left() < 3) { s_plan[num] = -1; Say("car " + num + " stays out after all: only " + Left() + " laps left"); return false; }      // cautions took his laps
			s_once[num] = true;                                                                  // one try in a race, whatever comes of it
			string no = Undo(b, ai, num); if (no != null) { s_plan[num] = -1; Say("car " + num + " cannot be sent out again: " + no); return false; }
			Marshal.WriteInt32(ai, Eng.Menu, 0); Marshal.WriteInt32(ai, Eng.Menu + 4, 0); Marshal.WriteInt32(ai, Eng.Menu + 8, s_road[num] ? 1 : 0);      // full tank, four tires; everything repaired only in the garage
			Marshal.WriteInt32(ai, Eng.Wish, 0); if (EngineFile.Other) s_srxService(car, new IntPtr(ai.ToInt64() + Eng.Menu)); else s_service(car, new IntPtr(ai.ToInt64() + Eng.Menu), 0);
			s_bodged[num] = s_road[num] && Comeback.Bodged(s_worst[num], s_roll[num]);
			Patch(car, num, !s_road[num]);
			s_check[num] = true; s_onLap[num] = -1; s_tries[num] = 0; s_clean[num] = false; s_garage[num] = false;
			float time = PitRoad.F(car, Eng.TimeFuel) + PitRoad.F(car, Eng.TimeTires) + PitRoad.F(car, Eng.TimeRepair); if (!(time >= 1f && time < 300f)) time = 15f;
			Marshal.WriteInt32(ai, Eng.StopKind, 2); Marshal.WriteByte(ai, Eng.Reported, 0); AiMistakes.Put(ai, Eng.StopEnd, Math.Max(0f, PitRoad.F(ai, Eng.Time)) + time);
			s_dnf[num] = s_told[num] = s_home[num] = s_in[num] = s_smokes[num] = s_wreck[num] = false; s_count--; s_still[num] = s_call[num] = 0; s_luck[num] = 0.9999f;      // the old damage does not take him out a second time
			Say("car " + num + " goes back out after " + (s_lap - s_outLap[num]) + " laps in the pits (" + s_why[num] + (s_road[num] ? ", patched, still broken: " + (s_left[num] * 100f).ToString("0") + "%" + (s_bodged[num] ? ", a bad patch" : "") : ", garage, still broken: " + (s_left[num] * 100f).ToString("0") + "%") + "), " + Left() + " laps left, last service " + time.ToString("0") + " s, from stage " + stage + ", " + s_count + " still out");
			return true;
		}

		// what the engine's repair does (0x1d000), but the damage only goes down to what a patch leaves
		private static void Patch(IntPtr car, int num, bool garage)
		{
			float most = 0f;
			for (int k = 0; k < ZONES; k++)
			{
				float now = PitRoad.F(car, Eng.Damage + k * 4), had = Math.Max(now, s_dam[num * ZONES + k]), keep = Comeback.Remains(k, had, garage);      // now can be 0: the field was lined up again since
				s_keeps[num * ZONES + k] = keep; if (k > 0) most = Math.Max(most, keep); AiMistakes.Put(car, Eng.Damage + k * 4, keep); s_seen[num * ZONES + k] = keep;
			}
			for (int w = 0; w < 4; w++) { int o = Eng.Wheel + w * Eng.WheelSize; Marshal.WriteByte(car, o + Eng.Flat, 0); if (Eng.Bent < 0) continue; Marshal.WriteByte(car, o + Eng.Bent, 0); Marshal.WriteInt32(car, o + 0x1a4, Marshal.ReadInt32(car, o + 0x108)); }      // not bent, not flat, straight again
			Marshal.WriteInt32(car, Eng.EngineState, 0); DamagePits.NewBody(car);
			s_left[num] = most; s_worst[num] = most; s_anyLeft = most > 0f || s_anyLeft; s_may[num] = garage; s_fresh[num] = true; DamagePits.Keeps(num, garage && s_finish == 1 ? 0f : most);      // 0: worth a stop under the next caution when it is more than a scrape
		}

		// twice a second: a stop has repaired what cannot be repaired
		private static void Broken(IntPtr car, int num, bool pits)
		{
			bool put = false, less = false; string more = "";
			for (int k = 0; k < ZONES; k++) { float now = PitRoad.F(car, Eng.Damage + k * 4), keep = s_keeps[num * ZONES + k]; if (now < keep - 0.001f) less = true; if (now > keep + AGAIN) more = "from " + (keep * 100f).ToString("0") + "% to " + (now * 100f).ToString("0") + "%"; }
			if (s_fresh[num] && !pits) { s_fresh[num] = false; less = false; }                    // the crew's work from the garage itself, not a stop
			if (s_may[num] && more != "") { s_may[num] = false; DamagePits.Keeps(num, s_left[num]); Say("car " + num + " is damaged again after the garage (" + more + "): what the garage left broken stays broken"); }
			if (pits) return;                                                                   // on pit road only a new hit counts
			if (s_may[num] && less)
			{
				s_may[num] = false;
				if (s_finish == 1) { s_left[num] = 0f; for (int k = 0; k < ZONES; k++) s_keeps[num * ZONES + k] = s_seen[num * ZONES + k] = 0f; DamagePits.Keeps(num, 0f); Say("car " + num + " is fully repaired at his first stop after the garage"); return; }
				DamagePits.Keeps(num, s_left[num]);
			}
			for (int k = 0; k < ZONES; k++) { float keep = s_keeps[num * ZONES + k]; if (PitRoad.F(car, Eng.Damage + k * 4) < keep - 0.001f) { AiMistakes.Put(car, Eng.Damage + k * 4, keep); put = true; } }
			if (put) DamagePits.NewBody(car);
		}

		// twice a second on the track: did a stop repair him? The engine never heals by itself. Then part of it is broken again, and after heavy damage he has to show minimum speed; draw = he may drop out for it
		private static void Stopped(IntPtr car, int num, bool draw)
		{
			float had = 0f, most = 0f;
			for (int k = 0; k < ZONES; k++)
			{
				int i = num * ZONES + k; float now = PitRoad.F(car, Eng.Damage + k * 4);
				if (now < s_seen[i] - 0.02f)
				{
					had = Math.Max(had, Math.Min(1f, s_seen[i])); s_keeps[i] = Comeback.Rest(k, s_keeps[i], s_seen[i]);
					if (now < s_keeps[i]) { now = s_keeps[i]; AiMistakes.Put(car, Eng.Damage + k * 4, now); DamagePits.NewBody(car); }
				}
				s_seen[i] = now; if (k > 0) most = Math.Max(most, s_keeps[i]);
			}
			if (had < Comeback.LIGHT || most <= 0f) return;
			s_left[num] = s_worst[num] = most; s_anyLeft = true; s_may[num] = s_fresh[num] = false; s_luck[num] = 0.9999f; DamagePits.Keeps(num, most);      // what is left does not take him out, and is no reason to come in again
			bool heavy = had >= Comeback.HEAVY;
			if (heavy) { s_first[num] = had; s_road[num] = true; s_bodged[num] = draw && Comeback.Bodged(had, (float)s_rnd.NextDouble()); s_check[num] = draw; s_onLap[num] = -1; s_tries[num] = 0; s_clean[num] = false; }
			Say("car " + num + " was patched up at his stop (" + PolicyLabels[s_policy] + "): had " + (had * 100f).ToString("0") + "%, still broken " + (most * 100f).ToString("0") + "%" + (s_bodged[num] ? ", a bad patch" : "") + (heavy ? ", has to show minimum speed" : ""));
		}

		// every step under green: a bent body pushes more air. On top of what the engine makes of the damage: about 3 % of the top speed with a quarter still broken, next to nothing at short track speed
		private static void Drag(IntPtr b, IntPtr h)
		{
			for (int i = 0; i < AiMistakes.MAX_AI; i++)
			{
				IntPtr ai = Marshal.ReadIntPtr(b, Eng.Table + i * 8); if (ai == IntPtr.Zero || ai == Marshal.ReadIntPtr(h, 0x18) || !AiMistakes.IsAi(b, ai)) continue;
				IntPtr car = Marshal.ReadIntPtr(ai, Eng.Car); if (car == IntPtr.Zero || car == Marshal.ReadIntPtr(h, 0x48) || (uint)Marshal.ReadInt32(ai, Eng.Stage) >= 2) continue;
				int num = TireFailures.Number(car); if (num < 0 || num >= N || !(s_left[num] > 0f) || s_dnf[num]) continue;
				float v = PitRoad.F(car, Eng.V); if (!(v > 25f) || v > 130f) continue;
				if (s_bodged[num] && s_top > 30f && v > 0.78f * s_top) { float less = Math.Min(v - 0.78f * s_top, 6f / 60f); for (int n = 0; n < 3; n++) AiMistakes.Put(car, Eng.VX + n * 4, PitRoad.F(car, Eng.VX + n * 4) * (1f - less / v)); }      // holds him well under race speed
				float k = 1f - 2f * s_left[num] * (v / 85f) * (v / 85f) / 60f / v;
				for (int n = 0; n < 3; n++) AiMistakes.Put(car, Eng.VX + n * 4, PitRoad.F(car, Eng.VX + n * 4) * k);
				Marshal.WriteInt32(car, AiMistakes.DIRTY, Marshal.ReadInt32(car, AiMistakes.DIRTY) | AiMistakes.DIRTY_VEL);
			}
		}

		// twice a second after a comeback. false = three laps in a row under green, none of them fast enough
		private static bool UpToSpeed(IntPtr ai, int num, bool runs)
		{
			if (!runs) { s_clean[num] = false; s_tries[num] = 0; s_onLap[num] = -1; return true; }      // a caution or a stop: from the start again
			PhysDLL.LMPhysicsGetCarStats(s_stats, num); int lap = s_stats.cur_lap; float time = s_stats.last_laptime;
			if (s_onLap[num] < 0) { s_onLap[num] = lap; return true; }
			if (lap <= s_onLap[num]) return true;
			bool whole = s_clean[num] && lap == s_onLap[num] + 1; s_onLap[num] = lap; s_clean[num] = true;
			if (!whole || !(time > 5f)) return true;
			float best = 0f;
			for (int n = 0; n < N; n++) { if (!s_field[n]) continue; PhysDLL.LMPhysicsGetCarStats(s_stats, n); float f = s_stats.fastest_lap; if (f > 5f && (best <= 0f || f < best)) best = f; }
			s_tries[num]++; bool fast = Comeback.Fast(time, best);
			Say("car " + num + ", minimum speed, lap " + s_tries[num] + " of " + Comeback.TRIES + ": " + time.ToString("0.00") + " s, limit " + (best * Comeback.MIN_SPEED).ToString("0.00") + " s: " + (fast ? "fast enough" : s_tries[num] < Comeback.TRIES ? "too slow" : "too slow, his race is over"));
			if (fast) s_check[num] = false;
			return fast || s_tries[num] < Comeback.TRIES;
		}

		// takes "out" back; null = done, else what is not as expected (nothing changed then)
		private static string Undo(IntPtr b, IntPtr ai, int num)
		{
			IntPtr r = Marshal.ReadIntPtr(ai, Eng.Report); if (r == IntPtr.Zero || Marshal.ReadIntPtr(r) != At(b, Eng.ReportVt)) return "reporter";
			IntPtr info = Marshal.ReadIntPtr(r, 0x10); if (info == IntPtr.Zero || Marshal.ReadIntPtr(info) != At(b, Eng.InfoVt)) return "pit info";
			IntPtr box = Marshal.ReadIntPtr(info, 8); if (box == IntPtr.Zero || Marshal.ReadIntPtr(box) != At(b, Eng.BoxVt) || Marshal.ReadByte(box, 8) != num) return "mail box";
			IntPtr rc = Marshal.ReadIntPtr(b, AiMistakes.RVA_RACE_CONTROL), obs = rc == IntPtr.Zero ? IntPtr.Zero : Marshal.ReadIntPtr(rc, Eng.Observer); if (obs == IntPtr.Zero || Marshal.ReadIntPtr(obs) != At(b, Eng.ObserverVt)) return "observer";
			int count = Marshal.ReadInt32(obs, Eng.ObserverCars), entry = O_CARS + num * O_SIZE; if (count < 1 || count > N || num >= count || Marshal.ReadInt32(obs, entry) != num) return "his entry";
			int flags = Marshal.ReadInt32(obs, entry + 4); if ((flags & 2) != 0) return "his race is finished";
			Say("car " + num + ": reported " + Marshal.ReadByte(info, 0x30) + ", box closed " + Marshal.ReadByte(box, 0x10) + ", entry 0x" + flags.ToString("x") + ", " + Marshal.ReadInt32(obs, entry + 8) + " times over the line");
			Marshal.WriteByte(info, 0x30, 0); Marshal.WriteByte(box, 0x10, 0); if ((flags & 4) != 0) Marshal.WriteInt32(obs, entry + 4, flags & ~4);
			return null;
		}

		private static bool Tell(IntPtr ai, int num, int tick)
		{
			IntPtr r = Marshal.ReadIntPtr(ai, Eng.Report);
			if (r == IntPtr.Zero || Marshal.ReadIntPtr(r) != At(s_base, Eng.ReportVt)) { return false; }      // asked again half a second later
			s_tell(r, tick); Marshal.WriteByte(ai, Eng.Reported, 1);
			Say("race control told that car " + num + " is out");
			return true;
		}

		private static int Left() { MGIGameMaster gm = MGIGameMaster.GetGlobal(); return gm == null || gm.IsContestTimeLimited() ? 0 : Math.Max(0, gm.GetNumLaps() - s_lap); }
		private static int Leader(IntPtr b) { return Leader(s_lap); }
		// the leader's lap; old = when there is no running order (just after a caution)
		internal static int Leader(int old)
		{
			PhysType.LPlaceList p; PhysDLL.LMPhysicsGetPlaceList(out p); if (p.car_by_place == null || p.cnt < 1) return old;
			PhysDLL.LMPhysicsGetCarStats(s_stats, p.car_by_place[0]); return s_stats.cur_lap;
		}
		private static readonly bool[] s_field = new bool[N];      // cars there are
		private static readonly PhysType.LCarStats s_stats = new PhysType.LCarStats();

		private static void Clear()
		{
			Array.Clear(s_dnf, 0, N); Array.Clear(s_smokes, 0, N); s_often = -1f; Array.Clear(s_told, 0, N); Array.Clear(s_parked, 0, N); Array.Clear(s_luck, 0, N); Array.Clear(s_hurtAt, 0, N); Array.Clear(s_sentAt, 0, N); Array.Clear(s_home, 0, N); Array.Clear(s_in, 0, N); Array.Clear(s_still, 0, N); Array.Clear(s_call, 0, N); s_top = 0f; s_called = -9999; Array.Clear(s_wreck, 0, N); Array.Clear(s_once, 0, N); Array.Clear(s_plan, 0, N); Array.Clear(s_towed, 0, N); Array.Clear(s_left, 0, N); Array.Clear(s_check, 0, N); Array.Clear(s_bodged, 0, N); Array.Clear(s_garage, 0, N); Array.Clear(s_field, 0, N); Array.Clear(s_road, 0, N); Array.Clear(s_may, 0, N); Array.Clear(s_fresh, 0, N); Array.Clear(s_seen, 0, s_seen.Length); Array.Clear(s_keeps, 0, s_keeps.Length); s_settle = 0; s_anyLeft = false;
			s_count = s_next = 0; s_after = false; s_flag = -1;
		}

		// another physics engine (Late Models): the cars that were out belong to a race on the last one
		internal static void Switch() { Clear(); s_base = s_rc = IntPtr.Zero; s_off = false; s_tick = -1; s_cautions = s_lap = 0; s_service = null; s_srxService = null; s_fail = null; s_srxEngine = null; }

		private static bool Find(IntPtr b)
		{
			if (EngineFile.Other)
			{
				if (!Eng.Stops || Marshal.ReadIntPtr(At(b, Eng.ReportVt), 0x28) != At(b, Eng.OutFn)) { s_off = true; Say("SRX's engine is another build: off"); return false; }
				s_tell = (OutFn)Marshal.GetDelegateForFunctionPointer(At(b, Eng.OutFn), typeof(OutFn)); s_base = b; s_fail = null; s_service = null;
				s_srxEngine = (EngineFn)Marshal.GetDelegateForFunctionPointer(At(b, Eng.SRX_ENGINE), typeof(EngineFn));
				bool known = Marshal.ReadIntPtr(At(b, Eng.InfoVt), 0x20) == At(b, Eng.InfoOut) && Marshal.ReadIntPtr(At(b, Eng.BoxVt), 0x20) == At(b, Eng.BoxOut);
				s_srxService = known ? (SrxServiceFn)Marshal.GetDelegateForFunctionPointer(At(b, Eng.Service), typeof(SrxServiceFn)) : null;
				if (!known) Say("race control's books are not where they should be: nobody comes out again");
				return true;
			}
			s_srxEngine = null; s_srxService = null;
			if (Marshal.ReadIntPtr(At(b, Eng.ReportVt), 0x28) != At(b, Eng.OutFn) || !TireFailures.Is(b, Eng.OutFn, "488b49104885c97407488b0148ff6020"))
			{ s_off = true; Say("this physimpl.dll is not the one this part knows: off"); return false; }
			s_tell = (OutFn)Marshal.GetDelegateForFunctionPointer(At(b, Eng.OutFn), typeof(OutFn)); s_base = b;
			s_fail = TireFailures.Is(b, RVA_FAIL, "48895c240848896c2410488974241848897c242041564883") ? (FailFn)Marshal.GetDelegateForFunctionPointer(At(b, RVA_FAIL), typeof(FailFn)) : null;
			if (s_fail == null) Say("the game's own engine failure is not where it should be: engines fail without smoke");
			s_service = TireFailures.Is(b, Eng.Service, "48895c2410574883ec300f57c00f29742420f30f11442440458bc80f1002") && Marshal.ReadIntPtr(At(b, Eng.InfoVt), 0x20) == At(b, 0x5eba0) && Marshal.ReadIntPtr(At(b, Eng.BoxVt), 0x20) == At(b, 0x5efa0)
				? (ServiceFn)Marshal.GetDelegateForFunctionPointer(At(b, Eng.Service), typeof(ServiceFn)) : null;
			if (s_service == null) Say("the crew's service is not where it should be: nobody comes out again");
			return true;
		}

		private static IntPtr At(IntPtr p, int off) { return new IntPtr(p.ToInt64() + off); }
		private static void Say(string what) { Entrypoint.Log("dnf: " + what); }
	}
}
