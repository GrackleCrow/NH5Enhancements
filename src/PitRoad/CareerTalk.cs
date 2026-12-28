// NH5 Enhancements - setting AI Retaliation in the career (1.5-test76, 2026-12-26). Tester: "the career mode has a friends-to-rivals system, and a social media system to either cool people down
// or make them madder, see how this can be integrated into it", then: "Have it be based off the score the driver has, and the level of friend/annoyed determine what and what type of message they
// send, drivers that you owe a payback at the end of the race will automatically send a mean message, and the level (friend to rival) will determine a preset number they are on at the
// beginning of a race".
// How the game does it: a book with -140..140 per driver (RelationManager, 100 = friend, -100 = rival). At the end of a race one verdict per driver (NotifyIncidentOccurred), with the results
// the book is changed by it (ReportIncidents), then the social media feed asks for the messages once (CheckForTweets). A kind answer gives +25, a rude one -20 / -40.
// This part: 1. the verdict comes from this race; 2. with the results the game's score of every driver who raced becomes the score he has with the mod (the career is changed, through the game's own
// function AdjustScore); 3. the drivers' messages are chosen by their level, with the game's own texts; 4. the next race begins from the game's score, so your answers count (AiAnger.Seed).
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MGI;
using MGI.Game;
using MGI.GameState;
using UnityEngine;

namespace H5PitRoad
{
	internal static class CareerTalk
	{
		private const int MOST = 4;                                                   // messages in one feed, those who still owe you a payback come on top
		private sealed class Racer { public PersonaId id; public string name; public int now; public bool owed; public PhysType.AIIncidentType what; public CareerTexts.Why bad, good; }
		private static readonly List<Racer> s_race = new List<Racer>(), s_send = new List<Racer>();
		private static bool s_works, s_fresh;
		private static FieldInfo s_tweets; private static MethodInfo s_clean, s_can;

		internal static void Install(Harmony h)
		{
			s_tweets = AccessTools.Field(typeof(TweetManager), "m_tweets");
			s_clean = AccessTools.Method(typeof(TweetManager), "clean_up_message"); s_can = AccessTools.Method(typeof(TweetManager), "is_message_triggered");
			MethodInfo report = AccessTools.Method(typeof(RelationManager), "ReportIncidents"), feed = AccessTools.Method(typeof(TweetManager), "CheckForTweets");
			if (s_tweets == null || s_clean == null || s_can == null || report == null || feed == null) throw new MissingMethodException("the career's messages");
			HarmonyMethod before = new HarmonyMethod(typeof(CareerTalk), "Before"), after = new HarmonyMethod(typeof(CareerTalk), "After");
			h.Patch(Find("ICareerProgress.ImproveRelationship"), before, after);
			h.Patch(Find("ICareerProgress.WorsenRelationship"), before, after);
			h.Patch(Find("IParticipantAngerCoordinator.NotifyIncidentOccurred"), new HarmonyMethod(typeof(CareerTalk), "Verdict"));
			h.Patch(feed, null, new HarmonyMethod(typeof(CareerTalk), "Feed"));
			h.Patch(report, null, new HarmonyMethod(typeof(CareerTalk), "Results"));
			h.Patch(AccessTools.Method(typeof(MGIGameMaster), "SimulateRestOfRace"), new HarmonyMethod(typeof(CareerTalk), "Out"));
			h.Patch(Find("IParticipantAngerCoordinator.IsParticipantStartingThisRaceMad"), null, new HarmonyMethod(typeof(CareerTalk), "Mad"));
			s_works = true;
		}

		private static MethodInfo Find(string name)
		{
			MethodInfo m = AccessTools.Method(typeof(CareerProgress), "MGI.GameState." + name);
			if (m == null) throw new MissingMethodException("CareerProgress", name);
			return m;
		}

		// the game's own book is where the opinions are kept. Not with rivals switched off in the game's options: then it never changes
		internal static bool Book
		{
			get { try { return s_works && GSProxy.playerState != null && GSProxy.playerState.GetSettingsData().disablerivals.ToString() != "ON"; } catch (Exception) { return false; } }
		}

