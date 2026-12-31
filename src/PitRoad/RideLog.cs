// How calm the cars are at speed, in pit_road.log. 2026-12-30 tester, 500 % power and 5x draft: "there is insane wiggle in the turns"; the clip showed an AI car swing from the bottom to the wall and back as well.
// Every 10 s above 200 mph: how much your wheel loads and turn rate jump. And the last 3 s of the AI car just ahead of you when it swerves. Looks only, changes nothing.
using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace H5PitRoad
{
	internal static class RideLog
	{
		private const int KEEP = 30, EVERY = 6, MOST = 4; private const float FAST = 89f, SWERVE = 0.17f;      // 10 degrees a second away from what it turned on average in the second before
		private static readonly string[] s_row = new string[KEEP]; private static int s_at, s_steps, s_said, s_told, s_errors, s_wait; private static double s_load, s_turn, s_most; private static float s_n0, s_w0, s_mean; private static IntPtr s_rc, s_car;
		private static string N(float x, string f) { return x.ToString(f, CultureInfo.InvariantCulture); }

		// before every physics step. b = physimpl.dll (checked, Heat 5's), h = the only player's driver
		internal static void Step(IntPtr b, bool live, IntPtr h)
		{
			if (s_errors > 3 || !live || b == IntPtr.Zero || h == IntPtr.Zero) return;
			try
			{
				IntPtr rc = Marshal.ReadIntPtr(b, AiMistakes.RVA_RACE_CONTROL); if (rc != s_rc) { s_rc = rc; s_said = s_told = s_steps = 0; s_car = IntPtr.Zero; s_load = s_turn = s_most = 0; }
				IntPtr me = Marshal.ReadIntPtr(h, 0x48); if (me == IntPtr.Zero) return; float v = Math.Abs(PitRoad.F(me, Eng.V)); if (v < FAST) { s_n0 = 0f; return; }
				if (Marshal.ReadIntPtr(h, 0x28) != Marshal.ReadIntPtr(h, 0x20)) { s_n0 = 0f; return; }      // the AI drives
				float n = 0f, w = PitRoad.F(me, Eng.Spin); for (int i = 0; i < 4; i++) n += PitRoad.F(me, Eng.Wheel + i * Eng.WheelSize + 0x64);
				if (s_n0 > 0f && n >= 0f && n < 80000f) { s_load += Math.Abs(n - s_n0); s_turn += Math.Abs(w - s_w0); s_most = Math.Max(s_most, Math.Abs(w - s_w0)); s_steps++; } s_n0 = n; s_w0 = w;
				if (s_steps >= 600)
				{
					if (s_said++ < 20) Entrypoint.Log("ride: 10 s above 200 mph, now " + N(v * 2.25f, "0") + " mph: from step to step the load on your wheels jumps by " + (s_load / s_steps).ToString("0", CultureInfo.InvariantCulture) + " lb and the turn rate by " + (s_turn / s_steps * 57.3).ToString("0.0", CultureInfo.InvariantCulture) + " deg/s (most " + (s_most * 57.3).ToString("0", CultureInfo.InvariantCulture) + "), wheels carry " + N(n, "0") + " lb, taken off the tires in the corner " + N(CornerCarry.Mine * 100f, "0") + " %");
					s_steps = 0; s_load = s_turn = s_most = 0;
				}
				Ahead(b, h, me);
			}
			catch (Exception ex) { s_errors++; Entrypoint.Log("ride log: " + ex); }
		}

		private static void Ahead(IntPtr b, IntPtr h, IntPtr me)
		{
			if (s_told >= MOST || ++s_wait < EVERY) return; s_wait = 0; IntPtr mine = Marshal.ReadIntPtr(h, 0x18), best = IntPtr.Zero; float near = 40f, side = 0f; int num = -1;
			for (int i = 0; i < AiMistakes.MAX_AI; i++)
			{
				IntPtr ai = Marshal.ReadIntPtr(b, AiMistakes.RVA_AI + i * 8); if (ai == IntPtr.Zero || ai == mine || !AiMistakes.IsAi(b, ai) || Marshal.ReadInt32(ai, Eng.Num) != i) continue;
				IntPtr car = Marshal.ReadIntPtr(ai, Eng.Car); float ahead, lat; if (car == IntPtr.Zero || car == me || !AiMistakes.Offset(car, me, out ahead, out lat)) continue;
				if (ahead > 2f && ahead < near && Math.Abs(lat) < 15f) { near = ahead; best = car; side = lat; num = i; }
			}
			if (best == IntPtr.Zero) { s_car = IntPtr.Zero; return; }
			float w = PitRoad.F(best, Eng.Spin), v = PitRoad.F(best, Eng.V); if (best != s_car) { s_car = best; Array.Clear(s_row, 0, KEEP); s_at = 0; s_mean = w; }
			s_row[s_at++ % KEEP] = N(v * 2.25f, "0") + " mph | " + N(near, "0.0") + " m ahead, " + N(side, "0.0") + " m beside you | turning " + N(w * 57.3f, "0") + " | " + N(AiMistakes.Slip(best) * 57.3f, "0") + " deg";
			bool swerve = s_at > 10 && v > FAST && Math.Abs(w - s_mean) > SWERVE; s_mean += (w - s_mean) * 0.1f; if (!swerve) return;
			s_told++; StringBuilder t = new StringBuilder("ride: AI car " + num + " swerves. Every 0.1 s, oldest first:");
			for (int i = 0; i < KEEP; i++) { string r = s_row[(s_at + i) % KEEP]; if (r != null) t.Append("\n   ").Append(r); }
			Entrypoint.Log(t.ToString()); s_car = IntPtr.Zero;
		}
	}
}
