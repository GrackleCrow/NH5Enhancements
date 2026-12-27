// A row on Options > Driving (Options_DrivingSettings) - the same technique as the track loader's GfxOptions (Options > Display) and
// SndOptions (Options > Audio), kept here so the plugin needs no loader support: a prefix on MachBasicVerticalListController.Initialize adds a
// heading and one data row plus one copied on-screen slot per row (the list needs exactly one slot per data row); a postfix on the handler's
// save_changes applies the row; changes_were_made also says "yes" when only this row changed (the game compares its own rows only).
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MGI;
using MGI.UI.ElementControllers.MachElementControllers;
using MGI.UI.Elements.MachElements;
using UnityEngine;

namespace H5Horsepower
{
	// 2026-12-25 tester: all rows of NH5 Enhancements (also Field Size and Pit Road Speed) go through this one list, in the order and under the headings of Layout.
	internal static class DrivingRow
	{
		private static readonly string[][] Layout =
		{
			new string[] { "RACE", "Tire Failures", "Field Size", "Start/Restart Speed", "Caution Driving", "Restart Driving" },
			new string[] { "PIT ROAD", "Pit Road Speed", "Pit Road Driving", "Pit Exit Driving", "Pit Speeding Tolerance", "Pit Exit Speeding Penalty" },
			new string[] { "AI DRIVERS", "AI Mistakes", "AI Aggression", "AI Retaliation", "Rival Tags", "AI Cars" },
			new string[] { "ENGINE", "Engine Power", "Smooth Power", "Short Track Power", "Gearing" },
			new string[] { "TIRES AND HANDLING", "Tire Grip", "Tire Breakaway", "Tire Heat", "Handling Balance", "Superspeedway Balance", "Superspeedway Stability", "Player Grip", "Player Physics", "Player Setup" },
			new string[] { "LOOKS", "Name Tag", "Grille Debris" },
			new string[] { "MORE" },      // a row that is not named above
		};
		private sealed class Row { public string id, title; public string[] choices; public Func<int> get; public Action<int> set; public int seen = -1, place; }
		private static readonly List<Row> s_rows = new List<Row>();
		private static bool s_hooked;
		private static Type t_screen;
		private static FieldInfo f_ctrl, f_wrapper;
		private static MachBasicVerticalListController s_ctrl;   // the list this row was added to (review: do not rely on FindObjectOfType at save time)
		private static int s_diag, s_initFrame = -1;

		// true = hooked; false = the screen's code was not what this expects (nothing patched that matters)
		// call once per row (the first call hooks the screen); Layout says where it goes
		public static bool Install(Harmony h, string id, string title, string[] choices, Func<int> get, Action<int> set)
		{
			Row r = new Row(); r.id = id; r.title = title; r.choices = choices; r.get = get; r.set = set;
			r.place = (Layout.Length - 1) * 100 + 1;
			for (int g = 0; g < Layout.Length; g++) for (int k = 1; k < Layout[g].Length; k++) if (Layout[g][k] == title) r.place = g * 100 + k;
			int at = s_rows.Count;
			while (at > 0 && s_rows[at - 1].place > r.place) at--;
			s_rows.Insert(at, r);
			if (s_hooked) return true;
			t_screen = AccessTools.TypeByName("MGI.UI.Screens.Options_DrivingSettings.Options_DrivingSettings");
			Type handler = AccessTools.TypeByName("MGI.UI.Screens.Options_DrivingSettings.Options_DrivingSettingsHandler");
			f_ctrl = t_screen == null ? null : AccessTools.Field(t_screen, "m_settings_controller");
			f_wrapper = AccessTools.Field(typeof(MachBasicVerticalListController), "m_wrapper_attach_point");
			MethodInfo init = AccessTools.Method(typeof(MachBasicVerticalListController), "Initialize");
			MethodInfo save = handler == null ? null : AccessTools.Method(handler, "save_changes");
			MethodInfo chg = handler == null ? null : AccessTools.Method(handler, "changes_were_made");
			if (t_screen == null || f_ctrl == null || f_wrapper == null || init == null || save == null)
			{
				Entrypoint.Log("driving options: screen code not found");
				return false;
			}
			s_hooked = true;
			h.Patch(init, new HarmonyMethod(typeof(DrivingRow), "BeforeListInit"));
			h.Patch(save, null, new HarmonyMethod(typeof(DrivingRow), "AfterSave"));
			Entrypoint.Log("driving options: hooked Options > Driving");
			return true;
		}

