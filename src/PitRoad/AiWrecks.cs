// Big Wrecks: AI cars that are hit hard do not catch themselves at once.
// 2026-12-27, a mod tester; tester.
// What the game does (physimpl.dll): a hit over crash_force (7000 N s) is stamped in the AI (+0xb14); for crash_aftershock (1 s) the AI is off the pedals (0x1800095e0), then it drives on with
// full grip. Cars slide off each other: friction 0.1 (0.3 on dirt), the wall has 0.7.
// Here, for an AI car that takes a hard hit: the stamp is renewed (longer off the pedals), its grip is lowered with the lever of AiMistakes (+0x1530), and some hits that turned the car
// go on turning it until it is around. Whoever runs into it is hit hard as well, that is how a wreck grows. A straight push (draft, restart) turns nobody and is left alone below STRAIGHT.
// More friction between the cars: Harmony on CarCollisionSetupData, read when a track loads. Your own car's physics and controls are not touched, but that friction counts for it too.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using HarmonyLib;
using MGI;
using MGI.CarManager;
using UnityEngine;

namespace H5PitRoad
{
	internal static class AiWrecks
	{
		public static readonly string[] Labels = { "Off", "Some", "A Lot" };
		public static readonly string[] Keys = { "off", "some", "lot" };
		private const int N = AiMistakes.MAX_AI, DIRTY_SPIN = 4;
		private static int TIME { get { return Eng.Time; } } private static int CRASHED { get { return Eng.Crashed; } } private static int SPIN { get { return Eng.Spin; } } private static int V { get { return Eng.V; } }
		private static readonly float[] Least = { 0f, 3500f, 2500f }, Friction = { 0f, 0.2f, 0.35f }; private static readonly int[] Most = { 0, 8, 20 };      // N s / between cars / cars out of hand at a time
		private const float STEP = 1f / 60f, STRAIGHT = 7000f, TURNED = 0.12f, AFTER = 5f;      // a hit that turns the car less than TURNED (rad/s) has to be this hard / seconds it goes on under the yellow

		// 2026-12-29, the tester's Lime Rock race: 23 of 27 yellows began with a light touch (half of them under 5.5 kN s, 57-104 mph) in the braking zone after a restart. On a road course cars lean on each
		// other in every slow corner: only a real hit counts there, and it turns a car around half as often; less extra friction between the cars too (agy).
		private const float ROAD = 6000f;
		internal static bool Road()
		{
			MGIOptionsHub g = MGIOptionsHub.GetGlobal(); IEventInfo e = g == null ? null : g.GetEventInfo();
			return e != null && e.track != null && ((int)e.track.trackType & 3) == 3;
		}

		private sealed class Out { public IntPtr ai, car; public float t, stun, slide, share, rate, target, dir, slip, v0, vMin; public bool spin, turning; }
		private struct Hit { public IntPtr car; public int by; public float f, w0, turn, wait; }
		private static readonly Out[] s_out = new Out[N]; private static readonly Hit[] s_hit = new Hit[N]; private static readonly float[] s_w = new float[N], s_rest = new float[N]; private static readonly bool[] s_in = new bool[N];      // s_in = counted in this wreck
		private static readonly System.Random s_rnd = new System.Random();
		private static readonly bool[] s_turned = new bool[N]; private static bool s_hooked, s_on; private static int s_errors, s_bad, s_said, s_chain, s_spun; private static float s_yellow, s_last;
		private static void Say(string what) { Entrypoint.Log("big wrecks: " + what); }

		internal static void Install(Harmony h)
		{
			System.Reflection.MethodInfo m = AccessTools.Method(AccessTools.TypeByName("CarCollisionSetupData"), "make_car_material_for_intercar_collisions");
			if (m == null) { Say("friction between cars not found"); return; }
			h.Patch(m, new HarmonyMethod(typeof(AiWrecks), "BeforeMaterial"), null);
		}
		private static void BeforeMaterial(ref float frict)
		{
			try
			{
				int level = H5Horsepower.Horsepower.BigWrecks; if (level <= 0 || MGIOptionsHub.IsMultiplayer()) return;
				float was = frict; frict = Math.Max(frict, Road() ? Math.Min(0.15f, Friction[level]) : Friction[level]); Say("friction between cars " + was.ToString("0.00") + " -> " + frict.ToString("0.00"));
			}
			catch (Exception ex) { Say("friction: " + ex.Message); }
		}

		// a new race, or the game builds the field again after a caution
		internal static void Clear() { if (!s_on) return; s_on = false; AiPanic.Clear(); s_chain = s_spun = s_said = 0; s_yellow = s_last = 0f; Array.Clear(s_in, 0, N); Array.Clear(s_turned, 0, N); for (int i = 0; i < N; i++) { s_out[i] = null; s_hit[i] = new Hit(); s_w[i] = float.NaN; s_rest[i] = 0f; } }      // NaN = not seen in the step before: such a hit has no turn
		internal static int InWreck { get { return s_on ? s_chain : 0; } }
		internal static bool Wrecking(IntPtr car) { if (s_on) for (int i = 0; i < N; i++) if ((s_out[i] != null && s_out[i].car == car) || (s_hit[i].f > 0f && s_hit[i].car == car)) return true; return false; }

