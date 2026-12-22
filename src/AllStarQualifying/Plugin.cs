// H5 All-Star Qualifying 1.0 (2026-12-12, tester): the All-Star
// qualifying of the H5 Track Loader (AllStarQualifying.cs, QualifyLaps.cs, QualifyFormatSetting.cs - copied unchanged apart from the
// namespace) as an H5 Core plugin: <game>\H5TrackLoader\plugins\H5AllStarQualifying.dll. H5 Core calls Plugin.Start after the track
// loader; the hooks go in when the game's Assembly-CSharp arrives (as the loader does it), with H5 Core's Harmony (H5TL.Harmony.dll).
// Who runs it:
//   - a track loader built 2026-12-12 or later (it has H5TrackLoader.QualifyHandOff) sees this plugin's file and leaves All-Star qualifying
//     to it -> the plugin runs it
//   - an older track loader with All-Star qualifying built in hooks it itself -> the plugin stays off (two copies would fight) and says so
//   - a track loader without it (or none) -> the plugin runs it
// Log: <game>\H5TrackLoader\allstar_qualifying.log. Settings: <game>\H5TrackLoader\qualifying.txt (the same file as the loader's).
using System;
using System.IO;
using System.Reflection;
using System.Threading;
using HarmonyLib;


namespace H5AllStarQualifying
{
	public static class Feature
	{
		private static int s_started, s_hooked;

		public static void Start()
		{
			if (Interlocked.Exchange(ref s_started, 1) == 1) return;
			try
			{
				File.WriteAllText(Entrypoint.LogPath(), "");
				Entrypoint.Log("H5 All-Star Qualifying 1.0 started (" + typeof(Feature).Assembly.Location + ")");
				string why = LoaderHasItsOwn();
				if (why != null)
				{
					Entrypoint.Log("staying off: " + why);
					return;
				}
				AppDomain.CurrentDomain.AssemblyLoad += (s, e) => Check(e.LoadedAssembly);
				foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies()) Check(a);
			}
			catch (Exception ex)
			{
				Entrypoint.Log("start failed: " + ex);
			}
		}

		// an older track loader that hooks All-Star qualifying itself (no hand-off) -> two copies would fight
		private static string LoaderHasItsOwn()
		{
			foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
			{
				if (a.GetName().Name != "H5TrackLoader" && a.GetName().Name != "H5TrackLoader.Main") continue;
				if (a.GetType("H5TrackLoader.AllStarQualifying", false) == null) continue;
				if (a.GetType("H5TrackLoader.QualifyHandOff", false) != null) continue;
				string v = "?";
				try { v = System.Diagnostics.FileVersionInfo.GetVersionInfo(a.Location).FileVersion; } catch (Exception) { }
				return "the track loader in this game (" + v + ") has All-Star qualifying built in and runs it itself - nothing is lost; install a mod with a newer track loader to let this plugin run it";
			}
			return null;
		}

		private static void Check(Assembly a)
		{
			if (a.GetName().Name != "Assembly-CSharp" || Interlocked.Exchange(ref s_hooked, 1) == 1) return;
			try
			{
				Harmony h = new Harmony("h5.allstarqualifying");
				try { QualifyLaps.Install(h); } catch (Exception ex) { Entrypoint.Log("qualify laps not hooked: " + ex); }
				try { AllStarQualifying.Install(h); } catch (Exception ex) { Entrypoint.Log("all-star qualifying not hooked: " + ex); }
				try { QualifyFormatSetting.Install(h); } catch (Exception ex) { Entrypoint.Log("qualifying format setting not hooked: " + ex); }
			}
			catch (Exception ex)
			{
				Entrypoint.Log("hooks failed: " + ex);
			}
		}
	}

	// the few things the three files used from the track loader: its log (here our own, in the same folder) and its own-slot tracks' slot.txt
	internal static class Entrypoint
	{
		private static string s_dir;

		// <game>\H5TrackLoader (the plugin sits in H5TrackLoader\plugins\ or a sub-folder of it)
		private static string Dir()
		{
			if (s_dir != null) return s_dir;
			string d = Path.GetDirectoryName(typeof(Feature).Assembly.Location);
			for (string x = d; x != null; x = Path.GetDirectoryName(x))
				if (string.Equals(Path.GetFileName(x), "H5TrackLoader", StringComparison.OrdinalIgnoreCase)) { s_dir = x; return x; }
			s_dir = Path.Combine(Environment.CurrentDirectory, "H5TrackLoader");
			return s_dir;
		}

		public static string LogPath()
		{
			return Path.Combine(Dir(), "allstar_qualifying.log");
		}

		public static void Log(string line)
		{
			try { File.AppendAllText(LogPath(), DateTime.Now.ToString("HH:mm:ss.fff") + " " + line + Environment.NewLine); } catch { }
			UnityLog.Write("[H5 All-Star Qualifying] " + line);
		}
	}

	// own-slot tracks (the track loader's add-on tracks) and their slot.txt values, read from the loaded track loader; none without one
	internal static class Tracks
	{
		public class Slot
		{
			public System.Collections.Generic.Dictionary<string, string> kv = new System.Collections.Generic.Dictionary<string, string>();
			public string S(string k, string def = null) { string v; return kv.TryGetValue(k, out v) ? v : def; }
		}

		public static System.Collections.Generic.List<Slot> Slots()
		{
			System.Collections.Generic.List<Slot> r = new System.Collections.Generic.List<Slot>();
			try
			{
				foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
				{
					Type t = a.GetType("H5TrackLoader.Tracks", false);
					if (t == null) continue;
					MethodInfo m = t.GetMethod("Slots", BindingFlags.Public | BindingFlags.Static);
					System.Collections.IEnumerable list = m == null ? null : m.Invoke(null, null) as System.Collections.IEnumerable;
					if (list == null) continue;
					foreach (object o in list)
					{
						FieldInfo f = o.GetType().GetField("kv");
						System.Collections.Generic.Dictionary<string, string> kv = f == null ? null : f.GetValue(o) as System.Collections.Generic.Dictionary<string, string>;
						if (kv != null) r.Add(new Slot { kv = kv });
					}
					break;
				}
			}
			catch (Exception ex)
			{
				Entrypoint.Log("track slots not read: " + ex.Message);
			}
			return r;
		}
	}
}
