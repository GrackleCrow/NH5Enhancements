// NH5 Enhancements - Pit Road Driving (2026-12-22): drive pit road yourself instead of the AI taking the car at pit entry.
//
// How the engine does it (physimpl.dll, read from its code): the player's car is a "hybrid" driver = a player driver and an AI driver, one of them active.
//   hybrid +0x18 AI driver, +0x20 player driver, +0x28 the active one, +0x30 pit info, +0x38 path tracker (first field = current path piece),
//   +0x40 car index, +0x48 car, +0x50 speed limiter on, +0x54 pit intent (1 / 2 = which pit road), +0x58 in the pits, +0x59 armed, +0x64 player
//   in the pits = 1 and armed = 1: the AI drives.   in the pits = 1 and armed = 0: the PLAYER drives on pit road. That second state is the engine's own
//   one for leaving the stall at the start of practice: it holds the car to the pit speed (when +0x50 is set) and ends by itself at the end of pit road.
// So nothing in the game's code is patched. At pit entry the engine starts the AI as always; before the next physics step this part switches to the
// player state. Close to the stall it calls the engine's own pit event again: the AI takes the car, parks it and the crew works (only the AI driver
// starts the crew). When the stop is over it switches back to the player state for the way out.
// Offline only. Another physimpl.dll than the one this was read from = the part stays off.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using HarmonyLib;

namespace H5PitRoad
{
	internal static class PluginInfo
	{
		public const string LogName = "pit_road.log";
		public const string Short = "Pit Road Driving";
	}

	public static class Feature
	{
		private static int s_started, s_hooked;

		public static void Start()
		{
			if (Interlocked.Exchange(ref s_started, 1) == 1) return;
			try { File.WriteAllText(Entrypoint.LogPath(), ""); } catch (Exception) { }
			AppDomain.CurrentDomain.AssemblyLoad += (s, e) => Check(e.LoadedAssembly);
			foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies()) Check(a);
		}

