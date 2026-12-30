// NH5 Enhancements - AI Pit Strategy (2026-12-28, tester; the thinking is in PitPlan.cs).
//
// physimpl.dll, read from its code: every tenth AI step a driver asks 0xe190 -> 0x46cc0 whether to pit: ai+0xc70 / c74 / c78 are his own thresholds, drawn once (0x46c30): laps left in the car at which the last stop
// (one from which he reaches the end) is made, and for the tires / the fuel at any other stop. 1.1 to 6 laps, so everybody runs until nearly empty. The menu is ai+0xc0c (fuel, tires, repair): for the last stop only the
// fuel that is needed, and the tires that cost the least time to the end; else full and four. On green the same question is asked again in the stall and the menu written anew, unless the answer is "no need".
// So nothing is patched and nothing is called on green:
//   - early: the first threshold goes up, and the engine makes the last stop now, with just the fuel to reach the end. Late: down to two laps.
//   - two or no tires: the menu is changed on the way in and the thresholds are below 0 until he has left, which keeps the menu. The engine counts two tires as half the wear and none as none.
//   - under a caution the answer goes to race control again, as in DamagePits: fewer tires for those who come in, and some who would stay out come in for tires.
// Offline races only, the player's own car never.
using System;
using System.Globalization;
using System.Runtime.InteropServices;

