// NH5 Enhancements - setting AI Retaliation: stuck behind a slow car (2026-12-26, tester).
//
// Ten times a second under green: a driver who sits close behind another car for more than FREE seconds gets angry with the car that holds him up, when that one is a lap down on him or much slower
// than he is. In a line the first lapped car is to blame, else the car at the head of it, not the one that is stuck there itself.
// A lap down: every car has the engine's lap number (AI object +0xf08 -> +0; yours: the same object, pit info +0x40). A car right in front of you crosses the line before you, so a lower number there
// is a lap less, wherever on the track they are.
// Much slower: lap times against the middle of the field, so tire wear and the track do not matter. Only laps that were green from line to line count.
// Waiting alone takes a driver to 90% of what he can take. From there one touch is enough.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace H5PitRoad
{
	internal static class AiSlow
	{
		private const int N = 64;
		private const float DT = 0.1f, FREE = 4f, EVERY = 3f, AFTERGREEN = 20f;           // s
		private const float SLOWER = 0.025f, MARGIN = 0.15f;                               // much slower: 2.5% and 0.15 s a lap
		private const float LAPPED = 0.018f, SLOW = 0.012f, MOST = 0.035f, FULL = 0.9f;    // anger a second (a driver takes some 0.6 .. 2.5 on Medium) / share of it that waiting can do
		private static readonly int[] s_lap = new int[N], s_by = new int[N], s_count = new int[N];
		private static readonly float[] s_start = new float[N], s_last = new float[N], s_own = new float[N], s_wait = new float[N], s_sum = new float[N], s_total = new float[N], s_first = new float[N], s_stuckIn = new float[N];
		private static readonly bool[] s_held = new bool[N], s_odd = new bool[N]; private static readonly string[] s_why = new string[N];
		private static readonly int[] s_front = new int[N]; private static readonly List<float> s_times = new List<float>();
		private static float s_mid; private static int s_said;

		internal static void New() { for (int i = 0; i < N; i++) s_own[i] = 1f; s_said = 0; Clear(); }
		// caution, or the cars are built again: this lap does not count, nobody is stuck. New tires and repairs: the lap times start again too
		internal static void Clear() { for (int i = 0; i < N; i++) { s_lap[i] = -1; s_start[i] = -1f; s_last[i] = s_stuckIn[i] = 0f; s_odd[i] = false; Drop(i); } s_mid = 0f; }
		private static void Drop(int i)
		{
			if (s_total[i] > 0.05f && s_said < 150) { s_said++; Entrypoint.Log("AI anger: car " + i + " was stuck behind " + AiAnger.Name(s_by[i]) + " for " + s_first[i].ToString("0") + " s (" + s_why[i] + "): " + s_total[i].ToString("0.00")); }
			s_by[i] = -1; s_wait[i] = s_sum[i] = s_total[i] = s_first[i] = 0f; s_count[i] = 0; s_held[i] = false;
		}

		// he is held up by that car now: no goodwill for being there
		internal static bool Stuck(int who, int by) { return who >= 0 && who < N && s_held[who] && s_by[who] == by; }

		internal static void Step(IntPtr[] cars, IntPtr[] ais, IntPtr h, int me, float now, float sinceGreen)
		{
			for (int i = 0; i < N; i++) Lap(i, cars[i] == IntPtr.Zero ? -1 : i == me ? Marshal.ReadInt32(Marshal.ReadIntPtr(h, 0x30), 0x40) : State(ais[i]), now);
			for (int i = 0; i < N; i++) s_front[i] = cars[i] == IntPtr.Zero ? -1 : Front(cars, i);
			for (int i = 0; i < N; i++)
			{
				if (cars[i] == IntPtr.Zero || i == me || ais[i] == IntPtr.Zero || sinceGreen < AFTERGREEN) { Drop(i); continue; }
				int by = s_front[i];
				for (int k = 0; k < 4 && by >= 0 && !Down(i, by) && s_front[by] >= 0 && s_front[by] != i; k++) by = s_front[by];
				if (by < 0 || AiRacing.Payback(i, by) || AiRacing.Busy(cars[i]) || AiMistakes.Acting(cars[by])) { Less(i); continue; }
				s_stuckIn[i] += DT;
				float slower; bool down = Down(i, by), slow = Slower(i, by, now, out slower);
				if (!down && !slow) { Less(i); continue; }
				if (s_by[i] != by) { Drop(i); s_by[i] = by; }
				s_wait[i] = Math.Min(FREE, s_wait[i] + DT); s_first[i] += DT;
				if (s_wait[i] < FREE - 0.01f) continue;
				s_held[i] = true;
				float x = (down ? LAPPED : 0f) + (slow ? SLOW * Math.Min(2f, slower / SLOWER) : 0f);
				if (PitRoad.F(cars[i], Eng.V) > 75f) x *= 0.5f;                             // in the draft they need each other
				s_sum[i] += Math.Min(MOST, x) * DT;
				s_why[i] = (down ? (s_lap[i] - s_lap[by]) + " lap(s) down" : "") + (down && slow ? ", " : "") + (slow ? (slower * 100f).ToString("0.0") + "% slower" : "");
				if (++s_count[i] * DT < EVERY) continue;
				s_count[i] = 0; s_total[i] += AiAnger.HeldUp(i, by, s_sum[i], FULL); s_sum[i] = 0f;
			}
		}

		private static bool Down(int i, int by) { return s_lap[i] > 0 && s_lap[by] >= 0 && s_lap[by] < s_lap[i]; }

		// not behind him any more, or it is not clear: a short gap does not end it
		private static void Less(int i) { if (s_by[i] < 0) return; s_held[i] = false; s_wait[i] -= 2f * DT; if (s_wait[i] <= 0f) Drop(i); }

		private static int State(IntPtr ai) { IntPtr s = ai == IntPtr.Zero ? IntPtr.Zero : Marshal.ReadIntPtr(ai, Eng.State); return s == IntPtr.Zero ? -1 : Marshal.ReadInt32(s); }

		private static void Lap(int i, int lap, float now)
		{
			if (lap < 0 || lap > 5000) { s_lap[i] = -1; s_start[i] = -1f; s_last[i] = 0f; s_odd[i] = false; return; }              // in the pits or out: the lap does not count
			if (lap == s_lap[i]) return;
			if (s_lap[i] >= 0 && lap == s_lap[i] + 1 && s_start[i] >= 0f && now - s_start[i] > 8f)
			{
				float t = now - s_start[i];
				bool odd = s_mid > 0f && t > 1.2f * s_mid;                                  // one very slow lap is a spin; the second in a row is his pace
				if (!odd || s_odd[i]) s_last[i] = t;
				s_odd[i] = odd; Middle();
				if (!odd && s_mid > 0f && s_stuckIn[i] < 0.25f * t) s_own[i] = Math.Max(0.95f, Math.Min(1.1f, t / s_mid));      // what he can do when nobody is in his way
			}
			s_start[i] = s_lap[i] >= 0 && lap == s_lap[i] + 1 ? now : -1f;
			s_lap[i] = lap; s_stuckIn[i] = 0f;
		}

		private static void Middle()
		{
			s_times.Clear();
			for (int i = 0; i < N; i++) if (s_last[i] > 0f && s_lap[i] >= 0) s_times.Add(s_last[i]);
			if (s_times.Count < 6) { s_mid = 0f; return; }
			s_times.Sort(); s_mid = s_times[s_times.Count / 2];
		}

		private static bool Slower(int i, int by, float now, out float slower)
		{
			slower = 0f;
			if (!(s_mid > 0f)) return false;
			float t = s_last[by];
			if (s_start[by] >= 0f) t = Math.Max(t, now - s_start[by]);                            // this lap already takes longer: something broke
			if (!(t > 0f)) return false;
			slower = t / s_mid - s_own[i];
			return slower > SLOWER && slower * s_mid > SLOWER * s_mid + MARGIN;
		}

		// the car right in front of this one, in its lane
		private static int Front(IntPtr[] cars, int i)
		{
			IntPtr c = cars[i]; float v = PitRoad.F(c, Eng.V), reach = Math.Max(9f, Math.Min(18f, 0.35f * v)), best = 99f; int who = -1;
			if (!(v > 15f) || Math.Abs(AiMistakes.Slip(c)) > 0.15f) return -1;
			for (int j = 0; j < N; j++)
			{
				float ahead, lat;
				if (j == i || cars[j] == IntPtr.Zero || !AiMistakes.Offset(c, cars[j], out ahead, out lat) || !(ahead > 3.5f && ahead < reach && ahead < best) || !(Math.Abs(lat) < 1.5f + 0.08f * ahead)) continue;
				if (Math.Abs(PitRoad.F(c, Eng.Y) - PitRoad.F(cars[j], Eng.Y)) > 4f || !(PitRoad.F(cars[j], Eng.V) > 12f) || Math.Abs(AiMistakes.Slip(cars[j])) > 0.15f) continue;
				best = ahead; who = j;
			}
			return who;
		}
	}
}
