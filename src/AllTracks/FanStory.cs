// The fan vote as one of the game's own pre-race stories (2026-12-29, tester): the first box of "Prerace Update" in the intro, with the camera on the car.
// The game (MGI.RaceStoryManager) picks three stories when the track is loaded, gives each a car when the race's menu opens (ApplyStories) and shows the first three that have one. Ours is put in front of them before that,
// with its car already set, so the game leaves it alone and picks other cars for the others.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MGI;

namespace H5AllTracks
{
	internal static class FanStory
	{
		internal static bool Told;                                                              // the game has asked for the words: the box was on the screen

		private sealed class Group : IRaceStoryCategory
		{
			public string GetName() { return "Fan Vote"; }
			public int GetChance() { return 0; }
			public bool HasFlag(RaceStoryCategoryFlags f) { return false; }
			public int GetMaximumInstances() { return 1; }
			public RaceStoryApplyTime GetApplyTime() { return RaceStoryApplyTime.BEFORE_RACE; }
			public IList<IRaceStoryDefinition> GetStoryDefs() { return new List<IRaceStoryDefinition>(); }
		}
		private sealed class Story : IRaceStoryDefinition
		{
			private static readonly Group s_group = new Group(); internal string title, text; internal bool quiet;
			public string GetTitle() { return title; }
			public int GetChance() { return 0; }
			public string GetDesc() { if (!Told && !quiet) { Told = true; Entrypoint.Log("fan vote: story on the screen"); } return text; }
			public RaceStoryEffect GetEffect() { return RaceStoryEffect.NONE; }
			public float GetParam() { return 0f; }
			public IRaceStoryCategory GetCategory() { return s_group; }
		}

		private static FieldInfo s_stories, s_active, s_car; private static int s_pick;
		private static bool Lists(out List<RaceStory> stories, out List<RaceStory> active)
		{
			stories = active = null; if (!RaceStoryManager.isInstantiated) return false;
			if (s_car == null) { s_stories = AccessTools.Field(typeof(RaceStoryManager), "m_stories"); s_active = AccessTools.Field(typeof(RaceStoryManager), "m_active_stories"); s_car = AccessTools.Field(typeof(RaceStory), "m_car_idx"); }
			RaceStoryManager m = RaceStoryManager.Instance; stories = s_stories.GetValue(m) as List<RaceStory>; active = s_active.GetValue(m) as List<RaceStory>;
			return stories != null && active != null;
		}

		internal static void New() { Told = false; s_pick = FanVote.Pick(3); }

		// "starts at the back" takes the car's qualifying time away: before the field is picked it would throw a car out that nobody hears about, and the grid of the second load is fixed
		// noPole: "claims the fastest qualify time" is wrong in a Duel (the first of Duel 2 was second) and when the places were drawn
		internal static void NoPenalty(bool noPole = false)
		{
			List<RaceStory> stories, active; if (!Lists(out stories, out active)) return;
			if (noPole && stories.RemoveAll(x => !x.IsActive() && x.GetDef().GetEffect() == RaceStoryEffect.POLE_POSITION) > 0) Entrypoint.Log("duels: the pole winner story left out");
			int n = stories.RemoveAll(x => !x.IsActive() && x.GetDef().GetEffect() == RaceStoryEffect.START_AT_BACK); if (n > 0) Entrypoint.Log("fan vote: " + n + " story with a start at the back left out");
		}

