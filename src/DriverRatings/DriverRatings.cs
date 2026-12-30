using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Linq;
using System.Text;
using HarmonyLib;
using MGI;
using MGI.Globals;
using MGI.Types;
using NHostData;

namespace H5DriverRatings
{
	internal static class DriverRatings
	{
		// columns of driverratings.txt, in order
		private static readonly string[] Cols = { "short", "intermediate", "superspeedway", "road", "dirt" };

		private static string s_file;
		private static DateTime s_stamp;
		private static Dictionary<string, int[]> s_map = new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase);   // the five ratings and [5] the temper; -1 = keep
		private static int s_logs;

		public static void Install(Harmony h)
		{
			MethodInfo m = AccessTools.Method(AccessTools.TypeByName("GameObjects"), "make_league_driver_infos");
			if (m == null) { Entrypoint.Log("make_league_driver_infos not found"); return; }
			// priority high: the ratings go in before any other postfix (Multi-Class re-deals the ranks by class afterwards)
			HarmonyMethod hm = new HarmonyMethod(typeof(DriverRatings), "AfterInfos");
			hm.priority = Priority.High;
			h.Patch(m, null, hm);
			MethodInfo up = AccessTools.Method(typeof(ChampionshipPersonaList), "update_persona_list");
			if (up != null) h.Patch(up, null, new HarmonyMethod(typeof(DriverRatings), "AfterPersonaList"));
			MethodInfo st = AccessTools.Method(typeof(MGIGhostDataProvider), "AdjustSkillTable");
			if (st != null) h.Patch(st, null, new HarmonyMethod(typeof(DriverRatings), "AfterSkill")); else Entrypoint.Log("AdjustSkillTable not found - Even skill has no effect");
			Entrypoint.Log("hooked GameObjects.make_league_driver_infos; file " + FilePath());
			try { DriverNames.Install(h); } catch (Exception ex) { Entrypoint.Log("driver names not hooked: " + ex.Message); }
		}

		// 2026-12-25 tester. The same rating for everyone does not do that: physimpl (rva 0x2a20) sorts the
		// field by rank and gives skill by PLACE, speed_factor for the first down to speed_factor - skill_range for the last. Even = that gap closed, everyone in its middle.
		private const float GAP = 0.0005f;
		private static bool s_even;
		private static readonly List<D2DConvertedDataWarehouse.SkillTable> s_evTab = new List<D2DConvertedDataWarehouse.SkillTable>();
		private static readonly List<float> s_evGap = new List<float>();      // the table's own gap as a part of its middle: right again after the engine power hook has scaled the table
		private static void AfterSkill(D2DConvertedDataWarehouse.SkillTable st)
		{
			try
			{
				if (st == null) return;
				Load();
				int at = -1;
				for (int i = 0; i < s_evTab.Count; i++) if (ReferenceEquals(s_evTab[i], st)) { at = i; break; }
				if (s_even == at >= 0) return;
				float mid = st.speed_factor - st.skill_range * 0.5f, gap = st.skill_range;
				if (!(mid > 0f)) return;
				if (s_even)
				{
					s_evTab.Add(st); s_evGap.Add(gap / mid);
					st.skill_range = GAP;
				}
				else { st.skill_range = s_evGap[at] * mid; s_evTab.RemoveAt(at); s_evGap.RemoveAt(at); }
				st.speed_factor = mid + st.skill_range * 0.5f;
				Entrypoint.Log("Even skill " + (s_even ? "on" : "off") + ": best to worst " + gap.ToString("0.0000", CultureInfo.InvariantCulture) + " -> " + st.skill_range.ToString("0.0000", CultureInfo.InvariantCulture) + ", middle " + mid.ToString("0.000", CultureInfo.InvariantCulture));
			}
			catch (Exception ex) { Entrypoint.Log("Even skill error: " + ex.Message); }
		}