namespace H5PitRoad
{
	internal static class PitStrategy
	{
		public static readonly string[] Labels = { "Off", "On" }, Keys = { "off", "on" };
		private const int N = 64, FLAG_STAGE = 1, FLAG_CAUTION = 2, FLAG_GREEN = 4;
		private const int RVA_WEAR = 0xef20, RVA_TANK = 0xa11c0, RVA_LAP = 0xa13a4, RVA_THINK = 0x46cc0;      // wear per lap, all cars / laps per tank / length of the lap
		private const int AT_END = 0xc70, AT_TIRES = 0xc74, AT_FUEL = 0xc78, RUBBER = 0x8, ALONG = 0xeec;      // Heat 5's; RUBBER is the same in SRX's
		private const int FULL = 0x1414, FUEL = 0x1470, THIRST = 0x1594, FUEL_NONE = 6;
		[UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate float WearFn();
		private static WearFn s_wear; private static IntPtr s_base; private static bool s_off, s_yellow, s_listed, s_known; private static readonly Random s_rnd = new Random();
		private static int s_set = 1, s_errors, s_tick = -1, s_next, s_cautions, s_yellowAt, s_greenAt, s_laps, s_lines, s_early, s_few, s_fresh;

		private static readonly int[] s_plan = new int[N], s_since = new int[N]; private static readonly float[] s_where = new float[N], s_luck = new float[N];      // -1 = not drawn yet
		private static readonly bool[] s_mine = new bool[N], s_hold = new bool[N], s_in = new bool[N], s_seen = new bool[N], s_asked = new bool[N];
		private static readonly int[,] s_was = new int[N, 3], s_wrote = new int[N, 3];

		internal static int Setting { get { return s_set; } }
		internal static void Set(int v) { if (v < 0 || v >= Keys.Length) return; s_set = v; PitRoad.Save(); }
		internal static void Read(string val) { s_set = val == "off" ? 0 : 1; }
		internal static void Reset() { s_set = 1; }

		// before every physics step. b = physimpl.dll (checked), live = an offline race that runs, h = the only player's hybrid driver or 0
		internal static void Step(IntPtr b, bool live, IntPtr h)
		{
			if (s_off || s_errors > 3 || b == IntPtr.Zero || !live || h == IntPtr.Zero || (s_set <= 0 && !s_known)) return;
			try { Run(b, h); }
			catch (Exception ex) { s_errors++; Say("step failed" + (s_errors > 3 ? " (part is off now)" : "") + ": " + ex); }
		}

		private static void Run(IntPtr b, IntPtr h)
		{
			IntPtr rc = Marshal.ReadIntPtr(b, AiMistakes.RVA_RACE_CONTROL);
			if (!CautionDrive.Known(b, rc)) return;
			int tick = PitRoad.Tick(), flag = CautionDrive.Flag(rc), cautions = CautionDrive.Cautions(b, rc);
			if (tick == s_tick) return;                                                         // paused
			bool yellow = flag == FLAG_STAGE || flag == FLAG_CAUTION;
			if (cautions < s_cautions || !s_known || (cautions == 0 && tick < s_tick && !yellow)) { New(); s_next = 0; s_greenAt = s_yellowAt = tick; }      // another race, or this one again
			if (tick < s_tick) { s_next = 0; s_greenAt = s_yellowAt = tick; for (int i = 0; i < N; i++) s_since[i] = tick; }
			s_tick = tick;
			if (yellow && (!s_yellow || cautions > s_cautions)) { s_yellowAt = tick; s_listed = false; s_few = s_fresh = 0; Array.Clear(s_asked, 0, N); for (int i = 0; i < N; i++) s_luck[i] = Luck(); }
			if (flag != FLAG_GREEN) s_greenAt = tick;
			s_yellow = yellow; s_cautions = cautions;
			if ((!yellow && flag != FLAG_GREEN) || tick < s_next) return;
			s_next = tick + 15;                                                                 // four times a second: from the pit entry to the stall there is time enough
			if (s_base != b && !Find(b)) return;
			s_laps = MGIGameMaster.GetGlobal().GetNumLaps(); if (s_laps <= 0 || s_laps > 2000) s_laps = -1;      // every time: overtime makes the race longer
			if (s_laps < 0) return;
			if (EngineFile.Other)      // SRX's drivers have no thresholds and never stop for fuel or tires (the tracks say so): only the answers under a caution are ours to change
			{
				if (!yellow) Worn(b, h); else Array.Clear(s_onLap, 0, N);                          // a caution lap is not counted
				float each = s_wornLaps >= 20 ? s_worn / s_wornLaps : 0f;                        // its own figure (0x22ed1c) is only there in the makers' test runs: -1 in a race
				if (each > 0f && !s_told) { s_told = true; Say("SRX's engine: only under cautions; an AI tire loses " + (each * 100f).ToString("0.0", CultureInfo.InvariantCulture) + "% a lap"); }
				if (yellow && each > 0f && each < 1f) Look(b, h, tick, true, each, 0f, 0f);
				return;
			}
			float wear = s_wear(), tank = PitRoad.F(b, RVA_TANK), lap = PitRoad.F(b, RVA_LAP);
			if (!(wear > 0f && wear < 1f) || !(tank > 0.5f && tank < 5000f) || !(lap > 100f)) return;      // dirt, no stops, not known
			Look(b, h, tick, yellow, wear, tank, lap);
		}

		// what the AI drivers' tires lose in a green lap, all of them together
		private static float s_worn; private static int s_wornLaps; private static readonly int[] s_onLap = new int[N]; private static readonly float[] s_onRub = new float[N];
		private static void Worn(IntPtr b, IntPtr h)
		{
			IntPtr mine = Marshal.ReadIntPtr(h, 0x18);
			for (int i = 0; i < AiMistakes.MAX_AI && i < N; i++)
			{
				IntPtr ai = Marshal.ReadIntPtr(b, Eng.Table + i * 8); if (ai == IntPtr.Zero || ai == mine || !AiMistakes.IsAi(b, ai)) continue;
				IntPtr race = Marshal.ReadIntPtr(ai, Eng.State); if (race == IntPtr.Zero) continue;
				int lap = Marshal.ReadInt32(race); if (lap == s_onLap[i]) continue;
				float rub = PitRoad.F(ai, RUBBER), less = s_onRub[i] - rub;
				if (lap == s_onLap[i] + 1 && lap > 1 && less >= 0f && less < 0.3f) { s_worn += less; s_wornLaps++; }
				s_onLap[i] = lap; s_onRub[i] = rub;
			}
		}

		private static void Look(IntPtr b, IntPtr h, int tick, bool yellow, float wear, float tank, float lap)
		{
			IntPtr mine = Marshal.ReadIntPtr(h, 0x18), myCar = Marshal.ReadIntPtr(h, 0x48); int field = 0; bool srx = EngineFile.Other; float front = 0f; string list = ""; bool all = true;
			PhysType.YFLeaderboard l = new PhysType.YFLeaderboard(); if (yellow) { if (s_listed || tick - s_yellowAt < 60) return; PhysDLL.YFGetLeaderboard(out l); }
			for (int i = 0; i < AiMistakes.MAX_AI; i++)
			{
				IntPtr ai = Marshal.ReadIntPtr(b, Eng.Table + i * 8), race = ai == IntPtr.Zero || !AiMistakes.IsAi(b, ai) ? IntPtr.Zero : Marshal.ReadIntPtr(ai, Eng.State);
				if (ai != IntPtr.Zero) field++;
				if (race != IntPtr.Zero) front = Math.Max(front, Marshal.ReadInt32(race) + (srx ? 0f : PitRoad.F(ai, ALONG) / lap));
			}
			for (int i = 0; i < AiMistakes.MAX_AI; i++)
			{
				IntPtr ai = Marshal.ReadIntPtr(b, Eng.Table + i * 8);
				if (ai == IntPtr.Zero || ai == mine || !AiMistakes.IsAi(b, ai)) continue;
				IntPtr car = Marshal.ReadIntPtr(ai, Eng.Car), race = Marshal.ReadIntPtr(ai, Eng.State);
				if (car == IntPtr.Zero || car == myCar || race == IntPtr.Zero) continue;
				int num = TireFailures.Number(car); if (num < 0 || num >= N) continue;
				if (s_mine[num] && !Same(ai, num)) { s_mine[num] = s_hold[num] = false; }          // the game has built him again
				int stage = Marshal.ReadInt32(ai, Eng.Stage); bool goes = Marshal.ReadInt32(ai, Eng.Ask) != 0 || Marshal.ReadInt32(ai, Eng.Wish) != 0 || (uint)stage >= 2;
				if (s_set <= 0 || Marshal.ReadByte(ai, Eng.Out) != 0 || AiDnf.IsOut(num)) { Free(ai, num); continue; }
				PitPlan.Facts f = new PitPlan.Facts(); float full = 0f, perLap = 0f, along = 0.5f;
				if (!srx) { full = PitRoad.F(car, FULL); perLap = full / tank * PitRoad.F(car, THIRST); along = PitRoad.F(ai, ALONG) / lap; if (!(perLap > 0f)) continue; }
				f.race = s_laps - Marshal.ReadInt32(race) + 1f - along; f.fuel = srx ? 999f : PitRoad.F(car, FUEL) / perLap; f.rubber = PitPlan.Clamp(PitRoad.F(ai, RUBBER)); f.tires = f.rubber / wear;
				f.run = srx ? 1f / wear : Math.Min(full / perLap, 1f / wear); f.pos = AiRacing.Position(ai); f.field = Math.Max(field, f.pos); f.need = Desperation.Need(num); f.inside = Desperation.Holds(num); f.hard = AiAnger.Hard(num); f.luck = s_luck[num];
				f.progress = 1f - PitPlan.Clamp(f.race / s_laps); if (front <= s_laps + 1f) f.race -= (float)Math.Floor(Math.Max(0f, front - Marshal.ReadInt32(race) - (srx ? 0f : along)));      // a lapped car runs fewer. The lap count of the car starts at 1, as 0xe190 has it: below 1 = the last lap
				if (yellow) { if (Marshal.ReadInt32(ai, Eng.Decided) != 1) { all = false; continue; } Caution(b, ai, car, num, tick, f, Pits(l, num), stage, ref list); }
				else Green(ai, car, num, tick, f, stage, goes);
			}
			if (yellow && (all || tick - s_yellowAt > 240)) { s_listed = true; if (list != "") Say("caution, " + s_few + " with fewer tires, " + s_fresh + " in for tires: " + list); }
		}

		private static void Green(IntPtr ai, IntPtr car, int num, int tick, PitPlan.Facts f, int stage, bool goes)
		{
			if ((uint)stage >= 2) s_in[num] = true;
			else if (s_in[num] && !goes) { s_in[num] = s_seen[num] = false; Free(ai, num); s_plan[num] = PitPlan.GAME; s_luck[num] = Luck(); }      // back on the track
			if (s_hold[num]) { if (tick - s_since[num] > 14400) Free(ai, num); return; }          // four minutes: something went wrong
			if (Marshal.ReadByte(ai, Eng.Broken) != 0 || TireFailures.Rubber(car, num) <= 0f) { Free(ai, num); return; }
			if (goes)
			{
				if (s_seen[num] || (uint)stage >= 2) return;                                         // once a stop, and before he is in the pits
				s_seen[num] = true;
				if (!PitPlan.LastStop(f)) return;                                                    // the game's menu: full and four
				if (s_plan[num] == PitPlan.EARLY && s_mine[num]) s_early++;
				int game = Marshal.ReadInt32(ai, Eng.Menu + 4), tires = PitPlan.Tires(f, game);
				if (tires != game) { Marshal.WriteInt32(ai, Eng.Menu + 4, tires); Thresholds(ai, num, -1f, -1f, -1f); s_hold[num] = true; s_since[num] = tick; }
				if (s_lines++ < 150) Say("car " + num + " in P" + f.pos + " comes in for his last stop" + (s_plan[num] == PitPlan.EARLY && s_mine[num] ? ", early" : "") + ": " + Tell(f) + ", " + Fuel(Marshal.ReadInt32(ai, Eng.Menu)) + ", " + Tires(tires) + (tires != game ? " (the game: " + Tires(game) + ", gamble " + N2(PitPlan.Gamble(f)) + ")" : ""));
				return;
			}
			s_seen[num] = false;
			if (!PitPlan.LastStop(f)) { if (s_mine[num]) Free(ai, num); return; }
			if (s_plan[num] < 0) { s_plan[num] = PitPlan.Draw(f.need, (float)s_rnd.NextDouble()); s_where[num] = (float)s_rnd.NextDouble(); }
			if (s_mine[num]) return;
			if (s_plan[num] == PitPlan.LATE) Thresholds(ai, num, 2f, PitRoad.F(ai, AT_TIRES), PitRoad.F(ai, AT_FUEL));
			else if (s_plan[num] == PitPlan.EARLY && tick - s_greenAt > 1200 && PitPlan.ComesNow(f, s_where[num]))
			{
				Thresholds(ai, num, 999f, PitRoad.F(ai, AT_TIRES), PitRoad.F(ai, AT_FUEL));
				if (s_lines++ < 150) Say("car " + num + " in P" + f.pos + " can reach the end with one stop: wants to make it now, " + Tell(f));
			}
		}

		private static void Caution(IntPtr b, IntPtr ai, IntPtr car, int num, int tick, PitPlan.Facts f, bool pits, int stage, ref string list)
		{
			if (s_asked[num] || SegmentRace.MustStop) return;
			s_asked[num] = true;
			if ((uint)stage >= 2) return;                                                       // in the pits: what he came for stays
			Free(ai, num); s_seen[num] = false;
			if (DamagePits.Asked(num) || Marshal.ReadByte(ai, Eng.Broken) != 0 || TireFailures.Rubber(car, num) <= 0f) return;      // comes in for repairs / flat
			int fuel = Marshal.ReadInt32(ai, Eng.Menu), game = Marshal.ReadInt32(ai, Eng.Menu + 4), tires;
			if (pits) { tires = PitPlan.Tires(f, game); if (tires == game) return; }
			else { tires = PitPlan.Fresh(f, (float)s_rnd.NextDouble()); if (tires < 0) return; fuel = FUEL_NONE; }
			if (!DamagePits.Ask(b, ai, car, tick, fuel, tires, pits ? Marshal.ReadInt32(ai, Eng.Menu + 8) : 0)) return;
			if (pits) s_few++; else s_fresh++;
			list += (list == "" ? "" : "; ") + "car " + num + " P" + f.pos + " " + Tires(tires) + (pits ? " not " + Tires(game) + ", " + Fuel(fuel) : ", would have stayed out") + " (" + Tell(f) + ")";
		}

		private static bool Pits(PhysType.YFLeaderboard l, int num)
		{
			if (l.e != null) for (int i = 0; i < l.cnt && i < l.e.Length; i++) if (l.e[i].car == num) return l.e[i].intends_to_pit;
			return false;
		}

		private static void Thresholds(IntPtr ai, int num, float end, float tires, float fuel)
		{
			if (!s_mine[num]) for (int k = 0; k < 3; k++) s_was[num, k] = Marshal.ReadInt32(ai, AT_END + 4 * k);
			AiMistakes.Put(ai, AT_END, end); AiMistakes.Put(ai, AT_TIRES, tires); AiMistakes.Put(ai, AT_FUEL, fuel);
			for (int k = 0; k < 3; k++) s_wrote[num, k] = Marshal.ReadInt32(ai, AT_END + 4 * k);
			s_mine[num] = true;
		}
		private static bool Same(IntPtr ai, int num) { for (int k = 0; k < 3; k++) if (Marshal.ReadInt32(ai, AT_END + 4 * k) != s_wrote[num, k]) return false; return true; }
		private static void Free(IntPtr ai, int num)
		{
			if (s_mine[num] && Same(ai, num)) for (int k = 0; k < 3; k++) Marshal.WriteInt32(ai, AT_END + 4 * k, s_was[num, k]);
			s_mine[num] = s_hold[num] = false;
		}

		private static bool s_told;
		internal static void Switch() { s_base = IntPtr.Zero; s_off = s_known = s_told = false; s_tick = -1; s_cautions = 0; }      // another physics engine (Late Models)
		private static void New()
		{
			if (s_early > 0) Say(s_early + " early last stops in that race");
			s_known = true; s_told = false; s_worn = 0f; s_wornLaps = 0; Array.Clear(s_onLap, 0, N); s_laps = s_lines = s_early = s_few = s_fresh = 0; s_yellow = s_listed = false; Array.Clear(s_mine, 0, N); Array.Clear(s_hold, 0, N); Array.Clear(s_in, 0, N); Array.Clear(s_seen, 0, N); Array.Clear(s_asked, 0, N);
			for (int i = 0; i < N; i++) { s_plan[i] = -1; s_luck[i] = Luck(); }
		}
		private static float Luck() { return 2f * (float)s_rnd.NextDouble() - 1f; }

		private static bool Find(IntPtr b)
		{
			if (EngineFile.Other) { s_base = b; return true; }
			if (!TireFailures.Is(b, RVA_WEAR, "4883ec480f297424300f297c2420e82d8f02008b502c85d2") || !TireFailures.Is(b, RVA_THINK, "405355565741574881ecb0000000488bf2440f294c245033"))
			{ s_off = true; Say("this physimpl.dll is not the one this part knows: off"); return false; }
			s_wear = (WearFn)Marshal.GetDelegateForFunctionPointer(new IntPtr(b.ToInt64() + RVA_WEAR), typeof(WearFn)); s_base = b;
			return true;
		}

		private static string Tell(PitPlan.Facts f) { return f.race.ToString("0", CultureInfo.InvariantCulture) + " laps to go, " + (f.fuel > 900f ? "" : "fuel for " + N1(f.fuel) + ", ") + "tires for " + N1(f.tires) + " (" + (f.rubber * 100f).ToString("0") + "%), a full run is " + N1(f.run) + (f.need >= 0.15f ? ", " + (f.need * 100f).ToString("0") + "% at stake" : ""); }
		private static string Tires(int t) { return t == 0 ? "four tires" : t == 2 ? "no tires" : "two tires"; }
		private static string Fuel(int c) { return c == 0 ? "full tank" : c == 1 ? "a splash" : c == 2 ? "two cans" : c == 3 ? "a can and a half" : c == 4 ? "one can" : c == 5 ? "half a can" : "no fuel"; }
		private static string N1(float x) { return x.ToString("0.0", CultureInfo.InvariantCulture); }
		private static string N2(float x) { return x.ToString("0.00", CultureInfo.InvariantCulture); }
		private static void Say(string what) { Entrypoint.Log("pit strategy: " + what); }
	}
}
