// NH5 Enhancements - setting Ticker (2026-12-27, tester's two broadcast pictures: "Lets see if a scrolling ticker can be done, if yes make these two as options"). The whole field runs through a bar at the top of the screen:
// FOX 2013 = a rounded bar with the lap on the flag colour and the top 3 above, the cars on plates in their colour below; ESPN 2008 = a black band over the full width with lap and leader above, the cars with their gap below.
// "some more designs": the five TNT bars of the tester's picture (tools/make_hud_tnt.py); the round network sign is the logo of the running series there.
// The tester's videos of the FOX bars of 2013 and 2020 and of SPEED's of 2008 gave the speeds (156, 120 and 99 of 1280 pixels in a second, steady), the gap before the leader and what changes with the flag (tools/make_hud_air.py).
// Only the arrangement is theirs, the bars are own drawings (tools/make_hud_ticker.py). tester
// : the logo of the running series, and sponsor pictures out of the player's own game (HudLogos.Some).
// It runs with the game's position counter (VSInGamePosition) and hangs beside it. What the game keeps at the top edge (lap panel, info pages, counters, clocks, mirror, caution boxes) stands lower as long as the bar is up: their anchor is
// moved, not their position, which belongs to the game's slide-in animations.
using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using MGI;
using PhysType;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace H5PitRoad
{
	internal sealed partial class Ticker : MonoBehaviour
	{
		private const int FOX = 1, FOX20 = 2, ESPN = 3, SPD = 4, TNT01 = 5, TNT04 = 6, TNT07 = 7, TNT09 = 8, TNT13 = 9, CELLS = 14; private const float WIDE = 1920f, EVERY = 0.5f, FX = 140f, FY = 12f, MIRROR = 40f;
		private static readonly string[] Places = { "LeftPanel", "InGame", "YellowFlag" };                                      // the game's screen parts with something at the top edge
		private static readonly string[] Menus = { "YF_CautionOptionsLayoutGroup", "Dialog_PittingOptionsHeader", "Dialog_PittingOptions" };      // these fill the middle up to the top: the bar goes
		private static readonly Color Crimson = new Color32(196, 22, 30, 255), Ink = new Color32(16, 16, 18, 255), Gold = new Color32(245, 190, 50, 255), Dim = new Color32(150, 170, 210, 255);
		private static readonly Color32 Green = new Color32(20, 170, 50, 255), Lime = new Color32(52, 214, 50, 255), White = new Color32(240, 240, 240, 255), Yellow = new Color32(255, 200, 0, 255);

		// drop = how far the game's displays move down. A car: where name and highlight begin, the gap: 0 none, 1 behind the name, 2 below it, its room, the space to the next car
		private sealed class Look { public float drop, name, back, room, tail, speed = 150f, lead = 70f; public int gap; }      // lead = the space before the first
		private static readonly Look[] Looks =
		{
			null, new Look { drop = 84f, speed = 234f, lead = 340f }, new Look { drop = 72f, name = 108f, speed = 180f, lead = 640f }, new Look { drop = 76f, name = 134f, back = 110f, gap = 1, room = 122f, tail = 34f }, new Look { drop = 84f, name = 124f, tail = 52f, speed = 149f }, new Look { drop = 76f, name = 106f, gap = 2, room = 90f, tail = 60f }, new Look { drop = 78f, name = 120f, back = 106f, gap = 2, room = 100f, tail = 60f },
			new Look { drop = 82f, name = 122f, back = 112f, gap = 1, room = 116f, tail = 24f }, new Look { drop = 96f, name = 122f, back = 112f, gap = 1, room = 116f, tail = 24f }, new Look { drop = 88f, name = 112f, tail = 34f },
			new Look { drop = 98f, gap = 1 }, new Look { drop = 92f, gap = 1 },      // the two that turn pages (TickerPages.cs)
			// TickerBoard.cs: FOX 2001 (214 of 1280 in a second on a narrow picture), NBC 2001, NBC 2005 (224, narrow), ESPN 2011 (120), then the towers and The CW's block
			new Look { drop = 80f, name = 56f, tail = 64f, speed = 257f, lead = 500f }, new Look { drop = 82f, gap = 1 }, new Look { drop = 78f, name = 124f, back = 98f, gap = 2, room = 190f, speed = 268f, lead = 200f }, new Look { drop = 76f, name = 122f, tail = 0f, speed = 180f, lead = 400f },
			new Look { gap = 1 }, new Look { gap = 1 }, new Look { drop = 140f, gap = 1 }, new Look { gap = 1 },
		};

		private sealed class Word { public TextMeshProUGUI t; public float size, mid; public bool slant, thin; public float wide, stretch = 1f; }
		private sealed class Cell { public GameObject go; public RectTransform rect; public Image box, plate, number, back; public Word place, name, gap, digits; public int at = -1, car = -1; public Rect box0; public float wide; public CarEntry entry; public float w, want, lead; public bool mine; public int tint = -1; }

		private static Ticker s_t; private static int s_errors; private static float s_split = -99f; private static bool s_told; private static int s_laps0, s_laps1; private static object s_raceOf; private bool extraWas;
		private static Sprite[] s_tnt, s_air;
		private static Sprite s_bar, s_flag, s_plate, s_slant, s_chequer, s_lead;
		private static readonly LCarStats s_stats = new LCarStats();
		private static readonly List<RectTransform> s_low = new List<RectTransform>(); private static float s_drop = -1f;

		private Look look; private Word ownPlace; private Image ownNumber, under; private int ownAt = -1, ownCar = -1; private float leadSize, leadRoom, laid = -1f;
		private object raceOf; private int style, level, n, me = -1, lapAt = -1, lapOf = -1, flagAt = -99; private Rect place; private float seen, next, x, view, brandNext, menuNext; private bool menu;
		private CanvasGroup fade; private readonly List<Word> words = new List<Word>(); private Cell[] cells; private int head; private Transform holder;
		private Word lapHead; private bool done; private Rect leadBox; private static readonly Dictionary<Sprite, Rect> s_shapes = new Dictionary<Sprite, Rect>();
		private GameObject key; private RectTransform first; private float firstAt, lead, restart = -1f; private Image tabLight, flagWings; private Image[] dashes; private CanvasGroup tab, strip; private Word tabLap, lap2, firstText; private int flagWas = -1; private Color32 light;
		private Dictionary<int, int> lastLap = new Dictionary<int, int>(), before = new Dictionary<int, int>();
		private Word lap, leadName; private Word[] topPlace, topName; private Image flag, leadPlate, leadNumber; private RawImage brand; private Image brandBack; private Color backFrom, backTo; private List<Texture2D> brands; private int brandAt = -1;
		private readonly int[] order = new int[48]; private readonly int[] shown = { -1, -1, -1 };

		public static void Install(Harmony h)
		{
			System.Reflection.MethodInfo up = AccessTools.Method(typeof(VSInGamePosition), "Update");
			if (up == null || AccessTools.Field(typeof(VSInGamePosition), "m_pos") == null || AccessTools.Field(typeof(VSInGamePosition), "m_viewport_idx") == null) { Entrypoint.Log("ticker: position counter not as expected - no ticker"); return; }
			h.Patch(up, null, new HarmonyMethod(typeof(Ticker), "AfterCounter"));
		}

		// every frame while the game shows a position counter (the race and the caution screens have one each)
		private static void AfterCounter(VSInGamePosition __instance, TextMeshProUGUI ___m_pos, int ___m_viewport_idx)
		{
			if (___m_viewport_idx != 0) { s_split = Time.unscaledTime; return; }
			int style = H5Horsepower.Horsepower.Ticker;
			if (style == 0 || s_errors > 3 || Time.unscaledTime - s_split < 1f) { Drop(); return; }
			try
			{
				MGIGameMaster gm = MGIGameMaster.GetGlobal(); RectTransform at = __instance.transform.parent as RectTransform;
				if (at == null || ___m_pos == null || gm == null || gm.GetFocusCar(0) < 0 || gm.GetNumLaps() < 1 || gm.IsContestTimeLimited() || PhysDLL.GetRaceMode() != RaceMode.RM_RACE) return;
				if (s_t != null && s_t.style != style) Drop();
				if (s_t == null) s_t = Make(at, ___m_pos, style);
				else if (s_t.holder != at && Time.unscaledTime - s_t.seen > 0.1f) { Raise(); s_t.holder = at; s_t.transform.SetParent(at, false); s_t.transform.SetAsFirstSibling(); }      // another screen's counter
				if (s_t.holder == at) s_t.seen = Time.unscaledTime;
				if (!s_t.gameObject.activeSelf) { s_t.level = 0; s_t.fade.alpha = 0f; s_t.next = 0f; s_t.gameObject.SetActive(true); }
			}
			catch (Exception ex) { Fail(ex); }
		}
		private static void Fail(Exception ex) { s_errors++; Entrypoint.Log("ticker failed" + (s_errors > 3 ? " (off now)" : "") + ": " + ex); try { Drop(); } catch (Exception) { } }
		private static void Drop() { Ticker t = s_t; s_t = null; if (t != null) { t.Free(); t.gameObject.SetActive(false); Destroy(t.gameObject); } Raise(); }

		private void OnDisable() { if (s_t == this || s_t == null) Raise(); }
		private void Free() { if (brands != null) foreach (Texture2D t in brands) if (t != null) Destroy(t); brands = null; }      // not left to OnDestroy: Unity does not call it for something that was never switched on
		private void OnDestroy() { Free(); if (s_t == this) s_t = null; }

		private void LateUpdate()
		{
			try
			{
				float now = Time.unscaledTime, dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
				if (now >= menuNext || now < menuNext - 1f) { menuNext = now + 0.1f; menu = MenuUp(); }
				bool on = !menu && now - seen < 0.5f;
				fade.alpha = Mathf.MoveTowards(fade.alpha, on ? 1f : 0f, dt * 4f);
				if (!on && fade.alpha <= 0f) { Raise(); if (!menu || now - seen >= 0.5f) gameObject.SetActive(false); return; }                     // behind a menu it stays awake to see it close
				Lower(); if (s_drop < 0f) return;                                                                       // not laid out yet
				if (now >= next || now < next - 2f) { next = now + EVERY; Fill(); }
				if (level < 5) { level++; foreach (Word w in words) Fit(w); if (firstText != null) lead = firstAt + firstText.wide + 370f; if (Board) Rows(); else if (Paged) FillPages(); else { Head(); foreach (Cell c in cells) Lay(c, true); } }
				if (Time.timeScale > 0f) { if (Board) RunBoard(dt); else if (Paged) RunPages(dt); else Run(dt); }
				if (brand != null) Brands(now); if (tab != null) Turn(now, dt); if (dashes != null) Dashes(now);
			}
			catch (Exception ex) { Fail(ex); }
		}

		// ---- the cars run to the left; the first one that is out goes to the end of the queue with the next place
		private void Run(float dt)
		{
			x -= look.speed * dt;
			CarList l = CarList.GetGlobal(); if (l == null || n == 0) return;
			for (int guard = 0; guard < CELLS && x + cells[head].w < -30f; guard++)
			{
				Cell c = cells[head]; x += c.w; int last = cells[(head + CELLS - 1) % CELLS].at; head = (head + 1) % CELLS;
				Show(c, last + 1 < n ? last + 1 : 0); Lay(c, true);
			}
			float at = x; bool put = false;
			for (int i = 0; i < CELLS; i++)
			{
				Cell c = cells[(head + i) % CELLS]; bool far = at > view; c.w = far ? c.want : Mathf.MoveTowards(c.w, c.want, 240f * dt); c.lead = far ? Lead(c) : Mathf.MoveTowards(c.lead, Lead(c), 240f * dt);      // another driver takes the place while it is on the screen
				c.rect.anchoredPosition = new Vector2(at + c.lead, 0f); if (first != null && c.at == 0 && !put) { put = true; first.anchoredPosition = new Vector2(at + firstAt, first.anchoredPosition.y); } at += c.w;
			}
			if (first != null && !put) first.anchoredPosition = new Vector2(view + 100f, first.anchoredPosition.y);
		}
		private float Lead(Cell c) { return c.at == 0 ? lead : 0f; }                                                    // a gap between the last and the first

		// is the race in overtime? at = the leader's lap
		private static bool Overtime(object px, int laps, int at)
		{
			if (!ReferenceEquals(px, s_raceOf)) { s_laps0 = 0; s_raceOf = px; }
			int was = s_laps0; s_laps0 = SegmentMath.Planned(s_laps0, s_laps1, laps, at); int sign = SegmentRace.OvertimeSign();
			 if (laps != s_laps1 && was > 0 && laps > was) Entrypoint.Log("ticker: the race goes from " + s_laps1 + " to " + laps + " laps, leader on lap " + at + ((sign < 0 ? s_laps0 < laps : sign > 0) ? ": overtime" : ": laps of the caution added, no overtime"));
			s_laps1 = laps;
			// 2026-12-30, a mod user, Jefferson with stages: stuck on 2 TO GO. After a stage break Heat 5's engine makes the race longer when the caution took too much of the next stage (0x46840), anywhere in
			// the race. That is no overtime, and it does not set its own overtime sign for it (0x5dc21): that sign counts. Without it (SRX's engine, online) by the laps
			return sign >= 0 ? sign > 0 : laps > s_laps0 && laps - at <= (EngineFile.Other ? 1 : 2);
		}
		// the same for the signs, with the ticker off too
		internal static bool Overtime(MGIGameMaster gm, MGIPhysXProvider px)
		{
			LPlaceList p; PhysDLL.LMPhysicsGetPlaceList(out p); if (p.car_by_place == null || p.cnt < 1 || p.car_by_place.Length < 1 || p.car_by_place[0] < 0) return false;
			PhysDLL.LMPhysicsGetCarStats(s_stats, p.car_by_place[0]); int laps = gm.GetNumLaps(); return Overtime(px, laps, Mathf.Clamp(s_stats.cur_lap, 1, laps)) && !SegmentRace.On;
		}
		private void Fill()
		{
			MGIGameMaster gm = MGIGameMaster.GetGlobal(); CarList l = CarList.GetGlobal(); if (gm == null || l == null) return;
			LPlaceList p; PhysDLL.LMPhysicsGetPlaceList(out p); if (p.car_by_place == null) return;
			n = 0; for (int i = 0; i < p.cnt && i < p.car_by_place.Length && n < order.Length; i++) { int c = p.car_by_place[i]; if (c >= 0 && c < l.Count() && l[c] != null) order[n++] = c; }
			if (n == 0) return;
			me = gm.GetFocusCar(0);
			PhysDLL.LMPhysicsGetCarStats(s_stats, order[0]); int laps = gm.GetNumLaps(), at = Mathf.Clamp(s_stats.cur_lap, 1, laps); RaceFlag f = RaceBack.Holding ? RaceFlag.RF_YELLOW_MAYHEM : gm.GetRaceFlag();
			bool over = s_stats.cur_lap > laps || f == RaceFlag.RF_YELLOW_END_OF_RACE; MGIPhysXProvider px = MGIPhysXProvider.GetGlobal(); bool more = Overtime(px, laps, at);
			bool extra = more && !SegmentRace.On;      // overtime: the game makes the race longer. two laps, so 2 TO GO until the white flag, then FINAL LAP (tester 2026-12-28)
			                                          // the leader is over the line, or the race ended under yellow
			bool anew = raceOf != null && !ReferenceEquals(px, raceOf); raceOf = px;      // a race started again on its first lap
			if (anew || at != lapAt || laps != lapOf || over != done || extra != extraWas) { extraWas = extra; if (over && !done) Entrypoint.Log("ticker: FINISH, leader on lap " + s_stats.cur_lap + " of " + laps + ", flag " + f); done = over; if (lapHead != null) Put(lapHead, over || extra ? " " : "LAP"); if (anew || at < lapAt) { stillNext = -1f; if (Board) FirstBoard(); else if (Paged) FirstPage(); before.Clear(); lastLap.Clear(); restart = -1f; flagWas = -1; }                                        // the race was started again
				else if (style == SPD && at != lapAt) { before = lastLap; lastLap = new Dictionary<int, int>(); for (int i = 0; i < n; i++) lastLap[order[i]] = i; }
				lapAt = at; lapOf = laps; if (style != FOX20 && !Board) { string of = " OF " + laps.ToString(CultureInfo.InvariantCulture); Put(lap, over ? "FINISH" : extra ? (at >= laps ? "FINAL LAP" : "2 TO GO") : style == FOX01 ? (at >= laps ? "LAST LAP" : (laps - at + 1).ToString(CultureInfo.InvariantCulture) + " TO GO") : style == NBC15 ? (at >= laps ? "LAST LAP" : (laps - at + 1).ToString(CultureInfo.InvariantCulture) + " <size=74%>TO GO</size>") : style == FOX16 ? at.ToString(CultureInfo.InvariantCulture) + " <size=74%>OF</size> " + laps.ToString(CultureInfo.InvariantCulture) : (style == ESPN || style == SPD || style == TNT01 || style == TNT04 || style == NBC05 ? "LAP " : "") + at.ToString(CultureInfo.InvariantCulture) + (style == TNT13 ? "/" + laps.ToString(CultureInfo.InvariantCulture) : style == ESPN11 ? " | " + laps.ToString(CultureInfo.InvariantCulture) : of)); } flagAt = -99; }
			if ((int)f != flagAt)
			{
				flagAt = (int)f; bool go = f == RaceFlag.RF_GREEN; Color32 c = over || (go && at >= laps) ? White : go || f == RaceFlag.RF_INVALID ? Green : Yellow;
				light = c; if (flag != null) flag.color = style == FOX20 && c.Equals(Green) ? Lime : c; if (under != null) under.color = c; if (style == FOX) lap.t.color = c.r > 200 ? Ink : Color.white;
			}
			Still(over); if (Board) { FillBoard(gm, f, at, laps, over, extra); Told(f); return; }
			if (style == FOX20) Box20(gm, f, at, laps, over, extra);
			if (tab != null)
			{
				bool go = f == RaceFlag.RF_GREEN; if (go && flagWas >= 0 && flagWas < (int)RaceFlag.RF_GREEN && at > 1) restart = Time.unscaledTime + 6f; if (!go || at >= laps) restart = -1f;
				bool again = Time.unscaledTime < restart; Put(tabLap, again ? "RESTART" : lap.t.text); flagWings.color = light.Equals(Green) ? new Color32(70, 240, 60, 255) : light; tabLight.color = again ? new Color32(24, 62, 130, 255) : light; tabLap.t.color = !again && light.r > 200 ? Ink : Color.white; flagWas = (int)f;
			}
			if (Paged) { FillPages(); Told(f); return; }
			Head();
			bool whole = true; for (int i = 0; i < CELLS; i++) if (cells[i].at < 0 || cells[i].at >= n) whole = false;             // fewer cars than before: the queue is numbered again
			int first = cells[head].at >= 0 && cells[head].at < n ? cells[head].at : 0;
			for (int i = 0; i < CELLS; i++) { Cell c = cells[(head + i) % CELLS]; bool fresh = c.at < 0; Show(c, whole ? c.at : (first + i) % n); Lay(c, fresh); }
			if (ownPlace != null) Own(l);
			Told(f);
		}
		private void Told(RaceFlag f)
		{
			if (!s_told)
			{
				s_told = true; string low = ""; foreach (RectTransform r in s_low) if (r != null) low += " " + r.name.Replace("(Clone)", "");
				Entrypoint.Log("ticker: " + H5Horsepower.Horsepower.TickerLabels[style] + " on, " + n + " cars, lap " + lap.t.text + ", flag " + f + ", in " + holder.name + ", lowered:" + low);
			}
		}

		// the upper line: the first three, or the leader
		private void Head()
		{
			CarList l = CarList.GetGlobal(); if (l == null || n == 0) return;
			for (int i = 0; i < 3 && i < n; i++) if (order[i] >= l.Count() || l[order[i]] == null) return;
			if (leadName == null && topName == null) return;
			if (leadName != null)
			{
				if (shown[0] != order[0]) { shown[0] = order[0]; Sprite s = Number(l[order[0]], leadPlate, true); Digit(leadNumber, s, leadBox); leadName.size = leadSize; Put(leadName, style == TNT13 || style == ESPN11 ? RunningOrder.Clean(l[order[0]], order[0]).ToUpperInvariant() : Name(l, order[0])); Fit(leadName); if (leadName.wide > leadRoom) { leadName.size = leadSize * leadRoom / leadName.wide; Fit(leadName); } }
				return;
			}
			bool same = level >= 5; for (int i = 0; i < 3; i++) if (shown[i] != (i < n ? order[i] : -1)) same = false; if (same) return;
			float sum = 0f; for (int i = 0; i < 3; i++)
			{
				int car = i < n ? order[i] : -1; if (shown[i] != car) { shown[i] = car; topPlace[i].t.gameObject.SetActive(car >= 0); topName[i].t.gameObject.SetActive(car >= 0); if (car >= 0) Put(topName[i], Name(l, car)); }
				if (car < 0) continue; topPlace[i].size = topName[i].size = 23f; Fit(topPlace[i]); Fit(topName[i]); sum += topPlace[i].wide + topName[i].wide + 30f;
			}
			float k = sum > 655f ? 655f / sum : 1f, at = FX + 770f;
			for (int i = 0; i < 3; i++) if (shown[i] >= 0)
			{
				if (k < 1f) { topPlace[i].size = topName[i].size = 23f * k; Fit(topPlace[i]); Fit(topName[i]); }
				Move(topPlace[i], at); at += topPlace[i].wide + 8f; Move(topName[i], at); at += topName[i].wide + 22f;
			}
		}

		private void Show(Cell c, int place)
		{
			CarList l = CarList.GetGlobal(); if (l == null || place < 0 || place >= n) return; int car = order[place]; if (car >= l.Count() || l[car] == null) return;
			if (c.at != place) { c.at = place; Put(c.place, (place + 1).ToString(CultureInfo.InvariantCulture)); }
			if (c.car != car || c.entry != l[car])
			{
				c.car = car; c.entry = l[car]; Sprite s = Number(c.entry, c.plate, style != FOX); Digit(c.number, s, c.box0); if (c.digits != null) c.number.enabled = false; c.wide = style != FOX || s == null ? 0f : c.box0.height * Shape(s).width / Shape(s).height; if (c.wide > c.box0.width) c.wide = c.box0.width; if (c.digits != null) Put(c.digits, Digits(c.entry)); string name = Name(l, car, style == TNT01 || style == FOX01 || style == NBC01 || style == FOX18); if (style == FOX01) { name = Digits(c.entry).Trim() + "-" + name; c.number.enabled = false; } Put(c.name, name); c.tint = -1;
			}
			Tint(c, car, false);
			if (style == SPD) { int was; bool known = before.TryGetValue(car, out was); c.box.color = !known || was == place ? new Color32(164, 164, 164, 255) : was > place ? new Color32(92, 178, 62, 255) : new Color32(250, 226, 40, 255); }
			if (look.gap > 0) Put(c.gap, AiDnf.Off(car) ?? (style == TNT01 ? Speed(car) : place == 0 ? (look.gap == 2 ? "LEADER" : " ") : Gap(car, Paged || Board)));
		}
		// where the parts of one car stand, and how long it is
		private void Lay(Cell c, bool now)
		{
			if (style == FOX)
			{
				float a = c.place.wide + 10f, to = c.wide > 0f ? c.wide + 16f : 16f, w = to + c.name.wide + 16f; ((RectTransform)c.box.transform).anchoredPosition = new Vector2(a, -8f); c.box.rectTransform.sizeDelta = new Vector2(w, 40f);
				if (c.wide > 0f) Digit(c.number, c.number.sprite, new Rect(a + 6f, c.box0.y, c.wide, c.box0.height)); Move(c.name, a + to); c.want = a + w + 24f;
			}
			else if (style == FOX20)
			{
				float room = Mathf.Max(210f, c.name.wide + 20f); Move(c.name, look.name + (room - c.name.wide) * 0.5f); c.want = look.name + room; c.box.rectTransform.anchoredPosition = new Vector2(c.want - 2f, 0f); c.back.rectTransform.sizeDelta = new Vector2(c.want, 47f);      // fields of one size, a line after each
			}
			else
			{
				float end = look.name + c.name.wide;
				if (style == NBC05) end = Mathf.Max(end + 26f, look.name + look.room); else if (style == ESPN11) end += 20f; else if (look.gap == 1) { Move(c.gap, end + 28f); end += c.at == 0 ? 14f : 28f + look.room; } else if (look.gap == 2) end = Mathf.Max(end, look.name + look.room);
				if (c.back != null) c.back.rectTransform.sizeDelta = new Vector2(end - look.back, c.back.rectTransform.sizeDelta.y); c.want = end + look.tail;
			}
			c.want += Lead(c); if (now) { c.w = c.want; c.lead = Lead(c); }
		}

		// FOX 2013: the lap in the middle, for 12 of 52 seconds the three first in its place
		private void Turn(float now, float dt)
		{
			bool top = light.Equals(Green) && now >= restart && now % 52f > 40f; float to = top ? 1f : 0f;
			strip.alpha = Mathf.MoveTowards(strip.alpha, top && tab.alpha > 0f ? 0f : to, dt * 4f); tab.alpha = Mathf.MoveTowards(tab.alpha, !top && strip.alpha > 0f ? 0f : 1f - to, dt * 4f);
		}
		// SPEED 2008: green runs to the right, the other colours stand still
		private void Dashes(float now)
		{
			for (int i = 0; i < dashes.Length; i++)
			{
				Color c = light; float k = 1f; if (light.Equals(Green)) { c = new Color32(34, 150, 36, 255); k = (i + 1f) / dashes.Length * (0.8f + 0.2f * Mathf.Sin(now * 7f - i * 0.9f)); }
				c.r *= k; c.g *= k; c.b *= k; c.a = Mathf.Min(1f, k * 3f); dashes[i].color = c;
			}
		}
		// FOX 2020: "STAGE 2" over "LAP 9 of 60", or one line
		private void Box20(MGIGameMaster gm, RaceFlag f, int at, int laps, bool over, bool extra)
		{
			string one = over ? "FINISH" : f == RaceFlag.RF_YELLOW_ROLLING_START ? "PACE LAPS" : f < RaceFlag.RF_GREEN ? "CAUTION" : at >= laps ? "FINAL LAP" : "LAP " + at.ToString(CultureInfo.InvariantCulture) + " of " + laps.ToString(CultureInfo.InvariantCulture), two = " ";
			if (extra && !over && f >= RaceFlag.RF_GREEN) { one = "OVERTIME"; two = at >= laps ? "FINAL LAP" : "2 TO GO"; }
			StageStatus s = gm.GetStageStatus();
			if (!extra && f >= RaceFlag.RF_GREEN && at < laps && s != null && s.cfg.IsEnabled())
			{
				two = one; one = "FINAL STAGE";
				if (s.cur_stage < s.cfg.stage_cnt - 1) { VSCurrentLapPanel.CurrentLapInfo i = VSCurrentLapPanel.CalculateCurrentLapInfo(gm, at); one = "STAGE " + (s.cur_stage + 1).ToString(CultureInfo.InvariantCulture); two = "LAP " + i.cur_lap.ToString(CultureInfo.InvariantCulture) + " of " + i.num_laps.ToString(CultureInfo.InvariantCulture); }
			}
			float mid = two == " " ? 34f : 23f; if (lap.mid != mid) { lap.mid = mid; lap.size = two == " " ? 27f : 21f; Fit(lap); }
			Put(lap, one); Put(lap2, two);
		}
		// The driver's own number ("00" and "0" are two). The number noted with a paint is the 2019 one for many cars of the game (Reddick 31, Gase 66, five times 3): only taken where the player painted the car
		private static string Digits(CarEntry e)
		{
			try
			{
				if (e == null) return " "; CarAppearanceId id = e.passport.appearance_id;
				bool own = id != null && (CarAppearanceId.IsLocalCustomAppearanceId(id) || CarAppearanceId.IsNetCustomAppearanceId(id) || id == CarAppearanceId.CAREER_ID);
				string s = own || e.persona == null ? null : e.persona.carNumberString; if (!string.IsNullOrEmpty(s) && s.Trim() != "" && s.Trim()[0] != '-') return s.Trim();
				ICarAppearance a = id == null ? null : CarAppearanceManager.GetCarAppearance(id); if (a != null) return a.car_number.ToString(CultureInfo.InvariantCulture);
			}
			catch (Exception ex) { Entrypoint.Log("ticker: car number: " + ex.Message); }
			return " ";
		}

		// the part of a number picture that is not empty, in its own pixels (y from below): the game's pictures have a wide empty border
		private static Rect Shape(Sprite s)
		{
			Rect r; if (s_shapes.TryGetValue(s, out r)) return r; r = new Rect(0f, 0f, s.rect.width, s.rect.height); s_shapes[s] = r;
			try
			{
				const int N = 64; Rect t = s.textureRect; Vector2 o = s.textureRectOffset; Color32[] p = ClassicTag.Read(s, t, N, N); int x0 = N, x1 = -1, y0 = N, y1 = -1;
				for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) if (p[y * N + x].a > 60) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
				if (x1 - x0 >= 6 && y1 - y0 >= 6) r = new Rect(o.x + t.width * x0 / N, o.y + t.height * y0 / N, t.width * (x1 + 1 - x0) / N, t.height * (y1 + 1 - y0) / N);
				if (s_shapes.Count == 1) Entrypoint.Log("ticker: number picture " + s.rect.width + " x " + s.rect.height + ", seen " + r);
			}
			catch (Exception ex) { Entrypoint.Log("ticker: number picture not measured: " + ex.Message); }
			return s_shapes[s] = r;
		}
		internal static void Digit(Image i, Sprite s, Rect box)      // what is seen of it fills the box
		{
			i.sprite = s; i.enabled = s != null; if (s == null) return;
			Rect r = Shape(s); float k = Mathf.Min(box.width / r.width, box.height / r.height), h = s.rect.height * k;
			i.rectTransform.sizeDelta = new Vector2(s.rect.width * k, h); i.rectTransform.anchoredPosition = new Vector2(box.center.x - r.center.x * k, h - r.center.y * k - box.center.y);
		}

		private static string Speed(int car)
		{
			MGIPhysXProvider cars = MGIPhysXProvider.GetGlobal(); Rigidbody b = cars == null ? null : cars.GetRigidBody(car);
			return b == null ? " " : (b.velocity.magnitude * 2.236936f).ToString("0.0", CultureInfo.InvariantCulture);
		}
		// "24 CURRENTLY 10TH"
		private void Own(CarList l)
		{
			int at = -1; for (int i = 0; i < n; i++) if (order[i] == me) at = i + 1; if (at < 0) return;
			if (ownCar != me) { ownCar = me; Sprite s = null; try { ICarAppearance a = CarAppearanceManager.GetCarAppearance(l[me].passport.appearance_id); if (a != null) s = a.car_number_sprite; } catch (Exception) { } Digit(ownNumber, s, new Rect(72f, 113f, 50f, 24f)); }
			if (ownAt == at) return; ownAt = at; int t = at % 100 / 10 == 1 ? 0 : at % 10; Put(ownPlace, "CURRENTLY " + at.ToString(CultureInfo.InvariantCulture) + (t == 1 ? "ST" : t == 2 ? "ND" : t == 3 ? "RD" : "TH"));
		}

		private static string Gap(int car, bool brief = false)
		{
			PhysDLL.LMPhysicsGetCarStats(s_stats, car); float t = s_stats.time_from_leader;
			if (t < -0.5f) { int k = (int)(-t + 0.5f); return "-" + k.ToString(CultureInfo.InvariantCulture) + (brief ? "" : k == 1 ? " LAP" : " LAPS"); }
			return t > 0f && t < 999f ? "-" + t.ToString(brief ? "0.00" : "0.000", CultureInfo.InvariantCulture) : " ";
		}
		// the number picture, on a plate in the car's colour. Digits without a plate of their own have that colour themselves: the plate gets dark behind them. FOX: white letters stand on it too
		internal static Sprite Number(CarEntry e, Image plate, bool own)
		{
			Sprite s = null; CardTag.Look k = CardTag.LookOf(null);
			try { ICarAppearance a = e == null ? null : CarAppearanceManager.GetCarAppearance(e.passport.appearance_id); if (a != null) s = a.car_number_sprite; k = CardTag.LookOf(s); }
			catch (Exception ex) { Entrypoint.Log("ticker: number picture: " + ex.Message); }
			Color c = k.color; float light = 0.3f * c.r + 0.59f * c.g + 0.11f * c.b, most = !k.plate ? 0.2f : own ? 1f : 0.42f; if (light > most) c *= most / light; c.a = 1f; plate.color = c; return s;
		}
		// "KENSETH"; with two of a name in the field "KY. BUSCH"
		private string Name(CarList l, int car, bool small = false)
		{
			string full = RunningOrder.Clean(l[car], car), last = RunningOrder.Last(full); if (last == full) return small ? full : full.ToUpperInvariant();
			int take = 0;
			for (int i = 0; i < l.Count(); i++)
			{
				if (i == car || l[i] == null) continue; string o = RunningOrder.Clean(l[i], i); if (o == full || !string.Equals(RunningOrder.Last(o), last, StringComparison.OrdinalIgnoreCase)) continue;
				int same = 0; while (same < o.Length && same < full.Length && char.ToUpperInvariant(o[same]) == char.ToUpperInvariant(full[same])) same++; take = Math.Max(take, same + 1);
			}
			int first = full.IndexOf(' '); string name = take == 0 ? last : take >= first || (take > 1 && (style == FOX || style == SPD)) ? full : full.Substring(0, take) + ". " + last; return small ? name : name.ToUpperInvariant();
		}

		// ---- the sponsor
		private float brandFor = 10f;      // s
		private void Brands(float now)
		{
			float BRAND = brandFor;
			if (brands == null || brands.Count == 0) return;
			if (brandAt < 0 || now >= brandNext || now < brandNext - BRAND - 1f)
			{
				bool first = brandAt < 0; brandAt = (brandAt + 1) % brands.Count; brandNext = now + BRAND; Texture2D t = brands[brandAt]; Rect uv = LapPanel.Seen(t, new Rect(0f, 0f, 1f, 1f)); Frame(brand, t, uv, place.x, place.y, place.width, place.height);
				if (brandBack != null) { backTo = HudLogos.Behind(t, uv); backFrom = first ? backTo : brandBack.color; }
			}
			float a = Mathf.Clamp01(Mathf.Min(BRAND - (brandNext - now), brandNext - now) / 0.5f); brand.canvasRenderer.SetAlpha(brands.Count > 1 ? a : 1f);
			if (brandBack != null) { Color c = Color.Lerp(backFrom, backTo, (BRAND - (brandNext - now)) / 0.4f); if (brandBack.color != c) brandBack.color = c; }
		}
		private static void Frame(RawImage i, Texture t, Rect uv, float mx, float my, float w, float h)      // in the middle of a box, as large as it fits
		{
			float tw = uv.width * t.width, th = uv.height * t.height, k = Mathf.Min(w / Mathf.Max(tw, 1f), h / Mathf.Max(th, 1f)); i.texture = t; i.uvRect = uv; i.enabled = true; i.rectTransform.sizeDelta = new Vector2(tw * k, th * k); i.rectTransform.anchoredPosition = new Vector2(mx - tw * k * 0.5f, -my + th * k * 0.5f);
		}
		private static void Series(Transform at, float mx, float my, float w, float h)
		{
			string from = "none"; Sprite s = null; try { s = ReplayCard.Logo(out from); } catch (Exception ex) { from = ex.Message; }
			if (s != null && s.texture != null)
			{
				Texture2D t = s.texture; Rect r; try { r = s.textureRect; } catch (Exception) { r = new Rect(0f, 0f, t.width, t.height); }
				RawImage i = RivalCard.Box("Series", at, 0f, 0f, 10f, 10f).AddComponent<RawImage>(); i.raycastTarget = false; Frame(i, t, LapPanel.Seen(t, new Rect(r.x / t.width, r.y / t.height, r.width / t.width, r.height / t.height)), mx, my, w, h);
			}
			Entrypoint.Log("ticker: series logo " + from);
		}

		// ---- the game's own things at the top edge
		private bool MenuUp()
		{
			Transform all = holder == null ? null : holder.parent; if (all == null) return false;
			for (int i = 0; i < all.childCount; i++)
			{
				Transform p = all.GetChild(i); if (p.name != "YellowFlag" && p.name != "DialogsInBackground") continue;
				for (int k = 0; k < p.childCount; k++) { Transform c = p.GetChild(k); if (c.gameObject.activeInHierarchy && (Array.IndexOf(Menus, c.name.Replace("(Clone)", "")) >= 0 || Tower && Array.IndexOf(OwnLists, c.name.Replace("(Clone)", "")) >= 0) && Drawn(c)) return true; }
			}
			return false;
		}
		private static bool Drawn(Transform c)
		{
			foreach (Graphic g in c.GetComponentsInChildren<Graphic>(false))
			{
				if (!g.enabled || g.color.a < 0.05f) continue; float a = 1f;
				for (Transform t = g.transform; t != null; t = t.parent) { CanvasGroup v = t.GetComponent<CanvasGroup>(); if (v != null) { a *= v.alpha; if (v.ignoreParentGroups) break; } if (t == c) break; }
				if (a > 0.05f) return true;
			}
			return false;
		}
		private void Lower()
		{
			Transform all = holder == null ? null : holder.parent; if (all == null) return;
			Rect room = ((RectTransform)holder).rect; float high = room.height; if (high < 300f || room.width < 300f) return;
			if (laid != room.width) { laid = room.width; float k = Mathf.Min(1f, laid / WIDE); transform.localScale = new Vector3(k, k, 1f); }
			if (Tower) { Aside(all, room); return; }
			float d = 1f - look.drop * transform.localScale.y / high;
			if (s_drop != d) { Raise(); s_drop = d; }
			for (int i = 0; i < all.childCount; i++)
			{
				Transform p = all.GetChild(i); if (p != holder && Array.IndexOf(Places, p.name) < 0) continue;
				for (int k = 0; k < p.childCount; k++)
				{
					RectTransform r = p.GetChild(k) as RectTransform; if (r == null || r == transform) continue;
					Vector2 a = r.anchorMin, b = r.anchorMax; if (a.y != 1f || b.y != 1f || r.name.Contains("Burnout")) continue;
					float to = r.name.StartsWith("IG_RearViewMirror", StringComparison.Ordinal) ? d - MIRROR * transform.localScale.y / high : d;      // it begins only 18 below the edge (tester's first race with the bar: it lay over the cars)
					r.anchorMin = new Vector2(a.x, to); r.anchorMax = new Vector2(b.x, to); if (!s_low.Contains(r)) s_low.Add(r);
				}
			}
		}
		private static void Raise()
		{
			foreach (RectTransform r in s_low) if (r != null && r.anchorMin.y == r.anchorMax.y && r.anchorMin.y > 0.5f) { r.anchorMin = new Vector2(r.anchorMin.x, 1f); r.anchorMax = new Vector2(r.anchorMax.x, 1f); }
			s_low.Clear(); s_drop = -1f; Settle();
		}

		// ---- making it
		private void Put(Word w, string s) { if (w.t.text == s) return; w.t.text = s; Fit(w); }
		private static void Fit(Word w) { HudNine.Line(w.t, w.size, w.mid, null, w.slant); if (w.thin) { w.t.fontStyle = w.slant ? FontStyles.Italic : FontStyles.Normal; w.t.ForceMeshUpdate(); } w.wide = Wide(w.t) * w.stretch + (w.slant ? 3f : 0f); }
		private static Word Theirs(Word w, TextMeshProUGUI like, bool thin) { w.t.font = like.font; w.t.fontSharedMaterial = like.font.material; w.thin = thin; return w; }      // in Heat 5's own letters: narrow ones, like FOX's
		private static Word Stretch(Word w, float k, bool middle) { RectTransform r = w.t.rectTransform; r.localScale = new Vector3(k, 1f, 1f); if (middle) r.anchoredPosition -= new Vector2(r.sizeDelta.x * (k - 1f) * 0.5f, 0f); w.stretch = k; return w; }
		private static float Wide(TextMeshProUGUI t)      // as drawn, first to last letter
		{
			TMP_TextInfo f = t.textInfo; if (f == null || f.characterInfo == null) return 0f; float a = 0f, b = 0f; bool any = false;
			for (int i = 0; i < f.characterCount && i < f.characterInfo.Length; i++) { TMP_CharacterInfo c = f.characterInfo[i]; if (!c.isVisible) continue; if (!any) { any = true; a = c.origin; } b = c.xAdvance; }
			return b - a;
		}
		private static void Move(Word w, float x) { w.t.rectTransform.anchoredPosition = new Vector2(x, w.t.rectTransform.anchoredPosition.y); }
		private Word Text(Transform at, TextMeshProUGUI like, string name, string s, float x, float w, float size, float mid, TextAlignmentOptions how, Color c, bool slant)
		{
			Word o = new Word { t = HudNine.Text(at, like, name, x, w, how, c), size = size, mid = mid, slant = slant }; o.t.text = s; words.Add(o); return o;
		}
		private static Image Pic(string name, Transform at, Sprite s, float x, float y, float w, float h, Color c) { Image i = RivalCard.Picture(name, at, x, y, w, h); i.sprite = s; i.color = c; if (s != null && s.border.x > 0f) i.type = Image.Type.Sliced; return i; }
		private static Sprite Cut(byte[] raw, int w, int h, string name, float side, float right = -1f)      // side = what is not stretched at the left and right; two pixels for one of the screen
		{
			Texture2D t = HudArt.Texture(raw, w, h, name); Sprite s = Sprite.Create(t, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 200f, 0, SpriteMeshType.FullRect, new Vector4(side, 0f, right < 0f ? side : right, 0f)); s.name = name; s.hideFlags = HideFlags.HideAndDontSave; return s;
		}
		private static void Art()
		{
			if (s_bar != null && s_flag != null && s_plate != null && s_slant != null && s_chequer != null && s_lead != null) return;
			byte[][] r = HudArt.Read("HudTicker.bin", 2460, 168, 870, 66, 120, 80, 120, 88, 600, 44, 960, 104);
			s_bar = Cut(r[0], 2460, 168, "H5TickerBar", 0f); s_flag = Cut(r[1], 870, 66, "H5TickerFlag", 0f); s_plate = Cut(r[2], 120, 80, "H5TickerPlate", 28f); s_slant = Cut(r[3], 120, 88, "H5TickerSlant", 28f); s_chequer = Cut(r[4], 600, 44, "H5TickerChequer", 0f); s_lead = Cut(r[5], 960, 104, "H5TickerLead", 0f);
		}

		private static Ticker Make(RectTransform at, TextMeshProUGUI like, int style)
		{
			HudNine.FindFont(); Art(); if (style >= FOX01) { TntArt(); BoardArt(); } else if (style >= FOX16) PageArt(); else if (style == FOX || style == SPD) AirArt(); else if (style != ESPN) TntArt(); Ticker t = null;
			Transform old = at.Find("H5Ticker"); if (old != null) { old.gameObject.SetActive(false); Destroy(old.gameObject); }
			GameObject g = RivalCard.Box("H5Ticker", at, 0f, 0f, WIDE, 130f); g.SetActive(false);
			try
			{
				RectTransform r = (RectTransform)g.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 1f); r.anchoredPosition = Vector2.zero; if (style == FOX18 || style == NAS25 || style == FOX26) r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f); r.SetAsFirstSibling();
				g.AddComponent<LayoutElement>().ignoreLayout = true;
				t = g.AddComponent<Ticker>(); t.style = style; t.look = Looks[style]; t.lead = t.look.lead; t.holder = at; t.fade = g.AddComponent<CanvasGroup>(); t.fade.alpha = 0f; t.fade.blocksRaycasts = t.fade.interactable = false;
				if (t.Board) t.Boards(r, like); else if (style == FOX01) t.Bar01(r, like); else if (style == NBC05) t.Bar05(r, like); else if (style == ESPN11) t.Bar11(r, like); else if (t.Paged) t.Pages(r, like); else if (style == FOX) t.Fox(r, like); else if (style == ESPN) t.Espn(r, like); else if (style == FOX20) t.Fox20(r, like); else if (style == SPD) t.Speed08(r, like); else t.Tnt(r, like);
				return t;
			}
			catch (Exception) { if (t != null) t.Free(); Destroy(g); throw; }
		}

		private void Fox(Transform at, TextMeshProUGUI like)
		{
			Pic("Bar", at, s_bar, FX, FY, 1640f, 112f, Color.white); Transform bar = at;
			GameObject g = RivalCard.Box("Top3", bar, 0f, 0f, WIDE, 60f); strip = g.AddComponent<CanvasGroup>(); strip.alpha = 0f; at = g.transform; Pic("Strip", at, s_air[3], FX, FY, 1640f, 50f, Color.white); flag = Pic("Flag", at, s_flag, FX + 24f, FY, 580f, 44f, Green);
			lap = Text(at, like, "Lap", " ", FX + 270f, 240f, 25f, FY + 22f, TextAlignmentOptions.Top, Color.white, false); Text(at, like, "Top3", "TOP 3", FX + 614f, 140f, 25f, FY + 22f, TextAlignmentOptions.Top, Gold, false);
			topPlace = new Word[3]; topName = new Word[3];
			for (int i = 0; i < 3; i++) { topPlace[i] = Text(at, like, "TopPlace", (i + 1).ToString(CultureInfo.InvariantCulture), 0f, 40f, 23f, FY + 22f, TextAlignmentOptions.TopLeft, Dim, false); topName[i] = Text(at, like, "TopName", " ", 0f, 300f, 23f, FY + 22f, TextAlignmentOptions.TopLeft, Color.white, false); }
			g = RivalCard.Box("LapTab", bar, 0f, 0f, WIDE, 70f); tab = g.AddComponent<CanvasGroup>(); at = g.transform; float tx = FX + 452f; Pic("Tab", at, s_air[0], tx, FY - 1f, 736f, 50f, Color.white); tabLight = Pic("Light", at, s_air[1], tx, FY - 1f, 736f, 50f, Green); flagWings = Pic("Wings", at, s_air[2], tx, FY - 1f, 736f, 50f, Green);
			tabLap = Stretch(Text(at, like, "TabLap", " ", tx + 208f, 320f, 25f, FY + 23f, TextAlignmentOptions.Top, Color.white, false), 1.2f, true); at = bar;
			Queue(at, like, FX + 28f, FY + 49f, 1410f, 56f); g.transform.SetAsLastSibling(); Series(at, FX + 1537f, FY + 62f, 170f, 100f);
			first = Pic("First", cells[0].rect.parent, s_air[4], 3000f, 8f, 140f, 40f, Color.white).rectTransform; firstAt = 160f;
		}
		private void Fox20(Transform at, TextMeshProUGUI like)
		{
			Color white = Color.white, grey = new Color32(120, 122, 126, 255);
			Pic("Back", at, s_tnt[2], -1000f, 5f, WIDE + 2000f, 58f, white); Pic("Back2", at, s_tnt[2], -1000f, 63f, 1262f, 48f, white); Pic("Back3", at, null, 262f, 63f, WIDE + 738f, 48f, new Color32(8, 9, 11, 150)); Pic("Edge", at, null, -1000f, 0f, WIDE + 2000f, 6f, new Color32(238, 238, 240, 255)); Pic("Line", at, null, 262f, 62f, WIDE + 738f, 2f, grey); Pic("Edge2", at, null, -1000f, 111f, WIDE + 2000f, 1f, grey);
			Series(at, 141f, 58f, 178f, 90f); flag = Pic("Flag", at, null, 262f, 11f, 226f, 46f, Lime); lap = Theirs(Text(at, like, "Lap", " ", 262f, 226f, 27f, 34f, TextAlignmentOptions.Top, Ink, false), like, false); lap2 = Theirs(Text(at, like, "Lap2", " ", 262f, 226f, 21f, 45f, TextAlignmentOptions.Top, Ink, false), like, true);
			string name = EventName(true);
			Word w = Theirs(Text(at, like, "Race", name == "" ? " " : name, 520f, 1070f, 27f, 34f, TextAlignmentOptions.Top, white, false), like, false); if (name.Length > 52) w.size = 21f;
			Queue(at, like, 262f, 64f, WIDE - 262f, 47f); Sponsor(at, 1740f, 34f, 250f, 44f);
		}
		private void Espn(Transform at, TextMeshProUGUI like)
		{
			Color black = new Color32(9, 9, 11, 248), line = new Color32(214, 84, 36, 255);
			Pic("Back", at, null, -1000f, 0f, WIDE + 2000f, 116f, black); Pic("Line", at, null, -1000f, 62f, WIDE + 2000f, 3f, line); Pic("Line2", at, null, -1000f, 113f, WIDE + 2000f, 3f, line);
			Pic("Chequer", at, s_chequer, 0f, 20f, 300f, 22f, Color.white); Series(at, 405f, 31f, 170f, 52f); flag = Pic("Flag", at, s_plate, 514f, 18f, 46f, 26f, Green);
			lap = Text(at, like, "Lap", " ", 576f, 240f, 24f, 31f, TextAlignmentOptions.TopLeft, Color.white, false); Pic("Lead", at, s_lead, 790f, 6f, 480f, 52f, Color.white);
			Text(at, like, "Leader", "LEADER:", 830f, 130f, 24f, 31f, TextAlignmentOptions.TopLeft, Color.white, true); leadPlate = Pic("LeadPlate", at, s_slant, 946f, 9f, 72f, 44f, Color.white);
			leadNumber = Pic("LeadNumber", at, null, 957f, 13f, 50f, 36f, Color.white); leadBox = new Rect(957f, 13f, 50f, 36f); leadNumber.enabled = false; leadName = Text(at, like, "LeadName", " ", 1026f, 240f, 24f, 31f, TextAlignmentOptions.TopLeft, Color.white, true);
			Queue(at, like, 0f, 65f, WIDE, 48f);
			leadSize = 24f; leadRoom = 218f; Sponsor(at, 1430f, 31f, 230f, 48f); key = RivalCard.Box("Key", at, 1610f, 0f, 260f, 60f); Pic("KeyMark", key.transform, null, 0f, 20f, 18f, 22f, new Color32(250, 205, 20, 255)); Text(key.transform, like, "KeyText", "IN THE CHASE", 28f, 230f, 22f, 31f, TextAlignmentOptions.TopLeft, Color.white, true); key.SetActive(false);
		}
		private void Sponsor(Transform at, float mx, float my, float w, float h)
		{
			place = new Rect(mx, my, w, h); brand = RivalCard.Box("Brand", at, 0f, 0f, 10f, 10f).AddComponent<RawImage>(); brand.raycastTarget = false; brand.enabled = false;
			string names; brands = HudLogos.Some(12, out names); brandFor = H5Horsepower.Horsepower.SponsorTime; Entrypoint.Log("ticker: brands " + names + ", " + brandFor + " s each");
		}
		private static void AirArt()
		{
			if (s_air != null && Array.TrueForAll(s_air, q => q != null)) return;
			int[] z = { 1472, 100, 1472, 100, 1472, 100, 3280, 100, 280, 80, 3840, 264, 1260, 264, 96, 44 }; byte[][] r = HudArt.Read("HudAir.bin", z); Sprite[] s = new Sprite[r.Length];
			for (int i = 0; i < r.Length; i++) s[i] = Cut(r[i], z[i * 2], z[i * 2 + 1], "H5TickerAir" + i, 0f); s_air = s;
		}
		private static string EventName(bool track)
		{
			try
			{
				IEventInfo e = MGIOptionsHub.GetGlobal().GetEventInfo(); string name = e == null || e.eventName == null ? "" : e.eventName.Replace("<", "").Trim(), at = !track || e == null || e.track == null || e.track.fullName == null ? "" : e.track.fullName.Replace("<", "").Trim();
				return (name == "" || string.Equals(name, at, StringComparison.OrdinalIgnoreCase) ? at : at == "" ? name : name + " at " + at).ToUpperInvariant();
			}
			catch (Exception ex) { Entrypoint.Log("ticker: no race name: " + ex.Message); return ""; }
		}
		private void Speed08(Transform at, TextMeshProUGUI like)
		{
			Color white = Color.white; Pic("Bar", at, s_air[5], 0f, 0f, WIDE, 132f, white); Queue(at, like, 0f, 73f, 1352f, 45f); Pic("End", at, s_air[6], 1290f, 0f, 630f, 132f, white);
			Series(at, 1465f, 78f, 230f, 96f); Sponsor(at, 487f, 47f, 190f, 42f); lap = Stretch(Text(at, like, "Lap", " ", 632f, 280f, 25f, 50f, TextAlignmentOptions.TopLeft, white, true), 1.18f, false);
			dashes = new Image[7]; for (int i = 0; i < 7; i++) dashes[i] = Pic("Dash" + i, at, s_air[7], 924f + i * 47f, 39f, 48f, 22f, white);
			string name = EventName(false); firstText = Stretch(Text(cells[0].rect.parent, like, "First", (name == "" ? "" : name + " ") + "RUNNING ORDER", 3000f, 900f, 26f, 22.5f, TextAlignmentOptions.TopLeft, Ink, true), 1.18f, false);
			first = firstText.t.rectTransform; firstAt = 60f;
		}
		private static void TntArt()
		{
			if (s_tnt != null && Array.TrueForAll(s_tnt, q => q != null)) return;
			int[] z = { 176, 176, 176, 176, 8, 96, 1400, 240, 1800, 248, 3840, 144, 72, 124, 80, 80 }; float[] side = { 0f, 0f, 0f, 24f, 24f, 0f, 0f, 0f }; byte[][] r = HudArt.Read("HudTnt.bin", z); Sprite[] s = new Sprite[r.Length];
			for (int i = 0; i < r.Length; i++) s[i] = i == 3 || i == 4 ? Cut(r[i], z[i * 2], z[i * 2 + 1], "H5TickerTnt" + i, z[i * 2] - side[i] - 16f, side[i]) : Cut(r[i], z[i * 2], z[i * 2 + 1], "H5TickerTnt" + i, 0f);      // 2001 and 2004: only the right end is stretched
			s_tnt = s;
		}
		private void Tnt(Transform at, TextMeshProUGUI like)
		{
			Color white = Color.white, thin = new Color32(205, 207, 210, 255); TextAlignmentOptions left = TextAlignmentOptions.TopLeft, mid = TextAlignmentOptions.Top;
			if (style == TNT01)
			{
				Pic("Bar", at, s_tnt[3], 0f, 0f, WIDE + 1000f, 120f, white); lap = Text(at, like, "Lap", " ", 150f, 240f, 24f, 24f, left, new Color32(236, 232, 190, 255), false); flag = Pic("Flag", at, s_tnt[7], 386f, 16f, 17f, 17f, Green);
				Text(at, like, "Mph", "MPH", 206f, 90f, 26f, 96f, left, white, false); Queue(at, like, 300f, 40f, WIDE - 300f, 74f); Pic("Ring", at, s_tnt[1], 50f, 16f, 84f, 84f, new Color32(255, 240, 150, 255)); Series(at, 92f, 58f, 58f, 44f); Sponsor(at, 1660f, 20f, 220f, 34f); return;
			}
			if (style == TNT04)
			{
				Pic("Bar", at, s_tnt[4], 0f, 0f, WIDE + 1000f, 124f, white); Series(at, 108f, 26f, 76f, 30f); lap = Text(at, like, "Lap", " ", 170f, 190f, 23f, 27f, left, white, true); flag = Pic("Flag", at, s_slant, 360f, 13f, 34f, 28f, Green);
				Text(at, like, "Head", "INTERVALS", 450f, 180f, 23f, 27f, mid, white, true); Queue(at, like, 84f, 47f, WIDE - 84f, 68f); brandBack = Pic("SponsorBack", at, s_plate, 1490f, 2f, 230f, 40f, Color.white); Sponsor(at, 1605f, 22f, 200f, 32f); return;
			}
			if (style == TNT13)
			{
				Pic("Upper", at, s_tnt[2], -1000f, 0f, WIDE + 2000f, 46f, white); Pic("Rule", at, null, 519f, 0f, 2f, 46f, thin); Pic("Outer", at, s_tnt[2], -1000f, 46f, 1000f, 72f, white); Pic("Outer2", at, s_tnt[2], WIDE, 46f, 1000f, 72f, white); Pic("Bar", at, s_tnt[5], 0f, 46f, WIDE, 72f, white);
				under = Pic("Glow", at, null, 158f, 114f, 1366f, 3f, Green); flag = Pic("Flag", at, s_tnt[6], 1541f, 50f, 38f, 64f, Green); Text(at, like, "Leader", "CURRENT LEADER:", 520f, 230f, 21f, 63f, left, Gold, false);
				leadPlate = Pic("LeadPlate", at, s_plate, 742f, 50f, 54f, 26f, white); leadNumber = Pic("LeadNumber", at, null, 746f, 52f, 46f, 22f, white); leadBox = new Rect(746f, 52f, 46f, 22f); leadNumber.enabled = false; leadName = Text(at, like, "LeadName", " ", 808f, 400f, 21f, 63f, left, white, false); leadSize = 21f; leadRoom = 420f;
				lapHead = Text(at, like, "LapHead", "LAP", 1600f, 160f, 21f, 66f, mid, white, false); lap = Text(at, like, "Lap", " ", 1600f, 160f, 25f, 95f, mid, white, false); Queue(at, like, 176f, 80f, 1346f, 34f); Pic("Ring", at, s_tnt[1], 1794f, 40f, 84f, 84f, white); Series(at, 1836f, 82f, 58f, 44f); Sponsor(at, 270f, 23f, 260f, 38f); return;
			}
			Pic("Upper", at, s_tnt[2], -1000f, 0f, WIDE + 2000f, 54f, new Color(1f, 1f, 1f, 0.9f)); Pic("Rule", at, null, 429f, 0f, 2f, 54f, thin); Pic("Band", at, s_tnt[2], -1000f, 57f, WIDE + 2000f, 46f, white); Pic("Line", at, null, -1000f, 54f, WIDE + 2000f, 3f, thin); Pic("Line2", at, null, -1000f, 103f, WIDE + 2000f, 3f, thin);
			lap = Text(at, like, "Lap", " ", 120f, 200f, 26f, 80f, TextAlignmentOptions.TopRight, white, false); flag = Pic("Flag", at, s_plate, 336f, 66f, 44f, 28f, Green); Queue(at, like, 474f, 58f, WIDE - 474f, 44f);
			Pic("Ring", at, s_tnt[style == TNT07 ? 0 : 1], 386f, 36f, 88f, 88f, white); Series(at, 430f, 80f, 60f, 46f); Sponsor(at, 270f, 27f, 260f, 42f);
			if (style != TNT09) return;
			Pic("OwnEdge", at, null, 60f, 109f, 322f, 32f, thin); Pic("OwnBack", at, s_tnt[2], 62f, 111f, 318f, 28f, white); ownNumber = Pic("OwnNumber", at, null, 72f, 113f, 50f, 24f, white); ownNumber.preserveAspect = true; ownNumber.enabled = false; ownPlace = Text(at, like, "Own", " ", 136f, 240f, 20f, 125f, left, white, false);
		}
		private Transform Layer(Transform at, float x, float y, float w, float h)
		{
			GameObject cars_ = RivalCard.Box("Cars", at, x, y, w, h); Canvas own = cars_.AddComponent<Canvas>(), over = holder.GetComponentInParent<Canvas>();      // a canvas of its own: only the cars are drawn anew while they run, not the whole display
			own.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
			if (over != null) { own.additionalShaderChannels |= over.rootCanvas.additionalShaderChannels; own.referencePixelsPerUnit = over.rootCanvas.referencePixelsPerUnit; }
			return cars_.transform;
		}
		private void Queue(Transform at, TextMeshProUGUI like, float x, float y, float w, float h)
		{
			GameObject cars_ = Layer(at, x, y, w, h).gameObject;
			GameObject v = RivalCard.Box("View", cars_.transform, 0f, 0f, w, h); v.AddComponent<RectMask2D>(); view = w; this.x = 30f; s_shapes.Clear(); cells = new Cell[CELLS];
			for (int i = 0; i < CELLS; i++)
			{
				Cell c = cells[i] = new Cell(); c.go = RivalCard.Box("Car", v.transform, 0f, 0f, 400f, h); c.rect = (RectTransform)c.go.transform; Transform a = c.rect;
				if (style >= FOX01) NewCell(c, a, like);
				else if (style == FOX)
				{
					c.box = c.plate = Pic("Plate", a, s_plate, 0f, 8f, 100f, 40f, Color.white); c.number = Pic("Number", a, null, 0f, 10f, 62f, 36f, Color.white);
					c.place = Theirs(Text(a, like, "Place", " ", 0f, 60f, 28f, 28f, TextAlignmentOptions.TopLeft, Color.white, false), like, false); c.name = Theirs(Text(a, like, "Name", " ", 0f, 320f, 28f, 28f, TextAlignmentOptions.TopLeft, Color.white, false), like, false);
				}
				else if (style == SPD)
				{
					c.box = Pic("Box", a, null, 0f, 5f, 52f, 35f, White); c.plate = Pic("Plate", a, s_plate, 58f, 3f, 62f, 39f, Color.white); c.number = Pic("Number", a, null, 61f, 6f, 56f, 33f, Color.white);
					c.place = Stretch(Text(a, like, "Place", " ", 0f, 52f, 24f, 22.5f, TextAlignmentOptions.Top, Ink, true), 1.15f, true); c.name = Stretch(Text(a, like, "Name", " ", look.name, 320f, 26f, 22.5f, TextAlignmentOptions.TopLeft, Ink, true), 1.18f, false);
				}
				else if (style == FOX20)
				{
					c.back = Pic("Field", a, s_tnt[2], 0f, 0f, 318f, 47f, Color.white); c.box = Pic("Rule", a, null, 300f, 0f, 2f, 47f, new Color32(120, 122, 126, 255)); c.plate = Pic("Plate", a, s_plate, 46f, 6f, 66f, 35f, Color.white); c.plate.enabled = false; c.number = Pic("Number", a, null, 50f, 8f, 58f, 31f, Color.white);
					c.digits = Text(a, like, "Digits", " ", 40f, 66f, 31f, 23.5f, TextAlignmentOptions.Top, Color.white, true);
					c.place = Theirs(Text(a, like, "Place", " ", 2f, 40f, 24f, 23.5f, TextAlignmentOptions.Top, Color.white, false), like, true); c.name = Theirs(Text(a, like, "Name", " ", look.name, 320f, 27f, 23.5f, TextAlignmentOptions.TopLeft, Color.white, false), like, true);
				}
				else if (style == TNT01)
				{
					c.box = c.plate = Pic("Plate", a, s_tnt[7], 54f, 0f, 38f, 38f, Color.white); c.number = Pic("Number", a, null, 58f, 7f, 30f, 24f, Color.white);
					c.place = Text(a, like, "Place", " ", 0f, 50f, 25f, 19f, TextAlignmentOptions.Top, Color.white, false); c.name = Text(a, like, "Name", " ", 106f, 320f, 26f, 19f, TextAlignmentOptions.TopLeft, Color.white, false); c.gap = Text(a, like, "Gap", " ", 106f, 160f, 25f, 57f, TextAlignmentOptions.TopLeft, Color.white, false);
				}
				else if (style == TNT04)
				{
					c.back = Pic("Mark", a, null, 106f, 3f, 100f, 30f, new Color32(240, 206, 24, 255)); c.back.enabled = false; c.box = Pic("Box", a, s_slant, 0f, 3f, 52f, 30f, new Color32(16, 18, 26, 255)); c.plate = Pic("Plate", a, s_slant, 48f, 3f, 66f, 30f, Color.white); c.number = Pic("Number", a, null, 57f, 5f, 48f, 26f, Color.white);
					c.place = Text(a, like, "Place", " ", 0f, 52f, 24f, 18f, TextAlignmentOptions.Top, Color.white, true); c.name = Text(a, like, "Name", " ", 120f, 320f, 25f, 18f, TextAlignmentOptions.TopLeft, Color.white, true); c.gap = Text(a, like, "Gap", " ", 120f, 160f, 24f, 53f, TextAlignmentOptions.TopLeft, Color.white, true);
				}
				else if (style != ESPN)
				{
					bool t13 = style == TNT13; float top = t13 ? 4f : 7f, high = t13 ? 27f : 30f, mid = t13 ? 17.5f : 22f, size = t13 ? 24f : 26f;
					if (!t13) { c.back = Pic("Mine", a, s_plate, 112f, 4f, 100f, 36f, new Color32(238, 238, 238, 255)); c.back.enabled = false; }
					c.box = Pic("Box", a, s_plate, 0f, top, 46f, high, White); c.plate = Pic("Plate", a, s_plate, 48f, top, 58f, high, Color.white); c.number = Pic("Number", a, null, 52f, top + 2f, 50f, high - 4f, Color.white);
					c.place = Text(a, like, "Place", " ", 0f, 46f, size - 2f, mid, TextAlignmentOptions.Top, Ink, false); c.name = Text(a, like, "Name", " ", look.name, 320f, size, mid, TextAlignmentOptions.TopLeft, Color.white, false); c.gap = Text(a, like, "Gap", " ", look.name, 160f, size, mid, TextAlignmentOptions.TopLeft, Color.white, false);
				}
				else
				{
					c.back = Pic("Mine", a, null, 110f, 0f, 100f, 47f, new Color32(250, 205, 20, 255)); c.back.enabled = false; c.box = Pic("Box", a, s_slant, 0f, 2f, 58f, 44f, White); c.plate = Pic("Plate", a, s_slant, 48f, 2f, 78f, 44f, Color.white); c.number = Pic("Number", a, null, 62f, 6f, 50f, 36f, Color.white);
					c.place = Text(a, like, "Place", " ", 0f, 57f, 25f, 24f, TextAlignmentOptions.Top, Ink, true); c.name = Text(a, like, "Name", " ", 134f, 320f, 27f, 24f, TextAlignmentOptions.TopLeft, Color.white, true); c.gap = Text(a, like, "Gap", " ", 134f, 160f, 27f, 24f, TextAlignmentOptions.TopLeft, Color.white, true);
				}
				RectTransform q = c.number.rectTransform; c.box0 = new Rect(q.anchoredPosition.x, -q.anchoredPosition.y, q.sizeDelta.x, q.sizeDelta.y); c.number.enabled = false;
			}
		}
	}
}
