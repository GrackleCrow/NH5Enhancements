// NH5 Enhancements - part of AI Aggression (2026-12-27, tester
// ). A desperate driver weighs what he sees once a second: wait, a hard move, or drive through. Numbers only, no game types: tested outside the game (tools/test_decision.cs). Used by Desperation.cs.
using System;
using System.Globalization;

namespace H5PitRoad
{
	internal static class Decision
	{
		internal const int WAIT = 0, MOVE = 1, DUMP = 2;
		internal struct Facts
		{
			public float need, progress; public int lapsLeft;                                // what is at stake 0..1 / how far into the race 0..1
			public bool rival, first, inside;                                                // the car ahead is the one he must beat / leads, and he needs the win / he is in as they run now
			public float hurt, tires, hisHurt, hisTires;                                     // worst damage 0..1, rubber left on the worst tire 0..1
			public float hard, rage, friend, luck;                                           // character 0.7..1.35 / anger at him 0..1 / friendship 0..1 / the mood of the moment -1..1
			public float since; public int tried, dumped;                                    // s since his last move / moves on this car so far / drivers he has put out of the way in this race
			public bool fast;                                                                // more than 170 mph: contact ends in a big wreck
		}
		internal struct Result { public int what; public float move, dump, moveAt, dumpAt, urge; }
		private static readonly float[] Shift = { 0f, 0.10f, 0f, -0.08f };                    // by AI Aggression

		internal static Result Make(Facts f, int level)
		{
			Result r = new Result(); float p = Clamp(f.progress), shift = Shift[Math.Max(0, Math.Min(3, level))]; bool must = f.rival || f.first;
			r.urge = Clamp(f.need) * (0.1f + 0.9f * (float)Math.Pow(p, 1.5));
			// his own car: a hurt car or worn tires make contact a gamble; with nothing left to lose he cares less
			float own = (0.8f * Clamp(f.hurt) + 2f * Math.Max(0f, 0.35f - Clamp(f.tires))) * (1f - 0.6f * r.urge);
			// the other car: hurt or on worn tires, he gets by without contact
			float his = Clamp(f.hisHurt) + 0.6f * Math.Max(0f, Clamp(f.tires) - Clamp(f.hisTires));
			float both = -own - (f.inside ? 0.08f : 0f) + (f.lapsLeft <= 2 ? 0.1f : 0f) - 0.35f * Clamp(f.friend) + 0.08f * Math.Max(-1f, Math.Min(1f, f.luck)) - 0.6f * (float)Math.Exp(-Math.Max(0f, f.since) / 60f);
			float type = Math.Max(-0.3f, Math.Min(0.35f, f.hard - 1f));
			float again = 0.05f * Math.Min(2, f.tried) - 0.08f * Math.Max(0, f.tried - 2);      // twice he gets more upset, then he sees that it does not work
			r.move = r.urge * (must ? 0.95f : 0.65f) + both + 0.3f * type + 0.15f * Clamp(f.rage) + again - 0.15f * his;
			r.dump = r.urge * (must ? 1f : 0.7f) + both + 0.6f * type + 0.25f * Clamp(f.rage) + again - 0.5f * his - 0.2f * f.dumped - (f.fast ? 0.08f : 0f);
			r.moveAt = 0.5f + shift; r.dumpAt = 0.8f + shift;
			r.what = r.urge >= 0.5f && r.dump >= r.dumpAt ? DUMP : r.urge >= 0.2f && r.move >= r.moveAt ? MOVE : WAIT;
			return r;
		}

		// for the log
		internal static string Tell(Facts f, Result r)
		{
			string s = (r.what == DUMP ? "dump " + N(r.dump) + " of " + N(r.dumpAt) : "move " + N(r.move) + " of " + N(r.moveAt)) + ": urge " + P(r.urge) + ", his car " + P(f.hurt) + " damaged, tires " + P(f.tires) + "; the other " + P(f.hisHurt) + ", " + P(f.hisTires) + ", character " + N(f.hard);
			if (f.rage > 0.05f) s += ", angry " + P(f.rage); if (f.friend > 0.05f) s += ", friend " + P(f.friend); if (f.tried > 0) s += ", " + f.tried + " tries before"; if (f.dumped > 0) s += ", dumped " + f.dumped + " already";
			return s;
		}
		private static float Clamp(float x) { return x > 0f ? Math.Min(1f, x) : 0f; }
		private static string N(float x) { return x.ToString("0.00", CultureInfo.InvariantCulture); }
		private static string P(float x) { return (x * 100f).ToString("0", CultureInfo.InvariantCulture) + "%"; }
	}
}
