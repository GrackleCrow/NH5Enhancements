// NH5 Enhancements - 2026-12-30, tester
// Heat 5 loads the pictures of about 190 drivers again then (PersonaAssetWarehouse.LoadAssetsForLeague), one after the other, and waits for the next frame three to five times for each. At its start that runs at full speed (1.2 s a series);
// once the menu has been there the game holds itself to 60 frames a second (LoadUIScene), and the same work takes 4.6 s a series. So the limit is off while it changes the season, and only then: from the choice until the main menu is there.
using System;
using UnityEngine;

namespace H5PitRoad
{
	internal static class SeasonLoad
	{
		private const float MOST = 120f;      // seconds; then the limit comes back whatever happens
		private static bool s_on, s_late; private static int s_target, s_vsync, s_frames, s_errors; private static float s_since;

		// every frame
		internal static void Tick()
		{
			if (s_errors > 3) return;
			try
			{
				bool now = ApplicationState.isInstantiated && ApplicationState.IsSwitchingGameYear();
				if (!now) { s_late = false; if (s_on) End("done"); return; }
				if (s_late || (!s_on && Fsr3.Capped)) return;      // the race's frame cap is let go 2 s after a race: it puts its own values back first
				if (!s_on) { s_on = true; s_since = Time.realtimeSinceStartup; s_frames = 0; s_target = Application.targetFrameRate; s_vsync = QualitySettings.vSyncCount; }
				else
				{
					if (Application.targetFrameRate != -1) s_target = Application.targetFrameRate;      // the game has set its own again
					if (QualitySettings.vSyncCount != 0) s_vsync = QualitySettings.vSyncCount;
				}
				s_frames++;
				if (Time.realtimeSinceStartup - s_since > MOST) { s_late = true; End("not done after " + MOST + " s"); return; }
				if (Application.targetFrameRate != -1) Application.targetFrameRate = -1;
				if (QualitySettings.vSyncCount != 0) QualitySettings.vSyncCount = 0;
			}
			catch (Exception ex) { s_errors++; if (s_on) try { End("stopped"); } catch (Exception) { } Entrypoint.Log("season change: " + ex); }
		}

		private static void End(string how)
		{
			s_on = false; if (Application.targetFrameRate == -1) Application.targetFrameRate = s_target; if (QualitySettings.vSyncCount == 0) QualitySettings.vSyncCount = s_vsync;
			float t = Math.Max(0.01f, Time.realtimeSinceStartup - s_since);
			Entrypoint.Log("season change: " + how + ", " + t.ToString("0.0") + " s, " + s_frames + " frames, " + (s_frames / t).ToString("0") + " a second without the game's limit (limit " + s_target + ", V-Sync " + s_vsync + " again)");
		}
	}
}
