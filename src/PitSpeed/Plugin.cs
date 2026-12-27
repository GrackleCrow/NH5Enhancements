// H5 Pit Speed 1.0 (2026-12-14, tester
// default" and then you can pick one speed)").
// An H5 Core plugin: <game>\H5TrackLoader\plugins\H5PitSpeed.dll. Options > Driving gets a "Pit Road Speed" row (heading PIT ROAD, end of the list):
//   Default (the track's own limit), 35 / 45 / 55 / 65 / 75 / 85 / 100 / 125 / 150 mph, No Limit.
// The choice is saved in <game>\H5TrackLoader\pit_speed.txt (pit_speed = default | <mph> | nolimit) and applies in every session (practice,
// qualifying, race) from the next time the race screen opens. The row is hooked in here (Horsepower/DrivingRow.cs); only if the Driving screen is not as expected it falls back to Options > Display through the running loader's GfxOptions.
// How (the engine facts come from H5AllStarQualifying's no-limit qualifying, tests 1-9, 2026-12-07):
//   - the HUD number and the AI's pit speed come from CPitInfoProvider (GetPitSpeed / calc_pit_speed) - patched here
//   - the engine enforces its own limit: a cached value in physimpl.dll (RVA 0x9d9c4, m/s), re-filled on pit entry by the instruction at
//     RVA 0x18214, plus the AI's entry/exit caps (0xa1360 / 0xa1364, mph) and the speed baked into the pit-lane path segments (+0x4c) -
//     written every frame while a speed is picked; the track's own values are put back for "Default" and at every scene load
// Log: <game>\H5TrackLoader\pit_speed.log
using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
using HarmonyLib;


namespace H5PitSpeed
{
	internal static class PluginInfo
	{
		public const string LogName = "pit_speed.log";
		public const string Short = "Pit Speed plugin";
	}

	public static class Feature
	{
		private static int s_started, s_hooked;

		public static void Start()
		{
			if (Interlocked.Exchange(ref s_started, 1) == 1) return;
			try
			{
				File.WriteAllText(Entrypoint.LogPath(), "");
				Entrypoint.Log("H5 Pit Speed 1.0 started; track loader " + (Loader.Asm == null ? "none found" : Loader.Asm.GetName().Name + " " + Loader.Version()));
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
			try { PitSpeed.Install(new Harmony("h5.pitspeed")); } catch (Exception ex) { Entrypoint.Log("pit speed not hooked: " + ex); }
		}
	}
}
