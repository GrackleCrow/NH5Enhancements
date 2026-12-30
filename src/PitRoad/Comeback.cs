// NH5 Enhancements - AI DNFs, does a wrecked car come out again? (2026-12-28, tester
// ). Then: "make it a setting that it can either be the 2017 to 2024 DVP
// system, the 2025 DVP, or the pre-DVP" (NASCAR's Damaged Vehicle Policy):
//   Pre-DVP    any repair, pit road or garage, no clock
//   2017-2024  a clock on pit road (5 minutes in 2017, 10 in 2022, 7 at the end: 7 here); over it, in the garage or on the hook = out of the race
//   2025       7 minutes on pit road, then the garage without a clock; a car that is towed in may come back too
// Real minutes are measured against a real race (FULL), so they fit a race of any length. Numbers only, no game types: tested outside the game (tools/test_comeback.cs). Used by AiDnf.cs.
using System;

namespace H5PitRoad
{
	internal static class Comeback
	{
		internal const int PRE = 0, CLOCK = 1, GARAGE = 2;                                      // the setting
		internal const float FULL = 210f, LIMIT = 7f, PRE_ROAD = 10f;                           // minutes: a real race / the clock / before 2017 what takes longer was done in the garage
		internal struct Facts { public float hurt, need, roll, pace; public int laps, outLap, others, policy; public bool towed, again; }      // worst zone 0..1 / at stake 0..1 / fixed for this wreck 0..1 / quick or slow crew 0..1 / laps in the race / lap he dropped out on / other cars that are out / he could not drive in / was patched up and too slow: the garage now
		internal struct Plan { public int lap; public float chance, minutes; public string how; public bool patched; }      // lap of the leader he goes out on, -1 = not

		internal static float Bad(float hurt) { return Clamp((hurt - 0.4f) / 0.6f); }
		// patched up on pit road: 3 minutes with the lightest damage that ends a race, 17 with a wrecked car, a fifth more or less by the crew
		internal static float Patch(Facts f) { return (3f + 14f * Bad(f.hurt)) * (0.8f + 0.4f * Clamp(f.pace)) * (1f - 0.1f * Clamp(f.need)); }
		// tester: minutes from pit road to the garage and back, and for the tow truck on top
		internal const float TRANSPORT = 5f, TOW = 3f;
		// in the garage: 5 % of the race with light damage, 30 % with a wrecked car, up to a third less with something at stake
		internal static float Garage(Facts f) { return TRANSPORT + (f.towed ? TOW : 0f) + FULL * (0.05f + 0.25f * Bad(f.hurt)) * (0.85f + 0.3f * Clamp(f.pace)) * (1f - 0.33f * Clamp(f.need)); }

		// tester: what is still broken after a patch, by zone (radiator, engine, front, rear, left, right). The garage leaves a little (GARAGE_LEFT of it), for the next stop to finish
		private const float GARAGE_LEFT = 0.4f;
		internal static float Remains(int zone, float hurt, bool garage) { return (garage ? GARAGE_LEFT : 1f) * (zone == 0 ? 0.1f : zone == 1 ? 0.3f : 0.5f) * Clamp(hurt); }

		// 2026-12-28, tester ("do it"): the same for a car that was hurt and kept running. Its stop repairs everything in the game; what stays broken: what an earlier patch left (keep), and of the damage since then what a patch
		// leaves. Scrapes (less than LIGHT) are gone
		internal const float LIGHT = 0.12f, HEAVY = 0.4f;
		internal static float Rest(int zone, float keep, float had) { keep = Clamp(keep); float fresh = Clamp(had) - keep; return fresh < LIGHT ? keep : keep + Remains(zone, fresh, false); }
		// too much for a patch within the clock (before 2017: for what was done on pit road): the garage, or the end of his race under 2017-2024
		internal static bool TooMuch(float hurt, float need, float pace, int policy) { return hurt >= HEAVY && Patch(new Facts { hurt = hurt, need = need, pace = pace }) > (policy == PRE ? PRE_ROAD : LIMIT); }

		// tester: one lap of three in a row under green, else his race is over (rule 8.8.9, also for a car from the garage; before 2017 he could go on repairing).
		// The limit differs by track (Talladega: 12.5 % off the pole); 15 % off the fastest lap of the race here
		internal const float MIN_SPEED = 1.15f; internal const int TRIES = 3;
		internal static bool Fast(float lap, float best) { return best <= 1f || lap <= MIN_SPEED * best; }
		// a patch that does not hold: 1 of 10 with light damage, up to 1 of 3
		internal static bool Bodged(float hurt, float roll) { return roll >= 0.9f - 0.25f * Bad(hurt); }

		internal static Plan Make(Facts f)
		{
			float need = Clamp(f.need), more = 0.4f * need + 0.02f * Math.Min(5, Math.Max(0, f.others)) * (0.5f + need), patch = Patch(f); Plan p = new Plan { lap = -1 };
			if (!f.towed && !f.again && patch <= (f.policy == PRE ? PRE_ROAD : LIMIT)) { p.how = "patched up on pit road"; p.patched = true; p.minutes = patch; p.chance = 1f; }      // whether it is good enough shows on the track: Slow, minimum speed
			else if (f.policy == CLOCK) { p.how = f.towed ? "towed in, out under this policy" : "over the clock of 7 minutes"; p.minutes = f.towed ? 0f : patch; return p; }
			else { p.how = "repaired in the garage"; p.minutes = Garage(f); p.chance = Math.Min(0.9f, (f.policy == PRE ? 0.9f - 0.5f * Bad(f.hurt) : 0.7f - 0.6f * Bad(f.hurt)) + more); }      // before 2017 every part could be replaced
			if (f.laps < 5 || f.roll >= p.chance) return p;
			int lap = f.outLap + Math.Max(1, (int)Math.Ceiling(p.minutes / FULL * f.laps));
			if (f.laps - lap >= Math.Max(3, (int)Math.Ceiling(0.05f * f.laps))) p.lap = lap;            // it has to be worth it: 3 laps or 5 % of the race left
			return p;
		}
		private static float Clamp(float x) { return x > 0f ? Math.Min(1f, x) : 0f; }
	}
}
