// NH5 Enhancements - setting AI Retaliation: what makes a driver like you (2026-12-26, tester
// ).
// Points on the scale of the rival tags (100 = friend). The game only reports the first touch of a push, so the rest of it is followed here: he stays as close in front as he was at the touch.
// 1.5-test51 (8-race championship: 105 opened doors, over half of them in a wreck or for a whole line of cars; nearly everybody ended as a friend): a pass only counts past a car that is racing,
// yours opens the door for the first car behind you only, and a driver gets something for a pass at most once in 8 s.
// Passes are read from the cars themselves: j was ahead of i, now it is behind.
using System;
using UnityEngine;

namespace H5PitRoad
{
	internal static class AiFavors
	{
		internal const float RESTART = 20f, SOFT = 3000f;                                // s after the green / N s: a touch from behind that counts as a push then
		private const int N = 64;
		private const float DT = 0.1f, KEEP = 0.5f;                                       // it looks ten times a second / m the gap may grow in a push
		private const float DRAFT = 0.7f, PUSH = 3f, START = 8f, HELPED = 15f, TOWED = 7f, DOOR = 10f, LETBY = 8f;      // points: a second of draft, a second of push, a push on a (re)start, passes
		private static readonly sbyte[,] s_side = new sbyte[N, N];                        // [i, j], i < j: 1 = j ahead of i, -1 = behind
		private static readonly float[,] s_seen = new float[N, N];                       // when that was last looked at
		private static readonly float[] s_mine = new float[N], s_pushed = new float[N], s_tow = new float[N], s_started = new float[N];
		private static readonly float[,] s_paid = new float[N, N];                       // [who, whom]: when helping him past that car last counted; once in 30 s, two cars swapping places are no gold mine
		private static readonly int[] s_near = new int[N];
		private static readonly float[] s_got8 = new float[N];                               // when a pass last counted for him
		private static readonly float[] s_run = new float[N], s_line = new float[N];       // when he last came up right behind you with a run / where on the track he was then
		private const float AGAIN = 8f, SLOWER = 9f;                                      // s / m/s: a car that is so much slower is in trouble or lets everybody by
		private static int s_push = -1; private static float s_gap, s_long, s_got;

		internal static void New()
		{
			for (int i = 0; i < N; i++) for (int j = 0; j < N; j++) s_paid[i, j] = -99f;
			Clear();
		}
		internal static void Clear() { for (int i = 0; i < N; i++) s_mine[i] = s_pushed[i] = s_started[i] = s_got8[i] = s_run[i] = -99f; Array.Clear(s_side, 0, s_side.Length); Array.Clear(s_tow, 0, N); s_push = -1; }

		// a touch from behind by you, both straight: it may become a push. true = on a (re)start: a favour from the first touch on
		internal static bool Touch(int his, float ahead, float f, float sinceGreen, float now)
		{
			if (f > SOFT) { if (s_push == his) Ended(); return false; }                       // a hit, not a push
			if (s_push != his) { Ended(); s_push = his; s_long = s_got = 0f; }
			s_gap = Math.Abs(ahead);
			if (sinceGreen > RESTART) return false;
			s_pushed[his] = now;
			if (now - s_started[his] > RESTART * 1.5f) { s_started[his] = now; AiAnger.Favor(his, START, "pushed him on the start"); }
			return true;
		}

		private static void Ended()
		{
			if (s_push >= 0 && s_got >= 1f) Entrypoint.Log("AI anger: car " + s_push + ": +" + s_got.ToString("0") + " points (" + s_long.ToString("0.0") + " s of push)");
			s_push = -1;
		}

		// ten times a second under green
		internal static void Step(IntPtr[] cars, int me, float now)
		{
			if (me < 0 || cars[me] == IntPtr.Zero) { Ended(); return; }
			Push(cars, me, now);
			Draft(cars, me);
			Passes(cars, me, now);
		}

		private static void Push(IntPtr[] cars, int me, float now)
		{
			if (s_push < 0) return;
			float ahead, lat; IntPtr c = cars[s_push], m = cars[me];
			if (c == IntPtr.Zero || !AiMistakes.Offset(m, c, out ahead, out lat) || !(ahead > 3f && ahead < s_gap + KEEP) || Math.Abs(lat) > 1.3f || !(Speed(c) > 15f)
				|| Math.Abs(AiMistakes.Slip(c)) > 0.12f || Math.Abs(AiMistakes.Slip(m)) > 0.12f || s_long >= 15f) { Ended(); return; }
			s_long += DT;
			if (s_long < 0.4f) return;                                                    // a bump is no push
			s_pushed[s_push] = now;
			{ float got = AiAnger.Grow(s_push, PUSH * DT); s_got += got; CareerTexts.Good(s_push, got, "push"); }
		}

