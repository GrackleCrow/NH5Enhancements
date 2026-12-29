// NH5 Enhancements 1.3 - Field Size (2026-12-22, tester, after 40 cars jammed modern
// Monza's first chicane on lap 1). Options > Driving gets a FIELD heading with one row, "Field Size": Default (Heat 5's own, up to 40) or
// 10 ... 38 cars, you included. Saved in <game>\H5TrackLoader\field_size.txt (field = 0 for Default, else the number of cars, 2-40).
// How (the same as H5 Track Extras' per-track max_cars): every car list goes through CarList.SetParticipants(List<CarEntry>); a prefix hands it
// a shorter copy without AI cars from the end of the list (never the player, a network car or the pace car). Applies to every race, practice
// and qualifying offline, from the next session; off in multiplayer. A track's own max_cars still applies when it is smaller.
// Log: <game>\H5TrackLoader\field_size.log
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using HarmonyLib;

namespace H5FieldSize
{
	internal static class PluginInfo
	{
		public const string LogName = "field_size.log";
		public const string Short = "Field Size";
	}

	public static class Feature
	{
		private static int s_started, s_hooked;

		public static void Start()
		{
			if (Interlocked.Exchange(ref s_started, 1) == 1) return;
			try
			{
				try { File.WriteAllText(Entrypoint.LogPath(), ""); } catch (Exception) { }   // a log that can't be reset must not stop the hook (review)
				Entrypoint.Log("NH5 Enhancements field size started");
				AppDomain.CurrentDomain.AssemblyLoad += (s, e) => Check(e.LoadedAssembly);
				foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies()) Check(a);
			}
			catch (Exception ex) { Entrypoint.Log("start failed: " + ex); }
		}

