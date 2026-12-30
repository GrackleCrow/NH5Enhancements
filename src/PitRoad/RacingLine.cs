// Where the cars drive on this track, learned from the race itself (so it knows every track, converted ones too): the ground in squares of 4 m, how often a car came through each at speed.
// For Caution Calls = Smart (2026-12-30 tester). No game in here: tools/test_caution.cs.
using System;
using System.Collections.Generic;

namespace H5PitRoad
{
	internal enum Spot { Line, Beside, Away }

	internal sealed class RacingLine
	{
		private const float SIDE = 4f, FAR = 60f; private const int HALF = 8192, N = 64;
		private readonly Dictionary<int, int> m_n = new Dictionary<int, int>(); private long m_sum;
		private readonly float[] m_x = new float[N], m_z = new float[N]; private readonly int[] m_last = new int[N]; private readonly bool[] m_on = new bool[N];
		internal int Squares { get { return m_n.Count; } }
		internal void Clear() { m_n.Clear(); m_sum = 0; Array.Clear(m_on, 0, N); }
		private static int Key(float x, float z) { int a = (int)Math.Floor(x / SIDE) + HALF, b = (int)Math.Floor(z / SIDE) + HALF; return a < 0 || b < 0 || a >= 2 * HALF || b >= 2 * HALF ? -1 : a * 2 * HALF + b; }

		// a car every 0.1 s; good = it drives normally (at speed, not sideways)
		internal void Pass(int car, float x, float z, bool good)
		{
			if (car < 0 || car >= N) return;
			if (!good || float.IsNaN(x) || float.IsNaN(z)) { m_on[car] = false; return; }
			float dx = x - m_x[car], dz = z - m_z[car], d = (float)Math.Sqrt(dx * dx + dz * dz); int steps = m_on[car] && d < 20f ? Math.Max(1, (int)Math.Ceiling(d / 2f)) : 0;
			if (steps == 0) { m_last[car] = -1; steps = 1; m_x[car] = x; m_z[car] = z; dx = dz = 0f; }
			for (int i = 1; i <= steps; i++)
			{
				int k = Key(m_x[car] + dx * i / steps, m_z[car] + dz * i / steps); if (k < 0 || k == m_last[car]) continue;
				int n; m_n.TryGetValue(k, out n); m_n[k] = n + 1; m_sum++; m_last[car] = k;
			}
			m_x[car] = x; m_z[car] = z; m_on[car] = true;
		}

		// metres from the nearest place where cars drive; -1 = nobody has been around here yet
		internal float Off(float x, float z)
		{
			if (m_n.Count == 0) return -1f; float need = Math.Max(2f, 0.1f * m_sum / m_n.Count), best = FAR * FAR; int r = (int)(FAR / SIDE); bool any = false;
			for (int a = -r; a <= r; a++) for (int b = -r; b <= r; b++)
			{
				int n, k = Key(x + a * SIDE, z + b * SIDE); if (k < 0 || !m_n.TryGetValue(k, out n) || n < need) continue;
				float cx = (k / (2 * HALF) - HALF + 0.5f) * SIDE - x, cz = (k % (2 * HALF) - HALF + 0.5f) * SIDE - z, d = cx * cx + cz * cz; if (d < best) { best = d; any = true; }
			}
			return any ? (float)Math.Sqrt(best) : -1f;
		}

		// soft = grass, sand or gravel under it. Not known yet: as if it stood on the line, the careful side
		internal static Spot Where(float off, bool soft) { return off < 0f ? Spot.Line : off <= 5f ? (soft ? Spot.Beside : Spot.Line) : off > (soft ? 9f : 16f) ? Spot.Away : Spot.Beside; }
	}
}
