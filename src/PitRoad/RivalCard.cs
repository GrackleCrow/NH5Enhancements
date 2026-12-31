// NH5 Enhancements - setting Rival Tags > Tags + Alerts: the card above the speedometer when a driver has had enough of you
// (2026-12-26, tester = the rival plate of NASCAR Thunder 2004: score and word, name, face, car number, "but in the NASCAR Heat style").
// Flat like Heat 5's own panels: a red bar with the score, a dark bar with number plate and name, the driver's photo at the right. Photo and number are the game's own pictures.
using System;
using MGI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace H5PitRoad
{
	internal sealed class RivalCard
	{
		private const float PHOTO = 84f, BARS = 206f, TOP = 38f, LINE = 3f, FADE = 0.25f;
		private const float PLATE_W = 48f, PLATE_H = 37.8f;                                     // the number pictures are 132 x 104
		private const float SEEN = 634f, CROP = 540f, CROP_X = 47f, CROP_Y = 40f;                // the part of the photo (634 x 1024 without its empty margins) that is shown: the head
		// 2026-12-30, tester: those are studio portraits with the head lower in the picture (the card had black on top and ended at the chin). All 46 are cut out
		// 193.3 + 635.4 wide, every other series' 195.3 + 633.4
		private const float P_CROP = 590f, P_X = 45f, P_Y = 200f;
		private static bool Portrait(float w, float left, float seen) { return Math.Abs(w - 1024f) < 1f && left < 194.4f && seen > 634.5f && seen < 636.5f; }
		private readonly GameObject go;
		private readonly CanvasGroup group;
		private readonly GameObject frame;
		private readonly Image top, line, plate, photo;
		private readonly TextMeshProUGUI score, name;
		private static int s_logged = -1;
		private int shown = -1; private bool filled, level; private int tries;
		internal bool Alive { get { return go != null; } }

		internal RivalCard(GameObject root, TextMeshProUGUI src, bool inCar)
		{
			go = Box("H5RivalCard", root.transform, 0f, 0f, BARS + PHOTO, PHOTO);
			go.SetActive(false);
			RectTransform r = (RectTransform)go.transform;
			r.anchorMin = r.anchorMax = r.pivot = new Vector2(1f, 0f);
			r.anchoredPosition = inCar ? new Vector2(0f, 68f) : new Vector2(0f, 250f);               // above the box / the dial, right edges in line
			group = go.AddComponent<CanvasGroup>(); group.interactable = false; group.blocksRaycasts = false;
			top = Picture("Top", go.transform, 0f, 0f, BARS, TOP);
			Picture("Bottom", go.transform, 0f, TOP + LINE, BARS, PHOTO - TOP - LINE).color = new Color(0.05f, 0.05f, 0.06f, 0.88f);
			line = Picture("Line", go.transform, 0f, TOP, BARS, LINE);
			score = Text("Score", go.transform, src, 12f, 0f, BARS - 20f, TOP, 27f);
			plate = Picture("Number", go.transform, 5f, TOP + LINE + (PHOTO - TOP - LINE - PLATE_H) * 0.5f, PLATE_W, PLATE_H);
			name = Text("Name", go.transform, src, 0f, TOP + LINE, 10f, PHOTO - TOP - LINE, 24f);
			frame = Box("Photo", go.transform, BARS, 0f, PHOTO, PHOTO);
			frame.AddComponent<RectMask2D>();
			Picture("Back", frame.transform, 0f, 0f, PHOTO, PHOTO).color = new Color(0.16f, 0.16f, 0.18f, 1f);
			photo = Picture("Face", frame.transform, 0f, 0f, PHOTO, PHOTO);
		}

		internal static RivalCard Make(GameObject root, TextMeshProUGUI src, bool inCar)
		{
			Transform old = root.transform.Find("H5RivalCard");              // a split-screen copy of a display that already had one
			if (old != null) { old.gameObject.SetActive(false); UnityEngine.Object.Destroy(old.gameObject); }
			return new RivalCard(root, src, inCar);
		}

		// left = seconds until it goes, age = seconds since it came
		internal void Show(int id, int car, float age, float left)
		{
			if (id != shown)
			{
				shown = id; filled = level = false; tries = 0;
				try { Fill(car); filled = true; } catch (Exception ex) { Entrypoint.Log("rival card not filled: " + ex); }
			}
			if (!filled) { Hide(); return; }
			int now;
			if (AiAnger.Score(car, out now) && now != points)                                     // it changes while the card is up (2026-12-26, tester)
			{
				if (Math.Abs(now - points) >= 3) PitLimitLabel.Hold(3f);                          // time to read it
				Points(now);
			}
			group.alpha = Mathf.Clamp01(Math.Min(age, left) / FADE);
			if (!go.activeSelf) go.SetActive(true);
			if (!level && go.activeInHierarchy)
			{
				level = true;
				try { bool a = Level(score, 0f, TOP), b = Level(name, TOP + LINE, PHOTO - TOP - LINE); level = a && b; if (!level && ++tries > 5) level = true; }
				catch (Exception ex) { Entrypoint.Log("rival card: text not centred: " + ex.Message); }
			}
		}

		// the text in the middle of its bar, measured on a capital letter as it is drawn. Capline alone left it too high in this font (seen at New Hampshire 2026-12-26: 8 to 14 pixels, more for a long, smaller name)
		internal static bool Level(TextMeshProUGUI t, float y, float h)
		{
			t.ForceMeshUpdate();
			TMP_TextInfo f = t.textInfo;
			if (f == null || f.characterInfo == null) return false;
			for (int i = 0; i < f.characterCount && i < f.characterInfo.Length; i++)
			{
				TMP_CharacterInfo c = f.characterInfo[i];
				if (!c.isVisible || !char.IsUpper(c.character) || c.character == 'J' || c.character == 'Q') continue;
				float mid = (c.topLeft.y + c.bottomLeft.y) * 0.5f;                       // from the top edge of the box (its pivot), downwards negative
				if (!(Math.Abs(mid) < 200f)) return false;
				t.rectTransform.anchoredPosition = new Vector2(t.rectTransform.anchoredPosition.x, -y - h * 0.5f - mid);
				return true;
			}
			return false;
		}

		internal void Hide() { if (go != null && go.activeSelf) go.SetActive(false); }

		private int points;
		private void Points(int s)
		{
			points = s; level = false; tries = 0;                                                // another length, maybe another size: centred again
			Color c = RivalTags.Tint(s);
			line.color = Color.Lerp(c, Color.white, 0.25f); c.a = 0.92f; top.color = c;
			score.text = (s > 0 ? "+" : "") + s + "   " + RivalTags.Word(s);
		}

		private void Fill(int car)
		{
			int s; if (!AiAnger.Score(car, out s)) s = -100;
			Points(s);
			CarList l = CarList.GetGlobal();
			CarEntry e = l == null || car < 0 || car >= l.Count() ? null : l[car];
			string n = e == null || string.IsNullOrEmpty(e.driver_name) ? "Car " + car : e.driver_name.Trim().Replace("<", "");
			name.text = n;
			Sprite num = null, face = null;
			try { ICarAppearance a = e == null ? null : CarAppearanceManager.GetCarAppearance(e.passport.appearance_id); if (a != null) num = a.car_number_sprite; }
			catch (Exception ex) { Entrypoint.Log("rival card: no number picture for " + n + ": " + ex.Message); }
			try { if (e != null && e.persona != null) face = PersonaAssetWarehouse.GetHeadshot(e.persona); }
			catch (Exception ex) { Entrypoint.Log("rival card: no photo of " + n + ": " + ex.Message); }
			plate.sprite = num; plate.gameObject.SetActive(num != null);
			if (num != null)      // 132 x 104 in the middle of 256 x 128: the plate itself fills its place
			{
				Vector4 m; float sw, sh; Seen(num, out m, out sw, out sh);
				float k = Math.Min(PLATE_W / sw, PLATE_H / sh);
				Place(plate.rectTransform, 5f + (PLATE_W - sw * k) * 0.5f - m.x * k, TOP + LINE + (PHOTO - TOP - LINE - sh * k) * 0.5f - m.w * k, num.rect.width * k, num.rect.height * k);
			}
			float x = num != null ? 5f + PLATE_W + 8f : 12f;
			Place(name.rectTransform, x, TOP + LINE, BARS - x - 8f, PHOTO - TOP - LINE);
			photo.sprite = face; frame.SetActive(face != null);
			if (face != null)
			{
				// the sprite is 1024 x 1024 with empty margins left and right (seen at New Hampshire: the whole man in the middle of the square)
				Vector4 m; float w = face.rect.width, h = face.rect.height, sw, sh; Seen(face, out m, out sw, out sh);
				bool low = Portrait(w, m.x, sw); float crop = low ? P_CROP : CROP, cx = low ? P_X : CROP_X, cy = low ? P_Y : CROP_Y;
				float u = sw / SEEN, k = PHOTO / (crop * u);                                            // another size: the same part of the width
				if (sh < (crop + cy) * u) { k = Math.Max(PHOTO / sw, PHOTO / sh); Place(photo.rectTransform, (PHOTO - sw * k) * 0.5f - m.x * k, -m.w * k, w * k, h * k); }      // not a tall photo: fill the square
				else Place(photo.rectTransform, -(m.x + cx * u) * k, -(m.w + cy * u) * k, w * k, h * k);
			}
			// without a photo the bars stand at the right edge
			((RectTransform)go.transform).sizeDelta = new Vector2(BARS + (face != null ? PHOTO : 0f), PHOTO);
			if (s_logged != shown) Entrypoint.Log("rival card: " + n + ", " + score.text + (num == null ? ", no number picture" : "") + (face == null ? ", no photo" : ", photo " + face.rect.width.ToString("0") + " x " + face.rect.height.ToString("0")));
			s_logged = shown;      // two displays, one line
		}

		// a picture without its empty margins (m = left, bottom, right, top)
		internal static void Seen(Sprite s, out Vector4 m, out float w, out float h)
		{
			m = UnityEngine.Sprites.DataUtility.GetPadding(s);
			w = s.rect.width - m.x - m.z; h = s.rect.height - m.y - m.w;
			if (!(w > 1f && h > 1f)) { m = Vector4.zero; w = Math.Max(1f, s.rect.width); h = Math.Max(1f, s.rect.height); }
		}

		// x, y from the top left corner of the parent
		private static void Place(RectTransform r, float x, float y, float w, float h)
		{
			r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
			r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h);
		}

		internal static GameObject Box(string name, Transform parent, float x, float y, float w, float h)
		{
			GameObject g = new GameObject(name, typeof(RectTransform)); g.layer = parent.gameObject.layer;
			g.transform.SetParent(parent, false);
			Place((RectTransform)g.transform, x, y, w, h);
			return g;
		}

		internal static Image Picture(string name, Transform parent, float x, float y, float w, float h)
		{
			Image i = Box(name, parent, x, y, w, h).AddComponent<Image>(); i.raycastTarget = false; return i;
		}

		internal static TextMeshProUGUI Text(string name, Transform parent, TextMeshProUGUI src, float x, float y, float w, float h, float size)
		{
			TextMeshProUGUI t = Box(name, parent, x, y, w, h).AddComponent<TextMeshProUGUI>();
			t.text = " ";                                                                        // without a text TMP puts its own size and wrapping back when it is switched on (seen 2026-12-26: 36 instead of 22 / 16)
			t.font = src.font; t.fontSharedMaterial = src.fontSharedMaterial; t.fontStyle = src.fontStyle; t.color = Color.white;
			t.enableAutoSizing = true; t.fontSizeMin = 13f; t.fontSizeMax = size;                 // a long name gets smaller
			t.enableWordWrapping = false; t.overflowMode = TextOverflowModes.Ellipsis; t.alignment = TextAlignmentOptions.CaplineLeft; t.raycastTarget = false;
			return t;
		}
	}
}
