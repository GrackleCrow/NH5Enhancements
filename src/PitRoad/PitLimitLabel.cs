// Pit Road Driving - the pit limit above the speedometer (2026-12-22, tester).
// The game has two speed displays (VSSpeedometer): the dial for outside views and the small box for in-car views. Each gets one text of its own, made with the font, material and
// style of its speed number, as a child of the display - so it shows, hides and fades with it. Seen only while you drive pit road; red from the speed that brings the penalty.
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
		private class Item { public VSSpeedometer owner; public TextMeshProUGUI text; public Color normal; public int shown = -1; public bool red; }
		private static readonly List<Item> s_items = new List<Item>();
		private static readonly Color Over = new Color(1f, 0.25f, 0.2f, 1f);
		private static FieldInfo f_root, f_viewport;
		private static int s_errors;
		private static bool s_visible;

		public static void Install(Harmony h)
		{
			MethodInfo awake = AccessTools.Method(typeof(VSSpeedometer), "Awake");
			f_root = AccessTools.Field(typeof(VSSpeedometer), "m_root");
			f_viewport = AccessTools.Field(typeof(VSSpeedometer), "m_viewport_idx");
			if (awake == null || f_root == null || f_viewport == null) { Entrypoint.Log("speedometer not found - no pit limit above it"); return; }
			h.Patch(awake, null, new HarmonyMethod(typeof(PitLimitLabel), "AfterAwake"));
		}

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
				text.font = src.font;
				text.fontSharedMaterial = src.fontSharedMaterial;
				text.fontStyle = src.fontStyle;
				text.color = src.color;
				text.enableAutoSizing = false;
				text.fontSize = 28f;
				text.enableWordWrapping = false;
				text.overflowMode = TextOverflowModes.Overflow;
				text.alignment = inCar ? TextAlignmentOptions.BottomRight : TextAlignmentOptions.Bottom;
				text.raycastTarget = false;
				Item it = new Item(); it.owner = __instance; it.text = text; it.normal = src.color;
				s_items.Add(it);
				Entrypoint.Log("pit limit added above " + __instance.name + " (font " + (src.font == null ? "?" : src.font.name) + ", speed number size " + src.fontSize + ")");
			}
			catch (Exception ex) { Entrypoint.Log("pit limit label: " + ex); }
		}

		// every physics step; pitting = somebody is driving pit road, else the texts are only switched off once
		public static void Refresh(bool pitting)
		{
			if (s_items.Count == 0 || (!pitting && !s_visible)) return;
			if (s_errors > 3) pitting = false;
			s_visible = false;
			MGIGameMaster gm = pitting ? MGIGameMaster.GetGlobal() : null;
			for (int i = s_items.Count - 1; i >= 0; i--)
			{
				Item it = s_items[i];
				if (it.owner == null || it.text == null) { s_items.RemoveAt(i); continue; }        // the race scene is gone
				try
				{
					int mph = 0; bool red = false;
					if (gm != null) PitRoad.LimitFor(gm.GetFocusCar((int)f_viewport.GetValue(it.owner)), out mph, out red);
					if (mph > 0) s_visible = true;
					if (mph != it.shown)
					{
						it.shown = mph;
						if (mph > 0) it.text.text = mph >= 200 ? "NO PIT LIMIT" : "PIT LIMIT " + mph + " MPH";
						it.text.gameObject.SetActive(mph > 0);
					}
					if (red != it.red) { it.red = red; it.text.color = red ? Over : it.normal; }
				}
				catch (Exception ex) { s_visible = true; if (s_errors++ < 4) Entrypoint.Log("pit limit label: " + ex); }
			}
		}
	}
}
