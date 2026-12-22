// Horsepower part of NH5 Enhancements 1.1 (2026-12-19, tester); was the stand-alone H5Horsepower.dll
// (H5 Horsepower 1.0, 2026-12-17, tester).
// An H5 Core plugin: <game>\H5TrackLoader\plugins\H5Horsepower.dll. Options > Driving gets an "Engine Power" row (heading ENGINE, end of the list):
//   100% (Heat 5's own) / 105 / 110 / 115 / 120 / 130 / 150 / 175 / 200 / 300 %.
// Saved in <game>\H5TrackLoader\horsepower.txt (power = 100 .. any number 25-500; the file accepts values the row does not list).
// How: DLLGameDataHelper.GetDefaultChassisData hands the physics engine an ICarPhysicsData per league (Heat 5's own, or a series loader's
// wrapper - this plugin wraps whatever is there, last). The wrapper multiplies Engine.power_max and torque_max of MakeEngine and of the
// engines in AddExtraObjects (superspeedway / restrictor-plate sets) by the percentage. Applies to every car of the league in every session,
// from the next time the race screen opens. The AI keeps driving to its skill target, so the biggest change is for the player.
// Log: <game>\H5TrackLoader\horsepower.log
using System;
using System.Reflection;
using System.Threading;
using HarmonyLib;


namespace H5Horsepower
{
	internal static class PluginInfo
	{
		public const string LogName = "horsepower.log";
		public const string Short = "Horsepower plugin";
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
				Entrypoint.Log("H5 Horsepower 1.0 started; track loader " + (Loader.Asm == null ? "none found" : Loader.Asm.GetName().Name + " " + Loader.Version()));
				AppDomain.CurrentDomain.AssemblyLoad += (s, e) => Check(e.LoadedAssembly);
				foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies()) Check(a);
			}
			catch (Exception ex) { Entrypoint.Log("start failed: " + ex); }
		}

		private static void Check(Assembly a)
		{
			if (a.GetName().Name != "Assembly-CSharp" || Interlocked.Exchange(ref s_hooked, 1) == 1) return;
			try { Horsepower.Install(new Harmony("h5.horsepower")); } catch (Exception ex) { Entrypoint.Log("horsepower not hooked: " + ex); }
		}
	}
}