		private static void Check(Assembly a)
		{
			if (a.GetName().Name != "Assembly-CSharp" || Interlocked.Exchange(ref s_hooked, 1) == 1) return;
			try { PitRoad.Install(new Harmony("h5.pitroad")); } catch (Exception ex) { Entrypoint.Log("pit road driving not hooked: " + ex); }
			try { CareerTalk.Install(new Harmony("h5.careertalk")); } catch (Exception ex) { Entrypoint.Log("career answers not hooked: " + ex); }
		}
	}

	public static class PitRoad
	{
		[DllImport("kernel32", CharSet = CharSet.Unicode)]
		private static extern IntPtr GetModuleHandleW(string name);
		[UnmanagedFunctionPointer(CallingConvention.Cdecl)]   // x64 has one calling convention
		private delegate void EventFn(IntPtr hybrid, int code);
		[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
		private delegate void ReportFn(IntPtr pitInfo, int tick, float speed, byte onPitRoad);
		[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
		private delegate void HudEventFn(int player, int ev);

		private const int RVA_HYBRIDS = 0xa4100, RVA_COUNT = 0xa4120, RVA_FORCE_AI = 0xa4135, RVA_EVENT = 0x40a10, RVA_HYBRID_VT = 0x84378, RVA_AI_VT = 0x80a50;
		private const int RVA_REPORT = 0x61250, RVA_HUD_EVENT = 0x4ccc0, RVA_TICK = 0xa3834, RVA_LIMIT = 0x9d9c4, RVA_PITINFO_VT = 0x86b80, RVA_REPORTER_VT = 0x868a8;
		private const float MPH = 0.44444445f;
		private const int MAX_HYBRIDS = 4;
		private const int EV_PIT_1 = 0x3e8, EV_PIT_2 = 0x3eb, EV_LEFT = 0x3ee;
		// the code this part relies on: event handler, driver selection (two places), AI start for a stop
		private static readonly int[] SigRva = { 0x40a10, 0x41568, 0x415c7, 0x8917, 0x61250, 0x4ccc0, 0x37ec0 };
		private static readonly string[] Sig = { "48895c2410574883ec4048837928008b", "40382dc72b06000f28f07406488b7b20", "40386b58745b40386b597473488b7b18", "c786340c0000090000000f44d1488bce",
			"4883ec28f30f104178660f6eca448849", "48895c2418574881ece0000000488b05", "8b056eb90600c3" };

		public static readonly string[] Labels = { "Automatic", "Manual + Limiter", "Manual" };
		private static readonly string[] Keys = { "auto", "manual_limiter", "manual" };
		private static int s_choice;
		// 2026-12-23 tester
		public static readonly string[] ExitLabels = { "You Drive", "Automatic" };
		private static readonly string[] ExitKeys = { "manual", "auto" };
		public static readonly string[] PenaltyLabels = { "On", "Off" };
		private static readonly string[] PenaltyKeys = { "on", "off" };
		private static int s_exit, s_penalty;                       // 0 = as in test builds 1-7
		// 2026-12-23 tester = mph over the limit before it counts. 5 = the game's own
		public static readonly string[] ToleranceLabels = { "1 MPH Over", "2 MPH Over", "3 MPH Over", "5 MPH Over", "7 MPH Over", "10 MPH Over", "15 MPH Over", "20 MPH Over" };
		private static readonly string[] ToleranceKeys = { "1", "2", "3", "5", "7", "10", "15", "20" };
		private static readonly float[] ToleranceMph = { 1f, 2f, 3f, 5f, 7f, 10f, 15f, 20f };
		private const int TOL_GAME = 3;
		private static int s_tol = TOL_GAME;
		private static float Tolerance { get { return ToleranceMph[s_tol] * MPH; } }

		private enum Phase { None, DriveIn, Stop, DriveOut }
		private class State
		{
			public IntPtr hybrid; public Phase phase; public bool wasOnPitPath, stopped, leave, menu, menuSaid, speedDone; public int car = -1; public int offPath, refused, retry, aiDrives, lastAi, over; public float top, speed, hold; public int marks, tick; public bool marked, owed, owedTold, owedExit;
		}
		private static readonly State[] s_st = new State[MAX_HYBRIDS];
		private static IntPtr s_base, s_bad;
		private static EventFn s_event;
		private static ReportFn s_report;
		private static HudEventFn s_hudEvent;
		private static FieldInfo f_pause, f_replay;
		private static int s_errors;

		// ------------------------------------------------------------------ setting
		internal static string CfgPath() { return Path.Combine(Entrypoint.Dir(), "pit_road.txt"); }
		public static int Choice { get { return s_choice; } }

		public static int Exit { get { return s_exit; } }
		public static int ExitPenalty { get { return s_penalty; } }

		public static int ToleranceChoice { get { return s_tol; } }
		public static void SetTolerance(int v) { if (v < 0 || v >= ToleranceKeys.Length) return; s_tol = v; Save(); }

		private static void Read()
		{
			s_choice = s_exit = s_penalty = 0; s_tol = TOL_GAME; CautionDrive.Reset(); CautionReplay.Reset(); LastLap.Reset(); StartFormation.Reset(); AiDnf.Reset(); CrashLift.Reset();
			try
			{
				if (!File.Exists(CfgPath())) return;
				foreach (string raw in File.ReadAllLines(CfgPath()))
				{
					string t = raw.Split('#')[0].Trim();
					int eq = t.IndexOf('=');
					if (eq < 0) continue;
					string key = t.Substring(0, eq).Trim(), val = t.Substring(eq + 1).Trim().ToLowerInvariant();
					if (key == "pit_road") s_choice = Math.Max(0, Array.IndexOf(Keys, val));
					else if (key == "pit_exit") s_exit = Math.Max(0, Array.IndexOf(ExitKeys, val));
					else if (key == "exit_penalty") s_penalty = Math.Max(0, Array.IndexOf(PenaltyKeys, val));
					else if (key == "speeding_tolerance") { int k = Array.IndexOf(ToleranceKeys, val); s_tol = k < 0 ? TOL_GAME : k; }
					else if (key == "caution_replay") CautionReplay.Read(val);
					else if (key == "replay_length") CautionReplay.ReadLength(val);
					else if (key == "last_lap_cautions") LastLap.Read(val);
					else if (key == "start_formation") StartFormation.Read(val);
					else if (key == "ai_dnfs") AiDnf.Read(val);
					else if (key == "finish_wreck") CautionReplay.ReadWreck(val);
					else if (key == "crash_lift") CrashLift.Read(val);
					else CautionDrive.Read(key, val);
				}
			}
			catch (Exception ex) { Entrypoint.Log("pit_road.txt not read: " + ex.Message); }
		}

		private static string Now() { return Labels[s_choice] + ", pit exit: " + ExitLabels[s_exit] + ", exit penalty: " + PenaltyLabels[s_penalty] + ", speeding: " + ToleranceLabels[s_tol] + ", " + CautionDrive.Now(); }

		public static void SetExit(int v) { if (v < 0 || v >= ExitKeys.Length) return; s_exit = v; Save(); }

		public static void SetExitPenalty(int v)
		{
			if (v < 0 || v >= PenaltyKeys.Length) return;
			s_penalty = v;
			// switched off: a penalty kept from an earlier way out is dropped too
			if (v == 1) foreach (State s in s_st) if (s != null && s.owedExit) s.owed = s.owedExit = false;
			Save();
		}

		public static void Set(int v)
		{
			if (v < 0 || v >= Keys.Length) return;
			s_choice = v;
			Save();
		}

		internal static void Save()
		{
			Entrypoint.Log("pit road driving: " + Now());
			try
			{
				File.WriteAllLines(CfgPath(), new string[] {
					"# NH5 Enhancements pit road driving (also in Options > Driving > PIT ROAD AND CAUTIONS). pit_road = auto | manual_limiter | manual",
					"# auto = the game drives your car on pit road. manual_limiter = you drive, the car is held to the pit speed. manual = you drive and watch the speed yourself.",
					"# In both manual settings the game still parks the car: it takes over at your stall (last 16 m) and gives it back after the stop. Offline only.",
					"pit_road = " + Keys[s_choice],
					"# after the stop, in both manual settings: pit_exit = manual (you drive out) | auto (the game drives you out)",
					"pit_exit = " + ExitKeys[s_exit],
					"# speeding on the way out, only with pit_road = manual and pit_exit = manual: exit_penalty = on (served at your next stop) | off",
					"exit_penalty = " + PenaltyKeys[s_penalty],
					"# only with pit_road = manual: mph over the limit before it is speeding, 1 | 2 | 3 | 5 (the game's own) | 7 | 10 | 15 | 20",
					"speeding_tolerance = " + ToleranceKeys[s_tol],
					"# who drives under caution, on the track: caution_driving = auto (the game) | manual (you)",
					"caution_driving = " + CautionDrive.CautionKeys[CautionDrive.Caution],
					"# who drives in the 10 s before a restart: restart_driving = auto (the game) | last5 (you, from 5 s before the green) | full (you, all 10 s)",
					"restart_driving = " + CautionDrive.RestartKeys[CautionDrive.Restart],
					"# after the pit choice under caution, a replay of what brought it out; on = also one of the finish: caution_replay = off | on | cautions",
					"caution_replay = " + CautionReplay.Keys[CautionReplay.Setting],
					"# how much of it: replay_length = short (the main replay only) | normal (then slow motion and on board) | long (those two 10 s each)",
					"replay_length = " + CautionReplay.LengthKeys[CautionReplay.Length],
					"# after the replay of the finish also the wreck of the last lap, if there was one: finish_wreck = on | off (only with caution_replay = on)",
					"finish_wreck = " + CautionReplay.WreckKeys[CautionReplay.Wreck],
					"# cautions once the leader is on the last lap: last_lap_cautions = on (the game) | off (the race is run to the line)",
					"last_lap_cautions = " + LastLap.Keys[LastLap.Setting],
					"# how the field lines up for the start and the restarts: start_formation = 2wide (the game) | single | 3wide | 4wide (as many as fit the track)",
					"start_formation = " + StartFormation.Keys[StartFormation.Setting],
					"# AI cars that drop out, wrecked or with a blown engine: ai_dnfs = off (the game) | some | lot",
					"ai_dnfs = " + AiDnf.Keys[AiDnf.Setting],
					"# how far a car hit or squeezed in a wreck can be thrown: crash_lift = low | stock (the game). Blowovers are not touched",
					"crash_lift = " + CrashLift.Keys[CrashLift.Setting] });
			}
			catch (Exception ex) { Entrypoint.Log("pit_road.txt not saved: " + ex.Message); }
		}

		// ------------------------------------------------------------------ install
		public static void Install(Harmony h)
		{
			Read();
			for (int i = 0; i < MAX_HYBRIDS; i++) s_st[i] = new State();
			Type px = AccessTools.TypeByName("MGIPhysXProvider");
			MethodInfo tick = px == null ? null : AccessTools.Method(px, "do_fixed_update");
			f_pause = px == null ? null : AccessTools.Field(px, "m_pause");
			f_replay = px == null ? null : AccessTools.Field(px, "m_replay");
			if (tick == null || f_pause == null || f_replay == null) { Entrypoint.Log("physics step not found - pit road driving is off"); return; }
			h.Patch(tick, new HarmonyMethod(typeof(PitRoad), "BeforeTick"));
			MethodInfo ps = AccessTools.Method(typeof(OverlayFactory), "GetPittingState");
			if (ps != null) h.Patch(ps, null, new HarmonyMethod(typeof(PitRoad), "AfterPittingState"));
			else Entrypoint.Log("pit menu state not found - no adjustments menu while you drive");
			MethodInfo ov = AccessTools.Method(typeof(OverlayFactory), "add_pitting_overlays");
			if (ov != null) h.Patch(ov, null, new HarmonyMethod(typeof(PitRoad), "AfterPittingOverlays"));
			else Entrypoint.Log("pit menu screen not found - no speedometer with the menu");
			MethodInfo yf = AccessTools.Method(typeof(OverlayFactory), "add_yf_overlays");
			if (yf != null) h.Patch(yf, null, new HarmonyMethod(typeof(PitRoad), "AfterCautionOverlays"));
			else Entrypoint.Log("caution screens not found - no speedometer on them");
			try { PitLimitLabel.Install(h); } catch (Exception ex) { Entrypoint.Log("pit limit label not hooked: " + ex); }
			try { RunningOrder.Install(h); } catch (Exception ex) { Entrypoint.Log("running order not hooked: " + ex); }
			try { HudNine.Install(h); } catch (Exception ex) { Entrypoint.Log("speed displays not hooked: " + ex); }
			try { PositionBox.Install(h); } catch (Exception ex) { Entrypoint.Log("position box not hooked: " + ex); }
			try { LapPanel.Install(h); } catch (Exception ex) { Entrypoint.Log("lap panel not hooked: " + ex); }
			try { Ticker.Install(h); } catch (Exception ex) { Entrypoint.Log("ticker not hooked: " + ex); }
			try { AiWrecks.Install(h); } catch (Exception ex) { Entrypoint.Log("big wrecks not hooked: " + ex); }
			try { PlayoffRounds.Install(h); } catch (Exception ex) { Entrypoint.Log("playoff rounds not hooked: " + ex); }
			try { AsTheyRun.Install(h); } catch (Exception ex) { Entrypoint.Log("as they run not hooked: " + ex); }
			try { StartFormation.Install(h); } catch (Exception ex) { Entrypoint.Log("start formation not hooked: " + ex); }
			try { CrashLift.Install(h); } catch (Exception ex) { Entrypoint.Log("crash lift not hooked: " + ex); }
			try { LineUp.Install(h); } catch (Exception ex) { Entrypoint.Log("line-up not hooked: " + ex); }
			try { CautionReplay.Install(h); } catch (Exception ex) { Entrypoint.Log("caution replay not hooked: " + ex); }
			Entrypoint.Log("pit road driving: " + Now());
		}

		// 2026-12-22 tester. The menu is its own HUD screen with its own list of elements; the two speed displays (outside / in the
		// car, each shows itself only in its views) are added to that list while pit road is not Automatic.
		private class MenuVisuals : IEnumerable<Overlay.IVisual>
		{
			private readonly IEnumerable<Overlay.IVisual> m_base; private readonly List<Overlay.IVisual> m_all; private readonly Func<bool> m_show;
			public MenuVisuals(IEnumerable<Overlay.IVisual> b, List<Overlay.IVisual> extra, Func<bool> show) { m_show = show; m_base = b; m_all = new List<Overlay.IVisual>(b); m_all.AddRange(extra); }
			public IEnumerator<Overlay.IVisual> GetEnumerator() { return m_show() ? m_all.GetEnumerator() : m_base.GetEnumerator(); }
			IEnumerator IEnumerable.GetEnumerator() { return GetEnumerator(); }
		}

		private static void AfterPittingOverlays(object[] __args)
		{
			try
			{
				OverlayFactory.Library l = (OverlayFactory.Library)__args[0];
				Overlay.IVisualLibrary vl = (Overlay.IVisualLibrary)__args[1];
				Overlay.IVisualPackage race = vl["Race_InGameOverlaysPerPlayer"];
				FieldInfo f = AccessTools.Field(typeof(Overlay.GenericOverlay), "m_vis");
				if (race == null || f == null) { Entrypoint.Log("pit menu screen: parts not found - no speedometer with the menu"); return; }
				List<Overlay.IVisual> extra = new List<Overlay.IVisual>(), driving = new List<Overlay.IVisual>();
				// 2026-12-22 test 4: "0 speed displays added" - in the running game the names end in "(Clone)"
				string seen = "";
				foreach (Overlay.IVisual v in race.GetVisuals())
				{
					if (v == null) continue;
					string name = v.GetName() ?? "";
					seen += " " + name;
					name = name.Replace("(Clone)", "");
					if (name == "IG_Speedometer" || name == "IG_CockpitDisplay") { extra.Add(v); driving.Add(v); }
					else if (name == "IG_Trackmap") driving.Add(v);
				}
				if (__args.Length > 2 && (int)__args[2] == 0) s_driving = driving;       // first player's, for the caution screens
				if (extra.Count == 0) { Entrypoint.Log("pit screens: no speed display in the race screen:" + seen); return; }
				// the menu, the moment before it opens, and the way out (which has only the pit clock)
				foreach (string name in new string[] { "Pitting_Entry", "PittingOptions", "Pitting_Exit" })
				{
					Overlay.GenericOverlay screen = l[name] as Overlay.GenericOverlay;
					IEnumerable<Overlay.IVisual> old = screen == null ? null : f.GetValue(screen) as IEnumerable<Overlay.IVisual>;
					if (old == null) { Entrypoint.Log("pit screen " + name + " not found - no speedometer on it"); continue; }
					if (!(old is MenuVisuals)) f.SetValue(screen, new MenuVisuals(old, extra, delegate { return s_choice != 0; }));
				}
				Entrypoint.Log("pit screens: " + extra.Count + " speed displays added");
			}
			catch (Exception ex) { Entrypoint.Log("pit menu screen: " + ex); }
		}

		// 2026-12-24, seen in the recording of the first caution test: the caution screens have no speedometer and no track map either, so you drove without them until the green.
		// Same way as above, for the three screens from the yellow to the green: the pit question, the summary ("Going Green this Lap") and "Ready to go green".
		private static List<Overlay.IVisual> s_driving;

		private static void AfterCautionOverlays(object[] __args)
		{
			try
			{
				List<Overlay.IVisual> extra = s_driving;
				s_driving = null;                       // the next race scene makes its own
				FieldInfo f = AccessTools.Field(typeof(Overlay.GenericOverlay), "m_vis");
				if (extra == null || extra.Count == 0 || f == null) { Entrypoint.Log("caution screens: parts not found - no speedometer on them"); return; }
				OverlayFactory.Library l = (OverlayFactory.Library)__args[0];
				int done = 0;
				done += AddTo(l, "YellowFlag_Main", "YellowFlag_BeforeSkip", f, extra, delegate { return CautionDrive.Caution != 0 && OnePlayer(); });
				done += AddTo(l, "YellowFlag_Summary", "YellowFlag_SharedSummary", f, extra, delegate { return CautionDrive.Restart != 0 && OnePlayer(); });
				done += AddTo(l, "321Go", "321Go", f, extra, delegate { return CautionDrive.Restart != 0 && OnePlayer(); });
				Entrypoint.Log("caution screens: " + extra.Count + " displays (speed, track map) added to " + done + " of 3");
			}
			catch (Exception ex) { Entrypoint.Log("caution screens: " + ex); }
		}

		private static bool OnePlayer() { MGIGameMaster gm = MGIGameMaster.GetGlobal(); return gm != null && gm.GetPlayerCount() == 1; }

		private static int AddTo(OverlayFactory.Library l, string set, string part, FieldInfo f, List<Overlay.IVisual> extra, Func<bool> show)
		{
			Overlay.OverlaySet s = l[set] as Overlay.OverlaySet;
			if (s != null)
				foreach (Overlay.IOverlay o in s.GetChildren())
				{
					Overlay.GenericOverlay g = o as Overlay.GenericOverlay;
					if (g == null || ((Overlay.IOverlay)g).GetName() != part) continue;
					IEnumerable<Overlay.IVisual> old = f.GetValue(g) as IEnumerable<Overlay.IVisual>;
					if (old == null) break;
					if (!(old is MenuVisuals)) f.SetValue(g, new MenuVisuals(old, extra, show));
					return 1;
				}
			Entrypoint.Log("caution screen " + set + "/" + part + " not found - no speedometer on it");
			return 0;
		}

		private static int s_menuErrors;

		// 2026-12-22, after the first manual stop: adjustments. The game opens its own adjustments menu
		// (fuel, tires, repair, tape, wedge, pressures; D-pad) only while the engine reports "wants to pit", which it does not when the player drives: the car then
		// counts as leaving. So: driving to your stall = the state the AI's drive to the stall has. The engine reads the choices when the stop begins.
		private static void AfterPittingState(PhysType.RaceMode rm, int car, ref OverlayFactory.PittingState __result)
		{
			if (s_menuErrors > 3 || s_errors > 3) return;
			try
			{
				if (__result != OverlayFactory.PittingState.Leaving && __result != OverlayFactory.PittingState.None) return;
				for (int i = 0; i < MAX_HYBRIDS; i++)
				{
					State s = s_st[i];
					if (s.phase != Phase.DriveIn || !s.menu || s.car != car) continue;
					if (!OverlayFactory.ArePitTasksEnabled(rm)) return;       // practice / qualifying: no adjustments in a stop there
					if (MGIProviderManager.GetGlobal().GetRecordProvider().IsCarFinished(car)) return;
					__result = OverlayFactory.PittingState.DrivingToPitStall;
					if (!s.menuSaid) { s.menuSaid = true; Say(i, "adjustments menu open"); }
					return;
				}
			}
			catch (Exception ex) { s_menuErrors++; Entrypoint.Log("pit menu state: " + ex.Message); }
		}

		private static bool Ready()
		{
			IntPtr b = GetModuleHandleW("physimpl.dll");
			if (b == IntPtr.Zero || b == s_bad) return false;
			if (b == s_base) return true;
			for (int i = 0; i < Sig.Length; i++)
				for (int k = 0; k < Sig[i].Length / 2; k++)
					if (Marshal.ReadByte(b, SigRva[i] + k) != Convert.ToByte(Sig[i].Substring(k * 2, 2), 16))
					{
						s_bad = b;
						Entrypoint.Log("this physimpl.dll is not the one this part knows (code at " + SigRva[i].ToString("x") + ") - pit road driving is off");
						return false;
					}
			s_event = (EventFn)Marshal.GetDelegateForFunctionPointer(At(b, RVA_EVENT), typeof(EventFn));
			s_report = (ReportFn)Marshal.GetDelegateForFunctionPointer(At(b, RVA_REPORT), typeof(ReportFn));
			s_hudEvent = (HudEventFn)Marshal.GetDelegateForFunctionPointer(At(b, RVA_HUD_EVENT), typeof(HudEventFn));
			s_base = b;
			Entrypoint.Log("engine found");
			return true;
		}

		internal static IntPtr Engine() { return Ready() ? s_base : IntPtr.Zero; }
		private static IntPtr At(IntPtr p, int off) { return new IntPtr(p.ToInt64() + off); }
		internal static float F(IntPtr p, int off) { return BitConverter.ToSingle(BitConverter.GetBytes(Marshal.ReadInt32(p, off)), 0); }

		// ------------------------------------------------------------------ before every physics step (main thread)
		// for the text above the speedometer: 0 = this car's driver is not driving on pit road now
		// restart = the field is lined up after a caution: the engine's limit is the pace speed then (same value, switched by the flag when the two are set apart)
		public static void LimitFor(int car, out int mph, out bool over, out bool restart)
		{
			mph = 0; over = restart = false;
			if (s_errors > 3 || s_base == IntPtr.Zero) return;
			for (int i = 0; i < MAX_HYBRIDS; i++)
			{
				State s = s_st[i];
				if (s.phase == Phase.None || s.car != car) continue;
				float limit = Limit();
				if (limit <= 0f) return;
				mph = (int)Math.Round(limit / MPH);
				over = s_choice == 2 && s.wasOnPitPath && s.phase != Phase.Stop && !(s.phase == Phase.DriveOut && s_penalty == 1) && s.speed > limit + Tolerance;      // = where CheckSpeed reports
				return;
			}
			if (!CautionDrive.Lined || CautionDrive.LinedCar != car) return;
			float pace = Limit();
			if (!(pace > 0f && pace < 200f * MPH)) return;                 // not known, or no limit
			mph = (int)Math.Round(pace / MPH); restart = true;
			over = CautionDrive.LinedSpeed > pace + 5f * MPH;
		}

		private static void BeforeTick(object __instance)
		{
			bool live = false;
			StartFormation.Step();
			if (s_errors <= 3) { BeforeStep(__instance, out live); }
			Caution(live);
			PitLimitLabel.Refresh(live && (Pitting() || CautionDrive.Lined));
		}

		// 2026-12-23 tester (CautionDrive.cs). One player only: the engine's switch is for all of them.
		private static void Caution(bool live)
		{
			IntPtr b = GetModuleHandleW("physimpl.dll");
			if (b == IntPtr.Zero || b != s_base) { CautionDrive.Step(IntPtr.Zero, false, IntPtr.Zero); LastLap.Step(IntPtr.Zero, false); AiMistakes.Step(IntPtr.Zero, false, IntPtr.Zero); GrilleDebris.Step(IntPtr.Zero, false, IntPtr.Zero); return; }
			IntPtr h = live && s_errors <= 3 && Marshal.ReadInt32(b, RVA_COUNT) == 1 ? Marshal.ReadIntPtr(b, RVA_HYBRIDS) : IntPtr.Zero;
			if (h != IntPtr.Zero && Marshal.ReadIntPtr(h) != At(b, RVA_HYBRID_VT)) h = IntPtr.Zero;
			CautionDrive.Step(b, live, h);
			LastLap.Step(b, live);
			AiMistakes.Step(b, live, h);
			GrilleDebris.Step(b, live, h);
		}

		internal static bool IsPitInfo(IntPtr p) { return p != IntPtr.Zero && Marshal.ReadIntPtr(p) == At(s_base, RVA_PITINFO_VT); }
		internal static int Tick() { return Marshal.ReadInt32(s_base, RVA_TICK); }
		internal static bool ForceAi() { return Marshal.ReadByte(s_base, RVA_FORCE_AI) != 0; }
		internal static bool Stopping() { return s_st[0].phase == Phase.Stop; }
		internal static bool PlayerOnPitRoad() { return s_st[0].phase == Phase.DriveIn || s_st[0].phase == Phase.DriveOut; }

		private static bool Pitting()
		{
			for (int i = 0; i < MAX_HYBRIDS; i++) if (s_st[i].phase != Phase.None) return true;
			return false;
		}

		// live = a race that this part looks after is running (paused counts: the text stays)
		private static void BeforeStep(object __instance, out bool live)
		{
			live = false;
			try
			{
				if (!Ready()) return;
				int n = Marshal.ReadInt32(s_base, RVA_COUNT);
				if (n <= 0 || n > MAX_HYBRIDS) { for (int i = 0; i < MAX_HYBRIDS; i++) s_st[i].phase = Phase.None; return; }
				if (MGIOptionsHub.IsMultiplayer()) return;
				MGIPauseController pause = f_pause.GetValue(__instance) as MGIPauseController;
				MGIReplayController replay = f_replay.GetValue(__instance) as MGIReplayController;
				if (replay != null && replay.IsPlaybackMode()) return;
				live = true;
				if (pause != null && pause.IsPaused()) return;
				for (int i = n; i < MAX_HYBRIDS; i++) s_st[i].phase = Phase.None;
				bool forceAi = Marshal.ReadByte(s_base, RVA_FORCE_AI) != 0;
				for (int i = 0; i < n; i++) Step(i, Marshal.ReadIntPtr(s_base, RVA_HYBRIDS + i * 8), forceAi);
			}
			catch (Exception ex)
			{
				live = false;                                      // caution driving: not on a half-done step
				s_errors++;
				Entrypoint.Log("step failed" + (s_errors > 3 ? " (part is off now)" : "") + ": " + ex);
			}
		}

		private static void Step(int i, IntPtr h, bool forceAi)
		{
			State s = s_st[i];
			if (h == IntPtr.Zero || Marshal.ReadIntPtr(h) != At(s_base, RVA_HYBRID_VT)) { s.phase = Phase.None; return; }
			if (s.hybrid != h) { s.hybrid = h; s.phase = Phase.None; s.leave = s.owed = false; }
			IntPtr ai = Marshal.ReadIntPtr(h, 0x18), active = Marshal.ReadIntPtr(h, 0x28), car = Marshal.ReadIntPtr(h, 0x48), track = Marshal.ReadIntPtr(h, 0x38);
			if (ai == IntPtr.Zero || active == IntPtr.Zero || car == IntPtr.Zero || track == IntPtr.Zero || Marshal.ReadIntPtr(ai) != At(s_base, RVA_AI_VT)) { s.phase = Phase.None; return; }
			int tick = Marshal.ReadInt32(s_base, RVA_TICK);
			if (tick < s.tick || forceAi || s_choice == 0) s.owed = false;      // a new session, the end of one, or switched to Automatic
			// 2026-12-25 (1.5-test18 log): the race was built again after a caution while you were driving in. The visit stayed open, so the car counted as on pit road on the
			// track: no restart sign, a speeding penalty at 58 mph after the green
			if (tick < s.tick && s.phase != Phase.None)
			{
				Say(i, "the race was built again: this pit visit is over");
				s.phase = Phase.None; s.leave = s.marked = s.wasOnPitPath = s.menu = s.stopped = false; s.over = s.offPath = 0; s.tick = tick;
				Marshal.WriteByte(h, 0x50, 1); Marshal.WriteByte(h, 0x58, 0); Marshal.WriteByte(h, 0x59, 1);      // on the track, ready for the next pit entry
				return;
			}
			s.tick = tick;
			bool inPits = Marshal.ReadByte(h, 0x58) != 0, armed = Marshal.ReadByte(h, 0x59) != 0;

			// before the car is on the pit path this part itself holds "in the pits" at 0 (see below)
			bool entering = s.phase == Phase.DriveIn && !s.wasOnPitPath;
			if (s.phase != Phase.None && ((!inPits && !entering) || forceAi))
			{
				Say(i, forceAi ? "the game took the car (end of session)" : "pit road left, top speed " + Mph(s.top) + " mph");
				if (!forceAi && !s.stopped && s.marked) Owe(i, s, "no stop made");
				End(s, h, armed);
				return;
			}
			if (s.phase == Phase.None)
			{
				if (Marshal.ReadByte(h, 0x50) == 0) Marshal.WriteByte(h, 0x50, 1);      // limiter back on, whatever ended the last visit
				if (!inPits) s.leave = false;
				if (s.leave || s_choice == 0 || forceAi || !inPits || !armed || active != ai) return;
				s.phase = Phase.DriveIn; s.wasOnPitPath = s.stopped = s.menu = s.menuSaid = s.speedDone = s.marked = s.owedTold = false; s.over = 0; s.top = 0f; s.car = Marshal.ReadInt32(h, 0x40); s.offPath = s.refused = s.retry = s.aiDrives = 0; s.lastAi = -1;
				Say(i, "pit entry: you drive. " + Where(h, ai, car, track));
			}

			if (s.phase == Phase.Stop)
			{
				int st = Marshal.ReadInt32(ai, 0xc34);
				if (s.marked && !s.stopped) Mark(h);                  // it has to be there at the moment the stop begins
				if (st != s.lastAi) { Say(i, "game parks / crew: stage " + st + ". " + Where(h, ai, car, track)); s.lastAi = st; }
				if (st == 9 && !s.stopped) { s.stopped = true; s.hold = 0f; Say(i, "stop begins with: " + Tasks(Marshal.ReadInt32(h, 0x64)) + "; penalty marks " + Marks(h)); }
				// the engine works the hold out in the step after this one and may count it down: keep the highest
				else if (s.stopped) s.hold = Math.Max(s.hold, F(car, 0x1588));
				// 2 / 3 = leaving the stall (or this pit road has no stall for this car), 0 = back to racing
				if (st != 2 && st != 3 && st != 0) return;
				if (s.stopped && s.marked)
				{
					Say(i, "penalty hold at this stop: " + s.hold.ToString("0.0") + " s");
					s.owed = s.hold <= 0f;
				}
				if (s.stopped && s_exit == 1)
				{
					// the state the engine itself leaves the stall with: the AI is still the active driver and gives the car back at the end of pit road
					Say(i, "stop done: the game drives you out");
					End(s, h, false);
					s.leave = true;                                   // not a new pit entry
					return;
				}
				Say(i, (s.stopped ? "stop done" : "no stop made") + ": you drive out");
				s.phase = Phase.DriveOut; s.aiDrives = 0; s.over = 0; s.owedTold = false; if (s.stopped) s.speedDone = false;
			}

			// something in the engine keeps the AI in the car (end of session, a penalty): leave it alone
			s.aiDrives = active == ai ? s.aiDrives + 1 : 0;
			if (s.aiDrives > 50)
			{
				Say(i, "the game keeps the car: pit road is automatic this time. " + Where(h, ai, car, track));
				Marshal.WriteByte(h, 0x58, 1);
				if (s.owedTold) s.owed = false;                      // the mark is set, the game serves it
				End(s, h, false);
				s.leave = true;                                       // until this pit visit is over
				return;
			}

			s.speed = Math.Abs(F(car, 0x1420));
			int marks = Marks(h);
			if (marks != s.marks) { Say(i, "penalty marks " + s.marks + " -> " + marks + " (1 speeding, 2 pits closed, 4 other)"); s.marks = marks; }
			if (s.phase == Phase.DriveIn && (marks & 1) != 0 && !s.marked)
			{
				// not from this part: race control checks once at the entry line, always with 5 mph. A wider setting takes that one back
				float lim = Limit();
				if (s_choice == 2 && !s.owed && s_tol > TOL_GAME && lim > 0f && s.speed <= lim + Tolerance)
				{
					Unmark(h);
					s.marks = Marks(h);
					Say(i, "race control's speeding mark at " + Mph(s.speed) + " mph taken back (setting: " + ToleranceLabels[s_tol] + ")");
				}
				else s.marked = true;
			}

			int kind = PathKind(track);
			if (kind != 0) { if (!s.wasOnPitPath) Say(i, "on pit road. " + Where(h, ai, car, track)); s.wasOnPitPath = true; s.offPath = 0; }
			else s.offPath++;
			if (s.offPath > (s.wasOnPitPath ? 50 : 1500))         // back on the track without passing the end of pit road / never went in
			{
				Say(i, "back on the track without the end of pit road");
				Marshal.WriteByte(h, 0x58, 1);
				Marshal.WriteByte(h, 0x59, 1);
				s_event(h, EV_LEFT);
				if (!s.stopped && s.marked) Owe(i, s, "no stop made");
				End(s, h, Marshal.ReadByte(h, 0x59) != 0);
				return;
			}
			if (kind != 0 && s.owed && !s.owedTold && s.phase == Phase.DriveIn && PitsOpen(h))
			{
				s.owedTold = true;
				Say(i, "speeding penalty from the last visit is served at this stop");
				if (Penalise(i, h, 100f)) s.marked = true;
			}
			if (kind != 0) CheckSpeed(i, s, h, car);
			// the adjustments menu is open while your stall is still ahead (past it = no stop on this visit)
			bool ahead = true;
			if (s.phase == Phase.DriveIn && s.wasOnPitPath) Stall(ai, car, out ahead);
			s.menu = s.phase == Phase.DriveIn && ahead;
			if (s.phase == Phase.DriveIn && active != ai && (s_choice == 0 || NearStall(i, s, ai, car)) && HandOver(i, s, h, ai)) return;
			if (kind == 0 && s.phase == Phase.DriveIn && !s.wasOnPitPath)
			{
				// not on the pit path yet: plain player driving, and tell the path tracker which pit road to follow (in the "player on pit road" state the
				// engine clears that value on every step while the car is still on the track's own path, so the car would never count as on pit road)
				Marshal.WriteByte(h, 0x58, 0);
				Marshal.WriteByte(h, 0x59, 1);
				Marshal.WriteInt32(track, 0x40, Marshal.ReadInt32(h, 0x54) == 2 ? 2 : 1);
				return;
			}
			// the engine's own "player on pit road" state, written before every step
			Marshal.WriteByte(h, 0x58, 1);
			Marshal.WriteByte(h, 0x50, (byte)(s_choice == 2 ? 0 : 1));
			Marshal.WriteByte(h, 0x59, 0);
		}

		private static void End(State s, IntPtr h, bool armed)
		{
			s.phase = Phase.None;
			Marshal.WriteByte(h, 0x50, 1);
			if (!armed) Marshal.WriteByte(h, 0x59, 1);
		}

		// PhysType.Rules of this race: 0 none, 1 black flag only, 2 all, 3 strict yellows, 4 manual; -1 = not readable
		private static int Rules()
		{
			try
			{
				FieldInfo f = AccessTools.Field(typeof(MGIProviderManager), "m_rules");
				MGIProviderManager pm = MGIProviderManager.GetGlobal();
				return f == null || pm == null ? -1 : (int)f.GetValue(pm);
			}
			catch (Exception) { return -1; }
		}

		private static int Marks(IntPtr h)
		{
			IntPtr info = Marshal.ReadIntPtr(h, 0x30);
			return info == IntPtr.Zero || Marshal.ReadIntPtr(info) != At(s_base, RVA_PITINFO_VT) ? 0 : (ushort)Marshal.ReadInt16(info, 0x82);
		}

		private static int PathKind(IntPtr track)
		{
			IntPtr p = Marshal.ReadIntPtr(track);
			return p == IntPtr.Zero ? 0 : Marshal.ReadByte(p, 0x58);
		}

		// distance (m) to the stall; ahead = the stall is in front of the car
		private static float Stall(IntPtr ai, IntPtr car, out bool ahead)
		{
			float dx = F(ai, 0xc58) - F(car, 0x7c), dz = F(ai, 0xc5c) - F(car, 0x84);
			ahead = dx * F(car, 0xa0) + dz * F(car, 0xa8) > 0f;
			return (float)Math.Sqrt(dx * dx + dz * dz);
		}

		// 2026-12-22 tester. 16 m is where the engine's own parking move begins (AI stage 6 -> 7; it slides the car
		// into the stall and the crew comes out), so there is no stretch of AI driving before it. However fast you arrive, the game parks the car.
		private static bool NearStall(int i, State s, IntPtr ai, IntPtr car)
		{
			bool ahead;
			float d = Stall(ai, car, out ahead), v = Math.Abs(F(car, 0x1420)), limit = Limit();
			if (!ahead || d > 16f || !s.wasOnPitPath) return false;
			// any speed: the engine puts the car at its own pit speed the moment it takes it (test 6: 106 -> 44 mph in one step), so no braking distance is needed
			if (v > limit + 10f * MPH) Say(i, "fast at your stall: " + Mph(v) + " mph");
			return true;
		}

		private static float Limit() { return F(s_base, RVA_LIMIT); }
		private static string Mph(float v) { return (v / MPH).ToString("0"); }

		// 2026-12-22 tester. The engine reports "on pit road, speed v" to race control at the pit entry: more than
		// 5 mph over the limit = the speeding mark, served as a 15 s hold in the stall. The report "off pit road" at the end of pit road takes every mark away again.
		// Here the first report is made while you drive in. (Test 4 sent the second one by mistake = no mark.) Speeding on the way out, or without a stop, is kept here and
		// served at the next stop. Limiter on = the car is held to the limit, nothing to check.
		private static void CheckSpeed(int i, State s, IntPtr h, IntPtr car)
		{
			float limit = Limit(), v = Math.Abs(F(car, 0x1420));
			if (v > s.top) s.top = v;
			if (s_choice != 2 || s.speedDone || limit <= 0f || Marshal.ReadIntPtr(h, 0x28) != Marshal.ReadIntPtr(h, 0x20)) return;
			if (s.phase == Phase.DriveOut && s_penalty == 1) { s.over = 0; return; }      // option: no penalty on the way out
			s.over = v > limit + Tolerance ? s.over + 1 : 0;
			if (s.over < 10) return;                                // 0.2 s, not one bump
			// closed pits: the same report would also add the closed-pits mark, which is the game's own business
			if (!PitsOpen(h)) { if (s.over == 10) Say(i, "speeding, pits closed or race control not known: left to the game"); return; }
			s.speedDone = true;                                     // once on the way in, once on the way out
			Say(i, "SPEEDING on pit road: " + Mph(v) + " mph, limit " + Mph(limit) + (s.phase == Phase.DriveIn ? ", on the way in" : ", on the way out"));
			s_hudEvent(Marshal.ReadInt32(h, 0x64), 2);              // the game's pit speed warning
			if (s.phase == Phase.DriveIn) { if (Penalise(i, h, v)) s.marked = true; }
			else { bool had = s.owed && !s.owedExit; Owe(i, s, "on the way out"); s.owedExit = !had; }
		}

		private static void Owe(int i, State s, string why)
		{
			s.owed = true; s.owedExit = false;
			Say(i, "speeding penalty not served (" + why + "): kept for the next stop");
		}

		private static IntPtr PitInfo(IntPtr h, out IntPtr reporter)
		{
			reporter = IntPtr.Zero;
			IntPtr info = Marshal.ReadIntPtr(h, 0x30);
			if (info == IntPtr.Zero || Marshal.ReadIntPtr(info) != At(s_base, RVA_PITINFO_VT)) return IntPtr.Zero;
			reporter = Marshal.ReadIntPtr(info, 0x10);
			return reporter == IntPtr.Zero || Marshal.ReadIntPtr(reporter) != At(s_base, RVA_REPORTER_VT) ? IntPtr.Zero : info;
		}

		private static bool PitsOpen(IntPtr h)
		{
			IntPtr rep, info = PitInfo(h, out rep);
			return info != IntPtr.Zero && Marshal.ReadByte(info, 0x40 + 0x3f) != 0;
		}

		// 2026-12-22 test 5: with Flags off (0) race control gives no penalties at all, and the tester wants speeding checked: the mark is put where race control puts it. The engine turns it
		// into hold time once, when the stop begins (0x1800265a0: car+0x1588), and clears it at the end of pit road.
		private static void Mark(IntPtr h)
		{
			MarkOne(Marshal.ReadIntPtr(h, 0x30));
			MarkOne(Marshal.ReadIntPtr(Marshal.ReadIntPtr(h, 0x48), 0x150));      // the one the car asks for the hold: the same object, or marked too
		}

		private static void Unmark(IntPtr h)
		{
			UnmarkOne(Marshal.ReadIntPtr(h, 0x30));
			UnmarkOne(Marshal.ReadIntPtr(Marshal.ReadIntPtr(h, 0x48), 0x150));
		}

		private static void UnmarkOne(IntPtr info)
		{
			if (info == IntPtr.Zero || Marshal.ReadIntPtr(info) != At(s_base, RVA_PITINFO_VT)) return;
			Marshal.WriteInt16(info, 0x82, (short)(Marshal.ReadInt16(info, 0x82) & ~1));
		}

		private static void MarkOne(IntPtr info)
		{
			if (info == IntPtr.Zero || Marshal.ReadIntPtr(info) != At(s_base, RVA_PITINFO_VT)) return;
			short m = Marshal.ReadInt16(info, 0x82);
			if ((m & 1) == 0) Marshal.WriteInt16(info, 0x82, (short)(m | 1));
		}

		// "on pit road at this speed" to race control; true = the speeding mark is there
		private static bool Penalise(int i, IntPtr h, float v)
		{
			IntPtr rep, info = PitInfo(h, out rep);
			if (info == IntPtr.Zero) return false;
			int time = Marshal.ReadInt32(info, 0x78); byte on = Marshal.ReadByte(info, 0x7e);
			Marshal.WriteInt32(rep, 0x28, 2);                       // the reporter skips a report of the same kind as the last one; 2 = none sent yet
			s_report(info, Marshal.ReadInt32(s_base, RVA_TICK), v, 1);
			Marshal.WriteInt32(info, 0x78, time); Marshal.WriteByte(info, 0x7e, on);        // the pit clock is not touched
			bool got = (Marks(h) & 1) != 0;
			Say(i, "race control: " + (got ? "speeding penalty given" : "gives none") + " (flags setting " + Rules() + ")" + (got ? "" : ", set by this plugin"));
			if (!got) Mark(h);
			return true;
		}

		private static bool HandOver(int i, State s, IntPtr h, IntPtr ai)
		{
			if (s.retry > 0) { s.retry--; return false; }
			int intent = Marshal.ReadInt32(h, 0x54);
			Marshal.WriteByte(h, 0x50, 1);
			Marshal.WriteByte(h, 0x58, 0);
			Marshal.WriteByte(h, 0x59, 1);
			s_event(h, intent == 2 ? EV_PIT_2 : EV_PIT_1);
			if (Marshal.ReadByte(h, 0x58) != 0 && Marshal.ReadIntPtr(h, 0x28) == ai)
			{
				Say(i, "near your stall: the game parks the car");
				s.phase = Phase.Stop; s.lastAi = -1; s.stopped = false;
				return true;
			}
			Marshal.WriteByte(h, 0x58, 1);                        // refused (the car points the wrong way): keep driving, try again in a moment
			s.retry = 2;
			if (s.refused++ == 0) Say(i, "the game did not take the car yet (pits flag " + Marshal.ReadByte(s_base, 0xa11b5) + ")");
			return false;
		}

		private static string Where(IntPtr h, IntPtr ai, IntPtr car, IntPtr track)
		{
			bool ahead;
			float d = Stall(ai, car, out ahead);
			return "stall " + d.ToString("0") + " m " + (ahead ? "ahead" : "behind") + ", " + (F(car, 0x1420) * 2.25f).ToString("0") + " mph (game), path " + PathKind(track) + ", intent " + Marshal.ReadInt32(h, 0x54)
				+ ", ai stage " + Marshal.ReadInt32(ai, 0xc34) + ", flags " + Marshal.ReadByte(h, 0x58) + "/" + Marshal.ReadByte(h, 0x59);
		}

		private static string Tasks(int player)
		{
			try
			{
				NHostData.PitTasks t;
				MGIProviderManager.GetGlobal().GetPitTasksProvider().Get(out t, player);
				return t.fuel + ", " + t.tires + ", " + t.damage + ", tape " + t.tape + ", wedge " + t.wedge + ", pressures " + t.pressure_lf + " / " + t.pressure_rf + " / " + t.pressure_lr + " / " + t.pressure_rr;
			}
			catch (Exception ex) { return "? (" + ex.Message + ")"; }
		}

		private static void Say(int i, string what) { Entrypoint.Log((i > 0 ? "player " + (i + 1) + ": " : "") + what); }
	}
}
