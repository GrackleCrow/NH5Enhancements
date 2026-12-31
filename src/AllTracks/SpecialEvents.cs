// Special events (2026-12-28, tester): the 2020 Busch Clash, the 2015 and
// the 2020 All-Star Race, on the single race track screen of the Cup league as further races of Daytona, Charlotte and Bristol (the game's own Cycle Event button).
// Each is a copy of a race the game has at that track, with its own name, laps, stages and a small field, known like the All Tracks copies only by its id.
// The field: the drivers who were really in it, as far as the season has them, then from the top of the season's list. A smaller Field Size still counts.
// Logo: H5TrackLoader/special_events/<key>.png of the player's own, else the track's. No logo comes with the plugin.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using HarmonyLib;
using MGI;
using MGI.EventData;
using MGI.UI.Screens.Common_MachTrackSelection;
using UnityEngine;

namespace H5AllTracks
{
	internal static class SpecialEvents
	{
		// how the race is run (H5PitRoad.SegmentRace): average = mandatory stop in the order of the average finish, choose = choose rule at restarts, stop = qualifying with a four-tire stop
		internal class Format { public string name; public bool average, choose, stop, green, old; }      // green = only green laps count in the last segment, old = restarts as until 2009 (SegmentMath.Old)
		private class Special { public Format rules; public string key, name, track, from; public bool night, schemes; public int laps, cars; public int[] ends; public string[] who; }

		private const string Y2020 = "Kurt Busch|Brad Keselowski|Kevin Harvick|Ryan Newman|Chase Elliott|Denny Hamlin|Ryan Blaney|Kyle Busch|Martin Truex|Erik Jones|Joey Logano|Jimmie Johnson|Alex Bowman|Aric Almirola|William Byron|Clint Bowyer";
		private static readonly Special[] All =
		{
			// two segments, 25 + 50 laps
			new Special { key = "busch_clash", name = "Busch Clash", track = "Daytona", from = "Daytona500", laps = 75, ends = new[] { 25 }, cars = 18, who = (Y2020 + "|Austin Dillon|Kyle Larson").Split('|') },
			// 25 + 25 + 25 + 25 + 10 laps
			new Special { key = "all_star_2015", name = "2015 All-Star Race", track = "Charlotte", from = "Charlotte-Event3", night = true, laps = 110, ends = new[] { 25, 50, 75, 100 }, cars = 20, rules = new Format { name = "2015 All-Star Race", green = true, average = true, stop = true },
				who = "Jamie McMurray|Brad Keselowski|Kevin Harvick|Kasey Kahne|Denny Hamlin|Tony Stewart|Kyle Busch|Carl Edwards|Matt Kenseth|Joey Logano|Jeff Gordon|Ryan Newman|Kurt Busch|Aric Almirola|AJ Allmendinger|Jimmie Johnson|Dale Earnhardt|Greg Biffle|Clint Bowyer|Danica Patrick".Split('|') },
			// 55 + 35 + 35 + 15 laps
			new Special { key = "all_star_2020", name = "2020 All-Star Race", track = "Bristol", from = "Bristol-Event2", night = true, schemes = true, laps = 140, ends = new[] { 55, 90, 125 }, cars = 20, rules = new Format { name = "2020 All-Star Race", green = true, choose = true }, who = (Y2020 + "|Cole Custer|Matt Kenseth|Justin Haley|Matt DiBenedetto").Split('|') },
			// qualifying, one of the two Duels, the 500 (Duels.cs)
			new Special { key = Duels.KEY, name = "Daytona Duels + 500", track = "Daytona", from = "Daytona500", laps = 200, ends = new[] { 65, 130 }, cars = 64, who = new string[0] },
		};
		private static readonly Dictionary<string, EventInfo> s_made = new Dictionary<string, EventInfo>();      // by race id
		private static int s_errors; private static string s_said, s_staged;
		private static FieldInfo s_indy; private static bool s_looked, s_offered;

