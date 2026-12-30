// The fan vote of the two All-Star special events (2026-12-29, tester).
// The whole field practises and qualifies (SpecialEvents.BeforeField leaves it alone). When the race's menu opens after that, the best 19 and one of the others are the field and the track is loaded once more
// with those 20: the engine cannot lose cars while it runs. The second load is our own piece of the game's race coroutine (MGI.UI.UIRaceEntryPoint.do_race_impl), run inside its leave_raceday before the real one:
// empty scene, the short car list in the order of the grid, the scene "RaceLoader" again, no practice, no qualifying. A player outside the top 19 gets the fan vote, else he could not race.
// Without qualifying there is one load: 19 cars as before and one of the rest.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using HarmonyLib;
using MGI;
using MGI.AudioSystem;
using MGI.GameState;
using MGI.Globals;
using MGI.Utility.AssetBundles;
using MGI.Utility.Coroutines;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace H5AllTracks
{
	internal static class FanVote
	{
		private const int RECORDS = 0x4b0, WAIT = 12;
		private static readonly System.Random s_rnd = new System.Random();
		private static FieldInfo s_rm, s_paused, s_current; private static GameObject s_pump; private static bool s_ready; private static MethodInfo s_active;
		private static int s_errors, s_wait;                                                     // frames until the field is made
		private static List<CarEntry> s_grid; private static readonly int[] s_time = new int[64];      // the 20 cars in the order they start, and their qualifying times as the engine has them
		private static bool s_loading, s_second; private static IEnumerator s_run; private static object s_owner;
		internal static string Name;                                                            // who has it in this race, null = nobody
		internal static IPersona Who;                                                          // the same driver, as the car list has him
		internal static int Starts;                                                             // from where, 0 = unknown
		internal static bool Ready { get { return s_ready; } }
		internal static bool PracticeOnly { get { return (int)GSProxy.gameState.GetGameStatePolicy().pqrSetting == 5; } }
		internal static bool Ours { get { return s_loading; } }                                 // the car list being set is ours: leave it alone

		internal static void Install(Harmony h)
		{
			Type overlay = AccessTools.TypeByName("Overlay.RaceDayOverlay"), entry = AccessTools.TypeByName("MGI.UI.UIRaceEntryPoint"), conf = AccessTools.TypeByName("MGI.UI.Screens.RaceLoader.RaceLoaderConfigurator"), leave = null;
			foreach (Type t in entry.GetNestedTypes(BindingFlags.NonPublic | BindingFlags.Public)) if (t.Name.StartsWith("<leave_raceday>", StringComparison.Ordinal)) leave = t;
			s_rm = AccessTools.Field(overlay, "m_rm"); s_paused = AccessTools.Field(entry, "m_pause_ui"); s_current = leave == null ? null : AccessTools.Field(leave, "$current");
			s_active = AccessTools.Method(overlay, "RacedayIsActive");
			MethodInfo act = AccessTools.Method(overlay, "on_activate"), move = leave == null ? null : AccessTools.Method(leave, "MoveNext"), one = AccessTools.Method(conf, "setup_singleplayer_options"), opts = AccessTools.Method(typeof(MGIOptionsHub), "make_game_options");
			if (s_rm == null || s_paused == null || s_current == null || act == null || move == null || one == null || opts == null) { Entrypoint.Log("fan vote: not everything found in the game, the field is picked before qualifying"); return; }
			h.Patch(act, new HarmonyMethod(typeof(FanVote), "BeforeMenu"), new HarmonyMethod(typeof(FanVote), "AfterMenu"));
			h.Patch(move, new HarmonyMethod(typeof(FanVote), "BeforeLeave"));
			h.Patch(one, null, new HarmonyMethod(typeof(FanVote), "AfterOptions"));
			h.Patch(opts, null, new HarmonyMethod(typeof(FanVote), "AfterGameOptions"));
			s_ready = true; Entrypoint.Log("fan vote: hooked");
		}
		private static void Error(string what, Exception ex) { if (s_errors++ < 8) Entrypoint.Log("fan vote: " + what + " failed: " + ex); }

		// a race that starts from the menus. true = everybody qualifies first
		internal static bool New(bool allstar)
		{
			Uncover(); s_second = false; s_grid = null; s_wait = 0; s_leaving = 0f; Name = null; Who = null; Starts = 0; FanStory.New(); if (!allstar || !s_ready) return false;
			int m = (int)GSProxy.gameState.GetGameStatePolicy().pqrSetting; return m >= 0 && m <= 3;      // 4 = race only, 5 = practice only
		}
		internal static int Pick(int n) { return s_rnd.Next(n); }

		private static bool IsRace(object menu) { return (int)s_rm.GetValue(menu) == 2; }

		// second load: the places on the grid before the menu reads them
		private static void BeforeMenu(object __instance)
		{
			try { if (s_second && s_grid != null && IsRace(__instance)) WriteGrid(); } catch (Exception ex) { Error("grid", ex); }
			try
			{
				if (!IsRace(__instance)) return; if (Duels.Now != Duels.NONE) { FanStory.NoPenalty(Duels.NoPole); if (s_second) Duels.Story(); return; } if (!SpecialEvents.AllStar()) return;
				if (s_second || Name == null) FanStory.NoPenalty();
				if (Name == null) return;
				CarList l = CarList.GetGlobal(); int car = -1; for (int i = 0; i < l.Count() && car < 0; i++) if (!l[i].IsPaceCar() && Who != null && ReferenceEquals(l[i].persona, Who)) car = i;
				for (int i = 0; i < l.Count() && car < 0; i++) if (!l[i].IsPaceCar() && SpecialEvents.Name(l[i]) == Name) car = i;
				FanStory.Put(car, car >= 0 && l[car].IsPlayerCar(), s_second, Starts);
			}
			catch (Exception ex) { Error("story", ex); }
		}
		private static void AfterMenu(object __instance)
		{
			try { if (IsRace(__instance) && (Duels.Now != Duels.NONE || SpecialEvents.AllStar())) FanStory.Fill(s_second); } catch (Exception ex) { Error("story boxes", ex); }
			try
			{
				s_wait = 0; if (s_run == null) Uncover(); if (s_second || s_run != null || !IsRace(__instance)) return; bool duels = Duels.Now == Duels.QUALIFYING; if (!duels && !SpecialEvents.AllStar()) return;
				if (!duels && Racing() <= SpecialEvents.Cars()) return; if (duels) Duels.Before();
				if (s_pump == null) { s_pump = new GameObject("H5FanVote"); UnityEngine.Object.DontDestroyOnLoad(s_pump); s_pump.AddComponent<Pump>(); }
				Cover(); s_wait = WAIT;                                                                        // the All-Star qualifying puts its totals into the engine's list every frame
			}
			catch (Exception ex) { Error("race menu", ex); if (s_run == null) Uncover(); }
		}
		private sealed class Pump : MonoBehaviour
		{
			private static void Stay() { if (Duels.Now != Duels.NONE) Duels.Alone(); }
			private void Update()
			{
				if (s_leaving > 0f && Time.unscaledTime > s_leaving) { s_leaving = 0f; if (s_run == null) { Entrypoint.Log("fan vote: the race was not left"); s_grid = null; Uncover(); Stay(); } }      // the way out did not begin: nothing stays over the menu
				if (s_wait <= 0 || --s_wait > 0) return;
				try { if (s_active != null && !(bool)s_active.Invoke(null, null)) { Uncover(); Entrypoint.Log("fan vote: the race menu is gone already, all cars start"); Stay(); return; } if (Choose()) { s_leaving = Time.unscaledTime + 10f; Overlay.OverlayHelper.LeaveContest(); } else { Uncover(); Stay(); } } catch (Exception ex) { s_grid = null; Uncover(); Error("choice", ex); Stay(); }
			}
		}
		private static int Racing() { CarList l = CarList.GetGlobal(); int n = 0; for (int i = 0; i < l.Count(); i++) if (!l[i].IsPaceCar()) n++; return n; }

		private struct Row { public int car, place, time; public bool ok; public CarEntry e; }
		private static bool Choose()
		{
			CarList l = CarList.GetGlobal(); int max = SpecialEvents.Cars(); IntPtr qm = H5AllStarQualifying.AllStarQualifying.Qm(); if (qm == IntPtr.Zero) { Entrypoint.Log("fan vote: no qualifying list"); return false; }
			List<Row> all = new List<Row>();
			for (int i = 0; i < l.Count(); i++)
			{
				if (l[i].IsPaceCar()) continue; if (l[i].IsNetCar()) return false;
				PhysType.DetailedQualifyResult r; PhysDLL.QMGetQualifyResult(out r, i);
				all.Add(new Row { car = i, e = l[i], ok = r.is_valid, place = r.is_valid ? r.place : 999, time = r.is_valid && i < 48 ? Marshal.ReadInt32(qm, RECORDS + i * 16 + 4) : 0 });
			}
			all.Sort((a, b) => a.place != b.place ? a.place.CompareTo(b.place) : a.car.CompareTo(b.car));
			if (Duels.Now != Duels.NONE) return Duels.Choose(all.ConvertAll(x => x.e), all.ConvertAll(x => x.time));
			if (max < 2 || all.Count <= max) return false;
			List<Row> field = all.GetRange(0, max - 1), rest = all.GetRange(max - 1, all.Count - max + 1);
			List<Row> mine = rest.FindAll(x => x.e.IsPlayerCar());
			for (int k = 1; k < mine.Count; k++)                                                  // split screen, both of them out: the second one takes the last place that counted
			{
				int at = field.FindLastIndex(x => !x.e.IsPlayerCar()); if (at < 0) return false;
				Row lost = field[at]; field.RemoveAt(at); field.Add(mine[k]); rest.Remove(mine[k]); rest.Add(lost);
			}
			Row fan = mine.Count > 0 ? mine[0] : rest[Pick(rest.Count)]; field.Add(fan);
			s_grid = new List<CarEntry>(); string grid = "";
			for (int i = 0; i < field.Count; i++) { s_grid.Add(field[i].e); s_time[i] = field[i].time; grid += (i == 0 ? "" : ", ") + (i + 1) + " " + SpecialEvents.Name(field[i].e); }
			Name = SpecialEvents.Name(fan.e); Who = fan.e.persona; Starts = field.Count;
			Entrypoint.Log("fan vote: " + all.Count + " cars qualified, " + (max - 1) + " in: " + grid); Entrypoint.Log("fan vote: " + Name + " (qualified " + (fan.ok ? fan.place.ToString() : "without a time") + (mine.Count > 0 ? ", the player" : "") + "), loading the track with " + field.Count + " cars");
			return true;
		}

		internal static void Grid(List<CarEntry> l, List<int> time) { s_grid = l; Array.Clear(s_time, 0, s_time.Length); for (int i = 0; i < time.Count && i < s_time.Length; i++) s_time[i] = time[i]; }

		// the game leaves the track: ours first
		private static bool BeforeLeave(object __instance, ref bool __result)
		{
			if (s_run == null)
			{
				s_wait = 0; if (s_grid == null || s_second) { s_second = false; Uncover(); Duels.End(); return true; }
				s_leaving = 0f; s_run = Again(); s_owner = __instance;
			}
			if (__instance != s_owner) return true;
			try
			{
				if (s_run.MoveNext()) { s_current.SetValue(__instance, s_run.Current); __result = true; return false; }
			}
			catch (Exception ex) { Error("second load", ex); s_loading = false; Uncover(); }
			s_run = null; s_owner = null; s_second = false; s_grid = null; Duels.End(); return true;           // now the real way out
		}

		// The loading screen over the second load (2026-12-29, tester's clip: black, an empty sky and a half built track for 6 s). It was there, but could not be seen: the factory hands out the screen of the first
		// load again while its type is the same, and that one was left see-through by its own fade, on its last page. Asking for the plain type first throws it away, as the game's own way back to the menus does.
		// Already up when the race's menu opens (it was seen for a moment), so before the field is made.
		private const string LOAD = "H5FanVote";
		private static LevelLoadingIndicator_Track s_screen; private static MGICoroutine<TrackLoadingScreenResults> s_picture; private static bool s_cover; private static float s_leaving;
		private static void Cover()
		{
			if (s_cover) return; s_screen = null; s_picture = null;
			try
			{
				LoadingIndicatorFactory.CreateLoadingIndicator<LevelLoadingIndicator>(LoadingIndicatorFactory.IndicatorType.GENERIC);
				s_screen = LoadingIndicatorFactory.CreateLoadingIndicator<LevelLoadingIndicator_Track>(LoadingIndicatorFactory.IndicatorType.TRACK_LOADING); LoadingIndicator.SetLoadingIndicator(s_screen);
				s_picture = TrackLoadingScreenProvider.LoadRandomLoadingScreenForTrack(MGIOptionsHub.GetGlobal().GetEventInfo());
			}
			catch (Exception ex) { Error("loading screen", ex); s_picture = null; }
			if (s_screen == null) { s_picture = null; return; }                                    // no screen then, the load goes on
			LoadingIndicator.PushLoad(LOAD); s_cover = true;
			if (!s_screen.gameObject.activeSelf) s_screen.StartLoad();                            // only the first of several loads starts it
			Entrypoint.Log("fan vote: loading screen up" + (s_picture == null ? ", without a picture" : ""));
		}
		private static void Uncover() { if (!s_cover) return; s_cover = false; try { LoadingIndicator.TryPopLoad(LOAD); } catch (Exception ex) { Error("loading screen off", ex); } }

		private static bool More() { try { return Duels.Next(); } catch (Exception ex) { Error("next race", ex); return false; } }
		private static IEnumerator Again()
		{
			do
			{
				IEnumerator one = Once(); while (one.MoveNext()) yield return one.Current;
			}
			while (More());
		}
		private static IEnumerator Once()
		{
			s_second = true; Cover(); LevelLoadingIndicator_Track screen = s_screen; MGICoroutine<TrackLoadingScreenResults> picture = s_picture; s_screen = null; s_picture = null;
			try { PlatformProxy.platformFeatures.GetVsyncPolicy().NotifyLeaveTrack(); } catch (Exception ex) { Error("vsync", ex); }
			if (picture != null && screen != null) { yield return picture.theCoroutine; try { screen.SetInformation(picture.returnValue); } catch (Exception ex) { Error("loading picture", ex); } }
			yield return null;
			try
			{
				GameObject track = AssetBundleObjectImporter.GetObject<GameObject>("TrackMain"); if (track != null) track.SetActive(false);
				foreach (GameObject g in GameObject.FindGameObjectsWithTag("TrackSupport")) g.SetActive(false);
			}
			catch (Exception ex) { Error("track off", ex); }
			yield return SceneManager.LoadSceneAsync("EmptyScene", LoadSceneMode.Single);
			yield return Resources.UnloadUnusedAssets();
			InputSys.Global().SetUpdateMode(MGI.Input.InputSystemUpdateModeType.UI);
			s_loading = true; try { CarList.GetGlobal().SetParticipants(new List<CarEntry>(s_grid)); } finally { s_loading = false; }
			IEnumerator trophy = null; try { trophy = Duels.Trophy(); } catch (Exception ex) { Error("trophy", ex); }
			if (trophy != null) yield return trophy;
			yield return SceneManager.LoadSceneAsync("RaceLoader", LoadSceneMode.Single);
			yield return null;
			Uncover();
			InputSys.Global().SetUpdateMode(MGI.Input.InputSystemUpdateModeType.AT_TRACK);
			MGIAudio.spotterPlayer.Start();
			s_paused.SetValue(null, true); Entrypoint.Log("fan vote: the race is loaded, " + CarList.GetGlobal().GetRacingCarCount() + " cars");
			while ((bool)s_paused.GetValue(null)) yield return null;
			MGIAudio.spotterPlayer.Stop(); Entrypoint.Log("fan vote: race left");
		}

		private static void AfterOptions(MGIOptionsHub __0)
		{
			try { if (s_second && __0 != null) { __0.SetPracticeEnabled(false); __0.SetQualifyType(PhysType.QualifyType.QT_DISABLED); } } catch (Exception ex) { Error("options", ex); }
		}
		private static void AfterGameOptions(PhysType.GameOptions __result) { if (s_second && __result != null) __result.start_race_in_carlist_order = true; }

		private static void WriteGrid()
		{
			IntPtr qm = H5AllStarQualifying.AllStarQualifying.Qm(); if (qm == IntPtr.Zero) return;
			if (Duels.Now != Duels.NONE && !Array.Exists(s_time, t => t > 0)) return;                 // no qualifying: the game shows the order of the list
			int last = 1; for (int i = 0; i < s_grid.Count && i < 48; i++) last = Math.Max(last, s_time[i]);
			for (int i = 0; i < s_grid.Count && i < 48; i++)      // no time: the slowest one there is, plus a little
			{
				int at = RECORDS + i * 16; Marshal.WriteInt32(qm, at, 0); Marshal.WriteInt32(qm, at + 4, s_time[i] > 0 ? s_time[i] : last + 512 + i); Marshal.WriteInt32(qm, at + 8, i);
			}
		}
	}
}
