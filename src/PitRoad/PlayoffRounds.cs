// NH5 Enhancements - a win locks you into the playoffs / the next round, also in a championship of your own (2026-12-28, tester).
// The game's championship builder stores the rounds as regular season, last round, the one before it ... The rest of the game takes them as raced one after the other: who gets on is decided by the rule of the round before the new
// one IN THE LIST (update_participant_season_info), races before a round are counted through the list (calc_number_of_races_to_bracket), so are the wins of a round. So with a Round of 8 the regular season was decided on points only.
// The rounds are put in the order they are raced: in the save before the game reads it (with the round every driver has reached), and in a new championship before it starts. The game's own seasons are in order: nothing happens there.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MGI;
using MGI.GameState;
using UnityEngine;
using UnityEngine.UI;

namespace H5PitRoad
{
	internal static class PlayoffRounds
	{
		private const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

		public static void Install(Harmony h)
		{
			MethodInfo load = AccessTools.Method(typeof(ChampionshipStateProvider), "init_custom_season_list"); ConstructorInfo[] c = typeof(SeasonProgress).GetConstructors(F);
			if (load == null || c.Length != 1 || c[0].GetParameters().Length < 1 || c[0].GetParameters()[0].ParameterType != typeof(ISeasonInfo) || AccessTools.Field(typeof(CustomSeasonInfo), "_seasonBracketList") == null)
			{ Entrypoint.Log("playoff rounds: championships not as expected - left as they are"); return; }
			h.Patch(load, new HarmonyMethod(typeof(PlayoffRounds), "BeforeLoad"));
			h.Patch(c[0], new HarmonyMethod(typeof(PlayoffRounds), "BeforeSeason"));
			MethodInfo header = AccessTools.Method(typeof(MGIResultsChaseHeaderView), "OnEnable"); f_logo = AccessTools.Field(typeof(MGIResultsChaseHeaderView), "m_chase_logo"); f_root = AccessTools.Field(typeof(MGIResultsChaseHeaderView), "m_root");
			if (header == null || f_logo == null || f_root == null) Entrypoint.Log("playoff rounds: the logo on the results screen is not as expected - left as it is");
			else h.Patch(header, new HarmonyMethod(typeof(PlayoffRounds), "BeforeHeader"), new HarmonyMethod(typeof(PlayoffRounds), "AfterHeader"));
		}

		// ---- the logo of a round (2026-12-29, tester's photo: a white box on the results screen). The builder copies it from the game's own rounds, but the save has no place for it: after a restart it is gone and the game draws an empty white picture.
		// It comes back from the game's own seasons of that series: the round with the same name (that is saved), else the one with as many drivers.
		private static FieldInfo f_logo, f_root; private static string s_logos;
		private static void Logos(ISeasonInfo info)
		{
			CustomSeasonInfo c = info as CustomSeasonInfo; if (c == null) return;
			List<ISeasonBracket> need = new List<ISeasonBracket>(); foreach (ISeasonBracket b in c.seasonBracketList) if (b.isChase && b.bracketSprite == null && b is CustomSeasonBracket) need.Add(b); if (need.Count == 0) return;
			ILeagueDataProvider p = LeagueManager.Instance.GetLeagueDataProvider(c.leagueType); if (p == null || p.seasonList == null) return; string told = "";
			foreach (ISeasonBracket b in need)
			{
				Sprite name = null, size = null; ISeasonList all = p.seasonList;
				for (int i = 0; i < all.Count && name == null; i++)
				{
					ISeasonInfo s = all[i]; if (s == null || s is CustomSeasonInfo || s.seasonBracketList == null) continue;
					foreach (ISeasonBracket t in s.seasonBracketList)
					{
						if (t == null || !t.isChase || t.bracketSprite == null) continue;
						if (!string.IsNullOrEmpty(b.bracketName) && t.bracketName == b.bracketName) { name = t.bracketSprite; break; }
						if (size == null && t.numChaseDrivers == b.numChaseDrivers) size = t.bracketSprite;
					}
				}
				Sprite logo = name != null ? name : size; if (logo != null) ((CustomSeasonBracket)b).bracketSprite = logo;
				told += (told == "" ? "" : ", ") + b.bracketName + " " + (logo == null ? "none" : logo.name);
			}
			if (told != s_logos) { s_logos = told; Entrypoint.Log("playoff rounds: logos of '" + c.seasonName + "' put back: " + told); }
		}
		private static void BeforeHeader()
		{
			try { ISeasonProgress sp = GSProxy.gameState == null ? null : GSProxy.gameState.GetSeasonProgress(); if (sp != null) Logos(sp.GetSeasonInfo()); }
			catch (Exception ex) { Entrypoint.Log("playoff rounds: logos not put back: " + ex.Message); }
		}
		private static void AfterHeader(object __instance)		// still no logo: nothing instead of a white box
		{
			try { Image i = f_logo.GetValue(__instance) as Image; GameObject g = f_root.GetValue(__instance) as GameObject; if (i != null && g != null && g.activeSelf && i.sprite == null) g.SetActive(false); }
			catch (Exception ex) { Entrypoint.Log("playoff rounds: results logo: " + ex.Message); }
		}

