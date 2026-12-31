// NH5 Enhancements 1.8.5 (2026-12-31): Engine Power marked as beta, cars over 200 mph at superspeedways (CornerCarry.cs), + longer gears at Jefferson and Richmond Dirt, OVERTIME by the engine's own sign, Stage Laps, tires that hold at superspeedways with more power; 1.8.1: + Road Course Pole, laps led in the race results (LapsLed.cs), quicker season change; + FSR 3 and Frame Cap (Fsr3.cs, FsrAuto.cs), smart cautions, racing to the line, pace lap, Daytona Duels (AllTracks\Duels.cs), driver names, About texts on Options > Display.
// NH5 Enhancements 1.7 (2026-12-29): + panic near wrecks (AiPanic.cs), more ways to spin (AiMistakes.cs), calmer blowovers (Flight.cs).
// NH5 Enhancements 1.6 (2026-12-27): + replays, tickers and other displays, big wrecks, DNFs, start formation, crash limiter (PitRoad\).
// NH5 Enhancements 1.5 (2026-12-26): + All Tracks (AllTracks\, was H5AllTracks.dll), AI drivers, tire failures, caution and restart driving, dirt (PitRoad\).
// NH5 Enhancements 1.4 (2026-12-23): + Pit Road Driving (PitRoad\).
// NH5 Enhancements 1.3 (2026-12-22): + Field Size (FieldSize\).
// NH5 Enhancements 1.2 (2026-12-19; 1.1 same day): + Horsepower (Horsepower\, was H5Horsepower.dll), more Draft Effect choices (DraftEffect\).
// NH5 Enhancements 1.0 (2026-12-14, tester): H5 Race Settings + H5 Driver Ratings in one plugin,
// <game>\H5TrackLoader\plugins\NH5Enhancements.dll. Parts: RaceLength, AllStarQualifying, PitSpeed (= H5 Race Settings 1.0) and DriverRatings (new). Each part keeps its namespace/Harmony id/log.
// Old stand-alone files (H5RaceSettings.dll, H5DriverRatings.dll and the three before) keep their part off here. Original header of H5 Race Settings 1.0 (2026-12-14, tester):
// one H5 Core plugin, <game>\H5TrackLoader\plugins\H5RaceSettings.dll, that holds what were three plugins:
//   - H5RaceLength:        more race length percentages (30% ... 95% in steps of 5)           - RaceLength\
//   - H5AllStarQualifying: All-Star qualifying formats in the race settings (qualifying.txt) - AllStarQualifying\
//   - H5PitSpeed:          Options > Driving > Pit Road Speed (Default, 35 ... 150 mph, No Limit) - PitSpeed\
// Each part keeps its own namespace, Harmony id and log file (race_length.log, allstar_qualifying.log, pit_speed.log), and its own code
// unchanged. H5 Core calls Plugin.Start, which starts the parts. If an old stand-alone plugin file of a part is still in the plugins
// folder (H5RaceLength.dll, H5AllStarQualifying.dll, H5PitSpeed.dll) that part stays off here, so nothing is hooked twice.
using System;
using System.IO;
using System.Reflection;
using System.Threading;

[assembly: AssemblyTitle("NH5 Enhancements")]
[assembly: AssemblyProduct("NH5 Enhancements")]
[assembly: AssemblyVersion("1.8.5.0")]
[assembly: AssemblyFileVersion("1.8.5.0")]
[assembly: AssemblyInformationalVersion("1.8.5")]

namespace NH5Enhancements
{
	public static class Plugin
	{
		private static int s_started;

		public static void Start()
		{
			if (Interlocked.Exchange(ref s_started, 1) == 1) return;
			string dir = null;
			try { dir = Path.GetDirectoryName(typeof(Plugin).Assembly.Location); } catch (Exception) { }
			if (dir != null && File.Exists(Path.Combine(dir, "H5RaceSettings.dll")))
			{
				try { File.AppendAllText(Path.Combine(Path.Combine(dir, ".."), "race_settings.log"), DateTime.Now.ToString("HH:mm:ss.fff") + " H5RaceSettings.dll is still in the plugins folder - race length / all-star qualifying / pit speed are left to it (delete it to use NH5 Enhancements)" + Environment.NewLine); } catch (Exception) { }
			}
			else
			{
			Part("H5RaceLength", dir, H5RaceLength.Feature.Start);
			Part("H5AllStarQualifying", dir, H5AllStarQualifying.Feature.Start);
			Part("H5PitSpeed", dir, H5PitSpeed.Feature.Start);
			}
			Part("H5PitRoad", dir, H5PitRoad.Feature.Start);   // 2026-12-23 (1.4): Options > Driving > PIT ROAD > Pit Road Driving (Automatic, Manual + Limiter, Manual), Pit Exit Driving, Pit Exit Speeding Penalty, Pit Speeding Tolerance
			Part("H5TireWear", dir, H5TireWear.Feature.Start);   // 2026-12-14: tire / fuel wear 5x ... 12x
			Part("H5DriverRatings", dir, H5DriverRatings.Feature.Start);
			Part("H5Horsepower", dir, H5Horsepower.Feature.Start);   // 2026-12-19 (1.1): engine power, grip, gearing, handling, tire heat, AI - Options > Driving > ENGINE
			Part("H5DraftEffect", dir, H5DraftEffect.Feature.Start);   // 2026-12-19 (1.1): Draft Effect rows get 0x, 0.25x, 0.5x and 1.5x ... 5x
			Part("H5FieldSize", dir, H5FieldSize.Feature.Start);   // 2026-12-22 (1.3): Options > Driving > FIELD > Field Size (Default, 10 ... 38 cars)
			Part("H5AllTracks", dir, H5AllTracks.Feature.Start);   // 2026-12-25 (1.5): every installed track with every series in single race
		}

		private static void Part(string oldName, string dir, Action start)
		{
			try
			{
				if (dir != null && File.Exists(Path.Combine(dir, oldName + ".dll")))
				{
					File.AppendAllText(Path.Combine(Path.Combine(dir, ".."), "race_settings.log"), DateTime.Now.ToString("HH:mm:ss.fff") + " " + oldName + ".dll is still in the plugins folder - that part is left to it (delete the old file to use the combined one)" + Environment.NewLine);
					return;
				}
				start();
			}
			catch (Exception ex)
			{
				try { File.AppendAllText(Path.Combine(Path.Combine(dir ?? ".", ".."), "race_settings.log"), oldName + " part failed: " + ex + Environment.NewLine); } catch (Exception) { }
			}
		}
	}
}
