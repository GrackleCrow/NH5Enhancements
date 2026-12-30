// NH5 Enhancements - one more page on the button that goes through the lap times and the leaderboard at the top left (2026-12-27, tester
// ).
// The page is the game's own leaderboard panel, opened a second time with other texts: same box, same animation. The points are those of the season so far plus what everybody would get at this moment (PointsNow.cs).
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MGI;
using MGI.GameState;
using PhysType;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace H5PitRoad
{
	internal static class AsTheyRun
	{
		private const int ROWS = 5; private const float EVERY = 0.5f;
		private static readonly Color Gold = new Color(1f, 0.82f, 0.25f), Good = new Color(0.45f, 0.92f, 0.45f), Bad = new Color(1f, 0.42f, 0.38f);
		private static FieldInfo f_left, f_cur, f_empty, f_set, f_idx, f_defSet, f_defIdx; private static MethodInfo m_make;
		private static object s_ctl, s_page; private static bool s_on; private static int s_errors; private static float s_next; private static string s_told;

		private sealed class Texts { public VSLeaderboardPanel owner; public TextMeshProUGUI head; public string title; public TextMeshProUGUI[] place = new TextMeshProUGUI[ROWS], name = new TextMeshProUGUI[ROWS], val = new TextMeshProUGUI[ROWS]; public string[] shown = new string[ROWS]; public Image[] stripe = new Image[ROWS]; public Color[] nameColor = new Color[ROWS], valColor = new Color[ROWS]; public bool changed; }
		private static Texts s_t;

		public static void Install(Harmony h)
		{
			Type t = AccessTools.TypeByName("Overlay.GenericInfoPanelOverlay"); MethodInfo up = t == null ? null : AccessTools.Method(t, "Overlay.IOverlay.Update"), draw = AccessTools.Method(typeof(VSLeaderboardPanel), "Update");
			ConstructorInfo[] c = t == null ? new ConstructorInfo[0] : t.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
			if (t != null) { f_left = AccessTools.Field(t, "m_left"); f_cur = AccessTools.Field(t, "m_cur"); f_empty = AccessTools.Field(t, "m_empty"); f_set = AccessTools.Field(t, "m_cur_set"); f_idx = AccessTools.Field(t, "m_idx"); f_defSet = AccessTools.Field(t, "m_default_set"); f_defIdx = AccessTools.Field(t, "m_default_idx"); m_make = AccessTools.Method(t, "create_generic_panel_overlay"); }
			if (up == null || draw == null || c.Length != 1 || c[0].GetParameters().Length != 4 || f_left == null || f_cur == null || f_empty == null || f_set == null || f_idx == null || f_defSet == null || f_defIdx == null || m_make == null || AccessTools.Field(typeof(VSLeaderboardPanel), "m_viewport_idx") == null)
			{ Entrypoint.Log("as they run: panels not as expected - no such page"); return; }
			h.Patch(draw, new HarmonyMethod(typeof(AsTheyRun), "BeforeDraw"));
			h.Patch(up, null, new HarmonyMethod(typeof(AsTheyRun), "AfterStep"));
			h.Patch(c[0], null, new HarmonyMethod(typeof(AsTheyRun), "AfterMake"));
		}

		private static ISeasonProgress Season() { IGameState g = GSProxy.gameState; return g == null ? null : g.GetSeasonProgress(); }

		// the list of the button in a race: lap times, leaderboard, (this page), lap counter
		private static void AfterMake(object __instance, object __0, object __1, int __3)
		{
			try
			{
				if ((int)(RaceMode)__1 != 2 || __3 != 0) return;
				s_ctl = s_page = null; s_on = false; s_errors = 0; s_told = null; s_t = null; s_names.Clear(); s_asked = null;
				ISeasonProgress sp = Season(); if (sp == null || sp.IsSeasonFinished()) return;
				Overlay.IOverlay[] old = f_left.GetValue(__instance) as Overlay.IOverlay[]; int n = old == null ? 0 : old.Length;
				if (n < 2 || old[n - 2].GetName() != "LeaderboardPanel") { Entrypoint.Log("as they run: no leaderboard on the button - no such page"); return; }
				Overlay.IOverlay page = (Overlay.IOverlay)m_make.Invoke(__instance, new object[] { __0, "LeaderboardPanel" });
				Overlay.IOverlay[] all = new Overlay.IOverlay[n + 1]; Array.Copy(old, all, n - 1); all[n - 1] = page; all[n] = old[n - 1];
				if (f_defSet.GetValue(__instance) == (object)old) { f_defSet.SetValue(__instance, all); int i = (int)f_defIdx.GetValue(__instance); if (i == n - 1) f_defIdx.SetValue(__instance, n); }
				if (f_set.GetValue(__instance) == (object)old) { f_set.SetValue(__instance, all); int i = (int)f_idx.GetValue(__instance); if (i == n - 1) f_idx.SetValue(__instance, n); }
				f_left.SetValue(__instance, all); s_ctl = __instance; s_page = page;
				Entrypoint.Log("as they run: page added, race " + (sp.GetCurrentEventIdx() + 1) + " of " + sp.GetSeasonInfo().seasonEventList.Count);
			}
			catch (Exception ex) { s_ctl = s_page = null; Entrypoint.Log("as they run: page not added: " + ex); }
		}

		// between two pages the panel is empty for a quarter of a second: until then the old texts stay
		private static void AfterStep(object __instance)
		{
			if (s_page == null || __instance != s_ctl) return;
			object cur = f_cur.GetValue(__instance);
			if (cur == s_page) { if (!s_on) { s_on = true; s_next = 0f; } } else if (cur != f_empty.GetValue(__instance)) s_on = false;
		}

		// in place of the leaderboard's own texts
		private static bool BeforeDraw(VSLeaderboardPanel __instance, int ___m_viewport_idx)
		{
			if (___m_viewport_idx != 0) return true;
			if (!s_on || s_errors > 3) { if (s_t != null && s_t.changed) Back(); if (s_t != null) Array.Clear(s_t.shown, 0, ROWS); return true; }
			if (Time.unscaledTime < s_next && Time.unscaledTime > s_next - 1f && s_t != null && s_t.owner == __instance) return false;
			s_next = Time.unscaledTime + EVERY;
			try
			{
				if (s_t == null || s_t.owner != __instance) s_t = Find(__instance);
				MGIGameMaster gm = MGIGameMaster.GetGlobal(); int me = gm == null ? -1 : gm.GetFocusCar(0);
				if (me < 0 || MGIProviderManager.GetGlobal().GetRecordProvider().IsCarFinished(me)) return !s_t.changed;      // from here on the race is in the season's points already: our last page stays, opened later it is the leaderboard
				PointsNow.Page p = Read(); if (p == null) { Empty(); return false; }
				Show(p); return false;
			}
			catch (Exception ex)
			{
				s_errors++; Entrypoint.Log("as they run failed" + (s_errors > 3 ? " (off now, the page shows the leaderboard)" : "") + ": " + ex);
				return false;
			}
		}

		private static Texts Find(VSLeaderboardPanel owner)
		{
			Texts t = new Texts { owner = owner }; GameObject g = owner.gameObject;
			for (int i = 0; i < ROWS; i++)
			{
				string n = (i + 1).ToString();
				t.place[i] = VSUtil.FindChildComponent<TextMeshProUGUI>(g, "PlaceText" + n); t.name[i] = VSUtil.FindChildComponent<TextMeshProUGUI>(g, "NameText" + n); t.val[i] = VSUtil.FindChildComponent<TextMeshProUGUI>(g, "ValText" + n); t.stripe[i] = VSUtil.FindChildComponent<Image>(g, "po stripe " + n);
				t.nameColor[i] = t.name[i].color; t.valColor[i] = t.val[i].color;
			}
			foreach (TextMeshProUGUI x in g.GetComponentsInChildren<TextMeshProUGUI>(true)) if (x.transform.parent != null && x.transform.parent.name == "Header") { t.head = x; t.title = x.text; break; }
			return t;
		}

		// the leaderboard's own title and colours again; its texts it writes itself
		private static void Back()
		{
			s_t.changed = false; if (s_t.owner == null) { s_t = null; return; }
			if (s_t.head != null) s_t.head.text = s_t.title;
			for (int i = 0; i < ROWS; i++) { s_t.name[i].color = s_t.nameColor[i]; s_t.val[i].color = s_t.valColor[i]; }
		}
		private static void Set(TextMeshProUGUI t, string s, Color c) { if (t.text != s) t.text = s; if (t.color != c) t.color = c; }
		// the game writes the names with SetText, and TextMeshPro does not keep those in .text: asked for its text it still says our old one, and setting the same again does nothing. So the names of the cars around you
		// stayed on this page after it had been left and opened again (2026-12-28, tester). We remember ourselves what we wrote, until the game writes again.
		private static void SetName(int i, string s, Color c) { TextMeshProUGUI t = s_t.name[i]; if (s_t.shown[i] != s) { t.SetText(s, true); s_t.shown[i] = s; } if (t.color != c) t.color = c; }
		private static void Empty()
		{
			s_t.changed = true; if (s_t.head != null) Set(s_t.head, "As They Run", s_t.head.color);
			for (int i = 0; i < ROWS; i++) { Set(s_t.place[i], "", s_t.place[i].color); SetName(i, "", s_t.nameColor[i]); Set(s_t.val[i], "", s_t.valColor[i]); s_t.stripe[i].enabled = false; }
		}
		private static void Show(PointsNow.Page p)
		{
			s_t.changed = true; if (s_t.head != null) Set(s_t.head, p.title, s_t.head.color);
			string all = "";
			for (int i = 0; i < ROWS; i++)
			{
				PointsNow.Row r = i < p.rows.Count ? p.rows[i] : null;
				Set(s_t.place[i], r == null ? "" : r.place.ToString(), s_t.place[i].color); string who = r == null ? "" : Name(r.who.id);
				SetName(i, who, r != null && r.mine ? Gold : s_t.nameColor[i]);
				Set(s_t.val[i], r == null ? "" : r.value, r == null || !p.cut ? s_t.valColor[i] : r.inside ? Good : Bad);
				bool on = r != null && r.inside; if (s_t.stripe[i].enabled != on) s_t.stripe[i].enabled = on;                  // the game's own mark of a playoff driver
				if (r != null) all += (i > 0 ? ", " : "") + r.place + " " + who + " " + r.value;
			}
			if (s_told != p.title) { s_told = p.title; Entrypoint.Log("as they run: " + p.title + ": " + all); }
		}

		private static readonly Dictionary<int, string> s_names = new Dictionary<int, string>();
		private static string Name(int id) { string n; return s_names.TryGetValue(id, out n) ? n : "Driver " + (id + 1); }

		private static PointsNow.Page Read()
		{
			List<PointsNow.Driver> all; PointsNow.Round r; int me, race; if (!Data(out all, out r, out me, out race)) return null;
			if (all.Exists(delegate(PointsNow.Driver d) { return d.run < 0; })) Absent(all);
			return PointsNow.Make(all, me, r, ROWS);
		}

		// the season so far and the cars as they run; false = no season (also used by Desperation.cs)
		internal static bool Data(out List<PointsNow.Driver> all, out PointsNow.Round r, out int me, out int race)
		{
			all = null; r = new PointsNow.Round(); me = race = -1;
			ISeasonProgress sp = Season(); if (sp == null || sp.IsSeasonFinished()) return false;
			ISeasonInfo info = sp.GetSeasonInfo(); List<SeasonEvent> events = info.seasonEventList; List<ISeasonBracket> rounds = info.seasonBracketList;
			int now = sp.GetCurrentEventIdx(); if (now < 0 || now >= events.Count) return false; race = now;
			int at = events[now].seasonBracketIdx; if (at < 0 || at >= rounds.Count) return false;
			ISPParticipantStandingsInfo[] table = sp.GetCurrentStandingsInfo(); CarList cars = CarList.GetGlobal(); if (table == null || cars == null) return false;

			Dictionary<int, PointsNow.Driver> by = new Dictionary<int, PointsNow.Driver>(); all = new List<PointsNow.Driver>(); ISeasonBracket b = rounds[at];
			foreach (ISPParticipantStandingsInfo s in table)
			{
				PointsNow.Driver d = new PointsNow.Driver { id = s.participantId.m_val, points = s.championshipPoints, wins = s.winsInCurrentBracket };
				if (b.isChase) { ISPParticipantSeasonInfo i = sp.GetParticipantSeasonInfo(s.participantId); d.alive = i != null && i.furthestBracketReachedIdx == at; }
				if (!by.ContainsKey(d.id)) { by[d.id] = d; all.Add(d); }
			}
			LPlaceList l; PhysDLL.LMPhysicsGetPlaceList(out l); if (l.car_by_place == null) return false;
			IStageResultHandler stages = GSProxy.gameState.GetStageResultHandler(); int n = Math.Min(l.cnt, l.car_by_place.Length);
			for (int k = 0; k < n; k++)
			{
				int car = l.car_by_place[k]; if (car < 0 || car >= cars.Count() || cars[car] == null) continue;
				ParticipantId id = cars[car].passport.participant_id; PointsNow.Driver d; if (id == null || !by.TryGetValue(id.m_val, out d)) continue;
				d.run = k; d.car = car; if (stages != null) d.stage = stages.FindTotalAccruedStagePoints(id);
				if (!string.IsNullOrEmpty(cars[car].driver_name)) s_names[d.id] = cars[car].driver_name.Replace("<", "").Trim();
			}
			int[] of = new int[events.Count]; for (int i = 0; i < of.Length; i++) of[i] = events[i].seasonBracketIdx;
			int races, left, to = PointsNow.Next(of, now, out races, out left); ISeasonBracket next = to >= 0 && to < rounds.Count ? rounds[to] : null;
			// who gets on is decided by the rule of the round before the next one IN THE LIST (update_participant_season_info: SortStandingsInfoForBracket(.., to - 1)), also where that is not this one
			ISeasonBracket rule = next != null && to > 0 ? rounds[to - 1] : b; int keep = next != null && next.isChase ? next.numChaseDrivers : 0, pool = rule.numChaseDrivers;
			r = new PointsNow.Round
			{
				rules = (int)b.pointsRules, advance = PointsNow.Rule((int)rule.advancementRules, pool, keep), pool = pool, playoffs = b.isChase, last = next == null, field = b.isChase ? b.numChaseDrivers : 0, races = races, left = left,
				keep = keep, top = SeasonProgress.GetPlayoffPointPositionCutoff(info.leagueType) + 1
			};
			bool chase = false; foreach (ISeasonBracket x in rounds) if (x.isChase && x.numRaces > 0) chase = true;
			if (!chase) { r.title = true; r.races = events.Count; r.left = events.Count - now; }
			ParticipantId you = sp.GetPlayerParticipantId(); if (you == null) return false; me = you.m_val; return true;
		}

		// names of drivers of the season who are not in this race
		private static object s_asked;
		private static void Absent(List<PointsNow.Driver> all)
		{
			if (s_asked == s_ctl) return; s_asked = s_ctl;
			try { foreach (SPParticipantStandingsDisplayRow x in GSProxy.gameState.GetSeasonProgressViewModel().GetPointsSortedStandings()) if (x.participantId != null && !string.IsNullOrEmpty(x.driverName)) s_names[x.participantId.m_val] = x.driverName.Replace("<", ""); }
			catch (Exception ex) { Entrypoint.Log("as they run: names of absent drivers: " + ex.Message); }
		}
	}
}
