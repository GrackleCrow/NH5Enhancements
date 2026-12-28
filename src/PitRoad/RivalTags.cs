// NH5 Enhancements - setting Rival Tags, needs AI Retaliation: what a driver thinks of you (2026-12-25, tester).
// 1.5-test33, tester: a coloured strip on top of the game's own
// nameplate (CarHat, the car ahead of you), "-100 Rival" .. "+100 Friend" as in NASCAR Thunder. It gets the nameplate's place and fade; Heat 5's Car Hats option off = no strip.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace H5PitRoad
{
	public static class RivalTags
	{
		private static readonly Color Bad = new Color(0.78f, 0.05f, 0.05f), Even = new Color(0.22f, 0.22f, 0.24f), Good = new Color(0.05f, 0.5f, 0.15f);
		private sealed class Strip { public GameObject go; public RectTransform rect, textRect; public Image back, box; public Sprite round; public TextMeshProUGUI text, word; public float size; public FontStyles plain; public int style = -1; public int score = int.MinValue; public bool after; public float alpha, width; public Color color; }
		private static readonly Dictionary<CarHat, Strip> s_strips = new Dictionary<CarHat, Strip>();
		private static readonly FieldInfo f_pos = AccessTools.Field(typeof(CarHat), "m_pos_rect"), f_driver = AccessTools.Field(typeof(CarHat), "m_driver_rect"), f_name = AccessTools.Field(typeof(CarHat), "m_driver_name_text"),
			f_bar = AccessTools.Field(typeof(CarHat), "m_playoff_bar");
		private static readonly Vector3[] s_corners = new Vector3[4];
		private static int s_errors; private static bool s_told;

		private static bool s_hooked;
		// from the first offline race on; not only with AI Retaliation: Name Tag > Classic needs it too
		internal static void Ready()
		{
			if (s_hooked) return;
			s_hooked = true;
			try { Hook(new Harmony("h5.rivaltags")); } catch (Exception ex) { Entrypoint.Log("rival tags not hooked: " + ex); }
		}

		private static void Hook(Harmony h)
		{
			MethodInfo up = AccessTools.Method(typeof(CarHat), "update_hat"), fade = AccessTools.Method(typeof(CarHat), "set_hat_alpha");
			if (up == null || fade == null || f_pos == null || f_driver == null || f_name == null || f_bar == null) { Entrypoint.Log("rival tags: nameplate not as expected, no tags"); return; }
			h.Patch(up, null, new HarmonyMethod(typeof(RivalTags), "AfterUpdate"));
			h.Patch(fade, null, new HarmonyMethod(typeof(RivalTags), "AfterAlpha"));
			AfterYouTag.Hook(h, up, fade);
		}

		internal static string Word(int score) { return score <= -80 ? "Rival" : score <= -40 ? "Angry" : score <= -10 ? "Annoyed" : score < 10 ? "Neutral" : score < 80 ? "Friendly" : "Friend"; }

		// the driver has had enough: also said above the speedometer, he may be behind you
		internal static void Alert(int car) { Entrypoint.Log("rival tags: alert: " + NameOf(car) + " (car " + car + ") is after you"); PitLimitLabel.Notice(car); }
		internal static Color Tint(int score) { return score < 0 ? Color.Lerp(Even, Bad, score / -100f) : Color.Lerp(Even, Good, score / 100f); }

		private static void AfterAlpha(CarHat __instance, float __0)
		{
			ClassicTag.Alpha(__instance, __0); CardTag.Alpha(__instance, __0);
			Strip t;
			if (s_errors > 3 || !s_strips.TryGetValue(__instance, out t)) return;
			t.alpha = __0; Paint(t);
		}

		// every frame, after the game has filled in and placed the nameplate
		private static void AfterUpdate(CarHat __instance, int __0)
		{
			try
			{
				Strip t; s_strips.TryGetValue(__instance, out t);
				int score = 0; MGIReplayController replay = MGIReplayController.GetGlobal();
				bool show = H5Horsepower.Horsepower.Tags > 0 && H5Horsepower.Horsepower.Retaliation > 0 && AiAnger.Score(__0, out score) && (replay == null || !replay.IsPlaybackMode());
				bool cards = H5Horsepower.Horsepower.NameTag >= CardTag.IGNITION; RectTransform card = cards ? null : CardTag.Update(__instance, __0);      // the style that goes first, the one that stays hides the game's plate last
				if (ClassicTag.Update(__instance, __0, show, score, show && AiAnger.After(__0))) show = false;      // it shows the opinion itself, as a colour
				if (cards) card = CardTag.Update(__instance, __0);
				if (s_errors > 3) return;
				Image pos = f_pos.GetValue(__instance) as Image, driver = f_driver.GetValue(__instance) as Image;
				if (!show || pos == null || driver == null) { if (t != null && t.go != null && t.go.activeSelf) t.go.SetActive(false); return; }
				if (t == null || t.go == null) { t = Make(__instance, driver); if (t == null) return; }
				if (!t.go.activeSelf) t.go.SetActive(true);                                       // before the text is measured
				bool after = AiAnger.After(__0);
				int style = card == null ? 0 : H5Horsepower.Horsepower.NameTag;
				if (score != t.score || after != t.after || style != t.style)
				{
					if (style != t.style) Dress(t, style);
					t.score = score; t.after = after;
					string points = (score > 0 ? "+" : "") + score, word = after ? "After you" : Word(score);
					if (style == CardTag.IGNITION) word = word.ToUpperInvariant();
					if (style != 0)                                                              // points and word in the columns of the tag
					{
						t.text.text = points; t.word.text = word;
						t.width = WordAt(style) + t.word.GetPreferredValues(word).x;
					}
					else
					{
						t.text.text = points + "  " + word;
						t.width = t.text.GetPreferredValues(t.text.text).x;
					}
					t.color = Tint(score);
				}

				// on top of the nameplate, as wide as it is (measured each time: it follows the length of the name)
				Transform root = __instance.transform;
				float left = float.MaxValue, right = float.MinValue, low = float.MaxValue, top = float.MinValue;
				if (card != null) Measure(root, card, ref left, ref right, ref low, ref top);
				else { Measure(root, pos.rectTransform, ref left, ref right, ref low, ref top); Measure(root, driver.rectTransform, ref left, ref right, ref low, ref top); }
				float high = top - low;
				if (!(high > 1f && high < 1000f && right - left > 1f)) return;
				GameObject bar = f_bar.GetValue(__instance) as GameObject;
				if (card == null && bar != null && bar.activeInHierarchy && bar.transform is RectTransform)
				{
					float l2 = left, r2 = right, b2 = low, t2 = top;
					Measure(root, (RectTransform)bar.transform, ref l2, ref r2, ref b2, ref t2);
					if (t2 - top < 2f * high) top = t2;                                       // the playoff bar is above the name
				}
				float w = Math.Max(right - left, t.width + high * 0.5f), h = high * 0.85f;
				if (style == CardTag.FIFTEEN) { t.rect.sizeDelta = new Vector2(CardTag.PW, CardTag.PH); t.rect.localPosition = new Vector3(left, top, 0f); }      // a plate as wide as the one with the number, the word beside it
				else { t.rect.sizeDelta = new Vector2(w, h); t.rect.localPosition = new Vector3(style != 0 ? left : (left + right - w) * 0.5f, top, 0f); }
				Paint(t);
				if (!s_told) { s_told = true; Entrypoint.Log("rival tags: on the nameplate (" + (right - left).ToString("0") + " x " + high.ToString("0") + "), car " + __0 + " " + NameOf(__0) + ": " + t.text.text); }
			}
			catch (Exception ex) { s_errors++; Entrypoint.Log("rival tag failed: " + ex); }
		}

		private static void Measure(Transform root, RectTransform r, ref float left, ref float right, ref float low, ref float top)
		{
			r.GetWorldCorners(s_corners);
			for (int i = 0; i < 4; i++)
			{
				Vector3 p = root.InverseTransformPoint(s_corners[i]);
				left = Math.Min(left, p.x); right = Math.Max(right, p.x); low = Math.Min(low, p.y); top = Math.Max(top, p.y);
			}
		}

		private static void Paint(Strip t)
		{
			if (t.back == null || t.text == null || t.word == null || t.box == null) return;
			Color c = t.color; c.a = t.alpha; t.back.color = c;
			bool boxed = t.style == CardTag.HEAT2;
			c = boxed ? CardTag.HText : Color.white; c.a = t.alpha; t.text.color = c;
			t.word.color = new Color(1f, 1f, 1f, t.alpha);
			t.box.color = new Color(1f, 1f, 1f, (boxed ? 0.8f : 1f) * t.alpha);
		}

		// to go with the tag below it (2026-12-27, tester): 0 = Heat 5's plate
		private static float Cell(int style) { return style == CardTag.IGNITION ? CardTag.POS + CardTag.CELL : style == CardTag.HEAT2 ? CardTag.HPOS : CardTag.PW; }
		private static float WordAt(int style) { return Cell(style) + (style == CardTag.IGNITION ? 26f : 8f); }

		private static void Dress(Strip t, int style)
		{
			t.style = style; bool own = style != 0, ign = style == CardTag.IGNITION;
			t.back.sprite = style == 0 ? t.round : null; t.box.enabled = ign || style == CardTag.HEAT2; t.word.gameObject.SetActive(own);
			t.text.fontStyle = own ? ign ? FontStyles.Italic : FontStyles.Normal : t.plain; t.word.fontStyle = t.text.fontStyle; t.text.fontSize = t.word.fontSize = style == CardTag.HEAT2 ? t.size * 0.94f : t.size;
			float cell = Cell(style), at = WordAt(style);
			t.textRect.anchorMin = Vector2.zero; t.textRect.anchorMax = new Vector2(own ? 0f : 1f, 1f); t.textRect.offsetMin = Vector2.zero; t.textRect.offsetMax = new Vector2(own ? cell : 0f, 0f);
			RectTransform b = t.box.rectTransform; b.anchorMin = Vector2.zero; b.anchorMax = ign ? new Vector2(1f, 0f) : new Vector2(0f, 1f); b.offsetMin = Vector2.zero; b.offsetMax = ign ? new Vector2(0f, 2f) : new Vector2(cell, 0f);      // Ignition: the white line under its headings
			RectTransform r = t.word.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = new Vector2(0f, 1f); r.offsetMin = new Vector2(at, 0f); r.offsetMax = new Vector2(at + 200f, 0f);
		}

		private static Strip Make(CarHat hat, Image driver)
		{
			TextMeshProUGUI name = f_name.GetValue(hat) as TextMeshProUGUI;
			if (name == null) return null;
			List<CarHat> gone = new List<CarHat>();
			foreach (KeyValuePair<CarHat, Strip> k in s_strips) if (k.Key == null || k.Value.go == null) gone.Add(k.Key);      // of an earlier race
			foreach (CarHat k in gone) s_strips.Remove(k);
			Strip t = new Strip();
			t.go = new GameObject("H5RivalStrip", typeof(RectTransform)); t.go.layer = hat.gameObject.layer;
			t.go.transform.SetParent(hat.transform, false);
			t.go.AddComponent<LayoutElement>().ignoreLayout = true;
			t.rect = (RectTransform)t.go.transform; t.rect.anchorMin = t.rect.anchorMax = new Vector2(0.5f, 0.5f); t.rect.pivot = Vector2.zero;
			t.back = t.go.AddComponent<Image>(); t.back.sprite = driver.sprite; t.back.type = driver.type; t.back.material = driver.material; t.back.raycastTarget = false;
			t.round = driver.sprite;
			GameObject g = new GameObject("Box", typeof(RectTransform)); g.layer = t.go.layer; g.transform.SetParent(t.go.transform, false);
			t.box = g.AddComponent<Image>(); t.box.raycastTarget = false; t.box.enabled = false;
			g = new GameObject("Text", typeof(RectTransform)); g.layer = t.go.layer;
			g.transform.SetParent(t.go.transform, false);
			t.text = g.AddComponent<TextMeshProUGUI>();
			t.text.font = name.font; t.text.fontSharedMaterial = name.fontSharedMaterial; t.text.fontStyle = name.fontStyle; t.text.fontSize = name.fontSize * 0.85f;
			t.text.enableWordWrapping = false; t.text.overflowMode = TextOverflowModes.Overflow; t.text.alignment = TextAlignmentOptions.Center; t.text.raycastTarget = false;
			t.textRect = t.text.rectTransform; t.textRect.anchorMin = Vector2.zero; t.textRect.anchorMax = Vector2.one; t.textRect.offsetMin = t.textRect.offsetMax = Vector2.zero;
			t.size = t.text.fontSize; t.plain = t.text.fontStyle;
			g = new GameObject("Word", typeof(RectTransform)); g.layer = t.go.layer; g.transform.SetParent(t.go.transform, false);
			t.word = g.AddComponent<TextMeshProUGUI>();
			t.word.font = name.font; t.word.fontSharedMaterial = name.fontSharedMaterial; t.word.fontSize = t.size; t.word.enableWordWrapping = false; t.word.overflowMode = TextOverflowModes.Overflow; t.word.alignment = TextAlignmentOptions.Left; t.word.raycastTarget = false; t.word.text = "";
			g.SetActive(false);
			t.alpha = driver.color.a;
			s_strips[hat] = t;
			return t;
		}

		// the last name, in capitals
		internal static string NameOf(int car)
		{
			CarList l = CarList.GetGlobal();
			CarEntry e = l == null || car < 0 || car >= l.Count() ? null : l[car];
			string n = e == null || string.IsNullOrEmpty(e.driver_name) ? "" : e.driver_name.Trim();
			if (n == "") return "CAR " + car;
			string[] w = n.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
			int i = w.Length - 1;
			string z = w[i].TrimEnd('.').ToUpperInvariant();
			if (i > 0 && (z == "JR" || z == "SR" || z == "II" || z == "III" || z == "IV")) i--;
			return w[i].TrimEnd(',').Replace("<", "").ToUpperInvariant();
		}
	}
}