		private static void Check(Assembly a)
		{
			if (s_hooked == 1) return;
			string n;
			try { n = a.GetName().Name; } catch (Exception) { return; }
			if (n != "Assembly-CSharp" || Interlocked.Exchange(ref s_hooked, 1) == 1) return;
			try { FieldSize.Install(new Harmony("nh5e.fieldsize")); } catch (Exception ex) { Entrypoint.Log("field size not hooked: " + ex); }
		}
	}

	internal static class FieldSize
	{
		// row choices: 0 = Default, then car counts
		private static readonly int[] Sizes = { 0, 10, 12, 14, 16, 18, 20, 22, 24, 26, 28, 30, 32, 34, 36, 38 };
		private static int s_max;            // 0 = Default
		private static string s_lastLog;

		private static string CfgPath() { return Path.Combine(Entrypoint.Dir(), "field_size.txt"); }

		private static void Load()
		{
			try
			{
				if (!File.Exists(CfgPath())) return;
				foreach (string raw in File.ReadAllLines(CfgPath()))
				{
					string l = raw.Trim();
					int eq = l.IndexOf('=');
					if (l.StartsWith("#") || eq < 0 || l.Substring(0, eq).Trim() != "field") continue;
					int n;
					if (!int.TryParse(l.Substring(eq + 1).Trim(), out n)) continue;
					if (n == 0 || (n >= 2 && n <= 40)) s_max = n;
					else { s_max = 0; Entrypoint.Log("field_size.txt: field '" + n + "' is not 0 or 2-40, using Default"); }
				}
			}
			catch (Exception ex) { Entrypoint.Log("field_size.txt not read: " + ex.Message); }
		}

		private static void Save()
		{
			File.WriteAllText(CfgPath(), "# NH5 Enhancements - Field Size (Options > Driving > FIELD). field = 0 is Heat 5's own field; 2-40 = that many cars, you included\r\nfield = " + s_max + "\r\n");
		}

		// the row shows the listed size nearest to a value typed into field_size.txt (that value applies until the row is changed)
		private static int Index()
		{
			if (s_max <= 0) return 0;
			int best = 1;
			for (int i = 1; i < Sizes.Length; i++) if (Math.Abs(Sizes[i] - s_max) < Math.Abs(Sizes[best] - s_max)) best = i;
			return best;
		}

		public static void Install(Harmony h)
		{
			Load();
			Entrypoint.Log("field size: " + (s_max == 0 ? "Default" : s_max + " cars"));
			MethodInfo m = AccessTools.Method(typeof(CarList), "SetParticipants", new Type[] { typeof(List<CarEntry>) });   // exact overload
			if (m == null) { Entrypoint.Log("CarList.SetParticipants(List<CarEntry>) not found - no effect"); return; }
			h.Patch(m, new HarmonyMethod(typeof(FieldSize), "Before"));
			try
			{
				MethodInfo f = AccessTools.Method(AccessTools.TypeByName("MGI.TimelineCameraProxy"), "find_car_by_pos");
				if (f == null) Entrypoint.Log("the intro's car search was not found: a small field can stop at a black screen before the race");
				else { h.Patch(f, null, new HarmonyMethod(typeof(FieldSize), "AfterFind")); Entrypoint.Log("hooked the intro's car search"); }
			}
			catch (Exception ex) { Entrypoint.Log("the intro's car search not hooked: " + ex.Message); }
			Entrypoint.Log("hooked CarList.SetParticipants");
			Entrypoint.Log("hooked CarList.SetParticipants");
			string[] labels = new string[Sizes.Length];
			for (int i = 0; i < Sizes.Length; i++) labels[i] = Sizes[i] == 0 ? "Default" : Sizes[i] + " Cars";
			Func<int> get = () => Index();
			Action<int> set = v =>
			{
				s_max = Sizes[Math.Max(0, Math.Min(Sizes.Length - 1, v))];
				try { Save(); } catch (Exception ex) { Entrypoint.Log("not saved: " + ex.Message); }
				Entrypoint.Log("field size set to " + (s_max == 0 ? "Default" : s_max + " cars"));
			};
			if (!H5Horsepower.DrivingRow.Install(h, "   Field Size", "Field Size", labels, get, set)) Entrypoint.Log("no in-game row - edit field_size.txt instead");
		}

		// 2026-12-29, 20 cars at Charlotte: black screen before the race. A camera of the intro follows a car farther back than the field is long; the game takes place "cars + 1" then,
		// finds nobody (-1) and stops with an error. Never seen with 40 cars. Now: the last car there is
		private static bool s_foundSaid;
		private static void AfterFind(MGIPhysXProvider __0, int __1, int __2, ref int __result)
		{
			if (__result >= 0) return;
			int best = 0, place = -1;
			try { for (int i = 0; i < __2; i++) { int p = __0.GetCarPlace(i); if (p <= __1 && p > place) { place = p; best = i; } } } catch (Exception) { }
			__result = best;
			if (!s_foundSaid) { s_foundSaid = true; Entrypoint.Log("race intro: nobody in place " + __1 + " of " + __2 + " cars, the camera takes car " + best + " (place " + place + ")"); }
		}

		// a new, shorter list replaces the argument: the caller's list may be a reused roster
		private static void Before(ref List<CarEntry> __0)
		{
			try
			{
				int max = s_max;
				List<CarEntry> l = __0;
				if (max <= 0 || l == null) return;
				if (MGIOptionsHub.IsMultiplayer()) return;
				int racing = 0;                                              // the pace car / empty entries do not count
				foreach (CarEntry e in l)
				{
					if (e != null && e.IsNetCar()) return;
					if (e != null && !e.IsPaceCar()) racing++;
				}
				if (racing <= max) return;
				int drop = racing - max, before = racing;
				bool[] gone = new bool[l.Count];
				for (int i = l.Count - 1; i >= 0 && drop > 0; i--)
				{
					CarEntry e = l[i];
					if (e == null || e.IsPlayerCar() || e.IsPaceCar()) continue;
					gone[i] = true; drop--;
				}
				if (drop == racing - max) return;                            // nothing that may be dropped
				List<CarEntry> kept = new List<CarEntry>(l.Count);
				for (int i = 0; i < l.Count; i++) if (!gone[i]) kept.Add(l[i]);
				__0 = kept;
				string msg = "field: " + before + " -> " + (before - (racing - max - drop)) + " cars (Field Size " + max + ")";
				if (msg != s_lastLog) { s_lastLog = msg; Entrypoint.Log(msg); }
			}
			catch (Exception ex) { Entrypoint.Log("field size failed (field left as it was): " + ex.Message); }
		}
	}
}
