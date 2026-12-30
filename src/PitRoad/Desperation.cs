// NH5 Enhancements - part of AI Aggression (2026-12-27, tester
// ). Career and championships only: PointsNow.Wants says who needs what as the cars run now; here it becomes behaviour:
//   - from the start, growing with the laps: they race as if a place at the front was at stake (Stake: closing up, hard moves, more mistakes under pressure)
//   - moves of their own on the car they must beat, or the next car ahead: a hard move, or straight through him (dump). No limit on the number (until 1.7-test2: 8 and 3 at most): Decision.cs weighs up what is
//     at stake, how late it is, his car, the other car, his character. A dump is a move like any other, so the one who is hit gets angry
//   - in the last 15 % they defend against the car that would take it from them (AiDefend)
using System;
using System.Collections.Generic;
using System.Globalization;
using MGI;

namespace H5PitRoad
{
	internal static class Desperation
	{
		private const float STEP = 1f / 60f, EVERY = 3f;
		private const int N = AiMistakes.MAX_AI;
		private static readonly float[] s_need = new float[N], s_last = new float[N], s_luck = new float[N], s_moodAt = new float[N], s_said = new float[N]; private static readonly int[] s_rival = new int[N], s_dumped = new int[N]; private static readonly int[,] s_tried = new int[N, N]; private static readonly bool[] s_win = new bool[N], s_in = new bool[N];      // moves on this car / in as they run now
		private static readonly Random s_rnd = new Random();
		private static float s_now, s_next, s_think, s_progress; private static int s_lines, s_moves, s_dumps, s_lap = -1, s_event = -1, s_errors, s_told = -1;
		internal static bool Any;

		private static void None() { Any = false; Array.Clear(s_need, 0, N); Array.Clear(s_win, 0, N); Array.Clear(s_in, 0, N); for (int i = 0; i < N; i++) s_rival[i] = -1; }
		private static void New() { None(); for (int i = 0; i < N; i++) s_last[i] = -999f; Array.Clear(s_moodAt, 0, N); Array.Clear(s_said, 0, N); Array.Clear(s_dumped, 0, N); Array.Clear(s_tried, 0, s_tried.Length); s_lines = s_moves = s_dumps = 0; s_told = -1; s_next = s_think = 0f; }

		internal static float Need(int num) { return Any && num >= 0 && num < N ? s_need[num] : 0f; }
		internal static bool Holds(int num) { return Any && num >= 0 && num < N && s_in[num]; }      // in as they run now
		// 0..1, on the scale of AiRacing.Stake
		internal static float Stake(int num, float progress) { return Need(num) * (0.3f + 0.7f * progress); }
		// how hard he keeps this car behind him, on the scale of AiAnger.Rage
		internal static float Guards(int num, int from) { return Any && s_progress >= 0.85f && num >= 0 && num < N && from >= 0 && s_rival[num] == from ? 0.8f * s_need[num] : 0f; }

		// every physics step of an offline race
		internal static void Step(int level, bool green, float progress, int lap)
		{
			s_now += STEP; s_progress = progress;
			if (lap < s_lap) New();                                                            // another race, or this one again
			s_lap = lap;
			if (level <= 0) { if (Any) None(); return; }
			if (!green || s_now < s_next || s_errors > 3) return;
			s_next = s_now + EVERY;
			try { Look(progress); }
			catch (Exception ex) { s_errors++; None(); Entrypoint.Log("desperation failed" + (s_errors > 3 ? " (off now)" : "") + ": " + ex); }
		}

		private static void Look(float progress)
		{
			List<PointsNow.Driver> all; PointsNow.Round r; int me, race;
			MGIGameMaster gm = MGIGameMaster.GetGlobal(); int mine = gm == null ? -1 : gm.GetFocusCar(0);
			if (mine < 0 || MGIProviderManager.GetGlobal().GetRecordProvider().IsCarFinished(mine)) { None(); return; }      // the race is in the points already
			if (!AsTheyRun.Data(out all, out r, out me, out race)) { None(); return; }
			if (race != s_event) { New(); s_event = race; s_next = s_now + EVERY; }
			PointsNow.Wants(all, me, r);
			None(); List<PointsNow.Driver> on = new List<PointsNow.Driver>();
			foreach (PointsNow.Driver d in all)
			{
				if (d.car < 0 || d.car >= N || !(d.need >= 0.15f)) continue;
				s_need[d.car] = Math.Min(1f, d.need); s_win[d.car] = d.win; s_in[d.car] = d.inside; on.Add(d); Any = true;
				PointsNow.Driver o = d.rival < 0 ? null : all.Find(delegate(PointsNow.Driver x) { return x.id == d.rival; });
				s_rival[d.car] = o == null || o.car == d.car ? -1 : o.car;
			}
			int part = progress >= 0.9f ? 3 : progress >= 0.6f ? 2 : progress >= 0.3f ? 1 : 0; if (part == s_told) return;
			s_told = part; on.Sort(delegate(PointsNow.Driver a, PointsNow.Driver b) { return b.need.CompareTo(a.need); });
			string s = ""; for (int i = 0; i < on.Count && i < 12; i++) s += (i > 0 ? ", " : "") + (on[i].id == me ? "you" : "car " + on[i].car) + " P" + (on[i].run + 1) + " " + (on[i].need * 100f).ToString("0", CultureInfo.InvariantCulture) + "% (" + on[i].why + ")";
			Say((progress * 100f).ToString("0") + "% of the race, " + r.left + (r.left == 1 ? " race" : " races") + " left in this round: " + (s == "" ? "nobody has much at stake" : s));
		}