		// a race begins
		internal static void New() { s_race.Clear(); s_send.Clear(); s_fresh = false; }

		// the level decides the number he begins a race with (the words are RivalTags.Word)
		internal static float Preset(float score) { return score <= -80f ? -80f : score <= -40f ? -60f : score <= -10f ? -25f : score < 10f ? 0f : score < 80f ? 40f : 80f; }

		// ---- your answers: only for the log, the game's book already has them
		private static int Score(CareerProgress c, PersonaId who) { RelationDisplay d = ((ICareerProgress)c).GetCurrentRelation(who); return d == null ? 0 : d.score; }
		private static void Before(CareerProgress __instance, PersonaId racer, out int __state)
		{
			__state = int.MinValue;
			try { __state = Score(__instance, racer); } catch (Exception ex) { Say("answer not seen: " + ex.Message); }
		}
		private static void After(CareerProgress __instance, PersonaId racer, int __state)
		{
			if (__state == int.MinValue) return;
			try { int now = Score(__instance, racer); Say("your answer to " + racer + ": " + __state + " -> " + now + " " + RivalTags.Word(now) + ", begins the next race at " + Preset(now)); }
			catch (Exception ex) { Say("answer not seen: " + ex.Message); }
		}

		// ---- the end of the race, once per driver
		private static void Verdict(ParticipantId p, ref PhysType.AIIncidentType t)
		{
			try
			{
				string name; int car, from, low, now; bool owed; PersonaId id;
				if (GSProxy.GetCurrentGameMode() != GSProxy.GameMode.CAREER || !Book || !AiAnger.Race(p, out id, out name, out car, out from, out low, out now, out owed)) return;
				PhysType.AIIncidentType mine = owed ? PhysType.AIIncidentType.Severe : Judge(from, low, now);
				if (mine != PhysType.AIIncidentType.None || t != PhysType.AIIncidentType.None)
					Say("after the race, " + name + ": " + now + " " + RivalTags.Word(now) + (owed ? ", still owes you a payback" : "") + " (from " + from + ", lowest " + low + "): " + mine + ", the game's own: " + t);
				t = mine;
				for (int i = s_race.Count - 1; i >= 0; i--) if (s_race[i].id == id) s_race.RemoveAt(i);
				s_race.Add(new Racer { id = id, name = name, now = now, owed = owed, what = mine, bad = CareerTexts.Worst(car), good = CareerTexts.Best(car) });
			}
			catch (Exception ex) { Say("no verdict: " + ex.Message); }
		}

		// you are out of the race: the game works out the rest itself and gives no verdicts at all
		private static void Out()
		{
			try
			{
				CarList l = CarList.GetGlobal();
				if (GSProxy.GetCurrentGameMode() != GSProxy.GameMode.CAREER || !Book || l == null || PhysDLL.GetRaceMode() != PhysType.RaceMode.RM_RACE) return;
				IParticipantAngerCoordinator a = GSProxy.gameState.GetParticipantAngerCoordinator();
				string name; int car, from, low, now; bool owed; PersonaId id;
				for (int i = 0; a != null && i < l.Count(); i++)
					if (l[i] != null && AiAnger.Race(l[i].passport.participant_id, out id, out name, out car, out from, out low, out now, out owed)) a.NotifyIncidentOccurred(l[i].passport.participant_id, PhysType.AIIncidentType.None);
			}
			catch (Exception ex) { Say("out of the race, not counted: " + ex.Message); }
		}

		// a rival of the game's book (-100) hunts you from the start: with AI Retaliation he begins with the number of his level instead
		private static void Mad(ref bool __result) { if (H5Horsepower.Horsepower.Retaliation > 0 && Book) __result = false; }

		private static PhysType.AIIncidentType Judge(int from, int low, int now)
		{
			int lost = from - low;
			if (lost >= 60) return PhysType.AIIncidentType.Severe;
			if (lost >= 30) return PhysType.AIIncidentType.Moderate;
			if (lost >= 12) return PhysType.AIIncidentType.Mild;
			return now - from >= 15 ? PhysType.AIIncidentType.PleasantInteraction : PhysType.AIIncidentType.None;
		}

