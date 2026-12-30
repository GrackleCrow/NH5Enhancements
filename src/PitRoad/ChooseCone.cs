// NH5 Enhancements - setting Choose Rule and its screen (2026-12-28, tester). The game has no pace laps after a caution: it lines the field up about 10 s before the green.
// So the cone is a screen of its own, between the pit choice (and the replay) and the restart: seen from above, the two lanes fill up beside the painted V in the order of the restart, and in your turn you press
// left or right. The game's step to the restart (OverlayFactory.syf_action, see CautionReplay.BeforeSkip) waits meanwhile, the race runs on under yellow behind the screen.
// Order, lanes and the line-up itself: SegmentRace.cs, SegmentMath.Choose, StartFormation.Lanes. Without the screen (an error, you are out) everybody still chooses, you automatically.
using System;
using System.Collections.Generic;
using MGI;
using MGI.CarManager;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace H5PitRoad
{
	internal sealed class ChooseCone : MonoBehaviour
	{
		public static readonly string[] Labels = { "Off", "2020 All-Star", "All Ovals" }, Keys = { "off", "allstar", "ovals" };
		private const float THINK = 8f, LANES = 162f, HEAD = 46f, LINE = 5f, COLS = 34f, TOP = LANES + HEAD + LINE + COLS, BAR = 56f, DEPTH = 1040f - TOP - BAR, ROW = 46f, WIDE = 520f, MIDDLE = 420f; private const int ORDER = 5002;      // above the cards of the replay
		private static readonly H5AllTracks.SpecialEvents.Format Everywhere = new H5AllTracks.SpecialEvents.Format { name = "choose rule", choose = true };
		private static readonly Color Dark = new Color(0.1f, 0.125f, 0.17f, 0.96f), Navy = new Color(0.11f, 0.17f, 0.25f, 0.88f), Yellow = new Color(0.96f, 0.8f, 0.16f, 1f), Grey = new Color(0.76f, 0.77f, 0.79f, 1f), Ink = new Color(0.13f, 0.13f, 0.14f, 1f);
		private static int s_set = 1, s_errors; private static ChooseCone s_one; private static object s_step; private static bool s_done;

		internal static int Setting { get { return s_set; } }
		internal static void Set(int v) { if (v < 0 || v >= Keys.Length) return; s_set = v; PitRoad.Save(); }
		internal static void Read(string val) { int i = Array.IndexOf(Keys, val); s_set = i < 0 ? 1 : i; }
		internal static void Reset() { s_set = 1; }
		internal static bool Up { get { return s_one != null; } }

		// the format of the race that is set up now, null = the game's own
		internal static H5AllTracks.SpecialEvents.Format Rules()
		{
			H5AllTracks.SpecialEvents.Format f = Chosen(); return f != null || StartFormation.Setting != StartFormation.OLD || MGIOptionsHub.IsMultiplayer() ? f : Before2009;      // the All-Star Races keep their own
		}
		private static readonly H5AllTracks.SpecialEvents.Format Before2009 = new H5AllTracks.SpecialEvents.Format { name = "2000s restarts", old = true };
		private static H5AllTracks.SpecialEvents.Format Chosen()
		{
			H5AllTracks.SpecialEvents.Format f = H5AllTracks.SpecialEvents.Rules();
			if (f != null) return f.choose && s_set == 0 ? new H5AllTracks.SpecialEvents.Format { name = f.name, green = f.green, average = f.average, stop = f.stop } : f;
			if (s_set != 2 || StartFormation.Setting != 0 || MGIOptionsHub.IsMultiplayer()) return null;
			MGIOptionsHub g = MGIOptionsHub.GetGlobal(); IEventInfo e = g == null ? null : g.GetEventInfo();
			return e == null || e.track == null || ((int)e.track.trackType & 3) == 3 ? null : Everywhere;      // 3 = road course
		}

		// this step of the game had the screen, or has it now: the replay is over
		internal static bool Holds(object step) { return ReferenceEquals(s_step, step); }
		// called every frame by the step that goes on to the restart; pc = where it stands (0 = not begun). true = wait
		internal static bool Step(object step, int pc)
		{
			if (pc != 0 || s_errors > 2) return false;
			if (ReferenceEquals(s_step, step)) { if (s_done || s_one == null) return false; s_one.beat = Time.frameCount; return true; }
			try
			{
				List<int> order; float[] taste; int you, left; if (PitLimitLabel.Font == null || !SegmentRace.Restart(out order, out taste, out you, out left)) return false;
				if (s_one != null) Destroy(s_one.gameObject);
				s_step = step; s_done = false; Make(); s_one.beat = Time.frameCount; return true;
			}
			catch (Exception ex) { Fail(ex); return false; }
		}
		private static void Fail(Exception ex) { s_errors++; s_done = true; Say("failed" + (s_errors > 2 ? " (part is off now)" : "") + ": " + ex); if (s_one != null) Destroy(s_one.gameObject); s_one = null; }
		private static void Say(string what) { Entrypoint.Log("choose cone: " + what); }

		// ------------------------------------------------------------------ the screen
		private CanvasGroup group; private Transform root; private TextMeshProUGUI head, line; private float began, next, asked = -1f, ended = -1f; private int beat, shown, you, left, n; private bool ready, chosen;
		private List<int> order; private float[] taste; private int[] want, col, row; private float high; private readonly Image[] spot = new Image[2]; private readonly Image[] bar = new Image[2]; private readonly TextMeshProUGUI[] barText = new TextMeshProUGUI[2];

		private void Update() { try { Run(); } catch (Exception ex) { Fail(ex); } }

		private void Run()
		{
			float now = Time.unscaledTime;
			if (s_done)
			{
				if (ended < 0f) ended = now;
				group.alpha = Mathf.MoveTowards(group.alpha, now - ended > 0.6f ? 0f : 1f, 2.5f * Time.unscaledDeltaTime);      // until the field stands
				if (group.alpha <= 0f || now - ended > 3f) { s_one = null; Destroy(gameObject); }
				return;
			}
			group.alpha = Mathf.MoveTowards(group.alpha, 1f, 5f * Time.unscaledDeltaTime);
			if (Time.frameCount - beat > 60) { Say("the restart is not waiting any more"); s_done = true; return; }
			if (!ready)
			{
				if (now - began < 0.7f) return;                                                      // your answer has reached race control by now
				if (!SegmentRace.Restart(out order, out taste, out you, out left)) { Say("nothing to choose any more"); s_done = true; return; }
				ready = true; Field(); next = now + 0.4f; return;
			}
			if (shown < n)
			{
				if (shown == you && !chosen) { Turn(now); return; }
				if (!chosen && now - began > 1.2f && Accept()) { while (shown < you) Seat(shown++); return; }      // go to your turn
				if (chosen && now - asked > 0.4f && Accept()) { while (shown < n) Seat(shown++); next = now + 0.5f; return; }
				if (now < next) return;
				Seat(shown++); next = now + (chosen ? Mathf.Clamp(2.2f / (n - you), 0.05f, 0.2f) : Mathf.Clamp(3f / you, 0.08f, 0.3f)); if (shown == n) next = now + 1.1f;
				return;
			}
			if (now < next) return;
			for (int p = 0; p < n; p++) SegmentRace.Take(order[p], col[p]);
			Say("you restart in row " + (row[you] + 1) + " " + Side(col[you]) + ", in " + (now - began).ToString("0.0") + " s"); s_done = true;
		}

		private void Field()
		{
			n = order.Count; want = new int[n]; col = new int[n]; row = new int[n]; for (int p = 0; p < n; p++) want[p] = SegmentMath.AUTO;
			SegmentMath.Choose(n, taste, want, col, row); int rows = 0; foreach (int r in row) rows = Math.Max(rows, r + 1); rows += 2; high = Math.Min(ROW, (DEPTH - 10f) / rows); Panels(rows);
			head.text = "The field is choosing in running order. You are " + (you + 1) + " of " + n + ".";
		}

		// your turn: the first free spot of both lanes
		private void Turn(float now)
		{
			if (asked < 0f)
			{
				asked = now;
				for (int c = 0; c < 2; c++) { spot[c] = Cell(c, Free(c), new Color(1f, 0.8f, 0.12f, 0.35f)); Columns(spot[c].transform, (you + 1).ToString(), "Your spot", (Free(c) + 1).ToString(), Mathf.Min(28f, 0.72f * high), Color.white); barText[c].text = "Take Row " + (Free(c) + 1); bar[c].gameObject.SetActive(true); }
				head.text = "Your turn: inside or outside?";
			}
			float over = THINK - (now - asked); line.text = Mathf.CeilToInt(Mathf.Max(0f, over)).ToString();
			for (int c = 0; c < 2; c++) spot[c].color = new Color(1f, 0.8f, 0.12f, 0.3f + 0.2f * Mathf.Sin(now * 6f));
			int way = now - asked < 0.25f ? 0 : Way(); if (way == 0 && over > 0f) return;
			if (way != 0) want[you] = way < 0 ? left : 1 - left;
			SegmentMath.Choose(n, taste, want, col, row); chosen = true; asked = now; next = now + 0.3f;
			for (int c = 0; c < 2; c++) { Destroy(spot[c].gameObject); bar[c].gameObject.SetActive(false); }
			head.text = (way == 0 ? "Your crew chief chose the " : "You restart on the ") + Side(col[you]) + ", row " + (row[you] + 1) + "."; line.text = " "; Seat(shown++);
		}
		private int Free(int c) { int r = 0; for (int p = 0; p < shown; p++) if (col[p] == c) r++; return r; }
		private string Side(int c) { return c == left ? "inside" : "outside"; }

		private static int Way()
		{
			if (Input.GetKeyDown(KeyCode.LeftArrow)) return -1; if (Input.GetKeyDown(KeyCode.RightArrow)) return 1;
			MGI.Input.IPlayerControls c = MGI.InputSys.Global().GetPlayerControls(0); if (c == null) return 0;
			if (c.ButtonHit(MGI.Input.GameDigitalControlType.UI_LEFT) || c.ButtonHit(MGI.Input.GameDigitalControlType.LOOK_LEFT)) return -1;
			return c.ButtonHit(MGI.Input.GameDigitalControlType.UI_RIGHT) || c.ButtonHit(MGI.Input.GameDigitalControlType.LOOK_RIGHT) ? 1 : 0;
		}
		private static bool Accept()
		{
			if (Input.GetKeyDown(KeyCode.Return)) return true;
			MGI.Input.IPlayerControls c = MGI.InputSys.Global().GetPlayerControls(0); return c != null && c.ButtonHit(MGI.Input.GameDigitalControlType.UI_ACCEPT);
		}

		// ------------------------------------------------------------------ drawing: the look of Heat 5's caution screens (tester 2026-12-28), the mark from the tester's photo of Bristol
		private void Panels(int rows)
		{
			float body = rows * high + 10f;
			for (int c = 0; c < 2; c++)
			{
				bool inside = c == left; float x = inside ? -MIDDLE : MIDDLE;
				Head(x, LANES, WIDE, inside ? "Inside Lane" : "Outside Lane", inside ? TextAlignmentOptions.Right : TextAlignmentOptions.Left);
				Image heads = Box(root, "heads", x, -(LANES + HEAD + LINE + 0.5f * COLS), WIDE, COLS, Dark, 1f); Columns(heads.transform, "POS", "DRIVER", "ROW", 21f, Grey);
				Box(root, "body", x, -(TOP + 0.5f * body), WIDE, body, Navy, 1f);
				bar[c] = Box(root, "bar", x, -(TOP + body + 0.5f * BAR), WIDE, BAR, new Color(0.84f, 0.85f, 0.86f, 0.95f), 1f);
				Image key = Box(bar[c].transform, "key", -118f, 0f, 38f, 38f, Color.white); key.sprite = Draw(ref arrow, 76, 76, 1f, Arrow); if (!inside) key.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
				barText[c] = Label(bar[c].transform, " ", 30f, 240f, 26f, Ink, TextAlignmentOptions.Left); bar[c].gameObject.SetActive(false);
			}
		}
		private void Head(float x, float y, float w, string what, TextAlignmentOptions how)
		{
			Image h = Box(root, "head", x, -(y + 0.5f * HEAD), w, HEAD, Dark, 1f); TextMeshProUGUI t = Label(h.transform, what, 0f, w - 44f, 34f, Color.white, how); Dress(t, s_title);
			Box(root, "line", x, -(y + HEAD + 0.5f * LINE), w, LINE, Yellow, 1f);
		}
		private void Columns(Transform at, string a, string b, string z, float size, Color c)
		{
			Label(at, a, -0.5f * WIDE + 48f, 60f, size, c, TextAlignmentOptions.Center); Label(at, b, 40f, WIDE - 230f, size, c, TextAlignmentOptions.Left); Label(at, z, 0.5f * WIDE - 46f, 60f, size, c, TextAlignmentOptions.Center);
		}
		private void Seat(int p)
		{
			bool me = p == you; Image i = Cell(col[p], row[p], me ? new Color(1f, 0.8f, 0.12f, 0.22f) : Color.clear); float size = Mathf.Min(28f, 0.72f * high); int car = order[p];
			Sprite s = null; string name = RivalTags.NameOf(car); CarList l = CarList.GetGlobal();
			try
			{
				CarEntry e = l == null || car < 0 || car >= l.Count() ? null : l[car]; if (e != null && !string.IsNullOrEmpty(e.driver_name) && e.driver_name.Trim() != "") name = e.driver_name.Trim();
				ICarAppearance a = e == null ? null : CarAppearanceManager.GetCarAppearance(e.passport.appearance_id); if (a != null) s = a.car_number_sprite;
			}
			catch (Exception) { }
			Columns(i.transform, (p + 1).ToString(), name, (row[p] + 1).ToString(), size, me ? Color.white : Grey);
			if (s != null) { Image num = Box(i.transform, "number", -0.5f * WIDE + 108f, 0f, 54f, high - 6f, Color.white); num.sprite = s; num.preserveAspect = true; }
		}
		private Image Cell(int c, int r, Color color) { return Box(root, "car", c == left ? -MIDDLE : MIDDLE, -(TOP + 5f + (r + 0.5f) * high), WIDE, high, color, 1f); }

		private static void Make()
		{
			GameObject g = new GameObject("H5ChooseCone"); Canvas v = g.AddComponent<Canvas>(); v.renderMode = RenderMode.ScreenSpaceOverlay; v.sortingOrder = ORDER;
			CanvasScaler sc = g.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920f, 1080f); sc.matchWidthOrHeight = 1f;
			ChooseCone s = g.AddComponent<ChooseCone>(); s_one = s; s.group = g.AddComponent<CanvasGroup>(); s.group.alpha = 0f; s.group.blocksRaycasts = false; s.root = g.transform; s.began = Time.unscaledTime;
			Fonts();
			Full(Box(g.transform, "ground", 0f, 0f, 0f, 0f, new Color(0.04f, 0.05f, 0.07f, 1f)));
			Sprite photo = ReplayCard.Photo;                                                      // the game's loading picture of this track, dimmed
			if (photo != null)
			{
				Image p = Box(g.transform, "track", 0f, 0f, 1920f, 1080f, Color.white); p.sprite = photo; float w = photo.rect.width, h = photo.rect.height, k = Mathf.Max(2600f / w, 1080f / h) * 1.09f; p.rectTransform.sizeDelta = new Vector2(w * k, h * k);
				Full(Box(g.transform, "shade", 0f, 0f, 0f, 0f, new Color(0f, 0f, 0f, 0.5f)));
			}
			s.Head(0f, 36f, 2f * MIDDLE + WIDE, "Choose Rule", TextAlignmentOptions.Center);
			Image status = Box(g.transform, "status", 0f, -(36f + HEAD + LINE + 25f), 2f * MIDDLE + WIDE, 50f, Navy, 1f); s.head = Label(status.transform, " ", 0f, 1100f, 27f, Color.white, TextAlignmentOptions.Center);
			Image mark = Box(g.transform, "mark", 0f, -430f, 270f, 177f, Color.white, 1f); mark.sprite = s.Draw(ref s.vee, 492, 322, 2f, Vee);
			s.line = Label(g.transform, " ", 0f, 280f, 72f, Color.white, TextAlignmentOptions.Center, 1f, -590f); Dress(s.line, s_title);
		}
		private static void Full(Image i) { RectTransform b = i.rectTransform; b.anchorMin = Vector2.zero; b.anchorMax = Vector2.one; b.sizeDelta = Vector2.zero; }
		private Texture2D vee, arrow; private readonly List<Sprite> sprites = new List<Sprite>();
		private void OnDestroy() { foreach (Sprite x in sprites) if (x != null) Destroy(x); if (vee != null) Destroy(vee); if (arrow != null) Destroy(arrow); if (s_one == this) { s_one = null; s_done = true; } }

		// the fonts of the game's own caution screen: driver names and the title
		private static TextMeshProUGUI s_name, s_title;
		private static void Fonts()
		{
			s_name = s_title = null;
			try
			{
				foreach (CautionLeaderboardController c in Resources.FindObjectsOfTypeAll<CautionLeaderboardController>())
				{
					LeaderRowController r = c.GetComponentInChildren<LeaderRowController>(true); if (r == null) continue;
					TextMeshProUGUI n = HarmonyLib.AccessTools.Field(typeof(LeaderRowController), "m_name").GetValue(r) as TextMeshProUGUI; if (n == null || n.font == null) continue;
					s_name = n; foreach (TextMeshProUGUI t in c.GetComponentsInChildren<TextMeshProUGUI>(true)) if (t.font != null && (s_title == null || t.fontSize > s_title.fontSize)) s_title = t;
					break;
				}
			}
			catch (Exception ex) { Say("fonts: " + ex.Message); }
			if (!s_told) { s_told = true; Say("fonts of the game: " + (s_name == null ? "not found" : s_name.font.name) + " / " + (s_title == null ? "not found" : s_title.font.name + " \"" + s_title.text + "\"")); }
		}
		private static bool s_told;
		private static void Dress(TextMeshProUGUI t, TextMeshProUGUI like) { if (like == null || like.font == null) return; t.font = like.font; t.fontSharedMaterial = like.fontSharedMaterial; t.fontStyle = like.fontStyle & ~FontStyles.UpperCase; }

		// ---- the choose mark: an orange V with a bar in its mouth, both with a black edge (points in its own 246 x 161, y down)
		private static readonly Vector2[] V = { new Vector2(0f, 0f), new Vector2(27f, 0f), new Vector2(123f, 106f), new Vector2(219f, 0f), new Vector2(246f, 0f), new Vector2(123f, 161f) };
		private static readonly Vector2[] Bar = { new Vector2(85f, 0f), new Vector2(161f, 0f), new Vector2(165f, 22f), new Vector2(81f, 22f) };
		private static Color Vee(Vector2 p)
		{
			float d = Mathf.Max(Deep(V, p), Deep(Bar, p)); if (d < -1f) return Color.clear;
			Color c = Color.Lerp(new Color(0.09f, 0.08f, 0.09f, 1f), new Color(1f, 0.46f, 0.05f, 1f), Mathf.Clamp01(2f * (d - 4.5f) + 0.5f)); c.a = Mathf.Clamp01(2f * d + 0.5f); return c;
		}
		// how far inside the shape, below 0 = outside
		private static float Deep(Vector2[] s, Vector2 p)
		{
			bool inside = false; float near = float.MaxValue;
			for (int i = 0, j = s.Length - 1; i < s.Length; j = i++)
			{
				Vector2 a = s[i], b = s[j], ab = b - a; near = Mathf.Min(near, (p - a - ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude)).magnitude);
				if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
			}
			return inside ? near : -near;
		}
		// a button like the game's: a dark disc, here with an arrow to the left
		private static readonly Vector2[] Tip = { new Vector2(20f, 38f), new Vector2(48f, 20f), new Vector2(48f, 56f) };
		private static Color Arrow(Vector2 p) { Color c = Color.Lerp(new Color(0.16f, 0.16f, 0.17f, 1f), Color.white, Mathf.Clamp01(Deep(Tip, p) + 0.5f)); c.a = Mathf.Clamp01(37.5f - (p - new Vector2(38f, 38f)).magnitude); return c; }
		private Sprite Draw(ref Texture2D t, int w, int h, float scale, Func<Vector2, Color> at)
		{
			if (t == null)
			{
				t = new Texture2D(w, h, TextureFormat.RGBA32, false); t.wrapMode = TextureWrapMode.Clamp; Color[] px = new Color[w * h];
				for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[(h - 1 - y) * w + x] = at(new Vector2((x + 0.5f) / scale, (y + 0.5f) / scale));
				t.SetPixels(px); t.Apply();
			}
			Sprite made = Sprite.Create(t, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f); sprites.Add(made); return made;
		}

		// at = the middle of the parent, or with top = 1 the middle of its upper edge
		private static Image Box(Transform at, string name, float x, float y, float w, float h, Color c, float top = 0.5f)
		{
			GameObject g = new GameObject(name, typeof(RectTransform)); g.transform.SetParent(at, false); Image i = g.AddComponent<Image>(); i.color = c; i.raycastTarget = false; Place(i.rectTransform, x, y, w, h, top); return i;
		}
		private static TextMeshProUGUI Label(Transform at, string what, float x, float w, float size, Color c, TextAlignmentOptions how, float top = 0.5f, float y = 0f)
		{
			GameObject g = new GameObject("text", typeof(RectTransform)); g.transform.SetParent(at, false); TextMeshProUGUI t = g.AddComponent<TextMeshProUGUI>();
			t.text = what; t.font = PitLimitLabel.Font; t.color = c; t.fontSize = size; t.enableWordWrapping = false; t.overflowMode = TextOverflowModes.Ellipsis; Dress(t, s_name); t.alignment = how; t.raycastTarget = false; Place(t.rectTransform, x, y, w, size * 1.4f, top); return t;
		}
		private static void Place(RectTransform r, float x, float y, float w, float h, float top) { r.anchorMin = r.anchorMax = new Vector2(0.5f, top); r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(w, h); }
	}
}
