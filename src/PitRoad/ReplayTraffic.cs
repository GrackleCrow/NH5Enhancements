// The field behind your pit stop after a Caution Replay (2026-12-28, tester). The race is held while the stop is shown, so the cars stood still behind the crew.
// Now they go by in line at caution speed. The end of the recording itself does not do: most replays begin 2 to 16 s after the yellow and four tires take 19 s, so the wreck would be seen again.
// The road comes from the recording: how one car drove past your stall before the yellow, a whole lap if it is there. Only pictures move: BeforeTick and Close put every car back (PutBack).
using System;
using System.Collections.Generic;
using PhysType;
using UnityEngine;

namespace H5PitRoad
{
	internal static partial class CautionReplay
	{
		private const float GAP = 11f, SEAM = 0.45f, SHARE = 0.42f, WHEEL = 0.355f;                    // m between two cars, share of the lap over which its end is led to its start, caution speed as a share of the racing speed, m
		private static readonly List<Vector3> s_road = new List<Vector3>(); private static readonly List<int> s_roadStep = new List<int>(); private static readonly List<float> s_roadAt = new List<float>();      // place, step, m from the stall
		private static int s_roadCar = -1; private static float s_lap, s_fieldSpeed, s_fieldLead, s_fieldGap; private static bool s_field;      // s_lap 0 = not a whole lap: cars come in at one end and go out at the other
		private static readonly Quaternion[] s_rim = new Quaternion[4];                               // the four wheels as they sit on the car, straight ahead
		private static readonly int[] s_row = new int[MAX];                                          // place in the line, -1 = not drawn, -2 = stays where it is

		private static void Field(int me, Vector3 stall, YFLeaderboard l)
		{
			s_field = false; bool road = Road(me, stall); float need = s_crewEnd + 0.5f; int n = 0;
			for (int i = 0; i < MAX; i++) s_row[i] = -2; bool pits = false;
			try { pits = Stoppers(me, l); } catch (Exception ex) { Entrypoint.Log("caution replay: the others that pit: " + ex); } if (!pits) { Array.Clear(s_stopper, 0, MAX); s_stoppers.Clear(); }
			if (l.e != null) for (int i = 0; i < l.cnt && i < l.e.Length; i++)
			{
				int c = l.e[i].car; if (c < 0 || c >= s_cars) continue; if (s_stopper[c] != null) { s_row[c] = -1; continue; }
				s_row[c] = !road || c == me || (P(c, s_n - 1) - P(c, Math.Max(Math.Max(0, s_n - CAP), s_n - 1 - HZ))).magnitude < 3f ? -1 : n++;      // one that stands is out or waits for the truck
			}
			if (me >= 0 && me < MAX) s_row[me] = -1;
			if (road)
			{
				s_fieldGap = s_lap > 0f && n > 0 ? Math.Min(GAP, (s_lap - 30f) / n) : GAP;
				s_fieldLead = 0.5f * (n * s_fieldGap - s_fieldSpeed * need);                             // the middle of the line passes in the middle of the stop
			}
			Rims(road); s_field = s_held;
			Entrypoint.Log("caution replay: the field behind your pit stop: " + (road ? n + " cars at " + (s_fieldSpeed * 2.237f).ToString("0") + " mph, on the way of car " + s_roadCar + ", " + (s_lap > 0f ? "a lap of " + s_lap.ToString("0") + " m" : s_roadAt[0].ToString("0") + " to " + s_roadAt[s_roadAt.Count - 1].ToString("0") + " m from your stall") : "nobody drove past your stall in the recording, no cars drawn"));
		}

		private static float Flat(Vector3 a, Vector3 b) { float x = a.x - b.x, z = a.z - b.z; return Mathf.Sqrt(x * x + z * z); }
		private static Vector3 Way(int car, int k) { return (P(car, k + 3) - P(car, k - 3)) * 10f; }     // m/s

