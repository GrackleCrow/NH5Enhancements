// NH5 Enhancements - Draft Effect (2026-12-19, tester: screenshot of Options > Driving > DRAFT EFFECT, "lets add more options to these draft effect settings").
// How Heat 5 does it (game code, 2026-12-19):
//   - the two rows (Super Speedways / Other Tracks) are built with MachDataElementUtil.CreateControlNodes(typeof(PhysType.DraftInfluenceFactor),
//     DRAFT_EFFECT_LABELS): one node per enum value (DIF_LOWEST..DIF_HIGH = 0..3, "Lowest" .. "High"), key = the value's name, payload = the value;
//     the row's selection is the saved value's ToString. Saved in SettingsAddenda.Day3PatchData (draftFactorSuperSpeedway / draftFactorOther).
//   - single player: RaceLoaderConfigurator.setup_singleplayer_options picks the one for the track and calls MGIOptionsHub.SetDraftInfluenceFactor(d),
//     which only stores it for the physics engine (native, 0..3 - what it does with other numbers is unknown, so it never gets one).
//   - each track's physics table has its own draft strength, D2DConvertedDataWarehouse.Physics.draft_influence (MGIProviderManager.m_track_physics_table,
//     built in add_track_info_objects); the track loader's IndyCar code scales it the same way.
// So: after the four stock choices the rows get multipliers 0x, 0.25x, 0.5x before them and 1.5x .. 5x after (values 4..12). At the race SetDraftInfluenceFactor hands
// the engine Normal and the track table's draft_influence is multiplied by the choice.
// Single player only (the multiplayer lobby lists its own choices and is left alone). Like the extra wear / race lengths: set the rows back to a stock
// choice before removing the plugin. Log: <game>\H5TrackLoader\draft_effect.log
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using MGI;
using MGI.UI.Elements.MachElements;
using PhysType;

namespace H5DraftEffect
{
	public static class Feature
	{
		private sealed class Extra
		{
			public int value; public string label; public int baseLevel; public float mul; public bool before;
			public Extra(int v, string l, int b, float m, bool bef) { value = v; label = l; baseLevel = b; mul = m; before = bef; }
		}

		// value, label, stock level handed to the engine, x track draft_influence. tester 2026-12-19
		// then "can off and 0.5 be place to the left? (past lowest) and can 0.25 be added?" - 0x / 0.25x / 0.5x
		// before Lowest, the rest after High, all on top of the Normal level
		private static readonly Extra[] Extras =
		{
			new Extra(4, "0x (Off)", 2, 0f, true),
			new Extra(12, "0.25x", 2, 0.25f, true),
			new Extra(5, "0.5x", 2, 0.5f, true),
			new Extra(6, "1.5x", 2, 1.5f, false),
			new Extra(7, "2x", 2, 2f, false),
			new Extra(8, "2.5x", 2, 2.5f, false),
			new Extra(9, "3x", 2, 3f, false),
			new Extra(10, "4x", 2, 4f, false),
			new Extra(11, "5x", 2, 5f, false),
		};

		private static int s_started, s_done, s_logs;
		private static float s_mul = 1f;
		internal static float Times { get { return s_mul > 0f ? s_mul : 1f; } }      // the last race's choice
		private static string s_level = "stock";
		private static FieldInfo s_table;
		private static object s_lastTable;
		private static readonly List<object> s_tabs = new List<object>();
		private static readonly List<float> s_applied = new List<float>();

		public static void Start()
		{
			if (Interlocked.Exchange(ref s_started, 1) == 1) return;
			try
			{
				File.WriteAllText(LogPath(), "");
				Log("NH5 Enhancements draft effect started");
				AppDomain.CurrentDomain.AssemblyLoad += (s, e) => Check(e.LoadedAssembly);
				foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies()) Check(a);
			}
			catch (Exception ex) { Log("start failed: " + ex); }
		}

		private static void Check(Assembly a)
		{
			if (a.GetName().Name != "Assembly-CSharp" || Interlocked.Exchange(ref s_done, 1) == 1) return;
			try { Install(); } catch (Exception ex) { Log("draft options not changed: " + ex); }
		}