		// ---- the results go into the career: the game's score becomes his
		private static void Results(RelationManager __instance)
		{
			if (s_race.Count == 0) return;
			try
			{
				int n = 0;
				foreach (Racer r in s_race)
				{
					int by = r.now - __instance.GetRelationshipScore(r.id);
					if (by != 0) { __instance.AdjustScore(r.id, by); n++; }
				}
				Choose();
				Say("results: the game's score of " + n + " drivers is now theirs from this race; " + s_send.Count + " will write to you");
			}
			catch (Exception ex) { Say("results not taken over: " + ex); }
			s_race.Clear();
		}

		private static void Choose()
		{
			s_send.Clear(); s_fresh = true;
			List<Racer> some = new List<Racer>();
			foreach (Racer r in s_race)
				if (r.owed) s_send.Add(r); else if (UnityEngine.Random.value < Chance(r)) some.Insert(UnityEngine.Random.Range(0, some.Count + 1), r);
			for (int i = 0; i < some.Count && i < MOST; i++) s_send.Add(some[i]);
		}

		// how likely he writes: the further from neutral the more
		private static float Chance(Racer r)
		{
			bool hit = r.what >= PhysType.AIIncidentType.Mild;
			switch (RivalTags.Word(r.now))
			{
				case "Rival": return 1f;
				case "Angry": return hit ? 0.6f : 0.25f;
				case "Annoyed": return hit || r.bad == CareerTexts.Why.Even ? 0.3f : 0f;
				case "Friendly": return hit ? 0.3f : 0.2f;
				case "Friend": return 0.6f;
				default: return hit ? 0.2f : r.good != CareerTexts.Why.None ? 0.15f : 0.05f;
			}
		}

		// which of the game's texts, the best one first
		private static string[] Texts(Racer r, out bool mean)
		{
			bool hit = r.what >= PhysType.AIIncidentType.Mild, hard = r.what >= PhysType.AIIncidentType.Moderate;
			mean = r.owed || hit;
			if (r.owed) return new string[] { "Dirty1 Rival5 (182)", "Dirty3 (325)" };
			switch (RivalTags.Word(r.now))
			{
				case "Rival":
					if (hit) return new string[] { "Dirty1 Rival3 Win (150)", hard ? "Dirty3 (325)" : "Dirty1 Rival5 (182)" };
					mean = true; return new string[] { "None Rival3 Win", "None Rival3" };
				case "Angry": return hit ? new string[] { "Dirty1 Rival3 Win (150)", hard ? "Dirty2" : "Dirty1 Rival1" } : new string[] { "Clean Rival4 (282)" };
				case "Annoyed": mean = true; return new string[] { "Dirty1 Rival1" };
				case "Friendly": return hit ? new string[] { "Dirty1 Friend1" } : new string[] { "Clean Friend1 Win (183)", "Clean Friend1 (180)" };
				case "Friend": return hit ? new string[] { "Dirty1 Friend5 (316)" } : new string[] { "Clean Friend1 Win (183)", "Clean Friend5 (181)" };
				default: return hit ? new string[] { hard ? "Dirty2" : "Dirty1 Rival1" } : new string[] { "None Neutral Win" };
			}
		}