		private static void BeforeListInit(MachBasicVerticalListController __instance, List<MachVListSubDataElement> data_list)
		{
			try
			{
				if (data_list == null || __instance == null || __instance.GetComponentInParent(t_screen) == null) return;
				Transform wrap = f_wrapper.GetValue(__instance) as Transform;
				if (wrap == null || wrap.childCount == 0) { Entrypoint.Log("driving options: row skipped (no row container)"); return; }
				int have = data_list.Count, last = -1;
				List<Row> plan = new List<Row>();                         // what is added, in order; null = a heading
				foreach (Row r in s_rows) { if (r.place / 100 != last) { last = r.place / 100; plan.Add(null); } plan.Add(r); }
				int need = have + plan.Count;
				if (wrap.childCount != data_list.Count && wrap.childCount != need)
				{
					Entrypoint.Log("driving options: row skipped (slots " + wrap.childCount + ", data " + data_list.Count + ")");
					return;
				}
				List<GameObject> made = new List<GameObject>();
				Transform cat = null, rowTpl = null;
				for (int i = 0; i < wrap.childCount; i++)
				{
					AMachVerticalListBase sl = wrap.GetChild(i).GetComponent<AMachVerticalListBase>();
					if (sl is MachVerticalList_Category) cat = wrap.GetChild(i);
					else if (sl != null) rowTpl = wrap.GetChild(i);
				}
				if (rowTpl == null || (wrap.childCount == data_list.Count && cat == null)) { Entrypoint.Log("driving options: row skipped (no slot to copy)"); return; }
				if (wrap.childCount == have)
					foreach (Row r in plan)
					{
						GameObject from = r == null ? cat.gameObject : rowTpl.gameObject, copy = UnityEngine.Object.Instantiate(from, wrap, false);
						copy.name = from.name + (r == null ? " (NH5 Enhancements heading)" : " (NH5 Enhancements row)");
						copy.transform.SetAsLastSibling();
						made.Add(copy);
					}
				for (int n = 0; n < plan.Count; n++)
				{
					AMachVerticalListBase sl = wrap.GetChild(have + n).GetComponent<AMachVerticalListBase>();
					if (sl != null && sl is MachVerticalList_Category == (plan[n] == null)) continue;
					foreach (GameObject g in made) UnityEngine.Object.DestroyImmediate(g);
					Entrypoint.Log("driving options: rows skipped (slot " + n + " is " + (sl == null ? "none" : sl.GetType().Name) + ")");
					return;
				}
				s_ctrl = __instance;
				foreach (Row rr in s_rows) rr.seen = -1;
				s_initFrame = Time.frameCount;
				GameObject wh = __instance.gameObject;
				if (wh != null && wh.GetComponent<RowWatcher>() == null) wh.AddComponent<RowWatcher>();
				for (int n = 0; n < plan.Count; n++)
				{
					Row r = plan[n];
					if (r == null) { string g = Layout[plan[n + 1].place / 100][0]; data_list.Add(MachDataElementUtil.MakeVListCategory("NH5 " + g, g)); continue; }
					int v = 0;
					try { v = r.get(); } catch (Exception) { }
					data_list.Add(MachDataElementUtil.MakeVListSubDataElement(r.id, r.title, MachDataElementUtil.CreateControlNodes(r.choices), Mathf.Clamp(v, 0, r.choices.Length - 1).ToString()));
				}
				Entrypoint.Log("driving options: rows added (" + data_list.Count + " rows, " + wrap.childCount + " slots)");
				AttachScroll(__instance, wrap);
			}
			catch (Exception ex)
			{
				Entrypoint.Log("driving options: row failed: " + ex.Message);
			}
		}