		// the best way past the stall that a car took before the yellow
		private static bool Road(int me, Vector3 stall)
		{
			s_road.Clear(); s_roadStep.Clear(); s_roadAt.Clear(); s_roadCar = -1; s_lap = 0f;
			int first = Math.Max(0, s_n - CAP) + 4, last = Math.Min(s_n - 5, s_mark); float best = 0f; int bestAt = 0, bestFrom = 0, bestTo = 0; bool bestLap = false;
			for (int c = 0; c < s_cars; c++)
			{
				if (c == me) continue;
				for (int k = first + 3; k <= last - 3; k += 3)
				{
					float d = Flat(P(c, k), stall); if (d < 10f || d > 90f || d > Flat(P(c, k - 3), stall) || d >= Flat(P(c, k + 3), stall)) continue;      // nearer than 10 m: on pit road
					if (Way(c, k).magnitude < 15f) continue;
					int from = k, to = k; float before = 0f, after = 0f; bool lap = false; Vector3 dir = Way(c, k).normalized;
					while (from > first && before < 600f && Drives(c, from - 1)) { from--; before += (P(c, from + 1) - P(c, from)).magnitude; }
					while (to < last && Drives(c, to + 1))
					{
						to++; after += (P(c, to) - P(c, to - 1)).magnitude;
						if (after > 250f && Flat(P(c, to), P(c, k)) < 15f && Vector3.Dot(P(c, to) - P(c, k), dir) >= 0f && Vector3.Dot(Way(c, to).normalized, dir) > 0.8f) { lap = true; break; }
						if (after > 12000f) break;
					}
					float score = lap ? 2000f - Flat(P(c, to), P(c, k)) : Math.Min(before, 500f) + Math.Min(after, 500f) + 3f * Math.Min(Math.Min(before, after), 200f);
					if (!lap && score < 250f) continue;
					score += 100000f - 40f * d;                                              // the straight your stall is at, not the other side of a small track
					if (score > best) { best = score; s_roadCar = c; bestAt = k; bestFrom = from; bestTo = to; bestLap = lap; }
				}
			}
			if (s_roadCar < 0) return false;
			float at = 0f; int start = bestLap ? bestAt : bestFrom; Vector3 was = P(s_roadCar, start);
			for (int k = start; k <= bestTo; k++)
			{
				Vector3 p = P(s_roadCar, k); float step = (p - was).magnitude; if (k > start && step < 0.5f) continue;
				at += step; was = p; s_road.Add(p); s_roadStep.Add(k); s_roadAt.Add(at);
			}
			if (s_road.Count < 20) { s_roadCar = -1; return false; }
			s_fieldSpeed = Mathf.Clamp(at / Math.Max(1f, (bestTo - start) / (float)HZ) * SHARE, 14f, 31f);
			if (bestLap)
			{
				s_lap = at; Vector3 gap = s_road[0] - s_road[s_road.Count - 1]; float seam = SEAM * at;
				for (int i = 0; i < s_road.Count; i++) { float f = Mathf.Clamp01((s_roadAt[i] - (at - seam)) / seam); s_road[i] += gap * (f * f * (3f - 2f * f)); }
			}
			else { float zero = 0f; for (int i = 0; i < s_road.Count; i++) if (s_roadStep[i] <= bestAt) zero = s_roadAt[i]; for (int i = 0; i < s_roadAt.Count; i++) s_roadAt[i] -= zero; }
			return true;
		}

		// it was driven, not moved, and the nose shows where it goes
		private static bool Drives(int c, int k)
		{
			if ((P(c, k) - P(c, k - 1)).sqrMagnitude > 9f) return false;
			Vector3 v = Way(c, k); if (v.magnitude < 12f) return false;
			Quaternion q = s_q[(k % CAP) * MAX + c]; float x = 2f * (q.x * q.z + q.w * q.y), z = 1f - 2f * (q.x * q.x + q.y * q.y);      // q * forward, by hand
			return x * v.x + z * v.z > 0.75f * Mathf.Sqrt((x * x + z * z) * (v.x * v.x + v.z * v.z));
		}

		private static Quaternion Had(int k) { return s_q[(k % CAP) * MAX + s_roadCar]; }
		private static Quaternion Had(int car, int k) { return s_q[(k % CAP) * MAX + car]; }

