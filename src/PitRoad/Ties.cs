// NH5 Enhancements - part of AI Retaliation (2026-12-27, tester).
// Teams: the game's own career team lists (TeamInfo, every stock driver of 2020 and 2022 and of all series is in one), in a career also the team you drive for. Make: the model of the car. The added
// series have no team there: theirs are in TeamLists.bin (text: driver|team, +car|team for the cars he drove for somebody else). Who has no line has only the make. The team counts instead of the make, not on top of it.
//   you:      a teammate begins at +30 and goes back there with time, the same make at +10; what you do for them counts more, a bump less
//   AI cars:  they get angry with each other more slowly, choose each other less for a hard move, and think twice before a desperate one
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using MGI;
using MGI.CarManager;
using MGI.GameState;
using UnityEngine;

namespace H5PitRoad
{
	internal static class Ties
	{
		internal const int NONE = 0, MAKE = 1, TEAM = 2;
		private const int N = 64;
		private static readonly float[] Start = { 0f, 10f, 30f }, Kinder = { 1f, 1.15f, 1.5f }, Milder = { 1f, 0.85f, 0.6f }, Spares = { 1f, 0.8f, 0.35f }, Loyal = { 0f, 0.15f, 0.6f };
		private static readonly byte[,] s_tie = new byte[N, N];

		internal static int Of(int a, int b) { return a >= 0 && b >= 0 && a < N && b < N ? s_tie[a, b] : NONE; }
		internal static float Begins(int a, int you) { return Start[Of(a, you)]; }             // points
		internal static float Thanks(int a, int you) { return Kinder[Of(a, you)]; }            // x what a favour does
		internal static float Anger(int a, int with) { return Milder[Of(a, with)]; }           // x what a hit does
		internal static float Target(int a, int on) { return Spares[Of(a, on)]; }              // x how likely he is picked for a hard move
		internal static float Bond(int a, int on) { return Loyal[Of(a, on)]; }                 // on the scale of AiAnger.Friend
		internal static void Clear() { Array.Clear(s_tie, 0, s_tie.Length); }

		// once per race, when all cars are there
		internal static void Read(CarList l, int you)
		{
			Clear(); if (you >= N || you >= l.Count()) you = -1;
			try
			{
				Dictionary<string, List<string>> of = Teams(); int n = Math.Min(N, l.Count());
				string[] make = new string[N]; List<string>[] team = new List<string>[N]; int cars = 0, known = 0;
				List<string> mine = new List<string>(); if (you >= 0 && l[you] != null) Mine(of, l[you], mine);      // first: it can put somebody into your team
				for (int i = 0; i < n; i++)
				{
					CarEntry e = l[i]; if (e == null || e.car_type == PhysType.CarType.PACE_CAR) continue;
					cars++; make[i] = MakeOf(e); team[i] = new List<string>();
					if (i == you) team[i] = mine; else Driven(of, e, team[i]);
					if (team[i].Count > 0) known++;
				}
				for (int i = 0; i < n; i++) for (int j = i + 1; j < n; j++)
				{
					if (team[i] == null || team[j] == null) continue;
					byte t = team[i].Exists(delegate(string x) { return team[j].Contains(x); }) ? (byte)TEAM : make[i] != null && make[i] == make[j] ? (byte)MAKE : (byte)NONE;
					s_tie[i, j] = s_tie[j, i] = t;
				}
				string mates = "", same = "";
				for (int i = 0; i < n && you >= 0; i++) if (Of(i, you) == TEAM) mates += (mates == "" ? "" : ", ") + "car " + i + " " + l[i].driver_name; else if (Of(i, you) == MAKE) same += " " + i;
				Say(cars + " cars, " + known + " with a team; you: " + (you < 0 || team[you] == null || team[you].Count == 0 ? "no team" : string.Join(" / ", team[you].ToArray())) + ", " + (you < 0 || make[you] == null ? "make not known" : make[you]) + "; teammates: " + (mates == "" ? "none" : mates) + "; same make:" + (same == "" ? " none" : same));
			}
			catch (Exception ex) { Clear(); Say("not read, nobody gets a bonus: " + ex); }
		}

