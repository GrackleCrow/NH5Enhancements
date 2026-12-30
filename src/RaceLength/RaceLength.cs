// H5 Race Length 1.0 (2026-12-13, tester).
// An H5 Core plugin: <game>\H5TrackLoader\plugins\H5RaceLength.dll. H5 Core calls Plugin.Start; the change goes in when the game's
// Assembly-CSharp arrives.
// How Heat 5 does race length (checked in the game code, 2026-12-13):
//   - TrackSettingsConfig.RaceLengthType's value IS the percentage (PERCENT_2 = 2 ... PERCENT_100 = 100); GetRaceLengthPercentage(t)
//     returns (int)t and RaceLengthInfo.GetLapCountForEvent = max(1, round(event laps * pct / 100))
//   - every menu (quick race / career settings, difficulty summary, multiplayer lobby) lists TrackSettingsConfig.GetAvailableRaceLengths,
//     and GetRaceLengthInfo(t) looks t up in the same list (static readonly m_race_lengths: 2 3 4 7 13 25 50 100)
// So this plugin replaces that list with 2 3 4 7 13 25 30 35 ... 95 100 125 150 175 200 (a value the enum has no name for is just a number to the game).
// Laps are rounded half up: .49 and below down, .5 and above up (the game sends an exact .5 to the even number). At least 1 lap.
// Caveats:
//   - a setting saved as e.g. 30% needs this plugin to load: without it the game's lookup finds nothing for 30 (set the length back to a
//     stock one before removing the plugin)
//   - the game's awards for a 100% race and win ask for exactly 100, not more
//   - online lobbies send the length to the other players; a player without the plugin can't use 30-95% or more than 100%
// Log: <game>\H5TrackLoader\race_length.log
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using HarmonyLib;
using MGI;


namespace H5RaceLength
{
	public static class Feature
	{
		private static int s_started, s_done;
		private static IList<TrackSettingsConfig.RaceLengthInfo> s_list;

		public static void Start()
		{
			if (Interlocked.Exchange(ref s_started, 1) == 1) return;
			try
			{
				File.WriteAllText(LogPath(), "");
				Log("H5 Race Length 1.0 started (" + typeof(Feature).Assembly.Location + ")");
				AppDomain.CurrentDomain.AssemblyLoad += (s, e) => Check(e.LoadedAssembly);
				foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies()) Check(a);
			}
			catch (Exception ex)
			{
				Log("start failed: " + ex);
			}
		}

		private static void Check(Assembly a)
		{
			if (a.GetName().Name != "Assembly-CSharp" || Interlocked.Exchange(ref s_done, 1) == 1) return;
			try { Install(); } catch (Exception ex) { Log("race lengths not changed: " + ex); }
		}

		private static void Install()
		{
			List<int> pcts = new List<int> { 2, 3, 4, 7, 13, 25 };
			for (int p = 30; p < 100; p += 5) pcts.Add(p);
			pcts.Add(100);
			pcts.AddRange(new[] { 125, 150, 175, 200 });      // 2026-12-28, tester. No further: the engine packs a lap number into 10 bits in one place (up to 1023), 200% of 500 laps = 1000

			List<TrackSettingsConfig.RaceLengthInfo> list = new List<TrackSettingsConfig.RaceLengthInfo>();
			foreach (int p in pcts) list.Add(new TrackSettingsConfig.RaceLengthInfo((TrackSettingsConfig.RaceLengthType)p, p + "%"));
			s_list = new ReadOnlyCollection<TrackSettingsConfig.RaceLengthInfo>(list);

			// the game's own list (static readonly): replaced, and both readers patched as well in case the runtime keeps the old one
			RuntimeHelpers.RunClassConstructor(typeof(TrackSettingsConfig).TypeHandle);
			FieldInfo f = AccessTools.Field(typeof(TrackSettingsConfig), "m_race_lengths");
			try { f.SetValue(null, s_list); } catch (Exception ex) { Log("list field not replaced (" + ex.Message + ") - the patches cover it"); }

			Harmony h = new Harmony("h5.racelength");
			h.Patch(AccessTools.Method(typeof(TrackSettingsConfig), "GetAvailableRaceLengths"),
				prefix: new HarmonyMethod(typeof(Feature), nameof(BeforeAvailable)));
			h.Patch(AccessTools.Method(typeof(TrackSettingsConfig), "GetRaceLengthInfo"),
				prefix: new HarmonyMethod(typeof(Feature), nameof(BeforeInfo)));

			h.Patch(AccessTools.Method(typeof(TrackSettingsConfig.RaceLengthInfo), "GetLapCountForEvent"),
				prefix: new HarmonyMethod(typeof(Feature), nameof(BeforeLaps)));

			Log("race lengths: " + string.Join(" ", pcts.ConvertAll(p => p + "%").ToArray()) + " (game now lists " +
				TrackSettingsConfig.GetAvailableRaceLengths().Count + ")");
		}

		private static bool BeforeAvailable(ref IList<TrackSettingsConfig.RaceLengthInfo> __result)
		{
			if (s_list == null) return true;
			__result = s_list;
			return false;
		}

		private static bool BeforeInfo(TrackSettingsConfig.RaceLengthType t, ref TrackSettingsConfig.RaceLengthInfo __result)
		{
			if (s_list == null) return true;
			foreach (TrackSettingsConfig.RaceLengthInfo i in s_list)
				if (i.t == t) { __result = i; return false; }
			// a length that is not in the list (another mod's?): an entry for it rather than the game's null
			int p = (int)t;
			if (p <= 0) return true;
			__result = new TrackSettingsConfig.RaceLengthInfo(t, p + "%");
			return false;
		}

		// laps for a length (tester 2026-12-13). The game does
		// max(1, Mathf.Round(laps * pct / 100f)), and Mathf.Round sends an exact .5 to the even number (2.5 -> 2, 3.5 -> 4). Here in whole
		// numbers, no float error: (laps * pct + 50) / 100 is the lap count rounded half up; still at least 1
		private static readonly Set<string> s_lapLogs = new Set<string>();

		private const int MOST = 1000;      // laps of a race made longer: 23 left for overtime (see the list)
		private static bool BeforeLaps(TrackSettingsConfig.RaceLengthInfo __instance, EventId e, ref int __result)
		{
			try
			{
				IEventInfo info = MGI.GameState.EventListUtil.GetEventInfo(e);
				if (info == null) return true;
				int full = info.laps, pct = (int)__instance.t;
				__result = Math.Max(1, (full * pct + 50) / 100);
				if (pct > 100 && __result > MOST) __result = Math.Max(full, MOST);
				string key = full + "/" + pct;
				if (s_lapLogs.Count < 200 && s_lapLogs.Add(key))
					Log("laps: " + pct + "% of " + full + " = " + (full * pct / 100.0).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " -> " + __result);
				return false;
			}
			catch (Exception ex)
			{
				Log("lap count left to the game: " + ex.Message);
				return true;
			}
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

		private static string LogPath()
		{
			return Path.Combine(Dir(), "race_length.log");
		}

		internal static void Log(string line)
		{
			try { File.AppendAllText(LogPath(), DateTime.Now.ToString("HH:mm:ss.fff") + " " + line + Environment.NewLine); } catch { }
			UnityLog.Write("[H5 Race Length] " + line);
		}
	}
}
