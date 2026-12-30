// NH5 Enhancements - AI Pit Strategy, the thinking (2026-12-28, tester
// ). Numbers only, no game types: tested outside the game (tools/test_pit_plan.cs). Used by PitStrategy.cs.
using System;

namespace H5PitRoad
{
	internal static class PitPlan
	{
		internal const int GAME = 0, EARLY = 1, LATE = 2;                                       // when to make the last stop
		internal const int FOUR = 0, TWO = 1, NONE = 2;                                         // NHostData.PitTires: four, two on the right, none
		internal struct Facts
		{
			public float race, fuel, tires, rubber, run;                                     // laps to go / laps the fuel lasts / laps the tires last / rubber left 0..1 / laps a full tank and new tires last
			public float need, progress, hard, luck; public bool inside;                      // at stake 0..1 / how far into the race / character 0.7..1.35 / -1..1 / he is in as they run now
			public int pos, field;
		}
		internal static float Equip(Facts f) { return Math.Min(f.fuel, f.tires); }
		// one more stop, and he can reach the end after it (a lap and 5 % to spare)
		internal static bool LastStop(Facts f) { return f.race > Equip(f) && f.race + 1f <= 0.95f * f.run; }

		// roll and where: 0..1. where = the part of a full run that is left when an early one comes in
		internal static int Draw(float need, float roll) { float early = 0.3f + 0.25f * Clamp(need); return roll < early ? EARLY : roll < early + 0.15f ? LATE : GAME; }
		internal static bool ComesNow(Facts f, float where) { return LastStop(f) && f.race >= 5f && f.race <= (0.55f + 0.37f * Clamp(where)) * f.run && Equip(f) <= 0.8f * f.run; }

		// how much he gambles on track position: a quarter of the field takes two on fresh rubber, fewer on worn, more with something at stake
		internal static float Gamble(Facts f)
		{
			float urge = Clamp(f.need) * (0.2f + 0.8f * Clamp(f.progress)), back = f.field > 1 ? (f.pos - 1f) / (f.field - 1f) : 0.5f;
			float s = 0.5f * Math.Max(-1f, Math.Min(1f, f.luck)) + 0.35f * (f.hard - 1f) + 0.55f * urge - 0.4f * (1f - Clamp(f.rubber));
			if (back > 0.15f && back < 0.6f) s += 0.06f;                                         // has something to gain, and not much between him and the front
			if (f.inside && urge > 0.2f) s -= 0.15f;                                             // holds what he needs: no experiments
			return s;
		}
		// not fewer than the game chose; never tires that do not last to the end when this is his last stop
		internal static int Tires(Facts f, int game)
		{
			if (game == NONE) return NONE;
			float s = Gamble(f), perLap = f.tires > 0.01f ? f.rubber / f.tires : 1f, two = perLap > 0f ? 0.5f * (1f + f.rubber) / perLap : 999f; bool last = f.race + 1f <= f.run;
			if (s >= 0.45f && f.rubber >= 0.5f && f.tires >= (last ? f.race + 1f : 0.5f * f.run)) return NONE;
			if (s >= 0.2f && f.rubber >= 0.3f && two >= (last ? f.race + 1f : 0.6f * f.run)) return TWO;
			return game;
		}
		// under the caution, he could go to the end as he is: comes in for tires all the same? -1 = no
		internal static int Fresh(Facts f, float roll)
		{
			if (f.race < 6f || f.fuel < f.race + 1f || f.rubber > 0.7f || f.pos <= 0 || f.field < 2) return -1;
			float back = (f.pos - 1f) / (f.field - 1f), p = (0.1f + 0.5f * back + 0.3f * (f.inside ? 0f : Clamp(f.need))) * Math.Min(1.3f, 0.5f + (0.7f - f.rubber) / 0.3f);
			if (roll >= p) return -1;
			return f.race < 12f && roll < 0.5f * p ? TWO : FOUR;
		}
		internal static float Clamp(float x) { return x > 0f ? Math.Min(1f, x) : 0f; }
	}
}
