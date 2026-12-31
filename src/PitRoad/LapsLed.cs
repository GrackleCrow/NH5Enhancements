// NH5 Enhancements - laps led in the race results (2026-12-30, a mod tester).
// The engine counts them and hands them over at the end of the race (IRaceRecordSupplier.GetLapsLedByCar), the game only uses them for "Most Laps Led". They are noted when the game makes its result list and
// shown in a column of their own right of the race time: the panel is 860 wide, the game's columns end at 730.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MGI;
using MGI.Game;
using MGI.ResultsDisplay;
using TMPro;
using UnityEngine;

namespace H5PitRoad
{
	internal static class LapsLed
	{
		private const string NAME = "H5LapsLed"; private const float WIDE = 90f, RIGHT = 105f;      // our column, and its right edge beyond the right edge of the time
		private static readonly Dictionary<int, int> s_led = new Dictionary<int, int>(); private static FieldInfo f_row; private static int s_errors; private static bool s_any;
		private sealed class Column { public TextMeshProUGUI head; public TextMeshProUGUI[] text; public int[] shown; }
		private static MGIRaceResultsDetailsPresenter s_screen; private static Column s_col;

		internal static void Install(Harmony h)
		{
			MethodInfo list = AccessTools.Method(typeof(RaceResultsHandler), "update_result_list"), rows = AccessTools.Method(typeof(MGIRaceResultsDetailsPresenter), "update_rows"); f_row = AccessTools.Field(typeof(MGIRaceResultsDetailsPresenter), "m_row");
			if (list == null || rows == null || f_row == null) { Say("the results screen is not as expected - left as it is"); return; }
			h.Patch(list, null, new HarmonyMethod(typeof(LapsLed), "AfterList"));
			h.Patch(rows, null, new HarmonyMethod(typeof(LapsLed), "AfterRows"));
		}

		private static void AfterList(RaceResultsHandler __instance, IRaceRecordSupplier rrs)
		{
			s_led.Clear(); s_any = false;
			try
			{
				int sum = 0, laps = 0; string told = "";
				for (int i = 0; i < __instance.GetResultCount(); i++)
				{
					RaceResultsHandler.RaceFinishResult r = __instance.GetResult(i); int n = rrs.GetLapsLedByCar(r.car); s_led[r.car] = n; if (i == 0) laps = r.laps_completed;
					if (n > 0) { sum += n; s_any = true; told += (told == "" ? "" : ", ") + "P" + (r.pos + 1) + " car " + r.car + ": " + n; }
				}
				Say(s_any ? told + " (" + sum + " together, the winner did " + laps + ")" : "nobody led a lap by the engine's count, no column");
			}
			catch (Exception ex) { s_any = false; Fail(ex); }
		}

		// every frame while the list is up
		private static void AfterRows(MGIRaceResultsDetailsPresenter __instance, ContestResult[] __0)
		{
			if (s_errors > 3) return;
			try
			{
				VSResultsPagingHelper.Row[] row = f_row.GetValue(__instance) as VSResultsPagingHelper.Row[]; if (row == null || __0 == null) return;
				if (s_screen != __instance || s_col == null || s_col.text.Length != row.Length) { s_screen = __instance; s_col = Make(__instance, row); }
				if (s_col.head != null && s_col.head.gameObject.activeSelf != s_any) s_col.head.gameObject.SetActive(s_any);
				for (int i = 0; i < row.Length; i++)
				{
					TextMeshProUGUI t = s_col.text[i]; if (t == null) continue;
					int led; if (!s_any || i >= __0.Length || __0[i] == null || !s_led.TryGetValue(__0[i].car, out led)) led = -1;
					if (s_col.shown[i] != led) { s_col.shown[i] = led; t.text = led < 0 ? "" : led.ToString(); }
					if (t.font != row[i].time.font) t.font = row[i].time.font;
					if (t.color != row[i].time.color) t.color = row[i].time.color;      // your own row has other colours
				}
			}
			catch (Exception ex) { Fail(ex); }
		}

		private static Column Make(MGIRaceResultsDetailsPresenter screen, VSResultsPagingHelper.Row[] row)
		{
			Column c = new Column { text = new TextMeshProUGUI[row.Length], shown = new int[row.Length] };
			foreach (Transform t in screen.GetComponentsInChildren<Transform>(true)) if (t.name == "DataHeaderRow") { Transform p = t.Find("CenteringBox/Points"); if (p != null) c.head = Copy(p.GetComponent<TextMeshProUGUI>()); break; }
			if (c.head != null) c.head.text = "LED"; else Say("no headline found for the column");
			for (int i = 0; i < row.Length; i++) { c.shown[i] = -2; c.text[i] = row[i].time == null ? null : Copy(row[i].time); }
			return c;
		}
		private static TextMeshProUGUI Copy(TextMeshProUGUI from)
		{
			if (from == null) return null;
			Transform old = from.transform.parent.Find(NAME); GameObject g = old != null ? old.gameObject : UnityEngine.Object.Instantiate(from.gameObject, from.transform.parent, false); g.name = NAME;
			RectTransform a = from.rectTransform, r = g.GetComponent<RectTransform>(); r.sizeDelta = new Vector2(WIDE, a.sizeDelta.y); r.anchoredPosition = a.anchoredPosition + new Vector2(RIGHT, 0f);      // both hang on the right edge
			return g.GetComponent<TextMeshProUGUI>();
		}
		private static void Fail(Exception ex) { s_errors++; Say("failed" + (s_errors > 3 ? " (part is off now)" : "") + ": " + ex); }
		private static void Say(string what) { Entrypoint.Log("laps led: " + what); }
	}
}
