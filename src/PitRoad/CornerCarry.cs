// Cars at 250 to 340 mph in the banking of Daytona and Talladega. 2026-12-30 tester, 500 % power and 5x draft: "insane wiggle in the turns".
// The corner presses the car down with the square of the speed: 9600 lb at 200 mph, 15600 at 280, 21000 at 330. Springs that carry that are so hard that every edge of the track (it is made of flat pieces) goes
// straight into the tires: recorded in test10, the load jumped by 1000 lb and the turn rate by 9 degrees a second FROM STEP TO STEP, with 3 below 250 mph; the AI cars shook as well. No spring or damper fixes that.
// So the tires get the corner of a 200 mph car and the rest is done here: before every step the direction of the car's speed is turned with its nose, by the part that is over 200 mph. It gets no faster or slower, a
// straight car is left alone, and a car that slides (6 to 15 degrees) gets less and less of it: a wreck stays a wreck. Your car and the AI's alike. Only with more power or draft than Heat 5's, off with hold_up = off.
using System;
using System.Globalization;
using System.Runtime.InteropServices;

namespace H5PitRoad
{
	internal static class CornerCarry
	{
		private const int N = AiMistakes.MAX_AI;      // N = your car
		private static readonly IntPtr[] s_car = new IntPtr[N + 1]; private static readonly float[] s_x = new float[N + 1], s_z = new float[N + 1], s_rate = new float[N + 1], s_vy = new float[N + 1]; private static readonly int[] s_fall = new int[N + 1]; private static int s_tick;
		private static int s_errors; private static bool s_said; private static IntPtr s_rc; internal static float Mine;      // the share your car got last (RideLog)

		// before every physics step, last of all. b = physimpl.dll (checked, Heat 5's), h = the only player's driver
		internal static void Step(IntPtr b, bool live, IntPtr h)
		{
			Mine = 0f; if (s_errors > 3 || !live || b == IntPtr.Zero || h == IntPtr.Zero || !(H5Horsepower.Horsepower.LoadCap > 1.01f)) return;
			try
			{
				IntPtr rc = Marshal.ReadIntPtr(b, AiMistakes.RVA_RACE_CONTROL); if (rc != s_rc) { s_rc = rc; s_said = false; Array.Clear(s_car, 0, N + 1); }
				int tick = PitRoad.Tick(); if (tick < s_tick || tick > s_tick + 2) Array.Clear(s_car, 0, N + 1); s_tick = tick;      // a pause: the noses are somewhere else now
				IntPtr mine = Marshal.ReadIntPtr(h, 0x18), myCar = Marshal.ReadIntPtr(h, 0x48);
				for (int i = 0; i < N; i++)
				{
					IntPtr ai = Marshal.ReadIntPtr(b, AiMistakes.RVA_AI + i * 8); if (ai == IntPtr.Zero || ai == mine || !AiMistakes.IsAi(b, ai) || Marshal.ReadInt32(ai, Eng.Num) != i) { s_car[i] = IntPtr.Zero; continue; }
					IntPtr car = Marshal.ReadIntPtr(ai, Eng.Car); if (car == IntPtr.Zero || car == myCar) { s_car[i] = IntPtr.Zero; continue; }
					One(i, car);
				}
				if (myCar != IntPtr.Zero) Mine = One(N, myCar);
			}
			catch (Exception ex) { s_errors++; Entrypoint.Log("corner carry: " + ex); }
		}

		private static float One(int i, IntPtr car)
		{
			float x = PitRoad.F(car, Eng.FX), z = PitRoad.F(car, Eng.FZ); if (!(x * x + z * z > 0.5f)) { s_car[i] = IntPtr.Zero; return 0f; }      // standing on its nose
			bool first = s_car[i] != car; float angle = first ? 0f : CornerCarryMath.Angle(s_x[i], s_z[i], x, z);
			s_car[i] = car; s_x[i] = x; s_z[i] = z; s_rate[i] = first ? 0f : CornerCarryMath.Rate(s_rate[i], angle); 
			float vx = PitRoad.F(car, Eng.VX), vy = PitRoad.F(car, Eng.VX + 4), vz = PitRoad.F(car, Eng.VX + 8), v = (float)Math.Sqrt(vx * vx + vz * vz);
			float drop = vy - s_vy[i]; s_vy[i] = vy; if (first) { s_fall[i] = 0; return 0f; }
			s_fall[i] = Math.Abs(drop + 9.81f * CornerCarryMath.STEP) < 0.04f ? s_fall[i] + 1 : 0; if (s_fall[i] >= 4) return 0f;      // it falls like a stone: in the air
			if (!(v > CornerCarryMath.REAL) || !(v < 250f) || !(Math.Abs(vy) < 8f)) return 0f;      // flying
			float share = CornerCarryMath.Share(v, AiMistakes.Slip(car)); if (!(share > 0f)) return 0f;
			CornerCarryMath.Turn(ref vx, ref vz, s_rate[i] * share * CornerCarryMath.STEP);
			AiMistakes.Put(car, Eng.VX, vx); AiMistakes.Put(car, Eng.VX + 8, vz); Marshal.WriteInt32(car, AiMistakes.DIRTY, Marshal.ReadInt32(car, AiMistakes.DIRTY) | AiMistakes.DIRTY_VEL);
			if (!s_said) { s_said = true; Entrypoint.Log("corner carry: on, a car over 200 mph here corners with the tires of a 200 mph car"); }
			return share;
		}
	}
}
