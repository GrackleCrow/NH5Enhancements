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

namespace H5FieldSize
{
	internal static class DrivingRow
	{
		private sealed class Row { public string id, title; public string[] choices; public Func<int> get; public Action<int> set; public int seen = -1; }
		private static readonly List<Row> s_rows = new List<Row>();
		private static string s_heading;
		private static bool s_hooked;
		private static Type t_screen;
		private static FieldInfo f_ctrl, f_wrapper;
		private static MachBasicVerticalListController s_ctrl;   // the list this row was added to (review: do not rely on FindObjectOfType at save time)
		private static int s_diag, s_initFrame = -1;

		// true = hooked; false = the screen's code was not what this expects (nothing patched that matters)
		// call once per row (the first call hooks the screen); all rows share the heading of the first call
		public static bool Install(Harmony h, string heading, string id, string title, string[] choices, Func<int> get, Action<int> set)
		{
			Row r = new Row(); r.id = id; r.title = title; r.choices = choices; r.get = get; r.set = set;
			s_rows.Add(r);
			if (s_hooked) return true;
			s_heading = heading;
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
				int need = data_list.Count + 1 + s_rows.Count;        // heading + our rows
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
				if (wrap.childCount == data_list.Count)
				{
					GameObject head = UnityEngine.Object.Instantiate(cat.gameObject, wrap, false);
					head.name = cat.gameObject.name + " (NH5 Field Size heading)";
					head.transform.SetAsLastSibling();
					made.Add(head);
				}
				while (wrap.childCount < need)
				{
					GameObject copy = UnityEngine.Object.Instantiate(rowTpl.gameObject, wrap, false);
					copy.name = rowTpl.gameObject.name + " (NH5 Field Size row)";
					copy.transform.SetAsLastSibling();
					made.Add(copy);
				}
				AMachVerticalListBase headSlot = wrap.GetChild(data_list.Count).GetComponent<AMachVerticalListBase>();
				AMachVerticalListBase rowSlot = wrap.GetChild(data_list.Count + 1).GetComponent<AMachVerticalListBase>();
				if (!(headSlot is MachVerticalList_Category) || rowSlot == null || rowSlot is MachVerticalList_Category)
				{
					foreach (GameObject g in made) UnityEngine.Object.DestroyImmediate(g);
					Entrypoint.Log("driving options: row skipped (slot types " + (headSlot == null ? "none" : headSlot.GetType().Name) + "," + (rowSlot == null ? "none" : rowSlot.GetType().Name) + ")");
					return;
				}
				s_ctrl = __instance;
				foreach (Row rr in s_rows) rr.seen = -1;
				s_initFrame = Time.frameCount;
				GameObject wh = __instance.gameObject;
				if (wh != null && wh.GetComponent<RowWatcher>() == null) wh.AddComponent<RowWatcher>();
				data_list.Add(MachDataElementUtil.MakeVListCategory("NH5 Field Size", s_heading));
				foreach (Row r in s_rows)
				{
					int v = 0;
					try { v = r.get(); } catch (Exception) { }
					data_list.Add(MachDataElementUtil.MakeVListSubDataElement(r.id, r.title, MachDataElementUtil.CreateControlNodes(r.choices), Mathf.Clamp(v, 0, r.choices.Length - 1).ToString()));
				}
				Entrypoint.Log("driving options: row added (" + data_list.Count + " rows, " + wrap.childCount + " slots)");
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
