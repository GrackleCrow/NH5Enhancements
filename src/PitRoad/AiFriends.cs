// NH5 Enhancements - part of AI Retaliation (2026-12-26, tester).
// The better a friend of yours, from +10 (Friendly) on. 1.5-test55: in the first race with it nobody pushed or moved over (friends at +20 to +50, runs mostly in the corners): asked sooner, and what came of it is counted in the log:
//   PUSH  he is behind you in line on a straight -> closes up and pushes, on the throttle only
//   YIELD you come up behind him with a run      -> he moves over to the side that has room and lets you go
//   ROOM  door to door                           -> he gives you more of it
//   CARE  you slow down in front of him          -> he lifts before he hits you
// The other way: a rival blocks and leaves no room (AiDefend), pays back (AiAnger.Try) and is up to three times as likely to use a hard move on you (AiRacing.Pick); a driver likes you for pushing him and for letting him by (AiFavors).
// Engine, AI object: +0xee4 metres beside the middle of the track, +0xee0 how far out he may go, +0xfc / +0x100 the same after the cars beside him, all along one axis.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace H5PitRoad
{
	internal static class AiFriends
	{
		private static int HATED { get { return Eng.Hated; } }
		private const int NONE = 0, PUSH = 1, YIELD = 2, ROOM = 3, CARE = 4;
		private const float FROM = 0.1f, STEP = 1f / 60f, LENGTH = 5.2f, FAST = 45f, CLEAR = 2.8f;
		private static readonly string[] Names = { "", "pushed you", "moved over for you", "gave you room", "lifted for you" };
		private sealed class Pal { public IntPtr ai, car, me; public int num, my, mode, old, side, pos; public bool set; public float room, warm, t, touch, moved, v0, top; }
		private static readonly Pal[] s_on = new Pal[AiMistakes.MAX_AI];
		private static readonly float[] s_noPush = new float[AiMistakes.MAX_AI], s_noYield = new float[AiMistakes.MAX_AI];      // not before this time
		private static readonly Random s_rnd = new Random();
		private static float s_now, s_report; private static int s_said;
		private static int s_runs, s_noRoom, s_noWill, s_moves, s_lines, s_blocked, s_pushNo, s_pushes;      // how often it could have happened, and why not
		private static readonly float[] s_runAt = new float[AiMistakes.MAX_AI], s_lineAt = new float[AiMistakes.MAX_AI], s_roomAt = new float[AiMistakes.MAX_AI];

		// the cars are gone or built again: nothing is written
		internal static void Clear() { Array.Clear(s_on, 0, s_on.Length); }
		internal static void New() { s_said = 0; s_report = 0f; s_runs = s_noRoom = s_noWill = s_moves = s_lines = s_blocked = s_pushNo = s_pushes = 0; for (int i = 0; i < s_runAt.Length; i++) s_runAt[i] = s_lineAt[i] = s_roomAt[i] = -99f; Array.Clear(s_noPush, 0, s_noPush.Length); Array.Clear(s_noYield, 0, s_noYield.Length); s_now = 0f; }
		internal static void Off(IntPtr b) { for (int i = 0; i < s_on.Length; i++) Drop(b, i); }
		internal static bool Pushes(int num) { return num >= 0 && num < s_on.Length && s_on[num] != null && s_on[num].mode == PUSH; }
		internal static bool Active(int num) { return num >= 0 && num < s_on.Length && s_on[num] != null; }

		// also called before another move takes over his "hated car"
		internal static void Drop(IntPtr b, int num)
		{
			Pal p = num >= 0 && num < s_on.Length ? s_on[num] : null;
			if (p == null) return;
			s_on[num] = null;
			bool same = Same(b, p);
			if (same) Hate(p, false);
			if (p.mode == PUSH) s_noPush[num] = s_now + (p.touch > 0.3f ? 8f : 3f);
			if (p.mode == YIELD) s_noYield[num] = s_now + 5f;
			if ((p.mode == PUSH ? p.touch > 0.3f : p.mode == CARE ? p.t > 0.3f : p.moved > 0.5f) && s_said++ < 100)
				Entrypoint.Log("AI friends: car " + num + " (+" + (p.warm * p.warm * 100f).ToString("0") + ") " + Names[p.mode] + ": " + p.t.ToString("0.0") + " s"
					+ (p.mode == PUSH ? ", " + p.touch.ToString("0.0") + " s in contact, you " + (p.v0 * 2.25f).ToString("0") + " -> " + (PitRoad.F(p.me, Eng.V) * 2.25f).ToString("0") + " mph" : p.mode == CARE ? "" : ", " + p.moved.ToString("0.0") + " m")
					+ (same ? ", " + PitRoad.F(p.ai, Eng.Beside).ToString("0.0") + " m from the middle of " + PitRoad.F(p.ai, Eng.Half).ToString("0.0") + ", P" + p.pos + " -> P" + AiRacing.Position(p.ai) : ""));
		}

		private static bool Same(IntPtr b, Pal p) { return b != IntPtr.Zero && Marshal.ReadIntPtr(b, AiMistakes.RVA_AI + p.num * 8) == p.ai && AiMistakes.IsAi(b, p.ai) && Marshal.ReadIntPtr(p.ai, Eng.Car) == p.car; }

		// the engine does not brake for its "hated car": only while he pushes
		private static void Hate(Pal p, bool on)
		{
			if (on == p.set) return;
			if (on) { p.old = Marshal.ReadInt32(p.ai, HATED); Marshal.WriteInt32(p.ai, HATED, p.my); }
			else if (Marshal.ReadInt32(p.ai, HATED) == p.my) Marshal.WriteInt32(p.ai, HATED, p.old);
			p.set = on;
		}

		// every physics step; look = ten times a second; settled = green for some seconds
		internal static void Step(IntPtr b, IntPtr h, bool green, bool settled, bool look)
		{
			s_now += STEP;
			if (!green || H5Horsepower.Horsepower.Retaliation <= 0) { Off(b); return; }
			IntPtr me = Marshal.ReadIntPtr(h, 0x48);
			bool there = me != IntPtr.Zero && Marshal.ReadByte(h, 0x58) == 0 && !AiRacing.Busy(me) && !AiMistakes.Acting(me);
			for (int i = 0; i < s_on.Length; i++)
			{
				Pal p = s_on[i];
				if (p == null) continue;
				if (!Same(b, p)) { s_on[i] = null; continue; }
				if (!there || p.me != me || !AiMistakes.Runs(b, i, p.car) || AiRacing.Busy(p.car) || AiMistakes.Acting(p.car)) { Drop(b, i); continue; }
				p.t += STEP;
			}
			if (look && there) Look(b, h, me, settled);
			if (s_now - s_report > 60f)
			{
				s_report = s_now;
				if (s_runs + s_lines > 0) Entrypoint.Log("AI friends so far: you had " + s_runs + " runs on a friendly driver: moved over " + s_moves + ", no room " + s_noRoom + ", did not want to " + s_noWill
					+ "; behind you in line on a straight " + s_lines + " times: pushed " + s_pushes + ", a car ahead of you " + s_blocked + ", did not want to " + s_pushNo);
			}
			foreach (Pal p in s_on) if (p != null) Act(p);
		}

		private static void Look(IntPtr b, IntPtr h, IntPtr me, bool settled)
		{
			int ais; List<AiRacing.Racer> all = AiRacing.Racers(b, h, out ais);
			if (ais >= all.Count) { Off(b); return; }                                          // you do not race now
			int my = all[ais].num, sign = AiAnger.Side(); float mv = PitRoad.F(me, Eng.V), mslip = Math.Abs(AiMistakes.Slip(me));
			bool blocked = false;                                                              // a car close ahead of you: nobody pushes you into it
			for (int j = 0; j < ais; j++) { float a1, l1; if (AiMistakes.Offset(me, all[j].car, out a1, out l1) && a1 > 0f && a1 < LENGTH + 8f && Math.Abs(l1) < 1.8f) blocked = true; }
			for (int i = 0; i < ais; i++)
			{
				AiRacing.Racer a = all[i];
				if (a.num < 0 || a.num >= s_on.Length) continue;
				Pal p = s_on[a.num];
				float warm = (float)Math.Sqrt(AiAnger.Friend(a.num)), v = PitRoad.F(a.car, Eng.V), ahead = 0f, lat = 0f;
				int mode = NONE, side = p == null ? 0 : p.side;
				if (warm * warm >= FROM && !AiDefend.Active(a.num) && !AiRacing.Busy(a.car) && !AiMistakes.Acting(a.car) && v >= 22f && v < 150f && mv >= 22f && mslip < 0.15f && Math.Abs(AiMistakes.Slip(a.car)) < 0.1f
					&& AiMistakes.Offset(a.car, me, out ahead, out lat) && Math.Abs(ahead) < 35f && Math.Abs(lat) < 5.5f && Math.Abs(PitRoad.F(a.car, Eng.Y) - PitRoad.F(me, Eng.Y)) < 2.5f)
				{
					float away = Math.Abs(lat), closing = mv - v, room = -ahead - LENGTH; int was = p == null ? NONE : p.mode;
					if (ahead > LENGTH - 0.4f && away < 1.8f && -closing > 2f && ahead - LENGTH < 1.5f + closing * closing / 8f) mode = CARE;
					else if (AiAnger.GreenFor > 4f && (was == PUSH ? p.t < 6f + 8f * warm : s_now >= s_noPush[a.num]) && InLine(a, ahead, away, mv, v, closing, warm) && !Count(blocked, ref s_blocked, a.num)) mode = PUSH;
					else if (settled && sign != 0 && was == YIELD && p.t < 6f && ahead < 3f && closing > -1f) mode = YIELD;
					else if (settled && sign != 0 && s_now >= s_noYield[a.num] && ahead < 0f && closing > 0.7f && closing < 12f && away < 2.6f && room > 1f + closing * 0.6f && room < Math.Max(12f, closing * 5f))
					{ mode = YIELD; if (s_now - s_runAt[a.num] > 5f) { s_runs++; s_runAt[a.num] = s_now; } }
					else if (settled && sign != 0 && Math.Abs(ahead) < LENGTH && away > 1.9f && away < CLEAR) mode = ROOM;
					if (mode != was && (mode == PUSH || mode == YIELD) && s_rnd.NextDouble() > (mode == PUSH ? 0.15f : 0.35f) + 0.85f * warm)      // not this time
					{ if (mode == PUSH) { s_noPush[a.num] = s_now + 10f; s_pushNo++; } else { s_noYield[a.num] = s_now + 8f; s_noWill++; } mode = NONE; }
					if (mode == ROOM) side = lat > 0f ? -1 : 1;
					else if (mode == YIELD && was != YIELD)
					{
						// away from you when you are half out already, else to the side with more room; only where there is enough of it
						float l = Free(a, all, -1, sign), r = Free(a, all, 1, sign), need = CLEAR - 0.2f;
						side = away > 0.7f ? (lat > 0f ? -1 : 1) : r > l ? 1 : -1;
						if ((side > 0 ? r : l) < need - (away > 0.7f ? away : 0f)) { mode = NONE; if (s_now - s_roomAt[a.num] > 5f) { s_noRoom++; s_roomAt[a.num] = s_now; } }
					}
				}
				if (p != null && (mode != p.mode || p.ai != a.ai || p.car != a.car)) { Drop(b, a.num); p = null; }
				if (mode == NONE) continue;
				if (p == null && mode == PUSH) s_pushes++; else if (p == null && mode == YIELD) s_moves++;
				if (p == null) s_on[a.num] = p = new Pal { ai = a.ai, car = a.car, num = a.num, me = me, my = my, mode = mode, pos = a.pos, v0 = mv };
				p.warm = warm; p.side = side;
				p.room = mode == CARE ? 0f : mode == PUSH ? (sign == 0 ? 0f : Free(a, all, lat > 0f ? 1 : -1, sign)) : Free(a, all, side, sign);      // as it is now; the step counts it down
			}
			for (int n = 0; n < s_on.Length; n++)
			{
				if (s_on[n] == null) continue;
				bool found = false;
				for (int i = 0; i < ais; i++) if (all[i].num == n) { found = true; break; }
				if (!found) Drop(b, n);
			}
		}

		// he is behind you in line on a straight; counted once in 5 s
		private static bool InLine(AiRacing.Racer a, float ahead, float away, float mv, float v, float closing, float warm)
		{
			if (!(ahead > LENGTH - 0.6f && ahead < LENGTH + 6f + 14f * warm && away < 1.7f && mv > FAST && v > FAST && Math.Abs(closing) < 3f && v * Math.Abs(PitRoad.F(a.car, Eng.Spin)) < 7f)) return false;
			if (s_now - s_lineAt[a.num] > 5f) { s_lines++; s_fresh = true; } else s_fresh = false;
			s_lineAt[a.num] = s_now;
			return true;
		}
		private static bool s_fresh;
		private static bool Count(bool yes, ref int n, int num) { if (yes && s_fresh) n++; return yes; }

		// metres he can move over to that side (1 = where Offset's lat grows): 0 with a car there or coming up there
		private static float Free(AiRacing.Racer a, List<AiRacing.Racer> all, int side, int sign)
		{
			float at = PitRoad.F(a.ai, Eng.Beside), most = PitRoad.F(a.ai, Eng.Half);
			if (!(most > 1f && most < 60f) || !(Math.Abs(at) < 80f)) return 0f;
			float room = most - 0.4f - at * side * sign;
			foreach (AiRacing.Racer o in all)
			{
				float ahead, lat;
				if (o.car == a.car || o.ai == IntPtr.Zero || !AiMistakes.Offset(a.car, o.car, out ahead, out lat) || !(ahead > -14f && ahead < 16f) || lat * side <= 0f) continue;
				float slower = PitRoad.F(a.car, Eng.V) - PitRoad.F(o.car, Eng.V);                  // farther away only when they come together
				if (ahead > 9f && slower < 0f || ahead < -9f && slower > 0.3f) continue;
				room = Math.Min(room, Math.Abs(lat) - 2.4f);
			}
			return Math.Max(0f, room);
		}

		private static void Act(Pal p)
		{
			float ahead, lat, v = PitRoad.F(p.car, Eng.V), mv = PitRoad.F(p.me, Eng.V), g8 = v * Math.Abs(PitRoad.F(p.car, Eng.Spin));
			float fx = PitRoad.F(p.car, Eng.FX), fz = PitRoad.F(p.car, Eng.FZ), l = (float)Math.Sqrt(fx * fx + fz * fz);
			if (!(l > 0.5f) || !(v >= 22f && v < 150f) || !AiMistakes.Offset(p.car, p.me, out ahead, out lat) || !(Math.Abs(AiMistakes.Slip(p.car)) < 0.1f) || !(Math.Abs(AiMistakes.Slip(p.me)) < 0.2f)) { Hate(p, false); return; }
			float away = Math.Abs(lat), over = 0f, power = 0f; int side = p.side;
			if (p.mode == PUSH)
			{
				float gap = ahead - LENGTH, closing = v - mv;
				p.top = Math.Max(p.top - 0.3f * STEP, mv);                                           // you slow down: no push any more
				bool can = mv > p.top - 0.5f && PitRoad.F(p.ai, Eng.Gas) > 0.6f && PitRoad.F(p.ai, Eng.Brake) < 0.05f && g8 < 7f && v < 110f && closing < 1.8f && closing > -3f && away < 1.7f && mv > FAST - 5f && Math.Abs(AiMistakes.Slip(p.me)) < 0.06f;
				Hate(p, can && gap < 6f && away < 0.8f);
				if (!can) return;
				if (gap < 0.3f) { if (away < 0.8f && closing < 0.5f) { power = (0.5f + 0.7f * p.warm) * STEP; if (gap < 0.12f) p.touch += STEP; } }
				else power = Math.Min(1.2f * STEP, Math.Min(0.4f + 0.8f * p.warm, 0.35f + 0.4f * gap) - closing);
				if (gap < 1f && away >= 0.8f) power = 0f;                                          // on the corner of the bumper he would turn you
				side = Math.Sign(lat);
				if (away > 0.3f && p.room > 0.3f) over = Math.Min(0.02f, Math.Min(0.6f, away - 0.2f) - Drift(p, side, fx, fz, l));
			}
			else if (p.mode == CARE) { if (v - mv > 1f) power = -5f * STEP; }
			else
			{
				float left = CLEAR - (lat * side > 0f ? -away : away);                              // metres until you have room beside him
				float drift = Drift(p, side, fx, fz, l), most = p.mode == ROOM ? 0.5f : (0.7f + 1f * p.warm) * (v > 75f ? 0.7f : 1f);
				if (g8 < 16f || g8 < 28f && Math.Abs(AiMistakes.Slip(p.car)) < 0.05f)
				{
					if (g8 > 16f) most *= 0.6f;                                                     // cornering: gently
					// slower the less room is left; also brakes the move once he is there. Only his own move, never faster than he does it
					float want = Math.Max(0f, Math.Min(most, Math.Min(left + 0.1f, p.room * 0.8f))), step = p.mode == ROOM || g8 > 16f ? 0.02f : 0.04f;
					over = left > 0f && want > drift ? Math.Min(step, want - drift) : p.moved > 0.2f && drift > want + 0.1f && drift < 2.5f ? -Math.Min(step, drift - want) : 0f;
					if (left > 0f && drift > 0f) p.moved += drift * STEP;
				}
				p.room -= Math.Max(0f, drift) * STEP;
				if (p.mode == YIELD && away > 2f && ahead < 2f) power = -0.5f * p.warm * STEP;        // and does not race you for it
			}
			if (float.IsNaN(over) || p.mode == PUSH && !(over > 0f)) over = 0f;
			if (p.mode == PUSH && !(power > 0f) || float.IsNaN(power)) power = 0f;
			if (over == 0f && power == 0f) return;
			float nx = side * fz / l, nz = -side * fx / l;
			for (int i = 0; i < 3; i++) AiMistakes.Put(p.car, Eng.VX + i * 4, PitRoad.F(p.car, Eng.VX + i * 4) + PitRoad.F(p.car, Eng.FX + i * 4) * power + (i == 0 ? nx * over : i == 2 ? nz * over : 0f));
			Marshal.WriteInt32(p.car, AiMistakes.DIRTY, Marshal.ReadInt32(p.car, AiMistakes.DIRTY) | AiMistakes.DIRTY_VEL);
		}

		// how fast he moves to that side compared to you, m/s: the corner itself does not count
		private static float Drift(Pal p, int side, float fx, float fz, float l)
		{
			return ((PitRoad.F(p.car, Eng.VX) - PitRoad.F(p.me, Eng.VX)) * fz - (PitRoad.F(p.car, Eng.VZ) - PitRoad.F(p.me, Eng.VZ)) * fx) * side / l;
		}
	}
}
