// The other cars that pit with you, in the pit stop scene after a Caution Replay (2026-12-28, tester).
// The game works out everybody's stop without a picture, so this one is made up from what it knows: who pits (the caution leaderboard), in which order they run, and every car's own stall. They come down pit road one
// after the other at the pit speed, pull into their stalls, stand there for a stop and go out when the lane is clear. Only pictures move, as with the field on the racing road (ReplayTraffic.cs). No crews: the game has one, yours.
using System;
using System.Collections.Generic;
using PhysType;
using UnityEngine;

namespace H5PitRoad
{
	internal static partial class CautionReplay
	{
		private const float APART = 14f, SWING = 12f, BRAKE = 8f, PULL = 4.5f, GRID = 2f, BEYOND = 30f, CLEAR = 7.5f;      // m between two in the lane, over which one turns in or out, m/s2, m between two heights, m of lane past the last stalls, m
		private sealed class Stopper { internal int car; internal float at, turn, stop, leave; }     // place of its stall along pit road, when it begins to brake, stands, goes
		private static readonly Stopper[] s_stopper = new Stopper[MAX]; private static readonly List<Stopper> s_stoppers = new List<Stopper>();
		private static readonly List<Vector3> s_box = new List<Vector3>(); private static readonly List<float> s_boxAt = new List<float>();      // the stalls in order, with one more point at each end; m along
		private static float[] s_inner, s_outer; private static float s_lane, s_right, s_pitSpeed, s_above;      // heights of the ground in the stalls and in the lane; m from the stall to the lane, + 1 = the lane is to the right; m/s; the car's middle over the ground

