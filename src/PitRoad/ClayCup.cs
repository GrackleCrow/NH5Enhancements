// NH5 Enhancements - the 2020 Cup race on the Bristol clay (2026-12-30, tester).
// The logs of six races there: a yellow 16 to 43 s after nearly every green. 43 cars on half a mile lean on each other all the time, and
//   - with All (Strict Yellow) the engine calls a caution for ONE car in trouble, with All Flags for two next to each other: here one more is needed (LastLap.cs, detector +0x4930);
//   - most of the spins began with a rub of 2.5 to 6 kN s: here only a real hit upsets a car, and it turns one around half as often (AiWrecks.cs);
//   - half as many AI mistakes (AiMistakes.cs), rubbing makes nobody angry that fast (AiAnger.cs), fewer debris yellows (TireFailures.cs).
// Every other track and the dirt series there are as they were.
using System;
using MGI;
using UnityEngine;

namespace H5PitRoad
{
	internal static class ClayCup
	{
		internal const float HIT = 6000f, SPINS = 0.5f, MISTAKES = 2f, RUB = 0.5f, DEBRIS = 0.4f; internal const int MORE = 1;
		private static float s_next = -1f; private static bool s_on, s_failed;
		internal static bool On
		{
			get
			{
				float now = Time.realtimeSinceStartup; if (now < s_next && now > s_next - 2f) return s_on; s_next = now + 1f;
				try { MGIOptionsHub g = MGIOptionsHub.GetGlobal(); s_on = DirtCoat.Bristol() && g.GetLeague() == LeagueType.CUP && !MGIOptionsHub.IsMultiplayer(); }
				catch (Exception ex) { s_on = false; if (!s_failed) { s_failed = true; Entrypoint.Log("bristol dirt: " + ex.Message); } }
				return s_on;
			}
		}
	}
}