		private static string FilePath() { return s_file ?? (s_file = Path.Combine(Entrypoint.Dir(), "driverratings.txt")); }

		private static void Load()
		{
			try
			{
				string f = FilePath();
				DateTime t = File.Exists(f) ? File.GetLastWriteTimeUtc(f) : DateTime.MinValue;
				if (t == s_stamp) return;
				bool even = false;
				Dictionary<string, int[]> map = new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase);
				if (t != DateTime.MinValue)
				{
					foreach (string raw in File.ReadAllLines(f))
					{
						string line = raw.Split('#')[0].Trim();
						int eq = line.IndexOf('=');
						if (eq <= 0) continue;
						string id = line.Substring(0, eq).Trim();
						string[] p = line.Substring(eq + 1).Split(',');
						if (id.Equals("even", StringComparison.OrdinalIgnoreCase)) { string on = p[0].Trim().ToLowerInvariant(); even = on == "on" || on == "yes" || on == "true" || on == "1"; continue; }
						int[] v = new int[6];
						for (int i = 0; i < 6; i++) v[i] = -1;
						for (int i = 0; i < (p.Length == 1 ? 5 : 6); i++)      // a single number is the speed on all track types, not the temper
						{
							string s = (p.Length == 1 ? p[0] : (i < p.Length ? p[i] : "-")).Trim();
							int r;
							if (s.Length > 0 && s != "-" && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out r)) v[i] = Math.Max(0, Math.Min(100, r));
						}
						map[id] = v;
					}
				}
				s_map = map; s_even = even; s_stamp = t;      // only now: a file that could not be read is tried again
				Entrypoint.Log("driverratings.txt: " + map.Count + " drivers" + (even ? ", Even skill on" : ""));
			}
			catch (Exception ex) { Entrypoint.Log("driverratings.txt unreadable: " + ex.Message); }
		}

		// 2026-12-25 tester: tempers "in to Driver Ratings": 6th value of a line, 0 = very patient .. 100 = hothead, -1 = not set (AiAnger.Characters draws one from the name)
		internal static void Refresh() { Load(); }
		internal static int Temper(string persona) { int[] v; return persona != null && s_map.TryGetValue(persona, out v) ? v[5] : -1; }

		// DriverRankingCategory: 0 short, 1 speedway (intermediate), 2 superspeedway, 3 road, 4-6 dirt, 7-11 special -> column or -1
		private static int ColumnOf(int cat)
		{
			if (cat >= 0 && cat <= 3) return cat;
			if (cat >= 4 && cat <= 6) return 4;
			return -1;
		}

		// The game's OWN ratings of every driver in the Cup / Xfinity / Truck persona lists (all drivers of every ported series too), straight from each persona's AISkill, so
		// the editor shows them without racing first. 0-100 inside the driver's own list (100 = best rank of the list). Runs whenever the game builds a persona list.
		private static string s_allKey = "";

		public static void AfterPersonaList(object __0)
		{
			DriverNames.All();
			try
			{
				ILeagueManager lm = InterfaceSingleton<LeagueManager, ILeagueManager>.Instance;
				if (lm == null) return;
				Dictionary<string, string> outRows = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
				foreach (LeagueType lt in new LeagueType[] { LeagueType.CUP, LeagueType.XFINITY, LeagueType.TRUCK, LeagueType.DIRT })
				{
					ILeagueDataProvider p = lm.GetLeagueDataProvider(lt);
					if (p == null || p.personaList == null) continue;
					List<Persona> ps = new List<Persona>();
					foreach (object o in p.personaList)
					{
						Persona q = o as Persona;
						if (q == null || q.assetId == null || q.personaType != PersonaType.PERSONA_TYPE_STANDARD || !string.IsNullOrEmpty(q.starDriverAssetName)) continue;
						if (q.aiSkill == null) continue;
						ps.Add(q);
					}
					if (ps.Count < 2) continue;
					int[] cats = { 0, 1, 2, 3, 4 };   // short, speedway (intermediate), superspeedway, road, dirt short
					int[] lo = new int[5], hi = new int[5];
					for (int c = 0; c < 5; c++)
					{
						lo[c] = int.MaxValue; hi[c] = int.MinValue;
						foreach (Persona q in ps) { int r = q.aiSkill.GetRank((MGI.TrackData.DriverRankingCategory)cats[c]); lo[c] = Math.Min(lo[c], r); hi[c] = Math.Max(hi[c], r); }
					}
					foreach (Persona q in ps)
					{
						StringBuilder sb = new StringBuilder(q.assetId.ToString());
						for (int c = 0; c < 5; c++)
						{
							int r = q.aiSkill.GetRank((MGI.TrackData.DriverRankingCategory)cats[c]);
							sb.Append('|').Append(hi[c] <= lo[c] ? "-" : ((int)Math.Round(100.0 * (hi[c] - r) / (hi[c] - lo[c]))).ToString(CultureInfo.InvariantCulture));
						}
						sb.Append('|').Append((DriverNames.Real(q.assetId.ToString(), q.driverName) ?? "").Replace('|', ' ')).Append('|').Append(q.carNumberString).Append('|').Append(lt.ToString().ToLowerInvariant());
						outRows[q.assetId.ToString()] = sb.ToString();
					}
				}
				string now = string.Join("\n", outRows.Values.OrderBy(x => x).ToArray());
				if (outRows.Count == 0 || now == s_allKey) return;
				s_allKey = now;
				string path = Path.Combine(Entrypoint.Dir(), "driverratings_roster.txt");
				StringBuilder file = new StringBuilder("# persona id|short|intermediate|superspeedway|road|dirt|name|number|league  (the game's own rating 0-100 within the driver's series list, 100 = best; - = not known) - written by the H5 Driver Ratings plugin\n");
				foreach (string row in outRows.Values.OrderBy(x => x)) file.Append(row).Append('\n');
				if (File.Exists(path))
					foreach (string line in File.ReadAllLines(path))
					{
						string[] f = line.Split('|');
						if (!line.StartsWith("#") && f.Length >= 6 && !outRows.ContainsKey(f[0])) file.Append(line).Append('\n');
					}
				File.WriteAllText(path, file.ToString());
				Entrypoint.Log("game ratings of " + outRows.Count + " drivers written to driverratings_roster.txt");
			}
			catch (Exception ex) { Entrypoint.Log("game ratings dump failed: " + ex.Message); }
		}

		private static readonly StringBuilder s_roster = new StringBuilder();
		private static string s_rosterKey = "";

		public static void AfterInfos(object __0, object __result)
		{
			try
			{
				Array infos = __result as Array;
				if (infos == null || infos.Length < 2) return;
				int cat = Convert.ToInt32(__0);
				Load();
				Type it = infos.GetType().GetElementType();
				FieldInfo fIdx = it.GetField("car_idx"), fRank = it.GetField("rank");
				Type tl = AccessTools.TypeByName("CarList");
				object list = tl.GetMethod("GetGlobal", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
				PropertyInfo item = tl.GetProperty("Item", new Type[] { typeof(int) });
				int n = infos.Length, lo = int.MaxValue, hi = int.MinValue;
				string[] ids = new string[n], names = new string[n], nums = new string[n];
				bool[] player = new bool[n];
				int[] ranks = new int[n];
				for (int i = 0; i < n; i++)
				{
					object o = infos.GetValue(i);
					int ci = (int)fIdx.GetValue(o);
					ranks[i] = (int)fRank.GetValue(o);
					lo = Math.Min(lo, ranks[i]); hi = Math.Max(hi, ranks[i]);
					try
					{
						object entry = item.GetValue(list, new object[] { ci });
						object pass = entry.GetType().GetField("passport").GetValue(entry);
						object pid = pass.GetType().GetField("persona_id").GetValue(pass);
						ids[i] = pid == null ? null : pid.ToString();
						object pers = entry.GetType().GetField("persona").GetValue(entry);
						if (pers != null) { names[i] = DriverNames.Real(ids[i], Convert.ToString(pers.GetType().GetProperty("driverName").GetValue(pers, null))); nums[i] = Convert.ToString(pers.GetType().GetProperty("carNumberString").GetValue(pers, null)); }
						object ct = entry.GetType().GetField("car_type").GetValue(entry);
						player[i] = ct != null && ct.ToString() == "PLAYER_CAR";
					}
					catch (Exception) { }
				}
				for (int i = 0; i < n; i++) { if (player[i] || (ids[i] != null && ids[i].StartsWith("PERSONA_ID_"))) ids[i] = null; }
				WriteRoster(cat, ids, names, nums, ranks, lo, hi);
				int col = ColumnOf(cat);
				if (col < 0 || s_map.Count == 0 || hi <= lo) return;
				int changed = 0;
				for (int i = 0; i < n; i++)
				{
					int[] v;
					if (ids[i] == null || player[i] || !s_map.TryGetValue(ids[i], out v) || v[col] < 0) continue;
					int rank = lo + (int)Math.Round((100 - v[col]) / 100.0 * (hi - lo));
					object o = infos.GetValue(i);
					fRank.SetValue(o, rank);
					infos.SetValue(o, i);
					changed++;
				}
				if (s_logs++ < 12) Entrypoint.Log("race ranks (category " + cat + " = " + Cols[col] + ", ranks " + lo + ".." + hi + "): " + changed + " of " + n + " drivers set from driverratings.txt");
			}
			catch (Exception ex)
			{
				if (s_logs++ < 12) Entrypoint.Log("rating hook error: " + ex.Message);
			}
		}

		// the drivers of this race with the game's OWN rating (0-100, 100 = best of the field) for this track type, for the editor
		private static void WriteRoster(int cat, string[] ids, string[] names, string[] nums, int[] ranks, int lo, int hi)
		{
			try
			{
				int col = ColumnOf(cat);
				if (col < 0 || hi <= lo) return;
				string path = Path.Combine(Entrypoint.Dir(), "driverratings_roster.txt");
				Dictionary<string, string[]> rows = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
				if (File.Exists(path))
					foreach (string line in File.ReadAllLines(path))
					{
						if (line.StartsWith("#")) continue;
						string[] p = line.Split('|');
						if (p.Length >= 6) rows[p[0]] = p.Length >= 9 ? p : p.Concat(new string[9 - p.Length]).Select(x => x ?? "").ToArray();
					}
				// the file keeps what the game itself rated (before this plugin changed anything): ranks arrive here untouched (the postfix runs first)
				for (int i = 0; i < ids.Length; i++)
				{
					if (ids[i] == null) continue;
					string[] p;
					if (!rows.TryGetValue(ids[i], out p)) { p = new string[] { ids[i], "-", "-", "-", "-", "-", "", "", "" }; rows[ids[i]] = p; }
					if (p[6] == "" && !string.IsNullOrEmpty(names[i])) { p[6] = names[i].Replace('|', ' '); p[7] = nums[i] ?? ""; }
					p[1 + col] = ((int)Math.Round(100.0 * (hi - ranks[i]) / (hi - lo))).ToString(CultureInfo.InvariantCulture);
				}
				StringBuilder sb = new StringBuilder("# persona id|short|intermediate|superspeedway|road|dirt  (the game's own rating 0-100 within the field it was seen in; - = not seen yet) - written by the H5 Driver Ratings plugin\n");
				foreach (KeyValuePair<string, string[]> kv in rows) sb.Append(string.Join("|", kv.Value)).Append('\n');
				File.WriteAllText(path, sb.ToString());
			}
			catch (Exception) { }
		}
	}
}