		// false = no cars on pit road
		private static bool Stoppers(int me, YFLeaderboard l)
		{
			s_stoppers.Clear(); Array.Clear(s_stopper, 0, MAX); s_box.Clear(); s_boxAt.Clear();
			List<YFLeaderboardElement> who = new List<YFLeaderboardElement>(); if (l.e != null) for (int i = 0; i < l.cnt && i < l.e.Length; i++) if (l.e[i].intends_to_pit && l.e[i].car >= 0 && l.e[i].car < s_cars) who.Add(l.e[i]);
			if (who.Count < 2) return false; who.Sort(delegate(YFLeaderboardElement a, YFLeaderboardElement b) { return a.place.CompareTo(b.place); });
			MGIPitStalls all = UnityEngine.Object.FindObjectOfType<MGIPitStalls>(); IList<MGIPitStalls.PitStall> stalls = all == null ? null : all.GetPitStallList(); CarList cars = CarList.GetGlobal();
			if (stalls == null || stalls.Count < 2 || cars == null) { Entrypoint.Log("caution replay: pit stalls not found, the others that pit are not shown"); return false; }
			Vector3 way = Vector3.zero; foreach (MGIPitStalls.PitStall s in stalls) if (!s.IsPaceCar()) way += s.forward; way.y = 0f; if (way.magnitude < 0.3f * stalls.Count) return false; way.Normalize();
			List<MGIPitStalls.PitStall> row = new List<MGIPitStalls.PitStall>(); foreach (MGIPitStalls.PitStall s in stalls) if (!s.IsPaceCar()) row.Add(s); if (row.Count < 2) return false;
			row.Sort(delegate(MGIPitStalls.PitStall a, MGIPitStalls.PitStall b) { return Vector3.Dot(a.position, way).CompareTo(Vector3.Dot(b.position, way)); });
			// which side the lane is on: away from the pit wall, else towards the road
			float side = 0f; foreach (MGIPitStalls.PitStall s in row) if (s.pitwall_banner != null) side += Mathf.Sign(Vector3.Dot(s.position - s.pitwall_banner.transform.position, Vector3.Cross(Vector3.up, s.forward)));
			if (side == 0f && s_road.Count > 0) { Vector3 mine = row[row.Count / 2].position, near = s_road[0]; foreach (Vector3 p in s_road) if ((p - mine).sqrMagnitude < (near - mine).sqrMagnitude) near = p; side = Vector3.Dot(near - mine, Vector3.Cross(Vector3.up, way)); }
			if (side == 0f) { Entrypoint.Log("caution replay: which side of the stalls the pit lane is on is not known, the others that pit are not shown"); return false; } s_right = Mathf.Sign(side);
			Vector3 f0 = row[0].forward.normalized, f1 = row[row.Count - 1].forward.normalized; s_box.Add(row[0].position - f0 * BEYOND); foreach (MGIPitStalls.PitStall s in row) if ((s.position - s_box[s_box.Count - 1]).magnitude > 1f) s_box.Add(s.position); s_box.Add(row[row.Count - 1].position + f1 * BEYOND);
			float at = 0f; for (int i = 0; i < s_box.Count; i++) { if (i > 0) at += Flat(s_box[i], s_box[i - 1]); s_boxAt.Add(at); } if (at > 3000f) return false;
			// as far out as there is room, a crew works in between
			s_lane = 5f; for (int i = 0; i < row.Count; i++) { RaycastHit h; Vector3 out_ = Vector3.Cross(Vector3.up, row[i].forward).normalized * s_right; if (Physics.Raycast(row[i].position + Vector3.up, out_, out h, 9f, -1, QueryTriggerInteraction.Ignore) && h.rigidbody == null) s_lane = Math.Min(s_lane, h.distance - 1.6f); } s_lane = Math.Max(3.6f, s_lane);
			int n = (int)(at / GRID) + 2; s_inner = new float[n]; s_outer = new float[n];
			for (int i = 0; i < n; i++) { Vector3 p, f; Box(i * GRID, out p, out f); s_inner[i] = Floor(p, p.y); s_outer[i] = Floor(p + Vector3.Cross(Vector3.up, f) * s_right * s_lane, s_inner[i]); }
			List<float> up = new List<float>(); for (int i = 0; i < s_cars; i++) { if (s_xf[i] == null) continue; float o = s_tp[i].y - Floor(s_tp[i], -9999f); if (o > -0.3f && o < 1f) up.Add(o); } up.Sort(); s_above = up.Count == 0 ? 0f : up[up.Count / 2];
			float limit = 0f; try { limit = PitRoad.Limit(); } catch (Exception) { } s_pitSpeed = Mathf.Clamp(limit, 15f, 25f);
			int mineAt = -1; for (int i = 0; i < who.Count; i++) if (who[i].car == me) mineAt = i; float myStall = Along(cars, me, stalls); if (mineAt < 0 || myStall < 0f) return false;
			float gap = Math.Max(0.8f, APART / s_pitSpeed), brake = s_pitSpeed / BRAKE, room = s_pitSpeed * brake * 0.5f;
			for (int i = 0; i < who.Count; i++)
			{
				if (i == mineAt) continue; int c = who[i].car; float u = Along(cars, c, stalls); if (u < 0f || s_xf[c] == null) continue;
				double luck = new System.Random(c * 7919 + s_n).NextDouble(); Stopper s = new Stopper { car = c, at = u };
				s.turn = 0.5f + (i - mineAt) * gap + (u - room - myStall) / s_pitSpeed; s.stop = s.turn + brake; s.leave = s.stop + (float)(luck < 0.15 ? 5.5 + luck * 13.0 : 11.0 + luck * 4.0); s_stoppers.Add(s);
			}
			s_stoppers.Sort(delegate(Stopper a, Stopper b) { return a.leave.CompareTo(b.leave); }); int waited = 0;
			for (int i = 0; i < s_stoppers.Count; i++)
			{
				Stopper s = s_stoppers[i]; float was = s.leave; if (was > s_crewEnd + 1f) break;             // nobody sees it
				while (s.leave < was + 10f && Blocked(i)) s.leave += 0.4f; if (s.leave > was) waited++;
			}
			foreach (Stopper s in s_stoppers) s_stopper[s.car] = s;
			Entrypoint.Log("caution replay: " + s_stoppers.Count + " others pit with you, you are number " + (mineAt + 1) + "; " + row.Count + " stalls over " + (at - 2f * BEYOND).ToString("0") + " m, lane " + s_lane.ToString("0.0") + " m to the " + (s_right > 0f ? "right" : "left") + ", " + (s_pitSpeed * 2.237f).ToString("0") + " mph, " + waited + " wait for the lane, ride " + s_above.ToString("0.00") + " m");
			return s_stoppers.Count > 0;
		}

