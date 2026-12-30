// AI cars with a lot of tire grip do not tip over when they slide sideways.
// 2026-12-28, a mod tester. The centre of gravity sits about 14.5 inches up (Chassis.cm_height 9 + ride 5) on a track of 60.5, so a
// car sliding sideways goes over once its tires hold more than about 2.1 times its weight. Heat 5's AI tires have 1.25 to 1.46; Tire Grip (Auto at 200% power: x1.59) lifts that to 2 and more.
// Crash Limiter only looks at contacts. Here: the further an AI car is round, the more of the added grip goes, down to what Heat 5 gives. Straight ahead and in a normal corner nothing changes.
// The lever is the one of AiMistakes.cs (+0x1530), which works on the AI's simple car model. For AI Blowovers, which puts cars on the full model, see Horsepower.Fade.
using System;
using System.Runtime.InteropServices;

namespace H5PitRoad
{
	internal static class SlideGrip
	{
		private const float FROM = 0.30f, FULL = 0.61f;      // 17 and 35 degrees sideways: a normal corner stays under 10
		private static int s_errors, s_said; private static IntPtr s_rc; private static bool s_dirt; private static readonly bool[] s_on = new bool[AiMistakes.MAX_AI];

		// before every physics step, after everything else that uses the lever
		internal static void Step(IntPtr b, bool live, IntPtr h)
		{
			if (s_errors > 3 || !live || b == IntPtr.Zero || h == IntPtr.Zero || !AiMistakes.IsRace(b)) return;
			float g = H5Horsepower.Horsepower.AiGrip; if (g < 1.05f) return;
			try
			{
				IntPtr rc = Marshal.ReadIntPtr(b, AiMistakes.RVA_RACE_CONTROL); if (rc != s_rc) { s_rc = rc; s_said = 0; s_dirt = AiMistakes.Dirt(); Array.Clear(s_on, 0, s_on.Length); }
				if (s_dirt) return;      // there the cars corner sideways, and the ground gives way before they tip
				IntPtr mine = Marshal.ReadIntPtr(h, 0x18), myCar = Marshal.ReadIntPtr(h, 0x48);
				for (int i = 0; i < AiMistakes.MAX_AI; i++)
				{
					IntPtr ai = Marshal.ReadIntPtr(b, AiMistakes.RVA_AI + i * 8); if (ai == IntPtr.Zero || ai == mine || !AiMistakes.IsAi(b, ai) || Marshal.ReadInt32(ai, Eng.Num) != i) continue;
					IntPtr car = Marshal.ReadIntPtr(ai, Eng.Car); if (car == IntPtr.Zero || car == myCar) continue;
					float slip = Math.Abs(AiMistakes.Slip(car)); if (slip > Math.PI / 2) slip = (float)Math.PI - slip;      // backwards is not sideways
					if (!(slip > FROM)) { s_on[i] = false; continue; }
					bool done = AiMistakes.Lower(b, car, Share(g, slip));
					if (!s_on[i]) { s_on[i] = true; if (s_said++ < 30) Entrypoint.Log("slide grip: car " + i + " is sideways at " + (PitRoad.F(car, Eng.V) * 2.25f).ToString("0") + " mph, " + (done ? "grip x" + g.ToString("0.00") + " fades to Heat 5's" : "grip is low already, or this track has no lever")); }
				}
			}
			catch (Exception ex) { s_errors++; Entrypoint.Log("slide grip: step failed" + (s_errors > 3 ? " (part is off now)" : "") + ": " + ex); }
		}

		// the share of its grip a car keeps, slip in radians 0..pi/2
		internal static float Share(float g, float slip) { float t = Math.Max(0f, Math.Min(1f, (slip - FROM) / (FULL - FROM))); return 1f + (1f / g - 1f) * t; }
	}
}
