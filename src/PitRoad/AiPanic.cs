// Part of Big Wrecks: AI drivers who come up on a wreck do not all do the same.
// 2026-12-27, tester.
// What the game does (physimpl.dll): race control keeps a list of cars that are off the pace and damaged or in the air (0x9d840, made at 0x9f00). Every AI driver notes those less than 4 s ahead
// (0x11ee9, his own list at +0x118, 0x28 bytes each: +0x1c = how far he has made up his mind, 0..1, +0x20 = metres beside the middle he goes for) and then, all alike (0xa9b0), eases over a little more
// every step and slows down to about half way to the speed of the wrecked car. Only under green.
// Here a share of them gets one second of his own instead, once per wreck:
//   freezes = off the pedals, does not steer round it;   locks up = brakes too hard, the tires slide and the rear comes round;   swerves = to the free side with all he has, and may lose it the other way;
//   goes for it = stays on the gas and takes the gap.
// The rest does what the game wants. Who runs into something is handled by AiWrecks.cs. Never your car.
using System;
using System.Runtime.InteropServices;

namespace H5PitRoad
{
	internal static class AiPanic
	{
		private const int N = AiMistakes.MAX_AI, SIZE = 0x28, MIND = 0x1c, DIRTY_SPIN = 4;
		private static int LIST { get { return Eng.List; } } private static int COUNT { get { return Eng.Count; } } private static int TIME { get { return Eng.Time; } } private static int CRASHED { get { return Eng.Crashed; } } private static int BESIDE { get { return Eng.Beside; } } private static int HALF { get { return Eng.Half; } }
		private static int SIDE_X { get { return Eng.SideX; } } private static int SIDE_Z { get { return Eng.SideZ; } } private static int FULL { get { return Eng.Full; } } private static int SPIN { get { return Eng.Spin; } } private static int V { get { return Eng.V; } } private static int VX { get { return Eng.VX; } } private static int VZ { get { return Eng.VZ; } }
		private const int FREEZE = 0, LOCK = 1, SWERVE = 2, GAP = 3; private static readonly string[] What = { "freezes", "locks up", "swerves", "goes for the gap" };
		private const float STEP = 1f / 60f, REST = 8f; private static readonly float[] Share = { 0f, 0.4f, 0.7f }; private static readonly int[] Most = { 0, 4, 10 };
		private sealed class Out { public IntPtr ai, car; public int kind, side, phase; public float t, wait, len, v0, vMin, slip, target, dir, push, phaseAt; public bool loses, grip; }
		private static readonly Out[] s_out = new Out[N]; private static readonly float[] s_bad = new float[N + 1], s_rest = new float[N]; private static readonly bool[] s_asked = new bool[N];
		private static readonly IntPtr[] s_car = new IntPtr[N + 1], s_ai = new IntPtr[N + 1]; private static readonly Random s_rnd = new Random();
		private static int s_tick, s_said, s_seen, s_moves; private static bool s_dirt, s_any; private static float s_far = 150f;
		private static void Say(string what) { Entrypoint.Log("panic: " + what); }

		internal static void Clear() { if (s_moves > 0) Say(s_moves + " of " + s_seen + " drivers who came up on a wreck lost their head"); s_seen = s_moves = s_said = 0; s_any = false; Array.Clear(s_bad, 0, N + 1); Array.Clear(s_rest, 0, N); Array.Clear(s_asked, 0, N); Array.Clear(s_out, 0, N); s_tick = 0; }
		internal static bool Busy(IntPtr car) { for (int i = 0; i < N; i++) if (s_out[i] != null && s_out[i].car == car) return true; return false; }

