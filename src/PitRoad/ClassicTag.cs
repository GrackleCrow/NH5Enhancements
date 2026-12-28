// NH5 Enhancements - setting Name Tag > Classic (2026-12-26, tester): instead of Heat 5's own nameplate over the car ahead of you
// a glowing green balloon with the car's number, as in older NASCAR games. It hangs on the game's nameplate (CarHat): same place, same fade, same on/off option. With Rival Tags on the edge goes from
// green over yellow to red with the driver's opinion of you.
using System;
using System.Collections.Generic;
using HarmonyLib;
using MGI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace H5PitRoad
{
	internal static class ClassicTag
	{
		private const float SIZE = 0.6f;                                                    // tester on test71 (1.0): "good, but too big"
		private const float PLATE = 1.2f, FREE = 0.97f;                                     // size of the number picture in the oval: with a coloured plate (its corners are cut off by the oval) / without
		private static readonly Color Green = new Color(0.16f, 0.82f, 0.3f), Blue = new Color(0.15f, 0.55f, 1f), Yellow = new Color(1f, 0.78f, 0.1f), Red = new Color(1f, 0.12f, 0.1f), Dark = new Color(0.07f, 0.08f, 0.1f);
		private sealed class Pin { public GameObject go; public RectTransform rect; public Image balloon, oval; public TextMeshProUGUI text; public Color edge = Green; public int car = -1; public CarEntry entry; public float alpha; public bool shown, after; public Graphic[] own; public CanvasGroup icons; public Image arrow; }
		private static readonly Dictionary<CarHat, Pin> s_pins = new Dictionary<CarHat, Pin>();
		internal static readonly string[] Own = { "m_hat_arrow", "m_pos_rect", "m_driver_rect", "m_playoff_bar_rect", "m_playoff_text", "m_driver_name_text", "m_driver_pos_text" };
		private static readonly Vector3[] s_corners = new Vector3[4];
		private static Sprite s_balloon, s_dark, s_empty;
		private static readonly Dictionary<Sprite, Sprite> s_ovals = new Dictionary<Sprite, Sprite>();      // number picture -> oval with it, for this race
		private static int s_errors; private static bool s_told;

		// every frame after the game has placed its nameplate; true = the classic tag stands there now. scored = the driver has an opinion of you
		internal static bool Update(CarHat hat, int car, bool scored, int score, bool after)
		{
			Pin p; s_pins.TryGetValue(hat, out p);
			if (!H5Horsepower.Horsepower.ClassicTag || s_errors > 3) { if (p != null && p.shown) Back(p); return false; }
			try
			{
				if (p == null || p.go == null) p = Make(hat);
				CarList l = CarList.GetGlobal(); CarEntry e = l == null || car < 0 || car >= l.Count() ? null : l[car];
				if (!p.shown) { p.shown = true; p.go.SetActive(true); }
				if (p.car != car || p.entry != e) { p.car = car; p.entry = e; Fill(p, car, e); }
				// 2026-12-26 tester: neutral grey or blue (blue: grey looks like a tag that fades out), after you: the red glow blinks. The steps are those of the words (RivalTags.Word): neutral -9 .. +9.
				// Without opinions (Rival Tags or AI Retaliation off) green, as in the tester's photo
				p.edge = !scored ? Green : after ? Red : score >= 10 ? Green : score > -10 ? Blue : Color.Lerp(Yellow, Red, (-score - 25) / 55f);
				p.after = scored && after;
				p.arrow.rectTransform.GetWorldCorners(s_corners);                                 // the point stands where the arrow of the game's plate points at
				float x = 0f, low = float.MaxValue;
				for (int i = 0; i < 4; i++) { Vector3 v = hat.transform.InverseTransformPoint(s_corners[i]); x += v.x * 0.25f; low = Math.Min(low, v.y); }
				p.rect.localPosition = new Vector3(x, low, 0f);
				Paint(p);
				return true;
			}
			catch (Exception ex)
			{
				s_errors++; Entrypoint.Log("classic tag failed" + (s_errors > 3 ? " (off now, Heat 5's own tag stays)" : "") + ": " + ex);
				if (p != null) try { Back(p); } catch (Exception) { }
				return false;
			}
		}

		// the game sets the alpha of its own parts, also while it fades from one car to the next
		internal static void Alpha(CarHat hat, float a)
		{
			Pin p;
			if (!s_pins.TryGetValue(hat, out p) || !p.shown || p.go == null) return;
			p.alpha = a; Paint(p);
		}

		private static void Paint(Pin p)
		{
			foreach (Graphic g in p.own) if (g != null) g.canvasRenderer.SetAlpha(0f);           // not drawn, but still placed and faded by the game
			if (p.icons != null) p.icons.alpha = 0f;
			p.balloon.sprite = p.after && Time.time % 0.6f >= 0.36f ? s_dark : s_balloon;        // 1.7 times a second
			Color c = p.edge; c.a = p.alpha; p.balloon.color = c;
			c = new Color(1f, 1f, 1f, p.alpha); p.oval.color = c; p.text.color = c;
		}

		// Heat 5's own nameplate again
		private static void Back(Pin p)
		{
			p.shown = false;
			if (p.go != null) p.go.SetActive(false);
			foreach (Graphic g in p.own) if (g != null) g.canvasRenderer.SetAlpha(1f);
			if (p.icons != null) p.icons.alpha = p.alpha;
		}

		private static void Fill(Pin p, int car, CarEntry e)
		{
			Sprite s = null;
			try { ICarAppearance a = e == null ? null : CarAppearanceManager.GetCarAppearance(e.passport.appearance_id); if (a != null) s = a.car_number_sprite; }
			catch (Exception ex) { Entrypoint.Log("classic tag: no number picture for car " + car + ": " + ex.Message); }
			Sprite oval = null;
			if (s != null && !s_ovals.TryGetValue(s, out oval))
				try { s_ovals[s] = oval = Number(s); } catch (Exception ex) { s_ovals[s] = null; Entrypoint.Log("classic tag: number picture of car " + car + " not read: " + ex.Message); }
			p.oval.sprite = oval ?? s_empty; p.text.gameObject.SetActive(oval == null);
			if (oval == null) { p.text.text = RivalTags.NameOf(car); p.text.alignment = TextAlignmentOptions.Center; }
			if (!s_told) { s_told = true; Entrypoint.Log("classic tag: on, car " + car + " " + RivalTags.NameOf(car) + (oval == null ? ", no number picture: name" : ", with its number")); }
		}

		// the number pictures are mostly digits on a plain coloured plate: the oval gets that colour, seen near the four corners, and the plate's corners end at the oval. Digits only: a dark oval
		private static Sprite Number(Sprite s)
		{
			Rect r = s.textureRect;
			float u = r.width / 2f / PinPicture.OA, v = r.height / 2f / PinPicture.OB, fit = 1f / Mathf.Sqrt(u * u + v * v);
			int w = Mathf.RoundToInt(r.width * fit * PLATE), h = Mathf.RoundToInt(r.height * fit * PLATE);
			Color32[] n = Read(s, r, w, h); Color32 c;
			if (!PlateColor(n, w, h, out c)) { c = Dark; w = Mathf.RoundToInt(r.width * fit * FREE); h = Mathf.RoundToInt(r.height * fit * FREE); n = Read(s, r, w, h); }
			byte[] raw = new byte[n.Length * 4];
			for (int i = 0; i < n.Length; i++) { raw[i * 4] = n[i].r; raw[i * 4 + 1] = n[i].g; raw[i * 4 + 2] = n[i].b; raw[i * 4 + 3] = n[i].a; }
			return Picture(PinPicture.Oval(c.r, c.g, c.b, raw, w, h), "H5PinNumber");
		}

		internal static bool PlateColor(Color32[] n, int w, int h, out Color32 c)
		{
			int x = w / 12, y = h / 10, r = 0, g = 0, b = 0; c = Dark;
			Color32[] q = { n[y * w + x], n[y * w + w - 1 - x], n[(h - 1 - y) * w + x], n[(h - 1 - y) * w + w - 1 - x] };
			foreach (Color32 a in q)
			{
				if (a.a < 230 || Math.Abs(a.r - q[0].r) + Math.Abs(a.g - q[0].g) + Math.Abs(a.b - q[0].b) > 64) return false;
				r += a.r; g += a.g; b += a.b;
			}
			c = new Color32((byte)(r / 4), (byte)(g / 4), (byte)(b / 4), 255); return true;
		}

		// the game's picture cannot be read directly: through a copy in the wanted size
		internal static Color32[] Read(Sprite s, Rect r, int w, int h)
		{
			Texture t = s.texture;
			RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB), old = RenderTexture.active; bool srgb = GL.sRGBWrite; Texture2D copy = null;
			try
			{
				GL.sRGBWrite = QualitySettings.activeColorSpace == ColorSpace.Linear;
				Graphics.Blit(t, rt, new Vector2(r.width / t.width, r.height / t.height), new Vector2(r.x / t.width, r.y / t.height));
				RenderTexture.active = rt;
				copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
				copy.ReadPixels(new Rect(0f, 0f, w, h), 0, 0, false);
				return copy.GetPixels32();
			}
			finally { RenderTexture.active = old; GL.sRGBWrite = srgb; RenderTexture.ReleaseTemporary(rt); if (copy != null) UnityEngine.Object.Destroy(copy); }
		}

		private static Pin Make(CarHat hat)
		{
			List<CarHat> gone = new List<CarHat>();
			foreach (KeyValuePair<CarHat, Pin> k in s_pins) if (k.Key == null || k.Value.go == null) gone.Add(k.Key);      // of an earlier race
			foreach (CarHat k in gone) s_pins.Remove(k);
			if (s_pins.Count == 0)                                                               // another race: its pictures go
			{
				foreach (Sprite old in s_ovals.Values) if (old != null) { UnityEngine.Object.Destroy(old.texture); UnityEngine.Object.Destroy(old); }
				s_ovals.Clear();
			}
			Pin p = new Pin(); p.own = new Graphic[Own.Length];
			for (int i = 0; i < Own.Length; i++) p.own[i] = AccessTools.Field(typeof(CarHat), Own[i]).GetValue(hat) as Graphic;
			p.arrow = p.own[0] as Image; TextMeshProUGUI name = p.own[5] as TextMeshProUGUI;
			if (p.arrow == null || name == null) throw new InvalidOperationException("nameplate not as expected");
			GameObject box = AccessTools.Field(typeof(CarHat), "m_icon_container").GetValue(hat) as GameObject;
			p.icons = box == null ? null : box.GetComponent<CanvasGroup>();
			if (s_balloon == null) s_balloon = Picture(PinPicture.Balloon(true), "H5PinBalloon");
			if (s_dark == null) s_dark = Picture(PinPicture.Balloon(false), "H5PinDark");
			if (s_empty == null) { Color32 d = Dark; s_empty = Picture(PinPicture.Oval(d.r, d.g, d.b, new byte[0], 0, 0), "H5PinOval"); }

			p.go = new GameObject("H5ClassicTag", typeof(RectTransform)); p.go.layer = hat.gameObject.layer; p.go.SetActive(false);
			p.go.transform.SetParent(hat.transform, false);
			p.go.AddComponent<LayoutElement>().ignoreLayout = true;
			p.rect = (RectTransform)p.go.transform; p.rect.anchorMin = p.rect.anchorMax = new Vector2(0.5f, 0.5f); p.rect.sizeDelta = new Vector2(PinPicture.W, PinPicture.H);
			p.rect.pivot = new Vector2(PinPicture.CX / PinPicture.W, PinPicture.TIP / PinPicture.H);
			p.rect.localScale = new Vector3(SIZE, SIZE, 1f);
			p.balloon = p.go.AddComponent<Image>(); p.balloon.sprite = s_balloon; p.balloon.raycastTarget = false;
			p.oval = Child("Oval", p.go.transform).AddComponent<Image>(); p.oval.sprite = s_empty; p.oval.raycastTarget = false;
			RectTransform o = p.oval.rectTransform; o.anchorMin = Vector2.zero; o.anchorMax = Vector2.one; o.offsetMin = o.offsetMax = Vector2.zero;
			Vector2 mid = new Vector2(PinPicture.CX / PinPicture.W, PinPicture.CY / PinPicture.H);
			p.text = Child("Name", o).AddComponent<TextMeshProUGUI>(); p.text.text = " ";
			p.text.font = name.font; p.text.fontSharedMaterial = name.fontSharedMaterial; p.text.fontStyle = name.fontStyle; p.text.enableAutoSizing = true; p.text.fontSizeMin = 12f; p.text.fontSizeMax = 44f; p.text.enableWordWrapping = false; p.text.raycastTarget = false;
			p.text.rectTransform.anchorMin = p.text.rectTransform.anchorMax = mid; p.text.rectTransform.sizeDelta = new Vector2(PinPicture.OA * 1.6f, PinPicture.OB);
			p.alpha = p.arrow.color.a;
			s_pins[hat] = p;
			return p;
		}

		private static GameObject Child(string name, Transform parent)
		{
			GameObject g = new GameObject(name, typeof(RectTransform)); g.layer = parent.gameObject.layer; g.transform.SetParent(parent, false); return g;
		}

		private static Sprite Picture(byte[] raw, string name)
		{
			Texture2D t = new Texture2D(PinPicture.W, PinPicture.H, TextureFormat.RGBA32, true); t.name = name; t.wrapMode = TextureWrapMode.Clamp; t.hideFlags = HideFlags.HideAndDontSave;
			Color32[] c = new Color32[raw.Length / 4];
			for (int i = 0; i < c.Length; i++) c[i] = new Color32(raw[i * 4], raw[i * 4 + 1], raw[i * 4 + 2], raw[i * 4 + 3]);
			t.SetPixels32(c); t.Apply(true, true);
			Sprite s = Sprite.Create(t, new Rect(0f, 0f, PinPicture.W, PinPicture.H), new Vector2(0.5f, 0.5f)); s.name = name; s.hideFlags = HideFlags.HideAndDontSave;
			return s;
		}
	}
}
