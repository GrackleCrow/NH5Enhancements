using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using HarmonyLib;
using UnityEngine;

namespace H5PitSpeed
{
	public static class PitSpeed
	{
		[DllImport("kernel32")]
		private static extern bool VirtualProtect(IntPtr addr, UIntPtr size, uint newProtect, out uint oldProtect);

		private const int RVA_PIT_CACHE = 0x9d9c4, RVA_PIT_CLEAR_IMM = 0x18214, RVA_PIT_ENTRY_MPH = 0xa1360, RVA_PIT_EXIT_MPH = 0xa1364;
		private const int RVA_LINES = 0x9d960, RVA_LINE_COUNT = 0x9d9a0, SEG_SIZE = 0xf8, SEG_SPEED = 0x4c;
		private const int PIT_CLEAR_ORIG = unchecked((int)0xbf800000);
		private const float MPS = 0.44444445f;

		// the row: index 0 = Default
		private static readonly string[] Labels = { "Default", "35 mph", "45 mph", "55 mph", "65 mph", "75 mph", "85 mph", "100 mph", "125 mph", "150 mph", "No Limit" };
		private static readonly float[] Mph = { 0f, 35f, 45f, 55f, 65f, 75f, 85f, 100f, 125f, 150f, 224f };
		private static int s_choice;            // index into Labels
		// 2026-12-14 tester. The engine asks ONE value for both, IPitInfoProvider.GetPitSpeed
		// (native PitInfoGetPitSpeed callback, = CPitInfoProvider.m_pit_speed from calc_pit_speed): pit road AND the pace / start / restart speed. That value now follows the
		// Start/Restart Speed row; pit road itself is set by the engine values (cache, pit-entry reset, entry/exit caps, pit-lane path speeds) and the HUD pop-up.
		// 2026-12-14 tester.
		// Index 0 "Same as Pit Road" (the default) = combined: ONE value for pit road and the pace / start / restart speed, the way Heat 5 itself works, so nothing
		// switches with the flag. Index 1+ = split (the flag switch below). The issue with split: see SplitWarning.
		private static readonly string[] RLabels = { "Same as Pit Road", "Track Default", "35 mph", "45 mph", "55 mph", "65 mph", "75 mph", "85 mph", "100 mph", "125 mph", "150 mph" };
		private static readonly float[] RMph = { -1f, 0f, 35f, 45f, 55f, 65f, 75f, 85f, 100f, 125f, 150f };
		private static int s_restart;
		private const string SplitWarning = "SPLIT pit / restart speed: Heat 5 has ONE limit for pit road and the pace car, so the plugin switches it with the flag. Known issue: "
			+ "a green-flag stop can end in 'Assessing Penalty' (a stall hold) and pit stops under caution run at the restart speed, not the pit road speed. "
			+ "Set Start/Restart Speed to 'Same as Pit Road' to avoid it.";
		private static bool Split { get { return s_restart != 0; } }
		private static bool RestartSet { get { return Split ? s_restart > 1 : s_choice > 0; } }
		private static float RestartMs { get { return Split ? RMph[s_restart] * MPS : WantMs; } }

		private static float WantMph { get { return Mph[s_choice]; } }
		private static float WantMs { get { return Mph[s_choice] * MPS; } }

		// ------------------------------------------------------------------ setting
		private static string CfgPath() { return Path.Combine(Entrypoint.Dir(), "pit_speed.txt"); }

