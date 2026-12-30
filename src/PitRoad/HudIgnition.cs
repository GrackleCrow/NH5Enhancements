// NH5 Enhancements - Speedometer, style 7: NASCAR 21: Ignition (2026-12-28, tester's picture: "lets add the 21 Ignition speedometer"). A bent rev band that fills blue, then yellow, then red, nine shift lights, revs, oil and water
// temperature, speed, gear, a bar for each tire (green = fresh, yellow, red = worn) and one for the fuel. Own drawing (tools/make_hud_ignition.py -> HudIgnition.bin), the digits are those of the NASCAR 26 style.
// Ignition's letters for the driving aids under the gear are left out, there is "GEAR" instead.
using System;
using System.Collections.Generic;
using System.Globalization;
using PhysicsObjects;
using PhysType;
using UnityEngine;
using UnityEngine.UI;

namespace H5PitRoad
{
	internal sealed partial class HudNine
	{
		private const float IK = 0.46f, IX = 40f, IY = 60f, IW = 354f, IH = 230f;                               // units of the drawing -> screen, where the display begins in them, its size on the screen
		private static Sprite s_iEmpty, s_iMarks, s_iLight, s_iTire, s_iTank, s_iTankMarks;
		private static readonly Color Go = new Color32(120, 190, 80, 255), Soon = new Color32(238, 226, 40, 255), Now = new Color32(240, 52, 44, 255), Dark = new Color32(120, 124, 130, 255);
		private readonly Image[] shift = new Image[9], rubber = new Image[4]; private Image tank; private RevBand revs; private Number nOil, nWater;

		private void MakeIgnition()
		{
			SixArt();
			if (s_iEmpty == null || s_iMarks == null || s_iLight == null || s_iTire == null || s_iTank == null || s_iTankMarks == null)
			{
				byte[][] raw = HudArt.Read("HudIgnition.bin", 708, 460, 708, 460, 28, 28, 36, 56, 40, 112, 40, 112);
				s_iEmpty = HudArt.Sprite(HudArt.Texture(raw[0], 708, 460, "H5Ignition")); s_iMarks = HudArt.Sprite(HudArt.Texture(raw[1], 708, 460, "H5IgnitionMarks")); s_iLight = HudArt.Sprite(HudArt.Texture(raw[2], 28, 28, "H5IgnitionLight"));
				s_iTire = HudArt.Sprite(HudArt.Texture(raw[3], 36, 56, "H5IgnitionTire")); s_iTank = HudArt.Sprite(HudArt.Texture(raw[4], 40, 112, "H5IgnitionTank")); s_iTankMarks = HudArt.Sprite(HudArt.Texture(raw[5], 40, 112, "H5IgnitionTankMarks"));
			}
			own = Theirs(gameObject); redFrom = RedFrom(); speed = unit = gear = shade = unitShade = null;
			GameObject box = RivalCard.Box("H5Nine", transform, 0f, 0f, IW, IH); box.SetActive(false); box.transform.SetAsFirstSibling();
			RectTransform r = (RectTransform)box.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(1f, 0f); r.anchoredPosition = Vector2.zero;
			Transform at = box.transform; RivalCard.Picture("Empty", at, 0f, 0f, IW, IH).sprite = s_iEmpty;
			GameObject b = new GameObject("Revs", typeof(RectTransform), typeof(CanvasRenderer)); b.layer = box.layer; b.transform.SetParent(at, false); RectTransform q = (RectTransform)b.transform; q.anchorMin = q.anchorMax = q.pivot = new Vector2(0f, 1f); q.anchoredPosition = Vector2.zero; q.sizeDelta = new Vector2(IW, IH);
			revs = b.AddComponent<RevBand>(); revs.raycastTarget = false;
			RivalCard.Picture("Marks", at, 0f, 0f, IW, IH).sprite = s_iMarks;
			for (int i = 0; i < shift.Length; i++) { shift[i] = RivalCard.Picture("Shift" + i, at, (428f + 41.5f * i - IX) * IK - 7f, (215f - IY) * IK - 7f, 14f, 14f); shift[i].sprite = s_iLight; }
			for (int i = 0; i < 4; i++) { rubber[i] = RivalCard.Picture("Tire" + i, at, ((i < 2 ? 622f : 613f) + 38f * (i % 2) - IX) * IK, ((i < 2 ? 325f : 391f) - IY) * IK, 18f, 28f); rubber[i].sprite = s_iTire; }      // left front, right front, left rear, right rear
			Image back = RivalCard.Picture("FuelEmpty", at, (730f - IX) * IK, (327f - IY) * IK, 20f, 56f); back.sprite = s_iTank; back.color = new Color(0f, 0f, 0f, 0.6f);
			tank = RivalCard.Picture("Fuel", at, (730f - IX) * IK, (327f - IY) * IK, 20f, 56f); tank.sprite = s_iTank; tank.type = Image.Type.Filled; tank.fillMethod = Image.FillMethod.Vertical; tank.fillOrigin = 0;
			RivalCard.Picture("FuelMarks", at, (730f - IX) * IK, (327f - IY) * IK, 20f, 56f).sprite = s_iTankMarks;
			nSpeed = Digits(at, "Speed", (377f - IX) * IK, (444f - IY) * IK, 106f * IK, 1f); nGear = Digits(at, "Gear", (514f - IX) * IK, (428f - IY) * IK, 84f * IK, 0.5f); nRevs = Digits(at, "Rpm", (779f - IX) * IK, (182f - IY) * IK, 34f * IK, 1f);
			nOil = Digits(at, "Oil", (583f - IX) * IK, (284f - IY) * IK, 34f * IK, 1f); nWater = Digits(at, "Water", (747f - IX) * IK, (284f - IY) * IK, 34f * IK, 1f);
			warned = ""; revsNext = 0f; go = box;
		}