		internal static void Install(Harmony h)
		{
			h.Patch(AccessTools.Method(typeof(TrackSelectionInfo), "SetEvent"), null, new HarmonyMethod(typeof(SpecialEvents), "AfterSetEvent"));
			h.Patch(AccessTools.Method(typeof(CarList), "SetParticipants", new Type[] { typeof(List<CarEntry>) }), new HarmonyMethod(typeof(SpecialEvents), "BeforeField") { priority = Priority.First });
			h.Patch(AccessTools.Method(typeof(PhysType.StageConfiguration), "CreateFromEventInfo"), new HarmonyMethod(typeof(SpecialEvents), "BeforeStages"));
			Entrypoint.Log("special events: hooked");
		}
		private static void Error(string what, Exception ex) { if (s_errors++ < 5) Entrypoint.Log("special events: " + what + " failed: " + ex); }

		// at every start of the Cup store and before the track screen: into its look-up by id. prefix = "Cup..."
		internal static void Add(string prefix, EventList list, IDictionary<EventId, IEventInfo> dict)
		{
			foreach (Special s in All)
				try
				{
					string id = Id(prefix, s); EventInfo ev;
					if (!s_made.TryGetValue(id, out ev) || !Alive(ev))
					{
						EventInfo src = null; int best = -1;
						foreach (object o in (System.Collections.IEnumerable)list)
						{
							EventInfo e = o as EventInfo; if (e == null || e.track == null || e.track.resourceId != s.track) continue;
							int fit = (AllTracks.Id(e).EndsWith("_" + s.from, StringComparison.Ordinal) ? 2 : 0) + ((e.timeOfDay == TimeOfDay.NIGHT) == s.night ? 1 : 0);
							if (fit > best) { best = fit; src = e; }
						}
						if (src == null) continue;      // this season does not go there
						EventInfo fresh = Make(s, src, id); if (ev != null) AllTracks.Renew(ev, fresh); else s_made[id] = ev = fresh;      // a championship under way holds on to this very object
						if (s.key == Duels.KEY) Duels.Made(ev, src, list, Logo(s.key));
						Entrypoint.Log("special events: " + s.name + " from " + AllTracks.Id(src) + ", " + s.laps + " laps");
					}
					dict[((IIdResourceType<EventId>)ev).id] = ev;
				}
				catch (Exception ex) { Error(s.name, ex); }
		}
		private static string Id(string prefix, Special s) { return prefix + "_" + s.track + "-Special-" + s.key; }
		private static bool Alive(EventInfo e) { return e != null && (e.track as UnityEngine.Object) != null; }
		private static int End(Special s, int i) { return i < s.ends.Length ? s.ends[i] : 0; }
		private static EventInfo Make(Special s, EventInfo src, string id)
		{
			EventInfo ev = AllTracks.Make(src, id, LeagueType.CUP);
			AllTracks.Set(ev, "_eventName", s.name); AllTracks.Set(ev, "_laps", s.laps); AllTracks.Set(ev, "_stage1EndLap", End(s, 0)); AllTracks.Set(ev, "_stage2EndLap", End(s, 1)); AllTracks.Set(ev, "_stage3EndLap", End(s, 2));
			if (s.night && src.timeOfDay != TimeOfDay.NIGHT) Night(ev);
			UnityEngine.Object refs = AccessTools.Field(typeof(EventInfo), "_refs").GetValue(ev) as UnityEngine.Object; if (refs == null) return ev;
			refs = UnityEngine.Object.Instantiate(refs); refs.hideFlags = HideFlags.DontUnloadUnusedAsset;      // the source race keeps its logo
			AllTracks.Set(refs, "_eventLogo", Logo(s.key) ?? src.track.logoTexture); AllTracks.Set(ev, "_refs", refs);
			return ev;
		}
		// the only Charlotte oval race of the Cup season, the 600, starts at 5 pm in daylight (tester, 2026-12-29: "adjust timing for the 2015 all star, the race starts mid day"): the clock and skies of
		// the game's own night races (Bristol, Iowa): practice in the afternoon, qualifying at sunset, dusk at the start, then night
		private static void Night(EventInfo ev)
		{
			string[] part = { "practice", "qualify", "stage1", "stage2", "stage3" }; float[] hour = { 17f, 18f, 1f, 1f, 1f }; int[] sky = { 0, 2, 3, 6, 5 };
			for (int i = 0; i < part.Length; i++) { AllTracks.Set(ev, "_" + part[i] + "Hour", hour[i]); AllTracks.Set(ev, "_" + part[i] + "SkyIdx", sky[i]); AllTracks.Set(ev, "_" + part[i] + "SunOverride", Vector3.zero); }
			AllTracks.Set(ev, "_timeOfDay", TimeOfDay.NIGHT); Entrypoint.Log("special events: " + ev.eventName + ": a night race");
		}
		private static Sprite Logo(string key)
		{
			string f = Path.Combine(Path.Combine(Entrypoint.Dir(), "special_events"), key + ".png"); if (!File.Exists(f)) return null;
			byte[] raw; try { raw = File.ReadAllBytes(f); } catch (Exception ex) { Error("logo " + key, ex); return null; }
			Texture2D t = new Texture2D(4, 4, TextureFormat.RGBA32, true); if (!t.LoadImage(raw)) { UnityEngine.Object.Destroy(t); return null; }
			t.wrapMode = TextureWrapMode.Clamp; t.hideFlags = HideFlags.DontUnloadUnusedAsset;
			Sprite sp = Sprite.Create(t, new Rect(0f, 0f, t.width, t.height), new Vector2(0.5f, 0.5f), 100f); sp.hideFlags = HideFlags.DontUnloadUnusedAsset; return sp;
		}