		// one behind the other in a line at speed, whoever is in front
		private static void Draft(IntPtr[] cars, int me)
		{
			float v = Speed(cars[me]);
			for (int i = 0; i < N; i++)
			{
				float ahead, lat;
				bool line = i != me && cars[i] != IntPtr.Zero && v > 45f && Math.Abs(Speed(cars[i]) - v) < 5f && AiMistakes.Offset(cars[me], cars[i], out ahead, out lat) && Tucked(ahead, lat, out s_ahead);
				if (!line) { s_tow[i] = Math.Max(0f, s_tow[i] - DT); continue; }
				s_tow[i] = s_ahead > 0f ? Math.Min(4f, s_tow[i] + DT) : 0f;                       // he is in front: you help him along
				if (i != s_push && !AiSlow.Stuck(i, me) && !AiAnger.Sore(i)) CareerTexts.Good(i, AiAnger.Grow(i, DRAFT * DT), "drafted");
			}
		}
		private static float s_ahead;
		private static bool Tucked(float ahead, float lat, out float a) { a = ahead; ahead = Math.Abs(ahead); return ahead > 3.8f && ahead < 18f && Math.Abs(lat) < 1.6f; }

		private static void Passes(IntPtr[] cars, int me, float now)
		{
			int n = 0; float mx = PitRoad.F(cars[me], Eng.X), mz = PitRoad.F(cars[me], Eng.Z);
			for (int i = 0; i < N; i++)
			{
				if (cars[i] == IntPtr.Zero) continue;
				float back, off;
				if (i != me && AiMistakes.Offset(cars[me], cars[i], out back, out off) && back < -4f && back > -30f && Math.Abs(off) < 1.6f && Speed(cars[i]) - Speed(cars[me]) > 0.7f) { s_run[i] = now; s_line[i] = AiAnger.Beside(i); }
				float x = PitRoad.F(cars[i], Eng.X) - mx, z = PitRoad.F(cars[i], Eng.Z) - mz;
				if (x * x + z * z < 4900f && Speed(cars[i]) > 22f) s_near[n++] = i;
			}
			for (int a = 0; a < n; a++) for (int c = a + 1; c < n; c++)
			{
				int i = s_near[a], j = s_near[c]; float ahead, lat;
				if (!AiMistakes.Offset(cars[i], cars[j], out ahead, out lat) || Math.Abs(ahead) > 25f || Math.Abs(lat) > 10f) { s_side[i, j] = 0; continue; }
				if (now - s_seen[i, j] > 1f) s_side[i, j] = 0;
				s_seen[i, j] = now;
				sbyte s = (sbyte)(ahead > 2.5f ? 1 : ahead < -2.5f ? -1 : 0);
				if (s == 0) continue;
				if (s_side[i, j] == -s) { if (s < 0) Passed(i, j, cars, me, now); else Passed(j, i, cars, me, now); }
				s_side[i, j] = s;
			}
		}

		private static void Passed(int who, int whom, IntPtr[] cars, int me, float now)
		{
			bool race = Racing(cars[who]) && Racing(cars[whom]) && Speed(cars[who]) - Speed(cars[whom]) < SLOWER;
			if (who == me) { s_mine[whom] = race ? now : -99f; return; }
			if (whom == me)
			{
				// he had a run on you and kept his line: you moved over for him
				if (race && now - s_run[who] < 6f && Math.Abs(AiAnger.Beside(who) - s_line[who]) < 1.2f && now - s_paid[who, me] >= 30f && now - s_got8[who] >= AGAIN && !AiAnger.Sore(who))
				{ s_paid[who, me] = s_got8[who] = now; AiAnger.Favor(who, LETBY, "you let him by"); }
				return;
			}
			float ahead, lat;
			if (!race || !AiMistakes.Offset(cars[me], cars[who], out ahead, out lat)) return;
			bool door = now - s_mine[whom] < 6f && ahead < 0f && ahead > -40f;
			if (door) s_mine[whom] = -99f;                                                    // the first car through behind you: the door is shut again, also when he gets nothing for it
			if (now - s_paid[who, whom] < 30f || now - s_got8[who] < AGAIN) return;
			float points = 0f; string why = null;
			if (now - s_pushed[who] < 3f) { points = HELPED; why = "pushed him past car "; }
			else if (s_tow[who] >= 1.5f && ahead > 0f) { points = TOWED; why = "drafted him past car "; }
			else if (door) { points = DOOR; why = "you opened the door past car "; }
			if (points > 0f) { s_paid[who, whom] = s_got8[who] = now; AiAnger.Favor(who, points, why + whom); }
		}

		private static bool Racing(IntPtr c) { return Speed(c) > 22f && Math.Abs(AiMistakes.Slip(c)) < 0.15f; }
		private static float Speed(IntPtr c) { return PitRoad.F(c, Eng.V); }
	}
}
