// NH5 Enhancements - setting Speedometer (its own setting since 2026-12-27, tester; before a part of Lap Counter). Styles: 1 NASCAR 26, 2 NASCAR 09, 3 NASCAR 08, 4 Thunder 2004, 5 Heat Evolution / Heat 2, 6 Heat 3, 7 NASCAR 21: Ignition (HudIgnition.cs).
// NASCAR 09 (2026-12-27, tester's picture: "Let's do NASCAR 09s as well, and yes at the same spot"). Speed, gear, revs, lap and position in one panel at the bottom right.
// It stands in the game's speed display (dial and in-car box alike), so it comes and goes with it, and while it is seen the game's lap counter and position counter are not drawn (another style picked for them stays). Split screen keeps Heat 5's.
// NASCAR 08 (2026-12-27, tester's picture: "let's do the speedometer and the card") uses the same frame for its dial: revs, speed, gear, a shift light and four warning lights - low fuel, too hot,
// engine, tires - that go on where the game's own warnings do. Its card with place and lap is made in LapPanel.cs.
// Thunder 2004 (2026-12-27, tester's picture: "the speedometer and lap card for this too"): dial with draft meter, fuel pointer and two warning signs. In that game it is at the bottom left; here at the bottom right (tester), so Heat 5's track map stays where it is. The lap card with the flag light is in LapPanel.cs.
// NASCAR 26 (2026-12-27, tester): glass panel at the bottom right with revs in numbers, rev bar, gear, speed and a DRAFT sign, beside the lap panel in LapPanel.cs.
// The older Heat games (2026-12-28, tester): NASCAR Heat Evolution and Heat 2 have the same dial (glowing blue-green, speed beside it), Heat 3 a blue dial with the speed
// in a ring that turns red at the limit; Heat 4's is Heat 5's own. Places, sizes and the start of the red part for each series are those of the games' prefabs; they stand where Heat 5's dial stands.
// The panels are our own drawings (tools/make_hud_nine.py, make_hud_eight.py, make_hud_thunder.py, make_hud_26.py, make_hud_heat.py -> HudNine.bin, HudEight.bin, HudThunder.bin, HudTwentySix.bin, HudHeat.bin); the font is the LiberationSans that comes with the game's text system.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using PhysicsObjects;
using PhysType;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace H5PitRoad
{
	internal sealed partial class HudNine : MonoBehaviour
	{
		private const int TW = 1180, TH = 300; private const float W = 590f, H = 150f, RIGHT = 35f, UP = 36f, LIFT = 128f, LIFT8_CAR = 240f, LIFT8 = 60f, LIFT4_CAR = 272f, LIFT4 = 94f, LIFT1_CAR = 82f, LIFT1 = -90f, LIFT5_CAR = 182f;      // the displays stand 35 / 35 from the corner
		private const float BAR0 = 125f / W, BAR1 = 487f / W, REVS = 10000f;                                               // the ends of the rev bar; the game's dial goes to 10000
		private const int REDLINE = 0x20;                                                                                  // LCarPacket.status_flags, as in the game's RedlineAlert
		private const string Grey = "<color=#A8A9AA>";
		private static int s_frame = -10, s_errors; private static bool s_timed; private static int s_told; private static float s_split = -99f;
		private static bool s_lapSeen, s_posSeen;
		private static Sprite s_base, s_lit, s_tail; private static TMP_FontAsset s_font;

		private VSSpeedometer owner; private GameObject go; private TextMeshProUGUI speed, gear, lap, pos, head, unit, lapHead, posHead, srcSpeed, srcGear; private Image lit;
		private Graphic[] own; private bool hidden, inCar; private float lifted; private int style, level, viewport = -1, atLap = -1, ofLap = -1, atPos = -1, ofPos = -1; private float next, look;
		private readonly List<RectTransform> above = new List<RectTransform>();

		// seen in this frame or the last one
		private static bool Seen { get { return Time.frameCount - s_frame <= 2; } }
		private static bool On { get { return H5Horsepower.Horsepower.Speedometer >= 1 && s_errors <= 3 && Time.unscaledTime - s_split >= 1f; } }

		// ---- the game's counters at the top
		private sealed class Covered { public Component owner; public Graphic[] own; public bool hidden; }
		private static Covered s_lapCover, s_posCover;

		public static void Install(Harmony h)
		{
			MethodInfo a = AccessTools.Method(typeof(VSCurrentLapPanel), "Update"), b = AccessTools.Method(typeof(VSInGamePosition), "Update");
			if (a != null) h.Patch(a, null, new HarmonyMethod(typeof(HudNine), "AfterLap")); if (b != null) h.Patch(b, null, new HarmonyMethod(typeof(HudNine), "AfterPosition"));
		}
		private static void AfterLap(VSCurrentLapPanel __instance, int ___m_viewport_idx)
		{
			if (___m_viewport_idx != 0) { s_split = Time.unscaledTime; return; }
			s_lapSeen = true; Cover(ref s_lapCover, __instance, On && H5Horsepower.Horsepower.Speedometer == 2 && H5Horsepower.Horsepower.LapCounter == 0 && Seen && !s_timed); LapPanel.StillBlank();                    // a race with a time limit: the game's clock stays
		}
		private static void AfterPosition(VSInGamePosition __instance, int ___m_viewport_idx)
		{
			if (___m_viewport_idx != 0) { s_split = Time.unscaledTime; return; }
			s_posSeen = true; Cover(ref s_posCover, __instance, ((On && H5Horsepower.Horsepower.Speedometer == 2 && Seen) || (LapPanel.CardUp && s_errors <= 3)) && H5Horsepower.Horsepower.Position == 0);      // another counter stays
		}
		private static void Cover(ref Covered c, Component owner, bool hide)
		{
			try
			{
				if (c != null && c.owner != owner) { Uncover(c); c = null; }
				if (!hide) { if (c != null) { Uncover(c); c = null; } return; }
				if (c == null) c = new Covered { owner = owner, own = Theirs(owner.gameObject) };
				c.hidden = true; foreach (Graphic g in c.own) if (g != null) g.canvasRenderer.SetAlpha(0f);
			}
			catch (Exception ex) { Fail(ex); }
		}
		private static void Uncover(Covered c) { if (!c.hidden) return; c.hidden = false; foreach (Graphic g in c.own) if (g != null) g.canvasRenderer.SetAlpha(1f); }
		private static void Fail(Exception ex) { s_errors++; Entrypoint.Log("speed display failed" + (s_errors > 3 ? " (off now, Heat 5's displays stay)" : "") + ": " + ex); }

		// everything the game draws in a display, without what this plugin put there (names start with H5)
		internal static Graphic[] Theirs(GameObject root)
		{
			List<Graphic> l = new List<Graphic>();
			foreach (Graphic g in root.GetComponentsInChildren<Graphic>(true))
			{
				bool ours = false; for (Transform t = g.transform; t != null && t != root.transform; t = t.parent) if (t.name.StartsWith("H5", StringComparison.Ordinal)) ours = true;
				if (!ours) l.Add(g);
			}
			return l.ToArray();
		}

		// ---- the panel, one for each of the game's two speed displays
		internal static void Attach(VSSpeedometer owner, GameObject root, TextMeshProUGUI src, bool inCar)
		{
			HudNine n = root.GetComponent<HudNine>();                                                       // a split-screen copy brings one without its values
			if (n != null) { n.Back(); n.enabled = false; Destroy(n); }
			Transform old = root.transform.Find("H5Nine"); if (old != null) { old.gameObject.SetActive(false); Destroy(old.gameObject); }
			n = root.AddComponent<HudNine>(); n.owner = owner; n.srcSpeed = src; n.inCar = inCar; s_lapSeen = s_posSeen = s_timed = false;
			foreach (TextMeshProUGUI t in root.GetComponentsInChildren<TextMeshProUGUI>(true)) if (t.name == "Gear") n.srcGear = t;
		}

		private void LateUpdate()
		{
			if (owner == null || srcSpeed == null) return;
			try
			{
				if (Time.unscaledTime >= look || viewport < 0) { look = Time.unscaledTime + 1f; viewport = PitLimitLabel.Viewport(owner); }
				if (viewport != 0) s_split = Time.unscaledTime;
				if (!On || viewport != 0) { Back(); return; }
				MGIGameMaster gm = MGIGameMaster.GetGlobal(); int me = gm == null ? -1 : gm.GetFocusCar(0);
				MGIProviderManager all = me < 0 ? null : MGIProviderManager.GetGlobal(); MGIPhysXProvider x = all == null ? null : all.GetPhysXProvider(); LCarPacket p = x == null ? null : x.GetCarPacket(me);
				if (p == null) { Back(); return; }
				int now = H5Horsepower.Horsepower.Speedometer;
				if (go != null && style != now) { Back(); go.transform.SetParent(null, false); Destroy(go); go = null; }
				if (go == null) { style = now; next = 0f; Array.Clear(lamps, 0, lamps.Length); if (now == 1) MakeSix(); else if (now == 7) MakeIgnition(); else if (now >= 5) MakeHeat(); else if (now == 4) MakeThunder(); else if (now == 3) MakeEight(); else Make(); }
				if (style != 1 && style != 7) { Set(speed, srcSpeed.text); Set(gear, srcGear == null ? "" : srcGear.text); }
				bool red = (p.status_flags & REDLINE) != 0, blink = Time.time % 0.2f < 0.1f;
				if (style == 1) Six(p, red && blink);
				else if (style == 7) Ignition(p, red, blink);
				else if (style >= 5) Heat(p, red && blink);
				else if (style == 4) Thunder(p);
				else if (style == 3)
				{
					needle.localEulerAngles = new Vector3(0f, 0f, 157.7f - 22.57f * Mathf.Clamp(p.rpm, 0f, 10600f) / 1000f);
					Show(lamps[4], red && blink);
				}
				else
				{
					lit.fillAmount = BAR0 + (BAR1 - BAR0) * Mathf.Clamp01(p.rpm / REVS);
					lit.color = red && blink ? new Color(1f, 0.12f, 0.1f, 1f) : Color.white;
				}
				if (Time.unscaledTime >= next || Time.unscaledTime < next - 1f) { next = Time.unscaledTime + 0.1f; if (style == 3 || style == 4) Warnings(me); else if (style == 7) IgnitionState(me); else if (style == 2) Counters(gm, me); }
				if (!go.activeSelf) { go.SetActive(true); level = 0; }
				if (level < 5 && style != 1 && style != 7) Level();
				Lift(style == 1 ? (inCar ? LIFT1_CAR : LIFT1) : style >= 5 ? (inCar ? LIFT5_CAR : 0f) : style == 4 ? (inCar ? LIFT4_CAR : LIFT4) : style == 3 ? (inCar ? LIFT8_CAR : LIFT8) : inCar ? LIFT : 0f);
				hidden = true; foreach (Graphic g in own) if (g != null) g.canvasRenderer.SetAlpha(0f);              // the game's display is not drawn, but still runs
				s_frame = Time.frameCount;
				if ((s_told & (1 << style)) == 0 && (style != 2 || (s_lapSeen && s_posSeen && atPos > 0)))
				{
					s_told |= 1 << style;
					Entrypoint.Log((style == 1 ? "NASCAR 26 speed panel on (" : style == 5 ? "Heat 2 dial on (" : style == 6 ? "Heat 3 dial on (" : style == 7 ? "NASCAR 21 Ignition display on (" : style == 4 ? "Thunder 2004 dial on (" : style == 3 ? "NASCAR 08 dial on (" : "NASCAR 09 panel on (") + owner.name + "): " + srcSpeed.text + " mph, gear " + (srcGear == null ? "?" : srcGear.text) + ", " + p.rpm.ToString("0", CultureInfo.InvariantCulture) + " rpm" + (style == 1 || style == 5 ? "" : style == 6 ? ", red from " + redFrom.ToString("0", CultureInfo.InvariantCulture) : style >= 3 ? ", " + warned + (style == 4 ? ", draft " + most.ToString("0.00", CultureInfo.InvariantCulture) : "") : ", lap " + atLap + " of " + ofLap + ", place " + atPos + " of " + ofPos) + ", font " + (speed == null || speed.font == null ? "?" : speed.font.name));
				}
			}
			catch (Exception ex) { Fail(ex); try { Back(); } catch (Exception) { } }
		}
		private void Set(TextMeshProUGUI t, string s)
		{
			if (s == null) s = ""; if (t.text == s) return;
			if (string.IsNullOrEmpty(t.text) || t.text.Trim().Length == 0 || t.text == "-") level = Math.Min(level, 3);                      // the first real number: only now its height can be measured
			t.text = s;
		}

		private void Counters(MGIGameMaster gm, int me)
		{
			s_timed = gm.IsContestTimeLimited(); LCarStats c = gm.GetFocusCarStats(0);
			int laps = !s_lapSeen || s_timed ? 0 : gm.GetNumLaps(), at = c == null ? 0 : Math.Max(c.cur_lap, 0), place = 0, n = 0;      // the game showed no lap or place in this session (practice): no "of"
			if (laps > 0) at = Math.Max(1, Math.Min(at, laps));
			place = Place(me, out n);
			if (at != atLap || laps != ofLap) { atLap = at; ofLap = laps; Set(lap, Pair(at, laps)); }
			if (place != atPos || n != ofPos) { atPos = place; ofPos = n; Set(pos, Pair(place, n)); }
		}
		// 0 = the game shows no place in this session
		internal static int Place(int me, out int n) { n = 0; return s_posSeen ? PlaceOf(me, out n) : 0; }
		internal static int PlaceOf(int me, out int n)
		{
			n = 0;
			LPlaceList l; PhysDLL.LMPhysicsGetPlaceList(out l); if (l.car_by_place == null) return 0;
			n = Math.Min(l.cnt, l.car_by_place.Length); for (int i = 0; i < n; i++) if (l.car_by_place[i] == me) return i + 1;
			return 0;
		}

		// the same limits as the game's own warnings (VSDamageIndicators in its prefab)
		private void Warnings(int me)
		{
			LCarComponentStatus c; PhysDLL.LMPhysicsGetCarComponentStatus(out c, me); float[] d = c.damage_amount;
			bool tire = d != null && d.Length >= 6 && Math.Max(Math.Max(d[2], d[3]), Math.Max(d[4], d[5])) >= 0.8f;
			if (c.tire_status != null)                                                                      // a flat: one tire at 0 % rubber while others are not
			{
				float least = 1f, most = 0f; foreach (LTireStatus t in c.tire_status) { least = Math.Min(least, t.wear); most = Math.Max(most, t.wear); }
				if (least < 0.005f && most > 0.02f) tire = true;
			}
			bool hot = c.oil_temp >= 260f, engine = d != null && d.Length >= 2 && d[1] >= 0.8f;
			if (style == 4)
			{
				Show(lamps[0], hot || engine); Show(lamps[1], tire);
				Chassis ch = MGIProviderManager.GetGlobal().GetDefaultChassis(); float full = ch == null ? 0f : ch.fuel_capacity * 3.79f;                      // as the game's own gauge
				float part = full > 0f ? Mathf.Clamp01(c.fuel / full) : 1f; fuel.localEulerAngles = new Vector3(0f, 0f, -217f + 69f * part);
				if (warned == "") warned = "fuel " + (part * 100f).ToString("0", CultureInfo.InvariantCulture) + "%, oil " + c.oil_temp.ToString("0", CultureInfo.InvariantCulture);
				return;
			}
			Show(lamps[0], c.est_fuel_per_lap > 0f && c.fuel / c.est_fuel_per_lap <= 2f); Show(lamps[1], hot); Show(lamps[2], engine); Show(lamps[3], tire);
			if (warned == "") warned = "fuel for " + (c.est_fuel_per_lap > 0f ? (c.fuel / c.est_fuel_per_lap).ToString("0.0", CultureInfo.InvariantCulture) : "?") + " laps, oil " + c.oil_temp.ToString("0", CultureInfo.InvariantCulture);
		}
		private static void Show(Image i, bool on) { if (i.enabled != on) i.enabled = on; }
		private string warned = "";

		private static string Pair(int a, int b) { return (a > 0 ? a.ToString(CultureInfo.InvariantCulture) : "-") + (b > 0 ? Grey + " / " + b.ToString(CultureInfo.InvariantCulture) + "</color>" : ""); }

		// Heat 5's display again
		private void Back()
		{
			if (go != null && go.activeSelf) go.SetActive(false);
			Lift(0f);
			if (most > 0f) { Entrypoint.Log("Thunder 2004 dial: strongest draft " + most.ToString("0.00", CultureInfo.InvariantCulture) + ", all bars at " + FULL.ToString("0.00", CultureInfo.InvariantCulture)); most = 0f; }
			if (!hidden) return;
			hidden = false; foreach (Graphic g in own) if (g != null) g.canvasRenderer.SetAlpha(1f);
		}

		// the pit limit, the rival card and the after you list stand right above the game's display: higher while ours is there
		private void Lift(float up)
		{
			if (up == lifted) return;
			if (lifted == 0f) { above.Clear(); foreach (Transform t in transform) if (t.name.StartsWith("H5", StringComparison.Ordinal) && t.name != "H5Nine") above.Add((RectTransform)t); }
			foreach (RectTransform r in above) if (r != null) r.anchoredPosition += new Vector2(0f, up - lifted);
			lifted = up;
		}

		private RectTransform needle; private readonly Image[] lamps = new Image[5];
		private static Sprite s_dial, s_needle; private static Sprite[] s_lamps;
		// centre and radius of the lights in the drawing: fuel, heat, engine, tires, shift light
		private static readonly float[] Lamps = { 845f, 126f, 104f, 948f, 320f, 104f, 993f, 543f, 104f, 993f, 765f, 104f, 760f, 768f, 60f };
		private const int DW = 640, DH = 520;

		private void MakeEight()
		{
			FindFont();
			if (s_dial == null || s_needle == null || s_lamps == null || s_lamps[4] == null)
			{
				byte[][] raw = HudArt.Read("HudEight.bin", DW, DH, DW, DH, 48, 264);
				s_dial = HudArt.Sprite(HudArt.Texture(raw[0], DW, DH, "H5Eight")); s_needle = HudArt.Sprite(HudArt.Texture(raw[2], 48, 264, "H5EightNeedle"));
				Texture2D on = HudArt.Texture(raw[1], DW, DH, "H5EightLights"); s_lamps = new Sprite[5];
				for (int i = 0; i < 5; i++) { Rect q = Spot(i); s_lamps[i] = HudArt.Sprite(on, new Rect(q.x * 2f, DH - q.yMax * 2f, q.width * 2f, q.height * 2f)); }
			}
			own = Theirs(gameObject);
			GameObject box = RivalCard.Box("H5Nine", transform, 0f, 0f, DW * 0.5f, DH * 0.5f); box.SetActive(false); box.transform.SetAsFirstSibling();
			RectTransform r = (RectTransform)box.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(1f, 0f); r.anchoredPosition = new Vector2(-106f, 37f);
			Transform at = box.transform; RivalCard.Picture("Dial", at, 0f, 0f, DW * 0.5f, DH * 0.5f).sprite = s_dial;
			for (int i = 0; i < 5; i++) { Rect q = Spot(i); lamps[i] = RivalCard.Picture("Light" + i, at, q.x, q.y, q.width, q.height); lamps[i].sprite = s_lamps[i]; lamps[i].enabled = false; }
			Image n = RivalCard.Picture("Needle", at, 0f, 0f, 24f, 132f); n.sprite = s_needle; needle = n.rectTransform; needle.pivot = new Vector2(0.5f, 30f / 264f); needle.anchoredPosition = new Vector2(117.6f, -126f);
			speed = Text(at, "Speed", 118f, 120f, TextAlignmentOptions.TopRight, new Color32(20, 20, 20, 255)); gear = Text(at, "Gear", 124f, 60f, TextAlignmentOptions.Top, Color.white);
			warned = ""; go = box;
		}
		// ---- Thunder 2004: units of the drawing, 0.3 on the screen, its corner is 50, 25
		private const float HX = (541f - 50f) * 0.3f, HY = (698f - 25f) * 0.3f;                                             // the middle of the dial
		private static Sprite s_tDial, s_tNeedle, s_tFuel, s_tBar; private static Sprite[] s_tSigns;
		private RectTransform fuel; private readonly Image[] bars = new Image[14]; private float draft, most; private const float FULL = 0.65f;      // all bars: a guess, the log names the strongest draft seen
		private void MakeThunder()
		{
			FindFont();
			if (s_tDial == null || s_tNeedle == null || s_tFuel == null || s_tBar == null || s_tSigns == null || s_tSigns[1] == null)
			{
				byte[][] raw = HudArt.Read("HudThunder.bin", 636, 660, 636, 660, 72, 264, 36, 36, 870, 300, 256, 256, 40, 76);
				s_tDial = HudArt.Sprite(HudArt.Texture(raw[0], 636, 660, "H5Thunder")); Texture2D on = HudArt.Texture(raw[1], 636, 660, "H5ThunderSigns");
				s_tSigns = new[] { HudArt.Sprite(on, new Rect(0f, 2f, 112f, 136f)), HudArt.Sprite(on, new Rect(512f, 10f, 124f, 128f)) };
				s_tNeedle = HudArt.Sprite(HudArt.Texture(raw[2], 72, 264, "H5ThunderNeedle")); s_tFuel = HudArt.Sprite(HudArt.Texture(raw[3], 36, 36, "H5ThunderFuel")); s_tBar = HudArt.Sprite(HudArt.Texture(raw[6], 40, 76, "H5ThunderBar"));
			}
			own = Theirs(gameObject);
			GameObject box = RivalCard.Box("H5Nine", transform, 0f, 0f, 318f, 330f); box.SetActive(false); box.transform.SetAsFirstSibling();
			RectTransform r = (RectTransform)box.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(1f, 0f);
			Transform at = box.transform; RivalCard.Picture("Dial", at, 0f, 0f, 318f, 330f).sprite = s_tDial;
			for (int i = 0; i < bars.Length; i++)
			{
				float a = (126.4f - 5.55f * i) * Mathf.Deg2Rad; bars[i] = RivalCard.Picture("Draft" + i, at, 0f, 0f, 20f, 38f); bars[i].sprite = s_tBar; bars[i].enabled = false;
				RectTransform b = bars[i].rectTransform; b.pivot = new Vector2(0.5f, 0.5f); b.anchoredPosition = new Vector2((536f - 50f + 683f * Mathf.Cos(a)) * 0.3f, -(773f - 25f - 683f * Mathf.Sin(a)) * 0.3f); b.localEulerAngles = new Vector3(0f, 0f, 36.4f - 5.55f * i);
			}
			lamps[0] = RivalCard.Picture("Damage", at, 0f, 261f, 56f, 68f); lamps[1] = RivalCard.Picture("Wheels", at, 256f, 261f, 62f, 64f);
			for (int i = 0; i < 2; i++) { lamps[i].sprite = s_tSigns[i]; lamps[i].enabled = false; }
			Image f = RivalCard.Picture("Fuel", at, 0f, 0f, 18f, 18f); f.sprite = s_tFuel; fuel = f.rectTransform; fuel.pivot = new Vector2(0.5f, 0.5f - 402f * 0.3f / 18f); fuel.anchoredPosition = new Vector2(HX, -HY); fuel.localEulerAngles = new Vector3(0f, 0f, -148f);
			Image n = RivalCard.Picture("Needle", at, 0f, 0f, 36f, 132f); n.sprite = s_tNeedle; needle = n.rectTransform; needle.pivot = new Vector2(0.5f, 81f / 264f); needle.anchoredPosition = new Vector2(HX, -HY);
			speed = Text(at, "Speed", 196.6f, 100f, TextAlignmentOptions.Top, new Color32(20, 18, 40, 255)); gear = Text(at, "Gear", 180.6f, 60f, TextAlignmentOptions.Top, Color.white);
			warned = ""; draft = most = 0f; go = box;
		}
		private void Thunder(LCarPacket p)
		{
			needle.localEulerAngles = new Vector3(0f, 0f, 212f - 22.3f * Mathf.Clamp(p.rpm, 0f, 10500f) / 1000f);
			float aero = MGIRumbleController.GetAero(p.draft_gauge, Mathf.Abs(p.speed)); if (aero > most) most = aero;              // the game's own measure: its DRAFT sign comes on at 0.217; nothing below 100 mph
			draft = Mathf.Lerp(draft, Mathf.Clamp01(aero / FULL), Mathf.Clamp01(Time.deltaTime * 5f));
			int n = Mathf.RoundToInt(draft * bars.Length); for (int i = 0; i < bars.Length; i++) Show(bars[i], i < n);
		}
		// ---- the older Heat games: the dial is 240 x 240 in the lower right corner of the display (300 x 300), its middle at 180, 182 from the top left
		private const float OX = 180f, OY = 182f;
		private static Sprite s_hDial, s_hNeedle, s_hDial3, s_hRing, s_hWhite, s_hRed, s_hNeedle3;
		private Image needleArt; private TextMeshProUGUI shade, unitShade; private float redFrom;
		private void MakeHeat()
		{
			FindFont();
			if (s_hDial == null || s_hNeedle == null || s_hDial3 == null || s_hRing == null || s_hWhite == null || s_hRed == null || s_hNeedle3 == null)
			{
				byte[][] raw = HudArt.Read("HudHeat.bin", 480, 480, 48, 264, 480, 480, 256, 256, 480, 480, 480, 480, 48, 128);
				s_hDial = HudArt.Sprite(HudArt.Texture(raw[0], 480, 480, "H5Heat2")); s_hNeedle = HudArt.Sprite(HudArt.Texture(raw[1], 48, 264, "H5Heat2Needle")); s_hDial3 = HudArt.Sprite(HudArt.Texture(raw[2], 480, 480, "H5Heat3"));
				s_hRing = HudArt.Sprite(HudArt.Texture(raw[3], 256, 256, "H5Heat3Ring")); s_hWhite = HudArt.Sprite(HudArt.Texture(raw[4], 480, 480, "H5Heat3White")); s_hRed = HudArt.Sprite(HudArt.Texture(raw[5], 480, 480, "H5Heat3Red"));
				s_hNeedle3 = HudArt.Sprite(HudArt.Texture(raw[6], 48, 128, "H5Heat3Needle"));
			}
			own = Theirs(gameObject); bool three = style == 6;
			GameObject box = RivalCard.Box("H5Nine", transform, 0f, 0f, 300f, 302f); box.SetActive(false); box.transform.SetAsFirstSibling();
			RectTransform r = (RectTransform)box.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(1f, 0f); r.anchoredPosition = new Vector2(0f, -2f);
			Transform at = box.transform; RivalCard.Picture("Dial", at, 60f, 62f, 240f, 240f).sprite = three ? s_hDial3 : s_hDial; shade = unitShade = null;
			if (three)
			{
				redFrom = RedFrom(); float part = (redFrom * 0.027f - 135f) / 360f;                                 // from the top clockwise to the red part: number 0 stands at -135 degrees, 27 degrees for 1000
				Image w = RivalCard.Picture("Rim", at, 60f, 62f, 240f, 240f), e = RivalCard.Picture("RimRed", at, 60f, 62f, 240f, 240f); w.sprite = s_hWhite; e.sprite = s_hRed;
				w.type = e.type = Image.Type.Filled; w.fillMethod = e.fillMethod = Image.FillMethod.Radial360; w.fillOrigin = e.fillOrigin = (int)Image.Origin360.Top;
				w.fillClockwise = true; w.fillAmount = part; e.fillClockwise = false; e.fillAmount = 1f - part;
				lamps[0] = RivalCard.Picture("Ring", at, OX - 64f, OY - 64f, 128f, 128f); lamps[0].sprite = s_hRing; lamps[0].enabled = false;
			}
			needleArt = RivalCard.Picture("Needle", at, 0f, 0f, 24f, three ? 64f : 132f); needleArt.sprite = three ? s_hNeedle3 : s_hNeedle; needle = needleArt.rectTransform;
			needle.pivot = new Vector2(0.5f, three ? -52f / 64f : 15f / 132f); needle.anchoredPosition = new Vector2(OX, -OY);
			gear = Text(at, "Gear", OX + 0.5f - 30f, 60f, TextAlignmentOptions.Top, Color.white);
			if (three) { speed = Narrow(at, "Speed", OX + 0.5f, 0.5f, 0.86f, TextAlignmentOptions.Top, Color.white); unit = Narrow(at, "Unit", OX + 0.5f, 0.5f, 0.86f, TextAlignmentOptions.Top, Color.white); }
			else
			{
				Color dark = new Color(0f, 0f, 0f, 0.75f);                                                          // the speed stands beside the dial, right on the picture of the race
				shade = Narrow(at, "SpeedShade", 62.5f, 1f, 0.8f, TextAlignmentOptions.TopRight, dark); unitShade = Narrow(at, "UnitShade", 69f, 0f, 0.8f, TextAlignmentOptions.TopLeft, dark); unitShade.text = "MPH";
				speed = Narrow(at, "Speed", 61f, 1f, 0.8f, TextAlignmentOptions.TopRight, Color.white); unit = Narrow(at, "Unit", 67.5f, 0f, 0.8f, TextAlignmentOptions.TopLeft, Color.white);
			}
			unit.text = "MPH"; go = box;
		}
		// Heat 3 (and 4 and 5) begin the red part earlier in the smaller series
		private static float RedFrom()
		{
			ILeagueInfo l = MGI.Types.InterfaceSingleton<LeagueManager, ILeagueManager>.Instance.GetCurrentLeagueInfo(); int k = l == null ? 0 : (int)l.leagueType;
			return k == 1 ? 8650f : k == 2 ? 8400f : k == 3 ? 8160f : 8980f;
		}
		// narrower letters, as in those games; x = left end, middle or right end (side 0, 0.5, 1)
		private TextMeshProUGUI Narrow(Transform at, string name, float x, float side, float k, TextAlignmentOptions how, Color c)
		{
			TextMeshProUGUI t = Text(at, name, x - 120f * k * side, 120f, how, c); t.rectTransform.localScale = new Vector3(k, 1f, 1f); return t;
		}
		private void Heat(LCarPacket p, bool alarm)
		{
			needle.localEulerAngles = new Vector3(0f, 0f, 135f - 27f * Mathf.Clamp(p.rpm, 0f, 10200f) / 1000f);
			if (shade != null) Set(shade, srcSpeed.text);
			if (style == 6) { Show(lamps[0], alarm); needleArt.color = alarm ? Color.red : Color.white; }
		}
		// ---- NASCAR 26: 412 x 115, 100 from the right and 60 from the bottom of the screen (measured in the tester's picture)
		private static Sprite s_xBase, s_xBar, s_xEnd, s_xNums, s_xDraft, s_xPos; private static Sprite[] s_xDigits;
		private const string Signs = "0123456789RN";
		internal sealed class Number { public readonly Image[] at = new Image[5]; public string text; public float x, y, high, side; }
		private Number nRevs, nGear, nSpeed; private Image barEnd, draftOn; private float revsNext, draftFor; private bool drafting;
		internal static Sprite PosWord { get { return s_xPos; } }
		internal static void SixArt()
		{
			if (s_xBase == null || s_xBar == null || s_xEnd == null || s_xNums == null || s_xDraft == null || s_xPos == null || s_xDigits == null || s_xDigits[0] == null)
			{
				byte[][] raw = HudArt.Read("HudTwentySix.bin", 824, 230, 500, 40, 12, 40, 508, 48, 232, 46, 1152, 144, 270, 146);
				s_xBase = HudArt.Sprite(HudArt.Texture(raw[0], 824, 230, "H5Six")); s_xBar = HudArt.Sprite(HudArt.Texture(raw[1], 500, 40, "H5SixBar")); s_xEnd = HudArt.Sprite(HudArt.Texture(raw[2], 12, 40, "H5SixEnd"));
				s_xNums = HudArt.Sprite(HudArt.Texture(raw[3], 508, 48, "H5SixNumbers")); s_xDraft = HudArt.Sprite(HudArt.Texture(raw[4], 232, 46, "H5SixDraft"));
				Texture2D d = HudArt.Texture(raw[5], 1152, 144, "H5SixDigits"); s_xDigits = new Sprite[Signs.Length]; for (int i = 0; i < s_xDigits.Length; i++) s_xDigits[i] = HudArt.Sprite(d, new Rect(96f * i, 0f, 96f, 144f));
				s_xPos = HudArt.Sprite(HudArt.Texture(raw[6], 270, 146, "H5SixPos"));
			}
		}
		private void MakeSix()
		{
			SixArt();
			own = Theirs(gameObject);
			GameObject box = RivalCard.Box("H5Nine", transform, 0f, 0f, 412f, 115f); box.SetActive(false); box.transform.SetAsFirstSibling();
			RectTransform r = (RectTransform)box.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(1f, 0f); r.anchoredPosition = new Vector2(-65f, 25f);
			Transform at = box.transform; LapPanel.Glass(at, 412f, 115f);
			RivalCard.Picture("Panel", at, 0f, 0f, 412f, 115f).sprite = s_xBase;
			lit = RivalCard.Picture("Revs", at, 12f, 84f, 250f, 20f); lit.sprite = s_xBar; lit.type = Image.Type.Filled; lit.fillMethod = Image.FillMethod.Horizontal; lit.fillOrigin = 0;
			barEnd = RivalCard.Picture("RevsEnd", at, 12f, 84f, 6f, 20f); barEnd.sprite = s_xEnd; RivalCard.Picture("RevNumbers", at, 10f, 82f, 254f, 24f).sprite = s_xNums;
			draftOn = RivalCard.Picture("Draft", at, 279.5f, 77f, 116f, 23f); draftOn.sprite = s_xDraft; draftOn.enabled = false; drafting = false; draftFor = 0f;
			nRevs = Digits(at, "Rpm", 171.5f, 68f, 59f, 1f); nGear = Digits(at, "Gear", 240.5f, 66.5f, 49.5f, 0.5f); nSpeed = Digits(at, "Speed", 366.5f, 68.5f, 49.5f, 1f);
			revsNext = 0f; go = box;
		}
		internal static Number Digits(Transform at, string name, float x, float y, float high, float side)
		{
			Number n = new Number { x = x, y = y, high = high, side = side };
			for (int i = 0; i < n.at.Length; i++) { n.at[i] = RivalCard.Picture(name + i, at, 0f, 0f, 48f, 72f); n.at[i].enabled = false; }
			return n;
		}
		// x = left end, middle or right end (side 0, 0.5, 1), y = the foot of the digits
		internal static void Write(Number n, string s)
		{
			if (s == null) s = ""; if (n.text == s) return; n.text = s;
			int c = 0; foreach (char q in s) if (Signs.IndexOf(q) >= 0) c++; c = Math.Min(c, n.at.Length);
			float k = n.high / 59f; if (c == 5) k *= 0.8f; float w = 34.6f * k, x = n.x - w * c * n.side; int i = 0;
			foreach (char q in s)
			{
				int d = Signs.IndexOf(q); if (d < 0 || i >= c) continue;
				Image m = n.at[i++]; m.sprite = s_xDigits[d]; m.rectTransform.sizeDelta = new Vector2(48f * k, 72f * k); m.rectTransform.anchoredPosition = new Vector2(x - 8f * k, -(n.y - 64f * k)); Show(m, true); x += w;
			}
			for (; i < n.at.Length; i++) Show(n.at[i], false);
		}
		private void Six(LCarPacket p, bool alarm)
		{
			Write(nSpeed, srcSpeed.text); Write(nGear, srcGear == null ? "" : srcGear.text);
			if (Time.unscaledTime >= revsNext || Time.unscaledTime < revsNext - 1f) { revsNext = Time.unscaledTime + 0.05f; Write(nRevs, Mathf.Max(0, Mathf.RoundToInt(p.rpm)).ToString(CultureInfo.InvariantCulture)); }
			float end = 9.3f + 23f * Mathf.Clamp(p.rpm, 0f, 10600f) / 1000f - 15f; bool any = end > 0f; Show(lit, any); Show(barEnd, any);          // number n stands at 9.3 + 23 n, the end of the bar leans 6 to the right
			if (any) { lit.fillAmount = end / 250f; barEnd.rectTransform.anchoredPosition = new Vector2(12f + end, -84f); }
			lit.color = barEnd.color = alarm ? new Color(1f, 0.25f, 0.2f, 1f) : new Color(0.16f, 0.7f, 1f, 1f);
			float aero = MGIRumbleController.GetAero(p.draft_gauge, Mathf.Abs(p.speed)); bool now = aero > (drafting ? 0.167f : 0.217f);          // when Heat 5's own DRAFT sign comes and goes
			draftFor = now == drafting ? 0f : draftFor + Time.deltaTime; if (draftFor > 0.2f) { drafting = now; draftFor = 0f; }
			Show(draftOn, drafting);
		}

		// whole pixels of the drawing
		private static Rect Spot(int i)
		{
			float x = (Lamps[i * 3] - 38f) * 0.3f, y = (Lamps[i * 3 + 1] - 10f) * 0.3f, k = Lamps[i * 3 + 2] * 0.3f + 1.5f;
			return Rect.MinMaxRect(Mathf.Floor((x - k) * 2f) * 0.5f, Mathf.Floor((y - k) * 2f) * 0.5f, Mathf.Min(DW * 0.5f, Mathf.Ceil((x + k) * 2f) * 0.5f), Mathf.Ceil((y + k) * 2f) * 0.5f);
		}

		private void Make()
		{
			Pictures(); own = Theirs(gameObject);
			GameObject box = RivalCard.Box("H5Nine", transform, 0f, 0f, W, H); box.SetActive(false); box.transform.SetAsFirstSibling();
			RectTransform r = (RectTransform)box.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(1f, 0f); r.anchoredPosition = new Vector2(RIGHT, UP);
			Transform at = box.transform;
			RivalCard.Picture("Tail", at, W - 0.5f, 0f, 300f, H).sprite = s_tail;                               // the band goes on when the displays are made smaller in the options
			RivalCard.Picture("Panel", at, 0f, 0f, W, H).sprite = s_base;
			lit = RivalCard.Picture("Revs", at, 0f, 0f, W, H); lit.sprite = s_lit; lit.type = Image.Type.Filled; lit.fillMethod = Image.FillMethod.Horizontal; lit.fillOrigin = 0;
			Color grey = new Color32(168, 169, 170, 255);
			speed = Text(at, "Speed", 201f, 120f, TextAlignmentOptions.TopRight, Color.white); unit = Text(at, "Unit", 353f, 120f, TextAlignmentOptions.TopLeft, Color.white); unit.text = "Mph";
			head = Text(at, "GearHead", 344f, 80f, TextAlignmentOptions.TopLeft, grey); head.text = "Gear"; gear = Text(at, "Gear", 405f, 60f, TextAlignmentOptions.Top, Color.white);
			lapHead = Text(at, "LapHead", 32f, 80f, TextAlignmentOptions.TopLeft, grey); lapHead.text = "Lap"; lap = Text(at, "Lap", 86f, 200f, TextAlignmentOptions.Top, Color.white);
			posHead = Text(at, "PosHead", 272f, 80f, TextAlignmentOptions.TopLeft, grey); posHead.text = "Pos"; pos = Text(at, "Pos", 300f, 200f, TextAlignmentOptions.Top, Color.white);
			atLap = ofLap = atPos = ofPos = -1; go = box;
		}
		private TextMeshProUGUI Text(Transform at, string name, float x, float w, TextAlignmentOptions how, Color c) { return Text(at, srcSpeed, name, x, w, how, c); }
		internal static TextMeshProUGUI Text(Transform at, TextMeshProUGUI like, string name, float x, float w, TextAlignmentOptions how, Color c)
		{
			TextMeshProUGUI t = RivalCard.Text(name, at, like, x, 0f, w, 80f, 30f);
			if (Whole(s_font)) { t.font = s_font; t.fontSharedMaterial = Plain(); }
			t.color = c; t.alignment = how; t.gameObject.AddComponent<Aim>().how = how; return t;
		}
		// TMP puts the alignment back to the left when a text is switched on for the first time: Line sets it again from here (tester's race with 1.6-test21: every number began at the left edge of its field)
		// It also looks after the letters (2026-12-28, a mod user's photo: solid slanted blocks instead of "0" and "N" on the Thunder 2004 dial, each exactly as big as the letter = the font's picture was gone)
		private sealed class Aim : MonoBehaviour
		{
			internal TextAlignmentOptions how; private float next; private TextMeshProUGUI t;
			private void LateUpdate()
			{
				if (Time.unscaledTime < next && Time.unscaledTime > next - 31f) return; next = Time.unscaledTime + 1f;
				try
				{
					if (t == null) t = GetComponent<TextMeshProUGUI>(); if (t == null || (Whole(t.font) && Drawn(t.fontSharedMaterial) && t.fontSharedMaterial.GetTexture("_MainTex") == t.font.atlas)) return;
					FindFont(); TMP_FontAsset f = s_font != null ? s_font : PitLimitLabel.Font; if (f == null || !Whole(f)) return;
					t.font = f; t.fontSharedMaterial = f == s_font ? Plain() : f.material; t.alignment = how; t.SetAllDirty(); t.ForceMeshUpdate();
					if (s_healed++ < 8) Entrypoint.Log("displays: the letters of " + name + " had lost their picture, put back with " + f.name);
				}
				catch (Exception ex) { next = Time.unscaledTime + 30f; if (s_healed++ < 8) Entrypoint.Log("displays: letters not checked: " + ex.Message); }
			}
		}
		private static int s_healed, s_missing; private static float s_findNext;
		private static bool Drawn(Material m) { return m != null && m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null; }
		private static bool Whole(TMP_FontAsset f) { return f != null && f.atlas != null && Drawn(f.material) && f.material.GetTexture("_MainTex") == f.atlas; }
		// 2026-12-27 tester: the font's own material has a hard black shadow beside the letters. The same without it; the game's own stays as it is
		private static Material s_plain;
		private static Material Plain()
		{
			if (s_plain != null && Drawn(s_plain) && s_plain.GetTexture("_MainTex") == s_font.atlas) return s_plain;
			if (s_plain != null) { Entrypoint.Log("displays: letters made again, the old ones belonged to a font that is gone"); Destroy(s_plain); }
			s_plain = new Material(s_font.material); s_plain.name = "H5Plain"; s_plain.hideFlags = HideFlags.HideAndDontSave;
			string had = string.Join(" ", s_plain.shaderKeywords);
			foreach (string k in new[] { "UNDERLAY_ON", "UNDERLAY_INNER", "GLOW_ON", "BEVEL_ON" }) s_plain.DisableKeyword(k);
			if (s_plain.HasProperty("_UnderlayColor")) s_plain.SetColor("_UnderlayColor", Color.clear);
			Entrypoint.Log("displays: letters without shadow (the font's material has: " + (had == "" ? "nothing" : had) + ")");
			return s_plain;
		}

		private void Level()
		{
			level++;
			if (style == 5) { Line(speed, 44f, 280f); Line(shade, 44f, 281.5f); Line(unit, 21f, 288.5f); Line(unitShade, 21f, 290f); Line(gear, 34f, 266.5f); return; }
			if (style == 6) { Line(speed, 40f, 174f); Line(unit, 19f, 201f); Line(gear, 34f, 266.5f); return; }
			if (style == 4) { Line(speed, 44f, 141.3f, null, true); Line(gear, 42f, 228f, null, true); return; }
			if (style == 3) { Line(speed, 38.5f, 154.2f); Line(gear, 33f, 219.6f); return; }
			Line(speed, 56f, 57.7f); Line(unit, 31f, 68f); Line(head, 30f, 27.3f); Line(gear, 33f, 26.5f); Line(lapHead, 29f, 126.3f); Line(posHead, 29f, 126.3f); Line(lap, ofLap > 999 ? 21f : 28f, 126.3f, lapHead); Line(pos, 28f, 126.3f, posHead);
		}
		// mid = where the middle of the capitals and digits goes, from the top of the panel
		internal static void Line(TextMeshProUGUI t, float size, float mid, TextMeshProUGUI like = null, bool slant = false)
		{
			Aim aim = t.GetComponent<Aim>(); TextAlignmentOptions how = aim != null ? aim.how : t.alignment; if (aim != null && t.font == s_font && Whole(s_font)) t.fontSharedMaterial = Plain(); t.enableAutoSizing = false; t.fontSize = size; t.enableWordWrapping = false; t.overflowMode = TextOverflowModes.Overflow; t.fontStyle = slant ? FontStyles.Bold | FontStyles.Italic : FontStyles.Bold; t.alignment = how;
			t.ForceMeshUpdate(); TMP_TextInfo f = t.textInfo; if (f == null || f.characterInfo == null) return;
			for (int i = 0; i < f.characterCount && i < f.characterInfo.Length; i++)
			{
				TMP_CharacterInfo c = f.characterInfo[i]; if (!c.isVisible || !(char.IsUpper(c.character) || char.IsDigit(c.character))) continue;
				float m = (c.topLeft.y + c.bottomLeft.y) * 0.5f; if (Math.Abs(m) > 100f) return;
				t.rectTransform.anchoredPosition = new Vector2(t.rectTransform.anchoredPosition.x, -mid - m); return;
			}
			if (like != null) t.rectTransform.anchoredPosition = new Vector2(t.rectTransform.anchoredPosition.x, like.rectTransform.anchoredPosition.y);      // only a "-"
		}

		internal static void FindFont()
		{
			// the game's own copy first: Watkins Glen's and Rockingham's track files bring one each, which goes away with the track
			if (Whole(s_font) || Time.unscaledTime < s_findNext) return;
			s_font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF"); string from = "the game";
			if (!Whole(s_font)) { s_font = null; from = "a track file"; foreach (TMP_FontAsset f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>()) if (f != null && f.name == "LiberationSans SDF" && Whole(f)) s_font = f; }
			if (s_font != null)
			{
				s_font.hideFlags |= HideFlags.DontUnloadUnusedAsset; s_font.atlas.hideFlags |= HideFlags.DontUnloadUnusedAsset; s_font.material.hideFlags |= HideFlags.DontUnloadUnusedAsset;
				Entrypoint.Log("displays: LiberationSans from " + from);
			}
			if (s_font == null) { s_findNext = Time.unscaledTime + 30f; if (s_missing++ < 3) Entrypoint.Log("NASCAR 08/09 displays: LiberationSans not found, Heat 5's font instead"); }
		}

		private static void Pictures()
		{
			FindFont();
			if (s_base != null && s_lit != null && s_tail != null) return;
			byte[][] raw = HudArt.Read("HudNine.bin", TW, TH, TW, TH); byte[] a = raw[0], c = new byte[4 * TH * 4];
			for (int y = 0; y < TH; y++) for (int x = 0; x < 4; x++) Buffer.BlockCopy(a, (y * TW + TW - 2) * 4, c, (y * 4 + x) * 4, 4);
			s_base = HudArt.Sprite(HudArt.Texture(a, TW, TH, "H5Nine")); s_lit = HudArt.Sprite(HudArt.Texture(raw[1], TW, TH, "H5NineRevs")); s_tail = HudArt.Sprite(HudArt.Texture(c, 4, TH, "H5NineTail"));
		}
	}
}
