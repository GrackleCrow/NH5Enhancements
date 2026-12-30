using System;
using MGI;
using MGI.GameState;
using MGI.UI.ElementControllers.MachElementControllers;

namespace H5Horsepower
{
	// What Heat 5's own settings on the Gameplay page say, for the rows of ours that do nothing without them. tester 2026-12-28.
	// All pages are built when the options open, so the choice on the page counts from the moment it is made, not only once it is saved; before that, or when it cannot be read, what is saved. In doubt a row stays usable.
	internal static partial class DrivingRow
	{
		private static int s_readAt = -999, s_said; private static bool s_flags = true, s_stages = true, s_hats = true, s_damage = true;

		// yellow flags for wrecks (none and black flags only: race control never calls one)
		internal static bool Yellows { get { ReadGame(); return s_flags; } }
		// any caution, also the one at the end of a stage
		internal static bool AnyYellow { get { ReadGame(); return s_flags || s_stages; } }
		// a yellow for a wreck in a race with stages
		internal static bool StageYellows { get { ReadGame(); return s_flags && s_stages; } }
		// Car Identifiers: the game draws no nameplate when they are off
		internal static bool Hats { get { ReadGame(); return s_hats; } }

		// Damage: light or full
		internal static bool Damage { get { ReadGame(); return s_damage; } }

		private static void ReadGame()
		{
			int now = UnityEngine.Time.frameCount; if (now >= s_readAt && now - s_readAt < 6) return; s_readAt = now;
			bool flags = true, stages = true, hats = true, damage = true;
			try
			{
				TrackSettings.Data t = GSProxy.gameState.GetTrackSettingsData(); Settings.Data s = GSProxy.playerState.GetSettingsData();
				damage = OnPage("Damage", t.damage) != TrackSettingsConfig.DamageSettings.NO_DAMAGE;
				flags = OnPage("Flags", t.flag) >= TrackSettingsConfig.FlagSettingsType.ALL_FLAGS; stages = OnPage("Stages", t.enableStages) == TrackSettingsConfig.EnableStagesType.ENABLED; hats = OnPage("Car Identifiers", s.carHats) != Settings.CarHatSetting.OFF;
			}
			catch (Exception ex) { if (s_said++ < 3) Entrypoint.Log("driving options: the game's own settings: " + ex.Message); }
			if (flags != s_flags || stages != s_stages || hats != s_hats || damage != s_damage) Entrypoint.Log("driving options: the game's settings: yellow flags " + (flags ? "on" : "off") + ", stages " + (stages ? "on" : "off") + ", damage " + (damage ? "on" : "off") + ", car identifiers " + (hats ? "on" : "off"));
			s_flags = flags; s_stages = stages; s_hats = hats; s_damage = damage;
		}
		private static T OnPage<T>(string id, T saved)
		{
			MachBasicVerticalListController c = Gameplay.ctrl; if (c == null || UnityEngine.Time.frameCount <= Gameplay.initFrame) return saved;
			try { return c.GetPayloadById<T>(id); } catch (Exception ex) { if (s_said++ < 3) Entrypoint.Log("driving options: '" + id + "' on the page: " + ex.Message + ", the saved one counts"); return saved; }
		}
	}
}
