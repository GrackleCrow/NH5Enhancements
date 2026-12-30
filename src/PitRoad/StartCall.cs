// NH5 Enhancements - a call from the TV booth when the race goes green (2026-12-28 tester).
// Nothing of it is in this plugin: it plays the player's own recordings from H5TrackLoader/sounds/start_call, as calls.txt there says. Without that file there is no call.
// tools/Nascar15Sounds gets them out of the player's own NASCAR '15 and writes calls.txt. File names with or without .wav, .mp3, .ogg.
//   general: a.wav, b.wav                 any track without a line of its own
//   Atlanta: c.wav                        resource id of the track; Heat 5's name for it has to begin the same, so that a mod in its place gets the general one
//   Bristol night: d.wav                  only in the night race (or: day)
//   Daytona "Daytona 500": e.wav          only in the race with that in its name
//   volume: 1.0
// The most exact line counts; of several recordings one is drawn, not the same twice running.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace H5PitRoad
{
	internal static class StartCall
	{
		public static readonly string[] Keys = { "on", "off" };
		private static int s_set, s_errors; private static string s_last = "", s_name = ""; private static bool s_have, s_loaded, s_called; private static FMOD.Channel s_ch; private static float s_volume = 1f;
		private static FMOD.Sound s_sound; private static readonly Random s_rnd = new Random();

		internal static int Setting { get { return s_set; } }
		internal static void Read(string val) { s_set = Math.Max(0, Array.IndexOf(Keys, val)); }
		internal static void Reset() { s_set = 0; }
		private static void Say(string what) { Entrypoint.Log("start call: " + what); }

		// the cars roll to the start: the recording is read now, not at the green
		internal static void Rolling()
		{
			if (s_set != 0 || s_errors > 2) return;
			try
			{
				Drop();
				string dir = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(typeof(UnityEngine.Object).Assembly.Location))), "H5TrackLoader/sounds/start_call"), list = Path.Combine(dir, "calls.txt");
				if (!File.Exists(list)) return;
				IEventInfo e = MGIOptionsHub.GetGlobal().GetEventInfo(); ITrackInfo t = e == null ? null : e.track;
				string id = t == null ? "" : t.resourceId, called = t == null ? "" : t.trackName, race = e == null ? "" : e.eventName; bool night = e != null && e.timeOfDay == MGI.EventData.TimeOfDay.NIGHT;
				string line; List<string> files = Pick(File.ReadAllLines(list), id, called, race, night, out line, out s_volume);
				files.RemoveAll(f => f.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 || TirePop.Own(dir, f) == null);
				if (files.Count == 0) { Say("no recording for " + id + (line == "" ? "" : " (line '" + line + "': files not found)")); return; }
				if (files.Count > 1) files.Remove(s_last);
				s_name = s_last = files[s_rnd.Next(files.Count)];
				FMOD.RESULT r = FMODUnity.RuntimeManager.LowlevelSystem.createSound(TirePop.Own(dir, s_name), FMOD.MODE.CREATESAMPLE | FMOD.MODE._2D | FMOD.MODE.LOOP_OFF, out s_sound);
				s_have = s_loaded = r == FMOD.RESULT.OK; Say(id + (night ? ", night" : ", day") + ", '" + race + "': " + s_name + " (line '" + line + "')" + (s_have ? "" : ": " + r));
			}
			catch (Exception ex) { s_errors++; Say("not ready: " + ex); }
		}
		internal static void Green()
		{
			if (!s_have) return; s_have = false;
			try
			{
				FMOD.RESULT r = FMODUnity.RuntimeManager.LowlevelSystem.playSound(s_sound, TirePop.Group(), true, out s_ch);
				if (r == FMOD.RESULT.OK) { s_called = true; s_ch.setPriority(0); s_ch.setVolume(s_volume); r = s_ch.setPaused(false); }
				Say("green: " + s_name + ": " + r);
			}
			catch (Exception ex) { s_errors++; Say("failed: " + ex); }
		}
		// the last race's recording; long over, or the race was started again in the middle of it
		private static void Drop() { s_have = false; bool on; if (s_called && s_ch.isPlaying(out on) == FMOD.RESULT.OK && on) s_ch.stop(); s_called = false; if (s_loaded) s_sound.release(); s_loaded = false; }

		// the recordings of the most exact line for this race; no game types: tested outside it
		internal static List<string> Pick(string[] lines, string id, string called, string race, bool night, out string from, out float volume)
		{
			List<string> best = new List<string>(); int most = -1; from = ""; volume = 1f;
			foreach (string raw in lines)
			{
				string s = raw.Trim(); int at = s.IndexOf(':'); if (at <= 0 || s[0] == '#') continue;
				string key = s.Substring(0, at).Trim(), val = s.Substring(at + 1).Trim(); int score = 0;
				if (Same(key, "volume")) { float v; if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v >= 0f && v <= 2f) volume = v; continue; }
				int q = key.IndexOf('"'), z = key.LastIndexOf('"'); string only = z > q && q >= 0 ? key.Substring(q + 1, z - q - 1) : null; if (only != null) key = (key.Substring(0, q) + key.Substring(z + 1)).Trim();
				if (only != null) { if (only == "" || (race ?? "").IndexOf(only, StringComparison.OrdinalIgnoreCase) < 0) continue; score += 4; }
				string[] w = key.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); if (w.Length == 0) continue; string last = w[w.Length - 1];
				if (w.Length > 1 && (Same(last, "day") || Same(last, "night"))) { if (Same(last, "night") != night) continue; score += 2; }
				if (!Same(w[0], "general")) { if (!Same(w[0], id) || !Letters(called).StartsWith(Letters(w[0]), StringComparison.Ordinal)) continue; score += 8; }
				if (score < most) continue; if (score > most) { best.Clear(); most = score; from = s.Substring(0, at).Trim(); }
				foreach (string f in val.Split(',')) if (f.Trim() != "") best.Add(f.Trim());
			}
			return best;
		}
		private static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
		private static string Letters(string s) { StringBuilder b = new StringBuilder(); foreach (char c in s ?? "") if (char.IsLetterOrDigit(c)) b.Append(char.ToLowerInvariant(c)); return b.ToString(); }
	}
}