		private static float Along(CarList cars, int car, IList<MGIPitStalls.PitStall> stalls)
		{
			if (car < 0 || car >= cars.Count()) return -1f; int s = cars[car].pitstall_idx; if (s < 0 || s >= stalls.Count || stalls[s].IsPaceCar()) return -1f;
			int best = -1; for (int i = 1; i < s_box.Count - 1; i++) if (best < 0 || (s_box[i] - stalls[s].position).sqrMagnitude < (s_box[best] - stalls[s].position).sqrMagnitude) best = i; return best < 0 ? -1f : s_boxAt[best];
		}
		// the row of the stalls at u: place and direction
		private static void Box(float u, out Vector3 p, out Vector3 f)
		{
			int a = 0, b = s_box.Count - 1; while (b - a > 1) { int m = (a + b) / 2; if (s_boxAt[m] <= u) a = m; else b = m; }
			float t = Mathf.Clamp01((u - s_boxAt[a]) / Math.Max(0.01f, s_boxAt[b] - s_boxAt[a])); p = Vector3.Lerp(s_box[a], s_box[b], t);
			Vector3 now = s_box[b] - s_box[a], near = t < 0.5f ? (a > 0 ? s_box[a] - s_box[a - 1] : now) : (b < s_box.Count - 1 ? s_box[b + 1] - s_box[b] : now); f = Vector3.Slerp(now.normalized, near.normalized, Math.Abs(t - 0.5f)); f.y = 0f; f.Normalize();
		}
		private static float Floor(Vector3 p, float none)
		{
			float best = float.MinValue; foreach (RaycastHit h in Physics.RaycastAll(p + Vector3.up * 2f, Vector3.down, 12f, -1, QueryTriggerInteraction.Ignore)) if (h.rigidbody == null && h.point.y > best) best = h.point.y;      // cars do not count
			return best > float.MinValue ? best : none;
		}

		private static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
		// where a car is at a time: m along pit road, and how far over in the lane (0 = in its stall, 1 = in the lane)
		private static float Placed(Stopper s, float t, out float over)
		{
			if (t < s.stop) { float left = s.stop - t, brake = s_pitSpeed / BRAKE, go = left < brake ? 0.5f * BRAKE * left * left : 0.5f * s_pitSpeed * brake + s_pitSpeed * (left - brake); over = Ease(go / SWING); return s.at - go; }
			if (t < s.leave) { over = 0f; return s.at; }
			float gone = t - s.leave, up = s_pitSpeed / PULL, way = gone < up ? 0.5f * PULL * gone * gone : 0.5f * s_pitSpeed * up + s_pitSpeed * (gone - up); over = Ease(way / SWING); return s.at + way;
		}
		// would he pull out in front of or into somebody? Those behind him in the list look out for him instead
		private static bool Blocked(int who)
		{
			Stopper s = s_stoppers[who]; float over, o;
			for (float t = s.leave + 0.75f; t < s.leave + 7f; t += 0.25f)
			{
				float u = Placed(s, t, out over); if (over < 0.3f) continue; if (u > s_boxAt[s_boxAt.Count - 1]) return false;
				for (int i = 0; i < s_stoppers.Count; i++) { if (i == who) continue; Stopper x = s_stoppers[i]; if (i > who && t >= x.leave) continue; float v = Placed(x, t, out o); if (o > 0.3f && Math.Abs(v - u) < CLEAR) return true; }
			}
			return false;
		}

		// every picture while the stop is shown; false = he is not on this piece of pit road now
		private static bool StopperAt(int car, float t, out Vector3 at, out Quaternion turn, out float rolled)
		{
			float over, o; Stopper s = s_stopper[car]; float u = Placed(s, t, out over); at = Vector3.zero; turn = Quaternion.identity; rolled = u; if (u < 0.5f || u > s_boxAt[s_boxAt.Count - 1] - 0.5f) return false;
			Vector3 p, f; Box(u, out p, out f); Vector3 side = Vector3.Cross(Vector3.up, f) * s_right; float x = u / GRID; int i = Mathf.Clamp((int)x, 0, s_inner.Length - 2); float k = Mathf.Clamp01(x - i);
			float inner = Mathf.Lerp(s_inner[i], s_inner[i + 1], k), outer = Mathf.Lerp(s_outer[i], s_outer[i + 1], k), y = Mathf.Lerp(inner, outer, over);
			at = p + side * (s_lane * over); at.y = y + s_above;
			// the nose: along the way it goes, up and down with the ground
			float du = 0.4f; o = over; bool coming = t < s.stop; float next = coming ? Ease((s.at - u - du) / SWING) : Ease((u + du - s.at) / SWING); if (!coming && t < s.leave) next = 0f; if (coming && s.at - u < du) next = o;
			float climb = Mathf.Lerp(s_inner[i + 1] - s_inner[i], s_outer[i + 1] - s_outer[i], over) / GRID; Vector3 nose = f + side * (s_lane * (next - o) / du) + Vector3.up * Mathf.Clamp(climb, -0.15f, 0.15f);
			Vector3 across = side * s_lane + Vector3.up * Mathf.Clamp(outer - inner, -1f, 1f), up = Vector3.Cross(f, across); if (up.y < 0f) up = -up; turn = Quaternion.LookRotation(nose, up); return true;
		}
	}
}
