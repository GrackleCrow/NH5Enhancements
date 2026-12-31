// A row on Options > Driving (Options_DrivingSettings) - the same technique as the track loader's GfxOptions (Options > Display) and
// SndOptions (Options > Audio), kept here so the plugin needs no loader support: a prefix on MachBasicVerticalListController.Initialize adds a
// heading and one data row plus one copied on-screen slot per row (the list needs exactly one slot per data row); a postfix on the handler's
// save_changes applies the row; changes_were_made also says "yes" when only this row changed (the game compares its own rows only).
// 2026-12-27 tester: the headings named in OnDisplay go to Options > Display (Options_MachVisualSettingsPC). The track loader adds its own rows
// there and only knows the list with or without them: ours are taken out before it looks (Priority.First) and put back after it (Priority.Last).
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
	internal static partial class DrivingRow
	{
		private static readonly string[][] Layout =
		{
			// 2026-12-27 tester. The game's last group of a page needs no heading of ours: rows added at the
			// end of the list stand in it. Driving: AI SETTINGS, Gameplay: RACE SETTINGS. So these two groups have to come first on their page (Under).
			new string[] { "AI DRIVERS", "AI Pace", "AI Mistakes", "AI Aggression", "AI Retaliation", "Payback Cooldown", "Quick Race Mood", "AI Pit Strategy", "AI Cars" },
			new string[] { "RACE", "Field Size", "Duplicate Cars", "Pace Lap", "Start Formation", "Road Course Pole", "Choose Rule", "Start/Restart Speed", "Tire Failures", "AI DNFs", "Damage Policy", "Repair After Garage", "Player Repairs", "Big Wrecks", "Crash Limiter", "Caution Calls", "Racing to the Line", "Stage Cautions", "Stage Laps", "Last Lap Cautions" },
			new string[] { "PIT ROAD AND CAUTIONS", "Pit Road Speed", "Pit Road Driving", "Pit Exit Driving", "Pit Speeding Tolerance", "Pit Exit Speeding Penalty", "Caution Driving", "Restart Driving" },
			new string[] { "ENGINE", "Engine Power", "Smooth Power", "Short Track Power", "Gearing" },
			new string[] { "TIRES AND HANDLING", "Tire Grip", "Tire Breakaway", "Tire Heat", "Handling Balance", "Superspeedway Balance", "Superspeedway Stability", "Player Grip", "Player Physics", "Player Setup" },
			new string[] { "LOOKS", "Name Tag", "Rival Tags", "Lap Counter", "Position Counter", "Speedometer", "Ticker", "Ticker Sponsor Speed", "Grille Debris", "FSR 3", "Frame Cap" },
			new string[] { "REPLAYS", "Caution Replay", "Replay Length", "On-Board Camera", "Last Lap Wreck" },
			new string[] { "MORE" },      // a row that is not named above
		};
		private static readonly string[] OnDisplay = { "LOOKS", "REPLAYS" }, OnGameplay = { "RACE" }, Under = { "AI DRIVERS", "RACE" };
		private sealed class Page { public string name, type, field; public Type screen; public FieldInfo f_ctrl; public MachBasicVerticalListController ctrl; public int initFrame = -1; public bool hooked, failed, bad; }      // ctrl: the list the rows were added to (review: do not rely on FindObjectOfType at save time)
		private static readonly Page Driving = new Page { name = "driving options", type = "MGI.UI.Screens.Options_DrivingSettings.Options_DrivingSettings", field = "m_settings_controller" };
		private static readonly Page Display = new Page { name = "display options", type = "MGI.UI.Screens.Options_MachVisualSettingsPC.Options_MachVisualSettingsPC", field = "m_visual_settings_controller" };
		private static readonly Page Gameplay = new Page { name = "gameplay options", type = "MGI.UI.Screens.Options_MachAdjustSettings.Options_MachAdjustSettings", field = "m_settings_controller" };
		private static readonly Page[] Pages = { Driving, Display, Gameplay };
		// 2026-12-30 tester: a row that stands in a group of the game itself, right below the game's row with this id
		private static readonly Dictionary<string, string> Below = new Dictionary<string, string> { { "FSR 3", "   Shadow Quality" }, { "Frame Cap", "   Shadow Quality" } };
		private static readonly FieldInfo f_id = AccessTools.Field(typeof(MachVListSubDataElement), "m_id");
		private static int Place(Row r, List<MachVListSubDataElement> l) { string id; if (f_id == null || !Below.TryGetValue(r.title, out id)) return -1; return l.FindIndex(e => e != null && f_id.GetValue(e) as string == id); }
		private const string MINE = " (NH5 Enhancements ";
		private static Page Home(Row r) { string g = Layout[r.place / 100][0]; return Array.IndexOf(OnDisplay, g) >= 0 ? Display : Array.IndexOf(OnGameplay, g) >= 0 ? Gameplay : Driving; }
		private static Page On(Row r) { Page p = Home(r); return p.hooked && !p.bad ? p : Driving; }      // that screen is not as expected: with the others
		private static Page Of(MachBasicVerticalListController c) { foreach (Page p in Pages) if (p.hooked && c.GetComponentInParent(p.screen) != null) return p; return null; }
		private static bool Headed(Row r, Page p) { return Home(r) != p || Array.IndexOf(Under, Layout[r.place / 100][0]) < 0; }
		private static void Skip(Page p, string why) { Entrypoint.Log(p.name + ": rows skipped (" + why + ")" + (p != Driving && !p.bad ? ", they are on the driving page from now on" : "")); if (p != Driving) p.bad = true; }
		private sealed class Row { public string id, title; public string[] choices; public Func<int> get; public Action<int> set; public int seen = -1, place; public IMachMenuButtonDisplayable data; }
		private static readonly List<Row> s_rows = new List<Row>();
		private static bool s_init;
		private static FieldInfo f_wrapper;
		private static int s_diag;
		// 2026-12-27 tester: a row that does nothing with the other settings as they are is greyed out and skipped by the
		// cursor, as Heat 5 does with the driving aids under a preset (Options_DrivingSettings.set_as_not_selectable). Its value stays. Options cannot be opened during a race weekend, so nothing has to be locked there.
		private static readonly Dictionary<string, Func<bool>> s_needs = new Dictionary<string, Func<bool>>();
		public static void Needs(string title, Func<bool> use) { s_needs[title] = use; }
		private static bool Used(Row r)
		{
			Func<bool> f;
			if (!s_needs.TryGetValue(r.title, out f)) return true;
			try { return f(); } catch (Exception ex) { Diag("use of " + r.title + ": " + ex.Message); return true; }
		}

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
			bool there = Hook(h, Home(r)); return Hook(h, Driving) || there;
		}

		private static bool Hook(Harmony h, Page p)
		{
			if (p.hooked || p.failed) return p.hooked;
			p.screen = AccessTools.TypeByName(p.type);
			Type handler = AccessTools.TypeByName(p.type + "Handler");
			p.f_ctrl = p.screen == null ? null : AccessTools.Field(p.screen, p.field);
			f_wrapper = AccessTools.Field(typeof(MachBasicVerticalListController), "m_wrapper_attach_point");
			MethodInfo init = AccessTools.Method(typeof(MachBasicVerticalListController), "Initialize");
			MethodInfo save = handler == null ? null : AccessTools.Method(handler, "save_changes");
			if (p.screen == null || p.f_ctrl == null || f_wrapper == null || init == null || save == null)
			{
				p.failed = true;
				Entrypoint.Log(p.name + ": screen code not found");
				return false;
			}
			if (!s_init)
			{
				HarmonyMethod clean = new HarmonyMethod(typeof(DrivingRow), "CleanList"), add = new HarmonyMethod(typeof(DrivingRow), "BeforeListInit");
				clean.priority = Priority.First; add.priority = Priority.Last;
				h.Patch(init, clean); h.Patch(init, add);
				s_init = true;
			}
			h.Patch(save, null, new HarmonyMethod(typeof(DrivingRow), p == Display ? "AfterDisplaySave" : p == Gameplay ? "AfterGameplaySave" : "AfterSave"));
			p.hooked = true;
			Entrypoint.Log(p.name + ": hooked Options > " + (p == Display ? "Display" : p == Gameplay ? "Gameplay" : "Driving"));
			return true;
		}

		// Options > Display opened again: our slots of the last time go first, the loader does not know them
		private static void CleanList(MachBasicVerticalListController __instance)
		{
			try
			{
				if (!Display.hooked || __instance == null || __instance.GetComponentInParent(Display.screen) == null) return;
				Transform wrap = f_wrapper.GetValue(__instance) as Transform;
				for (int i = wrap == null ? -1 : wrap.childCount - 1; i >= 0; i--)
					if (wrap.GetChild(i).name.Contains(MINE)) UnityEngine.Object.DestroyImmediate(wrap.GetChild(i).gameObject);
			}
			catch (Exception ex) { Entrypoint.Log("display options: old rows: " + ex.Message); }
		}

		private static void BeforeListInit(MachBasicVerticalListController __instance, List<MachVListSubDataElement> data_list)
		{
			try
			{
				if (data_list == null || __instance == null) return;
				Page p = Of(__instance);
				if (p == null || p.bad) return;
				Transform wrap = f_wrapper.GetValue(__instance) as Transform;
				if (wrap == null || wrap.childCount == 0) { Skip(p, "no row container"); return; }
				int have = data_list.Count, last = -1;
				List<Row> plan = new List<Row>(), inner = new List<Row>();                         // what is added, in order; null = a heading
				bool fresh = wrap.childCount == have;
				foreach (Row r in s_rows) { if (On(r) != p) continue; if (fresh && Place(r, data_list) >= 0) { inner.Add(r); continue; } if (r.place / 100 != last) { last = r.place / 100; if (Headed(r, p)) plan.Add(null); } plan.Add(r); }
				if (plan.Count + inner.Count == 0) return;
				int need = have + plan.Count;
				if (wrap.childCount != data_list.Count && wrap.childCount != need)
				{
					Skip(p, "slots " + wrap.childCount + ", data " + data_list.Count);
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
				if (rowTpl == null || (wrap.childCount == data_list.Count && cat == null && plan.Contains(null))) { Skip(p, "no slot to copy"); return; }
				if (wrap.childCount == have)
					foreach (Row r in plan)
					{
						GameObject from = r == null ? cat.gameObject : rowTpl.gameObject, copy = UnityEngine.Object.Instantiate(from, wrap, false);
						copy.name = from.name + MINE + (r == null ? "heading)" : "row)");
						copy.transform.SetAsLastSibling();
						made.Add(copy);
					}
				for (int n = 0; n < plan.Count; n++)
				{
					AMachVerticalListBase sl = wrap.GetChild(have + n).GetComponent<AMachVerticalListBase>();
					if (sl != null && sl is MachVerticalList_Category == (plan[n] == null)) continue;
					foreach (GameObject g in made) UnityEngine.Object.DestroyImmediate(g);
					Skip(p, "slot " + n + " is " + (sl == null ? "none" : sl.GetType().Name));
					return;
				}
				p.ctrl = __instance;
				foreach (Row rr in s_rows) if (On(rr) == p) rr.seen = -1;
				p.initFrame = Time.frameCount;
				GameObject wh = __instance.gameObject;
				if (wh != null && wh.GetComponent<RowWatcher>() == null) wh.AddComponent<RowWatcher>();
				for (int n = 0; n < plan.Count; n++)
				{
					Row r = plan[n];
					if (r == null) { string g = Layout[plan[n + 1].place / 100][0]; data_list.Add(MachDataElementUtil.MakeVListCategory("NH5 " + g, g)); continue; }
					data_list.Add(Data(r));
				}
				Dictionary<int, int> put = new Dictionary<int, int>();      // several below one row: in our order
				foreach (Row r in inner)
				{
					int root = Place(r, data_list), more; put.TryGetValue(root, out more); put[root] = more + 1; int at = root + 1 + more; GameObject copy = UnityEngine.Object.Instantiate(rowTpl.gameObject, wrap, false);
					copy.name = rowTpl.name + MINE + "row)"; copy.transform.SetSiblingIndex(at); data_list.Insert(at, Data(r));
				}
				Entrypoint.Log(p.name + ": rows added (" + data_list.Count + " rows, " + wrap.childCount + " slots)");
				AttachScroll(__instance, wrap);
			}
			catch (Exception ex)
			{
				Entrypoint.Log("options: row failed: " + ex.Message);
			}
		}

		private static MachVListSubDataElement Data(Row r)
		{
			int v = 0;
			try { v = r.get(); } catch (Exception) { }
			MachVListSubDataElement el = MachDataElementUtil.MakeVListSubDataElement(r.id, r.title == "Engine Power" ? "Engine Power (Beta)" : r.title, MachDataElementUtil.CreateControlNodes(r.choices), Mathf.Clamp(v, 0, r.choices.Length - 1).ToString());
			r.data = el;
			if (!Used(r)) { r.data.SetIsEnabled(false); r.data.SetIsSelectable(false); }      // grey from the start
			return el;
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
			Page p = On(r); MachBasicVerticalListController ctrl = p.ctrl;
			if (ctrl == null)
			{
				UnityEngine.Object scr = UnityEngine.Object.FindObjectOfType(p.screen);
				ctrl = scr == null ? null : p.f_ctrl.GetValue(scr) as MachBasicVerticalListController;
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
			private Page Mine() { foreach (Page p in Pages) if (p.ctrl != null && p.ctrl.gameObject == gameObject) return p; return null; }
			private void OnDisable() { Page p = Mine(); foreach (Row r in s_rows) if (On(r) == p) r.seen = -1; }

			private void Update()
			{
				try
				{
					Page p = Mine();
					if (p == null || Time.frameCount <= p.initFrame) return;     // let Initialize and the new slots settle one frame
					if (p == Display) HelpTexts.Poll(p.ctrl, p.screen);
					foreach (Row r in s_rows)
					{
						if (On(r) != p) continue;
						int v = Chosen(r);
						if (v < 0) continue;
						if (r.seen < 0) { r.seen = v; continue; }          // first reading = what the row opened with
						if (v != r.seen)
						{
							r.seen = v;
							if (v != r.get()) { Entrypoint.Log("driving options: " + r.title + " changed to " + r.choices[v]); r.set(v); }
						}
					}
					foreach (Row r in s_rows)
					{
						if (On(r) != p || r.data == null) continue;
						bool use = Used(r);
						if (r.data.IsSelectable() == use) continue;      // (the list ignores the call until it has opened: tried again on the next frame)
						p.ctrl.SetIsSelectableById(r.id, use);
						if (r.data.IsSelectable() != use) continue;
						p.ctrl.SetIsEnabledById(r.id, use);
						Entrypoint.Log("driving options: " + r.title + (use ? " in use again" : " greyed out"));
					}
				}
				catch (Exception ex) { Diag("watcher: " + ex.Message); }
			}
		}

		private static void Diag(string m) { if (s_diag++ < 8) Entrypoint.Log("driving options: " + m); }

		private static void AfterSave(bool save) { Saved(Driving, save); }
		private static void AfterDisplaySave(bool save) { Saved(Display, save); }
		private static void AfterGameplaySave(bool save) { Saved(Gameplay, save); }
		private static void Saved(Page p, bool save)
		{
			Entrypoint.Log(p.name + ": save_changes(" + save + ")");
			// rows are applied live, so a discard cannot undo them; sync once more for a change made in the last frame
			try
			{
				foreach (Row r in s_rows) { if (On(r) != p) continue; int v = Chosen(r); if (v >= 0 && r.seen >= 0 && v != r.get()) r.set(v); }
			}
			catch (Exception ex) { Entrypoint.Log("driving options: not saved: " + ex.Message); }
		}
	}
}
