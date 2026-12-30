// A car that takes off or goes over does it once in a wreck, and comes down again.
// 2026-12-27, tester.
// AI Blowovers (another mod, left alone) puts a car that slides backwards on full physics and lifts it until it stands still or drives forwards. Seen in its log: cars that took 9 to 13 s to settle,
// and one that was let go and lifted again 1.2 s later at 50 mph. So here, on the car's body, between Unity's physics step and the game's: the first flight is the mod's, only not higher than CLIMB
// and pulled down after AIR seconds; from the first landing on the car may hop no more than AGAIN and its rolling dies away. A car that was never over or in the air is not touched.
// Part of the Crash Limiter (CrashLift.cs calls it, offline only).
using System;
using UnityEngine;

namespace H5PitRoad
{
	internal sealed class Flight
	{
		private const float DT = 1f / 60f, HIGH = 0.8f, OVER = 0.5f, CLIMB = 5.5f, AIR = 2f, PULL = 6f, AGAIN = 1f, ROLLS = 12.6f, LONGEST = 25f;      // m / cos of the lean / m/s / s / m/s2 / m/s / rad = two rolls / s
		private float m_t, m_air, m_top, m_roll, m_down = -1f, m_still, m_fast; private int m_held, m_again; private bool m_over, m_up; private Vector3 m_pos;

		// n = away from the track, high = metres higher than when he drives (NaN: no track below). false = it is over
		internal static bool Starts(Vector3 up, Vector3 n, float high) { return Vector3.Dot(up, n) < OVER || high > HIGH + 0.4f; }
		internal bool Step(int num, Vector3 pos, Vector3 up, Vector3 n, float high, bool ground, ref Vector3 v, ref Vector3 w)
		{
			if (m_t > 0f && (pos - m_pos).sqrMagnitude > 100f) return false;                       // put somewhere else: the line-up after the caution
			m_pos = pos; m_t += DT;
			float lean = Vector3.Dot(up, n), climb = Vector3.Dot(v, n), yaw = Vector3.Dot(w, n), rate = (w - n * yaw).magnitude; bool known = !float.IsNaN(high), flies = high > HIGH;
			m_over |= lean < OVER; m_fast = Math.Max(m_fast, climb); if (!float.IsNaN(high)) m_top = Math.Max(m_top, high); m_roll += rate * DT;
			if (flies) { m_air += DT; m_up = true; }
			float most = CLIMB, tip = float.MaxValue;
			if (m_down < 0f)
			{
				if ((m_up && known && !flies && (ground || climb < 0.5f)) || m_roll > ROLLS) m_down = 0f;
				if (m_air > AIR && flies) v -= n * (PULL * DT);
			}
			else
			{
				m_down += DT; most = AGAIN; tip = lean > 0.8f ? 0.8f : Math.Max(1.2f, 4f - 1.2f * m_down);      // on its side or roof it may still fall over: never less than 1.2 rad/s
				if (flies) v -= n * (PULL * DT);
			}
			if (climb > most) { v -= n * (climb - most); m_held++; if (m_down >= 0f) m_again++; }
			if (rate > tip) { w = n * yaw + (w - n * yaw) * Math.Max(tip / rate, 0.9f); m_held++; }             // over a few steps, not at once
			m_still = lean > 0.9f && v.magnitude < 5f ? m_still + DT : 0f;
			if (m_still < 1f && m_t < LONGEST && !(m_down > 6f && lean > 0.9f && known && !flies)) return true;
			return false;
		}
		internal string Report()
		{
			return (m_over ? "went over" : "took off") + ", " + m_air.ToString("0.0") + " s in the air, up to " + m_top.ToString("0.0") + " m, " + (m_roll / 6.283f).ToString("0.0") + " rolls, climb " + m_fast.ToString("0.0") + " m/s, "
				+ m_t.ToString("0.0") + " s in all, held back in " + m_held + " steps" + (m_again > 20 ? " (" + m_again + " of them a second lift)" : "");
		}
	}
}