		// a wheel turns more than 100 degrees from one step of the recording to the next, too much to show it slower. So only how it sits comes from there (its axle is found from two steps); it rolls by the way driven
		private static void Rims(bool road)
		{
			int k = -1, c = s_roadCar; if (road) { int i = 0; while (i < s_road.Count - 2 && s_roadAt[i] < 0f) i++; k = s_roadStep[i]; }
			else for (int t = s_n - 5; t > Math.Max(0, s_n - CAP) + 5 && k < 0; t -= 20) for (int i = 0; i < s_cars && k < 0; i++) if (Drives(i, t)) { k = t; c = i; }      // any car that drives straight on
			if (k < 0) { k = s_n - 3; c = 0; }
			for (int w = 0; w < 4; w++)
			{
				Quaternion a = Quaternion.Inverse(Had(c, k)) * s_wq[((k % CAP) * MAX + c) * 4 + w].Convert(), b = Quaternion.Inverse(Had(c, k + 1)) * s_wq[(((k + 1) % CAP) * MAX + c) * 4 + w].Convert();
				float turn; Vector3 axle; (Quaternion.Inverse(a) * b).ToAngleAxis(out turn, out axle); if (turn < 5f || turn > 355f) axle = Vector3.right;
				float x = Math.Abs(axle.x), y = Math.Abs(axle.y), z = Math.Abs(axle.z); axle = x >= y && x >= z ? Vector3.right : y >= z ? Vector3.up : Vector3.forward;
				Vector3 on = a * axle; if (on.x < 0f) on = -on; s_rim[w] = Quaternion.FromToRotation(on, Vector3.right) * a;
			}
		}

		// false = past an end of the road
		private static bool RoadAt(float s, out Vector3 p, out Quaternion q)
		{
			int n = s_road.Count; p = Vector3.zero; q = Quaternion.identity; if (n < 2) return false;
			if (s_lap > 0f) { s -= Mathf.Floor(s / s_lap) * s_lap; } else if (s < s_roadAt[0] || s > s_roadAt[n - 1]) return false;
			int a = 0, b = n - 1; while (b - a > 1) { int m = (a + b) / 2; if (s_roadAt[m] <= s) a = m; else b = m; }
			float f = Mathf.Clamp01((s - s_roadAt[a]) / Math.Max(0.01f, s_roadAt[b] - s_roadAt[a])); p = Vector3.Lerp(s_road[a], s_road[b], f); q = f < 0.5f ? Had(s_roadStep[a]) : Had(s_roadStep[b]); return true;
		}

		// every picture while the stop is shown
		private static void Traffic(MGIPhysXProvider px)
		{
			if (!s_field || !s_held) return;
			List<StateInterpolator<LCarPacket>> all = s_noExtras || f_inter == null ? null : f_inter.GetValue(px) as List<StateInterpolator<LCarPacket>>;
			s_moved = true; float lead = s_fieldLead + s_fieldSpeed * s_crewTime;
			for (int i = 0; i < s_cars; i++)
			{
				if (s_xf[i] == null || s_row[i] == -2) continue;
				Vector3 p, a, b; Quaternion had, x; float s = lead - s_row[i] * s_fieldGap + 1.5f * Mathf.Sin(i * 2.4f + s_crewTime * 0.35f);      // nobody holds the gap to the inch
				if (s_stopper[i] != null)
				{
					if (!StopperAt(i, s_crewTime, out p, out had, out s)) { s_xf[i].SetPositionAndRotation(s_tp[i] + Vector3.down * 60f, s_tq[i]); continue; }
					s_xf[i].SetPositionAndRotation(p, had); Roll(all, i, had, s); continue;
				}
				if (s_row[i] < 0 || !RoadAt(s, out p, out had) || !RoadAt(s + 2f, out a, out x) || !RoadAt(s - 2f, out b, out x) || (a - b).sqrMagnitude < 0.1f) { s_xf[i].SetPositionAndRotation(s_tp[i] + Vector3.down * 60f, s_tq[i]); continue; }
				Quaternion now = Quaternion.LookRotation(a - b, had * Vector3.up); s_xf[i].SetPositionAndRotation(p, now);
				Roll(all, i, now, s);
			}
		}
		private static void Roll(List<StateInterpolator<LCarPacket>> all, int i, Quaternion now, float s)
		{
			if (all == null || i >= all.Count) return;
				LCarPacket c = all[i].InterpolatedState; if (c == null || ReferenceEquals(c, all[i].CurrentState)) return;
				Quaternion roll = now * Quaternion.AngleAxis((s / WHEEL * Mathf.Rad2Deg) % 360f, Vector3.right);
				c.wheel_lf.f.q = new MGIGeom.Quat(roll * s_rim[0]); c.wheel_rf.f.q = new MGIGeom.Quat(roll * s_rim[1]); c.wheel_lr.f.q = new MGIGeom.Quat(roll * s_rim[2]); c.wheel_rr.f.q = new MGIGeom.Quat(roll * s_rim[3]);
		}
	}
}