		private void Ignition(LCarPacket p, bool red, bool blink)
		{
			Write(nSpeed, srcSpeed.text); Write(nGear, srcGear == null ? "" : srcGear.text);
			if (Time.unscaledTime >= revsNext || Time.unscaledTime < revsNext - 1f) { revsNext = Time.unscaledTime + 0.05f; Write(nRevs, Mathf.Max(0, Mathf.RoundToInt(p.rpm)).ToString(CultureInfo.InvariantCulture)); }
			revs.Set(Mathf.Clamp(p.rpm / 1000f, 0f, 10.6f), red && blink);
			float first = redFrom * 0.55f, step = (redFrom - first) / (shift.Length - 1);                             // the last one comes on where the red part of this series' dial begins
			for (int i = 0; i < shift.Length; i++) { Color c = red ? (blink ? Now : Dark) : p.rpm < first + step * i ? Dark : i < 5 ? Go : i < 7 ? Soon : Now; if (shift[i].color != c) shift[i].color = c; }
		}
		// ten times a second
		private void IgnitionState(int me)
		{
			LCarComponentStatus c; PhysDLL.LMPhysicsGetCarComponentStatus(out c, me);
			Write(nOil, Mathf.Clamp(Mathf.RoundToInt(c.oil_temp), 0, 999).ToString(CultureInfo.InvariantCulture)); Write(nWater, Mathf.Clamp(Mathf.RoundToInt(c.water_temp), 0, 999).ToString(CultureInfo.InvariantCulture));
			for (int i = 0; i < 4; i++) { float w = c.tire_status != null && c.tire_status.Length > i ? Mathf.Clamp01(c.tire_status[i].wear) : 1f; Tint(rubber[i], w); }
			Chassis ch = MGIProviderManager.GetGlobal().GetDefaultChassis(); float full = ch == null ? 0f : ch.fuel_capacity * 3.79f, part = full > 0f ? Mathf.Clamp01(c.fuel / full) : 1f;      // as on the Thunder dial
			tank.fillAmount = (1f + part * 109f) / 112f; Tint(tank, c.est_fuel_per_lap > 0f && c.fuel / c.est_fuel_per_lap <= 2f ? 0f : Mathf.Max(part, 0.45f) + 0.2f);
			if (warned == "") warned = "fuel " + (part * 100f).ToString("0", CultureInfo.InvariantCulture) + "%, oil " + c.oil_temp.ToString("0", CultureInfo.InvariantCulture) + ", water " + c.water_temp.ToString("0", CultureInfo.InvariantCulture) + ", tires " + (c.tire_status == null ? "?" : string.Join(" ", Array.ConvertAll(c.tire_status, t => (t.wear * 100f).ToString("0", CultureInfo.InvariantCulture))));
		}
		// 1 = green, 0.5 = yellow, 0.2 and less = red
		private static void Tint(Image i, float good)
		{
			Color c = good >= 0.5f ? Color.Lerp(Soon, Go, (good - 0.5f) / 0.3f) : Color.Lerp(Now, Soon, (good - 0.2f) / 0.3f); if (i.color != c) i.color = c;
		}