		// before every physics step of an offline race
		internal static void Step(IntPtr b, IntPtr h, bool green, bool settled)
		{
			int level = H5Horsepower.Horsepower.BigWrecks;
			if (level <= 0 || s_errors > 3) { if (s_on) Clear(); return; }
			try
			{
				if (!s_hooked) Hook();
				if (settled) { if (s_yellow > 0f) Clear(); s_on = true; s_yellow = 0f; }
				if (!s_on) return;
				if (!green && (s_yellow += STEP) > AFTER) { Total("caution"); Clear(); return; }      // what has begun goes on for a moment under the yellow
				Run(b, h, level); AiPanic.Step(b, h, level);
			}
			catch (Exception ex) { s_errors++; Clear(); Say("step failed" + (s_errors > 3 ? " (part is off now)" : "") + ": " + ex); }
		}

		private static void Run(IntPtr b, IntPtr h, int level)
		{
			IntPtr mine = Marshal.ReadIntPtr(h, 0x18), myCar = Marshal.ReadIntPtr(h, 0x48); int busy = 0;
			for (int i = 0; i < N; i++) if (s_out[i] != null) busy++;
			if (busy == 0 && (s_last += STEP) > 4f) Total("over");
			for (int i = 0; i < N; i++)
			{
				IntPtr ai = Marshal.ReadIntPtr(b, AiMistakes.RVA_AI + i * 8);
				if (ai == IntPtr.Zero || ai == mine || !AiMistakes.IsAi(b, ai) || Marshal.ReadInt32(ai, Eng.Num) != i) { s_out[i] = null; s_hit[i].f = 0f; s_w[i] = float.NaN; continue; }
				IntPtr car = Marshal.ReadIntPtr(ai, Eng.Car);
				if (car == IntPtr.Zero || car == myCar || (uint)Marshal.ReadInt32(ai, Eng.Stage) >= 2) { s_out[i] = null; s_hit[i].f = 0f; s_w[i] = float.NaN; continue; }
				s_hit[i].car = car; float w = PitRoad.F(car, SPIN); s_rest[i] = Math.Max(0f, s_rest[i] - STEP);
				if (s_hit[i].f > 0f)      // the turn rate shows what the hit did, a few steps later
				{
					float d = w - s_hit[i].w0; if (Math.Abs(d) > Math.Abs(s_hit[i].turn)) s_hit[i].turn = d;
					if ((s_hit[i].wait -= STEP) <= 0f) { Hit q = s_hit[i]; s_hit[i].f = 0f; if (Begin(i, ai, car, q, level, busy)) busy++; }
				}
				s_w[i] = w;
				Out o = s_out[i]; if (o == null) continue;
				if (o.car != car || o.ai != ai) { s_out[i] = null; continue; }
				if (!Act(b, o)) End(i, o);
			}
		}

		// 2026-12-30 tester, 500 % power and 5x draft, "still wrecks": at 300 mph cars that race side by side touch with 2.5 to 4 kN s all the time, and every one of those counted as a hit that turns a car around. Above the
		// speeds of the real thing (205 mph) a hit has to be harder by the square of the speed; below nothing changes. No limit on how many cars a wreck takes in.
		private const float REAL = 91.6f;
		internal static float Ease(float v) { return v > REAL ? REAL * REAL / (v * v) : 1f; }
		private static bool Begin(int i, IntPtr ai, IntPtr car, Hit q, int level, int busy)
		{
			// 2026-12-27 tester: the same curve, 0.4 at the start, 1 half way, 1.6 at the end
			float late = AiMistakes.Pace(), longer = 0.667f + late / 3f; int most = (int)Math.Round(Most[level] * late);
			float v = PitRoad.F(car, V), ease = Ease(v), turn = Math.Abs(q.turn); Out old = s_out[i];
			if (!(v > 25f) || q.f * ease < Math.Min(q.f, Least[level]) || (turn < TURNED && q.f < STRAIGHT) || (old != null && old.spin) || (old == null && (busy >= most || s_rest[i] > 0f))) return false;
			bool road = Road(), clay = ClayCup.On; if (clay) most = (most + 1) / 2;
			float hard = Math.Min(3f, (q.f / 8000f + turn / 0.6f) * ease), luck = level == 1 ? (hard - 0.8f) * 0.4f : (hard - 0.6f) * 0.6f;      // 2026-12-27, first race at Talladega: nearly every touch of 2.6 to 3.7 kN s turned a car around
			bool spin = turn >= TURNED && s_rnd.NextDouble() < luck * late * (road ? 0.5f : clay ? ClayCup.SPINS : 1f);
			if (old != null && !spin) return false;                                                 // unsettled already: only a spin is more
			Out o = new Out { ai = ai, car = car, spin = spin, turning = spin, dir = Math.Sign(q.turn), v0 = v, vMin = v };
			o.slide = (spin ? 1.5f + 0.5f * hard : 0.5f + 0.4f * hard) * longer; o.stun = Math.Min(3f, (spin ? 1f + 0.7f * hard : 0.3f + 0.4f * hard) * longer); o.share = spin ? 0.35f : 0.6f;
			o.rate = 1.1f + 0.5f * hard; o.target = (55f + 60f * (float)s_rnd.NextDouble()) / 57.3f;
			s_out[i] = o; if (!s_in[i]) { s_in[i] = true; s_chain++; } if (spin && !s_turned[i]) { s_turned[i] = true; s_spun++; } s_last = 0f;
			if (s_said++ < 60) Say("car " + i + " hit by " + (q.by < 0 ? "the wall" : "car " + q.by) + ", " + (q.f / 1000f).ToString("0.0") + " kN s, turn rate " + q.turn.ToString("+0.00;-0.00") + ", " + (v * 2.25f).ToString("0") + " mph: " + (spin ? "comes around" : "unsettled") + " (" + s_chain + " in this wreck, x " + late.ToString("0.00") + " for this point of the race)");
			return old == null;
		}

