// NH5 Enhancements - Player Repairs, the numbers only (2026-12-28; test: tools/test_repair.cs). See PlayerRepair.cs
using System;

namespace H5PitRoad
{
	// one race of one car. Zones: 0 radiator, 1 engine, 2 front, 3 rear, 4 left, 5 right; damage 0..1
	internal sealed class RepairMath
	{
		internal const int ZONES = 6, BODY = 0, FULL = 4;                                           // choices: body only, 25, 50, 75, 100 %
		private const float NOISE = 0.001f;
		// tester
		private const int AGES = 8;
		private readonly float[,] part = new float[ZONES, AGES];                                   // damage by how many repairs have worked on it, 0 = new; the last one: that many or more
		internal readonly float[] last = new float[ZONES];                                         // the damage seen last

		internal static float Share(int choice, int zone) { return choice == BODY ? (zone < 2 ? 0f : 1f) : Math.Min(1f, 0.25f * choice); }      // of new damage, this much is repaired
		internal float Left(int zone) { float sum = 0f; for (int a = 0; a < AGES; a++) sum += part[zone, a]; return Math.Min(1f, sum); }

		internal void Clear() { Array.Clear(part, 0, part.Length); Array.Clear(last, 0, ZONES); }

		// true = there was a repair: now[] holds what has to be written back
		internal bool Step(float[] now, int choice)
		{
			bool stop = false;
			for (int k = 0; k < ZONES; k++)
			{
				float z = Math.Max(0f, Math.Min(1f, now[k]));
				if (z > last[k] + NOISE) part[k, 0] += Math.Min(1f - Left(k), z - last[k]);
				else if (z < last[k] - NOISE)                                                       // the engine never heals by itself: the crew was at it
				{
					float s = Share(choice, k), carry = 0f;
					for (int a = 0; a < AGES; a++) { float rest = part[k, a] * (1f - s); part[k, a] = carry; carry = rest; s *= 0.5f; }
					part[k, AGES - 1] += carry;
					z = now[k] = Left(k); stop = true;
				}
				else continue;                                                                      // too little: it adds up
				last[k] = z;
			}
			return stop;
		}
	}
}
