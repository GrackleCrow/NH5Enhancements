// All Tracks (2026-12-25, was H5AllTracks.dll 1.3; tester; first, tester): every installed track can be picked with every series on the
// single race track screen and in the championship builder. Part of NH5 Enhancements, no menu row. <game>\H5TrackLoader\all_tracks.txt: on = 1 | 0.
// Log: <game>\H5TrackLoader\all_tracks.log (and loader.log). How it works: AllTracks.cs (the list) and Fallbacks.cs (the race).
using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
using HarmonyLib;


namespace H5AllTracks
{
	internal static class PluginInfo
	{
		public const string LogName = "all_tracks.log";
		public const string Short = "All Tracks";
	}

	public static class Feature
	{
		private static int s_started;

		// NH5Enhancements.Plugin calls this once the game code is loaded
		public static void Start()
		{
			if (Interlocked.Exchange(ref s_started, 1) == 1) return;
			try { File.WriteAllText(Entrypoint.LogPath(), ""); } catch (Exception) { }
			try
			{
				Entrypoint.Log("All Tracks (NH5 Enhancements 1.8.5) started; track loader " + (Loader.Asm == null ? "none found" : Loader.Asm.GetName().Name + " " + Loader.Version()));
				if (!ReadSettings()) { Entrypoint.Log("off (on = 0 in all_tracks.txt)"); return; }
				Harmony h = new Harmony("h5.alltracks");
				// the race fallbacks first: without them the added races must not be offered
				Fallbacks.Install(h);
				AllTracks.Install(h);
				try { SavedSeasons.Install(h); } catch (Exception ex) { Entrypoint.Log("saved championships not hooked: " + ex); }
				try { StageSky.Install(h); } catch (Exception ex) { Entrypoint.Log("stage sky not hooked: " + ex); }
				try { FanVote.Install(h); } catch (Exception ex) { Entrypoint.Log("fan vote not hooked: " + ex); }
				try { Duels.Install(h); } catch (Exception ex) { Entrypoint.Log("duels not hooked: " + ex); }
				try { SpecialEvents.Install(h); } catch (Exception ex) { Entrypoint.Log("special events not hooked: " + ex); }
			}
			catch (Exception ex) { Entrypoint.Log("start failed: " + ex); }
		}

		private static bool ReadSettings()
		{
			string f = Path.Combine(Entrypoint.Dir(), "all_tracks.txt");
			if (!File.Exists(f))
			{
				try { File.WriteAllText(f, "# All Tracks (NH5 Enhancements): every installed track with every series in single race and in championships you build. Leave it on while such a championship is under way. Restart the game after a change.\r\non = 1\r\n# AI pace of Cup, Xfinity and Truck cars on dirt, as a share of the dirt cars' pace (higher = faster AI)\r\ndirt_ai = 0.95\r\n# AI pace of the dirt cars on pavement, as a share of the Cup cars' pace (a guess: raise it if the AI is too slow)\r\npavement_ai = 1.10\r\n"); } catch (Exception) { }
				return true;
			}
			bool on = true;
			foreach (string raw in File.ReadAllLines(f))
			{
				string line = raw.Split('#')[0];
				int eq = line.IndexOf('=');
				if (eq < 0) continue;
				string k = line.Substring(0, eq).Trim().ToLowerInvariant(), v = line.Substring(eq + 1).Trim().ToLowerInvariant();
				float x;
				if (k == "on") on = v != "0" && v != "off";
				else if ((k == "dirt_ai" || k == "pavement_ai") && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out x) && x >= 0.5f && x <= 1.5f)
				{
					if (k == "dirt_ai") Fallbacks.DirtAi = x; else Fallbacks.PavementAi = x;
				}
			}
			return on;
		}
	}
}