		// the Cup league's track screen: behind the track's own races
		internal static void Show(string prefix, EventList list, List<TrackSelectionInfo> screen, bool builder)
		{
			if (Indy()) return;                                  // sits on the Cup league with its own laps and logos per track
			foreach (Special s in All)
			{
				if (builder && s.key != Duels.KEY) continue;
				EventInfo ev; if (!s_made.TryGetValue(Id(prefix, s), out ev) || !Alive(ev)) continue; EventId id = ((IIdResourceType<EventId>)ev).id; if (list.GetById(id) == null || (builder && MGI.GameState.EventListUtil.GetEventInfo(id) == null)) continue;
				foreach (TrackSelectionInfo i in screen) if (i.trackInfo != null && i.trackInfo.resourceId == s.track && !i.eventIds.Contains(id)) { i.AddEvent(id); if (builder && !s_offered) { s_offered = true; Entrypoint.Log("championship builder: " + s.name + " offered at " + s.track); } }
			}
		}
		private static bool Indy()
		{
			if (!s_looked) { s_looked = true; Type t = Loader.T("H5TrackLoader.IndyCar"); s_indy = t == null ? null : t.GetField("Active", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic); }
			return s_indy != null && s_indy.FieldType == typeof(bool) && (bool)s_indy.GetValue(null);
		}
		// the race driven last is not on this screen (another series): the track's first race instead of none at all
		private static void AfterSetEvent(TrackSelectionInfo __instance, ref int ___savedIndex) { if (___savedIndex < 0 && __instance.eventIds.Count > 0) ___savedIndex = 0; }