		// the filled part of the rev band
		private sealed class RevBand : MaskableGraphic
		{
			// thousands of revs, outer and inner point in units of the drawing (the same table as in tools/make_hud_ignition.py)
			private static readonly float[] K = { 0f, 90f, 545f, 106f, 545f, 1f, 98f, 466f, 118f, 469f, 2f, 119f, 392f, 144f, 402f, 3f, 151f, 322f, 180f, 336f, 4f, 196f, 258f, 222f, 277f, 5f, 250f, 207f, 275f, 237f, 6f, 316f, 170f, 334f, 212f, 7f, 390f, 146f, 400f, 204f, 8f, 467f, 139f, 469f, 198f, 9f, 543f, 137f, 543f, 197f, 10f, 617f, 136f, 617f, 197f, 10.6f, 662f, 136f, 662f, 197f };
			private static readonly Color Low = new Color32(0, 122, 156, 235), Mid = new Color32(222, 204, 24, 240), High = new Color32(230, 40, 32, 245);
			private float at; private bool alarm;
			internal void Set(float to, bool warn) { if (Math.Abs(to - at) < 0.01f && warn == alarm) return; at = to; alarm = warn; SetVerticesDirty(); }
			private static float Cut(int k, int i, float t)
			{
				int n = K.Length / 5 - 1; float a = K[Math.Max(0, i - 1) * 5 + k], b = K[i * 5 + k], c = K[(i + 1) * 5 + k], d = K[Math.Min(n, i + 2) * 5 + k]; return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t);
			}
			protected override void OnPopulateMesh(VertexHelper h)
			{
				h.Clear(); if (at < 0.02f) return; int n = Mathf.Max(1, Mathf.CeilToInt(at * 6f)), last = K.Length / 5 - 2;
				for (int s = 0; s <= n; s++)
				{
					float v = at * s / n; int i = Mathf.Clamp((int)v, 0, last); float t = (v - K[i * 5]) / (K[i * 5 + 5] - K[i * 5]);
					Vector2 o = new Vector2((Cut(1, i, t) - IX) * IK, -(Cut(2, i, t) - IY) * IK), e = new Vector2((Cut(3, i, t) - IX) * IK, -(Cut(4, i, t) - IY) * IK), side = (o - e).normalized;
					Color c = alarm ? High : v < 7.7f ? Color.Lerp(Low, Mid, (v - 3.4f) / 1.2f) : Color.Lerp(Mid, High, (v - 7.7f) / 0.5f), none = c; none.a = 0f;
					h.AddVert(o + side * 0.5f, none * color, Vector2.zero); h.AddVert(o - side * 0.5f, c * color, Vector2.zero); h.AddVert(e + side * 0.5f, c * color, Vector2.zero); h.AddVert(e - side * 0.5f, none * color, Vector2.zero);      // soft edges
					if (s == 0) continue; int b = s * 4 - 4; for (int j = 0; j < 3; j++) { h.AddTriangle(b + j, b + j + 4, b + j + 5); h.AddTriangle(b + j, b + j + 5, b + j + 1); }
				}
			}
		}
	}
}
