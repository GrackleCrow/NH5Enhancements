// More engine power needs tires that can push harder than Heat 5 ever lets them. 2026-12-30 tester, Talladega at 500 % power: "the super speedways with super power is still too loose", "i just spun anyway".
// The recorded spins (SpinLog.cs): no steering, no brake, full gas, and the back comes round. Heat 5 cuts the force of every full-model tire, forward and sideways together, at 10000 N (2248 lb; physimpl 0x18004b821),
// whatever its grip is set to: 4500 lb for the back axle, where 500 % power pushes with 7000 lb at 120 mph. The gas took all of it and nothing was left to hold the back. The wheel has a field of its own, 0 in the
// stock game, that is added to the 10000 N (+0x314); that is all this sets. Your car only (the AI's lite tires do not use it), Daytona and Talladega only, nothing at 100 % power, off with hold_up = off.
using System;
using System.Globalization;
using System.Runtime.InteropServices;

namespace H5PitRoad
{
	internal static class GripLimit
	{
		private const int LOAD = 0x64, EXTRA = 0x314;
		private static IntPtr s_car; private static float s_grip; private static readonly float[] s_load = new float[2]; private static int s_errors;
		internal static float Front, Rear;      // what a wheel may push now, lb (SpinLog)

		// The most load a wheel can carry, one number in the engine for every car (full model 0x18004ac00, the AI's 0x1800237ff; nothing else reads it)
		// and before that the most your own springs and bump stops can push with: 4000 lb (0x18004a850, full model only). test8 at 336 mph: both right wheels stood at 4250 lb and the car slid up the track, the banking asked for 7900.
		private static readonly int[] CARRY = { 0x82cf4, 0x8540c }; private static readonly float[] CARRY_STOCK = { 22250f, 17800f }, s_carry = new float[2]; private static IntPtr s_carryIn; private static int s_carryErrors;
		[DllImport("kernel32.dll", SetLastError = true)] private static extern bool VirtualProtect(IntPtr addr, UIntPtr size, uint newProtect, out uint oldProtect);
		private static void Carry(IntPtr b, float want)
		{
			if (b != s_carryIn) { s_carryIn = b; CARRY_STOCK.CopyTo(s_carry, 0); } for (int i = 0; i < 2; i++) Carry(b, i, CARRY_STOCK[i] * want);
		}
		private static void Carry(IntPtr b, int i, float want)
		{
			if (want == s_carry[i] || s_carry[i] < 0f) return;
			float now = PitRoad.F(b, CARRY[i]); if (Math.Abs(now - CARRY_STOCK[i]) < 0.5f) { s_carry[i] = CARRY_STOCK[i]; if (want == s_carry[i]) return; }      // the engine was loaded again at the same place
			else if (Math.Abs(now - s_carry[i]) > 0.5f) { s_carry[i] = -1f; Entrypoint.Log("wheel load limit: " + now + " in the engine is not Heat 5's, left alone"); return; }
			IntPtr at = new IntPtr(b.ToInt64() + CARRY[i]); UIntPtr four = new UIntPtr(4); uint old, dummy; if (!VirtualProtect(at, four, 0x04, out old)) throw new InvalidOperationException("the engine's number could not be opened for writing");
			Marshal.WriteInt32(at, BitConverter.ToInt32(BitConverter.GetBytes(want), 0)); VirtualProtect(at, four, old, out dummy); s_carry[i] = want;
			Entrypoint.Log("wheel load limit: " + (i == 0 ? "a wheel can carry " : "your springs can carry ") + (want / GripLimitMath.LB).ToString("0", CultureInfo.InvariantCulture) + " lb (Heat 5: " + (CARRY_STOCK[i] / GripLimitMath.LB).ToString("0", CultureInfo.InvariantCulture) + ")");
		}

		// before every physics step. b = physimpl.dll (checked, Heat 5's), h = the only player's driver
		internal static void Step(IntPtr b, bool live, IntPtr h)
		{
			if (s_carryErrors <= 3 && b != IntPtr.Zero && (live || MGIOptionsHub.IsMultiplayer())) try { Carry(b, live ? H5Horsepower.Horsepower.LoadCap : 1f); } catch (Exception ex) { s_carryErrors++; Entrypoint.Log("wheel load limit: " + ex); }
			if (s_errors > 3 || !live || b == IntPtr.Zero || h == IntPtr.Zero) { s_car = IntPtr.Zero; return; }
			try
			{
				IntPtr car = Marshal.ReadIntPtr(h, 0x48); if (car == IntPtr.Zero) return;
				float grip = H5Horsepower.Horsepower.PushGrip; bool first = car != s_car || grip != s_grip; s_car = car; s_grip = grip;
				if (!(grip > 1.01f)) { Front = Rear = GripLimitMath.ENGINE / GripLimitMath.LB; if (first) for (int i = 0; i < 4; i++) Set(car, i, 0f); return; }
				float deg = AiMistakes.Slip(car) * 57.3f;
				for (int a = 0; a < 2; a++)
				{
					float n = PitRoad.F(car, At(a * 2) + LOAD) + PitRoad.F(car, At(a * 2 + 1) + LOAD); if (!(n >= 0f && n < 40000f)) n = 0f;
					s_load[a] = first ? n : s_load[a] + (n - s_load[a]) * 0.1f;      // the load jumps with every bump
					float x = GripLimitMath.Extra(a == 0, grip, s_load[a], deg), all = (GripLimitMath.ENGINE + x) / GripLimitMath.LB;
					Set(car, a * 2, x); Set(car, a * 2 + 1, x); if (a == 0) Front = all; else Rear = all;
				}
				if (first) Entrypoint.Log("tire push limit: grip x" + grip.ToString("0.00", CultureInfo.InvariantCulture) + ", a back tire may push " + Rear.ToString("0", CultureInfo.InvariantCulture) + " lb, a front tire " + Front.ToString("0", CultureInfo.InvariantCulture) + " lb and more with load (Heat 5: 2248)");
			}
			catch (Exception ex) { s_errors++; Entrypoint.Log("tire push limit: " + ex); }
		}

		private static int At(int wheel) { return Eng.Wheel + wheel * Eng.WheelSize; }
		private static void Set(IntPtr car, int wheel, float x) { Marshal.WriteInt32(car, At(wheel) + EXTRA, BitConverter.ToInt32(BitConverter.GetBytes(x), 0)); }
	}
}
