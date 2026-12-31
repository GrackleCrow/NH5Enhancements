// The arithmetic of CornerCarry.cs, by itself so that tools/test_corner_carry.cs can check it without the game.
using System;

namespace H5PitRoad
{
	internal static class CornerCarryMath
	{
		internal const float REAL = 89.4f, STEP = 1f / 60f, SMOOTH = 0.15f, MOST = 0.6f;      // 200 mph in m/s; how much of a new turn rate counts at once (0.1 s); rad/s, a corner of 1000 ft at 400 mph
		private const float STEADY = 0.10f, ROUND = 0.26f;                                    // 6 and 15 degrees between where the car points and where it goes

		// the part of the corner the tires do not have to do: what is over 200 mph. slip in rad: nothing for a car that is coming round
		internal static float Share(float v, float slip)
		{
			if (!(v > REAL)) return 0f; float a = Math.Abs(slip), keep = a <= STEADY ? 1f : a < ROUND ? (ROUND - a) / (ROUND - STEADY) : 0f;
			return Math.Min(0.75f, 1f - REAL * REAL / (v * v)) * keep;
		}
		// how far the nose turned from (px, pz) to (nx, nz), rad
		internal static float Angle(float px, float pz, float nx, float nz) { return (float)Math.Atan2(px * nz - pz * nx, px * nx + pz * nz); }
		internal static float Rate(float before, float angle) { float w = angle / STEP; if (!(Math.Abs(w) < 6f)) return 0f; return Math.Max(-MOST, Math.Min(MOST, before + (w - before) * SMOOTH)); }
		// the speed turned by that angle: as fast as before, only the direction changes
		internal static void Turn(ref float vx, ref float vz, float angle) { float c = (float)Math.Cos(angle), s = (float)Math.Sin(angle), x = vx * c - vz * s; vz = vx * s + vz * c; vx = x; }
	}
}
