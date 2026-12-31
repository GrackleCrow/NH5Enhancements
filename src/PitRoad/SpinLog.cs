// What your car did in the seconds before it spun, in pit_road.log. 2026-12-30 tester, Talladega at 500 % power after the tire load fix: "i just spun anyway". The log had only the hit on the wall
// afterwards, so whether the throttle, the brakes, the steering or a hit turned the car was a guess. Looks only, changes nothing.
using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace H5PitRoad
{
	internal static class SpinLog
	{
		private const int KEEP = 48, EVERY = 6, MOST = 8; private const float SPUN = 0.61f, STRAIGHT = 0.17f;      // 4.8 s at 60 steps a second; 35 and 10 degrees between where it points and where it goes
		private static readonly string[] s_row = new string[KEEP]; private static int s_at, s_last = -1, s_said, s_calm, s_errors; private static bool s_armed = true; private static IntPtr s_rc;

		private static string N(float x, string f) { return x.ToString(f, CultureInfo.InvariantCulture); }
		private static void Clear() { Array.Clear(s_row, 0, KEEP); s_at = 0; s_calm = 0; s_armed = true; }

		// before every physics step. b = physimpl.dll (checked, Heat 5's), h = the only player's driver
		internal static void Step(IntPtr b, bool live, IntPtr h)
		{
			if (s_errors > 3 || !live || b == IntPtr.Zero || h == IntPtr.Zero) return;
			try
			{
				int tick = PitRoad.Tick(); if (tick >= s_last && tick < s_last + EVERY) return; bool gap = tick < s_last || tick > s_last + 60; s_last = tick;
				IntPtr rc = Marshal.ReadIntPtr(b, AiMistakes.RVA_RACE_CONTROL); if (rc != s_rc) { s_rc = rc; s_said = 0; gap = true; }
				if (gap) Clear();
				IntPtr car = Marshal.ReadIntPtr(h, 0x48); MGIPhysXProvider l = MGIPhysXProvider.GetGlobal(); if (car == IntPtr.Zero || l == null || s_said >= MOST) return;
				if (Marshal.ReadIntPtr(h, 0x28) != Marshal.ReadIntPtr(h, 0x20)) { Clear(); return; }      // the AI drives
				PhysType.LCarPacket p = l.GetCarPacket(Marshal.ReadInt32(h, 0x40)); if (p == null) return;
				float v = Math.Abs(PitRoad.F(car, Eng.V)), slip = AiMistakes.Slip(car);
				s_row[s_at++ % KEEP] = N(v * 2.25f, "0") + " mph | " + N(slip * 57.3f, "0") + " deg | turning " + N(PitRoad.F(car, Eng.Spin) * 57.3f, "0") + " | gas " + N(p.throttle, "0.00") + " | brake " + N(p.wheel_lf.brake_pressure, "0.00") + "/" + N(p.wheel_lr.brake_pressure, "0.00")
					+ " | steer " + N(p.steering, "0.000") + " | gear " + p.gear + " " + N(p.rpm, "0") + " rpm | load" + Four(car, 0x64, "0") + " | wheels faster than the road" + Diff(p) + " | slip" + Slips(p) + " | may push " + N(GripLimit.Front, "0") + "/" + N(GripLimit.Rear, "0");
				if (!s_armed) { s_calm = Math.Abs(slip) < STRAIGHT ? s_calm + 1 : 0; if (s_calm >= 20) Clear(); return; }
				if (Math.Abs(slip) < SPUN || v < 9f) return;
				s_armed = false; s_said++;
				StringBuilder t = new StringBuilder("spin: your car is round, step " + tick + ". Every 0.1 s, oldest first; LF/RF/LR/RR, load in lb:");
				for (int i = 0; i < KEEP; i++) { string r = s_row[(s_at + i) % KEEP]; if (r != null) t.Append("\n   ").Append(r); }
				Entrypoint.Log(t.ToString());
			}
			catch (Exception ex) { s_errors++; Entrypoint.Log("spin log: " + ex); }
		}

		private static string Four(IntPtr car, int off, string f) { string s = ""; for (int i = 0; i < 4; i++) s += (i == 0 ? " " : "/") + N(PitRoad.F(car, Eng.Wheel + i * Eng.WheelSize + off), f); return s; }
		private static string Diff(PhysType.LCarPacket p) { return " " + N(p.wheel_lf.wheel_speed_diff, "0.0") + "/" + N(p.wheel_rf.wheel_speed_diff, "0.0") + "/" + N(p.wheel_lr.wheel_speed_diff, "0.0") + "/" + N(p.wheel_rr.wheel_speed_diff, "0.0"); }
		private static string Slips(PhysType.LCarPacket p) { return " " + N(p.wheel_lf.wheel_slip, "0.00") + "/" + N(p.wheel_rf.wheel_slip, "0.00") + "/" + N(p.wheel_lr.wheel_slip, "0.00") + "/" + N(p.wheel_rr.wheel_slip, "0.00"); }
	}
}