		private static bool Act(IntPtr b, Out o)
		{
			o.t += STEP; float v = PitRoad.F(o.car, V), slip = AiMistakes.Slip(o.car); o.vMin = Math.Min(o.vMin, v); o.slip = Math.Max(o.slip, Math.Abs(slip) * 57.3f);
			if (o.t > Math.Max(o.slide, o.stun) || !(v > 8f)) return false;
			if (o.t < o.stun) { float now = PitRoad.F(o.ai, TIME); if (now > 0f) AiMistakes.Put(o.ai, CRASHED, now); }      // still off the pedals
			if (o.t < o.slide) AiMistakes.Grip(b, o.car, o.share);
			if (o.turning)
			{
				float w = PitRoad.F(o.car, SPIN) * o.dir; if (slip * o.dir >= o.target || o.t > 1.8f || v < 12f) { o.turning = false; return true; }
				if (w < o.rate) { AiMistakes.Put(o.car, SPIN, o.dir * Math.Min(o.rate, w + 0.06f)); Marshal.WriteInt32(o.car, AiMistakes.DIRTY, Marshal.ReadInt32(o.car, AiMistakes.DIRTY) | DIRTY_SPIN); }
			}
			return true;
		}
		private static void End(int i, Out o)
		{
			s_out[i] = null; s_rest[i] = 4f; s_last = 0f;
			if (s_said++ < 60) Say("car " + i + (o.slip > 60f ? " spun" : o.slip > 12f ? " slid" : " held it") + " (sideways up to " + o.slip.ToString("0") + " degrees, " + (o.v0 * 2.25f).ToString("0") + " -> " + (o.vMin * 2.25f).ToString("0") + " mph, " + o.t.ToString("0.0") + " s)");
		}
		private static void Total(string why) { if (s_chain > 1) Say("wreck of " + s_chain + " AI cars, " + s_spun + " turned around (" + why + ")"); s_chain = s_spun = 0; s_last = 0f; Array.Clear(s_in, 0, N); Array.Clear(s_turned, 0, N); }

		private static void Hook()
		{
			s_hooked = true; System.Reflection.MethodInfo m = AccessTools.Method(typeof(CarCollisionNotifier), "OnCollisionEnter");
			if (m == null) { Say("contact reports not found: does nothing"); return; }
			new Harmony("h5.bigwrecks").Patch(m, null, new HarmonyMethod(typeof(AiWrecks), "AfterContact"));
		}
		// Unity's contact report of every car, main thread
		private static void AfterContact(CarCollisionNotifier __instance, Collision __0)
		{
			if (!s_on || s_bad > 3) return;
			try
			{
				float f = __0.impulse.magnitude; int level = H5Horsepower.Horsepower.BigWrecks; if (level <= 0 || !(f >= Least[level]) || (f < ROAD && Road()) || (f < ClayCup.HIT && ClayCup.On)) return;
				int i = __instance.GetCarIndex(); if (i < 0 || i >= N || s_hit[i].f >= f) return;
				GameObject go = __0.gameObject; CarCollisionNotifier o = go == null ? null : go.GetComponent<CarCollisionNotifier>();
				if (o == null) { ContactPoint[] p = __0.contacts; if (p == null || p.Length == 0 || Math.Abs(p[0].normal.y) > 0.7f || f < STRAIGHT) return; }      // the ground, or a scrape along the wall
				if (s_hit[i].f <= 0f) { s_hit[i].w0 = s_w[i]; s_hit[i].turn = 0f; }
				s_hit[i].wait = 0.05f; s_hit[i].f = f; s_hit[i].by = o == null ? -1 : o.GetCarIndex();
			}
			catch (Exception ex) { s_bad++; Say("contact report failed: " + ex.Message); }
		}
	}
}
