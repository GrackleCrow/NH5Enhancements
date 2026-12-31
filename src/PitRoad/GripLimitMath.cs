// The arithmetic of GripLimit.cs, by itself so that tools/test_grip_limit.cs can check it without the game.
using System;

namespace H5PitRoad
{
	internal static class GripLimitMath
	{
		internal const float ENGINE = 10000f, LB = 4.4482f, MOST = 3f, STEADY = 12f, SIDEWAYS = 25f;      // the engine's own limit in newton; degrees between where the car points and where it goes

		// What one wheel may push MORE than the engine's 10000 N. grip = how much more the tires grip than Heat 5's; axle = load on both wheels of the axle in lb; degrees = how far round the car is.
		// Rear: up to three times as much (336 mph in Talladega's banking asks 5500 lb of every tire), never more than the tires grip. Front: only as far as the load on it goes with it, so that turning in hard cannot tip the car. Gone when the car is sideways:
		// tires with that much grip dig in there and roll it over.
		internal static float Extra(bool front, float grip, float axle, float degrees)
		{
			if (!(grip > 1.01f) || !(axle >= 0f)) return 0f;
			float f = Math.Min(MOST, grip); if (front) f = Math.Max(1f, Math.Min(f, 0.9f * axle * LB / ENGINE));
			float round = Math.Abs(degrees), keep = round <= STEADY ? 1f : round < SIDEWAYS ? (SIDEWAYS - round) / (SIDEWAYS - STEADY) : 0f;      // not a number: 0
			return ENGINE * (f - 1f) * keep;
		}
	}
}