		// the loader's scroll helper when there is one (it leaves lists that scroll by themselves alone)
		private static void AttachScroll(MachBasicVerticalListController ctrl, Transform wrap)
		{
			try
			{
				Type t = Loader.T("H5TrackLoader.GfxScroll");
				MethodInfo m = t == null ? null : t.GetMethod("Attach", BindingFlags.Public | BindingFlags.Static);
				if (m != null) m.Invoke(null, new object[] { ctrl, wrap });
			}
			catch (Exception ex) { Entrypoint.Log("driving options: scroll helper: " + ex.Message); }
		}

		// the row's current choice (-1 = unreadable): the controller kept at list init, else the screen's; the payload is read as int, then as a
		// string / object (the row is created with a string payload; the game itself reads it back as int) - never swallowed silently (review)
		private static int Chosen(Row r)
		{
			MachBasicVerticalListController ctrl = s_ctrl;
			if (ctrl == null)
			{
				UnityEngine.Object scr = UnityEngine.Object.FindObjectOfType(t_screen);
				ctrl = scr == null ? null : f_ctrl.GetValue(scr) as MachBasicVerticalListController;
			}
			if (ctrl == null) { Diag("no list controller"); return -1; }
			string[] keys = { r.id, r.id.Trim(), r.title };
			foreach (string k in keys)
			{
				try { int i = ctrl.GetPayloadById<int>(k); if (i >= 0 && i < r.choices.Length) return i; } catch (Exception ex) { Diag("int read of '" + k + "': " + ex.Message); }
				try
				{
					object o = ctrl.GetPayloadById<object>(k);
					int i;
					if (o != null && int.TryParse(o.ToString().Trim(), out i) && i >= 0 && i < r.choices.Length) return i;
				}
				catch (Exception ex) { Diag("object read of '" + k + "': " + ex.Message); }
			}
			Diag("payload not readable");
			return -1;
		}

		// 2026-12-17 tester: the row never saved (save_changes(false) = the screen was left without Apply). The row is now applied the moment it changes
		// while the screen is open (settings only matter at the next race start anyway)
		private sealed class RowWatcher : MonoBehaviour
		{
			private void OnDisable() { foreach (Row r in s_rows) r.seen = -1; }

			private void Update()
			{
				try
				{
					if (Time.frameCount <= s_initFrame) return;     // let Initialize and the new slots settle one frame
					if (s_ctrl != null && s_ctrl.gameObject != gameObject) return;
					foreach (Row r in s_rows)
					{
						int v = Chosen(r);
						if (v < 0) continue;
						if (r.seen < 0) { r.seen = v; continue; }          // first reading = what the row opened with
						if (v != r.seen)
						{
							r.seen = v;
							if (v != r.get()) { Entrypoint.Log("driving options: " + r.title + " changed to " + r.choices[v]); r.set(v); }
						}
					}
				}
				catch (Exception ex) { Diag("watcher: " + ex.Message); }
			}
		}

		private static void Diag(string m) { if (s_diag++ < 8) Entrypoint.Log("driving options: " + m); }

		private static void AfterSave(bool save)
		{
			Entrypoint.Log("driving options: save_changes(" + save + ")");
			// rows are applied live, so a discard cannot undo them; sync once more for a change made in the last frame
			try
			{
				foreach (Row r in s_rows) { int v = Chosen(r); if (v >= 0 && r.seen >= 0 && v != r.get()) r.set(v); }
			}
			catch (Exception ex) { Entrypoint.Log("driving options: not saved: " + ex.Message); }
		}
	}
}
