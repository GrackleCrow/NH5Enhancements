// NH5 Enhancements - setting Position Counter > NASCAR '15 / Ignition (2026-12-27, tester
// ). NASCAR '15 (tester's picture: "the screen only shows the leader, the car infront, and the car behind"): four silver rows at the top right, place, last name and the time to him, red + ahead of
// you, green - behind you, your own row red. Ignition: seven cars with yours in the middle, a table, place, number, colour stripe, name, gap in seconds, yours on a darker row. Only the arrangement is theirs: number pictures and font are Heat 5's own.
// It hangs on the game's counter (VSInGamePosition): shown when the game shows it, in its place. Both stand at the top right (tester). In split screen the counter stays.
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
	internal static class RunningOrder
	{
		private const int FIFTEEN = 2, IGNITION = 3, ROWS = 7;                                // Horsepower.Position
		private const float EVERY = 0.25f, W15 = 400f;
		private static readonly Color Silver = new Color(0.86f, 0.89f, 0.92f, 0.86f), Red = new Color(0.8f, 0.09f, 0.11f, 0.95f), Ink = new Color(0.17f, 0.19f, 0.22f), Ahead = new Color(0.82f, 0.08f, 0.1f), Behind = new Color(0.05f, 0.55f, 0.16f);
		private static readonly Color Mine = new Color(0.03f, 0.07f, 0.15f, 0.82f), Faint = new Color(0.03f, 0.07f, 0.15f, 0.48f), Head = new Color(0.03f, 0.07f, 0.15f, 0.72f), Cell = new Color(0.02f, 0.04f, 0.08f, 0.45f);

		private sealed class Line { public GameObject go; public Image back, field, number, stripe; public TextMeshProUGUI place, name, gap; public int car = -1; public CarEntry entry; public bool mine, first = true; }
		private sealed class Board
		{
			public VSInGamePosition owner; public GameObject go; public RectTransform rect; public int style, level; public Line[] lines; public readonly List<TextMeshProUGUI> texts = new List<TextMeshProUGUI>();
			public Graphic[] own; public bool hidden; public float next, scan; public bool filled;
			public readonly List<Component> timers = new List<Component>(); public Component goal;
		}
		// on the counter: the list goes when the counter goes
		private sealed class Follower : MonoBehaviour
		{
			internal GameObject list;
			private void OnDisable() { if (list != null) list.SetActive(false); }
			private void OnDestroy() { if (list != null) Destroy(list); }
		}

		// one list for every counter: the caution screen has one of its own, and for some frames both run. With only the last one known (until 1.6-test21) each of them made a new list every frame and the lists
		// before it were forgotten: one stayed on the screen for the rest of the race (2026-12-27, tester's clip: 40th in the list, 25th in the race)
		private static readonly List<Board> s_boards = new List<Board>();
		private static Board Of(VSInGamePosition owner)
		{
			Board b = null;
			for (int i = s_boards.Count - 1; i >= 0; i--)
			{
				if (s_boards[i].owner == null) { if (s_boards[i].go != null) UnityEngine.Object.Destroy(s_boards[i].go); s_boards.RemoveAt(i); }
				else if (s_boards[i].owner == owner) b = s_boards[i];
			}
			return b;
		}
		// from the yellow to the green the caution screens have a box right below the counter: Heat 5's own, small one stays
		private static bool Yellow() { MGIGameMaster gm = MGIGameMaster.GetGlobal(); if (gm == null) return false; int f = (int)gm.GetRaceFlag(); return f >= 0 && f < (int)PhysType.RaceFlag.RF_GREEN; }

		private static int s_errors, s_told; private static float s_split = -99f;
		private static readonly LCarStats s_stats = new LCarStats();
		private static Sprite s_shade;

		public static void Install(Harmony h)
		{
			System.Reflection.MethodInfo up = AccessTools.Method(typeof(VSInGamePosition), "Update");
			if (up == null || AccessTools.Field(typeof(VSInGamePosition), "m_pos") == null || AccessTools.Field(typeof(VSInGamePosition), "m_viewport_idx") == null) { Entrypoint.Log("running order: position counter not as expected - it stays as it is"); return; }
			h.Patch(up, null, new HarmonyMethod(typeof(RunningOrder), "AfterUpdate"));
			// the two lists of the caution screens: laps down in a column of its own
			foreach (Type t in new Type[] { typeof(LeaderRowController), typeof(SummaryRowController) })
			{
				System.Reflection.MethodInfo row = AccessTools.Method(t, "SetInformation");
				if (row == null || AccessTools.Field(t, "m_lap") == null) Entrypoint.Log("running order: " + t.Name + " not as expected - no OFF and OUT there"); else h.Patch(row, null, new HarmonyMethod(typeof(RunningOrder), "AfterRow"));
			}
		}

		private static void AfterRow(string driverName, bool is_focus, TextMeshProUGUI ___m_lap)
		{
			try
			{
				CarList l = CarList.GetGlobal(); if (is_focus || l == null || ___m_lap == null || string.IsNullOrEmpty(driverName)) return;
				for (int i = 0; i < l.Count(); i++) if (l[i] != null && l[i].driver_name == driverName) { string off = AiDnf.Off(i); if (off != null) ___m_lap.text = off; return; }
			}
			catch (Exception ex) { if (s_errors++ < 3) Entrypoint.Log("running order: caution list: " + ex); }
		}

		// every frame while the game shows its counter
		private static void AfterUpdate(VSInGamePosition __instance, TextMeshProUGUI ___m_pos, int ___m_viewport_idx)
		{
			int style = H5Horsepower.Horsepower.Position;
			if (___m_viewport_idx != 0) { s_split = Time.unscaledTime; return; }
			Board b = Of(__instance);
			if (style < FIFTEEN || s_errors > 3) { if (b != null) Back(b); return; }
			try
			{
				if (b == null || b.go == null || b.style != style)
				{
					if (b != null) { Back(b); if (b.go != null) UnityEngine.Object.Destroy(b.go); s_boards.Remove(b); }
					b = Make(__instance, ___m_pos, style); s_boards.Add(b);
				}
				if (Time.unscaledTime - s_split < 1f || Yellow()) { Back(b); return; }
				Place(b);
				if (Time.unscaledTime >= b.next || Time.unscaledTime < b.next - 1f) { b.next = Time.unscaledTime + EVERY; b.filled = Fill(b); }
				if (!b.filled) { Back(b); return; }
				if (!b.go.activeSelf) { b.go.SetActive(true); b.level = 0; }
				if (b.level < 5) Level(b);
				b.hidden = true;
				foreach (Graphic g in b.own) if (g != null) g.canvasRenderer.SetAlpha(0f);           // the game's counter is not drawn, but still runs
			}
			catch (Exception ex)
			{
				s_errors++; Entrypoint.Log("running order failed" + (s_errors > 3 ? " (off now, Heat 5's counter stays)" : "") + ": " + ex);
				if (b != null) try { Back(b); } catch (Exception) { }
			}
		}

		// Heat 5's own counter again
		private static void Back(Board b)
		{
			if (b.go != null && b.go.activeSelf) b.go.SetActive(false);
			if (!b.hidden) return;
			b.hidden = false;
			foreach (Graphic g in b.own) if (g != null) g.canvasRenderer.SetAlpha(1f);
		}

		// below the career goal and the online clock when the game shows them
		private static void Place(Board b)
		{
			if (Time.unscaledTime >= b.scan)
			{
				b.scan = Time.unscaledTime + 3f; b.timers.Clear(); b.goal = null;      // the game makes its displays one by one
				Canvas c = b.owner.GetComponentInParent<Canvas>(); Transform top = c == null ? b.owner.transform.root : c.rootCanvas.transform;
				b.timers.AddRange(top.GetComponentsInChildren<VSSessionTimer>(true)); b.timers.AddRange(top.GetComponentsInChildren<VSMultiplayerRaceTimeLimit>(true));
				foreach (VSInGameGoalPosition g in top.GetComponentsInChildren<VSInGameGoalPosition>(true)) if (b.goal == null || g.gameObject.activeInHierarchy) b.goal = g;
			}
			float y = 50f;
			if (Up(b.goal)) { TextMeshProUGUI t = b.goal.GetComponentInChildren<TextMeshProUGUI>(); if (t != null) y = 145f; }      // its text is switched off outside a career
			foreach (Component p in b.timers) if (Shown(p)) y = 215f;
			if (b.rect.anchoredPosition.y != -y) b.rect.anchoredPosition = new Vector2(-100f, -y);
		}
		// the clocks are always switched on; what they show hangs below "Root", and that is off in a race over laps (the list stood 165 lower than it should until 1.6-test21)
		private static bool Shown(Component c) { if (!Up(c)) return false; Transform r = c.transform.Find("Root"); return r == null || r.gameObject.activeInHierarchy; }
		private static bool Up(Component c) { return c != null && c.gameObject.activeInHierarchy; }

		private static bool Fill(Board b)
		{
			MGIGameMaster gm = MGIGameMaster.GetGlobal(); CarList l = CarList.GetGlobal();
			int me = gm == null || l == null ? -1 : gm.GetFocusCar(0); if (me < 0) return false;
			LPlaceList p; PhysDLL.LMPhysicsGetPlaceList(out p);
			if (p.car_by_place == null) return false;
			int n = Math.Min(p.cnt, p.car_by_place.Length), at = -1;
			for (int i = 0; i < n; i++) if (p.car_by_place[i] == me) at = i;
			if (at < 0) return false;
			LAheadBehindList a; PhysDLL.LMPhysicsGetAheadBehindList(out a, 0);
			LAheadBehindElement[] near = a.elem; float mine = Leader(me);
			int rows = b.lines.Length, from = b.style == IGNITION ? Math.Max(0, Math.Min(at - ROWS / 2, n - ROWS)) : Math.Max(1, Math.Min(at - 1, n - 3));      // NASCAR '15: the leader, then the three cars around you
			for (int k = 0; k < rows; k++)
			{
				Line r = b.lines[k]; int place = b.style == IGNITION ? from + k : k == 0 ? 0 : from + k - 1, car = place < n ? p.car_by_place[place] : -1;
				bool on = car >= 0 && car < l.Count() && l[car] != null;
				if (r.go.activeSelf != on) { r.go.SetActive(on); b.level = Math.Min(b.level, 4); }
				if (!on) { r.car = -1; continue; }
				Set(r.place, (place + 1).ToString(CultureInfo.InvariantCulture));
				if (r.car != car || r.entry != l[car]) { r.car = car; r.entry = l[car]; Who(b, r, l); }
				if (r.first || r.mine != (car == me)) { r.first = false; r.mine = car == me; Paint(b, r); }
				string sign = b.style == FIFTEEN && place > at ? "-" : "+";
				Set(r.gap, car == me ? "" : AiDnf.Off(car) ?? Gap(near, car, mine, sign, b.style == FIFTEEN ? "0.00" : "0.0"));
				if (b.style == FIFTEEN) { Color c = place > at ? Behind : Ahead; if (r.gap.color != c) r.gap.color = c; }
			}
			if ((s_told & (1 << b.style)) == 0)
			{
				s_told |= 1 << b.style; string s = "";
				foreach (Line r in b.lines) if (r.car >= 0) s += (s == "" ? "" : ", ") + r.place.text + " " + r.name.text + " " + r.gap.text;
				Entrypoint.Log("running order: " + (b.style == IGNITION ? "Ignition" : "NASCAR '15") + " on, " + n + " cars: " + s);
			}
			return true;
		}
		private static void Set(TextMeshProUGUI t, string s) { if (t.text != s) t.text = s; }

		// the game's own times: exact for the two cars before and behind you, else both cars' time to the leader. Below 0 = laps
		private static string Gap(LAheadBehindElement[] near, int car, float mine, string sign, string form)
		{
			if (near != null) foreach (LAheadBehindElement e in near) if (e.car_idx == car) return Say(e.time_from_focus_car, sign, form);
			float his = Leader(car), laps = Math.Min(his, 0f) - Math.Min(mine, 0f);
			return Math.Abs(laps) > 0.5f ? Say(-Math.Abs(laps), sign, form) : his < 0f ? "" : Say(Math.Abs(his - mine), sign, form);      // both a lap down: not known
		}
		private static string Say(float t, string sign, string form) { return t < -0.5f ? sign + ((int)(-t + 0.5f)).ToString(CultureInfo.InvariantCulture) + "L" : t > 0.01f && t < 999f ? sign + t.ToString(form, CultureInfo.InvariantCulture) : ""; }
		private static float Leader(int car) { PhysDLL.LMPhysicsGetCarStats(s_stats, car); return s_stats.time_from_leader; }

		private static void Who(Board b, Line r, CarList l)
		{
			string full = Clean(r.entry, r.car);
			if (b.style == FIFTEEN)
			{
				string last = Last(full);
				for (int i = 0; i < l.Count(); i++) if (i != r.car && l[i] != null && last != full && Last(Clean(l[i], i)) == last) { last = full; break; }      // both Busches
				Set(r.name, last); return;
			}
			Set(r.name, full.ToUpperInvariant());
			Sprite s = null; Color c = Color.white;
			try { ICarAppearance a = CarAppearanceManager.GetCarAppearance(r.entry.passport.appearance_id); if (a != null) s = a.car_number_sprite; c = CardTag.LookOf(s).color; }
			catch (Exception ex) { Entrypoint.Log("running order: number picture of car " + r.car + ": " + ex.Message); }
			r.number.sprite = s; r.number.enabled = s != null; r.stripe.color = c;
		}
		internal static string Clean(CarEntry e, int car) { string n = e == null || string.IsNullOrEmpty(e.driver_name) ? "" : e.driver_name.Replace("<", "").Trim(); return n == "" ? "Car " + car : n; }

		// "Martin Truex Jr." -> "Truex Jr."
		internal static string Last(string full)
		{
			string[] w = full.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); int i = w.Length - 1;
			if (i < 1) return full;
			string z = w[i].TrimEnd('.').ToUpperInvariant();
			return i > 1 && (z == "JR" || z == "SR" || z == "II" || z == "III" || z == "IV") ? w[i - 1].TrimEnd(',') + " " + w[i] : w[i];
		}

		private static void Paint(Board b, Line r)
		{
			if (b.style == FIFTEEN) { r.back.color = r.mine ? Red : Silver; r.place.color = r.name.color = r.mine ? Color.white : Ink; }
			else r.back.color = r.mine ? Mine : Faint;
		}

		// TMP puts its own settings back when a text is switched on for the first time, and the font stands too high in its line: set again, then centred on a digit as it is drawn
		private static void Level(Board b)
		{
			b.level++;
			foreach (TextMeshProUGUI t in b.texts)
			{
				if (t == null || !t.gameObject.activeInHierarchy) continue;
				float size = b.style == IGNITION ? (t.name.StartsWith("Head", StringComparison.Ordinal) ? 17f : 21f) : 25f;
				t.enableAutoSizing = false; t.fontSize = size; t.enableWordWrapping = false; t.alignment = t.name.EndsWith("Gap", StringComparison.Ordinal) ? TextAlignmentOptions.TopRight : t.name == "Place" || t.name == "HeadMid" ? TextAlignmentOptions.Top : TextAlignmentOptions.TopLeft;
				float y; if (t.name.StartsWith("Head", StringComparison.Ordinal)) { if (Middle(t, out y)) Put(t, y); }
			}
			foreach (Line r in b.lines)
			{
				float y; if (!r.go.activeInHierarchy || !Middle(r.place, out y)) continue;
				Put(r.place, y); Put(r.name, y); Put(r.gap, y);              // one size in the whole row; the time may be empty now
			}
		}
		private static void Put(TextMeshProUGUI t, float y) { t.rectTransform.anchoredPosition = new Vector2(t.rectTransform.anchoredPosition.x, y); }
		private static bool Middle(TextMeshProUGUI t, out float y)
		{
			y = 0f; t.ForceMeshUpdate();
			TMP_TextInfo f = t.textInfo; if (f == null || f.characterInfo == null || f.characterCount < 1 || f.characterInfo.Length < 1 || !f.characterInfo[0].isVisible) return false;
			float mid = (f.characterInfo[0].topLeft.y + f.characterInfo[0].bottomLeft.y) * 0.5f;      // from the top edge of the text, its pivot
			y = -((RectTransform)t.transform.parent).rect.height * 0.5f - mid;
			return Math.Abs(mid) < 100f;
		}

		private static Board Make(VSInGamePosition owner, TextMeshProUGUI like, int style)
		{
			Board b = new Board { owner = owner, style = style };
			b.lines = new Line[style == IGNITION ? ROWS : 4];
			b.own = HudNine.Theirs(owner.gameObject);
			bool ign = style == IGNITION; float w = ign ? 430f : W15, high = ign ? 32f : 34f, step = ign ? 32f : 36f, head = ign ? 30f : 0f;
			b.go = RivalCard.Box("H5RunningOrder", owner.transform.parent, 0f, 0f, w, head + step * b.lines.Length); b.go.SetActive(false);
			b.go.transform.SetSiblingIndex(owner.transform.GetSiblingIndex() + 1);
			b.go.AddComponent<LayoutElement>().ignoreLayout = true;
			b.rect = (RectTransform)b.go.transform; b.rect.anchorMin = b.rect.anchorMax = b.rect.pivot = new Vector2(1f, 1f);
			b.rect.anchoredPosition = new Vector2(-100f, -50f);      // where the counter ends
			if (ign)
			{
				Image h = RivalCard.Picture("Header", b.go.transform, 0f, 0f, w, 27f); h.color = Head;
				RivalCard.Picture("Rule", b.go.transform, 0f, 27f, w, 2f).color = new Color(1f, 1f, 1f, 0.85f);
				Text(b, "HeadMid", h.transform, like, 0f, 54f).text = "POS"; Text(b, "HeadMid", h.transform, like, 54f, 56f).text = "CAR"; Text(b, "HeadName", h.transform, like, 134f, 120f).text = "DRIVER"; Text(b, "HeadGap", h.transform, like, 360f, 62f).text = "TIME";
			}
			for (int k = 0; k < b.lines.Length; k++)
			{
				Line r = b.lines[k] = new Line(); r.go = RivalCard.Box("Row" + k, b.go.transform, 0f, head + step * k, w, high); Transform at = r.go.transform;
				r.back = RivalCard.Picture("Back", at, 0f, 0f, w, high);
				if (ign)
				{
					r.back.color = Faint;                                                    // Ignition has none: white letters were lost in front of clouds
					r.field = RivalCard.Picture("Field", at, 54f, 0f, 56f, high); r.field.color = Cell;
					r.number = RivalCard.Picture("Number", at, 57f, 3f, 50f, high - 6f); r.number.preserveAspect = true;
					r.stripe = RivalCard.Picture("Stripe", at, 118f, 5f, 5f, high - 10f);
				}
				else { if (s_shade == null) s_shade = Shade(); r.back.sprite = s_shade; }
				r.place = Text(b, "Place", at, like, 0f, ign ? 54f : 50f); r.name = Text(b, "Name", at, like, ign ? 134f : 58f, 226f);
				r.name.overflowMode = TextOverflowModes.Ellipsis;
				r.gap = Text(b, "Gap", at, like, ign ? 360f : 286f, ign ? 62f : 104f);
			}
			Follower f = owner.GetComponent<Follower>(); if (f == null) f = owner.gameObject.AddComponent<Follower>(); f.list = b.go;
			return b;
		}

		private static TextMeshProUGUI Text(Board b, string name, Transform parent, TextMeshProUGUI like, float x, float w)
		{
			TextMeshProUGUI t = RivalCard.Text(name, parent, like, x, 0f, w, ((RectTransform)parent).rect.height, 24f);
			t.overflowMode = TextOverflowModes.Overflow;
			if (b.style == IGNITION) t.fontStyle = FontStyles.Italic; else { t.fontStyle = FontStyles.Normal; t.fontSharedMaterial = like.font.material; }      // dark letters: without the counter's shadow
			b.texts.Add(t); return t;
		}

		// a little darker towards the bottom
		private static Sprite Shade()
		{
			const int T = 16; Color32[] p = new Color32[T * 4];
			for (int y = 0; y < T; y++) for (int x = 0; x < 4; x++) { byte v = (byte)(205 + 50 * y / (T - 1)); p[y * 4 + x] = new Color32(v, v, v, 255); }
			Texture2D t = new Texture2D(4, T, TextureFormat.RGBA32, false); t.name = "H5RowShade"; t.wrapMode = TextureWrapMode.Clamp; t.hideFlags = HideFlags.HideAndDontSave; t.SetPixels32(p); t.Apply(false, true);
			Sprite s = Sprite.Create(t, new Rect(0f, 0f, 4, T), new Vector2(0.5f, 0.5f)); s.name = t.name; s.hideFlags = HideFlags.HideAndDontSave; return s;
		}
	}
}