		// persona id -> his teams
		private static Dictionary<string, List<string>> Teams()
		{
			Dictionary<string, List<string>> of = new Dictionary<string, List<string>>();
			foreach (UnityEngine.Object o in Resources.FindObjectsOfTypeAll(typeof(TeamInfo)))
			{
				ITeamInfo t = o as ITeamInfo; if (t == null) continue;
				List<Persona> m = t.members; if (m == null) continue;
				foreach (Persona p in m)
				{
					if (p == null || p.id == null) continue;
					string who = p.id.ToString(), name = t.league + " " + t.teamName; List<string> l;
					if (!of.TryGetValue(who, out l)) of[who] = l = new List<string>();
					if (!l.Contains(name)) l.Add(name);
				}
			}
			foreach (KeyValuePair<string, string> k in Lists()) if (k.Key[0] != '+' && !of.ContainsKey(k.Key)) of[k.Key] = new List<string> { k.Value };
			return of;
		}

		// the added series: driver or +car -> team, with the series before it, so that Hendrick of 2012 is not Hendrick of 2026
		private static Dictionary<string, string> s_lists;
		private static Dictionary<string, string> Lists()
		{
			if (s_lists != null) return s_lists;
			Dictionary<string, string> d = new Dictionary<string, string>(); string series = "";
			try
			{
				using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("TeamLists.bin")) using (StreamReader r = new StreamReader(s))
				{
					string line;
					while ((line = r.ReadLine()) != null)
					{
						line = line.Trim(); if (line.StartsWith("# ")) { series = line.Substring(2); continue; }
						int at = line.IndexOf('|'); if (at > 0) d[line.Substring(0, at)] = series + " " + line.Substring(at + 1);
					}
				}
			}
			catch (Exception ex) { Say("lists of the added series not read: " + ex.Message); }
			return s_lists = d;
		}
		// the team whose car it is, else the team of the driver
		private static void Driven(Dictionary<string, List<string>> of, CarEntry e, List<string> to)
		{
			string t; if (e.passport.appearance_id != null && Lists().TryGetValue("+" + e.passport.appearance_id, out t)) { if (!to.Contains(t)) to.Add(t); return; }
			Join(of, e.passport.persona_id, to);
		}
		private static void Join(Dictionary<string, List<string>> of, PersonaId who, List<string> to)
		{
			List<string> l; if (who == null || !of.TryGetValue(who.ToString(), out l)) return;
			foreach (string t in l) if (!to.Contains(t)) to.Add(t);
		}

		// you: the team of the career, else the one whose car you drive
		private static void Mine(Dictionary<string, List<string>> of, CarEntry e, List<string> to)
		{
			if (GSProxy.GetCurrentGameMode() == GSProxy.GameMode.CAREER && GSProxy.gameState != null)
			{
				ICareerProgress c = GSProxy.gameState.GetCareerProgress(); ICarAppearance a = CarAppearanceManager.GetCarAppearance(e.passport.appearance_id);
				ICareerPlayerState s = c == null ? null : c.GetCareerPlayerState();
				ITeamDisplay t = s == null || a == null ? null : s.GetJoinedTeamByLeague(a.league);
				if (t != null)
				{
					string name = a.league + " " + t.teamName; to.Add(name);
					if (t.members != null) foreach (IPersona p in t.members)                   // with somebody you hired, or without the one you replaced
					{
						if (p == null || p.id == null) continue; List<string> l; string who = p.id.ToString();
						if (!of.TryGetValue(who, out l)) of[who] = l = new List<string>(); if (!l.Contains(name)) l.Add(name);
					}
					return;
				}
			}
			Driven(of, e, to);
			if (to.Count == 0) Join(of, CarAppearanceManager.GetPersonaForCarAppearance(e.passport.appearance_id), to);
		}

		private static MethodInfo s_twelve; private static bool s_looked;
		private static string MakeOf(CarEntry e)
		{
			ICarAppearance a = CarAppearanceManager.GetCarAppearance(e.passport.appearance_id);
			if (a == null || (int)a.model < 0 || a.model >= CarModel.MAX) return null;
			if (!s_looked) { s_looked = true; Type t = AccessTools.TypeByName("H5TrackLoader.Cot12"); s_twelve = t == null ? null : AccessTools.Method(t, "RosterMake"); }
			try { string m = s_twelve == null ? null : s_twelve.Invoke(null, new object[] { a.id }) as string; if (!string.IsNullOrEmpty(m)) return m.ToUpperInvariant(); }      // the Dodges of 2012 run as Fords
			catch (Exception) { s_twelve = null; }
			return a.model.ToString();
		}

		private static void Say(string what) { Entrypoint.Log("teams: " + what); }
	}
}