		// before every physics step, from AiWrecks.Step (Big Wrecks on, offline race, green or the first seconds of the yellow)
		internal static void Step(IntPtr b, IntPtr h, int level)
		{
			if (s_tick++ == 0) { s_dirt = AiMistakes.Dirt(); float mi = AiMistakes.Miles(); s_far = s_dirt && mi > 0f ? Math.Max(45f, Math.Min(150f, 0.07f * 1609f * mi)) : 150f; }      // Charlotte Dirt: half the field lost its head over a car a third of the way round
			IntPtr mine = Marshal.ReadIntPtr(h, 0x18), myCar = Marshal.ReadIntPtr(h, 0x48); s_any = false;
			for (int i = 0; i <= N; i++)
			{
				IntPtr ai = IntPtr.Zero, car = IntPtr.Zero;
				if (i == N) { if (Marshal.ReadByte(h, 0x58) == 0) car = myCar; }                        // yours, while you drive it on the track
				else
				{
					ai = Marshal.ReadIntPtr(b, AiMistakes.RVA_AI + i * 8);
					if (ai != IntPtr.Zero && ai != mine && AiMistakes.IsAi(b, ai) && Marshal.ReadInt32(ai, Eng.Num) == i && (uint)Marshal.ReadInt32(ai, Eng.Stage) < 2) car = Marshal.ReadIntPtr(ai, Eng.Car);
					if (car == myCar) car = IntPtr.Zero;
				}
				s_ai[i] = ai; s_car[i] = car;
				if (car == IntPtr.Zero) { s_bad[i] = 0f; if (i < N) s_out[i] = null; continue; }
				float v = PitRoad.F(car, V); bool sideways = v > 5f && Math.Abs(AiMistakes.Slip(car)) > (s_dirt ? 0.95f : 0.5f);
				s_bad[i] = sideways ? 8f : v > 25f && s_bad[i] < 7f ? 0f : Math.Max(0f, s_bad[i] - STEP);      // in trouble: sideways, and then slow
				if (s_bad[i] > 0f) s_any = true;
				if (i < N && s_rest[i] > 0f) s_rest[i] -= STEP;
			}
			int busy = 0;
			for (int i = 0; i < N; i++) if (s_out[i] != null) { if (s_out[i].car != s_car[i] || !Act(b, i, s_out[i])) End(i); else busy++; }
			if (!s_any) { Array.Clear(s_asked, 0, N); return; }
			if (s_tick % 3 == 0) for (int i = 0; i < N; i++) if (s_car[i] != IntPtr.Zero && s_out[i] == null && !s_asked[i] && s_rest[i] <= 0f && Look(b, i, level, busy)) busy++;
		}