		internal static Format Rules() { if (MGIOptionsHub.IsMultiplayer()) return null; Special s = Now(); return s == null ? null : s.rules; }
		internal static bool AllStar() { return Rules() != null; }
		internal static int Cars() { Special s = Now(); int n = s == null ? 0 : s.cars; return H5FieldSize.FieldSize.Max > 0 ? Math.Min(n, H5FieldSize.FieldSize.Max) : n; }
		private static Special Now()
		{
			MGIOptionsHub g = MGIOptionsHub.GetGlobal(); return Of(g == null ? null : g.GetEventInfo());
		}
		private static Special Of(IEventInfo e)
		{
			if (e == null) return null;
			string id = AllTracks.Id(e); foreach (Special s in All) if (id.EndsWith("-Special-" + s.key, StringComparison.Ordinal)) return s;
			return null;
		}
		// the segments. The game's own function knows races with two or three breaks only and leaves out all stages with one; the engine itself takes up to eight.
		// As the game counts: the lap after the last of the stage, by the length of the race. A short race loses the breaks that would fall together.
		private static bool BeforeStages(IEventInfo e, int lap_count, ref PhysType.StageConfiguration __result)
		{
			try
			{
				Special s = Of(e); if (s == null) return true;
				PhysType.StageConfiguration c = PhysType.StageConfiguration.CreateEmpty(); int[] ends = s.key == Duels.KEY && Duels.Now == Duels.DUEL ? new int[0] : s.ends; int n = 0, before = 1; string laps = "";
				int even = 0;                                              // 2015: the first four segments are equally long in a short race too, the last one gets the rest
				if (s.rules != null && s.rules.average) { even = (int)Math.Floor((float)s.ends[0] * lap_count / s.laps + 0.5f); while (even > 0 && even * s.ends.Length > lap_count - 2) even--; }
				for (int i = 0; i < ends.Length; i++)
				{
					int at = even > 0 ? even * (i + 1) + 1 : (ends[i] + 1) * lap_count / s.laps; if (at <= before || at >= lap_count) continue;
					c.end_lap[n++] = before = at; laps += (laps == "" ? "" : ", ") + (at - 1);
				}
				c.stage_cnt = n == 0 ? 0 : n + 1; __result = c;
				string msg = "special events: " + s.name + ": " + lap_count + " laps, segments end on lap " + (n == 0 ? "-" : laps); if (msg != s_staged) { s_staged = msg; Entrypoint.Log(msg); }
				return false;
			}
			catch (Exception ex) { Error("segments", ex); return true; }
		}
		private static void BeforeField(ref List<CarEntry> __0)
		{
			try
			{
				if (FanVote.Ours) return; List<CarEntry> l = __0; if (l == null) return; bool mp = MGIOptionsHub.IsMultiplayer(); Special s = Now(); bool allstar = !mp && s != null && s.rules != null, first = FanVote.New(allstar); if (s == null || mp) { Duels.End(); return; }
				if (s.key == Duels.KEY) { int cars = 0; foreach (CarEntry e in l) if (e != null && !e.IsPaceCar()) cars++; Duels.New(cars); return; } Duels.End();
				if (s.schemes) try { l = __0 = AllStarSchemes.Put(l); } catch (Exception ex) { Error("schemes", ex); }
				if (first) { string all = "special events: " + s.name + ": the whole field qualifies"; if (all != s_said) { s_said = all; Entrypoint.Log(all); } return; }      // FanVote.cs picks after qualifying
				int racing = 0, real = 0, n = 0; bool[] keep = new bool[l.Count];
				for (int i = 0; i < l.Count; i++)
				{
					CarEntry e = l[i]; if (e == null || e.IsPaceCar()) { keep[i] = true; continue; }
					racing++; if (e.IsNetCar()) return; if (e.IsPlayerCar()) { keep[i] = true; n++; }
				}
				int max = Cars(); if (racing <= max) return; if (allstar && max > n + 1) max--; else allstar = false;      // one place for the fan vote
				List<string> left = new List<string>(); foreach (string w in s.who) left.Add(Letters(w));
				for (int i = 0; i < l.Count && n < max; i++)
				{
					if (keep[i]) continue; string name = Letters(Name(l[i])); if (name.EndsWith("jr", StringComparison.Ordinal)) name = name.Substring(0, name.Length - 2);
					if (left.Remove(name)) { keep[i] = true; n++; real++; }                        // once each
				}
				for (int i = 0; i < l.Count && n < max; i++) if (!keep[i]) { keep[i] = true; n++; }
				if (allstar)
				{
					List<int> rest = new List<int>(); for (int i = 0; i < l.Count; i++) if (!keep[i]) rest.Add(i);
					int fan = rest[FanVote.Pick(rest.Count)]; keep[fan] = true; n++; FanVote.Name = Name(l[fan]); FanVote.Who = l[fan].persona; Entrypoint.Log("fan vote: no qualifying, " + FanVote.Name + " is in");
				}
				List<CarEntry> kept = new List<CarEntry>(); for (int i = 0; i < l.Count; i++) if (keep[i]) kept.Add(l[i]);
				__0 = kept;                                                                         // a new list: the caller's may be a reused roster
				string msg = "special events: " + s.name + ": " + racing + " -> " + n + " cars, " + real + " AI drivers of the real field"; if (msg != s_said) { s_said = msg; Entrypoint.Log(msg); }
			}
			catch (Exception ex) { Error("field", ex); }
		}
		internal static string Name(CarEntry e) { return e.persona != null && !string.IsNullOrEmpty((e.persona.driverName ?? "").Trim()) ? e.persona.driverName : e.driver_name ?? ""; }
		private static string Letters(string s) { StringBuilder b = new StringBuilder(); foreach (char c in s) if (char.IsLetter(c)) b.Append(char.ToLowerInvariant(c)); return b.ToString(); }
	}
}
