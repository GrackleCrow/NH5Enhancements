// Caution Calls = Smart, the rules alone (no game in here: tools/test_caution.cs runs them outside). 2026-12-30 tester.
// The engine wants a yellow as soon as a car is in trouble and throws it 3 s later whatever the car does by then. This looks at the cars in between:
//   a car that stands or crawls for some seconds                 -> yellow; how many depends on the track and on where it is (Stuck)
//   three cars or more in trouble at the same time, for a second -> yellow; dirt and road courses four. Who is off the track and away from the line does not count
//   everybody gathered it up and drives on                       -> no yellow
//   not clear yet                                                -> wait, up to LONGEST s; a car that limps on by then brings none
using System;

namespace H5PitRoad
{
	internal enum Call { Wait, Yellow, Green }
	internal enum Track { Big, Oval, Short, Dirt, Road }

	internal sealed class CautionJudge
	{
		internal const int N = 64; internal const float LONGEST = 7f, CRAWL = 0.3f, BACK = 0.55f, SIDEWAYS = 0.8f, STRAIGHT = 0.45f, LULL = 5f, ENOUGH = 25f, SURE = 1f;
		// seconds a car may stand: on the racing line, beside it, off the track and away from it. On a big oval they come at 190 mph; on a road course a car in the grass is in nobody's way
		private static readonly float[][] Stuck = { new[] { 2f, 4f, 6f }, new[] { 3f, 5f, 7f }, new[] { 3f, 4f, 6f }, new[] { 4f, 5f, 7f }, new[] { 5f, 9f, 20f } };
		private static readonly string[] Names = { "on the line", "beside the line", "off the track, away from the line" };
		internal Track On = Track.Oval; internal bool Road { get { return On == Track.Road; } }
		internal int Many { get { return On == Track.Dirt || On == Track.Road ? 4 : 3; } }
		internal float Wait(Spot s) { return Stuck[(int)On][(int)s]; }
		internal static string Name(Spot s) { return Names[(int)s]; }
		internal float Held; private readonly float[] m_age = new float[N]; private readonly Spot[] m_spot = new Spot[N];      // seconds since the car a yellow is for got into trouble
		private readonly float[] m_slow = new float[N], m_v = new float[N]; private readonly bool[] m_in = new bool[N], m_seen = new bool[N], m_straight = new bool[N]; private readonly float[] m_sort = new float[N];
		private float m_since, m_quiet = 99f, m_many; internal int Car = -1, Count; internal string Why = "";

		internal void Clear() { Array.Clear(m_age, 0, N); Array.Clear(m_slow, 0, N); Array.Clear(m_in, 0, N); Array.Clear(m_seen, 0, N); m_since = 0f; m_quiet = 99f; m_many = 0f; Car = -1; Count = 0; Why = ""; }
		internal void Begin() { Array.Clear(m_seen, 0, N); }
		// one car on the track: speed in m/s, how far the nose is off the way it goes (rad, 0 when it hardly moves)
		internal void See(int car, float v, float slip, Spot spot = Spot.Line) { if (car < 0 || car >= N || float.IsNaN(v) || float.IsNaN(slip)) return; m_seen[car] = true; m_v[car] = v; if (spot < m_spot[car] && v > 1.5f) m_slow[car] = Math.Min(m_slow[car], 0.5f * Wait(spot)); m_spot[car] = spot;      // rolls back to the track: it gets some of the time there too
		 float s = Math.Abs(slip); if (s > SIDEWAYS && v > 5f) m_in[car] = true; m_straight[car] = s < STRAIGHT; }

		// all cars seen; dt = seconds since the last look, called = the engine wants a yellow
		internal Call Look(float dt, bool called)
		{
			int n = 0; for (int i = 0; i < N; i++) if (m_seen[i]) m_sort[n++] = m_v[i];
			if (n == 0) return Call.Yellow; Array.Sort(m_sort, 0, n);
			float pace = m_sort[n * 3 / 4];                                             // what the faster cars do: half a field in a wreck does not make slow normal
			if (pace < 15f) pace = 15f;
			float crawl = Road ? Math.Min(10f, CRAWL * pace) : CRAWL * pace, back = (Road ? 0.4f : BACK) * pace;      // a hairpin is 15 to 20 m/s
			Count = 0; int worst = -1, inWay = 0; float over = -99f;
			for (int i = 0; i < N; i++)
			{
				if (!m_seen[i]) { m_in[i] = false; m_slow[i] = m_age[i] = 0f; continue; }
				bool slow = m_v[i] < crawl;
				if (slow) { m_in[i] = true; m_slow[i] += dt; } else m_slow[i] = m_v[i] > back ? 0f : Math.Max(0f, m_slow[i] - dt);
				if (m_in[i] && m_v[i] > back && m_straight[i]) m_in[i] = false;                // drives on
				if (!m_in[i]) { m_age[i] = 0f; continue; } m_age[i] += dt; float o = m_slow[i] - Wait(m_spot[i]);
				Count++; if (m_spot[i] != Spot.Away) inWay++; if (o > over) { over = o; worst = i; }
			}
			m_many = inWay >= Many ? m_many + dt : 0f;
			if (!called) { m_quiet += dt; if (m_quiet > LULL) m_since = 0f; return Call.Wait; }
			m_quiet = 0f; m_since += dt; Car = worst;
			if (m_many >= SURE) { Why = inWay + " cars in trouble"; Held = m_age[worst]; return Call.Yellow; }
			if (worst >= 0 && over >= 0f) { Why = "car " + worst + " does not get going, " + Name(m_spot[worst]) + ", " + m_slow[worst].ToString("0.0") + " s"; Held = m_age[worst]; return Call.Yellow; }
			if (m_since >= ENOUGH && worst >= 0 && m_slow[worst] > 0f) { Why = "car " + worst + " is still in trouble after " + ENOUGH + " s"; Held = m_age[worst]; return Call.Yellow; }
			if (Count == 0) { Why = "everybody drives on"; m_since = 0f; return Call.Green; }
			if (m_since < LONGEST || inWay >= Many || m_slow[worst] > 0f) { Why = "looking at car " + worst + ", " + Name(m_spot[worst]); return Call.Wait; }
			Why = "car " + worst + " limps on"; m_in[worst] = false; m_since = 0f; return Call.Green;
		}
	}
}
