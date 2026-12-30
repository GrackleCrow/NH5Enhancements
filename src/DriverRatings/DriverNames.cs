// Driver Ratings: other names for the drivers (2026-12-30, a mod tester). H5TrackLoader/drivernames.txt, written by the Heat 5 Driver Ratings window:
//   persona id = New Name  # the game's own name            (nothing between = and # : the game's own name again)
// The name is put into the game's own driver (Persona), so every menu, tag, ticker and result shows it. Only in memory: nothing of the game is changed on the disk. The name painted on a car stays,
// it is a part of the picture. Automatic tempers go on by the real name (Real), so a new name does not change how a driver behaves.
using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using MGI;
using UnityEngine;

namespace H5DriverRatings
{
	internal static class DriverNames
	{
		private static string s_file; private static DateTime s_stamp;
		private static Dictionary<string, string> s_new = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		private static readonly Dictionary<string, string[]> s_real = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);      // id -> the game's full, first and last name, of everybody who was renamed
		private static System.Reflection.FieldInfo f_full, f_first, f_last;
		private static int s_errors, s_told = -1;

		internal static void Install(Harmony h)
		{
			f_full = AccessTools.Field(typeof(Persona), "_full_name"); f_first = AccessTools.Field(typeof(Persona), "_first_name"); f_last = AccessTools.Field(typeof(Persona), "_last_name");
			if (f_full == null || f_first == null || f_last == null) { Entrypoint.Log("driver names: the game's name fields not found - names stay as they are"); return; }
			s_file = Path.Combine(Entrypoint.Dir(), "drivernames.txt");
			UnityEngine.SceneManagement.SceneManager.sceneLoaded += (sc, mode) => All();
			HarmonyMethod first = new HarmonyMethod(typeof(DriverNames), "BeforeCars"); first.priority = Priority.First;      // before anybody looks at the names of a field
			h.Patch(AccessTools.Method(typeof(CarList), "SetParticipants", new Type[] { typeof(List<CarEntry>) }), first);
		}

		// the game's own name of this driver
		internal static string Real(string id, string now) { string[] r; return id != null && s_real.TryGetValue(id, out r) ? r[0] : now; }

		private static void Load()
		{
			DateTime t = File.Exists(s_file) ? File.GetLastWriteTimeUtc(s_file) : DateTime.MinValue;
			if (t == s_stamp) return;
			Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			if (t != DateTime.MinValue)
				foreach (string raw in File.ReadAllLines(s_file))
				{
					string line = raw.Split('#')[0]; int eq = line.IndexOf('='); if (eq <= 0) continue;
					string id = line.Substring(0, eq).Trim(), name = Clean(line.Substring(eq + 1)); if (id != "" && name != "") map[id] = name;
				}
			s_new = map; s_stamp = t; s_told = -1;
			Entrypoint.Log("drivernames.txt: " + map.Count + " new names");
		}

		// no "<": the game's texts would read it as a command
		private static string Clean(string s)
		{
			System.Text.StringBuilder b = new System.Text.StringBuilder();
			foreach (char c in s) if (c != '<' && c != '>' && c != '|') b.Append(char.IsControl(c) ? ' ' : c);
			s = b.ToString().Trim(); return s.Length > 32 ? s.Substring(0, 32).Trim() : s;
		}

		private static bool Set(Persona p)
		{
			if (p == null || p.assetId == null) return false;
			string id = p.assetId.ToString(), want; string[] real;
			bool known = s_real.TryGetValue(id, out real);
			if (!s_new.TryGetValue(id, out want))
			{
				if (!known) return false;                                              // never renamed
				if ((string)f_full.GetValue(p) != real[0]) { f_full.SetValue(p, real[0]); f_first.SetValue(p, real[1]); f_last.SetValue(p, real[2]); }
				return false;
			}
			if (!known) s_real[id] = new string[] { (string)f_full.GetValue(p) ?? "", (string)f_first.GetValue(p) ?? "", (string)f_last.GetValue(p) ?? "" };
			if ((string)f_full.GetValue(p) == want) return true;
			int cut = want.IndexOf(' ');                                               // like the game's own: "Ricky" and "Stenhouse Jr."
			f_full.SetValue(p, want); f_first.SetValue(p, cut < 0 ? "" : want.Substring(0, cut)); f_last.SetValue(p, cut < 0 ? want : want.Substring(cut + 1).Trim());
			return true;
		}

		// every driver the game has loaded
		internal static void All()
		{
			if (s_file == null || s_errors > 5) return;
			try
			{
				Load(); if (s_new.Count == 0 && s_real.Count == 0) return;
				int n = 0; foreach (Persona p in Resources.FindObjectsOfTypeAll<Persona>()) if (Set(p)) n++;
				if (n != s_told) { s_told = n; Entrypoint.Log("driver names: " + n + " drivers have a new name"); }
			}
			catch (Exception ex) { s_errors++; Entrypoint.Log("driver names: " + ex.Message); }
		}

		// a field is put together: the file may have been saved since the menu was built
		private static void BeforeCars(List<CarEntry> __0)
		{
			if (s_file == null || s_errors > 5 || __0 == null) return;
			try
			{
				All(); if (s_real.Count == 0) return;
				foreach (CarEntry e in __0)
				{
					Persona p = e == null ? null : e.persona as Persona; if (p == null || p.assetId == null || !s_real.ContainsKey(p.assetId.ToString())) continue;
					string was = p.driverName; Set(p);
					if (e.driver_name == was || e.driver_name == s_real[p.assetId.ToString()][0]) e.driver_name = p.driverName;      // online it can be the name of a real player
				}
			}
			catch (Exception ex) { s_errors++; Entrypoint.Log("driver names: " + ex.Message); }
		}
	}
}
