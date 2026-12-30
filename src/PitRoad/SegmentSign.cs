// NH5 Enhancements - the words of the All-Star formats on the screen (SegmentRace.cs): a line and a smaller one below it.
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace H5PitRoad
{
	internal sealed class SegmentSign : MonoBehaviour
	{
		private static SegmentSign s_one; private static int s_errors;
		private CanvasGroup group; private TextMeshProUGUI head, line; private float until;

		internal static void Show(string head, string line, float seconds)
		{
			SegmentSign s = One(); if (s == null) return;
			s.head.text = head; s.line.text = line; s.until = Time.unscaledTime + seconds;
		}
		internal static void Clear() { if (s_one != null) s_one.until = 0f; }

		private void Update()
		{
			if (s_errors > 3) return;
			try
			{
				bool on = Time.unscaledTime < until && !CautionReplay.Covered && !ReplayCard.Blind && !ChooseCone.Up;
				group.alpha = Mathf.MoveTowards(group.alpha, on ? 1f : 0f, 4f * Time.unscaledDeltaTime);
			}
			catch (Exception ex) { if (s_errors++ < 3) Entrypoint.Log("segments: sign: " + ex); }
		}

		private static SegmentSign One()
		{
			if (s_one != null) return s_one; if (PitLimitLabel.Font == null || s_errors > 3) return null;
			try
			{
				GameObject g = new GameObject("H5SegmentSign"); Canvas v = g.AddComponent<Canvas>(); v.renderMode = RenderMode.ScreenSpaceOverlay; v.sortingOrder = 4000;
				CanvasScaler sc = g.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920f, 1080f); sc.matchWidthOrHeight = 1f;
				SegmentSign s = g.AddComponent<SegmentSign>(); s.group = g.AddComponent<CanvasGroup>(); s.group.alpha = 0f; s.group.blocksRaycasts = false;
				GameObject back = new GameObject("back", typeof(RectTransform)); back.transform.SetParent(g.transform, false); Image i = back.AddComponent<Image>(); i.color = new Color(0.04f, 0.05f, 0.08f, 0.85f); i.raycastTarget = false; Put(back, 0f, 820f, 92f);
				s.head = Text(back.transform, 34f, 16f, 46f, Color.white); s.line = Text(back.transform, 22f, -22f, 32f, new Color(0.8f, 0.85f, 0.92f, 1f)); s_one = s;
			}
			catch (Exception ex) { s_errors++; Entrypoint.Log("segments: sign not made: " + ex); }
			return s_one;
		}
		private static TextMeshProUGUI Text(Transform at, float size, float y, float h, Color c)
		{
			GameObject g = new GameObject("text", typeof(RectTransform)); g.transform.SetParent(at, false); TextMeshProUGUI t = g.AddComponent<TextMeshProUGUI>();
			t.text = " "; t.font = PitLimitLabel.Font; t.color = c; t.fontSize = size; t.enableWordWrapping = false; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false;
			RectTransform r = g.GetComponent<RectTransform>(); r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = new Vector2(0f, y); r.sizeDelta = new Vector2(800f, h); return t;
		}
		private static void Put(GameObject g, float x, float w, float h) { RectTransform r = g.GetComponent<RectTransform>(); r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 1f); r.anchoredPosition = new Vector2(x, -190f); r.sizeDelta = new Vector2(w, h); }
	}
}
