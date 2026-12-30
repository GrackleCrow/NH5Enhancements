// NH5 Enhancements - part of AI Retaliation (2026-12-25, tester).
// A driver who is angry with the car that wants to pass him (from 40 % of what he can take: "Angry" on the nameplate) does not let it go:
//   it comes up behind in another lane -> he moves over in front of it, at most 3 s, and not any more once it is about to be beside him
//   it is beside him                   -> he leaves it 0.1 m where he would leave 1 m (the engine's "hated car"), closes the gap to it and stays on the power to keep his place
// The angrier, the harder. No contact is meant: that is what a payback is for (AiAnger.Try). AI drivers do it to each other as well.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace H5PitRoad
{
	public static class AiDefend
	{
		private static int HATED { get { return Eng.Hated; } }
		private const int NEAR = 0, BLOCK = 1, BESIDE = 2;
		private const float FROM = 0.4f, KEEP = 0.3f, STEP = 1f / 60f, LENGTH = 5.6f, REACH = 22f, LONGEST = 3f;
		private sealed class Guard { public IntPtr ai, car, foeCar; public int num, foe, mode, old, pos; public bool me, set, free, tried, hemmed; public float rage, t, block, moved, held; }
		private static readonly Guard[] s_on = new Guard[AiMistakes.MAX_AI];
		private static int s_said, s_guards, s_blocks, s_moves, s_hemmed, s_doors; private static float s_metres, s_now, s_report;      // for the log

		// the cars are gone or built again: nothing is written
		internal static void Clear() { Array.Clear(s_on, 0, s_on.Length); }
		// has a push of its own now
		internal static bool Beside(int num, IntPtr car) { return num >= 0 && num < s_on.Length && s_on[num] != null && s_on[num].car == car && s_on[num].mode == BESIDE; }
		internal static bool Active(int num) { return num >= 0 && num < s_on.Length && s_on[num] != null && s_on[num].mode != NEAR; }
		internal static void New() { s_said = s_guards = s_blocks = s_moves = s_hemmed = s_doors = 0; s_metres = s_now = s_report = 0f; }

		internal static void Off(IntPtr b) { for (int i = 0; i < s_on.Length; i++) Drop(b, i, null); }

		// he stops defending; also called before another move takes over his "hated car"
		internal static void Drop(IntPtr b, int num, string why)
		{
			Guard g = num >= 0 && num < s_on.Length ? s_on[num] : null;
			if (g == null) return;
			s_on[num] = null;
			if (g.tried) { s_blocks++; s_metres += g.moved; if (g.moved > 0.3f) s_moves++; if (g.hemmed) s_hemmed++; } if (g.held > 1f) s_doors++;
			if (Same(b, g)) Hate(g, false);
			if (why != null && (g.moved > 0.5f || g.held > 1f) && s_said++ < 80)
				Entrypoint.Log("AI defends: car " + g.num + " (" + (g.rage * -100f).ToString("0") + ") against " + (g.me ? "you" : "car " + g.foe) + " for " + g.t.ToString("0.0") + " s: moved over " + g.moved.ToString("0.0") + " m, door to door " + g.held.ToString("0.0") + " s; " + why
					+ ", P" + g.pos + " -> P" + (Same(b, g) ? AiRacing.Position(g.ai) : 0));
		}

		private static bool Same(IntPtr b, Guard g) { return b != IntPtr.Zero && Marshal.ReadIntPtr(b, AiMistakes.RVA_AI + g.num * 8) == g.ai && AiMistakes.IsAi(b, g.ai) && Marshal.ReadIntPtr(g.ai, Eng.Car) == g.car; }

		private static void Hate(Guard g, bool on)
		{
			if (on == g.set) return;
			if (on) { g.old = Marshal.ReadInt32(g.ai, HATED); Marshal.WriteInt32(g.ai, HATED, g.foe); }
			else if (Marshal.ReadInt32(g.ai, HATED) == g.foe) Marshal.WriteInt32(g.ai, HATED, g.old);
			g.set = on;
		}

		// every physics step; look = ten times a second; settled = green for some seconds
		internal static void Step(IntPtr b, IntPtr h, bool settled, bool look)
		{
			if (!settled || (H5Horsepower.Horsepower.Retaliation <= 0 && !Desperation.Any)) { Off(b); return; }
			s_now += STEP;
			if (s_now - s_report > 60f)
			{
				s_report = s_now;
				if (s_guards > 0) Entrypoint.Log("AI defends so far: " + s_guards + " times an angry driver had his rival at his tail or beside him: moved over in front of it " + s_blocks + " times (" + s_moves + " by more than 0.3 m, " + s_metres.ToString("0.0") + " m in all, " + s_hemmed + " with another car in the way), door to door " + s_doors + " times");
			}
			for (int i = 0; i < s_on.Length; i++)
			{
				Guard g = s_on[i];
				if (g == null) continue;
				if (!Same(b, g)) { s_on[i] = null; continue; }
				if (AiRacing.Busy(g.car) || AiMistakes.Acting(g.car) || AiRacing.Busy(g.foeCar) || AiMistakes.Acting(g.foeCar)) { Drop(b, i, null); continue; }
				if (!AiMistakes.Runs(b, g.num, g.car) || (g.me ? Marshal.ReadIntPtr(h, 0x48) != g.foeCar || Marshal.ReadByte(h, 0x58) != 0 : !AiMistakes.Runs(b, g.foe, g.foeCar))) { Drop(b, i, "one of them left the track"); continue; }
				g.t += STEP;
			}
			if (look) Look(b, h);                                                              // all that are left are real
			foreach (Guard g in s_on) if (g != null && g.mode != NEAR) Act(g);
		}

		private static void Look(IntPtr b, IntPtr h)
		{
			int ais; List<AiRacing.Racer> all = AiRacing.Racers(b, h, out ais);
			for (int i = 0; i < ais; i++)
			{
				AiRacing.Racer a = all[i];
				if (a.num < 0 || a.num >= s_on.Length) continue;
				Guard g = s_on[a.num];
				float v = PitRoad.F(a.car, Eng.V);
				int best = -1, mode = NEAR; float rage = 0f, away = 99f, side = 0f, front = 0f;
				if (v >= 22f && v < 150f && Math.Abs(AiMistakes.Slip(a.car)) < 0.12f && !AiRacing.Busy(a.car) && !AiMistakes.Acting(a.car))
					for (int j = 0; j < all.Count; j++)
					{
						float r, ahead, lat;
						if (j == i || !((r = Math.Max(AiAnger.Rage(a.num, all[j].num), Desperation.Guards(a.num, all[j].num))) >= (g != null && g.foe == all[j].num ? KEEP : FROM)) || AiRacing.Busy(all[j].car) || AiMistakes.Acting(all[j].car)) continue;
						if (!AiMistakes.Offset(a.car, all[j].car, out ahead, out lat) || !(ahead > -REACH && ahead < 3.5f) || !(Math.Abs(lat) < 5.5f) || !(Math.Abs(PitRoad.F(a.car, Eng.Y) - PitRoad.F(all[j].car, Eng.Y)) < 2.2f)) continue;
						if (!(Math.Abs(AiMistakes.Slip(all[j].car)) < 0.2f)) continue;
						float closing = PitRoad.F(all[j].car, Eng.V) - v, room = -ahead - LENGTH, beside = Math.Abs(lat);      // room = metres from his nose to the other's tail
						int m = NEAR;
						if (!(closing > -2f)) { }                                               // he is the faster one: nobody passes him
						else if (room <= 0f) m = beside > 1.9f && beside < 4.6f && closing < 6f ? BESIDE : NEAR;
						// time to get in front of it before it is there; the angrier, the closer he cuts it
						else if (beside > 0.6f && beside < 4f && closing < 9f && (closing > 0.2f || room < 5f) && room > 1f + Math.Max(0f, closing) * (0.4f + (beside - 0.6f) / ((0.5f + 1.1f * r) * AiAnger.Hard(a.num))) * (1.1f - 0.4f * r)) m = BLOCK;
						if (best >= 0 && (m == NEAR) == (mode == NEAR) ? Math.Abs(ahead) >= away : best >= 0 && m == NEAR) continue;      // a car that is passing comes first, then the nearest
						best = j; away = Math.Abs(ahead); mode = m; rage = r; side = Math.Sign(lat); front = ahead;
					}
				if (g != null && (best < 0 || all[best].num != g.foe || all[best].car != g.foeCar || g.ai != a.ai || g.car != a.car))
				{
					float ahead = 0f, lat;
					bool passed = AiMistakes.Offset(g.car, g.foeCar, out ahead, out lat) && ahead >= 3.5f;
					Drop(b, a.num, passed ? "was passed" : "kept its place or they came apart"); g = null;
				}
				if (best < 0) continue;
				if (g == null) s_guards++;
				if (g == null) s_on[a.num] = g = new Guard { ai = a.ai, car = a.car, num = a.num, foe = all[best].num, foeCar = all[best].car, me = all[best].ai == IntPtr.Zero, pos = a.pos };
				g.rage = rage; g.mode = mode; g.free = true;
				if (mode != NEAR) AiFriends.Drop(b, a.num);
				// another car on that side: he stays where he is
				for (int j = 0; j < all.Count && mode != NEAR; j++)
				{
					float ahead, lat;
					if (j == i || j == best || !AiMistakes.Offset(a.car, all[j].car, out ahead, out lat) || !(Math.Abs(ahead) < 7f)) continue;
					if (lat * side > 0f && Math.Abs(lat) < 4.6f) { g.free = false; break; }
				}
				if (mode == BLOCK) { g.tried = true; if (!g.free) g.hemmed = true; }
				Hate(g, mode == BESIDE && front <= 1.5f);                                        // the hated car is not braked for: not once it is in front
			}
			// whoever does not race any more
			for (int n = 0; n < s_on.Length; n++)
			{
				if (s_on[n] == null) continue;
				bool there = false;
				for (int i = 0; i < ais; i++) if (all[i].num == n) { there = true; break; }
				if (!there) Drop(b, n, null);
			}
		}

		private static void Act(Guard g)
		{
			float ahead, lat, v = PitRoad.F(g.car, Eng.V), g8 = v * Math.Abs(PitRoad.F(g.car, Eng.Spin));
			if (!AiMistakes.Offset(g.car, g.foeCar, out ahead, out lat) || !(v >= 22f && v < 150f) || !(Math.Abs(AiMistakes.Slip(g.car)) < 0.1f) || !(Math.Abs(AiMistakes.Slip(g.foeCar)) < 0.2f) || !(ahead > -REACH && ahead < 3.5f && Math.Abs(lat) < 5.5f)) return;
			float fx = PitRoad.F(g.car, Eng.FX), fz = PitRoad.F(g.car, Eng.FZ), l = (float)Math.Sqrt(fx * fx + fz * fz);
			if (!(l > 0.5f)) return;
			float side = Math.Sign(lat), nx = side * fz / l, nz = -side * fx / l, away = Math.Abs(lat);
			float drift = (PitRoad.F(g.car, Eng.VX) - PitRoad.F(g.foeCar, Eng.VX)) * nx + (PitRoad.F(g.car, Eng.VZ) - PitRoad.F(g.foeCar, Eng.VZ)) * nz;      // towards the other car, m/s
			float over = 0f, power = 0f;
			if (g.mode == BLOCK)
			{
				if (g.free && g8 < 16f) g.block += STEP;                                              // the time runs only while he can move over
				if (g.block > LONGEST || !(-ahead - LENGTH > 0.5f) || !(away > 0.5f)) return;                                                        // one move, not a wall
				float want = Math.Min(away, (0.5f + 1.1f * g.rage) * AiAnger.Hard(g.num) * (v > 75f ? 0.6f : 1f));            // 2-3.5 mph; slower as he gets in front of it
				if (g.free && g8 < 16f) over = Math.Min(0.04f, want - drift);
				if (over > 0f && drift > 0f) g.moved += drift * STEP;
			}
			else
			{
				g.held += STEP;
				float gap = away - 2.35f;                                                             // a car is about 2 m wide
				if (g.free && gap > 0f && g8 < 16f) over = Math.Min(0.03f, Math.Min(gap, 0.3f + 0.4f * g.rage) - drift);
				// at most 0.6 m/s more each second, on the throttle, going about straight and not already pulling away
				if (PitRoad.F(g.ai, Eng.Gas) > 0.6f && PitRoad.F(g.ai, Eng.Brake) < 0.05f && g8 < 8f && v < 110f && v - PitRoad.F(g.foeCar, Eng.V) < 0.5f) power = 0.6f * g.rage * AiAnger.Hard(g.num) * (v > 75f ? 0.5f : 1f) * STEP;
			}
			if (!(over > 0f)) over = 0f;
			if (!(power > 0f)) power = 0f;
			if (over + power <= 0f) return;
			for (int i = 0; i < 3; i++) AiMistakes.Put(g.car, Eng.VX + i * 4, PitRoad.F(g.car, Eng.VX + i * 4) + PitRoad.F(g.car, Eng.FX + i * 4) * power + (i == 0 ? nx * over : i == 2 ? nz * over : 0f));
			Marshal.WriteInt32(g.car, AiMistakes.DIRTY, Marshal.ReadInt32(g.car, AiMistakes.DIRTY) | AiMistakes.DIRTY_VEL);
		}
	}
}