		// The intro always shows three boxes and only writes into those that have a story: the others show car 0 and "This is a Title". Without the starts at the back there are hardly any stories left
		// (the rest of the game's belongs to the practice), so after the game has given out its own the free boxes get what is known: who starts first, second ... (2026-12-30, tester: a story put in can break the others)
		internal const int BOXES = 3;
		// inOrder: the second load starts in the order of the car list, also when nobody has a time
		internal static void Fill(bool inOrder)
		{
			List<RaceStory> stories, active; if (!Lists(out stories, out active)) return;
			int had = active.Count, cars = CarList.GetGlobal().GetRacingCarCount(); string log = "";
			for (int place = 1; place <= BOXES + 3 && place <= cars && active.Count < BOXES; place++)
			{
				int car = inOrder ? place - 1 : RaceStoryUtil.FindCarByQualifyPos(place); if (car < 0) break;            // no grid known
				if (!RaceStoryUtil.AnyActiveStoryHasTarget(car)) log += Add(active, car, Words(place, CarList.GetGlobal()[car].IsPlayerCar()));
			}
			while (active.Count < BOXES)
			{
				int car = RaceStoryUtil.GetRandomFreshNonplayerCar(); if (car < 0) break;
				log += Add(active, car, Words(0, false));
			}
			if (active.Count > had) Entrypoint.Log("pre-race stories: " + had + " there, " + (active.Count - had) + " added:" + log);
			if (active.Count < BOXES) Entrypoint.Log("pre-race stories: only " + active.Count + " of " + BOXES + " boxes have one");
		}
		private static Story Words(int place, bool player)
		{
			Story s = new Story { quiet = true };
			if (place <= 0) { s.title = "One to Watch!"; s.text = "Keep an eye on [NAME] today."; }
			else if (place == 1) { s.title = "Starting First!"; s.text = player ? "You lead the field to the green." : "[NAME] leads the field to the green."; }
			else { s.title = place == 2 ? "Front Row!" : "Up Front!"; s.text = (player ? "You start " : "[NAME] starts ") + place + Th(place) + "."; }
			return s;
		}
		private static string Add(List<RaceStory> active, int car, Story s) { RaceStory r = new RaceStory(s); s_car.SetValue(r, car); active.Add(r); return " car " + car + " " + s.title; }

		private static bool Ours(RaceStory x) { Story s = x.GetDef() as Story; return s != null && !s.quiet; }
		internal static bool There() { List<RaceStory> stories, active; return !Lists(out stories, out active) || active.Exists(x => Ours(x)); }
		// any other words for one car (Duels.cs), in front of what is there
		internal static void Tell(int car, string title, string text)
		{
			List<RaceStory> stories, active; if (car < 0 || !Lists(out stories, out active)) return;
			Front(stories, active, car, new Story { title = title, text = text }); Entrypoint.Log("duels: pre-race story for car " + car + ": " + title + " " + text);
		}
		// car: his number in the car list. place: where he starts, 0 = not known
		internal static void Put(int car, bool player, bool qualified, int place)
		{
			List<RaceStory> stories, active; if (car < 0 || !Lists(out stories, out active)) { Entrypoint.Log("fan vote: no story (car " + car + ")"); return; }
			if (active.Exists(x => Ours(x))) return;                                  // the menu once more
			string from = place > 0 ? " " + place + Th(place) : "";
			Story s = new Story();
			if (player) { s.title = "You won the Fan Vote!"; s.text = from == "" ? "The fans want you in this race." : "The fans want you in this race. You start" + from + "."; }
			else
			{
				s.title = s_pick == 0 ? "Fan Vote Winner!" : s_pick == 1 ? "The fans have spoken!" : "Voted in by the fans!";
				s.text = !qualified ? "[NAME] takes the last spot in the field." : s_pick == 1 ? "[NAME] missed the cut, but the Fan Vote puts them in the race." : "[NAME] didn't qualify, but gets the last spot." + (from == "" ? "" : " Starts" + from + ".");
			}
			int waiting = Front(stories, active, car, s);
			Entrypoint.Log("fan vote: pre-race story for car " + car + ": " + s.title + " " + s.text.Replace("[NAME]", FanVote.Name) + " (" + waiting + " others to come, " + (active.Count - 1) + " there)");
		}
		private static int Front(List<RaceStory> stories, List<RaceStory> active, int car, Story s)
		{
			active.RemoveAll(x => ((IRaceStory)x).GetTargetCar() == car); while (active.Count > 2) active.RemoveAt(active.Count - 1);
			int free = 2 - active.Count, waiting = 0;                                             // three boxes: a story too many would act without being told
			for (int i = 0; i < stories.Count; i++) if (!stories[i].IsActive() && stories[i].GetDef().GetCategory().GetApplyTime() == RaceStoryApplyTime.BEFORE_RACE && ++waiting > free) stories.RemoveAt(i--);
			RaceStory r = new RaceStory(s); s_car.SetValue(r, car); active.Insert(0, r);
			return Math.Min(waiting, free);
		}
		internal static string Th(int n) { int t = n % 100; return t >= 11 && t <= 13 ? "th" : n % 10 == 1 ? "st" : n % 10 == 2 ? "nd" : n % 10 == 3 ? "rd" : "th"; }
	}
}