		private static void Install()
		{
			MethodInfo cn = AccessTools.Method(typeof(MachDataElementUtil), "CreateControlNodes", new Type[] { typeof(Type), typeof(string[]) });
			MethodInfo set = AccessTools.Method(typeof(MGIOptionsHub), "SetDraftInfluenceFactor");
			MethodInfo ati = AccessTools.Method(typeof(MGIProviderManager), "add_track_info_objects");
			s_table = AccessTools.Field(typeof(MGIProviderManager), "m_track_physics_table");
			if (cn == null || set == null || ati == null || s_table == null) { Log("game code not as expected - draft options not changed"); return; }
			Harmony h = new Harmony("nh5e.drafteffect");
			h.Patch(cn, postfix: new HarmonyMethod(typeof(Feature), "AfterNodes"));
			h.Patch(set, prefix: new HarmonyMethod(typeof(Feature), "BeforeSet"));
			h.Patch(ati, postfix: new HarmonyMethod(typeof(Feature), "AfterTrackInfo"));
			Log("draft effect choices: 0x, 0.25x, 0.5x, Lowest, Low, Normal, High, 1.5x, 2x, 2.5x, 3x, 4x, 5x (multipliers on Normal)");
		}

		// the two DRAFT EFFECT rows: add the extra nodes (key = the value's ToString, as the game's own nodes, so a saved extra value is found again)
		private static void AfterNodes(Type enum_type, List<MachVListBasicControlNode> __result)
		{
			try
			{
				if (enum_type != typeof(DraftInfluenceFactor) || __result == null) return;
				int front = 0;
				foreach (Extra x in Extras)
				{
					object v = Enum.ToObject(typeof(DraftInfluenceFactor), x.value);
					MachVListBasicControlNode n = new MachVListBasicControlNode(v.ToString(), x.label, v);
					if (x.before) __result.Insert(front++, n); else __result.Add(n);
				}
			}
			catch (Exception ex) { Log("draft rows not extended: " + ex.Message); }
		}

		private static Extra Find(int v) { foreach (Extra x in Extras) if (x.value == v) return x; return null; }

		// the race's draft level: stock ones as they are; an extra one -> its stock level for the engine + the multiplier for the track table
		private static void BeforeSet(ref DraftInfluenceFactor d)
		{
			try
			{
				Extra x = Find((int)d);
				s_mul = x == null ? 1f : x.mul;
				s_level = x == null ? d.ToString() : x.label;
				if (x != null) d = (DraftInfluenceFactor)x.baseLevel;
				if (s_logs++ < 20) Log("race draft effect: " + s_level + (x == null ? "" : " (engine level " + d + ", track draft x" + x.mul + ")"));
				if (s_lastTable != null) Apply(s_lastTable);
			}
			catch (Exception ex) { Log("draft level not set: " + ex.Message); }
		}

		private static void AfterTrackInfo(MGIProviderManager __instance)
		{
			try
			{
				object t = s_table.GetValue(__instance);
				if (t == null) return;
				s_lastTable = t;
				Apply(t);
			}
			catch (Exception ex) { Log("track draft not changed: " + ex.Message); }
		}

		// the table object may be reused between sessions: apply only the change from what it already got (a x0 cannot be undone by division,
		// so the stock value is kept per table)
		private static readonly List<float> s_stock = new List<float>();
		private static void Apply(object table)
		{
			D2DConvertedDataWarehouse.Physics ph = table as D2DConvertedDataWarehouse.Physics;
			if (ph == null) return;
			int i = -1;
			for (int k = 0; k < s_tabs.Count; k++) if (ReferenceEquals(s_tabs[k], ph)) { i = k; break; }
			if (i < 0) { s_tabs.Add(ph); s_applied.Add(1f); s_stock.Add(ph.draft_influence); i = s_tabs.Count - 1; }
			if (Math.Abs(s_applied[i] - s_mul) < 0.0001f) return;
			float before = ph.draft_influence;
			ph.draft_influence = s_stock[i] * s_mul;
			s_applied[i] = s_mul;
			Log("track draft influence " + before.ToString("0.#####") + " -> " + ph.draft_influence.ToString("0.#####") + " (" + s_level + ")");
		}

		private static string s_dir;
		private static string Dir()
		{
			if (s_dir != null) return s_dir;
			string d = Path.GetDirectoryName(typeof(Feature).Assembly.Location);
			for (string x = d; x != null; x = Path.GetDirectoryName(x))
				if (string.Equals(Path.GetFileName(x), "H5TrackLoader", StringComparison.OrdinalIgnoreCase)) { s_dir = x; return x; }
			s_dir = Path.Combine(Environment.CurrentDirectory, "H5TrackLoader");
			return s_dir;
		}
		private static string LogPath() { return Path.Combine(Dir(), "draft_effect.log"); }
		internal static void Log(string line)
		{
			try { File.AppendAllText(LogPath(), DateTime.Now.ToString("HH:mm:ss.fff") + " " + line + Environment.NewLine); } catch { }
			UnityLog.Write("[NH5 Enhancements draft effect] " + line);
		}
	}
}
