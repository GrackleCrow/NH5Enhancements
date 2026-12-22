// NH5 Enhancements - Tire / Fuel Wear (2026-12-14, tester).
// How Heat 5 does it (game code, 2026-12-14):
//   - TrackSettingsConfig.WearFactorType WEAR_1X..WEAR_4X (0..3); every menu lists TrackSettingsConfig.GetAvailableWearFactors and labels a value
//     through GetWearFactorInfo(t) (static readonly m_wear_factors: "Normal", "2x Normal", "3x Normal", "4x Normal") - like the race lengths
//   - at race load RaceLoaderConfigurator calls MGIOptionsHub.SetWearFactor(t): a switch 0..3 -> m_go.physics_wear_factor = 1, 2, 3, 4 (a float);
//     MakePhysicsGameOptions copies it to PhysType.GameOptions.physics_wear_factor for the physics engine (an event's own MGIProviderManager.m_wear_factor
//     still wins when it has one). Any other value leaves the factor as it was.
// So: the list gets 5x ... 12x (values 4..11) and SetWearFactor sets physics_wear_factor = value + 1 for them.
// Caveats (as with the race lengths): a setting saved at 5x-12x needs this plugin (set it back to 1x-4x before removing it); in an online lobby a player
// without the plugin can't use 5x-12x. Log: <game>\H5TrackLoader\tire_wear.log
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using HarmonyLib;
using MGI;

namespace H5TireWear
{
	public static class Feature
	{
		public const int MAX = 12;
		private static int s_started, s_done;
		private static IList<TrackSettingsConfig.WearFactorInfo> s_list;
		private static FieldInfo s_go, s_factor;
		private static int s_setLogs;

		public static void Start()
		{
			if (Interlocked.Exchange(ref s_started, 1) == 1) return;
			try
			{
				File.WriteAllText(LogPath(), "");
				Log("NH5 Enhancements tire / fuel wear started");
				AppDomain.CurrentDomain.AssemblyLoad += (s, e) => Check(e.LoadedAssembly);
				foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies()) Check(a);
			}
			catch (Exception ex) { Log("start failed: " + ex); }
		}

		private static void Check(Assembly a)
		{
			if (a.GetName().Name != "Assembly-CSharp" || Interlocked.Exchange(ref s_done, 1) == 1) return;
			try { Install(); } catch (Exception ex) { Log("wear options not changed: " + ex); }
		}

		private static string Label(int x) { return x == 1 ? "Normal" : x + "x Normal"; }

		private static void Install()
		{
			s_go = AccessTools.Field(typeof(MGIOptionsHub), "m_go");
			Type fgo = s_go == null ? null : s_go.FieldType;
			s_factor = fgo == null ? null : AccessTools.Field(fgo, "physics_wear_factor");
			MethodInfo set = AccessTools.Method(typeof(MGIOptionsHub), "SetWearFactor");
			if (s_go == null || s_factor == null || set == null) { Log("game code not as expected (m_go / physics_wear_factor / SetWearFactor) - wear options not changed"); return; }

			List<TrackSettingsConfig.WearFactorInfo> list = new List<TrackSettingsConfig.WearFactorInfo>();
			for (int x = 1; x <= MAX; x++) list.Add(new TrackSettingsConfig.WearFactorInfo((TrackSettingsConfig.WearFactorType)(x - 1), Label(x)));
			s_list = new ReadOnlyCollection<TrackSettingsConfig.WearFactorInfo>(list);
			RuntimeHelpers.RunClassConstructor(typeof(TrackSettingsConfig).TypeHandle);
			try { AccessTools.Field(typeof(TrackSettingsConfig), "m_wear_factors").SetValue(null, s_list); } catch (Exception ex) { Log("list field not replaced (" + ex.Message + ") - the patches cover it"); }

			Harmony h = new Harmony("nh5e.tirewear");
			h.Patch(AccessTools.Method(typeof(TrackSettingsConfig), "GetAvailableWearFactors"), prefix: new HarmonyMethod(typeof(Feature), "BeforeAvailable"));
			h.Patch(AccessTools.Method(typeof(TrackSettingsConfig), "GetWearFactorInfo"), prefix: new HarmonyMethod(typeof(Feature), "BeforeInfo"));
			h.Patch(set, prefix: new HarmonyMethod(typeof(Feature), "BeforeSet"));
			Log("tire / fuel wear choices: Normal, 2x ... " + MAX + "x (game now lists " + TrackSettingsConfig.GetAvailableWearFactors().Count + ")");
		}

		private static bool BeforeAvailable(ref IList<TrackSettingsConfig.WearFactorInfo> __result)
		{
			if (s_list == null) return true;
			__result = s_list;
			return false;
		}

		private static bool BeforeInfo(TrackSettingsConfig.WearFactorType w, ref TrackSettingsConfig.WearFactorInfo __result)
		{
			if (s_list == null) return true;
			int i = (int)w;
			if (i >= 0 && i < s_list.Count) { __result = s_list[i]; return false; }
			if (i < 0) return true;
			__result = new TrackSettingsConfig.WearFactorInfo(w, Label(i + 1));
			return false;
		}

		// 1x-4x: the game's own switch. 5x-12x: the same field, set here
		private static bool BeforeSet(MGIOptionsHub __instance, TrackSettingsConfig.WearFactorType t)
		{
			int i = (int)t;
			if (s_setLogs < 20) { s_setLogs++; Log("race wear factor: " + Label(i + 1)); }
			if (i < 4) return true;
			try
			{
				object go = s_go.GetValue(__instance);
				if (go == null) return true;
				s_factor.SetValue(go, (float)(Math.Min(i, MAX - 1) + 1));
				return false;
			}
			catch (Exception ex) { Log("wear factor not set: " + ex.Message); return true; }
		}

		private static string s_dir;
		private static string Dir()
		{
			if (s_dir != null) return s_dir;
			string d = Path.GetDirectoryName(typeof(Feature).Assembly.Location);
			for (string x = d; x != null; x = Path.GetDirectoryName(x))
				if (string.Equals(Path.GetFileName(x), "H5TrackLoader", StringComparison.OrdinalIgnoreCase)) { s_dir = x; return x; }
			s_dir = Path.Combine(Environment.CurrentDirectory, "H5TrackLoader");
			return s_dir;
		}
		private static string LogPath() { return Path.Combine(Dir(), "tire_wear.log"); }
		internal static void Log(string line)
		{
			try { File.AppendAllText(LogPath(), DateTime.Now.ToString("HH:mm:ss.fff") + " " + line + Environment.NewLine); } catch { }
			UnityLog.Write("[NH5 Enhancements tire wear] " + line);
		}
	}
}
