// NH5 Enhancements - setting AI Retaliation in the career: more messages in the social media feed (1.6-test2, 2026-12-27). Tester: "Could more messages be added to the career mode social media?"
// The game has about 15 lists of texts for this and none of them knows what happened. This remembers per driver what he got angry or happy about in the race (Bad / Good, from AiAnger and AiFavors)
// and writes about the biggest thing: one sentence for what happened + one for how he feels about you now, so there are a few thousand different messages. The game's own texts still come in between.
// @Player_1 = your handle, Player_1 = your name, TRACK = the track, the same words the game replaces in its own texts.
using System;
using System.Collections.Generic;
using System.IO;

namespace H5PitRoad
{
	internal static class CareerTexts
	{
		private const int N = 64;
		internal enum Why { None, Spun, Wall, Line, Held, Rear, Side, Sent, Even, Draft, Push, Restart, LetBy, Door }
		private const int KINDS = 14;
		private static readonly float[,] s_sum = new float[N, KINDS];                    // points this race, per driver and reason
		private static readonly bool[] s_even = new bool[N];                             // he paid you back and got you, and nothing bigger came after it
		private static readonly float[] s_after = new float[N];                          // points he lost since then

		internal static void New() { Array.Clear(s_sum, 0, s_sum.Length); Array.Clear(s_even, 0, N); Array.Clear(s_after, 0, N); }

		// points he lost / got, with the words of the log
		internal static void Bad(int who, float points, string why)
		{
			if (who < 0 || who >= N || !(points > 0f)) return;
			Why w = why == "spun him" || why == "cost him his speed" ? Why.Spun : why == "put him into the wall" || why == "held him against the wall" ? Why.Wall
				: why == "pushed him off his line" || why == "knocked him off his line" ? Why.Line : why == "stuck behind you" ? Why.Held : why == "hit him from behind" ? Why.Rear : why.StartsWith("sent car") ? Why.Sent : Why.Side;
			s_sum[who, (int)w] += points;
			s_after[who] += points; if (s_after[who] >= 12f) s_even[who] = false;
		}
		internal static void Good(int who, float points, string why)
		{
			if (who < 0 || who >= N || !(points > 0f)) return;
			Why w = why.StartsWith("pushed him on") ? Why.Restart : why.StartsWith("you let") ? Why.LetBy : why.StartsWith("you opened") ? Why.Door : why.StartsWith("drafted") ? Why.Draft : Why.Push;
			s_sum[who, (int)w] += points;
		}
		internal static void Even(int who) { if (who >= 0 && who < N) { s_even[who] = true; s_after[who] = 0f; } }

		// the biggest reason, None when it was nothing much
		internal static Why Worst(int who) { return who < 0 || who >= N ? Why.None : s_even[who] ? Why.Even : Most(who, Why.Spun, Why.Sent, 8f); }
		internal static Why Best(int who) { return who < 0 || who >= N ? Why.None : Most(who, Why.Draft, Why.Door, 6f); }
		private static Why Most(int who, Why from, Why to, float least)
		{
			Why w = Why.None;
			for (int k = (int)from; k <= (int)to; k++) if (s_sum[who, k] >= least) { least = s_sum[who, k]; w = (Why)k; }
			return w;
		}