		// ten times a second, green for some seconds, nobody else makes a move. No limit on the number: once a second everybody with something at stake weighs it up (Decision.cs), the surest one goes
		internal static bool Try(IntPtr b, IntPtr h, int level, float progress)
		{
			if (!Any || level <= 0 || s_now < s_think) return false;
			s_think = s_now + 1f;
			int ais; List<AiRacing.Racer> all = AiRacing.Racers(b, h, out ais);
			int from = -1, to = -1; bool lean = false; float dist = 0f, most = 0f; Decision.Facts why = new Decision.Facts(); Decision.Result best = new Decision.Result();
			for (int i = 0; i < ais; i++)
			{
				AiRacing.Racer a = all[i];
				if (a.num < 0 || a.num >= N || a.pos <= 1 || Need(a.num) < 0.15f) continue;
				if (s_now >= s_moodAt[a.num]) { s_moodAt[a.num] = s_now + 20f; s_luck[a.num] = 2f * (float)s_rnd.NextDouble() - 1f; }      // not every second: enough draws would let anything happen
				for (int j = 0; j < all.Count; j++)
				{
					AiRacing.Racer o = all[j];
					if (j == i || o.num < 0 || o.num >= N || o.pos <= 0 || o.pos >= a.pos) continue;      // only somebody who is in his way
					bool rival = o.num == s_rival[a.num];
					if (o.pos == a.pos - 1 ? !AiRacing.Settled(a.num, o.num) : !rival) continue;                // first settles in behind him
					bool beside; float near;
					if (!AiRacing.InReach(a, o, out beside, out near)) continue;
					Decision.Facts f = new Decision.Facts { need = s_need[a.num], progress = progress, lapsLeft = AiMistakes.Laps() > 0 ? AiMistakes.LapsLeft() : 99, rival = rival, first = s_win[a.num] && o.pos == 1, inside = s_in[a.num], hard = AiAnger.Hard(a.num), rage = H5Horsepower.Horsepower.Retaliation > 0 ? AiAnger.Rage(a.num, o.num) : 0f,
						friend = Math.Max(o.ai == IntPtr.Zero ? AiAnger.Friend(a.num) : 0f, Ties.Bond(a.num, o.num)), luck = s_luck[a.num], since = s_now - s_last[a.num], tried = s_tried[a.num, o.num], dumped = s_dumped[a.num], fast = PitRoad.F(a.car, Eng.V) > 75f };
					Condition(a, out f.hurt, out f.tires); Condition(o, out f.hisHurt, out f.hisTires);
					Decision.Result r = Decision.Make(f, level);
					if (r.what == Decision.WAIT)
					{
						if (r.urge >= 0.4f && s_now >= s_said[a.num] && s_lines < 80) { s_lines++; s_said[a.num] = s_now + 60f; Say("car " + a.num + " in P" + a.pos + " waits behind " + AiAnger.Name(o.num) + ", " + Decision.Tell(f, r)); }
						continue;
					}
					float sure = r.what == Decision.DUMP ? 1f + r.dump - r.dumpAt : r.move - r.moveAt;
					if (from >= 0 && sure <= most) continue;
					from = i; to = j; lean = beside; dist = near; most = sure; why = f; best = r;
				}
			}
			if (from < 0) return false;
			AiRacing.Racer m = all[from], t = all[to]; bool dump = best.what == Decision.DUMP;
			s_last[m.num] = s_now; s_tried[m.num, t.num]++; if (dump) s_dumps++; s_moves++;
			Say("decision " + s_moves + " (" + s_dumps + " to dump), car " + m.num + " in P" + m.pos + ", " + Decision.Tell(why, best));
			AiRacing.Begin(b, m, t, lean, dist, (2.5f + 3f * best.urge) * Math.Min(1.2f, why.hard), progress, (dump ? ", to put him out of the way" : ", desperate") + (why.rival ? " (the one he must beat)" : why.first ? " (needs the win)" : ""), 0f, dump ? best.urge : 0f);
			return true;
		}

		internal static void Dumped(int num) { if (num >= 0 && num < N) s_dumped[num]++; }      // he did hit him

		// the worst zone that is broken and the rubber left on the worst tire; a flat = none
		private static void Condition(AiRacing.Racer a, out float hurt, out float tires)
		{
			string what; hurt = DamagePits.Hurt(a.car, a.num, out what); tires = TireFailures.Rubber(a.car, a.num);
		}

		private static void Say(string what) { Entrypoint.Log("desperation: " + what); }
	}
}
