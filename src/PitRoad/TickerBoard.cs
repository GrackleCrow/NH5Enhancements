// The tickers that stand still (2026-12-28, tester): the towers at the left of FOX 2018, FOX 2026 and of NASCAR's own race recordings of 2025/26, The CW's block of 25 cars
// (2025; there at the bottom, here at the top: tester), and NBC's first bar with three cars at a time (2001). Seen in the recordings: the first ten (at The CW 20) stay, the others turn pages below them; a car that gains or loses a place gets an arrow for some seconds.
// tester: NBC and TNT 2005 the name on yellow; ESPN 2008 and 2011 the whole field yellow; NBC 2015 a yellow line below the field; NASCAR's bar of 2020-22 and its tower the
// field white with dark letters; The CW a blue glow behind number and name. FOX never had a race of the playoffs, TNT 2007-13 and SPEED neither: those have no mark. Marked is who is still in when the race begins (AsTheyRun.Data).
// Own drawing (tools/make_hud_board.py). A tower moves the game's displays at the left edge to the right - by their anchors, like the bars at the top move them down.
using System;
using System.Collections.Generic;
using System.Globalization;
using MGI;
using PhysType;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace H5PitRoad
{
	internal sealed partial class Ticker
	{
		private const int FOX01 = 12, NBC01 = 13, NBC05 = 14, ESPN11 = 15, FOX18 = 16, NAS25 = 17, CW25 = 18, FOX26 = 19; private const float TOWER = 322f, MOVED = 4f;
		private static readonly string[] OwnLists = { "YF_CautionLeaderboard", "YF_CautionSummary" };                   // the game's own lists at the left: no tower beside them
		private sealed class Line { public Cell c; public CanvasGroup seen; public Image field, arrow, edge; public Color32 back; public float room; public int state = -1; }
		private struct Move_ { public int place; public float until; public bool up; }

		private static Sprite[] s_board;
		private Line[] lines; private int stay, turn, boardPage; private float asideNext, boardT, boardFlip = -1f; private Word[] info; private Image rule;
		private readonly Dictionary<int, Move_> moves = new Dictionary<int, Move_>();
		private readonly bool[] still = new bool[64]; private bool playoffs; private float stillNext = -1f; private static bool s_stillTold;
		private bool Board { get { return style == NBC01 || style >= FOX18; } }
		private bool Tower { get { return style == FOX18 || style == NAS25 || style == FOX26; } }

		private static void BoardArt()
		{
			if (s_board != null && Array.TrueForAll(s_board, q => q != null)) return;
			int[] z = { 16, 72, 16, 72, 400, 64, 28, 24, 28, 24, 3840, 116, 16, 84, 64, 84, 760, 140, 640, 64, 1400, 204 }; byte[][] r = HudArt.Read("HudBoard.bin", z); Sprite[] s = new Sprite[r.Length];
			for (int i = 0; i < r.Length; i++) s[i] = i == 10 ? Cut(r[i], z[i * 2], z[i * 2 + 1], "H5TickerBoard" + i, z[i * 2] - 40f, 24f) : Cut(r[i], z[i * 2], z[i * 2 + 1], "H5TickerBoard" + i, 0f); s_board = s;
		}

		// ---- who is still in the playoffs
		private void Still(bool over)
		{
			float now = Time.unscaledTime; if (stillNext >= 0f && (over || now < stillNext)) return; stillNext = now + 5f;      // once the race is over the season has counted it
			bool on = false; Array.Clear(still, 0, still.Length); int count = 0;
			try
			{
				List<PointsNow.Driver> all; PointsNow.Round r; int you, race;
				if (AsTheyRun.Data(out all, out r, out you, out race) && r.playoffs) { on = true; foreach (PointsNow.Driver d in all) if (d.alive && d.car >= 0 && d.car < still.Length) { still[d.car] = true; count++; } }
			}
			catch (Exception ex) { stillNext = now + 60f; Entrypoint.Log("ticker: playoff drivers: " + ex.Message); }
			playoffs = on; if (key != null && key.activeSelf != on) key.SetActive(on); if (on && !s_stillTold) { s_stillTold = true; Entrypoint.Log("ticker: " + count + " playoff drivers marked"); }
		}
		private bool In(int car) { return playoffs && car >= 0 && car < still.Length && still[car]; }

		// the colours of one car: yours, one of the playoffs
		private void Tint(Cell c, int car, bool fresh)
		{
			bool mine = car == me, inn = In(car); int now = (mine ? 1 : 0) + (inn ? 2 : 0) + (playoffs ? 4 : 0); if (!fresh && c.tint == now) return; c.tint = now; c.mine = mine; Color name = mine ? Gold : Color.white;
			if (Board) return;                                                                                       // Paint
			switch (style)
			{
				case NBC15: if (c.back == null) { c.name.t.color = name; return; } c.back.enabled = playoffs ? inn : mine; c.name.t.color = mine ? Crimson : Slate; return;      // no line at the TOP 3
				case SPD: c.name.t.color = mine ? Crimson : Ink; return;
				case FOX20: c.back.sprite = inn ? null : s_tnt[2]; c.back.color = inn ? new Color32(236, 236, 238, 255) : (Color32)Color.white; c.plate.enabled = inn; if (inn) c.plate.color = Ink; c.name.t.color = inn ? (mine ? Crimson : Ink) : name; c.place.t.color = inn ? Ink : Color.white; return;
				case NBC05: c.back.color = inn ? new Color32(240, 206, 24, 255) : new Color32(255, 255, 255, 0); c.name.t.color = inn ? (mine ? Crimson : Ink) : name; return;
				case ESPN11: c.back.sprite = s_board[inn ? 7 : 6]; c.place.t.color = inn ? Ink : Gold; c.name.t.color = inn ? (mine ? Crimson : Ink) : name; return;
				case TNT04: c.back.enabled = inn; c.name.t.color = inn ? (mine ? Crimson : Ink) : name; return;
				case ESPN:
					c.back.enabled = mine || inn; c.back.color = inn || !playoffs ? new Color32(250, 205, 20, 255) : new Color32(236, 236, 238, 255); c.name.t.color = c.gap.t.color = !c.back.enabled ? Color.white : mine && inn ? Crimson : Ink; return;      // yellow is taken by the playoffs: you alone are white then
			}
			if (c.back == null) { c.name.t.color = name; return; }
			c.back.enabled = mine; c.name.t.color = c.gap.t.color = mine ? Crimson : Color.white;
		}

		// ---- the parts
		private void Boards(Transform at, TextMeshProUGUI like)
		{
			s_shapes.Clear(); Color white = Color.white; TextAlignmentOptions left = TextAlignmentOptions.TopLeft, mid = TextAlignmentOptions.Top, right = TextAlignmentOptions.TopRight; string race = EventName(false); if (race == "") race = TrackName();
			if (style == NBC01)
			{
				stay = 0; turn = 3; Pic("Back", at, null, -1000f, 0f, WIDE + 2000f, 104f, new Color32(8, 9, 11, 206)); Pic("Edge", at, null, -1000f, 104f, WIDE + 2000f, 2f, new Color32(120, 122, 128, 255));
				Series(at, 190f, 52f, 230f, 78f); lap = Theirs(Text(at, like, "Lap", " ", 350f, 300f, 28f, 20f, left, new Color32(246, 226, 130, 255), false), like, false); flag = Pic("Flag", at, s_tnt[7], 550f, 11f, 18f, 18f, Green); Sponsor(at, 1720f, 52f, 250f, 72f);
				lines = new Line[3]; for (int i = 0; i < 3; i++) { Line n1 = lines[i] = Make(at, like, 340f + 412f * i, 38f, 404f, 36f, 26f); n1.field = Under(n1, s_tnt[2], new Color(1f, 1f, 1f, 0.9f)); Badge(n1, like); }
				info = new Word[0]; return;
			}
			if (style == CW25)
			{
				stay = 20; turn = 5; at = RivalCard.Box("Block", at, 60f, 8f, 1800f, 160f).transform; Pic("Back", at, null, 0f, 0f, 1800f, 160f, new Color32(30, 33, 36, 235));
				Pic("Top", at, null, 0f, 0f, 296f, 56f, new Color32(6, 6, 8, 255)); Series(at, 148f, 28f, 250f, 44f); Pic("Band", at, null, 0f, 56f, 296f, 52f, new Color32(250, 74, 12, 255)); info = new[] { Text(at, like, "Race", race, 8f, 280f, 26f, 82f, mid, white, true) };
				lap = Text(at, like, "Lap", " ", 4f, 288f, 23f, 134f, mid, white, true); lines = new Line[25];
				for (int i = 0; i < 25; i++)
				{
					float x0 = 298f + 300.6f * (i / 5), y0 = 32f * (i % 5) + 1f; Line r = lines[i] = Make(at, like, x0, y0, 299f, 30.5f, 22f); r.field = Under(r, s_board[0], new Color32(196, 204, 214, 255)); r.edge = Pic("PlaceBack", r.c.go.transform, null, 0f, 0f, 40f, 30.5f, new Color32(48, 52, 56, 255));
					r.c.back = Pic("Glow", r.c.go.transform, s_board[2], 42f, 0f, 170f, 30.5f, white); Parts(r, like, 0f, 40f, 48f, 50f, 104f, 218f, 74f, 23f); r.arrow = Pic("Arrow", r.c.go.transform, s_board[3], 206f, 9f, 14f, 12f, white);
				}
				return;
			}
			stay = 10; turn = 10; lines = new Line[20]; at = RivalCard.Box("Tower", at, 24f, 36f, 290f, 900f).transform; float top, pitch = 37f;
			if (style == NAS25)
			{
				top = 176f; Pic("Frame", at, null, 0f, 0f, 290f, top + 20f * pitch + 6f, new Color32(4, 5, 5, 236)); flag = Pic("Flag", at, null, 0f, -4f, 290f, 4f, Green); under = Pic("Flag2", at, null, 0f, top + 20f * pitch + 6f, 290f, 4f, Green);
				Series(at, 145f, 36f, 150f, 58f); info = new[] { Theirs(Text(at, like, "Race", race, 5f, 280f, 25f, 87f, mid, white, false), like, true), Theirs(Text(at, like, "Label", "RUNNING ORDER", 5f, 280f, 25f, 157f, mid, Ink, false), like, false) };
				lap = Theirs(Text(at, like, "Lap", " ", 5f, 280f, 25f, 117f, mid, white, false), like, true); Pic("LabelBack", at, s_board[1], 4f, 140f, 282f, 33f, white).transform.SetSiblingIndex(info[1].t.transform.GetSiblingIndex());
				for (int i = 0; i < 20; i++) { Line r = lines[i] = Make(at, like, 4f, top + pitch * i, 282f, pitch - 2f, 23f); r.field = Under(r, s_board[0], white); Parts(r, like, 0f, 38f, 42f, 46f, 98f, 196f, 82f, 25f); }
				rule = Pic("Rule", at, null, 4f, top + 10f * pitch - 2.5f, 282f, 3f, new Color32(236, 240, 240, 255)); return;
			}
			if (style == FOX18)
			{
				top = 158f; Pic("Frame", at, null, -24f, -36f, 324f, 1080f, new Color32(20, 22, 30, 222)); brandBack = Pic("Sponsor", at, null, 0f, 0f, 290f, 70f, white); Sponsor(at, 145f, 35f, 262f, 58f); Pic("Head", at, null, 0f, 70f, 290f, 36f, new Color32(44, 47, 58, 240)); Pic("Head2", at, null, 0f, 108f, 290f, 44f, new Color32(10, 11, 16, 240));
				info = new[] { Text(at, like, "Track", TrackName(), 12f, 236f, 21f, 88f, left, new Color32(206, 210, 218, 255), false), Text(at, like, "LapHead", "LAP", 12f, 100f, 21f, 130f, left, new Color32(206, 210, 218, 255), false), Theirs(Text(at, like, "Foot", race, 12f, 268f, 23f, top + 20f * pitch + 26f, left, white, false), like, false) };
				flag = Pic("Flag", at, s_tnt[7], 258f, 79f, 18f, 18f, Green); lap = Text(at, like, "Lap", " ", 80f, 198f, 25f, 130f, right, white, false); Pic("Foot2", at, null, 0f, top + 20f * pitch + 4f, 290f, 44f, new Color32(4, 4, 6, 240)).transform.SetSiblingIndex(info[2].t.transform.GetSiblingIndex());
				for (int i = 0; i < 20; i++) { Line r = lines[i] = Make(at, like, 0f, top + pitch * i, 290f, pitch, 23f); r.field = Under(r, null, new Color32(255, 255, 255, 0)); Parts(r, like, 0f, 34f, 38f, 40f, 82f, 206f, 76f, 25f); r.c.digits = Text(r.c.go.transform, like, "Digits", " ", 34f, 44f, 25f, pitch * 0.5f, mid, Gold, true); r.c.place.t.color = new Color32(170, 174, 184, 255); }
				rule = Pic("Rule", at, null, 0f, top + 10f * pitch - 1.5f, 290f, 3f, new Color32(236, 240, 240, 255)); return;
			}
			top = 182f; Pic("Frame", at, null, 0f, 0f, 290f, top + 20f * pitch, new Color32(14, 26, 48, 240)); brandBack = Pic("Sponsor", at, null, 0f, 0f, 290f, 82f, white); Sponsor(at, 145f, 41f, 258f, 68f); Pic("Head", at, null, 0f, 82f, 290f, 98f, new Color32(4, 6, 10, 250)); flag = Pic("Flag", at, null, 0f, 82f, 8f, 98f, Green);
			lap = Theirs(Text(at, like, "Lap", " ", 18f, 200f, 29f, 104f, left, white, false), like, false); info = new[] { Theirs(Text(at, like, "Right", " ", 80f, 198f, 29f, 104f, right, white, false), like, false), Theirs(Text(at, like, "Left2", " ", 18f, 150f, 23f, 134f, left, white, false), like, false), Theirs(Text(at, like, "Right2", " ", 80f, 198f, 23f, 134f, right, white, false), like, false), Theirs(Text(at, like, "Label", "INTERVAL", 80f, 198f, 19f, 163f, right, white, false), like, false) };
			for (int i = 0; i < 20; i++)
			{
				Line r = lines[i] = Make(at, like, 0f, top + pitch * i, 290f, pitch - 1f, 27f); r.field = Under(r, null, new Color32(20, 38, 68, 255)); r.edge = Pic("Edge", r.c.go.transform, null, 0f, 0f, 290f, pitch - 1f, new Color32(20, 38, 68, 255)); Pic("In", r.c.go.transform, null, 0f, 2f, 290f, pitch - 5f, new Color32(20, 38, 68, 255));
				r.c.plate = Pic("Plate", r.c.go.transform, null, 38f, 2f, 50f, pitch - 5f, white); Parts(r, like, 0f, 36f, 40f, 46f, 96f, 200f, 82f, 25f); r.arrow = Pic("Arrow", r.c.go.transform, s_board[3], 11f, 12f, 14f, 12f, white);
			}
			rule = Pic("Rule", at, null, 0f, top + 10f * pitch - 2f, 290f, 3f, new Color32(236, 240, 240, 255));      // tester: a line below the 10th while the places after it are not the next ones
		}
		private Line Make(Transform at, TextMeshProUGUI like, float x, float y, float w, float h, float size)
		{
			GameObject g = RivalCard.Box("Car", at, x, y, w, h); Line r = new Line { c = new Cell { go = g, rect = (RectTransform)g.transform }, seen = g.AddComponent<CanvasGroup>() }; r.seen.alpha = 0f; r.c.w = h; r.c.want = size; return r;
		}
		private static Image Under(Line r, Sprite s, Color c) { RectTransform q = r.c.rect; r.back = c; return Pic("Field", q, s, 0f, 0f, q.sizeDelta.x, q.sizeDelta.y, c); }
		// place, number, name, gap: where each begins and how wide
		private void Parts(Line r, TextMeshProUGUI like, float px, float pw, float nx, float nw, float x, float gx, float gw, float gsize)
		{
			Transform a = r.c.go.transform; Cell c = r.c; float h = r.c.w, size = r.c.want, m = h * 0.5f; TextAlignmentOptions left = TextAlignmentOptions.TopLeft, mid = TextAlignmentOptions.Top;
			if (c.plate == null) { c.plate = Pic("Plate", a, null, nx, 0f, 1f, 1f, Color.white); c.plate.enabled = false; }
			c.number = Pic("Number", a, null, nx, 3f, nw, h - 6f, Color.white); c.box0 = new Rect(nx, 3f, nw, h - 6f); c.number.enabled = false;
			c.place = Theirs(Text(a, like, "Place", " ", px, pw, size - 1f, m, mid, Color.white, false), like, true); c.name = Theirs(Text(a, like, "Name", " ", x, 260f, size + 2f, m, left, Color.white, false), like, style == NAS25 || style == CW25);
			c.gap = Theirs(Text(a, like, "Gap", " ", gx, gw, gsize - 2f, m, TextAlignmentOptions.TopRight, Color.white, false), like, true); r.room = gx + gw - x; c.want = size + 2f;
		}
		private void Badge(Line r, TextMeshProUGUI like)
		{
			Transform a = r.c.go.transform; Cell c = r.c; Color white = Color.white; c.plate = Pic("Plate", a, s_tnt[7], 50f, 0f, 36f, 36f, white); c.number = Pic("Number", a, null, 54f, 7f, 28f, 22f, white); c.box0 = new Rect(54f, 7f, 28f, 22f); c.number.enabled = false;
			c.place = Theirs(Text(a, like, "Place", " ", 4f, 44f, 27f, 18f, TextAlignmentOptions.Top, white, false), like, false); c.name = Theirs(Text(a, like, "Name", " ", 96f, 300f, 28f, 18f, TextAlignmentOptions.TopLeft, white, false), like, false); c.gap = Theirs(Text(a, like, "Gap", " ", 54f, 160f, 22f, 51f, TextAlignmentOptions.TopLeft, new Color32(214, 218, 224, 255), false), like, true); r.room = 298f; c.want = 28f;
		}

		// ---- twice a second
		private void FillBoard(MGIGameMaster gm, RaceFlag f, int at, int laps, bool over, bool extra)
		{
			float now = Time.unscaledTime;
			for (int i = 0; i < n; i++) { Move_ m; int car = order[i]; if (!moves.TryGetValue(car, out m)) moves[car] = new Move_ { place = i }; else if (m.place != i) moves[car] = new Move_ { place = i, until = now + MOVED, up = i < m.place }; }
			Header(gm, f, at, laps, over, extra); Rows();
		}
		private static string N(int k) { return k.ToString(CultureInfo.InvariantCulture); }
		private void Header(MGIGameMaster gm, RaceFlag f, int at, int laps, bool over, bool extra)
		{
			bool yellow = f < RaceFlag.RF_GREEN && f != RaceFlag.RF_INVALID; string word = over ? "FINISH" : f == RaceFlag.RF_YELLOW_ROLLING_START ? "PACE LAPS" : yellow ? "CAUTION" : extra ? (at >= laps ? "FINAL LAP" : "2 TO GO") : at >= laps ? "FINAL LAP" : null;
			int part = 0, cur = 0, of = 0; StageStatus s = gm.GetStageStatus();
			if (!extra && !over && s != null && s.cfg.IsEnabled()) { part = -1; if (s.cur_stage < s.cfg.stage_cnt - 1) { VSCurrentLapPanel.CurrentLapInfo i = VSCurrentLapPanel.CalculateCurrentLapInfo(gm, at); part = s.cur_stage + 1; cur = i.cur_lap; of = i.num_laps; } }
			string stage = part > 0 ? "STAGE " + N(part) : part < 0 ? "FINAL STAGE" : extra ? "OVERTIME" : ""; float room = 0f;
			if (style == NBC01) { Put(lap, word ?? "LAP " + N(at) + " OF " + N(laps)); Fitted(lap, 28f, 192f); return; }
			if (style == FOX18) { Put(lap, word ?? N(at) + " | " + N(laps)); Put(info[1], word == null ? "LAP" : " "); Fitted(info[0], 21f, 236f); Fitted(info[2], 23f, 268f); return; }
			if (style == NAS25) { Put(lap, word ?? N(at) + " OF " + N(laps) + (part > 0 ? " | " + stage + " - " + N(cur) + " OF " + N(of) : part < 0 ? " | " + stage : "")); Fitted(lap, 25f, 278f); Fitted(info[0], 25f, 276f); return; }
			if (style == CW25)
			{
				string c = yellow ? "#FFC800" : over || at >= laps ? "#F0F0F0" : "#34E632", o = "#FA5A14", g = "#A0A4A8"; if (stage == "") stage = "LAP";
				Put(lap, word != null ? "<color=" + c + ">" + word + "</color>" : "<color=" + c + ">" + stage + "</color> " + (part > 0 ? "<color=" + o + ">" + N(cur) + "</color><size=80%><color=" + g + ">/" + N(of) + "</color></size> " : "") + "<color=" + o + ">" + N(at) + "</color><size=80%><color=" + g + ">/" + N(laps) + "</color></size>"); Fitted(lap, 23f, 284f); Fitted(info[0], 26f, 276f); return;
			}
			Put(lap, word ?? (stage == "" ? "LAP " + N(at) : stage)); Put(info[0], word != null ? " " : part > 0 ? N(cur) + " | " + N(of) : N(at) + " | " + N(laps)); Put(info[1], over || stage == "" ? " " : "LAP " + N(at)); Put(info[2], over || extra ? " " : N(laps - at + 1) + " TO GO"); room = 262f - info[0].wide; Fitted(lap, 29f, Mathf.Max(100f, room));
		}
		private int Pages_() { return Mathf.Max(1, (n - stay + turn - 1) / turn); }
		private void Rows()
		{
			if (boardPage >= Pages_()) boardPage = 0;
			for (int i = 0; i < lines.Length; i++) { int p = i < stay ? i : stay + boardPage * turn + i - stay; Paint(lines[i], p); }
			if (rule != null) rule.enabled = boardPage > 0;
		}
		private void Paint(Line r, int place)
		{
			Cell c = r.c; if (place >= n) { c.at = -1; r.seen.alpha = 0f; return; } if (r.seen.alpha == 0f && boardFlip < 0f) r.seen.alpha = 1f;
			int was = c.car; string gap = c.gap.t.text; CarEntry who = c.entry; Show(c, place); bool other = was != c.car || who != c.entry; int car = c.car;
			if (c.digits != null) c.number.enabled = false;
			if (other || level < 5 || gap != c.gap.t.text) Fitted(c.name, c.want, r.room - (style == NBC01 ? 0f : Mathf.Max(style == CW25 ? 62f : 0f, c.gap.wide) + 6f) - (r.arrow != null && style == CW25 ? 12f : 0f));
			Move_ m; int moved = moves.TryGetValue(car, out m) && Time.unscaledTime < m.until ? (m.up ? 1 : 2) : 0, state = c.tint * 4 + moved; if (state == r.state) return; r.state = state;
			bool mine = (c.tint & 1) != 0, inn = (c.tint & 2) != 0; Color text = mine ? Gold : Color.white;
			if (r.arrow != null) { r.arrow.enabled = moved > 0; if (moved > 0) r.arrow.sprite = s_board[moved == 1 ? 3 : 4]; }
			if (style == NAS25) { r.field.sprite = s_board[inn ? 1 : 0]; c.name.t.color = inn ? (mine ? Crimson : Ink) : text; c.place.t.color = c.gap.t.color = inn ? Ink : Color.white; return; }
			c.name.t.color = text;
			if (style == CW25) { c.back.enabled = inn; r.edge.color = moved == 1 ? new Color32(250, 74, 12, 255) : new Color32(48, 52, 56, 255); r.arrow.color = moved == 1 ? new Color32(250, 90, 20, 255) : (Color32)Color.white; c.gap.t.color = playoffs && !inn ? new Color32(168, 172, 176, 255) : (Color32)Color.white; return; }
			if (style == FOX26) { Color32 e = moved == 0 ? r.back : moved == 1 ? new Color32(40, 200, 80, 255) : new Color32(214, 40, 60, 255); r.edge.color = e; r.arrow.color = e; c.place.t.enabled = moved == 0; }
		}
		// every frame of a race that is not paused: 8 s a page, then the lower places fade over
		private void RunBoard(float dt)
		{
			if (n == 0) return; boardT += dt;
			if (boardFlip < 0f) { if (boardT < 8f || Pages_() < 2) return; boardT = 0f; boardFlip = 0f; }
			float was = boardFlip; boardFlip += dt; if (was < 0.2f && boardFlip >= 0.2f) { boardPage = (boardPage + 1) % Pages_(); Rows(); }
			float k = boardFlip < 0.2f ? 1f - boardFlip / 0.2f : Mathf.Clamp01((boardFlip - 0.2f) / 0.2f); for (int i = stay; i < lines.Length; i++) lines[i].seen.alpha = lines[i].c.at < 0 ? 0f : k;
			if (boardFlip >= 0.4f) boardFlip = -1f;
		}
		private void FirstBoard() { moves.Clear(); boardPage = 0; boardT = 0f; boardFlip = -1f; if (lines != null) foreach (Line r in lines) r.seen.alpha = r.c.at < 0 ? 0f : 1f; }

		// ---- the game's displays make room
		private void Aside(Transform all, Rect room)
		{
			float k = transform.localScale.x, x = TOWER * k / room.width, now = Time.unscaledTime; if (s_drop == x && now < asideNext && now > asideNext - 1f) return; if (s_drop != x) { Raise(); s_drop = x; } asideNext = now + 0.2f;
			for (int i = 0; i < all.childCount; i++)
			{
				Transform p = all.GetChild(i); if (p != holder && Array.IndexOf(Places, p.name) < 0) continue;
				for (int j = 0; j < p.childCount; j++)
				{
					RectTransform r = p.GetChild(j) as RectTransform; if (r == null || r == transform) continue; Vector2 a = r.anchorMin; if (a != r.anchorMax || r.name.Contains("Burnout")) continue;
					if (a.x != 0f) continue; r.anchorMin = r.anchorMax = new Vector2(x, a.y); s_right.Add(r);
				}
			}
		}
		private static readonly List<RectTransform> s_right = new List<RectTransform>();
		private static void Settle()
		{
			foreach (RectTransform r in s_right) if (r != null && r.anchorMin == r.anchorMax && r.anchorMin.x < 0.5f) r.anchorMin = r.anchorMax = new Vector2(0f, r.anchorMin.y);
			s_right.Clear();
		}

		// ---- the three new bars that scroll
		private void Bar01(Transform at, TextMeshProUGUI like)      // FOX's first one
		{
			Color white = Color.white; Pic("Back", at, null, -1000f, 0f, WIDE + 2000f, 60f, new Color32(6, 6, 8, 224)); Pic("Edge", at, null, -1000f, 60f, WIDE + 2000f, 2f, new Color32(70, 70, 74, 255)); Queue(at, like, 360f, 2f, WIDE - 360f, 56f); Pic("Outer", at, null, -1000f, 0f, 1000f, 60f, new Color32(4, 4, 5, 245));
			Pic("Tab", at, s_board[8], 0f, 0f, 380f, 70f, white); Series(at, 200f, 34f, 280f, 58f); Pic("LapTab", at, s_board[9], 60f, 70f, 320f, 32f, white); flag = Pic("Flag", at, s_tnt[7], 146f, 76f, 26f, 19f, Green); lap = Text(at, like, "Lap", " ", 212f, 150f, 23f, 86f, TextAlignmentOptions.TopLeft, Gold, false);
		}
		private void Bar05(Transform at, TextMeshProUGUI like)      // NBC and TNT in the first years of the Chase
		{
			Color white = Color.white; Pic("Frame", at, s_board[10], 40f, 0f, WIDE + 1000f, 102f, white); Series(at, 96f, 20f, 74f, 30f); lap = Text(at, like, "Lap", " ", 152f, 220f, 24f, 20f, TextAlignmentOptions.TopLeft, white, true); flag = Pic("Flag", at, s_slant, 388f, 7f, 42f, 25f, Green);
			Text(at, like, "Head", "INTERVALS", 456f, 170f, 23f, 21f, TextAlignmentOptions.Top, white, true); Queue(at, like, 60f, 37f, WIDE - 60f, 62f); brandBack = Pic("SponsorBack", at, s_plate, 1480f, 0f, 280f, 34f, white); Sponsor(at, 1620f, 17f, 240f, 27f);
		}
		private void Bar11(Transform at, TextMeshProUGUI like)
		{
			Color white = Color.white; Pic("Outer", at, null, -1000f, 0f, WIDE + 2000f, 58f, new Color32(12, 12, 13, 255)); Pic("Back", at, s_board[5], 0f, 0f, WIDE, 58f, white); Pic("Band", at, s_board[6], -1000f, 58f, WIDE + 2000f, 42f, white); Series(at, 420f, 30f, 230f, 42f);
			flag = Pic("Flag", at, s_plate, 590f, 13f, 72f, 34f, Green); Text(at, like, "LapHead", "LAP:", 680f, 90f, 25f, 30f, TextAlignmentOptions.TopLeft, Gold, false); lap = Text(at, like, "Lap", " ", 750f, 210f, 25f, 30f, TextAlignmentOptions.TopLeft, white, false);
			Text(at, like, "Leader", "LEADER:", 976f, 130f, 25f, 30f, TextAlignmentOptions.TopLeft, Gold, false); leadPlate = Pic("LeadPlate", at, null, 1102f, 12f, 50f, 35f, white); leadNumber = Pic("LeadNumber", at, null, 1104f, 14f, 46f, 31f, white); leadBox = new Rect(1104f, 14f, 46f, 31f); leadNumber.enabled = false;
			leadName = Text(at, like, "LeadName", " ", 1164f, 280f, 25f, 30f, TextAlignmentOptions.TopLeft, white, false); leadSize = 25f; leadRoom = 276f; Queue(at, like, 0f, 58f, WIDE, 42f); Sponsor(at, 1690f, 29f, 250f, 44f);
		}
		private void NewCell(Cell c, Transform a, TextMeshProUGUI like)
		{
			Color white = Color.white; TextAlignmentOptions left = TextAlignmentOptions.TopLeft, mid = TextAlignmentOptions.Top;
			if (style == FOX01)
			{
				c.box = Pic("Box", a, s_plate, 0f, 11f, 48f, 35f, new Color32(250, 186, 20, 255)); c.plate = Pic("Plate", a, null, 0f, 0f, 1f, 1f, white); c.plate.enabled = false; c.number = Pic("Number", a, null, 0f, 0f, 10f, 10f, white);
				c.place = Text(a, like, "Place", " ", 0f, 48f, 26f, 28.5f, mid, Ink, false); c.name = Text(a, like, "Name", " ", look.name, 420f, 30f, 28.5f, left, white, false); return;
			}
			if (style == NBC05)
			{
				c.back = Pic("Field", a, null, 98f, 0f, 200f, 31f, white); c.box = Pic("Box", a, s_slant, 0f, 0f, 60f, 31f, new Color32(8, 8, 10, 255)); c.plate = Pic("Plate", a, s_slant, 50f, 0f, 66f, 31f, white); c.number = Pic("Number", a, null, 59f, 3f, 48f, 25f, white);
				c.place = Text(a, like, "Place", " ", 0f, 58f, 25f, 15.5f, mid, white, true); c.name = Text(a, like, "Name", " ", look.name, 320f, 25f, 15.5f, left, white, true); c.gap = Text(a, like, "Gap", " ", look.name, 160f, 24f, 48f, left, white, true); return;
			}
			c.back = Pic("Field", a, s_board[6], 0f, 0f, 200f, 42f, white); c.box = Pic("Rule", a, null, 0f, 3f, 2f, 36f, new Color32(14, 14, 15, 255)); c.plate = Pic("Plate", a, null, 62f, 5f, 48f, 32f, white); c.number = Pic("Number", a, null, 64f, 7f, 44f, 28f, white);
			c.place = Text(a, like, "Place", " ", 6f, 52f, 27f, 21f, mid, Gold, false); c.name = Text(a, like, "Name", " ", look.name, 320f, 27f, 21f, left, white, false);
		}
	}
}
