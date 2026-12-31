// NH5 Enhancements - Caution Replay (2026-12-27, tester). First test: one camera, real speed, no sound.
// Second version (2026-12-27, tester): first from behind at full speed, then the hit again in slow motion from one of the track's own TV cameras;
// the other car is named; wheels turn and steer; tire smoke and crash sounds, made from the recording.
// The game's own replay cannot go back to a running race, so this keeps its own recording: place and direction of every car, 60 times a second, the last 24 s. When the caution screens skip ahead to the
// restart (OverlayFactory.syf_action, behind the black fade) the race is paused and the cars are drawn along the recording. Only their pictures move: before each step of the engine every car is put back.
// The camera goes through the game's own override, the one of the pit stop scenes.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MGI.CarManager;
using PhysType;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace H5PitRoad
{
	internal static partial class CautionReplay
	{
		public static readonly string[] Labels = { "Off", "On", "Cautions Only" }, Keys = { "off", "on", "cautions" };
		private static int s_set;
		internal static int Setting { get { return s_set; } }
		internal static void Set(int v) { if (v < 0 || v >= Keys.Length) return; s_set = v; PitRoad.Save(); }
		internal static void Read(string val) { s_set = Math.Max(0, Array.IndexOf(Keys, val)); }
		internal static void Reset() { s_set = 0; s_length = 1; s_wreck = 0; s_board = 0; }
		// tester 2026-12-27 is the main replay only, "normal" adds the slow motion and the on-board clip, "long" makes those two 10 seconds each, as seen on the screen
		public static readonly string[] LengthLabels = { "Short", "Normal", "Long" }, LengthKeys = { "short", "normal", "long" };
		private static int s_length = 1; private const float LONG = 10f;
		// there is a wreck to show at all: cautions, or the last lap's after the finish
		internal static bool ShowsWrecks { get { return s_set != 0 && (H5Horsepower.DrivingRow.Yellows || (s_set == 1 && s_wreck == 0)); } }
		internal static int Length { get { return s_length; } }
		internal static void SetLength(int v) { if (v < 0 || v >= LengthKeys.Length) return; s_length = v; PitRoad.Save(); }
		internal static void ReadLength(string val) { int i = Array.IndexOf(LengthKeys, val); s_length = i < 0 ? 1 : i; }

		private const int CAP = 90 * HZ, MAX = 64, HZ = 60, TAIL = 65 * HZ;                          // steps kept, cars, steps per second, steps after the yellow
		private const float BEFORE = 4f, WARM = 0.35f, LIMIT = 200f, SLOW = 0.4f;                    // s
		private static readonly Vector3[] s_p = new Vector3[CAP * MAX]; private static readonly Quaternion[] s_q = new Quaternion[CAP * MAX];
		private static readonly MGIGeom.Quat[] s_wq = new MGIGeom.Quat[CAP * MAX * 4]; private static readonly byte[] s_ws = new byte[CAP * MAX]; private static readonly float[] s_turn = new float[CAP * MAX], s_gas = new float[CAP * MAX];      // the four wheels: direction, and which of them smoke
		private struct Hit { internal int k, i, j; internal float f; }                              // step, car, the other car or -1 = wall, N s
		private static readonly List<Hit> s_hits = new List<Hit>(); private const float TOUCH = 500f, FULL = 14000f;      // FULL = the loudest for the game's own crash sound of an AI car
		private struct Shot { internal float from, to, speed; internal bool tv, high, ride, looked, board; internal int who, part, view; internal Vector3 eye, beside; }
		private static readonly List<Shot> s_shots = new List<Shot>(); private static int s_shot, s_other, s_smoked; private static float s_hitAt, s_shotBegan, s_zoom, s_heard; private static Vector3 s_eye, s_look; private static bool s_high;
		private static FieldInfo f_smoke, f_inter; private static bool s_noExtras;
		private static readonly int[] s_blown = new int[MAX]; private static int s_cause = -1, s_causeAt; private static bool s_tire, s_ride; private static Vector3 s_beside;      // step + 1 in which a tire of the car went (0 = none); whose tire the caution is for
		private static float s_effects = 1f;                                                        // how loud the game's own black fade wants the effects
		private static TextMeshProUGUI s_slow;
		private static int s_n, s_cars, s_mark = -1, s_flag = -1, s_sub0 = -1, s_sub1 = -1, s_errors;      // steps written, cars, step of the yellow, last flag, cars the engine names
		private static MGIPhysXProvider s_px;
		private static FieldInfo f_rco, f_pc, f_current;

		private enum Phase { None, Warm, Play, Pit, End, Done }
		private static Phase s_phase;
		private static object s_step;                                                               // the skip step the replay belongs to
		private static float s_began, s_time, s_from, s_to, s_playBegan, s_endBegan;
		private static int s_car, s_beat;
		private static bool s_override, s_paused, s_moved, s_held;
		private static Transform s_cam; private static Vector3 s_dir; private static float s_fov;
		private static readonly Vector3[] s_tp = new Vector3[MAX], s_rp = new Vector3[MAX]; private static readonly Quaternion[] s_tq = new Quaternion[MAX], s_rq = new Quaternion[MAX];      // where the cars really are: picture, body
		private static readonly Transform[] s_xf = new Transform[MAX]; private static readonly Rigidbody[] s_rb = new Rigidbody[MAX];
		private static readonly List<Canvas> s_hidden = new List<Canvas>();
		private static GameObject s_sign;

		internal static void Install(Harmony h)
		{
			Type step = null;
			foreach (Type t in typeof(OverlayFactory).GetNestedTypes(BindingFlags.NonPublic | BindingFlags.Public)) if (t.Name.StartsWith("<syf_action>", StringComparison.Ordinal)) step = t;
			MethodInfo next = step == null ? null : AccessTools.Method(step, "MoveNext"), tick = AccessTools.Method(typeof(MGIPhysXProvider), "do_fixed_update"), place = AccessTools.Method(typeof(MGIPhysXProvider), "maybe_enslave_cars_to_carpacket_locations");
			f_rco = AccessTools.Field(typeof(MGIPhysXProvider), "m_rco"); f_pc = step == null ? null : AccessTools.Field(step, "$PC"); f_current = step == null ? null : AccessTools.Field(step, "$current");
			if (next == null || tick == null || place == null || f_rco == null || f_pc == null || f_current == null) { Entrypoint.Log("caution replay: the game's code is not as expected, off"); return; }
			try { CrewSounds.Install(h); } catch (Exception ex) { Entrypoint.Log("sounds of the pit stop not hooked: " + ex); }
			try { InstallFinish(h); } catch (Exception ex) { Entrypoint.Log("finish replay not hooked: " + ex); }
			try { InstallLooks(h); } catch (Exception ex) { s_noLooks = true; Entrypoint.Log("damage in the replay not hooked: " + ex); }
			try { InstallDash(h); } catch (Exception ex) { Entrypoint.Log("gauges in the replay not hooked: " + ex); }
			f_smoke = AccessTools.Field(typeof(MGIPhysXProvider), "m_tiresmoke"); f_inter = AccessTools.Field(typeof(MGIPhysXProvider), "m_carPacketInterpolators");
			MethodInfo hit = AccessTools.Method(typeof(CarCollisionNotifier), "OnCollisionEnter");
			if (hit != null) h.Patch(hit, null, new HarmonyMethod(typeof(CautionReplay), "AfterContact"));
			try { ReplayCard.Install(h); } catch (Exception ex) { Entrypoint.Log("replay card not hooked: " + ex); }
			MethodInfo loud = AccessTools.Method(typeof(VSActualFade), "set_sfx_volume");
			if (loud != null) h.Patch(loud, new HarmonyMethod(typeof(CautionReplay), "BeforeEffects")); else Entrypoint.Log("caution replay: volume of the fade not found, no crash sounds");
			MethodInfo start = AccessTools.Method(typeof(OverlayFactory), "syf_action"), fade = AccessTools.Method(typeof(VSActualFade), "Update"); f_black = AccessTools.Field(typeof(VSActualFade), "m_cg");
			if (start != null && fade != null && f_black != null) { h.Patch(start, null, new HarmonyMethod(typeof(CautionReplay), "AfterFadeStarts")); h.Patch(fade, null, new HarmonyMethod(typeof(CautionReplay), "AfterFade")); }
			else Entrypoint.Log("caution replay: start of the black fade not found, the first card comes after it");
			h.Patch(tick, new HarmonyMethod(typeof(CautionReplay), "BeforeTick"), new HarmonyMethod(typeof(CautionReplay), "AfterTick"));
			h.Patch(place, null, new HarmonyMethod(typeof(CautionReplay), "AfterPlace"));
			h.Patch(next, new HarmonyMethod(typeof(CautionReplay), "BeforeSkip"));
		}

		private static void Fail(string where, Exception ex)
		{
			s_errors++; Entrypoint.Log("caution replay: " + where + " failed" + (s_errors > 2 ? " (off until the game is started again)" : "") + ": " + ex);
			if (s_early && s_phase == Phase.None) ReplayCard.Remove();
			EndEarly(); Close("after an error");
		}

		// ------------------------------------------------------------------ 2026-12-27 tester
		// The game asks for the skip in the moment its black fade begins and runs it when all is black. The card starts with the fade, over the race as it is, and the black is not shown.
		private static FieldInfo f_black; private static bool s_early; private static float s_earlyAt;

		private static void AfterFadeStarts()
		{
			if (s_set == 0 || s_errors > 2 || s_phase != Phase.None || (s_early && Time.unscaledTime - s_earlyAt < 6f)) return;
			EndEarly();                                                                              // left over from a race that was quit
			try { if (!Possible() || !(Choose() || Only())) return; Early(); }
			catch (Exception ex) { Fail("starting the card", ex); }
		}
		private static void Early() { ReplayCard.Remove(); s_early = true; s_earlyAt = Time.unscaledTime; ReplayCard.Wait = true; ReplayCard.Show(0.25f); }
		private static void AfterFade(VSActualFade __instance)
		{
			if (!s_early) return;
			try
			{
				if (s_phase == Phase.None && Time.unscaledTime - s_earlyAt > 6f) { Entrypoint.Log("caution replay: the skip did not come"); EndEarly(); ReplayCard.Remove(); return; }
				CanvasGroup g = f_black.GetValue(__instance) as CanvasGroup; if (g != null) g.alpha = 0f;
			}
			catch (Exception ex) { Fail("hiding the black", ex); }
		}
		internal static bool Covered { get { return s_phase == Phase.Warm || (s_early && ReplayCard.Full(false)); } }      // the race still runs, but behind the first card
		private static void EndEarly() { s_early = false; ReplayCard.Wait = false; }

		// ------------------------------------------------------------------ recording
		private static void BeforeTick(MGIPhysXProvider __instance)
		{
			if (s_phase == Phase.None) return;
			try { if (!ReferenceEquals(s_px, __instance)) { Close("another session"); s_phase = Phase.None; return; } PutBack(); }      // the engine only ever sees the real places
			catch (Exception ex) { Fail("putting the cars back", ex); }
		}

		// from TireFailures
		internal static void Blown(int car) { if (car >= 0 && car < MAX && s_n > 0 && s_phase == Phase.None) s_blown[car] = s_n + 1; }
		internal static void Cause(int car) { s_cause = car; s_causeAt = s_n; s_stuckAt = -1; }
		internal static void Stuck(int ago) { s_stuckAt = Math.Max(0, s_n - ago); } private static int s_stuckAt = -1;      // after Cause: it is for a car that stands, steps since what stopped it
		private static void Forget() { ForgetMarks(); s_hits.Clear(); Array.Clear(s_blown, 0, MAX); s_cause = s_stuckAt = -1; }

		// 2026-12-27 tester's clip: not a sound in the whole replay. The black fade it runs behind turns the effects down with the picture
		private static void BeforeEffects(ref float v) { s_effects = v; if (v > 0.05f && !s_early && (s_phase == Phase.None || s_phase == Phase.End || s_phase == Phase.Done)) ReplayCard.Hide(0.4f); if (s_phase == Phase.Play || s_phase == Phase.Pit) v = 1f; }
		private static void Effects(float v) { MGI.AudioSystem.MGIMixerManager m = MGI.AudioSystem.MGIAudio.mixerManager; if (m != null) m.SetVolumeRelative(MGI.AudioSystem.Mixer.EFFECTS, v, false); }

		// during the step that AfterTick then writes as number s_n
		private static void AfterContact(CarCollisionNotifier __instance, Collision __0)
		{
			if (s_set == 0 || s_errors > 2 || s_phase != Phase.None || s_n == 0 || (s_mark >= 0 && s_n - s_mark >= TAIL)) return;
			try
			{
				float f = __0.impulse.magnitude; if (!(f >= TOUCH)) return;
				CarCollisionNotifier o = __0.gameObject == null ? null : __0.gameObject.GetComponent<CarCollisionNotifier>();
				int i = __instance.GetCarIndex(), j = o == null ? -1 : o.GetCarIndex(); if (i < 0 || i >= MAX || j >= MAX || i == j || (j >= 0 && j < i)) return;      // both cars report it: once is enough
				if (j < 0) { ContactPoint[] p = __0.contacts; if (p == null || p.Length == 0 || Math.Abs(p[0].normal.y) > 0.7f) return; }                                  // the ground
				if (s_hits.Count > 3000) s_hits.RemoveAt(0);
				s_hits.Add(new Hit { k = s_n, i = i, j = j, f = f });
			}
			catch (Exception ex) { Fail("noting a contact", ex); }
		}

		private static void AfterTick(MGIPhysXProvider __instance)
		{
			if (s_set == 0 || s_errors > 2 || s_phase != Phase.None) return;
			try
			{
				MGIGameMaster gm = MGIGameMaster.TryGlobal(); MGIPauseController pause = MGIPauseController.TryGlobal();
				if (gm == null || pause == null || pause.IsPaused() || MGIOptionsHub.IsMultiplayer() || MGIReplayController.GetGlobal().IsPlaybackMode()) return;
				if (!ReferenceEquals(s_px, __instance)) { s_px = __instance; s_n = 0; s_mark = -1; s_flag = -1; Forget(); NewRace(); if (s_early) { EndEarly(); ReplayCard.Remove(); } }
				int flag = (int)gm.GetRaceFlag();
				if (flag != s_flag)
				{
					if (flag == (int)RaceFlag.RF_GREEN) { s_n = 0; s_mark = -1; s_stage = false; Forget(); NewRace(); }
					else if ((flag == (int)RaceFlag.RF_YELLOW_MAYHEM || flag == (int)RaceFlag.RF_YELLOW_END_OF_RACE) && s_finish < 0 && s_flag == (int)RaceFlag.RF_GREEN)
					{
						s_mark = s_n; s_stage = false; DeityYellowFlagMayhemReport r = new DeityYellowFlagMayhemReport(); PhysDLL.DeityGetYellowFlagMayhemReport(r);
						s_sub0 = r.subject_car0; s_sub1 = r.subject_car1;
						Entrypoint.Log("caution replay: yellow, the engine says " + r.t + ", cars " + s_sub0 + " and " + s_sub1 + ", " + (Math.Min(s_n, CAP) / HZ) + " s recorded");
					}
					// 2026-12-29 tester: the engine names nobody here, Choose looks for a wreck itself
					else if (flag == (int)RaceFlag.RF_YELLOW_STAGE && s_finish < 0 && s_flag == (int)RaceFlag.RF_GREEN)
					{
						s_mark = s_n; s_stage = true; s_sub0 = s_sub1 = -1; Entrypoint.Log("caution replay: end of a stage, " + (Math.Min(s_n, CAP) / HZ) + " s recorded");
					}
					s_flag = flag;
				}
				if (s_finish >= 0 ? s_n - s_finish >= AFTER * HZ : flag != (int)RaceFlag.RF_GREEN && (s_mark < 0 || s_n - s_mark >= TAIL)) return;
				int n = Math.Min(MAX, ((ICollection)f_rco.GetValue(__instance)).Count), at = (s_n % CAP) * MAX;
				if (n != s_cars) { if (s_mark >= 0 || s_finish >= 0) return; s_cars = n; s_n = 0; at = 0; Forget(); }
				for (int i = 0; i < n; i++) { LCarPacket p = __instance.GetCarPacket(i); s_p[at + i] = p.rigidbody_f.pos.Convert(); s_q[at + i] = p.rigidbody_f.q.Convert(); int w = (at + i) * 4;
					s_wq[w] = p.wheel_lf.f.q; s_wq[w + 1] = p.wheel_rf.f.q; s_wq[w + 2] = p.wheel_lr.f.q; s_wq[w + 3] = p.wheel_rr.f.q;
					s_turn[at + i] = p.rpm; s_gas[at + i] = p.throttle; s_rpm[at + i] = p.ui_damage_redline_adjusted_rpm; s_gear[at + i] = (sbyte)Mathf.Clamp(p.gear, -1, 9); NoteMarks(i, ref p, s_p[at + i], s_q[at + i]);
					s_ws[at + i] = (byte)(Smokes(ref p.wheel_lf, 1) | Smokes(ref p.wheel_rf, 2) | Smokes(ref p.wheel_lr, 4) | Smokes(ref p.wheel_rr, 8) | ((int)p.wheel_lr.surface == 6 ? 16 : 0));
				}
				NoteLooks(__instance, n); s_n++; if (s_finish < 0 && flag == (int)RaceFlag.RF_GREEN) Line(gm);
			}
			catch (Exception ex) { Fail("recording", ex); }
		}

		private static int Smokes(ref LWheelPacket w, int bit) { return (w.wheel_flags & 2) != 0 && (int)w.surface != 6 ? bit : 0; }      // the game's own test (WheelArray.GenerateSmoke); 6 = dirt track

		private static Vector3 P(int car, int k) { return s_p[(k % CAP) * MAX + car]; }
		private static Vector3 At(int car, float t)
		{
			int first = Math.Max(0, s_n - CAP); float f = Mathf.Clamp(t * HZ, first, s_n - 1); int k = (int)f, l = Math.Min(k + 1, s_n - 1);
			Vector3 a = P(car, k), b = P(car, l); return (b - a).sqrMagnitude > 25f ? a : Vector3.Lerp(a, b, f - k);      // over 5 m in one step: it was moved, not driven
		}
		private static Quaternion Turn(int car, float t)
		{
			int first = Math.Max(0, s_n - CAP); float f = Mathf.Clamp(t * HZ, first, s_n - 1); int k = (int)f, l = Math.Min(k + 1, s_n - 1);
			return Quaternion.Slerp(s_q[(k % CAP) * MAX + car], s_q[(l % CAP) * MAX + car], f - k);
		}

		// first step in the 10 s before the yellow in which the car slides sideways or loses speed at once, -1 = none; size = for how long it was sideways
		private static int Trouble(int car, out int size, out string what)
		{
			size = 0; what = ""; int found = -1, from = Math.Max(Math.Max(0, s_n - CAP) + 12, s_mark - 10 * HZ - (int)(Math.Max(0f, Math.Min(60f, SmartCaution.Held) - 5f) * HZ) - (int)(RaceBack.Waited * HZ)), to = Math.Min(s_n, s_mark + (s_stage ? 8 : 1) * HZ);      // the end of a stage: also a wreck that goes on, or begins, just after it
			for (int k = from; k < to; k++)
			{
				Vector3 now = P(car, k) - P(car, k - 6), old = P(car, k - 6) - P(car, k - 12); now.y = old.y = 0f;
				float v = now.magnitude * 10f, w = old.magnitude * 10f; if (v > 130f || w > 130f || w < 8f) continue;      // m/s
				Vector3 nose = s_q[(k % CAP) * MAX + car] * Vector3.forward; nose.y = 0f;
				bool slide = v > 8f && Vector3.Angle(nose, now) > s_side, hit = w - v > 6f;
				if (slide || hit) size++;
				if (found < 0 && (slide || hit)) { found = k; what = slide ? "sideways" : "hit, " + (w * 2.237f).ToString("0") + " -> " + (v * 2.237f).ToString("0") + " mph"; }
			}
			return found;
		}

		// the contact that did it, -1 = none; also says with whom (s_other), and whether a tire went first (s_tire)
		private static int Contact(int at, int oldest)
		{
			s_other = -1; int hit = -1; float hard = 0f;
			if (!s_tire) foreach (Hit h in s_hits)
			{
				if ((h.i != s_car && h.j != s_car) || h.k < at - 3 * HZ / 2 || h.k > at + HZ / 3) continue;
				float f = h.j < 0 ? h.f * 0.05f : h.f; if (f > hard) { hard = f; hit = h.k; s_other = h.j < 0 ? -1 : h.i == s_car ? h.j : h.i; }
			}
			if (s_other >= s_cars) s_other = -1;
			if (s_blown[s_car] > oldest && s_blown[s_car] > at - 6 * HZ && s_blown[s_car] <= (hit < 0 ? at + HZ : s_other < 0 ? Math.Max(hit, at) : hit)) s_tire = true;      // went round because of it
			return hit;
		}

		private static bool s_stage, s_only; private const int WRECK = HZ / 2;                       // the yellow is the end of a stage; there is only your pit stop to show; so many steps sideways or hit = a wreck and not a wiggle
		// nothing brought the yellow out, but you pit: the stop alone
		private static bool Only()
		{
			PhysType.YFLeaderboard l; if (!Pits(out l)) return false;
			s_only = true; s_shots.Clear(); Entrypoint.Log("caution replay: no wreck to show, only your pit stop"); return true;
		}

		private static bool Choose()
		{
			Sideways(); s_only = s_fin = false; s_in.Clear(); s_parts.Clear(); s_part = 0;
			int size, best = 0, at = -1; string what, how = "the engine's car"; s_car = -1;
			s_tire = false; int oldest = Math.Max(0, s_n - CAP) + HZ / 2;
			if (s_cause >= 0 && s_cause < s_cars && s_mark >= s_causeAt && s_mark - s_causeAt < (8 + RaceBack.Waited) * HZ && s_blown[s_cause] > oldest) { s_tire = true; s_car = s_cause; at = s_blown[s_cause] - 1; how = "debris from a tire"; }
			else if (s_cause >= 0 && s_cause < s_cars && s_stuckAt >= 0 && s_mark >= s_causeAt && s_mark - s_causeAt < (6 + RaceBack.Waited) * HZ) { s_car = s_cause; at = Math.Max(oldest + HZ, s_stuckAt); how = "cannot move any more"; }
			foreach (int c in new int[] { s_sub0, s_sub1 })
				if (at < 0 && c >= 0 && c < s_cars) { at = Trouble(c, out size, out what); if (at >= 0) { s_car = c; how += ", " + what; } }
			if (at < 0)
				for (int i = 0; i < s_cars; i++) { int k = Trouble(i, out size, out what); if (k >= 0 && size > best && (!s_stage || size >= WRECK)) { best = size; at = k; s_car = i; how = "found in the recording, " + what; } }
			if (at < 0 && s_sub0 >= 0 && s_sub0 < s_cars) { s_car = s_sub0; at = Math.Max(Math.Max(0, s_n - CAP), s_mark - 3 * HZ); how = "the engine's car, nothing seen"; }
			if (at < 0) { Entrypoint.Log("caution replay: nothing to show"); return false; }
			float first = Math.Max(0, s_n - CAP) / (float)HZ + 0.6f, last = (s_n - 1) / (float)HZ;
			// the contact that did it: the hardest one of this car just before the trouble; with another car rather than with the wall
			int hit = Contact(at, oldest);
			s_hitAt = Mathf.Clamp((hit >= 0 ? hit : at) / (float)HZ, first, last);
			s_from = Math.Max(first, s_hitAt - BEFORE); s_to = last;      // tester 2026-12-27
			if (how == "cannot move any more") s_to = Math.Min(last, s_hitAt + 20f);              // it may have happened a minute ago
			s_still = float.MaxValue; for (float t = Math.Max(at / (float)HZ, s_hitAt) + 1.5f; t < s_to - 0.6f; t += 0.1f) if ((At(s_car, t + 0.25f) - At(s_car, t - 0.25f)).magnitude < 1f) { s_still = t + 1f; break; }      // it stands: nothing more to see there
			Involved(at, s_stage ? Math.Min(s_n - 1, Math.Max(s_mark, at + 3 * HZ)) : s_mark);
			if (s_to - s_from < 2f) { Entrypoint.Log("caution replay: only " + (s_to - s_from).ToString("0.0") + " s recorded, not shown"); return false; }
			Entrypoint.Log("caution replay: car " + s_car + " " + RivalTags.NameOf(s_car) + " (" + how + "), " + ((s_mark - at) / (float)HZ).ToString("0.0") + " s before the yellow; " + (s_tire ? "tire failure" : hit < 0 ? "no contact" : s_other < 0 ? "contact with the wall" : "contact with car " + s_other + " " + RivalTags.NameOf(s_other)) + "; showing " + (s_to - s_from).ToString("0.0") + " s");
			Shots(first, last);
			return true;
		}

		// 2026-12-27 tester's clip of NASCAR '15: one transition into the replay, one out of it. In between the replay just runs, at full speed, with plain cuts between the cameras beside the track.
		// The slow motion stays (tester): cut to after that, from another camera when there is one.
		private static void Shots(float first, float last)
		{
			s_tvs = UnityEngine.Object.FindObjectsOfType<MGITVCamera>(); if (s_parts.Count == 0) s_shots.Clear(); int had = s_shots.Count; s_followed.Clear(); s_before = s_hitEye = Vector3.zero; s_you = -1;
			for (int i = 0; i < s_cars && s_you < 0; i++) if (H5Horsepower.Horsepower.IsPlayerCar(i)) s_you = i;
			List<float> cut = new List<float>(); cut.Add(s_from);
			if (s_hitAt - 1.5f > s_from + 1.5f) cut.Add(s_hitAt - 1.5f);                              // the hit is never at a cut
			if (s_hitAt + 2.5f < s_to - 1.5f) cut.Add(s_hitAt + 2.5f);
			for (float t = s_hitAt + 2.5f; s_to - t > 7.5f; ) { t += 5f; cut.Add(t); }
			cut.Add(s_to);
			for (int i = 0; i + 1 < cut.Count; i++) { s_shots.Add(new Shot { from = cut[i], to = cut[i + 1], speed = 1f }); if (i < 3) Look(had + i); }      // the later ones are looked for when it is their turn
			if (s_length == 0) return;
			float a = Math.Max(first, s_hitAt - 1f), b = Math.Min(last, s_hitAt + 2f);
			if (s_length == 2) { b = Math.Min(last, a + LONG * SLOW); a = Math.Max(first, b - LONG * SLOW); }
			if (b - a < 1f) return;
			s_shots.Add(new Shot { from = a, to = b, speed = SLOW }); Look(s_shots.Count - 1); OnBoard(first, last);
		}
		private static Vector3 s_before, s_hitEye; private static MGITVCamera[] s_tvs = new MGITVCamera[0]; private static int s_you, s_who; private static float s_still;

		private static void Look(int n)
		{
			Shot x = s_shots[n]; if (x.looked) return; int part = x.part;
			System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
			bool slow = x.speed < 1f, hit = s_hitAt >= x.from && s_hitAt <= x.to; string which; int who = s_car, wild = -1; float most = 0f;
			if (!s_fin && slow) wild = Wildest(s_hitAt - 0.5f, x.to, 2f, out most); else if (!s_fin && !hit && x.from >= s_hitAt) wild = Wildest(x.from, x.to, 1f, out most);
			if (wild >= 0) { who = wild; if (!s_followed.Contains(wild)) s_followed.Add(wild); }      // tester 2026-12-27
			else if (s_you >= 0 && !hit && !slow && (x.from >= s_still || Moved(s_car, x.from, x.to)) && !Moved(s_you, x.from, x.to)) who = s_you;      // the wreck is over: you, up to your button press
			else if (!hit && !slow && !s_fin && x.from >= s_hitAt) who = Another(x.from, x.to);
			x = Look(x.from, x.to, hit ? s_hitAt : (x.from + x.to) * 0.5f, x.speed, slow ? s_hitEye : s_before, slow, who, out which);
			if (!slow) { s_before = x.tv && !x.ride ? x.eye : Vector3.zero; if (hit) s_hitEye = s_before; }
			x.looked = true; x.part = part; s_shots[n] = x;
			Entrypoint.Log("caution replay: " + (slow ? "slow motion" : (x.to - x.from).ToString("0.0") + " s") + ", car " + who + (wild >= 0 ? " (moves the most, " + most.ToString("0.0") + ")" : "") + " from " + which + " [" + took.ElapsedMilliseconds + " ms]");
		}
		private static bool Moved(int car, float a, float b) { for (int k = Math.Max(Math.Max(1, s_n - CAP + 1), (int)(a * HZ)); k < (int)(b * HZ) && k < s_n; k++) if ((P(car, k) - P(car, k - 1)).sqrMagnitude > 25f) return true; return false; }

		// above = when no camera sees it: from above, else from behind the car
		private static Shot Look(float a, float b, float mid, float speed, Vector3 other, bool above, int who, out string which)
		{
			Shot x = new Shot { from = a, to = b, speed = speed, who = who }; Vector3 eye; s_who = who;
			bool found = Eye(a, b, mid, other, out eye, out which);
			x.tv = found || above; x.high = !found; x.eye = eye; x.ride = found && s_ride; x.beside = s_beside; s_ride = false;
			if (!found && !above) which = "behind the car, not " + which;
			return x;
		}

		// where the second look comes from: a TV camera of the track that sees it all, else a place beside the track, the inside first, else a camera that rides along beside the car.
		// 2026-12-27, first race with it (Auto Club, 170 mph): 3 s are 230 m there, and everything over 110 m away was refused: now up to 260 m, with the zoom
		private static int s_far, s_low, s_shut; private static string s_wall;
		private static bool Eye(float a, float b, float middle, Vector3 other, out Vector3 eye, out string which)
		{
			eye = Vector3.zero; float best = float.MaxValue; int tv = 0; s_far = s_low = s_shut = 0; s_wall = ""; s_ride = false; which = "";
			Vector3[] see = new Vector3[9]; for (int i = 0; i < see.Length; i++) see[i] = At(s_who, Mathf.Lerp(a, b, i / (see.Length - 1f))) + Vector3.up * 0.9f;
			Vector3 at = At(s_who, middle);
			foreach (MGITVCamera c in s_tvs)
			{
				if (c == null) continue;
				tv++; Vector3 e = c.transform.position; if (!Clear(e, see, 12f)) continue;
				float d = (e - at).magnitude, bad = Math.Abs(d - 45f) + (other != Vector3.zero && (e - other).sqrMagnitude < 36f ? 80f : 0f); if (bad < best) { best = bad; eye = e; which = "TV camera " + c.name + ", " + d.ToString("0") + " m away"; }
			}
			if (best < float.MaxValue) return true;
			string not = " (" + tv + " TV cameras: " + s_far + " too far or too near, " + s_low + " too low, " + s_shut + " with something in the way" + (s_wall == "" ? "" : ": " + s_wall) + ")";
			Vector3 field = Vector3.zero, way = at - At(s_who, Math.Max(a, middle - 0.7f)); way.y = 0f; if (way.sqrMagnitude < 1f) way = Turn(s_who, middle) * Vector3.forward;
			way.y = 0f; way.Normalize(); for (int i = 0; i < s_cars; i++) field += At(i, middle) / s_cars;
			Vector3 side = Vector3.Cross(Vector3.up, way); if (Vector3.Dot(field - at, side) < 0f) side = -side;
			s_far = s_low = s_shut = 0; s_wall = "";
			for (int n = 0; n < 48; n++)
			{
				Vector3 e = at + side * (new[] { 24f, 16f, 11f, 34f }[n / 6 % 4] * (n < 24 ? 1f : -1f)) + way * new[] { 25f, 45f, 8f }[n % 3] + Vector3.up * (n % 6 < 3 ? 4f : 8f);
				if (other != Vector3.zero && (e - other).sqrMagnitude < 36f) continue;
				if (!Clear(e, see, 7f) || !Ground(e)) continue;
				eye = e; which = "beside the track, " + (n < 24 ? "inside" : "outside") + ", " + (e - at).magnitude.ToString("0") + " m away" + not; return true;
			}
			not += ", no place beside it (" + s_far + " / " + s_low + " / " + s_shut + (s_wall == "" ? "" : ", " + s_wall) + ")";
			for (int n = 0; n < 8; n++)
			{
				Vector3 o = side * (n % 4 < 2 ? 10f : 7f) * (n < 4 ? 1f : -1f) + way * 5f + Vector3.up * (n % 2 == 0 ? 2.6f : 4.5f); bool ok = true;
				foreach (Vector3 p in see) if (!Open(p, p + o) || !Ground(p + o)) { ok = false; break; }
				if (!ok) continue;
				s_ride = true; s_beside = o; which = "riding along, " + (n < 4 ? "inside" : "outside") + not; return true;
			}
			which = "above" + not; return false;
		}

		private static bool Ground(Vector3 e) { RaycastHit h; if (Physics.Raycast(e + Vector3.up * 20f, Vector3.down, out h, 19.5f, -1, QueryTriggerInteraction.Ignore) && h.rigidbody == null) return false; return Physics.Raycast(e, Vector3.down, out h, 25f, -1, QueryTriggerInteraction.Ignore); }
		private static bool Open(Vector3 car, Vector3 eye)
		{
			Vector3 d = eye - car;
			foreach (RaycastHit h in Physics.RaycastAll(car, d.normalized, Math.Max(0.1f, d.magnitude - 0.5f), -1, QueryTriggerInteraction.Ignore)) if (h.rigidbody == null) { s_wall = h.collider.name; return false; }      // cars do not count: they stand elsewhere now
			return true;
		}
		// the hit itself has to be in the open; of the way there and after it one ninth may be hidden
		private static bool Clear(Vector3 eye, Vector3[] see, float min)
		{
			foreach (Vector3 p in see) { float d = (p - eye).magnitude; if (d > 260f || d < min) { s_far++; return false; } if (eye.y < p.y + 0.5f) { s_low++; return false; } }
			int shut = 0; for (int i = 0; i < see.Length; i++) if (!Open(see[i], eye) && (++shut > 1 || (i > 1 && i < 6))) { s_shut++; return false; }
			return true;
		}

		// ------------------------------------------------------------------ the skip to the restart: held back while the replay runs
		private static bool BeforeSkip(object __instance, ref bool __result)
		{
			if ((ChooseCone.Holds(__instance) || !Held(__instance)) && !ChooseCone.Step(__instance, __instance is FinishStep ? -1 : (int)f_pc.GetValue(__instance))) return true;      // after the replay the choose screen
			f_current.SetValue(__instance, null); __result = true; return false;
		}
		// true = the game's step waits, the replay runs (or the race until the first card covers it)
		private static bool Held(object step)
		{
			if (ReferenceEquals(s_step, step) && s_phase == Phase.Done) { s_phase = Phase.None; return false; }
			if (s_phase == Phase.None)
			{
				if (s_set == 0 || s_errors > 2 || ReferenceEquals(s_step, step)) return false;
				try
				{
					if (!(step is FinishStep) && (int)f_pc.GetValue(step) != 0) return false;
					if (s_early && !ReplayCard.Full(false))
					{
						if (Time.unscaledTime - s_earlyAt < 4.5f) return true;                      // the race runs on until the card covers it
						Entrypoint.Log("caution replay: the card did not come up in time, not shown"); EndEarly(); ReplayCard.Remove(); return false;
					}
					if (!Begin()) { if (s_early) { EndEarly(); ReplayCard.Remove(); } return false; }
					s_step = step;
				}
				catch (Exception ex) { Fail("start", ex); s_phase = Phase.None; return false; }
			}
			else if (!ReferenceEquals(s_step, step)) { Close("another skip"); s_phase = Phase.None; return false; }
			s_beat = Time.frameCount;
			try { Run(); } catch (Exception ex) { Fail("running", ex); }
			return true;
		}

		private static bool Possible()
		{
			MGIPhysXProvider px = MGIPhysXProvider.GetGlobal(); MGIPauseController pause = MGIPauseController.TryGlobal(); RaceCameras.RaceCameraPackage cams = RaceCameras.RaceCameraPackage.Instance;
			if (MGIOptionsHub.IsMultiplayer() || px == null || !ReferenceEquals(px, s_px) || s_mark < 0 || s_n < HZ || pause == null || pause.IsPaused()) return false;
			if (cams == null || (int)cams.GetMode() == 1 || cams.IsUsingOverride(0) || cams.GetCamera(0) == null) { Entrypoint.Log("caution replay: the camera is in use, not shown"); return false; }
			return true;
		}

		private static bool Begin()
		{
			if (!Possible() || (!s_early && !Choose() && !Only())) return false;
			RaceCameras.RaceCameraPackage cams = RaceCameras.RaceCameraPackage.Instance; ReplayCard.Wait = true;
			s_began = Time.unscaledTime; s_paused = s_moved = s_held = s_override = s_noExtras = s_skipCard = false; s_skipAt = -1f; s_pitAsked = false; s_phase = Phase.Warm;
			s_cam = new GameObject("H5ReplayCamera").transform; s_dir = Vector3.zero; if (!s_only) { Begin(0); Aim(0f); } else { Transform eye = cams.GetCamera(0).transform; s_cam.SetPositionAndRotation(eye.position, eye.rotation); } ReplayCard.Show(0.25f);
			s_fov = cams.GetCamera(0).fieldOfView;
			s_override = true; cams.BeginOverrideParentTransform(0, s_cam);                       // the race runs on for a moment: the change of camera needs the engine
			return true;
		}

		// another clip and not only another camera: the card comes between them (tester 2026-12-27)
		private static bool Break(int shot) { return shot > 0 && (s_shots[shot].part != s_shots[shot - 1].part || Math.Abs(s_shots[shot].from - s_shots[shot - 1].to) > 0.05f); }

		private static void Begin(int shot)
		{
			bool rode = s_ride, high = s_high, other = s_shots[shot].part != s_part; if (other) Use(s_shots[shot].part); Look(shot);
			Shot x = s_shots[shot]; bool on = shot > 0 && !other && Math.Abs(s_time - x.from) < 0.05f, same = on && x.tv && !x.high && !x.ride && s_shots[shot - 1].tv && !rode && !high && s_shots[shot - 1].who == x.who && (x.eye - s_eye).sqrMagnitude < 1f;
			s_shot = shot; s_shotBegan = Time.unscaledTime; s_eye = x.eye; s_high = x.high; s_ride = x.ride; s_beside = x.beside; s_who = x.who;
			if (same) return;                                                                          // that camera simply keeps on it
			s_dir = Vector3.zero; s_zoom = 0f; if (!on) s_time = x.from; if (x.board && s_phase == Phase.Play) Mount(x.who, x.view); else Unmount();
			if (on) ReplayEngines.Cut(); else { ReplayEngines.Stop(); s_time = x.from; s_smoked = s_n; s_heard = s_time; }
			if (s_slow != null) { s_slow.enabled = x.speed < 1f || x.board; s_slow.text = x.board ? "ON BOARD  " + RivalTags.NameOf(x.who) : "SLOW MOTION"; }
			if (s_phase != Phase.Play) return;
			if (!on) ClearSmoke();
			try { MGI.Types.MonoLazySingleton<MGI.AtTrackEffects>.Instance.ResetTemporalEffects(0); } catch (Exception) { }      // no smear of the last picture
		}

		private static void Run()
		{
			float now = Time.unscaledTime; MGIPauseController pause = MGIPauseController.TryGlobal();
			if (s_phase == Phase.Warm)
			{
				if (pause == null) { Close("the race is gone"); return; }
				if (now - s_began > WARM + 0.3f && !s_paused) { s_paused = true; pause.Pause(); }
				if (s_paused && pause.IsPaused() && now - s_began > 1.1f && Pressed()) Close("skipped before it began");
				else if (s_paused && pause.IsPaused() && now - s_began > (s_early ? WARM + 0.4f : 1.1f) && (ReplayCard.Full(true) || now - s_began > 10f))
				{
					if (s_only)
					{
						Hold(); HideScreens(); s_phase = Phase.Play; EndEarly(); s_playBegan = now; try { Effects(1f); } catch (Exception ex) { Entrypoint.Log("caution replay: volume: " + ex.Message); }
						if (!ToPits()) Close("no pit stop to show"); return;
					}
					Hold(); HideScreens(); Sign(); Sounds(); try { LayMarks(); } catch (Exception ex) { Entrypoint.Log("caution replay: tire marks: " + ex); LiftMarks(); } s_phase = Phase.Play; EndEarly(); try { Effects(1f); } catch (Exception ex) { Entrypoint.Log("caution replay: volume: " + ex.Message); } s_playBegan = now; Begin(0);
				}
				else if (now - s_began > 3f && !(s_paused && pause.IsPaused())) Close("the race did not pause");
			}
			else if (s_phase == Phase.Play)
			{
				if (s_skipAt > 0f)
				{
					if (!s_skipCard && !ReplayCard.Opening) { s_skipCard = true; ReplayCard.Show(0.25f); }      // tester 2026-12-27
					if (s_skipCard && ReplayCard.Full(true) && ToPits()) return;
					if ((s_skipCard && ReplayCard.Over) || now - s_skipAt > 6f) Close("skipped after " + (s_skipAt - s_playBegan).ToString("0.0") + " s");
				}
				else if (s_time >= s_shots[s_shot].to && s_shot + 1 >= s_shots.Count && ReplayCard.Full(true) && ToPits()) return;
				else if (s_time >= s_shots[s_shot].to && s_shot + 1 >= s_shots.Count && ReplayCard.Over) Close("shown to the end");
				else if (now - s_playBegan > 0.5f && Pressed()) s_skipAt = now;
				else if (now - s_playBegan > LIMIT) Close("took too long");
			}
			else if (s_phase == Phase.Pit) Crew(now);
			else if (s_phase == Phase.End && ((pause != null && !pause.IsPaused() && now - s_endBegan > 0.1f) || now - s_endBegan > 2f)) s_phase = Phase.Done;
		}

		private static bool Pressed()
		{
			if (Input.anyKeyDown) return true;
			try { MGI.Input.IPlayerControls c = MGI.InputSys.Global().GetPlayerControls(0); return c.ButtonHit(MGI.Input.GameDigitalControlType.UI_ACCEPT) || c.ButtonHit(MGI.Input.GameDigitalControlType.UI_CANCEL); }
			catch (Exception) { return false; }
		}

		// ------------------------------------------------------------------ drawing
		private static void Hold()
		{
			for (int i = 0; i < s_cars; i++)
			{
				GameObject g = s_px.GetCarGameObject(i); Rigidbody b = s_px.GetRigidBody(i);
				s_xf[i] = g == null ? null : g.transform; s_rb[i] = b;
				if (g != null) { s_tp[i] = g.transform.position; s_tq[i] = g.transform.rotation; }
				if (b != null) { s_rp[i] = b.position; s_rq[i] = b.rotation; }
			}
			s_held = true; s_moved = false;
		}

		private static void PutBack()
		{
			if (!s_held || !s_moved) return;
			s_moved = false; Exception bad = null;
			for (int i = 0; i < s_cars; i++)
				try
				{
					if (s_xf[i] != null) s_xf[i].SetPositionAndRotation(s_tp[i], s_tq[i]);
					if (s_rb[i] != null) { s_rb[i].position = s_rp[i]; s_rb[i].rotation = s_rq[i]; }
				}
				catch (Exception ex) { bad = ex; }                                                  // the others still go back
			if (bad != null) throw bad;
		}

		// after the game has put the cars in place for this picture, before it does the wheels
		private static void AfterPlace(MGIPhysXProvider __instance)
		{
			DirtGone.Picture(__instance, s_phase == Phase.Play);
			if (s_phase == Phase.None || s_phase == Phase.Done) return;
			try
			{
				if (!ReferenceEquals(s_px, __instance)) { Close("another session"); s_phase = Phase.None; return; }
				if (Time.frameCount - s_beat > 20) { Close("the caution screens are gone"); s_phase = Phase.None; return; }
				if (s_phase == Phase.Pit) { Traffic(__instance); return; }
				if (s_phase != Phase.Play) return;
				float dt = Math.Min(0.1f, Time.unscaledDeltaTime); Scroll(dt);
				if (s_skipAt <= 0f && s_time >= s_shots[s_shot].to && s_shot + 1 < s_shots.Count && (!Break(s_shot + 1) || ReplayCard.Full(true))) Begin(s_shot + 1);
				Shot shot = s_shots[s_shot]; bool begun = (s_shot > 0 && !Break(s_shot)) || s_time > shot.from + 0.5f * shot.speed;                // once it runs it runs on, also under the last card
				float since = Time.unscaledTime - s_shotBegan, step = (begun || (since > 0.3f && !ReplayCard.Covering)) ? dt * shot.speed : 0f;
				float was = s_time; s_time = Math.Min(shot.to, s_time + step);
				if (s_skipAt > 0f) { }                                                                // Run has the card
				else if (begun && (s_shot + 1 == s_shots.Count || Break(s_shot + 1)) && s_time >= shot.to - ReplayCard.Lead * shot.speed) ReplayCard.Show(0.2f); else if (since > 0.15f) ReplayCard.Hide(0.25f);      // the card: over the start, the end and between two clips, not over the cuts
				s_moved = true;
				for (int i = 0; i < s_cars; i++) if (s_xf[i] != null) s_xf[i].SetPositionAndRotation(At(i, s_time), Turn(i, s_time));
				if (!s_noLooks) try { ShowLooks(); } catch (Exception ex) { s_noLooks = true; Entrypoint.Log("caution replay: damage not shown: " + ex); }
				Aim(dt); try { DrawMarks(); } catch (Exception ex) { Entrypoint.Log("caution replay: tire marks not drawn: " + ex); LiftMarks(); }
				if (!s_noExtras) try { Wheels(__instance); Smoke(__instance, step); Crashes(shot.speed); Engines(shot.speed, dt, s_time - was); } catch (Exception ex) { s_noExtras = true; Entrypoint.Log("caution replay: wheels, smoke and sounds off: " + ex); }
				RaceCameras.RaceCameraPackage cams = RaceCameras.RaceCameraPackage.Instance; Camera c = cams == null ? null : cams.GetCamera(0);
				if (c != null) c.fieldOfView = s_zoom > 0f ? s_zoom : 50f;
			}
			catch (Exception ex) { Fail("drawing", ex); }
		}

		// the game puts the wheels where these packets say, right after this; they are made anew for every picture, so nothing is left behind
		private static void Wheels(MGIPhysXProvider px)
		{
			List<StateInterpolator<LCarPacket>> all = f_inter == null ? null : f_inter.GetValue(px) as List<StateInterpolator<LCarPacket>>; if (all == null) return;
			int k = Mathf.Clamp(Mathf.RoundToInt(s_time * HZ), Math.Max(0, s_n - CAP), s_n - 1);
			for (int i = 0; i < s_cars && i < all.Count; i++)
			{
				LCarPacket p = all[i].InterpolatedState; if (p == null || ReferenceEquals(p, all[i].CurrentState)) continue;
				int w = ((k % CAP) * MAX + i) * 4; p.wheel_lf.f.q = s_wq[w]; p.wheel_rf.f.q = s_wq[w + 1]; p.wheel_lr.f.q = s_wq[w + 2]; p.wheel_rr.f.q = s_wq[w + 3];
			}
		}

		private static MGITireSmokeController SmokeOf(MGIPhysXProvider px) { return f_smoke == null || px == null ? null : f_smoke.GetValue(px) as MGITireSmokeController; }
		private static void ClearSmoke() { MGITireSmokeController c = SmokeOf(s_px); if (c != null && c.m_big_smoke != null) { c.m_big_smoke.Clear(true); c.m_big_smoke.Pause(); } }
		private static void Smoke(MGIPhysXProvider px, float step)
		{
			MGITireSmokeController c = SmokeOf(px); if (c == null || c.m_big_smoke == null || step <= 0f) return;
			int to = Math.Min(s_n - 1, (int)(s_time * HZ)); if (s_smoked >= s_n) s_smoked = to - 1;
			for (int k = Math.Max(s_smoked + 1, to - 6); k <= to; k++)
				for (int i = 0; i < s_cars; i++)
				{
					int on = s_ws[(k % CAP) * MAX + i] & 15; if (on == 0) continue;
					float t = k / (float)HZ; Vector3 at = At(i, t), v = (at - At(i, t - 0.05f)) * 20f; if (v.sqrMagnitude > 16900f) continue; Quaternion q = Turn(i, t);
					for (int w = 0; w < 4; w++) if ((on & 1 << w) != 0) c.MakeTireSmoke(at + q * new Vector3((w & 1) == 0 ? -0.8f : 0.8f, 0.1f, w < 2 ? 1.4f : -1.4f), v, i, w, false);
				}
			s_smoked = Math.Max(s_smoked, to);
			c.m_big_smoke.Simulate(step, true, false, false);                                         // the race is paused, so nobody else moves it
		}

		private static void Sounds() { TirePop.HitsReady(); ReplayEngines.Ready(); }
		private static readonly Func<int, Vector3> s_where = delegate(int i) { return At(i, s_time); };
		private static readonly Func<int, float> s_turns = delegate(int i) { return s_turn[Step() * MAX + i]; }, s_pedal = delegate(int i) { return s_gas[Step() * MAX + i]; };
		private static readonly Func<int, Vector3> s_way = delegate(int i) { Vector3 v = (At(i, s_time + 0.05f) - At(i, s_time - 0.05f)) * 10f; return v.sqrMagnitude > 16900f ? Vector3.zero : v; };
		// how much its tires scream, 0..1, below zero on dirt: sideways, or smoking as the game sees it
		private static readonly Func<int, float> s_slide = delegate(int i)
		{
			int on = s_ws[Step() * MAX + i]; Vector3 v = s_way(i), nose = Turn(i, s_time) * Vector3.forward; v.y = nose.y = 0f; if (v.magnitude < 5f) return 0f;
			float side = Mathf.Clamp01((Mathf.Min(Vector3.Angle(nose, v), 90f) - 7f) / 22f); if ((on & 15) != 0) side = Math.Max(side, 0.55f);
			side *= Mathf.Clamp01(v.magnitude / 18f); return (on & 16) != 0 ? -side : side;
		};
		private static int Step() { return Mathf.Clamp(Mathf.RoundToInt(s_time * HZ), Math.Max(0, s_n - CAP), s_n - 1) % CAP; }
		private static void Engines(float speed, float dt, float moved)
		{
			bool still = s_shots[s_shot].tv && !s_high && !s_ride;
			ReplayEngines.Play(s_cam, s_cars, s_where, s_way, s_turns, s_pedal, s_slide, still, s_zoom > 0f ? s_zoom : 50f, speed, dt, moved);
		}
		private static void Crashes(float speed)
		{
			float from = s_heard; s_heard = s_time; if (s_time <= from) return;
			Hit loud = new Hit(); foreach (Hit h in s_hits) { float t = h.k / (float)HZ; if (t > from && t <= s_time && h.f > loud.f && h.i < s_cars) loud = h; }
			if (loud.f <= 0f) return;
			Camera c = RaceCameras.RaceCameraPackage.Instance == null ? null : RaceCameras.RaceCameraPackage.Instance.GetCamera(0);
			float far = c == null ? 20f : (c.transform.position - At(loud.i, s_time)).magnitude; if (s_zoom > 0f) far = Math.Min(far, 40f);      // a zoomed picture is a near one
			TirePop.Hit(Mathf.Clamp01(loud.f / FULL), far, speed < 1f ? 0.6f : 1f);
		}

		// behind and above the car, along the way it travels and not along its nose: a spinning car turns in the picture
		private static void Aim(float dt)
		{
			if (s_shots[s_shot].board)
			{
				if (Ride(dt)) return;
				Quaternion t = Turn(s_who, s_time);
				if ((t * Vector3.up).y > 0.45f)                                                      // on its wheels; when it goes over: from behind
				{
					s_seat = s_zoom <= 0f ? t : Quaternion.Slerp(s_seat, t, 1f - Mathf.Exp(-18f * dt)); s_zoom = 62f;
					s_cam.SetPositionAndRotation(At(s_who, s_time) + t * new Vector3(0f, 1.8f, -1.5f), s_seat * Quaternion.Euler(7f, 0f, 0f)); return;
				}
				s_zoom = 0f;
			}
			if (s_shots[s_shot].tv && !s_high)
			{
				Vector3 see = At(s_who, s_time); if (s_other >= 0 && s_who == s_car) { Vector3 o = At(s_other, s_time) - see; see += o * 0.5f * Mathf.Clamp01((16f - o.magnitude) / 8f); }      // both cars while they are together
				if (s_ride) s_eye = At(s_who, s_time) + Vector3.up * 0.9f + s_beside;
				see += Vector3.up * 0.6f; bool cut = s_zoom <= 0f; s_look = cut ? see : Vector3.Lerp(s_look, see, 1f - Mathf.Exp(-12f * dt));
				float want = Mathf.Clamp(2f * Mathf.Atan(5f / Math.Max(1f, (s_look - s_eye).magnitude)) * Mathf.Rad2Deg, 3f, 55f); s_zoom = cut ? want : Mathf.Lerp(s_zoom, want, 1f - Mathf.Exp(-4f * dt));
				s_cam.SetPositionAndRotation(s_eye, Quaternion.LookRotation(s_look - s_eye, Vector3.up)); return;
			}
			bool over = s_shots[s_shot].tv;
			Vector3 at = At(s_who, s_time), way = At(s_who, s_time + 0.5f) - At(s_who, s_time - 0.5f);
			if (way.sqrMagnitude > 4f && way.sqrMagnitude < 16900f) { way.Normalize(); s_dir = s_dir == Vector3.zero ? way : Vector3.Slerp(s_dir, way, 1f - Mathf.Exp(-3f * dt)); }
			if (s_dir == Vector3.zero) s_dir = Turn(s_who, s_time) * Vector3.forward;
			Vector3 eye = at - s_dir * (over ? 9f : 12f) + Vector3.up * (over ? 10f : 4.5f);
			s_cam.SetPositionAndRotation(eye, Quaternion.LookRotation(at + Vector3.up * 0.8f - eye, Vector3.up));
		}

		private static void HideScreens()
		{
			foreach (Canvas c in UnityEngine.Object.FindObjectsOfType<Canvas>())
				if (c != ReplayCard.Own && c.isRootCanvas && c.enabled && c.renderMode != RenderMode.WorldSpace) { c.enabled = false; s_hidden.Add(c); }      // the race screens and the black fade
		}

		private static void Sign()
		{
			s_sign = new GameObject("H5ReplaySign"); Canvas v = s_sign.AddComponent<Canvas>(); v.renderMode = RenderMode.ScreenSpaceOverlay; v.sortingOrder = 5000;
			CanvasScaler sc = s_sign.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920f, 1080f); sc.matchWidthOrHeight = 1f;
			Image back = Back(new Vector2(0f, 1f), new Vector2(56f, -46f), new Vector2(300f, 128f)), skip = Back(new Vector2(1f, 0f), new Vector2(-56f, 48f), new Vector2(460f, 60f));
			Text(s_fin ? "FINISH" : s_parts.Count > 0 ? "LAST LAP" : "REPLAY", new Vector2(0f, 1f), new Vector2(80f, -60f), 54f, TextAlignmentOptions.TopLeft);
			s_slow = Text("SLOW MOTION", new Vector2(1f, 1f), new Vector2(-80f, -60f), 32f, TextAlignmentOptions.TopRight); s_slow.enabled = false;
			TextMeshProUGUI who = Text(s_fin ? "WINNER  " + RivalTags.NameOf(s_car) : RivalTags.NameOf(s_car) + (s_tire ? "  -  TIRE FAILURE" : s_other >= 0 ? "  -  CONTACT WITH " + RivalTags.NameOf(s_other) : ""), new Vector2(0f, 1f), new Vector2(80f, -122f), 32f, TextAlignmentOptions.TopLeft);
			back.rectTransform.sizeDelta = new Vector2(Mathf.Clamp(who.GetPreferredValues().x, 200f, 900f) + 48f, 128f);
			TextMeshProUGUI any = Text("PRESS ANY BUTTON TO SKIP", new Vector2(1f, 0f), new Vector2(-80f, 60f), 28f, TextAlignmentOptions.BottomRight); skip.rectTransform.sizeDelta = new Vector2(Mathf.Clamp(any.GetPreferredValues().x, 200f, 900f) + 48f, 60f);
			try { List_(); } catch (Exception ex) { Entrypoint.Log("caution replay: box of the cars: " + ex.Message); }
		}

		private static Image Back(Vector2 corner, Vector2 at, Vector2 size)
		{
			GameObject g = new GameObject("back", typeof(RectTransform)); g.transform.SetParent(s_sign.transform, false);
			RectTransform r = g.GetComponent<RectTransform>(); r.anchorMin = r.anchorMax = r.pivot = corner; r.anchoredPosition = at; r.sizeDelta = size;
			Image i = g.AddComponent<Image>(); i.color = new Color(0f, 0f, 0f, 0.45f); i.raycastTarget = false; return i;
		}

		private static TextMeshProUGUI Text(string what, Vector2 corner, Vector2 at, float size, TextAlignmentOptions align)
		{
			GameObject g = new GameObject("text", typeof(RectTransform)); g.transform.SetParent(s_sign.transform, false);
			RectTransform r = g.GetComponent<RectTransform>(); r.anchorMin = r.anchorMax = r.pivot = corner; r.anchoredPosition = at; r.sizeDelta = new Vector2(900f, 70f);
			TextMeshProUGUI t = g.AddComponent<TextMeshProUGUI>(); if (PitLimitLabel.Font != null) t.font = PitLimitLabel.Font;
			t.fontSize = size; t.enableWordWrapping = false; t.alignment = align; t.color = Color.white; t.raycastTarget = false; t.text = what; return t;
		}

		// everything as it was; each part on its own, so that one that fails does not stop the others
		private static void Close(string why)
		{
			if (s_phase == Phase.None || s_phase == Phase.Done || s_phase == Phase.End) return;
			EndEarly(); string bad = ""; try { ReplayEngines.Stop(); } catch (Exception ex) { bad += " engines: " + ex.Message; } bool played = s_phase == Phase.Play || s_phase == Phase.Pit;
			s_phase = Phase.End; s_endBegan = Time.unscaledTime;
			try { Unmount(); } catch (Exception ex) { bad += " on board: " + ex.Message; }
			try { PutBack(); } catch (Exception ex) { bad += " cars: " + ex.Message; }
			try { RealLooks(); } catch (Exception ex) { bad += " damage: " + ex.Message; }
			s_held = false;
			try { if (s_paused) MGIPauseController.TryGlobal().Unpause(); } catch (Exception ex) { bad += " pause: " + ex.Message; }
			s_paused = false; s_mark = -1;
			foreach (Canvas c in s_hidden) try { if (c != null) c.enabled = true; } catch (Exception ex) { bad += " screen: " + ex.Message; }
			s_hidden.Clear();
			try { ClearSmoke(); } catch (Exception ex) { bad += " smoke: " + ex.Message; }
			if (played) try { Effects(why.StartsWith("shown") || why.StartsWith("skipped") ? s_effects : 1f); } catch (Exception ex) { bad += " volume: " + ex.Message; }
			
			if ((played || why.StartsWith("skipped")) && ReplayCard.Own != null && !ReplayCard.Quick && (why.StartsWith("shown") || why.StartsWith("skipped"))) { ReplayCard.Show(0f); ReplayCard.HideBy(4f); } else ReplayCard.Remove();      // stays until the game's own fade opens again
			s_slow = null;
			if (s_sign != null) UnityEngine.Object.Destroy(s_sign);
			s_sign = null;
			try
			{
				RaceCameras.RaceCameraPackage cams = s_override ? RaceCameras.RaceCameraPackage.Instance : null;
				if (cams != null)
				{
					Camera c = cams.GetCamera(0); if (c != null) c.fieldOfView = s_fov;
					cams.EndOverrideParentTransform(0);
					if (s_cam != null) for (int i = s_cam.childCount - 1; i >= 0; i--) s_cam.GetChild(i).SetParent(cams.transform, false);      // never lose a camera with ours
				}
			}
			catch (Exception ex) { bad += " camera: " + ex.Message; }
			s_override = false;
			if (s_cam != null) { s_cam.SetParent(null, false); UnityEngine.Object.Destroy(s_cam.gameObject); }
			CrewSounds.Stop(); s_cam = null; if (s_crew != null) UnityEngine.Object.Destroy(s_crew); s_crew = null; s_people = null;
			Entrypoint.Log("caution replay: closed, " + why + (bad == "" ? "" : "; NOT put back:" + bad));
		}
	}
}
