// NH5 Enhancements - setting Lap Counter > NASCAR 26 (2026-12-27, tester's two pictures: "can this be added? This is from NASCAR 26"). A rounded panel at the top left: the logo of the race, LAP, the lap,
// "of" the laps of the whole race, and below a dark strip: "STAGE 1  LAP 1 of 4" while a stage is running, "8 LAPS TO GO" at the end (their pictures: there with 8 laps left, not with 12). Only the arrangement is theirs: the logo is Heat 5's own picture of the event, the font Heat 5's.
// It hangs on the game's lap display (VSCurrentLapPanel) and stands in it: it comes, slides and goes with it. Races with a time limit and split screen keep Heat 5's.
// Lap Counter > NASCAR 08: the card of that game (POS over LAP, a plate at the left) in the same place, with a round logo, another one every race (HudLogos.cs); drawn by tools/make_hud_eight.py. The speed displays are in HudNine.cs (setting Speedometer).
using System;
using System.Globalization;
using HarmonyLib;
using PhysType;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace H5PitRoad
{
	internal static class LapPanel
	{
		private const float W = 250f, H = 100f, STRIP = 32f, LOGO_W = 128f, LOGO_H = 82f, GAME = 100f, LEFT = 100f - GAME, SCALE = 1.2f;      // GAME = where the game's slide-in leaves its lap panel (2026-12-27, tester: it was counted twice)
		// size and place from the tester's full screenshot: 304 x 160 at 101 from the left
		private const int LAST = 10;
		// measured in the tester's pictures (night and sunset, "it's semi transparent"): two thirds of the background show through; the game mixes colours in linear light, so other numbers for the same look
		private static readonly Color Slate = new Color(0.52f, 0.59f, 0.71f, 0.2f), Dark = new Color(0.12f, 0.13f, 0.18f, 0.86f), Shadow = new Color(0f, 0f, 0f, 0.55f);
		private const float EDGE = 8f;

		private sealed class Panel
		{
			public VSCurrentLapPanel owner; public GameObject go, strip; public RectTransform back, shadow; public RawImage logo; public TextMeshProUGUI head, lap, total, stage;
			public Graphic[] own; public bool hidden, below; public long key = -1; public int level, size, style, place = -1, cars = -1; public float next; public Image light; public Sprite shown; public string brand; public bool looked;
		}
		private static Panel s_p; private static int s_errors; private static bool s_told; private static float s_split = -99f;
		private static Sprite s_round, s_edge, s_card; private static int s_cardFrame = -10;
		internal static bool CardUp { get { return Time.frameCount - s_cardFrame <= 2; } }      // its place stands on the card: the game's counter goes

		public static void Install(Harmony h)
		{
			System.Reflection.MethodInfo up = AccessTools.Method(typeof(VSCurrentLapPanel), "Update"), on = AccessTools.Method(typeof(VSCurrentLapPanel), "OnEnable");
			if (up == null || on == null || AccessTools.Field(typeof(VSCurrentLapPanel), "m_lap_group") == null || AccessTools.Field(typeof(VSCurrentLapPanel), "m_cur_lap") == null || AccessTools.Field(typeof(VSCurrentLapPanel), "m_viewport_idx") == null)
			{ Entrypoint.Log("lap panel: lap counter not as expected - it stays as it is"); return; }
			HarmonyMethod after = new HarmonyMethod(typeof(LapPanel), "After");
			h.Patch(up, null, after); h.Patch(on, null, after);
		}

		private static void After(VSCurrentLapPanel __instance, GameObject ___m_lap_group, TextMeshProUGUI ___m_cur_lap, int ___m_viewport_idx)
		{
			if (___m_viewport_idx != 0) { s_split = Time.unscaledTime; return; }
			Panel p = s_p != null && s_p.owner == __instance ? s_p : null;
			int style = H5Horsepower.Horsepower.LapCounter; if (style == OFF && p != null) Back(p); Blank(__instance, ___m_lap_group, style == OFF && s_errors <= 3 && Time.unscaledTime - s_split >= 1f); if (style == OFF) return;
			if (style == 0 || style == 2 || s_errors > 3 || Time.unscaledTime - s_split < 1f) { if (p != null) Back(p); return; }
			try
			{
				MGIGameMaster gm = MGIGameMaster.GetGlobal();
				LCarStats me = gm == null || ___m_lap_group == null || ___m_cur_lap == null || gm.IsContestTimeLimited() ? null : gm.GetFocusCarStats(0);
				int laps = me == null ? 0 : gm.GetNumLaps();
				if (me == null || laps < 1 || me.cur_lap < 1 || !___m_lap_group.activeSelf) { if (p != null) Back(p); return; }      // the game shows no lap either: before the start, between stages
				if (p != null && p.go != null && p.style != style) { Back(p); p.go.transform.SetParent(null, false); UnityEngine.Object.Destroy(p.go); p = null; s_p = null; }
				if (p == null || p.go == null) { if (s_p != null) Back(s_p); s_p = p = style == 4 ? MakeThunder(__instance, ___m_lap_group, ___m_cur_lap) : style == 3 ? MakeCard(__instance, ___m_lap_group, ___m_cur_lap) : Make(__instance, ___m_lap_group, ___m_cur_lap); p.style = style; }
				if (style >= 3) { Card(p, gm, Math.Min(me.cur_lap, laps), laps); return; }

				StageStatus s = gm.GetStageStatus();
				bool staged = s != null && s.cfg.IsEnabled() && s.cur_stage < s.cfg.stage_cnt - 1;                 // the last stage ends with the race
				int lap = Math.Min(me.cur_lap, laps), left = laps - lap + 1; bool below = staged || left <= LAST;
				long key = ((me.cur_lap * 1000L + laps) * 10 + (staged ? s.cur_stage + 1 : 0)) * 1000 + (staged ? s.cur_stage_end_lap : 0);
				if (key != p.key)                                                                                  // texts only when a number changed
				{
				p.key = key;
				Set(p.lap, Math.Min(me.cur_lap, laps).ToString(CultureInfo.InvariantCulture)); Set(p.total, "of " + laps.ToString(CultureInfo.InvariantCulture));
				if (staged)
				{
					VSCurrentLapPanel.CurrentLapInfo i = VSCurrentLapPanel.CalculateCurrentLapInfo(gm, me.cur_lap);
					Set(p.stage, "STAGE " + (s.cur_stage + 1).ToString(CultureInfo.InvariantCulture) + "   LAP " + i.cur_lap.ToString(CultureInfo.InvariantCulture) + " of " + i.num_laps.ToString(CultureInfo.InvariantCulture));
				}
				else if (below) Set(p.stage, left <= 1 ? "FINAL LAP" : left.ToString(CultureInfo.InvariantCulture) + " LAPS TO GO");
				}
				if (below != p.below)
				{
					p.below = below; p.strip.SetActive(below); p.level = 0;
					p.back.sizeDelta = new Vector2(W, H + (below ? STRIP : 0f)); p.shadow.sizeDelta = p.back.sizeDelta + new Vector2(EDGE, EDGE);
				}
				int size = p.lap.text.Length * 100 + p.stage.text.Length; if (size != p.size) { p.size = size; p.level = Math.Min(p.level, 4); }      // longer texts get smaller
				if (!p.go.activeSelf) { p.go.SetActive(true); p.level = 0; }
				Logo(p);
				if (p.level < 5) Level(p);
				p.hidden = true;
				foreach (Graphic g in p.own) if (g != null) g.canvasRenderer.SetAlpha(0f);                         // the game's texts are not drawn, but still run
				if (!s_told) { s_told = true; Entrypoint.Log("lap panel: NASCAR 26 on, lap " + p.lap.text + " " + p.total.text + (below ? ", " + p.stage.text : ", no strip") + ", logo " + (p.shown == null ? "none" : p.shown.name)); }
			}
			catch (Exception ex)
			{
				s_errors++; Entrypoint.Log("lap panel failed" + (s_errors > 3 ? " (off now, Heat 5's counter stays)" : "") + ": " + ex);
				if (p != null) try { Back(p); } catch (Exception) { }
			}
		}
		// 2026-12-28 tester. The lap counter is the page both buttons (lap times and
		// leaderboard, car condition) come back to: it stays in their lists and runs, only nothing of it is drawn. The clock of a race with a time limit is another group and stays: no ticker shows it.
		private const int OFF = 5; private static VSCurrentLapPanel s_blankOf; private static Graphic[] s_blank; private static bool s_blankTold;
		private static void Blank(VSCurrentLapPanel owner, GameObject group, bool off)
		{
			if (s_blank != null && (!off || s_blankOf != owner)) { foreach (Graphic g in s_blank) if (g != null) g.canvasRenderer.SetAlpha(1f); s_blank = null; s_blankOf = null; }
			if (!off || group == null) return;
			if (s_blank == null) { s_blank = group.GetComponentsInChildren<Graphic>(true); s_blankOf = owner; if (!s_blankTold) { s_blankTold = true; Entrypoint.Log("lap panel: off, " + s_blank.Length + " parts of the lap page not drawn"); } }
			foreach (Graphic g in s_blank) if (g != null) g.canvasRenderer.SetAlpha(0f);
		}
		internal static void StillBlank() { if (s_blank != null && H5Horsepower.Horsepower.LapCounter == OFF) foreach (Graphic g in s_blank) if (g != null) g.canvasRenderer.SetAlpha(0f); }      // after HudNine gave the page back
		private static void Set(TextMeshProUGUI t, string s) { if (t.text != s) t.text = s; }

		// NASCAR 08: place and lap. stage = the lap line, lap = its numbers, head = the place line, total = its numbers
		private static void Card(Panel p, MGIGameMaster gm, int lap, int laps)
		{
			bool th = p.style == 4; string of = th ? "/" : " / ";
			if (th) { RaceFlag f = gm.GetRaceFlag(); p.light.color = f == RaceFlag.RF_GREEN ? (lap >= laps ? (Color)new Color32(245, 245, 245, 255) : (Color)new Color32(0, 196, 0, 255)) : f == RaceFlag.RF_INVALID ? (Color)new Color32(70, 74, 74, 255) : (Color)new Color32(255, 205, 0, 255); }      // white on the last lap
			if (lap * 1000 + laps != p.key) { p.level = Math.Min(p.level, 4); p.key = lap * 1000 + laps; Set(p.lap, lap.ToString(CultureInfo.InvariantCulture) + of + laps.ToString(CultureInfo.InvariantCulture)); }
			if (Time.unscaledTime >= p.next || Time.unscaledTime < p.next - 1f)
			{
				p.next = Time.unscaledTime + 0.1f; int n, at = HudNine.Place(gm.GetFocusCar(0), out n);
				if (at != p.place || n != p.cars) { if (p.place <= 0) p.level = Math.Min(p.level, 3); p.place = at; p.cars = n; Set(p.total, at > 0 ? at.ToString(CultureInfo.InvariantCulture) + (th ? "" : of + n.ToString(CultureInfo.InvariantCulture)) : "-"); }
			}
			if (!p.go.activeSelf) { p.go.SetActive(true); p.level = 0; }
			if (th) { if (p.level < 5) { p.level++; HudNine.Line(p.lap, p.lap.text.Length > 7 ? 28f : p.lap.text.Length > 6 ? 36f : 44f, 104.6f, null, true); HudNine.Line(p.total, 44f, 45f, null, true); } }
			else Logo(p);
			if (!th && p.level < 5) { p.level++; HudNine.Line(p.head, 28f, 34f); HudNine.Line(p.total, 28f, 34f, p.head); HudNine.Line(p.stage, 28f, 87.5f); HudNine.Line(p.lap, p.lap.text.Length > 9 ? 21f : 28f, 87.5f); }
			p.hidden = true; foreach (Graphic g in p.own) if (g != null) g.canvasRenderer.SetAlpha(0f);
			s_cardFrame = Time.frameCount;
			if (s_toldCard != p && p.place > 0) { s_toldCard = p; Entrypoint.Log("lap panel: " + (th ? "Thunder 2004" : "NASCAR 08") + " card on, place " + p.total.text + ", lap " + p.lap.text + (th ? ", flag " + gm.GetRaceFlag() : ", logo " + (p.brand != null ? p.brand : p.shown == null ? "none" : p.shown.name))); }
		}
		private static Panel s_toldCard;
		private static Sprite s_tCard, s_tLight;
		private static Panel MakeThunder(VSCurrentLapPanel owner, GameObject group, TextMeshProUGUI like)
		{
			HudNine.FindFont();
			if (s_tCard == null || s_tLight == null) { byte[][] raw = HudArt.Read("HudThunder.bin", 636, 660, 636, 660, 72, 264, 36, 36, 870, 300, 256, 256); s_tCard = HudArt.Sprite(HudArt.Texture(raw[4], 870, 300, "H5ThunderCard")); s_tLight = HudArt.Sprite(HudArt.Texture(raw[5], 256, 256, "H5ThunderLight")); }
			Panel p = new Panel { owner = owner }; Transform root = group.transform.parent;
			Transform old = root.Find("H5LapPanel"); if (old != null) { old.gameObject.SetActive(false); UnityEngine.Object.Destroy(old.gameObject); }
			p.own = group.GetComponentsInChildren<Graphic>(true);
			p.go = RivalCard.Box("H5LapPanel", root, 50f - GAME, -6f, 435f, 150f); p.go.SetActive(false); Transform at = p.go.transform;
			RivalCard.Picture("Card", at, 0f, 0f, 435f, 150f).sprite = s_tCard; p.light = RivalCard.Picture("Flag", at, 74.6f - 64f, 73.5f - 64f, 128f, 128f); p.light.sprite = s_tLight;
			p.total = HudNine.Text(at, like, "Pos", 247.6f, 160f, TextAlignmentOptions.TopRight, Color.white); p.total.text = "-"; p.lap = HudNine.Text(at, like, "Lap", 231f, 160f, TextAlignmentOptions.TopRight, Color.white);
			return p;
		}
		private static Panel MakeCard(VSCurrentLapPanel owner, GameObject group, TextMeshProUGUI like)
		{
			HudNine.FindFont();
			if (s_card == null) { byte[][] raw = HudArt.Read("HudEight.bin", 640, 520, 640, 520, 48, 264, 752, 280); s_card = HudArt.Sprite(HudArt.Texture(raw[3], 752, 280, "H5EightCard")); }
			Panel p = new Panel { owner = owner }; Transform root = group.transform.parent;
			Transform old = root.Find("H5LapPanel"); if (old != null) { old.gameObject.SetActive(false); UnityEngine.Object.Destroy(old.gameObject); }
			p.own = group.GetComponentsInChildren<Graphic>(true);
			p.go = RivalCard.Box("H5LapPanel", root, 108f - GAME, 24f, 376f, 140f); p.go.SetActive(false); Transform at = p.go.transform;
			RivalCard.Picture("Card", at, 0f, 0f, 376f, 140f).sprite = s_card;
			p.logo = RivalCard.Box("Logo", at, 0f, 0f, 10f, 10f).AddComponent<RawImage>(); p.logo.raycastTarget = false; p.logo.enabled = false;
			Color light = new Color32(240, 240, 240, 255), dark = new Color32(30, 30, 30, 255);
			p.head = HudNine.Text(at, like, "PosHead", 152.4f, 80f, TextAlignmentOptions.TopLeft, light); p.head.text = "POS"; p.total = HudNine.Text(at, like, "Pos", 230f, 140f, TextAlignmentOptions.TopLeft, light); p.total.text = "-";
			p.stage = HudNine.Text(at, like, "LapHead", 152.4f, 80f, TextAlignmentOptions.TopLeft, dark); p.stage.text = "LAP"; p.lap = HudNine.Text(at, like, "Lap", 230f, 140f, TextAlignmentOptions.TopLeft, dark);
			return p;
		}

		// Heat 5's own texts again
		private static void Back(Panel p)
		{
			if (p.go != null && p.go.activeSelf) p.go.SetActive(false);
			if (!p.hidden) return;
			p.hidden = false;
			foreach (Graphic g in p.own) if (g != null) g.canvasRenderer.SetAlpha(1f);
		}

		// the picture of the event, else of the track; the space around it is cut off
		private static void Logo(Panel p)
		{
			if (p.looked && (p.shown == null || p.style == 3 || p.logo.texture != null)) return;
			p.looked = true; Sprite s = null;
			if (p.style == 3)
			{
				bool big; string name; Texture2D own = null; try { own = HudLogos.Pick(out name, out big); } catch (Exception ex) { name = null; big = false; Entrypoint.Log("lap panel: no brand logo: " + ex.Message); }
				if (own != null)
				{
					float q = (big ? 98f : 89f) / Math.Max(own.width, own.height); if (own.height > own.width * 1.1f) q = 91f / Mathf.Sqrt((float)own.width * own.width + own.height * own.height);
					p.brand = name; p.logo.texture = own; p.logo.uvRect = new Rect(0f, 0f, 1f, 1f); p.logo.enabled = true;
					p.logo.rectTransform.sizeDelta = new Vector2(own.width * q, own.height * q); p.logo.rectTransform.anchoredPosition = new Vector2(82.2f - own.width * q * 0.5f, -71.2f + own.height * q * 0.5f); return;
				}
			}
			try { IEventInfo e = MGIOptionsHub.GetGlobal().GetEventInfo(); if (e != null) { s = e.eventLogo; if (s == null && e.track != null) s = e.track.logoTexture; } }
			catch (Exception ex) { Entrypoint.Log("lap panel: no logo: " + ex.Message); }
			p.shown = s; p.logo.enabled = s != null && s.texture != null; if (!p.logo.enabled) { p.shown = null; return; }
			Texture2D t = s.texture; Rect r;
			try { r = s.textureRect; } catch (Exception) { r = new Rect(0f, 0f, t.width, t.height); }
			Rect uv = Seen(t, new Rect(r.x / t.width, r.y / t.height, r.width / t.width, r.height / t.height));
			float w = uv.width * t.width, h = uv.height * t.height, k = Math.Min(LOGO_W / w, LOGO_H / h);
			p.logo.texture = t; p.logo.uvRect = uv;
			RectTransform x = p.logo.rectTransform; if (p.style == 3) k = 89f / Mathf.Sqrt(w * w + h * h); x.sizeDelta = new Vector2(w * k, h * k);
			x.anchoredPosition = new Vector2(12f + (LOGO_W - w * k) * 0.5f, -(H - h * k) * 0.5f);
			if (p.style == 3) x.anchoredPosition = new Vector2(82.2f - w * k * 0.5f, -71.2f + h * k * 0.5f);                 // in the round window
		}

		// the part of the picture that is not transparent (the game's logos fill between a third and all of their square)
		internal static Rect Seen(Texture2D t, Rect uv)
		{
			const int N = 128; RenderTexture old = RenderTexture.active, rt = null; Texture2D c = null;
			try
			{
				rt = RenderTexture.GetTemporary(N, N, 0, RenderTextureFormat.ARGB32); Graphics.Blit(t, rt, new Vector2(uv.width, uv.height), new Vector2(uv.x, uv.y));
				RenderTexture.active = rt; c = new Texture2D(N, N, TextureFormat.RGBA32, false); c.ReadPixels(new Rect(0f, 0f, N, N), 0, 0, false); Color32[] p = c.GetPixels32();
				int x0 = N, x1 = -1, y0 = N, y1 = -1;
				for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) if (p[y * N + x].a > 24) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
				if (x1 - x0 < 8 || y1 - y0 < 8) return uv;
				return new Rect(uv.x + uv.width * x0 / N, uv.y + uv.height * y0 / N, uv.width * (x1 + 1 - x0) / N, uv.height * (y1 + 1 - y0) / N);
			}
			catch (Exception ex) { Entrypoint.Log("lap panel: logo not measured: " + ex.Message); return uv; }
			finally { RenderTexture.active = old; if (rt != null) RenderTexture.ReleaseTemporary(rt); if (c != null) UnityEngine.Object.Destroy(c); }
		}

		// TMP puts its own settings back when a text is switched on for the first time (see RunningOrder.Level)
		private static void Level(Panel p)
		{
			p.level++;
			Line(p.head, 22f, 19f, TextAlignmentOptions.TopRight); Line(p.lap, p.lap.text.Length > 3 ? 31f : p.lap.text.Length > 2 ? 40f : 46f, 49f, TextAlignmentOptions.TopRight); Line(p.total, 22f, 81f, TextAlignmentOptions.TopRight);
			if (p.below) Line(p.stage, p.stage.text.Length > 22 ? 16f : p.stage.text.Length > 20 ? 18f : 20f, 12f, TextAlignmentOptions.Top);
		}
		// mid = where the middle of the letters goes, from the top of the parent
		private static void Line(TextMeshProUGUI t, float size, float mid, TextAlignmentOptions how)
		{
			t.enableAutoSizing = false; t.fontSize = size; t.enableWordWrapping = false; t.overflowMode = TextOverflowModes.Overflow; t.alignment = how; t.fontStyle = FontStyles.Bold | FontStyles.Italic;
			t.ForceMeshUpdate(); TMP_TextInfo f = t.textInfo; if (f == null || f.characterInfo == null) return;
			for (int i = f.characterCount - 1; i >= 0; i--)                                                     // the last one: a digit in "of 14"
			{
				if (i >= f.characterInfo.Length || !f.characterInfo[i].isVisible) continue;
				float m = (f.characterInfo[i].topLeft.y + f.characterInfo[i].bottomLeft.y) * 0.5f; if (Math.Abs(m) > 100f) return;
				t.rectTransform.anchoredPosition = new Vector2(t.rectTransform.anchoredPosition.x, -mid - m); return;
			}
		}

		private static Panel Make(VSCurrentLapPanel owner, GameObject group, TextMeshProUGUI like)
		{
			Panel p = new Panel { owner = owner }; Transform root = group.transform.parent;
			Transform old = root.Find("H5LapPanel"); if (old != null) { old.gameObject.SetActive(false); UnityEngine.Object.Destroy(old.gameObject); }
			p.own = group.GetComponentsInChildren<Graphic>(true);
			p.go = RivalCard.Box("H5LapPanel", root, LEFT, 0f, W, H); p.go.SetActive(false); Transform at = p.go.transform; at.localScale = new Vector3(SCALE, SCALE, 1f);
			Corners();
			Image sh = Plate("Shadow", at, 0f, 0f, W + EDGE, H + EDGE, Shadow), b = Plate("Back", at, 0f, 0f, W, H, Slate); sh.sprite = s_edge; p.shadow = sh.rectTransform; p.back = b.rectTransform;
			p.logo = RivalCard.Box("Logo", at, 12f, 9f, LOGO_W, LOGO_H).AddComponent<RawImage>(); p.logo.raycastTarget = false; p.logo.enabled = false;
			p.head = RivalCard.Text("Head", at, like, 150f, 0f, W - 150f - 14f, 50f, 22f); p.head.text = "LAP";
			p.lap = RivalCard.Text("Lap", at, like, 130f, 0f, W - 130f - 14f, 60f, 46f); p.total = RivalCard.Text("Total", at, like, 130f, 0f, W - 130f - 14f, 50f, 22f);
			Image st = Plate("Strip", at, 8f, H - 1f, W - 16f, 24f, Dark); p.strip = st.gameObject; p.strip.SetActive(false);
			p.stage = RivalCard.Text("Stage", st.transform, like, 0f, 0f, W - 16f, 50f, 20f);
			return p;
		}
		private static void Corners() { if (s_round == null) s_round = Round(false); if (s_edge == null) s_edge = Round(true); }
		// the grey glass with its shadow, also under the speed panel
		internal static void Glass(Transform parent, float w, float h)
		{
			Corners(); Transform at = RivalCard.Box("Glass", parent, 0f, 0f, w / SCALE, h / SCALE).transform; at.localScale = new Vector3(SCALE, SCALE, 1f);
			Plate("Shadow", at, 0f, 0f, w / SCALE + EDGE, h / SCALE + EDGE, Shadow).sprite = s_edge; Plate("Back", at, 0f, 0f, w / SCALE, h / SCALE, Slate);
		}
		private static Image Plate(string name, Transform at, float x, float y, float w, float h, Color c) { Image i = RivalCard.Picture(name, at, x, y, w, h); i.sprite = s_round; i.type = Image.Type.Sliced; i.color = c; return i; }

		// a white square with round corners, stretched in the middle only; edge = only the soft shadow to the right of it and below, nothing behind it (it would show through)
		private static Sprite Round(bool edge)
		{
			int more = edge ? (int)EDGE : 0, n = 32 + more; Color32[] c = new Color32[n * n];
			for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
			{
				float px = x + 0.5f, py = y + 0.5f - more, body = Mathf.Clamp01(0.5f - Out(px, py)), a = edge ? (1f - body) * Mathf.Clamp01((4f - Out(px - 2.5f, py + 2.5f)) / 5f) : body;
				c[y * n + x] = new Color32(255, 255, 255, (byte)(255f * a));
			}
			Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false); t.name = edge ? "H5Edge" : "H5Round"; t.wrapMode = TextureWrapMode.Clamp; t.hideFlags = HideFlags.HideAndDontSave; t.SetPixels32(c); t.Apply(false, true);
			float far = 11f + more, near = edge ? 14f : 11f;
			Sprite s = Sprite.Create(t, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(near, far, far, near)); s.name = t.name; s.hideFlags = HideFlags.HideAndDontSave; return s;
		}
		// how far a point is outside the 32 x 32 square with round corners, below 0 = inside
		private static float Out(float x, float y)
		{
			const float R = 9f; float dx = Math.Abs(x - 16f) - (16f - R), dy = Math.Abs(y - 16f) - (16f - R), ox = Math.Max(dx, 0f), oy = Math.Max(dy, 0f);
			return Mathf.Sqrt(ox * ox + oy * oy) + Math.Min(Math.Max(dx, dy), 0f) - R;
		}
	}
}
