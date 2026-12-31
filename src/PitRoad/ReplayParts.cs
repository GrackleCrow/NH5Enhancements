// More for the Caution Replay (2026-12-27, tester).
// The finish: the game's race screens go from the last lap to "RacePostRace", whose first update puts up the Finish Position panel. That update waits here until the car that won is over the line by a few seconds; then the game's own fade
// (FadeTransitionOverlay) runs with our step as its action, as it does with the skip under caution, and leads back to the same screen. A race that ends under yellow shows its wreck there instead.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MGI;
using PhysType;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace H5PitRoad
{
	internal static partial class CautionReplay
	{
		private const int AFTER = 20; private const float ENOUGH = 3.2f;                              // s recorded after the winner; s waited for before the replay
		private static int s_finish = -1, s_winner = -1, s_second = -1, s_finState; private static bool s_lastLap, s_fin, s_skipCard; private static float s_finAsked, s_finOver, s_skipAt = -1f; private static Quaternion s_seat;      // step in which the winner crossed; 0 nothing yet, 1 waiting, 2 fade and replay, 3 over
		private static FinishStep s_finStep; private static FieldInfo f_lib, f_vis; private static MethodInfo m_screen, m_visual; private static ConstructorInfo m_fade;
		private static readonly List<int> s_in = new List<int>(), s_followed = new List<int>();        // who was involved, in the order it reached them; who a camera has had
		private static readonly LCarStats s_lineStats = new LCarStats();

		private static void NewRace() { s_finish = s_winner = s_second = -1; s_finState = 0; s_lastLap = false; s_lastLapAt = 0; }

		private static void InstallFinish(Harmony h)
		{
			Type at = null; foreach (Type t in typeof(OverlayFactory).GetNestedTypes(BindingFlags.NonPublic | BindingFlags.Public)) if (t.Name.StartsWith("<add_racemode_postraces>", StringComparison.Ordinal)) at = t;
			MethodInfo first = at == null ? null : AccessTools.Method(at, "<>m__0"); f_lib = at == null ? null : AccessTools.Field(at, "l"); f_vis = at == null ? null : AccessTools.Field(at, "vl");
			m_screen = f_lib == null ? null : AccessTools.Method(f_lib.FieldType, "get_Item", new[] { typeof(string) }); m_visual = f_vis == null ? null : AccessTools.Method(f_vis.FieldType, "get_Item", new[] { typeof(string) });
			ConstructorInfo[] make = typeof(Overlay.FadeTransitionOverlay).GetConstructors(); m_fade = make.Length == 1 && make[0].GetParameters().Length == 4 ? make[0] : null;
			if (first == null || m_screen == null || m_visual == null || m_fade == null) { Entrypoint.Log("finish replay: the game's code is not as expected, off"); return; }
			h.Patch(first, new HarmonyMethod(typeof(CautionReplay), "BeforeResults"));
		}

		// after every recorded step of a green race: has the leader crossed the line
		private static void Line(MGIGameMaster gm)
		{
			if (s_set != 1 || (!s_lastLap && s_n % 30 != 0) || PhysDLL.GetRaceMode() != RaceMode.RM_RACE || gm.IsContestTimeLimited()) return;
			int laps = gm.GetNumLaps(); LPlaceList p; PhysDLL.LMPhysicsGetPlaceList(out p); if (laps < 1 || p.car_by_place == null || p.cnt < 1) return;
			int lead = p.car_by_place[0]; if (lead < 0 || lead >= s_cars) return;
			PhysDLL.LMPhysicsGetCarStats(s_lineStats, lead); bool was = s_lastLap; s_lastLap = s_lineStats.cur_lap >= laps; if (!was && s_lastLap) s_lastLapAt = s_n - 1;
			if (!was || s_lineStats.cur_lap <= laps) return;                                           // seen on the last lap before: else the moment is not known
			s_finish = s_n - 1; s_winner = lead; s_second = p.cnt > 1 ? p.car_by_place[1] : -1;
			Entrypoint.Log("finish replay: car " + lead + " " + RivalTags.NameOf(lead) + " is over the line, " + Math.Min(s_n, CAP) / HZ + " s recorded");
		}

		// false = the results wait
		private static bool BeforeResults(object __instance, ref Overlay.IOverlay __result)
		{
			try
			{
				float now = Time.unscaledTime;
				if (s_finState == 3) { if (ReplayCard.Blind && now - s_finOver > 0.35f) ReplayCard.Hide(0.4f); if (now - s_finOver < 0.7f && now >= s_finOver) { __result = null; return false; } return true; }      // the race is seen again for a moment
				if (s_finState == 2)
				{
					if (s_phase == Phase.None && s_finStep != null && !s_finStep.Over && now - s_finOver > 6f) { Entrypoint.Log("finish replay: the fade did not run it, not shown"); s_finStep.Over = true; EndEarly(); ReplayCard.Remove(); }
					if (s_finStep != null && !s_finStep.Over && now - s_finOver < LIMIT + 30f) { __result = null; return false; }
					s_finState = 3; s_finOver = now; __result = null; return false;
				}
				if (s_set != 1 || s_errors > 2 || s_phase != Phase.None || MGIOptionsHub.IsMultiplayer() || PhysDLL.GetRaceMode() != RaceMode.RM_RACE || !ReferenceEquals(MGIPhysXProvider.GetGlobal(), s_px) || (s_finish < 0 && s_mark < 0)) return true;
				if (s_finState == 0) { s_finState = 1; s_finAsked = now; }
				if (s_finish >= 0 && s_n - s_finish < ENOUGH * HZ && now - s_finAsked < ENOUGH + 1f) { __result = null; return false; }
				s_finState = 3; s_finOver = -99f;                                                      // whatever goes wrong from here on: the results come
				if (s_finish >= 0) s_mark = s_finish;
				EndEarly(); if (!Possible() || !(s_finish >= 0 ? ChooseFinish() : Choose())) return true;
				object lib = f_lib.GetValue(__instance), vis = f_vis.GetValue(__instance), screen = m_screen.Invoke(lib, new object[] { "RacePostRace" }), black = m_visual.Invoke(vis, new object[] { "fade" });
				if (screen == null || black == null) { Entrypoint.Log("finish replay: screens not found"); return true; }
				FinishStep step = new FinishStep(); Overlay.IOverlay fade = (Overlay.IOverlay)m_fade.Invoke(new object[] { screen, step, screen, black });
				s_finStep = step; s_finState = 2; s_finOver = now; Early(); __result = fade; return false;
			}
			catch (Exception ex) { s_finState = 3; s_finOver = -99f; Fail("the finish", ex); return true; }
		}

		// what the fade runs while it is black
		private sealed class FinishStep : IEnumerator
		{
			internal bool Over;
			public object Current { get { return null; } }
			public bool MoveNext() { if (Over) return false; if (Held(this)) return true; Over = true; return false; }
			public void Reset() { }
		}

		private static bool ChooseFinish()
		{
			s_in.Clear(); s_parts.Clear(); s_part = 0; s_tire = false; s_car = s_winner; s_other = -1; s_still = float.MaxValue; s_fin = true; s_only = false;
			float first = Math.Max(0, s_n - CAP) / (float)HZ + 0.6f, last = (s_n - 1) / (float)HZ; s_hitAt = s_finish / (float)HZ;
			if (s_car < 0 || s_car >= s_cars || s_hitAt < first + 1f || s_hitAt > last) { Entrypoint.Log("finish replay: nothing recorded"); return false; }
			s_from = Math.Max(first, s_hitAt - BEFORE); s_to = Math.Min(last, s_hitAt + 3f); if (s_to - s_from < 2f) return false;
			float gap = s_second >= 0 && s_second < s_cars ? (P(s_second, s_finish) - P(s_car, s_finish)).magnitude : 999f; if (gap < 25f) s_other = s_second;
			LPlaceList p; PhysDLL.LMPhysicsGetPlaceList(out p); s_in.Add(s_car); if (p.car_by_place != null) for (int i = 0; i < p.cnt && i < p.car_by_place.Length && s_in.Count < 5; i++) { int c = p.car_by_place[i]; if (c >= 0 && c < s_cars && c != s_car) s_in.Add(c); }
			Entrypoint.Log("finish replay: car " + s_car + " " + RivalTags.NameOf(s_car) + " wins, the second " + (gap < 999f ? gap.ToString("0") + " m behind" : "not known") + "; showing " + (s_to - s_from).ToString("0.0") + " s");
			Shots(first, last);
			int plain = s_shots.Count; if (s_wreck == 0) try { AddWreck(first, last); } catch (Exception ex) { Entrypoint.Log("finish replay: the wreck of the last lap: " + ex); s_shots.RemoveRange(plain, s_shots.Count - plain); if (s_parts.Count > 0) { Use(0); s_parts.Clear(); } }
			return true;
		}

		// ---- 2026-12-27 tester. The replay then has two parts, each with its own car, box and sign:
		// the finish, and after it the wreck with the same clips as under a caution. Seen in the recording only (Last Lap Cautions = Off: no yellow tells of it), so not further back than that goes (90 s).
		public static readonly string[] WreckLabels = { "On", "Off" }, WreckKeys = { "on", "off" }; private static int s_wreck;
		internal static int Wreck { get { return s_wreck; } }
		internal static void SetWreck(int v) { if (v < 0 || v >= WreckKeys.Length) return; s_wreck = v; PitRoad.Save(); }
		internal static void ReadWreck(string val) { s_wreck = Math.Max(0, Array.IndexOf(WreckKeys, val)); }

		private sealed class Part { internal int car, other; internal bool fin, tire; internal float hit, from, to, still; internal int[] cars, followed; }
		private static readonly List<Part> s_parts = new List<Part>(); private static int s_part, s_lastLapAt;      // empty = a replay of one part, as under a caution
		private static void Keep() { s_parts.Add(new Part { car = s_car, other = s_other, fin = s_fin, tire = s_tire, hit = s_hitAt, from = s_from, to = s_to, still = s_still, cars = s_in.ToArray(), followed = s_followed.ToArray() }); }
		private static void Use(int part)
		{
			Part p = s_parts[part]; s_part = part; s_car = p.car; s_other = p.other; s_fin = p.fin; s_tire = p.tire; s_hitAt = p.hit; s_from = p.from; s_to = p.to; s_still = p.still;
			s_in.Clear(); s_in.AddRange(p.cars); s_followed.Clear(); s_followed.AddRange(p.followed); s_before = s_hitEye = Vector3.zero;
			if (s_sign == null) return;
			s_sign.SetActive(false); UnityEngine.Object.Destroy(s_sign); s_sign = null; s_slow = null; Sign();      // behind the card that comes between two clips
		}

		private struct Slip { internal int car, at, size; }
		// the biggest wreck between two steps, false = none: the car it began with, the step, and the step in which the last one got into it
		private static bool Biggest(int from, int to, out Slip begin, out int until, out int wrecks, out int slid)
		{
			List<Slip> all = new List<Slip>(); begin = new Slip(); until = -1; wrecks = 0;
			for (int c = 0; c < s_cars; c++)
			{
				int at = -1, size = 0, quiet = 0;                                                      // a car can be in trouble twice: two seconds without = another time
				for (int k = from; k < to; k++)
				{
					if (Bad(c, k)) { if (at < 0) { at = k; size = 0; } size++; quiet = 0; }
					else if (at >= 0 && ++quiet > 2 * HZ) { if (size >= 15) all.Add(new Slip { car = c, at = at, size = size }); at = -1; }
				}
				if (at >= 0 && size >= 15) all.Add(new Slip { car = c, at = at, size = size });
			}
			all.Sort((a, b) => a.at != b.at ? a.at.CompareTo(b.at) : b.size.CompareTo(a.size));
			// those that follow each other within 3 s are one wreck; the biggest one is shown
			int most = 0; slid = all.Count;
			for (int i = 0; i < all.Count; )
			{
				int j = i, sum = 0; bool struck = false; do { sum += Math.Min(all[j].size, 2 * HZ); struck |= Struck(all[j].car, all[j].at); j++; } while (j < all.Count && all[j].at - all[j - 1].at <= 3 * HZ);
				if (struck) { wrecks++; if (sum > most) { most = sum; begin = all[i]; until = all[j - 1].at; } }      // cars that only slide, without a hard contact, are none
				i = j;
			}
			return wrecks > 0;
		}
		private static void AddWreck(float first, float last)
		{
			Sideways(); System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew(); Slip w; int until, wrecks, slid;
			bool any = Biggest(Math.Max((int)(first * HZ) + 12, (s_lastLapAt > s_finish ? 0 : s_lastLapAt) - 2 * HZ), (int)(last * HZ), out w, out until, out wrecks, out slid);
			Entrypoint.Log("finish replay: last lap: " + slid + " cars slid, " + wrecks + " wrecks [" + took.ElapsedMilliseconds + " ms]"); if (!any) return;
			Keep(); int had = s_shots.Count, start = w.at;
			s_fin = s_tire = false; s_car = w.car; int oldest = Math.Max(0, s_n - CAP) + HZ / 2, hit = Contact(start, oldest);
			s_hitAt = Mathf.Clamp((hit >= 0 ? hit : start) / (float)HZ, first, last); s_from = Math.Max(first, s_hitAt - BEFORE);
			s_to = Math.Min(last, Mathf.Clamp(until / (float)HZ + 4f, s_hitAt + 6f, s_hitAt + 15f));
			s_still = float.MaxValue; Involved(start, until);
			if (s_to - s_from < 2f) { Entrypoint.Log("finish replay: the wreck is too close to the end of the recording, not shown"); Use(0); s_parts.Clear(); return; }
			Entrypoint.Log("finish replay: and the wreck of the last lap: car " + s_car + " " + RivalTags.NameOf(s_car) + (s_tire ? ", tire failure" : s_other >= 0 ? ", contact with car " + s_other + " " + RivalTags.NameOf(s_other) : "") + ", " + ((s_finish - start) / (float)HZ).ToString("0.0") + " s before the finish; showing " + (s_to - s_from).ToString("0.0") + " s");
			Shots(first, last); for (int i = had; i < s_shots.Count; i++) { Shot x = s_shots[i]; x.part = 1; s_shots[i] = x; }
			Keep(); Use(0);
		}
		// sideways, or stopped by something, in this step
		private static bool Bad(int car, int k)
		{
			Vector3 now = P(car, k) - P(car, k - 6), old = P(car, k - 6) - P(car, k - 12); now.y = old.y = 0f; float v = now.magnitude * 10f, w = old.magnitude * 10f; if (v > 130f || w > 130f || w < 8f) return false;
			if (w - v > 6f) return true; if (v <= 8f) return false;
			Vector3 nose = s_q[(k % CAP) * MAX + car] * Vector3.forward; nose.y = 0f; return Vector3.Angle(nose, now) > s_side;
		}
		private static bool Struck(int car, int at) { foreach (Hit h in s_hits) if ((h.i == car || h.j == car) && h.f >= 4000f && h.k >= at - 2 * HZ && h.k <= at + 4 * HZ) return true; return false; }

		// ---- who was in it: the two it began with, then everybody near them who was turned around or stopped hard, and who was hit hard by one of these (WreckChain)
		private static void Involved(int at, int mark)
		{
			int oldest = Math.Max(0, s_n - CAP) + 12, begin = Math.Min(at, (int)(s_hitAt * HZ)), from = Math.Max(oldest, begin - HZ / 2), to = Math.Min(s_n, Math.Max(at, mark) + 7 * HZ);
			List<WreckChain.Ev> evs = new List<WreckChain.Ev>(); int slid = 0, plain = 0;
			for (int c = 0; c < s_cars; c++) { int n = evs.Count; Upsets(c, from, to, evs); if (evs.Count > n) slid++; if (s_side > 25f && Slides(c, from, to)) plain++; }
			foreach (Hit h in s_hits) if (h.k >= from && h.k < to && h.j >= 0 && h.f >= 4000f && h.i < s_cars && h.j < s_cars) evs.Add(new WreckChain.Ev { k = h.k, a = h.i, b = h.j });
			s_in.Clear(); s_in.AddRange(WreckChain.Who(s_cars, s_car, s_other, begin, WreckChain.Near(AiMistakes.Miles()), evs, (a, ka, b, kb) => (P(a, ka) - P(b, kb)).magnitude, (c, k) => k < oldest ? 99f : (P(c, k) - P(c, k - 6)).magnitude * 10f));
			string names = ""; foreach (int c in s_in) names += (names == "" ? "" : ", ") + c + " " + RivalTags.NameOf(c);
			Entrypoint.Log("caution replay: involved: " + names + " (" + s_in.Count + "; in these " + ((to - from) / (float)HZ).ToString("0") + " s " + slid + " of " + s_cars + " cars slid or were stopped somewhere" + (s_side > 25f ? ", " + plain + " were more than 25 degrees sideways" : "") + ")");
		}
		// from how many degrees on a car is sideways and not just in a corner: on dirt they drive through the corners at an angle
		private static float s_side = 25f;
		private static void Sideways() { s_side = AiMistakes.Dirt() ? 45f : 25f; }
		// the steps in which the car went sideways for a quarter of a second, or was stopped by something; the next one a second later at the earliest
		private static void Upsets(int car, int from, int to, List<WreckChain.Ev> evs)
		{
			int side = 0;
			for (int k = from; k < to; k += 3)
			{
				Vector3 now = P(car, k) - P(car, k - 6), old = P(car, k - 6) - P(car, k - 12); now.y = old.y = 0f; float v = now.magnitude * 10f, w = old.magnitude * 10f; if (v > 130f || w > 130f || w < 8f) { side = 0; continue; }
				bool hit = w - v > 6f;
				if (!hit) { side = v > 8f && Angle(car, k, now) > s_side ? side + 1 : 0; if (side < 5) continue; }
				evs.Add(new WreckChain.Ev { k = k, a = car, b = -1 }); k += HZ - 3; side = 0;
			}
		}
		private static float Angle(int car, int k, Vector3 way) { Vector3 nose = s_q[(k % CAP) * MAX + car] * Vector3.forward; nose.y = 0f; return Vector3.Angle(nose, way); }
		private static bool Slides(int car, int from, int to)      // for the log: how it would be with the 25 degrees of the other tracks
		{
			int side = 0; for (int k = from; k < to; k += 3) { Vector3 now = P(car, k) - P(car, k - 6); now.y = 0f; float v = now.magnitude * 10f; side = v > 8f && v < 130f && Angle(car, k, now) > 25f ? side + 1 : 0; if (side >= 5) return true; }
			return false;
		}

		private static float Pace(int car, float t) { return (At(car, t + 0.1f) - At(car, t - 0.1f)).magnitude * 5f; }
		// the later looks: another one of them each time, as long as it still moves
		private static int Another(float a, float b)
		{
			foreach (int c in s_in) if (c != s_car && !s_followed.Contains(c) && Pace(c, a + 0.3f) > 6f && !Moved(c, a, b)) { s_followed.Add(c); return c; }
			return s_car;
		}
		// how much a car does between two moments: 1 = half a turn around itself, or a second and a half on its side or roof, or sliding for two seconds, or 25 m/s lost at a blow. Going round a corner is nothing
		private static float Action(int car, float a, float b)
		{
			float sum = 0f; int from = Math.Max(Math.Max(0, s_n - CAP) + 13, (int)(a * HZ)), to = Math.Min(s_n - 1, (int)(b * HZ));
			for (int k = from; k <= to; k += 6)
			{
				Vector3 now = P(car, k) - P(car, k - 6), old = P(car, k - 6) - P(car, k - 12); float v = now.magnitude * 10f, w = old.magnitude * 10f; if (v > 130f || w > 130f || (v < 1.5f && w < 1.5f)) continue;      // put somewhere else / stands
				Quaternion q = s_q[(k % CAP) * MAX + car], p = s_q[((k - 6) % CAP) * MAX + car];
				bool up = (q * Vector3.up).y >= 0.6f; Vector3 n1 = p * Vector3.forward, n2 = q * Vector3.forward; n1.y = n2.y = now.y = old.y = 0f;
				float turn = !up ? Quaternion.Angle(p, q) : Vector3.Angle(n1, n2) - (v > 5f && w > 5f ? Vector3.Angle(old, now) : 0f); if      // on its wheels only round the upright axis: rolling into a banked corner is no spin
					 (turn > 1.5f) sum += Math.Min(turn, 90f) / 180f;
				if (!up) sum += 0.07f;
				if (v > 6f && Vector3.Angle(n2, now) > s_side - 5f) sum += 0.05f;
				if (w - v > 2f) sum += (w - v) / 25f;
			}
			return sum;
		}
		// the involved car that does the most then; mine = how much more another one has to do than the car the replay is about; one a camera has had already counts half. -1 = nothing worth it
		private static int Wildest(float a, float b, float mine, out float most)
		{
			int best = -1; most = 0f; float top = 0.35f;
			foreach (int c in s_in)
			{
				if (Moved(c, a - 0.2f, b)) continue;
				float s = Action(c, a, b), r = c == s_car ? s * mine : mine <= 1f && s_followed.Contains(c) ? s * 0.5f : s; if (r > top) { top = r; best = c; most = s; }
			}
			return best;
		}
		// the last clip: along with the one (OnBoard.cs: in the car, over the hood, looking back) that is thrown about the most, in the five seconds when it happens to him; the car the replay is about only when he does nearly twice as much
		private static void OnBoard(float first, float last)
		{
			if (s_fin) return; int who = -1; float top = 0.2f, most = 0f, a = 0f, b = 0f;
			foreach (int c in s_in)
				for (float from = Math.Max(first, s_hitAt - 1.5f); from <= s_hitAt + 6f; from += 1f)
				{
					float to = Math.Min(last, from + 5f); if (to - from < 2.5f) break; if (Pace(c, from + 0.1f) < 15f || Moved(c, from, to)) continue;
					float s = Action(c, from + 0.8f, to - 0.5f), r = c == s_car ? s * 0.55f : s; if (r > top) { top = r; most = s; who = c; a = from; b = to; }
				}
			if (who < 0) return;
			if (s_length == 2)
			{
				// two seconds more of the way there, the rest after it, and earlier still when the recording ends; not over a moment at which the car was put somewhere else
				float a1 = a, b1 = b; while (a - 0.5f >= first && a1 - a < 2f && !Moved(who, a - 0.5f, a1)) a -= 0.5f;
				float by; while ((by = Math.Min(0.5f, LONG - (b - a))) > 0.01f && b + by <= last && !Moved(who, b1, b + by)) b += by;
				while ((by = Math.Min(0.5f, LONG - (b - a))) > 0.01f && a - by >= first && !Moved(who, a - by, a1)) a -= by;
			}
			s_shots.Add(new Shot { from = a, to = b, speed = 1f, who = who, board = true, looked = true, view = ViewFor(who, a, b) });
			Entrypoint.Log("caution replay: last clip on board (" + s_views[s_shots[s_shots.Count - 1].view] + ") car " + who + " " + RivalTags.NameOf(who) + " (moves the most of " + s_in.Count + ", " + most.ToString("0.0") + "), " + (b - a).ToString("0.0") + " s");
		}

		// the box at the left: number and name of each, eight at a time; more than that and the list runs up and down (tester)
		private const float ROW = 38f; private const int ROWS = 8; private static RectTransform s_list; private static float s_over, s_listAt;
		private static void List_()
		{
			int n = s_in.Count, rows = Math.Min(n, ROWS); s_list = null; s_listAt = 0f; if (n < 2) return; const float X = 56f, Y = 190f, W = 330f, HEAD = 44f; CarList l = CarList.GetGlobal(); if (l == null) return;
			Color gold = new Color(1f, 0.78f, 0f, 1f);
			Back(new Vector2(0f, 1f), new Vector2(X, -Y), new Vector2(W, HEAD + rows * ROW + 8f)).color = new Color(0f, 0f, 0f, 0.6f);
			Back(new Vector2(0f, 1f), new Vector2(X, -Y), new Vector2(W, 4f)).color = s_fin ? Color.white : gold;
			Row(s_fin ? "TOP " + rows : "INVOLVED: " + n + " CARS", X + 14f, Y + 10f, W - 28f, 26f, s_fin ? Color.white : gold);
			GameObject view = RivalCard.Box("view", s_sign.transform, X, Y + HEAD, W, rows * ROW); view.AddComponent<RectMask2D>();
			GameObject list = RivalCard.Box("list", view.transform, 0f, 0f, W, n * ROW);
			for (int i = 0; i < n; i++)
			{
				int c = s_in[i]; if (c >= l.Count() || l[c] == null) continue; float y = i * ROW; Rect box = new Rect(17f, y + 4f, 50f, 26f);
				Image plate = RivalCard.Picture("plate", list.transform, 14f, y + 1f, 56f, 32f), number = RivalCard.Picture("number", list.transform, box.x, box.y, box.width, box.height); Ticker.Digit(number, Ticker.Number(l[c], plate, true), box);
				Row((s_fin ? (i + 1) + "  " : "") + RivalTags.NameOf(c), 82f, y + 1f, W - 96f, 26f, H5Horsepower.Horsepower.IsPlayerCar(c) ? gold : Color.white).transform.SetParent(list.transform, false);
			}
			s_over = (n - rows) * ROW; if (n > rows) s_list = (RectTransform)list.transform;
		}
		// 2 s at the top, up a row in 0.7 s, 2 s at the end, back in 0.6 s, and again
		private static void Scroll(float dt)
		{
			if (s_list == null) return; const float WAIT = 2f, BACK = 0.6f; float run = s_over / ROW * 0.7f, all = WAIT + run + WAIT + BACK; s_listAt = (s_listAt + dt) % all;
			float t = s_listAt - WAIT, y = t <= 0f ? 0f : t < run ? s_over * t / run : t < run + WAIT ? s_over : s_over * (1f - Mathf.SmoothStep(0f, 1f, (t - run - WAIT) / BACK));
			s_list.anchoredPosition = new Vector2(0f, y);
		}
		private static TextMeshProUGUI Row(string what, float x, float y, float w, float size, Color c)
		{
			TextMeshProUGUI t = Text(what, new Vector2(0f, 1f), new Vector2(x, -y), size, TextAlignmentOptions.Left); t.rectTransform.sizeDelta = new Vector2(w, 32f); t.color = c; t.overflowMode = TextOverflowModes.Ellipsis; return t;
		}
	}
}
