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

namespace H5PitSpeed
{
	internal static class DrivingRow
	{
		// own delegate types: Func<> is in System.Core (H5 Core guide: no System.Core types in class fields)
		public delegate int IntGet();
		public delegate void IntSet(int v);
		public class Def
		{
			public string id, title; public string[] choices; public IntGet get; public IntSet set;
			public int pending = -1;
			public Def(string id, string title, string[] choices, IntGet get, IntSet set) { this.id = id; this.title = title; this.choices = choices; this.get = get; this.set = set; }
		}
		private static string s_heading;
		private static Def[] s_rows;
		private static Type t_screen;
		private static FieldInfo f_ctrl, f_wrapper;

		// true = hooked; false = the screen's code was not what this expects (nothing patched that matters)
		public static bool Install(Harmony h, string heading, Def[] rows)
		{
			s_heading = heading; s_rows = rows;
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
			h.Patch(init, new HarmonyMethod(typeof(DrivingRow), "BeforeListInit"));
			h.Patch(save, null, new HarmonyMethod(typeof(DrivingRow), "AfterSave"));
			if (chg != null) h.Patch(chg, null, new HarmonyMethod(typeof(DrivingRow), "AfterChanges"));
			MethodInfo can = AccessTools.Method(handler, "cancel_changes");
			if (can != null) h.Patch(can, null, new HarmonyMethod(typeof(DrivingRow), "AfterCancel"));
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
				int need = data_list.Count + 1 + s_rows.Length;        // heading + our rows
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
					head.name = cat.gameObject.name + " (H5 Pit Speed heading)";
					head.transform.SetAsLastSibling();
					made.Add(head);
				}
				while (wrap.childCount < need)
				{
					GameObject copy = UnityEngine.Object.Instantiate(rowTpl.gameObject, wrap, false);
					copy.name = rowTpl.gameObject.name + " (H5 Pit Speed row)";
					copy.transform.SetAsLastSibling();
					made.Add(copy);
				}
				AMachVerticalListBase headSlot = wrap.GetChild(data_list.Count).GetComponent<AMachVerticalListBase>();
				bool ok = headSlot is MachVerticalList_Category;
				for (int r = 0; ok && r < s_rows.Length; r++)
				{
					AMachVerticalListBase rs = wrap.GetChild(data_list.Count + 1 + r).GetComponent<AMachVerticalListBase>();
					ok = rs != null && !(rs is MachVerticalList_Category);
				}
				if (!ok)
				{
					foreach (GameObject g in made) UnityEngine.Object.DestroyImmediate(g);
					Entrypoint.Log("driving options: rows skipped (slot types)");
					return;
				}
				data_list.Add(MachDataElementUtil.MakeVListCategory("H5 Pit Speed", s_heading));
				foreach (Def d in s_rows)
				{
					int v = 0;
					try { v = d.get(); } catch (Exception) { }
					d.pending = -1;
					data_list.Add(MachDataElementUtil.MakeVListSubDataElement(d.id, d.title, MachDataElementUtil.CreateControlNodes(d.choices), Mathf.Clamp(v, 0, d.choices.Length - 1).ToString()));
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

		private static int Chosen(Def d)
		{
			UnityEngine.Object scr = UnityEngine.Object.FindObjectOfType(t_screen);
			MachBasicVerticalListController ctrl = scr == null ? null : f_ctrl.GetValue(scr) as MachBasicVerticalListController;
			return ctrl == null ? -1 : ctrl.GetPayloadById<int>(d.id);
		}

		private static void AfterChanges(ref bool __result)
		{
			try
			{
				foreach (Def d in s_rows)
				{
					int v = Chosen(d);
					if (v >= 0) d.pending = v;
					if (v >= 0 && v != d.get()) __result = true;
				}
			}
			catch (Exception) { }
		}

		private static void AfterCancel(bool save)
		{
			Entrypoint.Log("driving options: cancel_changes(" + save + ") called");
		}

		// leaving Options > Driving only ever calls save_changes(False): the flag is about writing the profile, the rows are applied on every save_changes
		private static void AfterSave(bool save)
		{
			try
			{
				foreach (Def d in s_rows)
				{
					int v = Chosen(d);
					if (v < 0) v = d.pending;
					if (v >= 0 && v != d.get()) d.set(v);
				}
			}
			catch (Exception ex) { Entrypoint.Log("driving options: not saved: " + ex.Message); }
		}
	}
}
