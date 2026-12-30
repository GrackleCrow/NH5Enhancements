// The two tickers that do not scroll but turn pages (2026-12-27, tester's videos of the AAA Texas 500 of 2015 on NBC and the Daytona 500 of 2016 on FOX: "make these two tickers").
// Timed in the videos: NBC shows five cars for 7 s, then each car slides out of its own field to the left and the next follows from the right (half a second); now and then the race name above makes room for the TOP 3.
// FOX shows the three leaders all the time and four of the others for 9 s, then the lines are turned over one after another from the top. Own drawing (tools/make_hud_pages.py); where NBC has its sign stand the sponsors.
using System;
using System.Collections.Generic;
using System.Globalization;
using MGI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace H5PitRoad
{
	internal sealed partial class Ticker
	{
		private const int FOX16 = 10, NBC15 = 11; private const float PITCH = 267.4f, LINE = 29.3f, PLACE = 39f;
		private sealed class Side { public Cell c; public RectTransform body, spot; public CanvasGroup seen, spotSeen, gapSeen; public bool on; public float y; }      // one car of a page; spot = its place, which has a field of its own at NBC
		private sealed class Slot { public Side now, old; }
		private static Sprite[] s_pages;
		private Slot[] slots; private Side[] leaders, top; private int page, per, from; private float span, pageT, flipT = -1f, topT, topK; private RectTransform caption; private CanvasGroup captionSeen, labelSeen; private RectTransform label; private Word captionText, trackText;
		private string shrunk; private bool Paged { get { return style == FOX16 || style == NBC15; } }

		private static void PageArt()
		{
			if (s_pages != null && Array.TrueForAll(s_pages, q => q != null)) return;
			int[] z = { 3000, 244, 628, 86, 320, 86, 416, 86, 2296, 252, 532, 130 }; byte[][] r = HudArt.Read("HudPages.bin", z); Sprite[] s = new Sprite[r.Length];
			for (int i = 0; i < r.Length; i++) s[i] = Cut(r[i], z[i * 2], z[i * 2 + 1], "H5TickerPage" + i, 0f); s_pages = s;
		}

		private void Pages(Transform at, TextMeshProUGUI like)
		{
			Color white = Color.white, pale = new Color32(222, 230, 236, 255); TextAlignmentOptions left = TextAlignmentOptions.TopLeft, mid = TextAlignmentOptions.Top;
			s_shapes.Clear();
			if (style == FOX16)
			{
				per = 4; from = 3; span = 9f; Transform a = RivalCard.Box("Box", at, 82f, 8f, 1148f, 126f).transform; Pic("Frame", a, s_pages[4], 0f, 0f, 1148f, 126f, white); flag = Pic("Flag", a, s_pages[5], 11.5f, 3.6f, 265.5f, 65f, Green);
				string name = EventName(false); captionText = Text(a, like, "Race", name == "" ? "RACE" : name, 14f, 260f, 29f, 22f, mid, white, false); lap = Text(a, like, "Lap", " ", 14f, 260f, 27f, 53f, mid, white, false); Series(a, 144f, 95f, 226f, 42f);
				Transform v = Layer(a, 0f, 0f, 1148f, 126f); Text(v, like, "Leaders", "LEADERS", 335f, 200f, 21.5f, 18.5f, left, white, false); Text(v, like, "Behind", "BEHIND", 494f, 200f, 21.5f, 18.5f, TextAlignmentOptions.TopRight, white, false);
				leaders = new Side[3]; for (int i = 0; i < 3; i++) leaders[i] = Row(v, like, 286f, 5.3f + LINE * (i + 1), pale);
				slots = new Slot[per]; for (int i = 0; i < per; i++) slots[i] = new Slot { now = Row(v, like, 715.5f, 5.3f + LINE * i, pale), old = Row(v, like, 715.5f, 5.3f + LINE * i, pale) };
				return;
			}
			per = 5; from = 0; span = 7f; at = RivalCard.Box("Box", at, 211f, 6f, 1498f, 122f).transform; Pic("Bar", at, s_pages[0], 0f, 0f, 1500f, 122f, white); flag = Pic("Flag", at, s_pages[1], 1040f, 4f, 314f, 43f, Green);
			Series(at, 173f, 24.5f, 280f, 38f); Sponsor(at, 1423f, 51f, 116f, 62f);
			trackText = Theirs(Text(at, like, "Track", TrackName(), 1049f, 182f, 27f, 26f, left, white, false), like, false); Pic("Rule", at, null, 1236f, 10f, 2f, 31f, new Color(1f, 1f, 1f, 0.75f)); lap = Theirs(Text(at, like, "Lap", " ", 1240f, 112f, 26f, 26f, mid, white, false), like, false);
			Narrow(Theirs(Text(at, like, "Intervals", "INTERVALS:", 26f, 130f, 18f, 107.5f, left, white, false), like, true), 116f);
			Transform strip_ = Clip(at, 330f, 5f, 710f, 41.5f); GameObject g = RivalCard.Box("Caption", strip_, 0f, 0f, 710f, 41.5f); caption = (RectTransform)g.transform; captionSeen = g.AddComponent<CanvasGroup>();
			string race = EventName(false); captionText = Theirs(Text(caption, like, "Race", race == "" ? "RUNNING ORDER" : race, 10f, 900f, 28f, 21f, left, white, false), like, false);
			label = Pic("Top3", strip_, s_pages[3], 0f, 0f, 230f, 41.5f, white).rectTransform; Word w = Text(label, like, "Top3Text", "TOP 3", 62f, 150f, 29f, 21f, left, pale, true); labelSeen = w.t.gameObject.AddComponent<CanvasGroup>();
			top = new Side[3];
			for (int i = 0; i < 3; i++)
			{
				Side s = top[i] = new Side { c = new Cell() }; s.c.plate = Pic("Field", strip_, s_pages[2], 0f, 0f, 160f, 41.5f, white); s.body = s.c.plate.rectTransform; s.y = 230f + 160f * i; g = RivalCard.Box("In", s.body, 0f, 0f, 160f, 41.5f); s.gapSeen = g.AddComponent<CanvasGroup>();
				s.c.number = Pic("Number", g.transform, null, 6f, 4f, 56f, 33f, white); s.c.box0 = new Rect(6f, 4f, 56f, 33f); s.c.number.enabled = false; s.c.name = Theirs(Text(g.transform, like, "Name", " ", 68f, 200f, 24f, 21f, left, white, false), like, false); Dummy(s.c, g.transform, like);
			}
			Transform cars_ = Layer(at, 0f, 0f, 1360f, 122f); slots = new Slot[per];
			for (int i = 0; i < per; i++)
			{
				float x0 = 17.5f + PITCH * i; Transform spot = Clip(cars_, x0, 55f, PLACE, 37f), body = Clip(cars_, x0 + PLACE, 55f, PITCH - PLACE - 3f, 40f);
				slots[i] = new Slot { now = Field(spot, body, cars_, like, x0, i == 0), old = Field(spot, body, cars_, like, x0, i == 0) };
			}
		}
		private void Narrow(Word w, float room) { Fitted(w, w.size, room); }
		private static Transform Clip(Transform at, float x, float y, float w, float h) { GameObject g = RivalCard.Box("Clip", at, x, y, w, h); g.AddComponent<RectMask2D>(); return g.transform; }
		private void Dummy(Cell c, Transform at, TextMeshProUGUI like)      // Show writes place and gap too
		{
			if (c.place == null) { c.place = Text(at, like, "Place", " ", 0f, 10f, 10f, 10f, TextAlignmentOptions.TopLeft, Color.white, false); c.place.t.enabled = false; }
			if (c.gap == null) { c.gap = Text(at, like, "Gap", " ", 0f, 10f, 10f, 10f, TextAlignmentOptions.TopLeft, Color.white, false); c.gap.t.enabled = false; }
		}
		// a line of the FOX box
		private Side Row(Transform at, TextMeshProUGUI like, float x, float y, Color pale)
		{
			GameObject g = RivalCard.Box("Car", at, x, y, 421f, LINE); Transform a = g.transform; Side s = new Side { c = new Cell { go = g }, body = (RectTransform)a, seen = g.AddComponent<CanvasGroup>(), y = y }; Cell c = s.c; s.seen.alpha = 0f;
			c.plate = Pic("Plate", a, null, 49f, 0f, 57f, LINE, Color.white); c.number = Pic("Number", a, null, 52f, 2.5f, 51f, LINE - 5f, Color.white); c.box0 = new Rect(52f, 2.5f, 51f, LINE - 5f); c.number.enabled = false;
			c.place = Text(a, like, "Place", " ", 0f, 48f, 23f, LINE * 0.5f, TextAlignmentOptions.Top, pale, false); c.name = Text(a, like, "Name", " ", 112f, 300f, 24f, LINE * 0.5f, TextAlignmentOptions.TopLeft, pale, false); c.name.thin = true; c.gap = Text(a, like, "Gap", " ", 258f, 150f, 23f, LINE * 0.5f, TextAlignmentOptions.TopRight, pale, false); return s;
		}
		// a car of the NBC bar: place, plate and name, the interval below
		private Side Field(Transform spot, Transform body, Transform all, TextMeshProUGUI like, float x0, bool first_)
		{
			GameObject p = RivalCard.Box("Spot", spot, 0f, 0f, PLACE, 37f), g = RivalCard.Box("Car", body, 0f, 0f, PITCH - PLACE, 40f), d = RivalCard.Box("Gap", all, x0, 92f, PITCH, 28f); Transform a = g.transform;
			Side s = new Side { c = new Cell { go = g }, body = (RectTransform)a, spot = (RectTransform)p.transform, seen = g.AddComponent<CanvasGroup>(), spotSeen = p.AddComponent<CanvasGroup>(), gapSeen = d.AddComponent<CanvasGroup>() }; Cell c = s.c; s.seen.alpha = s.spotSeen.alpha = s.gapSeen.alpha = 0f;
			c.back = Pic("Mine", a, null, 0f, 37f, PITCH, 3f, new Color32(255, 236, 40, 255)); c.back.enabled = false; c.plate = Pic("Plate", a, null, 0f, 0f, 50f, 37f, Color.white); c.number = Pic("Number", a, null, 3f, 3f, 44f, 31f, Color.white); c.box0 = new Rect(3f, 3f, 44f, 31f); c.number.enabled = false;
			c.place = Theirs(Text(p.transform, like, "Place", " ", 0f, PLACE, 27f, 18.5f, TextAlignmentOptions.Top, Color.white, false), like, true); c.name = Theirs(Text(a, like, "Name", " ", 52f, 172f, 27f, 18.5f, TextAlignmentOptions.Top, Slate, false), like, false);
			c.gap = Theirs(Text(d.transform, like, "Gap", " ", first_ ? 138f : 84f, 140f, 22f, 15.5f, TextAlignmentOptions.Top, Color.white, false), like, true); return s;
		}
		private static readonly Color Slate = new Color32(52, 58, 64, 255);

		private static string TrackName()
		{
			try { IEventInfo e = MGIOptionsHub.GetGlobal().GetEventInfo(); if (e != null && e.track != null) return Shorter(string.IsNullOrEmpty(e.track.trackName) ? e.track.fullName : e.track.trackName); } catch (Exception ex) { Entrypoint.Log("ticker: no track name: " + ex.Message); }
			return " ";
		}
		// "Texas Motor Speedway" -> "TEXAS"
		internal static string Shorter(string full)
		{
			string s = " " + (full ?? "").Replace("<", "").Trim() + " ";
			foreach (string k in new[] { "International", "Superspeedway", "Motor Speedway", "Speedway", "Raceway", "Motorsports Park", "Race Track", "Racetrack", "Dirt Track", "Road Course", "Raceway Park", "Circuit" })
			{ int i = s.IndexOf(" " + k + " ", StringComparison.OrdinalIgnoreCase); if (i > 0) s = s.Substring(0, i) + " "; }
			s = s.Trim(); return s == "" ? " " : s.ToUpperInvariant();
		}

		private void Fitted(Word w, float size, float room) { w.size = size; Fit(w); if (w.wide > room && w.wide > 1f) { w.size = size * room / w.wide; Fit(w); } }
		private float NameSize { get { return style == FOX16 ? 24f : 27f; } }
		private void Shrink() { if (captionText != null) if (style == FOX16) Fitted(captionText, 29f, 250f); else Fitted(captionText, 28f, 688f); if (trackText != null) Fitted(trackText, 27f, 180f); Fitted(lap, style == FOX16 ? 27f : 26f, style == FOX16 ? 250f : 108f); }

		private void Set(Side s, int place)
		{
			s.on = place < n; if (!s.on) { s.c.at = -1; return; }
			int was = s.c.car; CarEntry who = s.c.entry; string gap = s.c.gap.t.text; Show(s.c, place); if (was == s.c.car && who == s.c.entry && level >= 5 && gap == s.c.gap.t.text) return;
			if (top != null && Array.IndexOf(top, s) >= 0) Fitted(s.c.name, 24f, 86f); else Fitted(s.c.name, NameSize, style == FOX16 ? 290f - s.c.gap.wide : 164f);
		}
		private void FirstPage() { page = 0; pageT = topT = topK = 0f; flipT = -1f; if (top != null) RunTop(0f); }      // the race was started again
		private int Count() { return Mathf.Max(1, (n - from + per - 1) / per); }
		private void FillPages()
		{
			Color c = light.r > 200 ? Ink : Color.white; lap.t.color = c; if (style == FOX16) captionText.t.color = c; else trackText.t.color = c;
			if (light.Equals(Green)) flag.color = new Color32(28, 132, 36, 255);
			if (level < 5 || shrunk != lap.t.text) { Shrink(); shrunk = lap.t.text; } if (page >= Count()) { page = 0; flipT = -1f; }
			if (leaders != null) for (int i = 0; i < leaders.Length; i++) Set(leaders[i], i);
			if (top != null) for (int i = 0; i < top.Length; i++) { Set(top[i], i); top[i].body.gameObject.SetActive(top[i].on); }
			for (int i = 0; i < per; i++) Set(slots[i].now, from + page * per + i);
			Stand();
		}
		// every frame of a race that is not paused
		private void RunPages(float dt)
		{
			if (n == 0) return;
			if (flipT < 0f)
			{
				pageT += dt; if (pageT < span) { if (top != null) RunTop(dt); return; }
				pageT = 0f; int count = Count(); if (count < 2) { if (top != null) RunTop(dt); return; }
				page = (page + 1) % count; flipT = 0f; for (int i = 0; i < per; i++) { Slot s = slots[i]; Side o = s.old; s.old = s.now; s.now = o; Set(s.now, from + page * per + i); }
			}
			else { flipT += dt; pageT += dt; }
			if (flipT > 0.8f) flipT = -1f;
			Stand(); if (top != null) RunTop(dt);
		}
		private static float Ease(float t) { return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t)); }
		private void Stand()
		{
			bool turning = flipT >= 0f; if (leaders != null) foreach (Side s in leaders) s.seen.alpha = s.on ? 1f : 0f;
			for (int i = 0; i < per; i++)
			{
				Side a = slots[i].now, o = slots[i].old; float on = a.on ? 1f : 0f, was = o.on && turning ? 1f : 0f;
				if (style == FOX16)
				{
					float t = turning ? flipT - i * 0.07f : 9f, k = Mathf.Clamp01((t - 0.1f) / 0.18f); o.seen.alpha = was * Mathf.Clamp01(1f - t / 0.1f); a.seen.alpha = on * k; a.body.localScale = new Vector3(1f, Mathf.Max(k, 0.01f), 1f);
					a.body.anchoredPosition = new Vector2(a.body.anchoredPosition.x, -a.y - LINE * 0.5f * (1f - k)); o.body.localScale = Vector3.one; o.body.anchoredPosition = new Vector2(o.body.anchoredPosition.x, -o.y); continue;
				}
				float go = turning ? Ease(flipT / 0.4f) : 1f, come = turning ? Ease((flipT - 0.1f) / 0.4f) : 1f, room = PITCH - PLACE;
				o.body.anchoredPosition = new Vector2(-room * go, 0f); o.seen.alpha = was * (1f - go); a.body.anchoredPosition = new Vector2(room * (1f - come), 0f); a.seen.alpha = on;
				o.spot.anchoredPosition = new Vector2(-PLACE * go, 0f); o.spotSeen.alpha = was * (1f - go); a.spot.anchoredPosition = new Vector2(PLACE * (1f - come), 0f); a.spotSeen.alpha = on;
				o.gapSeen.alpha = turning ? was * Mathf.Clamp01(1f - flipT / 0.1f) : 0f; a.gapSeen.alpha = turning ? on * Mathf.Clamp01((flipT - 0.4f) / 0.12f) : on;
			}
		}
		// NBC: for two of seven pages the three first instead of the name of the race
		private void RunTop(float dt)
		{
			topT = (topT + dt) % (7f * span); float to = topT > 5f * span ? 1f : 0f; if (topK == to && topT > 1f && level >= 5) return;
			topK = Mathf.MoveTowards(topK, to, dt / 0.87f); float k = Ease(topK / 0.25f); caption.anchoredPosition = new Vector2(-180f * k, 0f); captionSeen.alpha = 1f - k;
			for (int i = -1; i < 3; i++)
			{
				float x = 730f * (1f - Ease((topK - 0.25f - (2 - i) * 0.08f) / 0.33f)), see = Mathf.Clamp01((topK - 0.72f) / 0.2f);
				if (i < 0) { label.anchoredPosition = new Vector2(x, 0f); labelSeen.alpha = see; } else { top[i].body.anchoredPosition = new Vector2(top[i].y + x, 0f); top[i].gapSeen.alpha = see; }
			}
		}
	}
}