		private static bool Look(IntPtr b, int i, int level, int busy)
		{
			IntPtr car = s_car[i], ai = s_ai[i]; float v = PitRoad.F(car, V);
			if (s_bad[i] > 0f || !(v > 25f) || Marshal.ReadByte(car, FULL) != 0 || AiDnf.IsOut(i) || AiRacing.Busy(car) || AiMistakes.Acting(car) || AiWrecks.Wrecking(car) || !(Math.Abs(AiMistakes.Slip(car)) < 0.15f)) return false;
			float best = s_dirt ? 1.6f : 2.4f, lat = 0f, far = 0f; int who = -1;
			for (int j = 0; j <= N; j++)
			{
				if (j == i || !(s_bad[j] > 0f) || DirtGone.Free(j) || s_car[j] == IntPtr.Zero) continue;
				float ahead, side; if (!AiMistakes.Offset(car, s_car[j], out ahead, out side) || ahead < 9f || ahead > s_far || Math.Abs(PitRoad.F(car, Eng.Y) - PitRoad.F(s_car[j], Eng.Y)) > 8f) continue;
				if (j < N) side = Right(ai, car) * (PitRoad.F(s_ai[j], BESIDE) - PitRoad.F(ai, BESIDE));      // round the bend: metres beside the middle, not the straight line
				float fx = PitRoad.F(car, Eng.FX), fz = PitRoad.F(car, Eng.FZ), l = (float)Math.Sqrt(fx * fx + fz * fz), closing = v - (PitRoad.F(s_car[j], VX) * fx + PitRoad.F(s_car[j], VZ) * fz) / l;
				if (closing < 7f || !(Math.Abs(side) < 9f)) continue;
				float t = (ahead - 5f) / closing; if (t < best) { best = t; who = j; lat = side; far = ahead; }
			}
			if (who < 0) return false;
			s_asked[i] = true; s_seen++;                                                                // once per wreck, whatever he does
			float late = AiMistakes.Pace(); if (busy >= (int)Math.Round(Most[level] * (0.5f + 0.5f * late)) || s_rnd.NextDouble() > Share[level] * (s_dirt ? 0.5f : 1f) * (0.7f + 0.3f * late)) return false;
			float hard = Math.Max(0.5f, Math.Min(2f, AiAnger.Hard(i))), a = 0.25f / hard, c = 0.3f, d = best > 0.6f ? 0.27f : 0f, e = best > 0.8f ? 0.18f * hard : 0f, r = (float)s_rnd.NextDouble() * (a + c + d + e);
			Out o = new Out { ai = ai, car = car, v0 = v, vMin = v, kind = r < a ? FREEZE : r < a + c ? LOCK : r < a + c + d ? SWERVE : GAP };
			o.wait = 0.1f + 0.25f * (float)s_rnd.NextDouble();                                           // the time it takes to see it
			float at = Right(ai, car) * PitRoad.F(ai, BESIDE), half = PitRoad.F(ai, HALF);                // his own place, to the right of the middle
			o.side = Math.Abs(lat) > 1f ? -Math.Sign(lat) : at > 0f ? -1 : 1; if (at * o.side > half - 1.5f) o.side = -o.side;      // away from it, not into the wall he is next to
			o.dir = s_rnd.NextDouble() < 0.5 ? -1f : 1f;
			if (o.kind == FREEZE) o.len = 0.9f + 0.6f * (float)s_rnd.NextDouble();
			else if (o.kind == LOCK) { o.len = 1f + 0.6f * (float)s_rnd.NextDouble(); o.target = (6f + 34f * (float)s_rnd.NextDouble() * Math.Min(1.3f, late)) / 57.3f; }
			else if (o.kind == SWERVE) { o.len = 0.5f + 0.3f * (float)s_rnd.NextDouble(); o.push = 3f + 2f * (float)s_rnd.NextDouble(); o.loses = s_rnd.NextDouble() < 0.4f * late; o.target = (35f + 45f * (float)s_rnd.NextDouble()) / 57.3f; }
			else { o.len = 1f + 0.5f * (float)s_rnd.NextDouble(); o.push = 1.8f; }
			s_out[i] = o; s_moves++;
			if (s_said++ < 60) Say("car " + i + " " + What[o.kind] + (o.kind == SWERVE ? (o.side > 0 ? " right" : " left") + (o.loses ? ", too much" : "") : "") + ", " + (who == N ? "you" : "car " + who) + " in trouble " + far.ToString("0") + " m ahead (" + best.ToString("0.0") + " s), " + (v * 2.25f).ToString("0") + " mph");
			return true;
		}

		// +1: the engine's metres beside the middle count to the right of this car
		internal static float Right(IntPtr ai, IntPtr car) { return PitRoad.F(ai, SIDE_X) * PitRoad.F(car, Eng.FZ) - PitRoad.F(ai, SIDE_Z) * PitRoad.F(car, Eng.FX) >= 0f ? 1f : -1f; }

