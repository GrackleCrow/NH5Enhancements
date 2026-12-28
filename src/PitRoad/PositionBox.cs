// NH5 Enhancements - setting Position Counter > NASCAR 26 (2026-12-27, tester's pictures: "18 POS /40" in a glass box at the top right; "let's separate the settings"). The digits and the glass are those of the speed panel
// (HudNine.cs) and the lap panel (LapPanel.cs). The box stands in the game's counter (VSInGamePosition): it comes, slides and goes with it. Split screen keeps Heat 5's.
using System;
using System.Globalization;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace H5PitRoad
{
	internal static class PositionBox
	{
		private const int STYLE = 1; private const float W = 134.5f, H = 73f;                                             // Horsepower.Position; the size in the tester's picture
		private static VSInGamePosition s_owner; private static GameObject s_go; private static Graphic[] s_own; private static bool s_hidden, s_told;
		private static HudNine.Number s_place, s_cars; private static int s_errors, s_at = -1, s_of = -1; private static float s_split = -99f, s_next;

		public static void Install(Harmony h)
		{
			System.Reflection.MethodInfo up = AccessTools.Method(typeof(VSInGamePosition), "Update");
			if (up == null || AccessTools.Field(typeof(VSInGamePosition), "m_pos") == null || AccessTools.Field(typeof(VSInGamePosition), "m_viewport_idx") == null) { Entrypoint.Log("position box: position counter not as expected - it stays as it is"); return; }
			h.Patch(up, null, new HarmonyMethod(typeof(PositionBox), "AfterUpdate"));
		}

		// every frame while the game shows its counter
		private static void AfterUpdate(VSInGamePosition __instance, TMPro.TextMeshProUGUI ___m_pos, int ___m_viewport_idx)
		{
			if (___m_viewport_idx != 0) { s_split = Time.unscaledTime; return; }
			if (H5Horsepower.Horsepower.Position != STYLE || s_errors > 3 || Time.unscaledTime - s_split < 1f) { if (s_go != null) Back(); return; }
			try
			{
				if (s_go == null || s_owner != __instance) { if (s_go != null) { Back(); UnityEngine.Object.Destroy(s_go); s_go = null; } if (___m_pos == null) return; Make(__instance, ___m_pos.transform.parent); }
				if (Time.unscaledTime >= s_next || Time.unscaledTime < s_next - 1f)
				{
					s_next = Time.unscaledTime + 0.1f; MGIGameMaster gm = MGIGameMaster.GetGlobal(); int me = gm == null ? -1 : gm.GetFocusCar(0), n = 0, at = me < 0 ? 0 : HudNine.PlaceOf(me, out n);
					if (at != s_at || n != s_of) { s_at = at; s_of = n; HudNine.Write(s_place, at.ToString(CultureInfo.InvariantCulture)); HudNine.Write(s_cars, n.ToString(CultureInfo.InvariantCulture)); }
				}
				if (s_at < 1) { Back(); return; }
				if (!s_go.activeSelf) s_go.SetActive(true);
				s_hidden = true; foreach (Graphic g in s_own) if (g != null) g.canvasRenderer.SetAlpha(0f);              // the game's counter is not drawn, but still runs
				if (!s_told) { s_told = true; Entrypoint.Log("position box: NASCAR 26 on, " + s_at + " of " + s_of); }
			}
			catch (Exception ex)
			{
				s_errors++; Entrypoint.Log("position box failed" + (s_errors > 3 ? " (off now, Heat 5's counter stays)" : "") + ": " + ex);
				try { Back(); } catch (Exception) { }
			}
		}

		// Heat 5's own counter again
		private static void Back()
		{
			if (s_go != null && s_go.activeSelf) s_go.SetActive(false);
			if (!s_hidden) return;
			s_hidden = false; foreach (Graphic g in s_own) if (g != null) g.canvasRenderer.SetAlpha(1f);
		}

		private static void Make(VSInGamePosition owner, Transform root)
		{
			Transform old = root.Find("H5PositionBox"); if (old != null) { old.gameObject.SetActive(false); UnityEngine.Object.Destroy(old.gameObject); }      // a copy of the counter brings one along
			HudNine.SixArt(); s_own = HudNine.Theirs(owner.gameObject); s_owner = owner;
			s_go = RivalCard.Box("H5PositionBox", root, 0f, 0f, W, H); s_go.SetActive(false); s_go.AddComponent<LayoutElement>().ignoreLayout = true;      // the game lines up its texts itself
			RectTransform r = (RectTransform)s_go.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(1f, 1f); r.anchoredPosition = Vector2.zero;
			LapPanel.Glass(r, W, H); RivalCard.Picture("Pos", r, 0f, 0f, 135f, H).sprite = HudNine.PosWord;
			s_place = HudNine.Digits(r, "Place", 75.5f, 60f, 49.5f, 1f); s_cars = HudNine.Digits(r, "Cars", 88f, 59.3f, 19.5f, 0f);
			s_at = s_of = -1; s_next = 0f;
		}
	}
}
