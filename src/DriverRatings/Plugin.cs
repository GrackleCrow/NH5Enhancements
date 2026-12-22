// H5 Driver Ratings 1.0 (2026-12-14, tester).
// An H5 Core plugin: <game>\H5TrackLoader\plugins\H5DriverRatings.dll. Heat 5 gives every driver an AISkill with one RANK per track type (short / intermediate /
// superspeedway / road / dirt short / dirt long / dirt road / special A-E); GameObjects.make_league_driver_infos reads the rank for the race's track type and the
// native AI turns it into skill by sorted position. This plugin replaces those ranks from <game>\H5TrackLoader\driverratings.txt:
//   persona_id = 80                       one rating (0-100, 100 = best driver of the field) for every track type
//   persona_id = 90,75,60,40,-            short, intermediate, superspeedway, road, dirt ('-' or empty = keep the game's own)
// The Heat 5 Driver Ratings editor (Apps/Heat5DriverRatings) writes that file. The plugin writes driverratings_roster.txt (the drivers of the last race with their own ratings).
// Log: <game>\H5TrackLoader\driver_ratings.log
using System;
using System.Reflection;
using System.Threading;
using HarmonyLib;

namespace H5DriverRatings
{
	internal static class PluginInfo
	{
		public const string LogName = "driver_ratings.log";
		public const string Short = "Driver Ratings plugin";
	}

	public static class Feature
	{
		private static int s_started, s_hooked;

		public static void Start()
		{
			if (Interlocked.Exchange(ref s_started, 1) == 1) return;
			try
			{
				System.IO.File.WriteAllText(Entrypoint.LogPath(), "");
				Entrypoint.Log("H5 Driver Ratings 1.0 started; track loader " + (Loader.Asm == null ? "none found" : Loader.Asm.GetName().Name + " " + Loader.Version()));
				AppDomain.CurrentDomain.AssemblyLoad += (s, e) => Check(e.LoadedAssembly);
				foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies()) Check(a);
			}
			catch (Exception ex)
			{
				Entrypoint.Log("start failed: " + ex);
			}
		}

		private static void Check(Assembly a)
		{
			if (a.GetName().Name != "Assembly-CSharp" || Interlocked.Exchange(ref s_hooked, 1) == 1) return;
			try { DriverRatings.Install(new Harmony("h5.driverratings")); } catch (Exception ex) { Entrypoint.Log("driver ratings not hooked: " + ex); }
		}
	}
}