		// ---- what happened
		private static readonly Dictionary<Why, string[]> What = new Dictionary<Why, string[]>
		{
			{ Why.Spun, new string[] {
				"@Player_1 turned me around at TRACK.", "Had a great car at TRACK until @Player_1 spun it out.", "Looking at the replay from TRACK, and yep, that was @Player_1 who wrecked me.",
				"Hey @Player_1, next time just ask for the spot. You don't have to wreck me for it.", "My race at TRACK went sideways the moment @Player_1 showed up in my mirror.", "Thanks to @Player_1 I got a really good look at the infield at TRACK.",
				"I saw TRACK backwards today. Courtesy of @Player_1.", "Our crew worked all week on that car, and @Player_1 wrecked it in one corner." } },
			{ Why.Wall, new string[] {
				"@Player_1 put me in the wall at TRACK.", "My paint is all over the wall at TRACK. Send the repair bill to @Player_1.", "@Player_1 ran me right out of racetrack today.",
				"Hey @Player_1, there was a whole car between you and that wall. Mine.", "If you're looking for the side of my car, it's still on the wall at TRACK. Ask @Player_1 about it.", "Three feet. That's all the room I needed from @Player_1 at TRACK. Got the wall instead.",
				"I hit the wall at TRACK and I had help. Right, @Player_1?", "The wall at TRACK didn't move over, and neither did @Player_1." } },
			{ Why.Line, new string[] {
				"@Player_1 kept shoving me out of my lane at TRACK.", "Hey @Player_1, that lane was taken.", "Lost a bunch of spots at TRACK because @Player_1 pushed me off my line.",
				"@Player_1 used me up in the corners all day at TRACK.", "Apparently @Player_1 needs two lanes to get around TRACK.", "You can pass people without moving them out of the way, @Player_1. Look it up." } },
			{ Why.Held, new string[] {
				"I spent half the race at TRACK staring at the back bumper of @Player_1.", "Hey @Player_1, when a faster car is coming, pick a lane and let it go.", "Lost so much time stuck behind @Player_1 at TRACK.",
				"When you're off the pace, move over, @Player_1.", "Does @Player_1 have mirrors? Asking for everybody who was stuck back there with me.", "Great car today, but you can't show it when @Player_1 is parked in front of you.",
				"I know that rear bumper by heart now, @Player_1. All of it." } },
			{ Why.Rear, new string[] {
				"My rear bumper has the front end of @Player_1 printed on it.", "@Player_1 drove right through the back of me at TRACK.", "Hey @Player_1, the brake is the one in the middle.",
				"Got run over from behind by @Player_1 at TRACK.", "Every time I checked up at TRACK, there was @Player_1 in my trunk.", "There was a whole other lane, @Player_1. You didn't have to go through me." } },
			{ Why.Side, new string[] {
				"@Player_1 and I traded way too much paint at TRACK.", "Got my door banged in by @Player_1 at TRACK.", "@Player_1 leaned on me all race long.",
				"I've got tire marks down the whole side of my car. Hi, @Player_1.", "Hey @Player_1, side by side means next to me, not on top of me.", "My crew chief wants to know why my door has the colors of @Player_1 on it." } },
			{ Why.Sent, new string[] {
				"@Player_1 started that mess at TRACK and sent a car right into me.", "Wrong place, wrong time. @Player_1 caused it and I paid for it.", "I wasn't even racing @Player_1 and still got collected.",
				"@Player_1 wrecked somebody else at TRACK and used my car to stop it.", "Hey @Player_1, when you wreck one car, you take the rest of us with it." } },
			{ Why.Even, new string[] {
				"@Player_1 got me at TRACK, and I got @Player_1 back.", "Yes, that was on purpose. @Player_1 knows exactly why.", "I don't start these things, @Player_1. But I do finish them.",
				"What goes around came around at TRACK. Right, @Player_1?", "@Player_1 found out today that I keep score.", "To everybody asking about me and @Player_1 at TRACK: go back and watch who hit who first." } },
			{ Why.Draft, new string[] {
				"@Player_1 and I hooked up in the draft at TRACK and just drove away.", "Found a good drafting partner at TRACK today. Thanks, @Player_1.", "That draft with @Player_1 at TRACK was worth a couple of spots.",
				"Two cars are faster than one. @Player_1 gets it.", "Every time I needed a draft at TRACK, @Player_1 was there." } },
			{ Why.Push, new string[] {
				"Best push of the day came from @Player_1.", "Thanks for the push at TRACK, @Player_1!", "I picked up spots today because @Player_1 stuck to my bumper and shoved.",
				"@Player_1 pushed me right through traffic at TRACK!", "My engine wasn't that good at TRACK. That was all @Player_1 pushing." } },
			{ Why.Restart, new string[] {
				"That restart at TRACK! @Player_1 gave me a great shove.", "If you want to know how I got such good restarts, ask @Player_1.", "Restarts are a lot easier with @Player_1 lined up behind you.",
				"Nobody pushes on a restart like @Player_1.", "Green flag, big push from @Player_1, and off we went. That's how you do it." } },
			{ Why.LetBy, new string[] {
				"@Player_1 saw I had a run and gave me the lane. That's class.", "Shoutout to @Player_1 for not holding me up at TRACK.", "I had the faster car and @Player_1 gave me the spot clean.",
				"Give and take. @Player_1 knows how that works.", "@Player_1 gave me room when I had the run at TRACK." } },
			{ Why.Door, new string[] {
				"@Player_1 opened the door at TRACK and I drove right through it.", "Just followed @Player_1 through the field at TRACK. Easiest passes of my life.", "Whoever @Player_1 passed today, I passed too.",
				"@Player_1 made the hole and I went through it. Great teamwork, and we aren't even teammates." } },
		};

