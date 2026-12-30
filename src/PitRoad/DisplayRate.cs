// Frame Cap = Match Display (2026-12-30, tester): how many pictures a second the screen shows. Read again every few seconds, the window can be moved to another screen.
using System;
using UnityEngine;

namespace H5PitRoad
{
	internal static class DisplayRate
	{
		private static float s_at = -99f; private static int s_rate = 60;
		internal static int Now
		{
			get
			{
				float t = Time.realtimeSinceStartup; if (t - s_at < 5f) return s_rate;
				s_at = t; s_rate = Round(Screen.currentResolution.refreshRate); return s_rate;
			}
		}
		// Windows cuts 59.94 and 143.97 down to 59 and 143; 0 or 1 = the driver does not say
		internal static int Round(int hz)
		{
			if (hz < 24 || hz > 1000) return 60;
			return hz == 29 || hz == 59 || hz == 74 || hz == 89 || hz == 119 || hz == 143 || hz == 164 || hz == 239 ? hz + 1 : hz;
		}
	}
}