		// ---- the feed: the game's choice of drivers after an incident is replaced by ours, everything else in it stays
		private static void Feed(TweetManager __instance, List<TweetDisplayInfo> __result)
		{
			if (!s_fresh || __result == null) return;
			s_fresh = false;
			try
			{
				ICareerProgress c = GSProxy.gameState.GetCareerProgress(); LeagueType league = c.GetLeagueTypeForPreviousEvent();
				List<ITweetInfo> all = (List<ITweetInfo>)s_tweets.GetValue(__instance);
				string track = null, handle = null, you = null;
				try { track = Track(__instance); IPersona p = ((CareerPersonaList)GSProxy.gameState.GetGameDataProvider().personaList).GetPlayerPersona(); handle = p.twitterHandle; you = p.driverName; }
				catch (Exception ex) { Say("only the game's own texts: " + ex.Message); }
				List<TweetDisplayInfo> ours = new List<TweetDisplayInfo>(); List<string> used = new List<string>();
				foreach (Racer r in s_send)
				{
					TweetDisplayInfo t = null; bool mean;
					string[] texts = Texts(r, out mean); bool fits;
					// 1.6-test2: mostly our own words about what happened in this race (CareerTexts), sometimes the game's
					string own = !string.IsNullOrEmpty(handle) && !string.IsNullOrEmpty(you) && UnityEngine.Random.value < OWN ? CareerTexts.Write(r.bad, r.good, r.now, r.owed, r.what >= PhysType.AIIncidentType.Mild, out fits) : Nothing(out fits);
					if (own != null) { t = Write(all, texts, league, r, fits, Fill(own, track, handle, you)); if (t != null) mean = fits; }
					if (t == null) foreach (string text in texts) { t = Write(__instance, all, "Incident - Any - " + text, league, r, mean, used); if (t != null) break; }
					if (t == null) { if (r.owed || r.now <= -80) Say("no message from " + r.name); continue; }
					ours.Add(t); Say("message from " + r.name + " (" + r.now + " " + RivalTags.Word(r.now) + (r.owed ? ", owes you" : "") + "): " + t.message);
				}
				for (int i = __result.Count - 1; i >= 0; i--)
				{
					bool twice = __result[i].type == ConditionalMessageType.INCIDENT;
					foreach (TweetDisplayInfo t in ours) if (__result[i].persona == t.persona) twice = true;       // one message per driver
					if (twice) __result.RemoveAt(i);
				}
				__result.AddRange(ours);
			}
			catch (Exception ex) { Say("messages not written: " + ex); }
			s_send.Clear(); CareerTexts.Save();
		}

		private const float OWN = 0.75f;
		private static string Nothing(out bool mean) { mean = false; return null; }

		// our own words. The number and series of one of the game's texts go with it: the feed asks for them
		private static TweetDisplayInfo Write(List<ITweetInfo> all, string[] like, LeagueType league, Racer r, bool mean, string words)
		{
			foreach (string name in like) foreach (ITweetInfo info in all)
			{
				UnityEngine.Object o = info as UnityEngine.Object;
				if (o != null && o.name == "Incident - Any - " + name) return new TweetDisplayInfo(info.id, ConditionalMessageType.INCIDENT, r.id, words, 0, mean, info.league);
			}
			return null;
		}

		private static string Track(TweetManager m)
		{
			object d = AccessTools.Field(typeof(TweetManager), "m_data").GetValue(m);
			string t = d == null ? null : AccessTools.Field(d.GetType(), "lastTrack").GetValue(d) as string;
			return string.IsNullOrEmpty(t) ? "the track" : t;
		}

		// the same as the game does with its texts (TweetManager.clean_up_message)
		private static string Fill(string words, string track, string handle, string you)
		{
			return words.Replace("@Player_1", "\u0001").Replace("Player_1", you).Replace("TRACK", track).Replace("\u0001", "<color=#0d84cfff>" + handle + "</color>");
		}

		private static TweetDisplayInfo Write(TweetManager m, List<ITweetInfo> all, string name, LeagueType league, Racer r, bool mean, List<string> used)
		{
			foreach (ITweetInfo info in all)
			{
				UnityEngine.Object o = info as UnityEngine.Object;
				if (o == null || o.name != name) continue;
				if (name.Contains("Win") && !(bool)s_can.Invoke(m, new object[] { info, league })) return null;              // only after you won
				int n = info.messageArraySize;
				if (n <= 0) return null;
				int k = UnityEngine.Random.Range(0, n);
				for (int i = 0; i < n && used.Contains(name + k); i++) k = (k + 1) % n;                                         // not the same words twice
				used.Add(name + k);
				return new TweetDisplayInfo(info.id, ConditionalMessageType.INCIDENT, r.id, (string)s_clean.Invoke(m, new object[] { info.id, k }), k, mean, info.league);
			}
			return null;
		}

		private static void Say(string what) { Entrypoint.Log("career: " + what); }
	}
}
