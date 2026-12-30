// NH5 Enhancements - FSR 3 = Auto (2026-12-30, tester): picks how small the race is drawn so that the wanted frame rate
// is held. Only arithmetic, tested without the game (tools/test_fsrauto.cs).
// Behind a cap nobody can see how much room the graphics chip has left, so: too slow = smaller at once; held for a while = one size larger as a try, and every try that fails makes the next one wait twice as long.
// Smaller does not help when the processor is the limit: then it goes back to the size before and stays there for a while.
using System;

namespace H5PitRoad
{
	internal sealed class FsrAuto
	{
		internal static readonly float[] Steps = { 1f, 1.2f, 1.5f, 1.7f, 2f, 2.4f, 3f };
		internal const float WINDOW = 1.5f, SETTLE = 0.4f, FIRST = 6f, AGAIN = 30f, LONGEST = 240f, PROVEN = 60f, HOLD = 30f, LOW = 0.96f, ROOM = 0.97f;
		internal int Step = 2;      // starts at Quality
		internal string Why = "";
		private float m_sum, m_skip = 2f, m_good, m_wait = FIRST, m_hold, m_holdNext = HOLD, m_held, m_before, m_since; private int m_n, m_from = -1, m_fails; private bool m_try, m_larger;

		internal static int Last(int height) { int k = 2; while (k + 1 < Steps.Length && height / Steps[k + 1] >= 440f) k++; return k; }      // below about 440 lines it is mush
		// Frame Cap = Match Display (tester): aims for all the screen shows; what cannot be had at the smallest size, or because of
		// the processor, is given up for the next rate below that can. Tried again after a while, each time that fails twice as long.
		private static readonly float[] Rates = { 240f, 165f, 144f, 120f, 90f, 72f, 60f, 45f, 30f };
		private const float RETRY = 120f, RETRY_MOST = 960f;
		private float m_top, m_goal, m_left, m_retry = RETRY, m_proof; private int m_low, m_was; private bool m_up, m_give;
		internal float Goal { get { return m_goal; } }
		internal string News = "";      // the rate it aims for has changed
		private static float Below(float goal, float rate) { foreach (float r in Rates) if (r < goal - 0.5f && r <= rate * 1.02f) return r; return Math.Min(goal, 30f); }
		private float Above() { float a = m_top; foreach (float r in Rates) if (r > m_goal + 0.5f && r < a) a = r; return a; }
		private void Forget() { m_hold = 0f; m_holdNext = HOLD; m_from = -1; m_fails = 0; m_good = 0f; m_wait = FIRST; m_try = m_larger = false; m_low = 0; }      // what was learned for another rate
		private bool Lower(float rate)
		{
			float g = Below(m_goal, rate); if (g >= m_goal - 0.5f) return false;
			bool back = m_up; if (m_up) m_retry = Math.Min(RETRY_MOST, m_retry * 2f); m_up = false; m_left = m_retry; m_low = 0;
			News = "aims for " + (int)(g + 0.5f) + " now, " + Say(rate, m_goal); m_goal = g; Forget(); if (back) { Step = m_was; m_wait = AGAIN; } return true;      // back to the size it had before the try
		}
		private void Raise(string why) { m_goal = Above(); if (!m_up) m_was = Step; m_up = true; m_proof = 0f; m_left = m_retry; Forget(); News = "aims for " + (int)(m_goal + 0.5f) + " " + why; }
		internal void Pause() { m_sum = 0f; m_n = 0; m_skip = Math.Max(m_skip, SETTLE); }

		// d: s since the last picture. true = another size from now on
		internal bool Tick(float d, float want, int height, bool give = false)
		{
			if (give != m_give || (give && Math.Abs(m_top - want) > 0.5f)) { m_give = give; m_top = m_goal = want; m_retry = RETRY; m_up = false; Forget(); }
			if (give) want = m_goal;
			int last = Last(height); if (Step > last) { Step = last; m_from = -1; m_fails = 0; m_try = m_larger = false; Why = "screen size"; Fresh(); return true; }
			if (d <= 0f || d > 0.25f) { Pause(); return false; }      // loading, a hitch: says nothing about the size
			if (m_hold > 0f) m_hold -= d;
			if (m_larger && (m_since += d) > PROVEN) { m_larger = false; m_wait = FIRST; }      // the larger size is held
			if (m_skip > 0f) { m_skip -= d; return false; }
			m_sum += d; m_n++; if (m_sum < WINDOW) return false;
			float each = m_sum / m_n, rate = 1f / each, took = m_sum; m_sum = 0f; m_n = 0;
			if (give && m_goal < m_top - 0.5f)
			{
				if (rate >= Above() * ROOM) Raise("again, " + (int)(rate + 0.5f) + " pictures a second");
				else if ((m_left -= took) <= 0f) Raise("for a try");
				want = m_goal;
			}
			if (give && m_up && rate >= want * LOW && (m_proof += took) > 20f) { m_up = false; m_retry = RETRY; m_left = 0f; }      // it is held: the next one up
			if (rate >= want * LOW) m_low = 0; else m_proof = 0f;
			if (rate >= want * (m_try ? ROOM : LOW))
			{
				m_try = false;
				m_from = -1; m_fails = 0; if (rate < want * ROOM) { m_good = 0f; return false; } m_good += took; if (m_good > 20f) { m_holdNext = HOLD; }
				if (m_good < m_wait || Step == 0 || m_hold > 0f) return false;
				Step--; m_try = m_larger = true; m_since = 0f; Why = "held " + Say(rate, want); Fresh(); return true;
			}
			m_good = 0f;
			if (m_try) { m_try = m_larger = false; m_wait = Later(); Step++; Why = "too much, " + Say(rate, want); Fresh(); return true; }
			// good for a few seconds only (tester's race 2026-12-30: five times up and down again in 90 s): a try that failed as well
			if (m_larger) { m_larger = false; m_wait = Later(); }
			if (m_hold > 0f) { if (each < m_held * 1.12f) return false; m_hold = 0f; m_from = -1; m_fails = 0; }      // much slower than when it was decided: look again
			if (m_from >= 0 && each > m_before * 0.97f)      // the last step down brought nothing
			{
				if (++m_fails >= 2 || Step == last) { Step = m_from; m_from = -1; m_fails = 0; if (give && Lower(rate)) { Why = "smaller does not help, the processor is the limit"; Fresh(); return true; } m_hold = m_holdNext; m_held = each; m_holdNext = Math.Min(4f * HOLD, m_holdNext * 2f); Why = "smaller does not help, the processor is the limit, " + Say(rate, want); Fresh(); return true; }
			}
			else if (m_from >= 0) { m_from = -1; m_fails = 0; }
			if (Step == last) { if (!give || ++m_low < 2 || !Lower(rate) || Step == last) return false; Why = "as before the try"; Fresh(); return true; }
			if (m_from < 0) { m_from = Step; m_before = each; }
			Step = Math.Min(last, Step + (rate < want * 0.75f ? 2 : 1)); Why = Say(rate, want); Fresh(); return true;
		}
		private float Later() { return Math.Min(LONGEST, Math.Max(AGAIN, m_wait * 2f)); }
		private void Fresh() { m_skip = SETTLE; m_good = 0f; m_sum = 0f; m_n = 0; }
		private static string Say(float rate, float want) { return (int)(rate + 0.5f) + " of " + (int)(want + 0.5f) + " pictures a second"; }
	}
}