		private static int ReadChoice()
		{
			try
			{
				if (!File.Exists(CfgPath())) return 0;
				foreach (string raw in File.ReadAllLines(CfgPath()))
				{
					string t = raw.Trim();
					int eq = t.IndexOf('=');
					if (t.StartsWith("#") || eq < 0 || t.Substring(0, eq).Trim() != "pit_speed") continue;
					string v = t.Substring(eq + 1).Split('#')[0].Trim().ToLowerInvariant().Replace(" mph", "").Replace("mph", "");
					if (v == "nolimit" || v == "no limit") return Labels.Length - 1;
					float f;
					if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f) && f > 0f)
					{
						int best = 1;
						for (int i = 1; i < Mph.Length; i++) if (Math.Abs(Mph[i] - f) < Math.Abs(Mph[best] - f)) best = i;
						return best;
					}
					return 0;
				}
			}
			catch (Exception ex) { Entrypoint.Log("pit_speed.txt not read: " + ex.Message); }
			return 0;
		}

		private static int ReadRestart()
		{
			try
			{
				if (!File.Exists(CfgPath())) return 0;
				foreach (string raw in File.ReadAllLines(CfgPath()))
				{
					string t = raw.Trim();
					int eq = t.IndexOf('=');
					if (t.StartsWith("#") || eq < 0 || t.Substring(0, eq).Trim() != "restart_speed") continue;
					string v = t.Substring(eq + 1).Split('#')[0].Trim().ToLowerInvariant().Replace("mph", "").Trim();
					if (v == "default") return 1;
					float f;
					if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f) && f > 0f)
					{
						int best = 2;
						for (int i = 2; i < RMph.Length; i++) if (Math.Abs(RMph[i] - f) < Math.Abs(RMph[best] - f)) best = i;
						return best;
					}
					return 0;
				}
			}
			catch (Exception) { }
			return 0;
		}

		private static void SaveKey(string key, string val)
		{
			string[] keep = File.Exists(CfgPath()) ? File.ReadAllLines(CfgPath()) : new string[0];
			System.Collections.Generic.List<string> l = new System.Collections.Generic.List<string>();
			foreach (string s in keep) { string t = s.Trim(); if (!(t.StartsWith(key) && t.Contains("="))) l.Add(s); }
			if (l.Count == 0)
			{
				l.Add("# NH5 Enhancements pit speed (also in Options > Driving > PIT ROAD AND CAUTIONS). pit_speed = default | 35 ... 150 (mph) | nolimit");
				l.Add("# restart_speed = same (default: pit road and start/restart use ONE speed, as in Heat 5 itself) | default (the track's own) | 35 ... 150 (mph)");
				l.Add("# Anything but 'same' SPLITS them. Known issue when split: a green-flag pit stop can end in 'Assessing Penalty' (stall hold), and pit stops");
				l.Add("# under caution run at the restart speed. 'same' has neither problem. With pit_speed = nolimit and 'same', the pace car has no limit either.");
			}
			l.Add(key + " = " + val);
			File.WriteAllLines(CfgPath(), l.ToArray());
		}

		private static void SaveChoice(int v)
		{
			SaveKey("pit_speed", v == 0 ? "default" : (v == Labels.Length - 1 ? "nolimit" : Mph[v].ToString("0", CultureInfo.InvariantCulture)));
		}

		// ------------------------------------------------------------------ install
		public static void Install(Harmony h)
		{
			s_choice = ReadChoice();
			s_restart = ReadRestart();
			Entrypoint.Log("pit road speed: " + Labels[s_choice] + ", start / restart speed: " + RLabels[s_restart]);
			if (Split) Entrypoint.Log(SplitWarning);
			// which pit penalty / warning the engine raises (speed exceeded, pit closed, wrong lane ...), with the limit at that moment
			MethodInfo ve = AccessTools.Method(AccessTools.TypeByName("DLLBridge+CEventSys"), "NotifyViewportEvent");
			if (ve != null) h.Patch(ve, new HarmonyMethod(typeof(PitSpeed), "BeforeViewportEvent"));
			else Entrypoint.Log("viewport events: not found");
			MethodInfo hud = AccessTools.Method(AccessTools.TypeByName("VSPitSpeedWarning"), "Update");
			if (hud != null) h.Patch(hud, null, new HarmonyMethod(typeof(PitSpeed), "AfterHud"));

			MethodInfo gp = AccessTools.Method(typeof(CPitInfoProvider), "NHostData.IPitInfoProvider.GetPitSpeed");
			if (gp != null) h.Patch(gp, null, new HarmonyMethod(typeof(PitSpeed), "AfterGetPitSpeed"));
			else Entrypoint.Log("CPitInfoProvider.GetPitSpeed not found - the HUD keeps the track's number");
			MethodInfo cp = AccessTools.Method(typeof(CPitInfoProvider), "calc_pit_speed");
			if (cp != null) h.Patch(cp, null, new HarmonyMethod(typeof(PitSpeed), "AfterCalc"));
			else Entrypoint.Log("CPitInfoProvider.calc_pit_speed not found - the AI keeps the track's speed");
			// H5 Core guide: look for other mods' hooks on the methods this feature owns and say whose they are. They are kept: a track's own pit speed
			// (track loader slot.txt / H5TL.Plugins track_pit.txt, on calc_pit_speed) is what "Default" means here, and a non-Default choice is applied after it.
			foreach (MethodBase m in new MethodBase[] { gp, cp, hud })
			{
				try
				{
					Patches pi = m == null ? null : Harmony.GetPatchInfo(m);
					if (pi == null) continue;
					foreach (string owner in pi.Owners)
						if (owner != h.Id && owner != "h5.allstarqualifying") Entrypoint.Log("pit speed: " + m.DeclaringType.Name + "." + m.Name + " is also hooked by '" + owner + "' (kept: this plugin's choice is applied after it)");
				}
				catch (Exception) { }
			}

			// 2026-12-14 tester test: HUD / penalty fine but the speed on pit road while the AI drives YOUR car (pit assist) was still the track's old speed: the AI table's
			// pit_speed is also what the native AI controller (player assist included) reads, set when the race's AI settings are built -> change it there too.
			MethodInfo aj = AccessTools.Method(typeof(MGIProviderManager), "adjust_ai_settings");
			if (aj != null) h.Patch(aj, null, new HarmonyMethod(typeof(PitSpeed), "AfterAiSettings"));
			else Entrypoint.Log("MGIProviderManager.adjust_ai_settings not found - pit assist keeps the track's speed");

			// the engine may only be asked once the race-day overlay is open (H5AllStarQualifying, 2026-12-07: earlier = native crash)
			MethodInfo ov = AccessTools.Method(AccessTools.TypeByName("RaceDayOverlay"), "on_activate");
			if (ov != null) h.Patch(ov, null, new HarmonyMethod(typeof(PitSpeed), "AfterRaceDay"));
			else Entrypoint.Log("RaceDayOverlay.on_activate not found - the engine limit is not changed");
			UnityEngine.SceneManagement.SceneManager.sceneLoaded += (sc, mode) =>
			{
				if (mode == UnityEngine.SceneManagement.LoadSceneMode.Single) { s_engineUp = false; try { Restore(); } catch (Exception) { } }
			};

			AddRow(h);
		}

		// Options > Driving row (own hook); if that screen's code is not what it expects, Options > Display through the loader's GfxOptions
		private static void AddRow(Harmony h)
		{
			Func<int> get = () => s_choice;
			Action<int> set = v =>
			{
				s_choice = Math.Max(0, Math.Min(Labels.Length - 1, v));
				SaveChoice(s_choice);
				Entrypoint.Log("pit road speed set to " + Labels[s_choice]);
			};
			try
			{
				Func<int> rget = () => s_restart;
				Action<int> rset = v =>
				{
					s_restart = Math.Max(0, Math.Min(RLabels.Length - 1, v));
					SaveKey("restart_speed", s_restart == 0 ? "same" : s_restart == 1 ? "default" : RMph[s_restart].ToString("0", CultureInfo.InvariantCulture));
					Entrypoint.Log("start / restart speed set to " + RLabels[s_restart]);
					if (Split) Entrypoint.Log(SplitWarning);
				};
				if (H5Horsepower.DrivingRow.Install(h, "   Pit Road Speed", "Pit Road Speed", Labels, get, set))
				{
					H5Horsepower.DrivingRow.Needs("Pit Exit Driving", () => H5PitRoad.PitRoad.Choice != 0);
					H5Horsepower.DrivingRow.Needs("Pit Speeding Tolerance", () => H5PitRoad.PitRoad.Choice == 2 && s_choice != Labels.Length - 1);      // No Limit: nothing to go over
					H5Horsepower.DrivingRow.Needs("Pit Exit Speeding Penalty", () => H5PitRoad.PitRoad.Choice == 2 && H5PitRoad.PitRoad.Exit == 0 && s_choice != Labels.Length - 1);
					H5Horsepower.DrivingRow.Install(h, "   Start/Restart Speed", "Start/Restart Speed", RLabels, rget, rset);
					H5Horsepower.DrivingRow.Install(h, "   Pit Road Driving", "Pit Road Driving", H5PitRoad.PitRoad.Labels, () => H5PitRoad.PitRoad.Choice, v => H5PitRoad.PitRoad.Set(v));
					H5Horsepower.DrivingRow.Install(h, "   Pit Exit Driving", "Pit Exit Driving", H5PitRoad.PitRoad.ExitLabels, () => H5PitRoad.PitRoad.Exit, v => H5PitRoad.PitRoad.SetExit(v));
					H5Horsepower.DrivingRow.Install(h, "   Pit Exit Speeding Penalty", "Pit Exit Speeding Penalty", H5PitRoad.PitRoad.PenaltyLabels, () => H5PitRoad.PitRoad.ExitPenalty, v => H5PitRoad.PitRoad.SetExitPenalty(v));
					H5Horsepower.DrivingRow.Install(h, "   Pit Speeding Tolerance", "Pit Speeding Tolerance", H5PitRoad.PitRoad.ToleranceLabels, () => H5PitRoad.PitRoad.ToleranceChoice, v => H5PitRoad.PitRoad.SetTolerance(v));
					H5Horsepower.DrivingRow.Install(h, "   Caution Driving", "Caution Driving", H5PitRoad.CautionDrive.CautionLabels, () => H5PitRoad.CautionDrive.Caution, v => H5PitRoad.CautionDrive.SetCaution(v));
					H5Horsepower.DrivingRow.Install(h, "   Caution Replay", "Caution Replay", H5PitRoad.CautionReplay.Labels, () => H5PitRoad.CautionReplay.Setting, v => H5PitRoad.CautionReplay.Set(v));
					H5Horsepower.DrivingRow.Install(h, "   Replay Length", "Replay Length", H5PitRoad.CautionReplay.LengthLabels, () => H5PitRoad.CautionReplay.Length, v => H5PitRoad.CautionReplay.SetLength(v));
					H5Horsepower.DrivingRow.Install(h, "   On-Board Camera", "On-Board Camera", H5PitRoad.CautionReplay.BoardLabels, () => H5PitRoad.CautionReplay.Board, v => H5PitRoad.CautionReplay.SetBoard(v));
					H5Horsepower.DrivingRow.Install(h, "   Last Lap Wreck", "Last Lap Wreck", H5PitRoad.CautionReplay.WreckLabels, () => H5PitRoad.CautionReplay.Wreck, v => H5PitRoad.CautionReplay.SetWreck(v));
					H5Horsepower.DrivingRow.Needs("Last Lap Wreck", () => H5PitRoad.CautionReplay.Setting == 1);      // On: also the finish
					H5Horsepower.DrivingRow.Install(h, "   Crash Limiter", "Crash Limiter", H5PitRoad.CrashLift.Labels, () => H5PitRoad.CrashLift.Setting, v => H5PitRoad.CrashLift.Set(v));
					H5Horsepower.DrivingRow.Needs("On-Board Camera", () => H5PitRoad.CautionReplay.ShowsWrecks && H5PitRoad.CautionReplay.Length != 0);
					H5Horsepower.DrivingRow.Needs("Caution Driving", () => H5Horsepower.DrivingRow.AnyYellow);      // the game's own Flags setting: no yellows, nothing to drive under, no restart
					H5Horsepower.DrivingRow.Needs("Restart Driving", () => H5Horsepower.DrivingRow.AnyYellow);
					H5Horsepower.DrivingRow.Needs("Last Lap Cautions", () => H5Horsepower.DrivingRow.Yellows);
					H5Horsepower.DrivingRow.Install(h, "   Caution Calls", "Caution Calls", H5PitRoad.SmartCaution.Labels, () => H5PitRoad.SmartCaution.Setting, v => H5PitRoad.SmartCaution.Set(v));
					H5Horsepower.DrivingRow.Needs("Caution Calls", () => H5Horsepower.DrivingRow.Yellows);
					H5Horsepower.DrivingRow.Install(h, "   Racing to the Line", "Racing to the Line", H5PitRoad.RaceBack.Labels, () => H5PitRoad.RaceBack.Setting, v => H5PitRoad.RaceBack.Set(v));
					H5Horsepower.DrivingRow.Needs("Racing to the Line", () => H5Horsepower.DrivingRow.Yellows);
					H5Horsepower.DrivingRow.Install(h, "   Pace Lap", "Pace Lap", H5PitRoad.PaceLap.Labels, () => H5PitRoad.PaceLap.Setting, v => H5PitRoad.PaceLap.Set(v));
					H5Horsepower.DrivingRow.Needs("Replay Length", () => H5PitRoad.CautionReplay.ShowsWrecks);
					H5Horsepower.DrivingRow.Install(h, "   Last Lap Cautions", "Last Lap Cautions", H5PitRoad.LastLap.Labels, () => H5PitRoad.LastLap.Setting, v => H5PitRoad.LastLap.Set(v));
					H5Horsepower.DrivingRow.Install(h, "   Stage Cautions", "Stage Cautions", H5PitRoad.StageCaution.Labels, () => H5PitRoad.StageCaution.Setting, v => H5PitRoad.StageCaution.Set(v));
					H5Horsepower.DrivingRow.Needs("Stage Cautions", () => H5Horsepower.DrivingRow.StageYellows);
					H5Horsepower.DrivingRow.Install(h, "   Stage Laps", "Stage Laps", H5PitRoad.StageCaution.LengthLabels, () => H5PitRoad.StageCaution.Length, v => H5PitRoad.StageCaution.SetLength(v));
					H5Horsepower.DrivingRow.Needs("Stage Laps", () => H5Horsepower.DrivingRow.StageYellows);
					H5Horsepower.DrivingRow.Install(h, "   Start Formation", "Start Formation", H5PitRoad.StartFormation.Labels, () => H5PitRoad.StartFormation.Setting, v => H5PitRoad.StartFormation.Set(v));
					H5Horsepower.DrivingRow.Install(h, "   Road Course Pole", "Road Course Pole", H5PitRoad.StartFormation.PoleLabels, () => H5PitRoad.StartFormation.Pole, v => H5PitRoad.StartFormation.SetPole(v));
					H5Horsepower.DrivingRow.Needs("Road Course Pole", () => H5PitRoad.StartFormation.Setting != 1);      // single file has no side
					H5Horsepower.DrivingRow.Install(h, "   Choose Rule", "Choose Rule", H5PitRoad.ChooseCone.Labels, () => H5PitRoad.ChooseCone.Setting, v => H5PitRoad.ChooseCone.Set(v));
					H5Horsepower.DrivingRow.Needs("Choose Rule", () => H5Horsepower.DrivingRow.AnyYellow);      // no cautions, no restarts
					H5Horsepower.DrivingRow.Install(h, "   AI DNFs", "AI DNFs", H5PitRoad.AiDnf.Labels, () => H5PitRoad.AiDnf.Setting, v => H5PitRoad.AiDnf.Set(v));
					H5Horsepower.DrivingRow.Install(h, "   Damage Policy", "Damage Policy", H5PitRoad.AiDnf.PolicyLabels, () => H5PitRoad.AiDnf.Policy, v => H5PitRoad.AiDnf.SetPolicy(v));
					H5Horsepower.DrivingRow.Install(h, "   Repair After Garage", "Repair After Garage", H5PitRoad.AiDnf.FinishLabels, () => H5PitRoad.AiDnf.Finish, v => H5PitRoad.AiDnf.SetFinish(v));
					H5Horsepower.DrivingRow.Needs("Repair After Garage", () => H5PitRoad.AiDnf.Garage);      // 2017-2024: nobody comes back from there
					H5Horsepower.DrivingRow.Needs("Damage Policy", () => H5PitRoad.AiDnf.Setting > 0);      // nobody drops out, nobody comes back
					H5Horsepower.DrivingRow.Install(h, "   Player Repairs", "Player Repairs", H5PitRoad.PlayerRepair.Labels, () => H5PitRoad.PlayerRepair.Setting, v => H5PitRoad.PlayerRepair.Set(v));
					H5Horsepower.DrivingRow.Needs("Player Repairs", () => H5Horsepower.DrivingRow.Damage);      // the game's own Damage setting
					H5Horsepower.DrivingRow.Install(h, "   AI Pit Strategy", "AI Pit Strategy", H5PitRoad.PitStrategy.Labels, () => H5PitRoad.PitStrategy.Setting, v => H5PitRoad.PitStrategy.Set(v));
					H5Horsepower.DrivingRow.Install(h, "   Restart Driving", "Restart Driving", H5PitRoad.CautionDrive.RestartLabels, () => H5PitRoad.CautionDrive.Restart, v => H5PitRoad.CautionDrive.SetRestart(v));
					return;
				}
			}
			catch (Exception ex) { Entrypoint.Log("driving options not hooked: " + ex.Message); }
			Type go = Loader.T("H5TrackLoader.GfxOptions"), o = Loader.T("H5TrackLoader.GfxOption");
			MethodInfo add = go == null ? null : go.GetMethod("Add", BindingFlags.Public | BindingFlags.Static);
			if (o == null || add == null)
			{
				Entrypoint.Log("no in-game row - edit pit_speed.txt instead");
				return;
			}
			object row = Activator.CreateInstance(o);
			o.GetField("id").SetValue(row, "   Pit Road Speed");
			o.GetField("title").SetValue(row, "Pit Road Speed");
			o.GetField("choices").SetValue(row, Labels);
			o.GetField("get").SetValue(row, get);
			o.GetField("set").SetValue(row, set);
			add.Invoke(null, new object[] { h, row });
			Entrypoint.Log("Options > Display > Pit Road Speed row added (fallback)");
		}

		// ------------------------------------------------------------------ the game's side: HUD number and AI speed
		// 2026-12-14 tester: restart + pit speeds right, but a pit road PENALTY under green -> the speeding check reads GetPitSpeed too. It follows the flag like the
		// engine limit: green = Pit Road Speed, yellow = Start/Restart Speed (game units, mph x 0.4444).
		private static void AfterGetPitSpeed(ref float __result)
		{
			if (s_choice == 0 && !RestartSet) return;
			// the engine asks this from its own thread (native PitInfoGetPitSpeed callback), where the game's flag object can't be read -> the flag Tick saw last
			float before = __result;
			if (s_green) { if (s_choice > 0) __result = WantMs; }
			else if (RestartSet) __result = RestartMs;
			if (__result != s_lastAsked && s_askLogs < 12) { s_askLogs++; s_lastAsked = __result; Entrypoint.Log("GetPitSpeed asked (thread " + System.Threading.Thread.CurrentThread.ManagedThreadId + ", " + (s_green ? "green" : "yellow") + "): " + (before / MPS).ToString("0", CultureInfo.InvariantCulture) + " -> " + (__result / MPS).ToString("0", CultureInfo.InvariantCulture) + " mph"); }
		}

		// the pit-speed warning pop-up shows the pit road setting (its number comes from GetPitSpeed, which is now the restart speed)
		private static FieldInfo s_hudText;
		private static void AfterHud(object __instance)
		{
			if (s_choice == 0 && !RestartSet) return;
			try
			{
				if (s_hudText == null) s_hudText = AccessTools.Field(__instance.GetType(), "m_speed_text");
				object t = s_hudText == null ? null : s_hudText.GetValue(__instance);
				if (t == null) return;
				float mph = s_choice > 0 ? WantMph : (float)Math.Round(PitSpeedOrig / MPS);
				string txt = s_choice == Labels.Length - 1 ? "No limit" : ((int)Math.Round(mph)).ToString(CultureInfo.InvariantCulture) + " mph";
				t.GetType().GetProperty("text").SetValue(t, txt, null);
			}
			catch (Exception) { }
		}

		private static int s_veLogs;
		private static void BeforeViewportEvent(object[] __args)
		{
			try
			{
				int e = Convert.ToInt32(__args[1]);
				if (e > 5 || s_veLogs++ > 40) return;
				IntPtr mod = EngineFile.Find();
				float cache = mod == IntPtr.Zero ? -1f : ReadF(mod, RVA_PIT_CACHE);
				Entrypoint.Log("PIT EVENT " + __args[1] + " (viewport " + __args[0] + "), flag " + Flag() + ", engine limit " + (cache / MPS).ToString("0.0", CultureInfo.InvariantCulture) + " mph, entry/exit caps "
					+ (mod == IntPtr.Zero ? "?" : ReadF(mod, RVA_PIT_ENTRY_MPH).ToString("0", CultureInfo.InvariantCulture) + " / " + ReadF(mod, RVA_PIT_EXIT_MPH).ToString("0", CultureInfo.InvariantCulture)));
			}
			catch (Exception ex) { Entrypoint.Log("viewport event log failed: " + ex.Message); }
		}

		private static float PitSpeedOrig = 45f * MPS;   // the track's own pit speed (game units), from calc_pit_speed

		private static int s_aiLogs;
		private static void AfterAiSettings(D2DConvertedDataWarehouse.AI dst)
		{
			try
			{
				if (dst == null || s_choice == 0) return;
				// 2026-12-14 tester test: writing AI.pit_speed (45 -> 85) also changed the RESTART speed -> that field is not only pit road. Only the pit entry / exit caps
				// of the AI table are raised here (pitentry_max_speed_mph / pitexit_max_speed_mph: never lowered, the track's own stay when they are higher).
				float en = dst.pitentry_max_speed_mph, ex = dst.pitexit_max_speed_mph;
				if (WantMph > dst.pitentry_max_speed_mph) dst.pitentry_max_speed_mph = WantMph;
				if (WantMph > dst.pitexit_max_speed_mph) dst.pitexit_max_speed_mph = WantMph;
				if (s_aiLogs++ < 6) Entrypoint.Log("AI settings: pit entry / exit max speed " + en.ToString("0.#", CultureInfo.InvariantCulture) + " / " + ex.ToString("0.#", CultureInfo.InvariantCulture) + " -> " + dst.pitentry_max_speed_mph.ToString("0.#", CultureInfo.InvariantCulture) + " / " + dst.pitexit_max_speed_mph.ToString("0.#", CultureInfo.InvariantCulture) + " mph (pit_speed stays " + dst.pit_speed.ToString("0.#", CultureInfo.InvariantCulture) + ")");
			}
			catch (Exception e) { Entrypoint.Log("AI pit caps not changed: " + e.Message); }
		}

		private static void AfterCalc(ref float __result)
		{
			PitSpeedOrig = __result;   // the track's own; the value handed out is set per flag in AfterGetPitSpeed
		}

		// ------------------------------------------------------------------ the engine's side
		private static bool s_engineUp;
		private static GameObject s_pump;
		private static int s_frame, s_errors;
		private static bool s_applied;                    // something of the engine's is changed and needs putting back
		private static float s_appliedMs;                 // the speed it was changed to
		private static float s_entryMph = float.NaN, s_exitMph = float.NaN, s_segOrig = -1f;
		private static bool s_logged;

		private static void AfterRaceDay()
		{
			s_engineUp = true;
			if (s_pump != null) return;
			try
			{
				s_pump = new GameObject("H5TL_PitSpeed");
				UnityEngine.Object.DontDestroyOnLoad(s_pump);
				s_pump.AddComponent<Pump>();
			}
			catch (Exception ex) { Entrypoint.Log("pump not made: " + ex.Message); }
		}

		private class Pump : MonoBehaviour
		{
			private void Update()
			{
				try { Tick(); }
				catch (Exception ex) { if (s_errors++ < 5) Entrypoint.Log("tick: " + ex.Message); }
			}
		}

		// 2026-12-14 tester: with GetPitSpeed left alone the restart speed was STILL the pit road speed -> the engine's own cached pit limit (RVA_PIT_CACHE) is also the pace
		// speed. So it is switched by the race flag: GREEN = the Pit Road Speed, any yellow (rolling start, caution, stage, end) = the Start/Restart Speed (track's own on Default).
		// Pit stops under caution therefore run at the start/restart speed. The pit-lane path speeds and the AI entry/exit caps follow Pit Road Speed all the time.
		private static int s_flagLogs, s_lastFlag = -1;
		private static volatile bool s_green = true;
		private static float s_lastAsked = -1f;
		private static int s_askLogs;   // last flag seen on the main thread
		private static int s_lastClear = PIT_CLEAR_ORIG;

		// diagnostic: the player's pit stop status (Penalty = a hold in the stall) and pit-lane state, logged on change
		private static int s_psLast = -1, s_psLogs; private static bool s_inPitLast;
		private static void WatchPitStatus()
		{
			try
			{
				MGIGameMaster gm = MGIGameMaster.GetGlobal();
				int car = gm.GetFocusCar(0);
				PhysType.LCarPitStopStatus ps;
				PhysDLL.LMPhysicsGetPitStopStatus(out ps, car);
				PhysType.LCarStats cs = gm.GetFocusCarStats(0);
				int st = (int)ps.status;
				if (st != s_psLast && s_psLogs++ < 30)
				{
					IntPtr mod = EngineFile.Find();
					Entrypoint.Log("player car " + car + " pit status " + ps.status + " (total " + ps.total_pit_time.ToString("0.0", CultureInfo.InvariantCulture) + " s), flag " + Flag()
						+ ", engine limit " + (mod == IntPtr.Zero ? "?" : (ReadF(mod, RVA_PIT_CACHE) / MPS).ToString("0", CultureInfo.InvariantCulture)) + " mph" + (cs == null ? "" : ", driver status " + cs.driver_status));
				}
				s_psLast = st;
			}
			catch (Exception ex) { if (s_psLogs++ < 30) Entrypoint.Log("pit status watch: " + ex.Message); }
		}

		private static int Flag()
		{
			try { return (int)MGIGameMaster.GetGlobal().GetRaceFlag(); } catch (Exception) { return -1; }
		}

		private static void Tick()
		{
			if (!s_engineUp) return;
			if (s_choice == 0 && !RestartSet) { Restore(); return; }
			if (s_applied && s_choice > 0 && WantMs != s_appliedMs) Restore();
			IntPtr mod = EngineFile.Find();
			if (mod == IntPtr.Zero) return;
			int flag = Flag();
			bool green = flag == (int)PhysType.RaceFlag.RF_GREEN;
			if (flag >= 0) s_green = green;
			float pitMs = s_choice > 0 ? WantMs : PitSpeedOrig;
			float rsMs = RestartSet ? RestartMs : PitSpeedOrig;
			float ms = green ? pitMs : rsMs;
			SetClearValue(mod, BitConverter.ToInt32(BitConverter.GetBytes(ms), 0));
			if (s_choice > 0)
			{
				if (WantMph > ReadF(mod, RVA_PIT_ENTRY_MPH) && !float.IsNaN(ReadF(mod, RVA_PIT_ENTRY_MPH)))
				{
					if (float.IsNaN(s_entryMph)) { s_entryMph = ReadF(mod, RVA_PIT_ENTRY_MPH); s_exitMph = ReadF(mod, RVA_PIT_EXIT_MPH); }
					WriteF(mod, RVA_PIT_ENTRY_MPH, WantMph);
					WriteF(mod, RVA_PIT_EXIT_MPH, Math.Max(WantMph, ReadF(mod, RVA_PIT_EXIT_MPH)));
				}
				if ((s_frame++ % 10) == 0) { SetPitSegments(mod, pitMs, true); SetLaneObjects(mod, pitMs); }
			}
			float cur = ReadF(mod, RVA_PIT_CACHE);
			if (cur != ms)
			{
				WriteF(mod, RVA_PIT_CACHE, ms);
				if (!s_logged) Entrypoint.Log("engine pit road limit " + (cur > 0 ? (cur / MPS).ToString("0", CultureInfo.InvariantCulture) + " mph" : "(not read yet)") + " -> pit " + Labels[s_choice] + ", start/restart " + RLabels[s_restart]);
				s_logged = true;
			}
			if ((s_frame % 5) == 0) WatchPitStatus();
			if (flag != s_lastFlag)
			{
				s_lastFlag = flag;
				if (s_flagLogs++ < 20) Entrypoint.Log("flag " + flag + (green ? " (green)" : " (yellow)") + ": engine limit " + (ms / MPS).ToString("0", CultureInfo.InvariantCulture) + " mph");
			}
			s_applied = true;
			s_appliedMs = s_choice > 0 ? WantMs : -1f;
		}

		private static void Restore()
		{
			if (!s_applied) return;
			s_applied = false;
			s_logged = false;
			IntPtr mod = EngineFile.Find();
			if (mod == IntPtr.Zero) return;
			SetClearValue(mod, PIT_CLEAR_ORIG);
			if (!float.IsNaN(s_entryMph)) { WriteF(mod, RVA_PIT_ENTRY_MPH, s_entryMph); WriteF(mod, RVA_PIT_EXIT_MPH, s_exitMph); s_entryMph = s_exitMph = float.NaN; }
			if (s_appliedMs > 0) SetPitSegments(mod, s_appliedMs, false);
			if (s_laneOrig > 0f) SetLaneObjects(mod, s_laneOrig);
			s_lastFlag = -1;
			WriteF(mod, RVA_PIT_CACHE, -1f);
			Entrypoint.Log("engine pit road limit back to the track's own");
		}

		private static float ReadF(IntPtr mod, int rva)
		{
			return BitConverter.ToSingle(BitConverter.GetBytes(Marshal.ReadInt32(new IntPtr(mod.ToInt64() + rva))), 0);
		}

		private static void WriteF(IntPtr mod, int rva, float v)
		{
			Marshal.WriteInt32(new IntPtr(mod.ToInt64() + rva), BitConverter.ToInt32(BitConverter.GetBytes(v), 0));
		}

		// rewrite the value PitInfoClearCachedData stores into the cache on pit entry (only if the code there is the expected instruction)
		private static bool s_clearLogged;
		private static void SetClearValue(IntPtr mod, int value)
		{
			try
			{
				IntPtr imm = new IntPtr(mod.ToInt64() + RVA_PIT_CLEAR_IMM);
				int cur = Marshal.ReadInt32(imm);
				if (cur == value) return;
				if (Marshal.ReadInt16(new IntPtr(imm.ToInt64() - 6)) != 0x05c7 || !(cur == PIT_CLEAR_ORIG || cur == s_lastClear || !s_applied))
				{
					if (!s_clearLogged) { s_clearLogged = true; Entrypoint.Log("pit-entry cache reset not patched (unexpected code)"); }
					return;
				}
				uint old, dummy;
				VirtualProtect(imm, new UIntPtr(4), 0x40, out old);
				Marshal.WriteInt32(imm, value);
				s_lastClear = value;
				VirtualProtect(imm, new UIntPtr(4), old, out dummy);
			}
			catch (Exception ex) { Entrypoint.Log("pit-entry cache reset patch failed: " + ex.Message); }
		}

		// 2026-12-14 tester video: green-flag stop at 100 mph under a 150 limit -> "Assessing Penalty" hold in the stall, no black-flag event. physimpl builds one object
		// per pit lane (fn 0x3d690 -> 0x3e230 + 0x3c680, array RVA 0x9f570, count 0x9f588; index 0 is not a lane) and copies the pit limit of that moment into it
		// (params +0x1c -> object +0x2c, m/s). It is built while the race is set up, when the flag switch had the limit at the start speed (45) -> the lane judged
		// 100 mph as speeding. The lane objects now get the Pit Road Speed too.
		private const int RVA_LANE_OBJS = 0x9f570, RVA_LANE_COUNT = 0x9f588, LANE_SPEED = 0x2c;
		private static float s_laneOrig = -1f;
		private static int s_laneLogs;
		private static void SetLaneObjects(IntPtr mod, float ms)
		{
			try
			{
				int cnt = Marshal.ReadInt32(new IntPtr(mod.ToInt64() + RVA_LANE_COUNT));
				if (cnt < 2 || cnt > 3) return;
				for (int i = 1; i < cnt; i++)
				{
					IntPtr o = Marshal.ReadIntPtr(new IntPtr(mod.ToInt64() + RVA_LANE_OBJS + i * 8));
					if (o == IntPtr.Zero) continue;
					IntPtr sp = new IntPtr(o.ToInt64() + LANE_SPEED);
					float v = BitConverter.ToSingle(BitConverter.GetBytes(Marshal.ReadInt32(sp)), 0);
					if (!(v > 1f && v < 120f) || v == ms) continue;
					if (s_laneLogs++ < 6) Entrypoint.Log("pit lane " + i + ": its own limit " + (v / MPS).ToString("0", CultureInfo.InvariantCulture) + " mph -> " + (ms / MPS).ToString("0", CultureInfo.InvariantCulture) + " mph");
					if (s_laneOrig < 0f) s_laneOrig = PitSpeedOrig;
					Marshal.WriteInt32(sp, BitConverter.ToInt32(BitConverter.GetBytes(ms), 0));
				}
			}
			catch (Exception ex) { if (s_laneLogs++ < 6) Entrypoint.Log("pit lane objects: " + ex.Message); }
		}

		// the speed baked into the pit-lane path segments (lines 1.. = pit lanes, line 0 = racing line / way out of the box)
		private static int SetPitSegments(IntPtr mod, float ms, bool lift)
		{
			int changed = 0;
			try
			{
				int lines = Marshal.ReadInt32(new IntPtr(mod.ToInt64() + RVA_LINE_COUNT));
				if (lines < 2 || lines > 8) return 0;
				for (int k = 1; k <= lines; k++)
				{
					int li = k % lines;
					// 2026-12-14 tester: the RESTART speed went up too - line 0 (the racing line) carries the caution / pace speed, which in Heat 5 equals the pit speed: line 0 is left alone
					if (li == 0) continue;
					IntPtr line = Marshal.ReadIntPtr(new IntPtr(mod.ToInt64() + RVA_LINES + li * 8));
					if (line == IntPtr.Zero) continue;
					IntPtr segs = Marshal.ReadIntPtr(line);
					int n = Marshal.ReadInt32(new IntPtr(line.ToInt64() + 0x10));
					if (segs == IntPtr.Zero || n <= 0 || n > 20000) continue;
					for (int i = 0; i < n; i++)
					{
						IntPtr sp = new IntPtr(segs.ToInt64() + (long)i * SEG_SIZE + SEG_SPEED);
						float v = BitConverter.ToSingle(BitConverter.GetBytes(Marshal.ReadInt32(sp)), 0);
						if (lift)
						{
							if (li == 0 ? v == s_segOrig : (v > 1f && v < 60f && v != ms))
							{
								if (s_segOrig < 0) s_segOrig = v;
								Marshal.WriteInt32(sp, BitConverter.ToInt32(BitConverter.GetBytes(ms), 0));
								changed++;
							}
						}
						else if (v == ms && s_segOrig > 0)
						{
							Marshal.WriteInt32(sp, BitConverter.ToInt32(BitConverter.GetBytes(s_segOrig), 0));
							changed++;
						}
					}
				}
				if (!lift) s_segOrig = -1f;
			}
			catch (Exception ex) { Entrypoint.Log("pit-lane path speed not changed: " + ex.Message); }
			return changed;
		}
	}
}