		// ---- how he feels about you now
		private static readonly string[] Owed = { "This isn't over.", "I'll see you next race.", "I owe you one, and I always pay.", "Better check your mirror next week.", "You won't see it coming, but it's coming.", "I've got a long memory.",
			"Next race, I won't lift.", "Keep looking over your shoulder.", "We'll settle this on the track.", "Payback is on the schedule.", "Enjoy your week. It's your last quiet one.", "#ToBeContinued" };
		private static readonly string[] Rival = { "Same story every single week.", "I'm done being nice about it.", "I've lost all respect.", "And nobody is surprised.", "I'm done cutting breaks.", "Don't expect any room from me again.", "How does this keep happening?",
			"Somebody needs a long talk with the officials.", "I don't even want to hear the excuse.", "#SameOldStory" };
		private static readonly string[] Angry = { "I'm still mad about it.", "That was uncalled for.", "I expected better.", "Not cool.", "I won't forget that one.", "That's getting old.", "You wouldn't like it if I did that to you.", "Race me like that and I'll race you like that.",
			"My crew isn't happy, and neither am I.", "#Unbelievable" };
		private static readonly string[] Annoyed = { "Come on.", "Let's not do that again.", "I'll let it go this time.", "A little more patience would help.", "Hoping that was just a bad day.", "We can do better than that.", "Maybe a mistake, but watch it.",
			"Just give me some room next time.", "Could have been worse, but still.", "#GiveMeRoom" };
		private static readonly string[] Forgiven = { "We're good though. It happens.", "Good thing I like you.", "You're buying dinner for that.", "No hard feelings. This time.", "I know it wasn't on purpose. Right?", "Friends don't do that. Call me.", "I'd be a lot madder at anybody else.",
			"Let's talk about it over a burger.", "I'll forgive you. My crew needs a day or two." };
		private static readonly string[] Settled = { "We're even. For now.", "As far as I'm concerned, that's settled.", "Now can we go racing?", "Do it again and so will I.", "Ball is in your court.", "I feel a lot better already.", "Score settled.", "#Even" };
		private static readonly string[] Friendly = { "I'll remember that.", "Good to race with people like that.", "I'll return the favor.", "Appreciate it!", "That's how you make friends out here.", "Let's do that again.", "I'd race with you any day.", "Respect.", "#Teamwork",
			"More of that, please." };
		private static readonly string[] Friend = { "Best friend a driver can have.", "I've always got your back out there.", "Can't wait for the next one.", "Dinner is on me.", "Nobody I'd rather work with.", "We make a great team.", "If anybody messes with you, they deal with me too.", "What would I do without you?",
			"#BestFriends", "You're the best!" };
		private static readonly string[] Thaw = { "Didn't expect that, honestly.", "Maybe we can get along after all.", "It's a start.", "Doesn't fix everything, but it helps.", "Okay, that one was nice.", "I'm still watching you, though." };

		// nothing special happened between you two
		private static readonly string[] QuietRival = { "Nothing happened with @Player_1 at TRACK today. Mark the calendar.", "@Player_1 stayed away from me at TRACK. Smart.", "Didn't have to deal with @Player_1 today. Best part of my race.",
			"Just because it was quiet at TRACK doesn't mean I forgot, @Player_1.", "People keep asking if @Player_1 and I made up. No.", "I know where @Player_1 was on every lap at TRACK. Every lap.", "One clean race doesn't make us friends, @Player_1.",
			"Whole race at TRACK without a scratch from @Player_1. Who was driving that car?" };
		private static readonly string[] QuietFriend = { "Good seeing @Player_1 at TRACK this weekend!", "@Player_1 and I raced clean at TRACK like we always do.", "Always glad to have @Player_1 around me on the track.", "Wish I'd had @Player_1 closer to me at TRACK. Could have used the help.",
			"If you want to learn how to race people right, watch @Player_1.", "Another weekend at TRACK, another good one with @Player_1 out there.", "Trust is everything out there, and I trust @Player_1.", "@Player_1, you, me, go-karts, this week. Loser buys lunch.",
			"Clean, fast and fair. That's @Player_1 every time." };

		private static readonly System.Random s_rnd = new System.Random();
		private static List<string> s_said; private const int REMEMBER = 120;

		// a new message, null = nothing fits (then the game's texts are used). score = his number now, hit = you did something to him in this race
		internal static string Write(Why bad, Why good, int score, bool owed, bool hit, out bool mean)
		{
			mean = owed || hit;
			if (owed) return bad == Why.None || bad == Why.Even ? null : Pick(What[bad]) + " " + Pick(Owed);
			if (bad == Why.Even && score < 10) { mean = true; return Pick(What[Why.Even]) + " " + Pick(Settled); }
			if (hit)
			{
				if (bad == Why.None || bad == Why.Even) return null;
				return Pick(What[bad]) + " " + Pick(score >= 10 ? Forgiven : score <= -80 ? Rival : score <= -40 ? Angry : Annoyed);
			}
			if (good != Why.None) return Pick(What[good]) + " " + Pick(score >= 80 ? Friend : score >= 0 ? Friendly : Thaw);
			if (bad != Why.None) return null;                                             // you did touch: nothing about a clean race
			if (score <= -80) { mean = true; return Pick(QuietRival); }
			return score >= 10 ? Pick(QuietFriend) : null;
		}

		// not the same sentence again as long as there are others: the last ones are kept in a file, over all races
		private static string Pick(string[] from)
		{
			if (s_said == null) Load();
			int start = s_rnd.Next(from.Length), best = start, oldest = int.MaxValue;
			for (int i = 0; i < from.Length; i++)
			{
				int k = (start + i) % from.Length, at = s_said.LastIndexOf(from[k]);
				if (at < oldest) { oldest = at; best = k; if (at < 0) break; }
			}
			s_said.Add(from[best]);
			if (s_said.Count > REMEMBER) s_said.RemoveRange(0, s_said.Count - REMEMBER);
			return from[best];
		}
		private static string Where() { return Path.Combine(Entrypoint.Dir(), "career_said.txt"); }
		private static void Load() { s_said = new List<string>(); try { if (File.Exists(Where())) s_said.AddRange(File.ReadAllLines(Where())); } catch (Exception) { } }
		internal static void Save() { if (s_said == null) return; try { File.WriteAllLines(Where(), s_said.ToArray()); } catch (Exception) { } }
	}
}
