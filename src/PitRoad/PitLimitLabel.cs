// Pit Road Driving - the pit limit above the speedometer (2026-12-22, tester).
// The game has two speed displays (VSSpeedometer): the dial for outside views and the small box for in-car views. Each gets one text of its own, made with the font, material and
// style of its speed number, as a child of the display - so it shows, hides and fades with it. Seen only while you drive pit road; red from the speed that brings the penalty.
// 2026-12-25 the same text shows the pace speed while the field is lined up for a restart ("RESTART 30 MPH"), red from 5 mph over it.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace H5PitRoad
{
	public static class PitLimitLabel
	{
		private const string Name = "H5PitLimit";
		private class Item { public VSSpeedometer owner; public TextMeshProUGUI text; public RivalCard card; public AfterYouLines lines; public Color normal; public int shown = int.MinValue; public bool red; public Vector2 place; public float beside; }
		private static bool s_overtime; private static float s_lapsAt;
		private static bool Overtime() { return s_overtime; }      // Ticker.cs knows
		private static void Laps()
		{
			if (Math.Abs(Time.unscaledTime - s_lapsAt) < 0.5f) return; s_lapsAt = Time.unscaledTime;
			MGIGameMaster gm = MGIGameMaster.TryGlobal(); MGIPhysXProvider px = MGIPhysXProvider.GetGlobal(); if (gm == null || px == null) return;
			s_overtime = Ticker.Overtime(gm, px);
		}
		private static readonly List<Item> s_items = new List<Item>();
		private static readonly Color Over = new Color(1f, 0.25f, 0.2f, 1f);
		private static FieldInfo f_root, f_viewport;
		private static int s_errors;
		private static bool s_visible, s_told;
		internal static TMP_FontAsset Font;                                       // of the speed number
		private const float NOTICE = 6f;
		private static int s_noticeCar = -1, s_noticeId; private static float s_noticeEnd, s_noticeStart;

		// the rival card in the same place for 6 s, when nothing else is shown there (RivalTags)
		internal static void Notice(int car)
		{
			float age;
			if (Showing(out age) != car) s_noticeStart = Time.time;      // the same driver again: the card stays and only gets the new score
			s_noticeCar = car; s_noticeEnd = Time.time + NOTICE; s_noticeId++;
		}
		// the card stays at least this much longer
		internal static void Hold(float seconds) { if (s_noticeCar >= 0 && s_noticeEnd > Time.time) s_noticeEnd = Math.Max(s_noticeEnd, Time.time + Math.Min(seconds, NOTICE)); }
		internal static void ClearNotice() { s_noticeCar = -1; }
		// the car whose card is up now, -1 = none
		internal static int Showing(out float age) { age = Time.time - s_noticeStart; float left = s_noticeEnd - Time.time; return s_noticeCar >= 0 && left > 0f && left <= NOTICE ? s_noticeCar : -1; }

		public static void Install(Harmony h)
		{
			MethodInfo awake = AccessTools.Method(typeof(VSSpeedometer), "Awake");
			f_root = AccessTools.Field(typeof(VSSpeedometer), "m_root");
			f_viewport = AccessTools.Field(typeof(VSSpeedometer), "m_viewport_idx");
			if (awake == null || f_root == null || f_viewport == null) { Entrypoint.Log("speedometer not found - no pit limit above it"); return; }
			h.Patch(awake, null, new HarmonyMethod(typeof(PitLimitLabel), "AfterAwake"));
		}

		internal static int Viewport(VSSpeedometer s) { return (int)f_viewport.GetValue(s); }

		private static void AfterAwake(VSSpeedometer __instance)
		{
			try
			{
				GameObject root = f_root.GetValue(__instance) as GameObject;
				if (root == null) return;
				Transform old = root.transform.Find(Name);              // a split-screen copy of a display that already had one
				if (old != null) { old.gameObject.SetActive(false); UnityEngine.Object.Destroy(old.gameObject); }
				TextMeshProUGUI src = null;
				foreach (TextMeshProUGUI t in root.GetComponentsInChildren<TextMeshProUGUI>(true)) if (t.name == "Speed") { src = t; break; }
				if (src == null) { Entrypoint.Log("speedometer " + __instance.name + ": speed number not found - no pit limit above it"); return; }
				bool inCar = root.GetComponent<RectTransform>().rect.width < 200f;        // small box 115 x 60, dial 300 x 300

				GameObject go = new GameObject(Name, typeof(RectTransform));
				go.layer = src.gameObject.layer;
				go.SetActive(false);
				go.transform.SetParent(root.transform, false);
				RectTransform r = go.GetComponent<RectTransform>();
				r.anchorMin = r.anchorMax = new Vector2(1f, 0f);
				r.pivot = inCar ? new Vector2(1f, 0f) : new Vector2(0.5f, 0f);
				r.anchoredPosition = inCar ? new Vector2(0f, 66f) : new Vector2(-120f, 246f);      // the dial is 240 wide and 240 high, in the lower right corner
				r.sizeDelta = new Vector2(300f, 36f);
				TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
				text.font = src.font; Font = src.font;
				text.fontSharedMaterial = src.fontSharedMaterial;
				text.fontStyle = src.fontStyle;
				text.color = src.color;
				text.enableAutoSizing = false;
				text.fontSize = 28f;
				text.enableWordWrapping = false;
				text.overflowMode = TextOverflowModes.Overflow;
				text.alignment = inCar ? TextAlignmentOptions.BottomRight : TextAlignmentOptions.Bottom;
				text.raycastTarget = false;
				bool fresh = true; foreach (Item o in s_items) if (o.owner != null) fresh = false;
				if (fresh) { s_noticeCar = -1; s_overtime = false; s_lapsAt = -9f; }                                      // another race: nothing left over from the last one
				Item it = new Item(); it.owner = __instance; it.text = text; it.normal = src.color; it.place = r.anchoredPosition; it.beside = inCar ? -350f : -420f;
				try { it.card = RivalCard.Make(root, src, inCar); } catch (Exception ex) { Entrypoint.Log("rival card not made: " + ex); }
				try { it.lines = new AfterYouLines(root, src, inCar); } catch (Exception ex) { Entrypoint.Log("after you list not made: " + ex); }
				s_items.Add(it);
				try { HudNine.Attach(__instance, root, src, inCar); } catch (Exception ex) { Entrypoint.Log("NASCAR 09 panel not attached: " + ex); }
				Entrypoint.Log("pit limit added above " + __instance.name + " (font " + (src.font == null ? "?" : src.font.name) + ", speed number size " + src.fontSize + ")");
			}
			catch (Exception ex) { Entrypoint.Log("pit limit label: " + ex); }
		}

		// every physics step; pitting = somebody is driving pit road, else the texts are only switched off once
		public static void Refresh(bool pitting)
		{
			for (int i = s_items.Count - 1; i >= 0; i--) if (s_items[i].owner == null) s_items.RemoveAt(i);      // the race scene is gone
			if (s_items.Count > 0)
			{
				AfterYouList.Step();
				foreach (Item it in s_items) if (it.owner != null && it.lines != null) { try { it.lines.Show(); } catch (Exception ex) { it.lines = null; Entrypoint.Log("after you list: " + ex); } }
			}
			try { Laps(); } catch (Exception) { s_overtime = false; }
			float left = s_noticeEnd - Time.time;
			bool note = s_noticeCar >= 0 && left > 0f && left <= NOTICE && s_errors <= 3;
			if (s_items.Count == 0 || (!pitting && !s_visible && !note)) return;
			if (s_errors > 3) pitting = false;
			s_visible = false;
			MGIGameMaster gm = pitting ? MGIGameMaster.GetGlobal() : null;
			for (int i = s_items.Count - 1; i >= 0; i--)
			{
				Item it = s_items[i];
				if (it.owner == null || it.text == null) { s_items.RemoveAt(i); continue; }        // the race scene is gone
				try
				{
					int mph = 0; bool red = false, restart = false;
					if (gm != null) PitRoad.LimitFor(gm.GetFocusCar((int)f_viewport.GetValue(it.owner)), out mph, out red, out restart);
					bool back = gm != null && mph <= 0 && RaceBack.Holding; if (back) mph = 1;
					if (mph > 0) s_visible = true;
					if (it.card != null && it.card.Alive)
					{
						if (note && mph <= 0) { s_visible = true; it.card.Show(s_noticeId, s_noticeCar, Time.time - s_noticeStart, left); }
						else it.card.Hide();
					}
					int sign = back ? -9999 : restart ? (PaceLap.Rolling ? -1000 - mph : -mph) : mph;
					if (sign != it.shown)
					{
						it.shown = sign;
						if (restart && !s_told) { s_told = true; Entrypoint.Log("restart sign on: " + mph + " mph"); }
						if (mph > 0) it.text.text = back ? "<color=#FFD200>CAUTION\nRACE TO THE LINE</color>" : restart ? (PaceLap.Rolling ? "PACE LAP " : "RESTART ") + mph + " MPH" : mph >= 200 ? "NO PIT LIMIT" : "PIT LIMIT " + mph + " MPH";
						it.text.gameObject.SetActive(mph > 0);
					}
					// the game's "NASCAR Overtime" sign is in that place before a restart in overtime (tester's screenshot 2026-12-27): beside it then
					if (mph > 0) { Vector2 spot = it.place + (restart && Overtime() ? new Vector2(it.beside, 0f) : Vector2.zero); if (it.text.rectTransform.anchoredPosition != spot) it.text.rectTransform.anchoredPosition = spot; }
					if (red != it.red) { it.red = red; it.text.color = red ? Over : it.normal; }
				}
				catch (Exception ex) { s_visible = true; if (s_errors++ < 4) Entrypoint.Log("pit limit label: " + ex); }
			}
		}
	}
}