		private static object Get(object o, string f) { FieldInfo i = o == null ? null : o.GetType().GetField(f, F); if (i == null) throw new MissingFieldException(o == null ? "null" : o.GetType().Name, f); return i.GetValue(o); }
		private static void Set(object o, string f, object v) { FieldInfo i = o.GetType().GetField(f, F); if (i == null) throw new MissingFieldException(o.GetType().Name, f); i.SetValue(o, v); }

		private static int[] Find(IList events, bool[] playoff, string name)
		{
			int[] of = new int[events.Count]; for (int i = 0; i < of.Length; i++) of[i] = (int)Get(events[i], "seasonBracketIdx");
			string why; int[] order = RoundOrder.Order(of, playoff, out why);
			if (why != null) Entrypoint.Log("playoff rounds: '" + name + "' left as it is: " + why);
			return order;
		}
		private static void Turn(IList events, IList rounds, int[] order)
		{
			int[] w = RoundOrder.Where(order); object[] old = new object[rounds.Count]; rounds.CopyTo(old, 0);
			for (int i = 0; i < old.Length; i++) rounds[i] = old[order[i]];
			for (int i = 0; i < events.Count; i++) { object e = events[i]; Set(e, "seasonBracketIdx", RoundOrder.At(w, (int)Get(e, "seasonBracketIdx"))); events[i] = e; }		// in the save a race is a struct: put it back
		}
		private static string Text(int[] order) { string t = ""; foreach (int i in order) t += (t.Length > 0 ? "," : "") + i; return t; }

		private static readonly List<string> s_leave = new List<string>(); private static bool s_all;		// not converted in the save: then not later either, the drivers' rounds would not fit
		// the save, before the game makes its championships out of it
		private static void BeforeLoad(object __instance)
		{
			try
			{
				s_leave.Clear(); s_all = false; object save = Get(__instance, "m_save"); if (save == null) return;
				IList seasons = Get(save, "customSeasons") as IList, running = Get(save, "championshipSeasons") as IList; if (seasons == null) return;
				for (int s = 0; s < seasons.Count; s++)
				{
					string name = "?";
					try
					{
						object node = seasons[s]; name = (string)Get(node, "seasonName"); object id = Get(node, "seasonId"); IList ev = Get(node, "seasonEvents") as IList, br = Get(node, "seasonBrackets") as IList; if (ev == null || br == null) continue;
						bool[] po = new bool[br.Count]; for (int i = 0; i < po.Length; i++) po[i] = (bool)Get(br[i], "isChase");
						int[] order = Find(ev, po, name); if (order == null) continue;
						int[] w = RoundOrder.Where(order); IList[] reached = new IList[running == null ? 0 : running.Count]; int n = 0;
						for (int i = 0; i < reached.Length; i++)		// read everything first: the championship and its drivers are changed together or not at all
						{
							object data = Get(running[i], "saveData"); if (data == null || !Equals(Get(data, "season_id"), id)) continue;
							object p = Get(data, "seasonprogress_data"); if (p != null) reached[i] = Get(p, "seasonInfoFurthestBrackReached") as IList;
						}
						int[][] to = new int[reached.Length][];		// worked out before anything is written
						for (int k = 0; k < to.Length; k++) if (reached[k] != null) { IList l = reached[k]; if (l.IsReadOnly) throw new InvalidOperationException("rounds reached are read-only"); to[k] = new int[l.Count]; for (int i = 0; i < l.Count; i++) to[k][i] = RoundOrder.At(w, (int)l[i]); }
						Turn(ev, br, order);
						for (int k = 0; k < to.Length; k++) if (to[k] != null) { n++; for (int i = 0; i < to[k].Length; i++) reached[k][i] = to[k][i]; }
						Entrypoint.Log("playoff rounds: saved championship '" + name + "' put in the order raced (" + Text(order) + "), " + n + " running");
					}
					catch (Exception ex) { s_leave.Add(name ?? ""); Entrypoint.Log("playoff rounds: saved championship '" + name + "' left as it is: " + ex); }
				}
			}
			catch (Exception ex) { s_all = true; Entrypoint.Log("playoff rounds: save not read: " + ex); }
		}

		// a new championship, or one changed in the builder since the save was read
		private static void BeforeSeason(ISeasonInfo __0)
		{
			try { Logos(__0); } catch (Exception ex) { Entrypoint.Log("playoff rounds: logos later: " + ex.Message); }
			try
			{
				CustomSeasonInfo c = __0 as CustomSeasonInfo; if (c == null || s_all || s_leave.Contains(c.seasonName ?? "")) return;
				IList ev = c.seasonEventList, br = Get(c, "_seasonBracketList") as IList; if (ev == null || br == null) return;
				bool[] po = new bool[br.Count]; for (int i = 0; i < po.Length; i++) po[i] = ((ISeasonBracket)br[i]).isChase;
				int[] order = Find(ev, po, c.seasonName); if (order == null) return;
				Turn(ev, br, order); Entrypoint.Log("playoff rounds: championship '" + c.seasonName + "' put in the order raced (" + Text(order) + ")");
			}
			catch (Exception ex) { Entrypoint.Log("playoff rounds: championship left as it is: " + ex); }
		}
	}
}
