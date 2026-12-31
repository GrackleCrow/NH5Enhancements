// Who belongs to a wreck (2026-12-30, tester). The yellow can come half a minute after the first slide, and until then
// everybody who slid or was touched anywhere on the track was counted, and whom they touched, and so on. Now a car has to be there: near one that was in trouble just before, or near one that stands because of it.
using System;
using System.Collections.Generic;

namespace H5PitRoad
{
	internal static class WreckChain
	{
		internal struct Ev { internal int k, a, b; }                                              // step; b = -1: car a slid or was stopped; else a and b touched
		internal const int HZ = 60, SOON = 4 * HZ, TOUCH = 2 * HZ; internal const float BESIDE = 30f, STANDS = 3f;      // steps, meters, m/s

		// near = meters, how far around the wreck reaches: Near(miles of the track). apart(a, ka, b, kb) = meters between car a at step ka and car b at step kb. Result: the first ones, then the others in the order it reached them
		internal static List<int> Who(int cars, int first, int other, int at, float near, List<Ev> evs, Func<int, int, int, int, float> apart, Func<int, int, float> speed)
		{
			List<int> r = new List<int>(); int[] last = new int[cars]; for (int i = 0; i < cars; i++) last[i] = int.MinValue;      // when it was last in trouble itself, MinValue = never: it passes nothing on
			r.Add(first); last[first] = at; if (other >= 0 && other < cars && other != first) { r.Add(other); last[other] = at; }
			List<Ev> l = new List<Ev>(evs); l.Sort((x, y) => x.k != y.k ? x.k.CompareTo(y.k) : x.b != y.b ? x.b.CompareTo(y.b) : x.a.CompareTo(y.a));
			foreach (Ev e in l)
			{
				if (e.a < 0 || e.a >= cars || e.b >= cars) continue;
				if (e.b < 0)
				{
					bool ours = false;
					for (int m = 0; m < cars && !ours; m++)
					{
						if (last[m] == int.MinValue) continue;
						if (e.k - last[m] <= SOON) ours = m == e.a || Math.Min(apart(e.a, e.k, m, e.k), apart(e.a, e.k, m, last[m])) <= near;
						else ours = m != e.a && speed(m, e.k) < STANDS && apart(e.a, e.k, m, e.k) <= BESIDE;
					}
					if (!ours) continue; last[e.a] = Math.Max(last[e.a], e.k); if (!r.Contains(e.a)) r.Add(e.a);
				}
				else
				{
					bool a = Passes(last, e.a, e.k, speed), b = Passes(last, e.b, e.k, speed);      // who was only touched is in it, but does not bring in the next one
					if (a && !r.Contains(e.b)) r.Add(e.b); if (b && !r.Contains(e.a)) r.Add(e.a);
				}
			}
			return r;
		}
		internal const int HUGE = 8;      // cars in a wreck: nobody races to the line through that (RaceBack)
		internal static float Near(float miles) { return miles >= 2.3f ? 120f : miles > 0f && miles < 0.9f ? 40f : 60f; }      // at 200 mph a car needs longer to stop, and at half a mile 60 m is everywhere
		private static bool Passes(int[] last, int car, int k, Func<int, int, float> speed) { return last[car] != int.MinValue && (k - last[car] <= TOUCH || speed(car, k) < STANDS); }
	}
}