		private static bool Act(IntPtr b, int i, Out o)
		{
			float v = PitRoad.F(o.car, V), slip = AiMistakes.Slip(o.car); o.vMin = Math.Min(o.vMin, v); o.slip = Math.Max(o.slip, Math.Abs(slip) * 57.3f);
			if (o.wait > 0f) { o.wait -= STEP; return true; }
			o.t += STEP;
			if (AiWrecks.Wrecking(o.car) || AiMistakes.Acting(o.car) || Marshal.ReadByte(o.car, FULL) != 0 || AiRacing.Busy(o.car) || !(v > 10f)) return false;      // hit: the wreck has him now
			float now = PitRoad.F(o.ai, TIME);
			if (o.kind == FREEZE)
			{
				if (now > 0f && (o.t < o.len - 0.9f || o.t <= STEP * 1.5f)) AiMistakes.Put(o.ai, CRASHED, now);      // the game keeps him off the pedals for 1 s after this
				Mind(o.ai, 0f, 0f); return o.t < o.len;
			}
			if (o.kind == LOCK)
			{
				o.grip |= AiMistakes.Grip(b, o.car, 0.5f); Speed(o.car, -5f * STEP);
				if (Math.Abs(slip) < o.target) Turn(o.car, o.dir, 0.25f + 2.5f * (o.target - Math.Abs(slip)), 0.05f);
				return o.t < o.len;
			}
			if (o.kind == GAP)
			{
				Mind(o.ai, 0.6f, 1f); Aside(o, 0.07f); if (v < o.v0 * 0.97f) Speed(o.car, 0.12f);
				return o.t < o.len;
			}
			if (o.phase == 0)
			{
				Mind(o.ai, 1f, 1f); Aside(o, 0.2f); if (Math.Abs(slip) < 0.16f) Turn(o.car, o.side, 0.35f, 0.05f);
				if (o.t < o.len) return true; if (!o.loses) return false; o.phase = 1; o.phaseAt = o.t;
			}
			AiMistakes.Grip(b, o.car, 0.45f); if (slip * -o.side >= o.target || o.t - o.phaseAt > 1.4f) return false;      // caught it with too much wheel: round the other way
			Turn(o.car, -o.side, 0.4f + 2f * Math.Min(1f, o.target - slip * -o.side), 0.08f); return true;
		}
		private static void End(int i)
		{
			Out o = s_out[i]; s_out[i] = null; s_rest[i] = REST; if (o.t <= 0f || s_said++ >= 60) return;
			Say("car " + i + " " + What[o.kind] + ": " + (AiWrecks.Wrecking(o.car) ? "is in it" : o.slip > 60f ? "spun" : o.slip > 15f ? "slid" : "got through") + " (sideways up to " + o.slip.ToString("0") + " degrees, " + (o.v0 * 2.25f).ToString("0") + " -> " + (o.vMin * 2.25f).ToString("0") + " mph, " + o.t.ToString("0.0") + " s" + (o.kind == LOCK && !o.grip ? ", grip NOT lowered" : "") + ")");
		}

		// how far he has made up his mind to go round what is in his own list
		private static void Mind(IntPtr ai, float least, float most)
		{
			int n = Marshal.ReadInt32(ai, COUNT); if (n <= 0 || n > Eng.Most) return;
			for (int k = 0; k < n; k++)
			{
				int e = LIST + k * SIZE; if (Marshal.ReadInt32(ai, e) == 0) continue; float m = PitRoad.F(ai, e + MIND);
				if (m >= 0f && m <= 1.01f && (m < least || m > most)) AiMistakes.Put(ai, e + MIND, Math.Max(least, Math.Min(most, m)));
			}
		}
		private static void Aside(Out o, float most)
		{
			float at = Right(o.ai, o.car) * PitRoad.F(o.ai, BESIDE); if (at * o.side > PitRoad.F(o.ai, HALF) - 0.8f) return;      // the edge of the track
			float fx = PitRoad.F(o.car, Eng.FX), fz = PitRoad.F(o.car, Eng.FZ), l = (float)Math.Sqrt(fx * fx + fz * fz); if (!(l > 0.5f)) return;
			float nx = o.side * fz / l, nz = -o.side * fx / l, vx = PitRoad.F(o.car, VX), vz = PitRoad.F(o.car, VZ), push = Math.Min(most, o.push - (vx * nx + vz * nz)); if (!(push > 0f)) return;
			AiMistakes.Put(o.car, VX, vx + nx * push); AiMistakes.Put(o.car, VZ, vz + nz * push); Dirty(o.car, AiMistakes.DIRTY_VEL);
		}
		private static void Speed(IntPtr car, float more)
		{
			float vx = PitRoad.F(car, VX), vz = PitRoad.F(car, VZ), l = (float)Math.Sqrt(vx * vx + vz * vz); if (!(l > 12f)) return;
			AiMistakes.Put(car, VX, vx + vx / l * more); AiMistakes.Put(car, VZ, vz + vz / l * more); Dirty(car, AiMistakes.DIRTY_VEL);
		}
		// turns the car towards dir (+ = right) at up to rate rad/s, by step at a time
		internal static void Turn(IntPtr car, float dir, float rate, float step)
		{
			float w = PitRoad.F(car, SPIN) * dir; if (!(w < rate)) return;
			AiMistakes.Put(car, SPIN, dir * Math.Min(rate, w + step)); Dirty(car, DIRTY_SPIN);
		}
		private static void Dirty(IntPtr car, int bit) { Marshal.WriteInt32(car, AiMistakes.DIRTY, Marshal.ReadInt32(car, AiMistakes.DIRTY) | bit); }
	}
}
