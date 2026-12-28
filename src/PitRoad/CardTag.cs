// NH5 Enhancements - setting Name Tag > Ignition / NASCAR '15 (2026-12-27, tester).
// NASCAR '15 has a tag over the cars: the number on a plate in the car's colour (2 : 1) and the name in plain white, no background. NASCAR 21: Ignition has none over the cars; its card is the row of its
// running order: position, number on a darker field, a stripe in the car's colour, the name, the gap in seconds. NASCAR Heat 4 and Rivals have the same tag as Heat 5. Heat Evolution and Heat 2 have a flat plate with sharp corners: position on see-through white, name on see-through black, a small arrow apart below (Heat 3: nearly the same). Only the arrangement is theirs: number pictures and
// font are Heat 5's own. Like the Classic tag it hangs on the game's nameplate (CarHat): same place, fade and on/off option. The strip of Rival Tags stands on top of it.
using System;
using System.Collections.Generic;
using HarmonyLib;
using MGI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace H5PitRoad
{
	internal static class CardTag
	{
		internal const int IGNITION = 2, FIFTEEN = 3, HEAT2 = 4;                             // Horsepower.NameTag
		internal const float H = 40f, POS = 46f, CELL = 60f, GAP = 62f;                       // as high as the game's plate
		internal const float PH = 32f, PW = 64f;                                             // NASCAR '15: the number's plate
		internal static readonly Color Row = new Color(0.07f, 0.13f, 0.24f, 0.72f), Field = new Color(0.02f, 0.04f, 0.08f, 0.6f), Plain = new Color(0.07f, 0.08f, 0.1f);
		private sealed class Card
		{
			public GameObject go; public RectTransform rect; public Image row, field, stripe, number, point; public TextMeshProUGUI pos, name, gap; public Graphic[] own; public CanvasGroup icons, group; public Image arrow;
			public int style, car = -1; public CarEntry entry; public string nameWas, posWas; public float alpha, next; public bool shown;
		}
		internal const float HPOS = 66f; private const float HNAME = 157f; internal static readonly Color HWhite = new Color(1f, 1f, 1f, 0.61f), HBlack = new Color(0f, 0f, 0f, 0.61f), HText = new Color(0.137f, 0.137f, 0.137f);      // Heat 2: 43 x 26 and 102 x 26, here 40 high
		private static Sprite s_point;
		internal struct Look { public bool plate; public Color color; }
		private static readonly Dictionary<CarHat, Card> s_cards = new Dictionary<CarHat, Card>();
		private static readonly Dictionary<Sprite, Look> s_looks = new Dictionary<Sprite, Look>();      // number picture -> its colour, for this race
		private static readonly Vector3[] s_corners = new Vector3[4];
		private static int s_errors, s_told;

		// every frame after the game has placed its nameplate: the card that stands there now, or null
		internal static RectTransform Update(CarHat hat, int car)
		{
			Card c; s_cards.TryGetValue(hat, out c);
			int style = H5Horsepower.Horsepower.NameTag;
			if (style < IGNITION || s_errors > 3) { if (c != null && c.shown) Back(c); return null; }
			try
			{
				if (c == null || c.go == null) c = Make(hat);
				if (!c.shown) { c.shown = true; c.go.SetActive(true); }                          // before the texts are measured
				CarList l = CarList.GetGlobal(); CarEntry e = l == null || car < 0 || car >= l.Count() ? null : l[car];
				string name = ((TextMeshProUGUI)c.own[5]).text ?? "", pos = ((TextMeshProUGUI)c.own[6]).text ?? "";
				bool other = c.car != car || c.entry != e || c.style != style;
				if (other || c.nameWas != name || c.posWas != pos)
				{
					c.car = car; c.entry = e; c.style = style; c.nameWas = name; c.posWas = pos;
					if (other) { Number(c, car, e); c.next = 0f; }
					Fill(c, name, pos);
				}
				if (style == IGNITION && Time.unscaledTime >= c.next) { c.next = Time.unscaledTime + 0.25f; c.gap.text = Gap(car); }
				c.arrow.rectTransform.GetWorldCorners(s_corners);                                 // where the arrow of the game's plate points at
				float x = 0f, low = float.MaxValue;
				for (int i = 0; i < 4; i++) { Vector3 v = hat.transform.InverseTransformPoint(s_corners[i]); x += v.x * 0.25f; low = Math.Min(low, v.y); }
				c.rect.localPosition = new Vector3(x, low + (style == HEAT2 ? 18f : 6f), 0f);
				Paint(c);
				if ((s_told & (1 << style)) == 0) { s_told |= 1 << style; Entrypoint.Log("card tag: " + (style == IGNITION ? "Ignition" : style == HEAT2 ? "Heat 2" : "NASCAR '15") + " on, car " + car + " " + name + " " + pos + ", " + c.rect.sizeDelta.x.ToString("0") + " wide" + (c.number.sprite != null ? "" : ", no number picture")); }
				return c.rect;
			}
			catch (Exception ex)
			{
				s_errors++; Entrypoint.Log("card tag failed" + (s_errors > 3 ? " (off now, Heat 5's own tag stays)" : "") + ": " + ex);
				if (c != null) try { Back(c); } catch (Exception) { }
				return null;
			}
		}

		// the game sets the alpha of its own parts, also while it fades from one car to the next
		internal static void Alpha(CarHat hat, float a)
		{
			Card c;
			if (!s_cards.TryGetValue(hat, out c) || c.go == null) return;
			c.alpha = a; if (c.shown) Paint(c);
		}

		private static void Paint(Card c)
		{
			foreach (Graphic g in c.own) if (g != null) g.canvasRenderer.SetAlpha(0f);           // not drawn, but still placed and faded by the game
			if (c.icons != null) c.icons.alpha = 0f;
			c.group.alpha = c.alpha;
		}

		// Heat 5's own nameplate again
		private static void Back(Card c)
		{
			c.shown = false;
			if (c.go != null) c.go.SetActive(false);
			foreach (Graphic g in c.own) if (g != null) g.canvasRenderer.SetAlpha(1f);
			if (c.icons != null) c.icons.alpha = c.alpha;
		}

		private static void Fill(Card c, string name, string pos)
		{
			bool ign = c.style == IGNITION, old = c.style == HEAT2;
			c.row.enabled = ign; c.stripe.enabled = ign || old; c.point.enabled = old; c.pos.gameObject.SetActive(ign || old); c.gap.gameObject.SetActive(ign);
			c.name.fontStyle = ign ? FontStyles.Italic : FontStyles.Normal; if (ign) name = name.ToUpperInvariant();
			c.pos.fontStyle = ign ? FontStyles.Italic : FontStyles.Normal; c.pos.color = old ? HText : Color.white; c.pos.fontSize = c.name.fontSize * (old ? 0.88f : 1f);
			c.name.text = name;
			float n = c.name.GetPreferredValues(name).x, w;
			if (ign)
			{
				string digits = ""; foreach (char k in pos) if (k >= '0' && k <= '9') digits += k;      // "34th"
				c.pos.text = digits;
				Put(c.pos.rectTransform, 0f, 0f, POS, H); Put(c.field.rectTransform, POS, 0f, CELL, H); Put(c.number.rectTransform, POS + 4f, 4f, CELL - 8f, H - 8f);
				Put(c.stripe.rectTransform, POS + CELL + 10f, 7f, 6f, H - 14f);
				float at = POS + CELL + 26f;
				Put(c.name.rectTransform, at, 0f, n + 4f, H); Put(c.gap.rectTransform, at + n + 12f, 0f, GAP, H);
				w = at + n + 12f + GAP + 10f;
			}
			else if (old)
			{
				float box = Math.Max(HNAME, n + 20f);
				c.pos.text = pos;
				Put(c.field.rectTransform, 0f, 0f, HPOS, H); Put(c.pos.rectTransform, 0f, 0f, HPOS, H);
				Put(c.stripe.rectTransform, HPOS, 0f, box, H); Put(c.name.rectTransform, HPOS + 8f, 0f, box - 8f, H);
				w = HPOS + box;
				Put(c.point.rectTransform, w * 0.5f - 16f, -18f, 32f, 15f);
			}
			else
			{
				float low = (H - PH) * 0.5f;
				Put(c.field.rectTransform, 0f, low, PW, PH); Put(c.number.rectTransform, 2f, low + 1f, PW - 4f, PH - 2f);
				Put(c.name.rectTransform, PW + 8f, 0f, n + 4f, H);
				w = PW + 12f + n;
			}
			c.rect.sizeDelta = new Vector2(w, H);
		}

		private static void Number(Card c, int car, CarEntry e)
		{
			Sprite s = null; Look k = new Look { color = Plain };
			try
			{
				ICarAppearance a = e == null ? null : CarAppearanceManager.GetCarAppearance(e.passport.appearance_id); if (a != null) s = a.car_number_sprite;
				k = LookOf(s);
			}
			catch (Exception ex) { Entrypoint.Log("card tag: number picture of car " + car + ": " + ex.Message); }
			c.number.sprite = s; c.number.enabled = s != null && c.style != HEAT2;
			if (c.style == IGNITION) { c.field.color = Field; c.stripe.color = k.color; } else if (c.style == HEAT2) { c.field.color = HWhite; c.stripe.color = HBlack; } else c.field.color = k.plate ? k.color : Plain;
		}

		internal static Look LookOf(Sprite s)
		{
			Look k = new Look { color = Plain };
			if (s != null && !s_looks.TryGetValue(s, out k)) { k = new Look { color = Plain }; s_looks[s] = k; s_looks[s] = k = LookAt(s); }      // kept also when it cannot be read: one try
			return k;
		}

		// the colour of the plate the number stands on, or (digits only) the strongest colour of the digits
		private static Look LookAt(Sprite s)
		{
			const int W = 48, T = 32; Color32 p; Color32[] n = ClassicTag.Read(s, s.textureRect, W, T);
			if (ClassicTag.PlateColor(n, W, T, out p)) return new Look { plate = true, color = p };
			Color32 best = Color.white; int most = 40;                                          // black and white digits: white
			foreach (Color32 q in n)
			{
				int sat = Math.Max(q.r, Math.Max(q.g, q.b)) - Math.Min(q.r, Math.Min(q.g, q.b));
				if (q.a >= 230 && sat > most) { most = sat; best = q; }
			}
			best.a = 255; return new Look { color = best };
		}

		// seconds to the car, + = he is ahead of you; nothing when slow
		private static string Gap(int car)
		{
			MGIPhysXProvider cars = MGIPhysXProvider.GetGlobal(); int me = Me();
			Rigidbody a = cars == null || me < 0 || me == car ? null : cars.GetRigidBody(me), b = a == null || car < 0 ? null : cars.GetRigidBody(car);
			if (b == null) return "";
			float v = a.velocity.magnitude; if (!(v > 10f)) return "";
			Vector3 d = b.transform.position - a.transform.position;
			return (Vector3.Dot(d, a.velocity) >= 0f ? "+" : "-") + Math.Min(99f, d.magnitude / v).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
		}

		// also with AI Retaliation off; several people (online): nobody
		private static int Me()
		{
			int me = AiAnger.You; if (me >= 0) return me;
			CarList l = CarList.GetGlobal(); if (l == null) return -1;
			for (int i = 0; i < l.Count(); i++) { CarEntry e = l[i]; if (e == null || !e.IsPlayerCar()) continue; if (me >= 0) return -1; me = i; }
			return me;
		}

		private static void Put(RectTransform r, float x, float y, float w, float h) { r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(w, h); }

		private static Card Make(CarHat hat)
		{
			List<CarHat> gone = new List<CarHat>();
			foreach (KeyValuePair<CarHat, Card> k in s_cards) if (k.Key == null || k.Value.go == null) gone.Add(k.Key);      // of an earlier race
			foreach (CarHat k in gone) s_cards.Remove(k);
			if (s_cards.Count == 0) s_looks.Clear();
			Card c = new Card(); c.own = new Graphic[ClassicTag.Own.Length];
			for (int i = 0; i < c.own.Length; i++) c.own[i] = AccessTools.Field(typeof(CarHat), ClassicTag.Own[i]).GetValue(hat) as Graphic;
			c.arrow = c.own[0] as Image; TextMeshProUGUI name = c.own[5] as TextMeshProUGUI;
			if (c.arrow == null || name == null || !(c.own[6] is TextMeshProUGUI)) throw new InvalidOperationException("nameplate not as expected");
			GameObject box = AccessTools.Field(typeof(CarHat), "m_icon_container").GetValue(hat) as GameObject;
			c.icons = box == null ? null : box.GetComponent<CanvasGroup>();

			c.go = new GameObject("H5CardTag", typeof(RectTransform)); c.go.layer = hat.gameObject.layer; c.go.SetActive(false);
			c.go.transform.SetParent(hat.transform, false);
			c.go.AddComponent<LayoutElement>().ignoreLayout = true;
			c.group = c.go.AddComponent<CanvasGroup>(); c.group.blocksRaycasts = c.group.interactable = false;
			c.rect = (RectTransform)c.go.transform; c.rect.anchorMin = c.rect.anchorMax = new Vector2(0.5f, 0.5f); c.rect.pivot = new Vector2(0.5f, 0f);
			c.row = Box("Row", c.rect); c.row.color = Row;
			RectTransform r = c.row.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
			c.field = Box("Field", c.rect); c.stripe = Box("Stripe", c.rect);
			c.number = Box("Number", c.rect); c.number.preserveAspect = true;
			c.point = Box("Point", c.rect); c.point.color = HWhite; if (s_point == null) s_point = Point(); c.point.sprite = s_point;
			c.pos = Text("Pos", c.rect, name, TextAlignmentOptions.Center); c.pos.fontStyle = FontStyles.Italic;
			c.name = Text("Name", c.rect, name, TextAlignmentOptions.Left);
			c.gap = Text("Gap", c.rect, name, TextAlignmentOptions.Right); c.gap.fontStyle = FontStyles.Italic;
			c.alpha = c.arrow.color.a;
			s_cards[hat] = c;
			return c;
		}

		// a triangle pointing down
		private static Sprite Point()
		{
			const int W = 64, T = 30; Color32[] p = new Color32[W * T];
			for (int y = 0; y < T; y++) for (int x = 0; x < W; x++)
				p[y * W + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01((y + 0.5f) * (W * 0.5f - 1f) / T - Math.Abs(x + 0.5f - W * 0.5f) + 0.5f)));
			Texture2D t = new Texture2D(W, T, TextureFormat.RGBA32, false); t.name = "H5CardPoint"; t.wrapMode = TextureWrapMode.Clamp; t.hideFlags = HideFlags.HideAndDontSave;
			t.SetPixels32(p); t.Apply(false, true);
			Sprite s = Sprite.Create(t, new Rect(0f, 0f, W, T), new Vector2(0.5f, 0.5f)); s.name = t.name; s.hideFlags = HideFlags.HideAndDontSave; return s;
		}

		private static GameObject Child(string name, Transform parent)
		{
			GameObject g = new GameObject(name, typeof(RectTransform)); g.layer = parent.gameObject.layer; g.transform.SetParent(parent, false);
			RectTransform r = (RectTransform)g.transform; r.anchorMin = r.anchorMax = r.pivot = Vector2.zero; return g;
		}

		private static Image Box(string name, Transform parent) { Image i = Child(name, parent).AddComponent<Image>(); i.raycastTarget = false; return i; }

		private static TextMeshProUGUI Text(string name, Transform parent, TextMeshProUGUI like, TextAlignmentOptions align)
		{
			TextMeshProUGUI t = Child(name, parent).AddComponent<TextMeshProUGUI>();
			t.font = like.font; t.fontSharedMaterial = like.fontSharedMaterial; t.fontSize = like.fontSize; t.color = Color.white;
			t.enableWordWrapping = false; t.overflowMode = TextOverflowModes.Overflow; t.alignment = align; t.raycastTarget = false; t.text = "";
			return t;
		}
	}
}
