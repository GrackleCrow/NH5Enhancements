// NH5 Enhancements - setting AI Retaliation: retaliation (2026-12-25, tester).
//
// Every contact between two cars is reported by the game (CarCollisionNotifier.OnCollisionEnter, on the main thread like the physics step). From it every AI driver keeps an anger
// towards every other car, yours too: more for a hard hit, more when the other one is to blame, much more when it makes him slide or lose speed. It cools down by half in two minutes and
// is kept over a caution. When it is over what this driver can take (drawn for each driver) and the other car is in reach, he pays it back with a hard move (AiRacing.Begin).
// Blame: a car on a hard move; a car that was loose before they touched (Loose); else shared by momentum (Contact).
// The engine has a detector of its own (+0xb58), but it only watches one car per driver (yours), for the career.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using HarmonyLib;
using MGI.CarManager;
using UnityEngine;

namespace H5PitRoad
{
	public static class AiAnger
	{
		// setting Quick Race Mood (2026-12-27, tester): what everybody thinks of you when a quick race begins, and where he goes back to with time.
		// Fan Favorite stays at +100 whatever you do; Hocevar: everybody is after you all race long. Read when the race begins; careers, championships and challenges are not touched
		private const int FAN = 0, CLEAN = 1, NEUTRAL = 2, ROUGH = 3, HOCEVAR = 4; private const float HATE = 1.5f;      // HATE x what he can take: hard paybacks
		private static readonly float[] MoodStart = { 100f, 50f, 0f, -50f, -100f };
		private static int s_mood = NEUTRAL; private static bool s_loose;
		private static void Mood()
		{
			s_mood = NEUTRAL; s_loose = false;
			if (MGI.GameState.GSProxy.GetCurrentGameMode() != MGI.GameState.GSProxy.GameMode.QUICK_RACE) return;
			s_mood = H5Horsepower.Horsepower.QuickMood; if (s_mood == NEUTRAL) return;
			int n = 0;
			for (int i = 0; i < N; i++)
			{
				if (i == s_you || !(s_temper[i] > 0f)) continue;
				s_rest[i] = -Math.Min(100f, MoodStart[s_mood] + Ties.Begins(i, s_you)) / 100f * Can(i); s_anger[i, s_you] = s_rest[i]; s_moved[i] = 0f; if (s_mood == HOCEVAR) s_told[i] = true;      // no card for every one of them
				if (s_cars[i] != IntPtr.Zero) n++;
			}
			Pin(); Say("quick race mood " + H5Horsepower.Horsepower.QuickMoodLabel + ": " + n + " drivers begin at " + MoodStart[s_mood].ToString("0") + (s_mood == FAN || s_mood == HOCEVAR ? " and stay there" : ""));
		}
		private static void Pin() { if (s_mood == FAN || s_mood == HOCEVAR) for (int i = 0; i < N; i++) Pin(i); }
		private static void Pin(int i)
		{
			if (s_you < 0 || i == s_you || !(s_temper[i] > 0f)) return;
			if (s_mood == FAN) s_anger[i, s_you] = -Can(i); else if (s_mood == HOCEVAR) s_anger[i, s_you] = Math.Max(s_anger[i, s_you], HATE * Can(i));
		}
		// 2026-12-27 tester (until 1.6-test20: 2 / 5 / 10 in a race). What a driver can take, Payback Cooldown and one move at a time are what is left
		private static bool On { get { return H5Horsepower.Horsepower.Retaliation > 0; } }

		private static readonly float[] Patience = { 9f, 1.7f, 1.3f, 1f };
		private const float TOUCH = 500f, STEP = 1f / 60f, HALF = 240f, HALFYOU = 480f;       // N s; a 5 mph hit from behind is about 1700
		private const int N = 64;

		private struct Report { public int i, j; public float f; }
		private static readonly List<Report> s_reports = new List<Report>();               // since the last step
		private sealed class Hit { public int victim, by; public float t, v0, scale; public bool slid, favor, seen, off; public float side0, drift0, tilt, slip0; }
		private static readonly System.Random s_rnd = new System.Random();
		private static readonly float[,] s_anger = new float[N, N];                      // [who is angry, with whom]
		private static readonly float[,] s_last = new float[N, N];                       // time of the last contact of the pair (lower number first)
		private static readonly float[] s_temper = new float[N], s_ready = new float[N];  // what the driver can take / not before this time
		private static readonly IntPtr[] s_cars = new IntPtr[N];                          // car number -> car, of this step
		private static readonly Vector3[] s_vel = new Vector3[N];                         // speed before the step (the report comes after the contact)
		private static readonly List<Hit> s_fresh = new List<Hit>();
		private static float s_now; private static int s_lap = -1, s_bad, s_me = -1, s_tick;
		private static bool s_hooked, s_green, s_learned;
		private const float OWES = 0.6f;                                                 // anger you may have: his tag says OWES YOU
		private static readonly IntPtr[] s_ais = new IntPtr[N];
		private static readonly float[] s_beside = new float[N], s_drift = new float[N];    // metres beside the line of the track / how fast that changes (over some 0.2 s)
		// what a driver thinks of you is a scale: s_anger / what he can take = -1 (+100, friend) .. 0 .. 1 (-100, rival: he pays you back). Towards each other the AI drivers only have the angry half
		private const float LASTS = 600f;                                                // s, half-life of goodwill
		private static readonly float[] s_rest = new float[N];                           // where he goes back to: your relationship in the career, else 0
		private static readonly bool[] s_told = new bool[N];                             // the alert was given
		// 2026-12-26 tester: the card also comes when a driver's opinion of you moves by this many points, by something that happened
		// (contact, clean racing, a push, a score settled). Cooling off with time does not count: it would put up a card all the time.
		private const float DOWN = 5f, UP = 10f;
		private static readonly float[] s_moved = new float[N];                          // points since his last card
		private static float Points(int who, float anger) { return !(s_temper[who] > 0f) ? 0f : Math.Max(-100f, Math.Min(100f, -100f * anger / Can(who))); }

		private static readonly bool[] s_favor = new bool[N]; private static readonly float[] s_upAt = new float[N];
		private static float s_greenFor;

		// something you did for him (AiFavors): points at once, and his card. Not while he is paying you back
		internal static void Favor(int who, float points, string why)
		{
			if (s_you < 0 || AiRacing.Payback(who, s_you)) return;
			float got = Grow(who, points);
			if (got < 1f) return;
			s_favor[who] = true; CareerTexts.Good(who, got, why);
			int score; Say("car " + who + ": +" + got.ToString("0") + " points, now " + (Score(who, out score) ? score.ToString() : "?") + " (" + why + ")");
		}
		// points without a word; what he really got (not above 100)
		internal static float Grow(int who, float points)
		{
			if (s_you < 0 || !(s_temper[who] > 0f) || s_anger[who, s_you] >= Can(who) || AiRacing.Payback(who, s_you)) return 0f;      // he has had enough: no favour helps until he has paid you back
			float old = s_anger[who, s_you];
			Like(who, points / 100f);
			return Points(who, s_anger[who, s_you]) - Points(who, old);
		}
		// no goodwill for just being there: he has had enough of you, or you touched in the last 10 s
		internal static bool Sore(int who) { return s_me < 0 || s_ais[who] == IntPtr.Zero || s_anger[who, s_me] >= Can(who) || s_now - s_last[Math.Min(who, s_me), Math.Max(who, s_me)] < 10f; }

		internal static float GreenFor { get { return s_greenFor; } }
		// which way +0xee4 counts along Offset's side axis: 1, -1, 0 = not known yet
		internal static int Side() { return Math.Abs(s_sign) < 5 ? 0 : Math.Sign(s_sign); }
		internal static float Beside(int who) { return s_ais[who] == IntPtr.Zero ? float.NaN : s_beside[who]; }

		private static void Moved()
		{
			if (H5Horsepower.Horsepower.Tags < 2) return;
			int best = -1; float most = 0f, age; int up = PitLimitLabel.Showing(out age);
			for (int i = 0; i < N; i++)
			{
				float m = s_moved[i], size = m < 0f ? -m / DOWN : m / UP;
				if (size < 1f || size <= most || s_cars[i] == IntPtr.Zero || AiRacing.Payback(i, s_you)) continue;      // while he pays you back his score stands at -100
				if (m > 0f && m < 30f && !s_favor[i] && s_now - s_upAt[i] < 25f) continue;      // goodwill that grows: not a card every few seconds
				if (m < 0f && m > -25f && s_now - s_slowAt[i] < 4f && s_now - s_cardAt[i] < 15f) continue;      // stuck behind you: it grows all the time, a card every 15 s
				if (up >= 0 && up != i && age < 2.5f) continue;                                // another card is being read
				best = i; most = size;
			}
			int score;
			if (best < 0 || !Score(best, out score)) return;
			Say("card: car " + best + " " + (s_moved[best] > 0f ? "+" : "") + s_moved[best].ToString("0") + " points, now " + score);
			s_cardAt[best] = s_now; if (s_moved[best] > 0f) s_upAt[best] = s_now;
			s_moved[best] = 0f; s_favor[best] = false;
			PitLimitLabel.Notice(best);
		}
		// a car that slides because somebody hit it: until when, and who that was. What it hits meanwhile is his doing (until 1.5-test33 a car you had spun was to blame when it slid back into you)
		private static readonly float[] s_wild = new float[N]; private static readonly int[] s_wildBy = new int[N];
		private static int s_listLap = -1;
		private static bool s_seeded, s_open, s_active; private static int s_wait, s_you = -1;      // s_you: your car, also while it is in the pits
		private static int s_sign;

		// 2026-12-25 tester. Every driver has a character of his own, drawn from his name: the same in every race.
		// s_temper: what he can take, 0.45 (hothead) .. 1.9 (very patient), a little different each race; s_hold: how long he stays angry, x 0.5 .. 2; s_hard: how hard he defends and pays back, x 0.7 .. 1.35
		private static readonly float[] s_hold = new float[N], s_hard = new float[N];
		private static void Characters()
		{
			CarList l = null; try { l = CarList.GetGlobal(); H5DriverRatings.DriverRatings.Refresh(); } catch (Exception) { }
			int own = 0;
			List<KeyValuePair<float, string>> list = new List<KeyValuePair<float, string>>();
			for (int i = 0; i < N; i++)
			{
				CarEntry e = l == null || i >= l.Count() ? null : l[i];
				string name = null; int set = -1;
				try
				{
					// the name as in the Driver Ratings editor, which shows the same automatic temper
					name = e == null ? null : e.persona != null && !string.IsNullOrEmpty((e.persona.driverName ?? "").Trim()) ? e.persona.driverName : e.driver_name;
					if (e != null && !e.IsPlayerCar() && e.passport.persona_id != null) name = H5DriverRatings.DriverNames.Real(e.passport.persona_id.ToString(), name);      // renamed: he stays who he is
					name = string.IsNullOrEmpty(name) || name.Trim() == "" ? null : name.Trim().ToLowerInvariant();
					if (e != null && e.passport.persona_id != null) set = H5DriverRatings.DriverRatings.Temper(e.passport.persona_id.ToString());      // set in the editor
				}
				catch (Exception) { }
				if (set >= 0 && !e.IsPlayerCar()) own++;
				float mood = 0.92f + 0.16f * (float)s_rnd.NextDouble();
				s_temper[i] = 0.45f * (float)Math.Pow(1.9 / 0.45, set >= 0 ? 1f - set / 100f : Trait(name, 1)) * mood;
				s_hold[i] = 0.5f * (float)Math.Pow(4.0, Trait(name, 2));
				s_hard[i] = 0.7f + 0.65f * Trait(name, 3);
				if (name != null && !e.IsPlayerCar()) list.Add(new KeyValuePair<float, string>(s_temper[i], RivalTags.NameOf(i) + " " + s_temper[i].ToString("0.0")));
			}
			if (list.Count < 6) return;
			list.Sort((x, y) => x.Key.CompareTo(y.Key));
			string hot = "", calm = "";
			for (int i = 0; i < 5 && i < list.Count; i++) { hot += (i == 0 ? "" : ", ") + list[i].Value; calm += (i == 0 ? "" : ", ") + list[list.Count - 1 - i].Value; }
			Say("shortest tempers: " + hot + "; most patient: " + calm + (own > 0 ? "; " + own + " set in Driver Ratings" : ""));
		}

		// 0..1, always the same for a name (FNV-1a, mixed once more so that near names do not end up close together)
		private static float Trait(string name, uint which)
		{
			if (name == null) return (float)s_rnd.NextDouble();
			unchecked
			{
				uint x = 2166136261u + which * 7919u;
				foreach (char c in name) x = (x ^ c) * 16777619u;
				x ^= x >> 16; x *= 0x85ebca6bu; x ^= x >> 13; x *= 0xc2b2ae35u; x ^= x >> 16;
				return (x % 10000u) / 9999f;
			}
		}

		// how hard this driver defends and pays back
		internal static float Hard(int who) { return who >= 0 && who < N && s_hard[who] > 0f ? s_hard[who] : 1f; }

		private static void New()
		{
			Ties.Clear(); PitLimitLabel.ClearNotice(); AfterYouList.Clear(); AiFavors.New(); AiSlow.New(); CareerTexts.New(); AiFriends.New(); s_greenFor = 0f; Array.Clear(s_favor, 0, N); for (int i = 0; i < N; i++) s_upAt[i] = -99f; Array.Clear(s_moved, 0, N); Array.Clear(s_anger, 0, s_anger.Length); s_fresh.Clear(); s_reports.Clear(); s_walls.Clear(); Array.Clear(s_heldTo, 0, N); Array.Clear(s_press, 0, N); Array.Clear(s_vel, 0, N); s_now = 0f; s_mood = NEUTRAL; AiDefend.New(); s_me = s_you = -1; s_sign = 0; s_learned = false; s_seeded = false; Array.Clear(s_rest, 0, N); Array.Clear(s_hurt, 0, N); Array.Clear(s_tries, 0, N); Array.Clear(s_told, 0, N); Array.Clear(s_wild, 0, N); Array.Clear(s_own, 0, N); Array.Clear(s_past, 0, N); s_listLap = -1;
			Characters();
			for (int i = 0; i < N; i++) { s_slowAt[i] = s_cardAt[i] = -99f; s_ready[i] = 0f; s_walled[i] = -99f; for (int j = 0; j < N; j++) { s_last[i, j] = -99f; s_rub[i, j] = -99f; } s_offAt[i] = s_offPaid[i] = s_offFrom[i] = s_shoved[i] = -99f; }
		}

		// the cars are built again (a caution) or gone: the anger stays, the addresses do not
		internal static void Clear() { RivalMemory.Save(); AiFavors.Clear(); AiSlow.Clear(); s_greenFor = 0f; Array.Clear(s_cars, 0, N); s_fresh.Clear(); s_reports.Clear(); s_walls.Clear(); Array.Clear(s_heldTo, 0, N); Array.Clear(s_press, 0, N); Array.Clear(s_vel, 0, N); Array.Clear(s_ais, 0, N); Array.Clear(s_drift, 0, N); for (int i = 0; i < N; i++) s_beside[i] = float.NaN; Array.Clear(s_wild, 0, N); Array.Clear(s_own, 0, N); Array.Clear(s_past, 0, N); s_green = s_active = false; s_open = true; s_wait = 0; }

		// AI Retaliation is off: everything is forgotten
		internal static void Off() { if (s_lap < 0) return; Ties.Clear(); New(); Clear(); s_lap = -1; }

		internal static void Step(IntPtr b, IntPtr h, bool green, int lap)
		{
			if (!s_hooked) Hook();
			if (s_open)
			{
				// the race was built again: it goes on after a caution, else it is a new one or was started again (2026-12-25 tester)
				bool known = PitRoad.IsPitInfo(Marshal.ReadIntPtr(h, 0x30));
				if (known || (green && s_wait++ >= 120))
				{
					s_open = false;
					if (s_lap >= 0 && known && lap == 0 && CautionDrive.Cautions(b, Marshal.ReadIntPtr(b, AiMistakes.RVA_RACE_CONTROL)) == 0) { Say("new race: everything is forgotten"); s_lap = -1; }
				}
			}
			s_active = true;
			if (s_lap < 0 || (lap > 0 && lap < s_lap)) New();                              // another race; 0 = not known
			if (lap > 0 || s_lap < 0) s_lap = Math.Max(0, lap);
			s_now += STEP; s_green = green; s_greenFor = green ? s_greenFor + STEP : 0f;
			if (++s_tick % 6 == 0 || s_reports.Count > 0 || s_walls.Count > 0 || s_fresh.Count > 0) Table(b, h);
			if (green) foreach (Report q in s_reports) if (s_cars[q.i] != IntPtr.Zero && s_cars[q.j] != IntPtr.Zero) Contact(q.i, q.j, q.f);
			s_reports.Clear();
			if (green) foreach (WallHit q in s_walls) Walled(q.i, q.f, q.side);
			s_walls.Clear();
			if (green && s_tick % 6 == 0) Press(); else if (!green) { Array.Clear(s_heldTo, 0, N); Array.Clear(s_press, 0, N); }
			for (int i = 0; i < N; i++) s_vel[i] = s_cars[i] == IntPtr.Zero ? Vector3.zero : new Vector3(PitRoad.F(s_cars[i], Eng.VX), PitRoad.F(s_cars[i], Eng.VY), PitRoad.F(s_cars[i], Eng.VZ));
			Past();
			for (int i = 0; i < N; i++)
			{
				if (s_ais[i] == IntPtr.Zero || s_cars[i] == IntPtr.Zero) { s_drift[i] = 0f; s_beside[i] = float.NaN; continue; }
				float now = PitRoad.F(s_ais[i], Eng.Beside), d = now - s_beside[i];
				s_beside[i] = now;
				if (Math.Abs(d) < 0.3f) s_drift[i] += (d * 60f - s_drift[i]) * 0.08f; else s_drift[i] = 0f;      // also when not known yet
			}
			if (s_tick % 30 == 0 && Math.Abs(s_sign) < 30) Learn();
			if (!s_seeded && s_me >= 0) Seed();
			Pin();
			if (s_mood == HOCEVAR && green && !s_loose) { s_loose = true; for (int i = 0; i < N; i++) s_ready[i] = s_now + 3f + 25f * (float)s_rnd.NextDouble(); }      // not all of them in the first corner
			if (s_tick % 6 == 0 && green) { AiSlow.Step(s_cars, s_ais, h, s_me, s_now, s_greenFor); Clean(); AiFavors.Step(s_cars, s_me, s_now); } else if (!green) AiSlow.Clear();
			if (s_tick % 15 == 0 && s_me >= 0)
				for (int i = 0; i < N; i++)
				{
					int score;
					if (s_cars[i] == IntPtr.Zero || !Score(i, out score)) continue;
					if (score <= -100) Tell(i); else if (score > -70) s_told[i] = false;
				}
			if (s_tick % 15 == 0 && s_me >= 0) Moved();
			for (int k = s_fresh.Count - 1; k >= 0; k--) if (After(s_fresh[k])) s_fresh.RemoveAt(k);
			if (s_tick % 60 != 0) return;
			if (s_seeded && !s_open && s_tick % 300 == 0) Keep();
			if (s_lap != s_listLap && s_you >= 0)
			{
				s_listLap = s_lap; string list = ""; int score;
				for (int i = 0; i < N; i++) if (s_cars[i] != IntPtr.Zero && Score(i, out score) && Math.Abs(score) >= 5) list += (list == "" ? "" : ", ") + "car " + i + " " + (score > 0 ? "+" : "") + score;
				if (list != "") Say("lap " + s_lap + ", what they think of you: " + list);
			}
			float kept = (float)Math.Pow(0.5, 1.0 / LASTS);
			for (int i = 0; i < N; i++)
			{
				float hold = Math.Max(0.3f, s_hold[i]), slow = (float)Math.Pow(0.5, 1.0 / (HALF * hold)), slowYou = (float)Math.Pow(0.5, 1.0 / (HALFYOU * hold));
				for (int j = 0; j < N; j++)
				{
					float keep = j == s_you ? slowYou : slow, rest = j == s_you && i != s_you ? s_rest[i] : 0f;
					if (j == s_you && Set(i)) rest = Can(i);                           // he has had enough: that stays until he has paid you back
					float off = s_anger[i, j] - rest;
					s_anger[i, j] = rest + off * (off < 0f ? kept : keep);
				}
			}
		}

		private static void Table(IntPtr b, IntPtr h)
		{
			Array.Clear(s_cars, 0, N); Array.Clear(s_ais, 0, N);
			int ais; List<AiRacing.Racer> all = AiRacing.Racers(b, h, out ais);
			s_me = -1;
			for (int i = 0; i < all.Count; i++)
			{
				if (all[i].num < 0 || all[i].num >= N) continue;
				s_cars[all[i].num] = all[i].car;
				s_ais[all[i].num] = all[i].ai;
				if (i >= ais) s_me = s_you = all[i].num;
			}
		}

		// 2026-12-30, two races at Eldora, tester. 13 and 14 AI paybacks in half a race, two of three for "made him slide" / "spun him": 14 and 40 degrees
		// sideways, but on dirt everybody goes through the corners like that and saves slides of 40 by himself. There a slide is 40 degrees and 15 more than before the hit, a spin 70; another line is 2.5 m; and
		// rubbing counts half on every dirt track (until then only for the 2020 cars on the Bristol clay)
		private static bool s_clay; private static float s_clayAt = -9f;
		private static bool Clay { get { if (s_now >= s_clayAt + 1f || s_now < s_clayAt) { s_clayAt = s_now; s_clay = AiMistakes.Dirt(); } return s_clay; } }

		// what the hit did to him in the next 2.5 s
		private static bool After(Hit k)
		{
			IntPtr c = s_cars[k.victim];
			if (c == IntPtr.Zero || !s_green) return true;
			k.t += STEP;
			float slip = Math.Abs(AiMistakes.Slip(c)) * 57.3f;
			// knocked to another line without a slide: where he is against where he was going when he was hit
			bool clay = Clay; if (!k.seen) { k.seen = true; k.slip0 = slip; k.side0 = s_beside[k.victim]; k.drift0 = s_drift[k.victim]; }
			float slide = clay ? Math.Max(40f, k.slip0 + 15f) : 14f, spin = clay ? 70f : 40f;
			if (!k.off && !k.favor && k.t > 0.3f && k.t < 1.3f && slip < slide && !float.IsNaN(k.side0) && s_now - s_offPaid[k.victim] > 3f)
			{
				k.tilt = Math.Max(k.tilt, slip);
				float went = s_beside[k.victim] - k.side0, shift = Math.Min(Math.Abs(went), Math.Abs(went - k.drift0 * k.t));      // a car that turns in as it was going to is not knocked off
				if (k.tilt > 5f && shift > (clay ? 2.5f : 1.2f) && shift < 6f) { k.off = true; s_offPaid[k.victim] = s_now; Add(k.victim, k.by, 0.2f * k.scale, "knocked him off his line"); }
			}
			if (slip > slide || slip > spin) { if (s_now >= s_wild[k.victim]) { s_wild[k.victim] = s_now + 4f; s_wildBy[k.victim] = k.by; } if (slip > spin) { Add(k.victim, k.by, (k.slid ? 0.85f : 1.2f) * k.scale, "spun him"); return true; } if (!k.slid) { k.slid = true; Add(k.victim, k.by, 0.35f * k.scale, "made him slide"); } }
			// a corner slows everybody down: he must also be much slower than the car that hit him
			IntPtr by = s_cars[k.by]; float vc = PitRoad.F(c, Eng.V);
			if (k.t > 0.3f && vc < k.v0 * 0.6f && (by == IntPtr.Zero || vc < 0.75f * PitRoad.F(by, Eng.V))) { Add(k.victim, k.by, (k.slid ? 0.35f : 0.7f) * k.scale, "cost him his speed"); return true; }
			return k.t > 2.5f;
		}

		// stuck behind him (AiSlow): up to this share of what he can take; what it really was
		internal static float HeldUp(int who, int by, float x, float share)
		{
			if (!(s_temper[who] > 0f) || (s_mood == FAN && by == s_you)) return 0f;
			x = Math.Min(x * Ties.Anger(who, by), share * Can(who) - s_anger[who, by]);
			if (!(x > 0f)) return 0f;
			if (by == s_you) s_slowAt[who] = s_now;
			Add(who, by, x / Ties.Anger(who, by), "stuck behind you");
			return x;
		}
		private static readonly float[] s_slowAt = new float[N], s_cardAt = new float[N];

		private static void Add(int who, int with, float x, string why)
		{
			if (who < 0 || with < 0 || who == with || (s_mood == FAN && with == s_you)) return;
			if (s_now < s_own[who] && s_ownWith[who] == with && why != "stuck behind you") return;      // his own slide
			if (Clay && why != "spun him" && why != "put him into the wall") x *= ClayCup.RUB;      // rubbing is racing there
			x *= Ties.Anger(who, with);                                                         // a teammate lets more go
			float old = s_anger[who, with], now = Math.Min(3f, old + x), can = Can(who);
			s_anger[who, with] = now;
			if (with == s_you && why != "stuck behind you") s_slowAt[who] = -99f;
			if (with == s_you && (why == "spun him" || why == "put him into the wall")) s_hurt[who] = true;
			if (with == s_you && can > 0f) CareerTexts.Bad(who, 100f * x / can, why);
			if (with == s_you) { float p = Points(who, now) - Points(who, old); s_moved[who] += p; if (p <= -1f) Say("car " + who + ": " + p.ToString("0") + " points, now " + Points(who, now).ToString("0") + " (" + why + ")"); }
			if (who == s_me) return;                                                          // what you do about it is up to you: only his tag shows it
			if (old < can && now >= can) { s_ready[who] = Math.Max(s_ready[who], s_now + 3f + 5f * (float)s_rnd.NextDouble()); Say("car " + who + " has had enough of " + Name(with) + " (" + now.ToString("0.0") + ", he takes " + can.ToString("0.0") + "): " + why); }
		}

		// 2026-12-26 tester (Ragan, wrecked and last, was over it after 6 minutes without a payback; Logano went from the wall to +52 in the same time)
		private static bool Set(int who) { return who != s_you && s_you >= 0 && s_temper[who] > 0f && s_anger[who, s_you] >= Can(who) && On; }
		private static readonly int[] s_tries = new int[N];                              // paybacks that did not reach you
		private static readonly bool[] s_hurt = new bool[N];                             // you wrecked him or put him into the wall, not paid back yet
		private static float Can(int who) { return s_temper[who] * Patience[H5Horsepower.Horsepower.Retaliation]; }
		internal static string Name(int i) { return i == s_me ? "you" : "car " + i; }

		private static void Hook()
		{
			s_hooked = true;
			System.Reflection.MethodInfo m = AccessTools.Method(typeof(CarCollisionNotifier), "OnCollisionEnter");
			if (m == null) { Say("contact reports not found: no retaliation"); return; }
			new Harmony("h5.aianger").Patch(m, null, new HarmonyMethod(typeof(AiAnger), "AfterContact"));
		}

		// both cars report the same contact: the second one is dropped by the pause of 1 s per pair
		private static void AfterContact(CarCollisionNotifier __instance, Collision __0)
		{
			if (!s_green || s_bad > 3 || H5Horsepower.Horsepower.Retaliation <= 0) return;
			try
			{
				GameObject go = __0.gameObject;
				CarCollisionNotifier o = go == null ? null : go.GetComponent<CarCollisionNotifier>();
				float f = __0.impulse.magnitude;
				if (o == null) { Wall(__instance, __0, f); return; }
				if (!(f >= 50f)) return;
				int i = __instance.GetCarIndex(), j = o.GetCarIndex();
				if (i == j || i < 0 || j < 0 || i >= N || j >= N) return;
				int lo = Math.Min(i, j), hi = Math.Max(i, j);
				s_rub[lo, hi] = s_now;
				if (!(f >= TOUCH)) return;
				if (s_now - s_last[lo, hi] < 1f) return;
				s_last[lo, hi] = s_now;
				s_reports.Add(new Report { i = i, j = j, f = f });
			}
			catch (Exception ex) { s_bad++; Say("contact report failed: " + ex.Message); }
		}

		// 2026-12-26 tester: only the first touch of two cars was looked at, and that is a light one in a squeeze. Now the wall hit is laid to the car that put him there.
		private const float WALL = 800f;                                                 // N s
		private struct WallHit { public int i, side; public float f; }
		private static readonly List<WallHit> s_walls = new List<WallHit>();
		private static readonly float[] s_walled = new float[N], s_heldTo = new float[N];      // last wall hit that counted / he is watched until then for being held there
		private static readonly int[] s_heldBy = new int[N]; private static readonly float[] s_held = new float[N];

		private static void Wall(CarCollisionNotifier c, Collision hit, float f)
		{
			if (!(f >= WALL)) return;
			int i = c.GetCarIndex();
			if (i < 0 || i >= N) return;
			ContactPoint[] p = hit.contacts;
			if (p == null || p.Length == 0 || Math.Abs(p[0].normal.y) > 0.7f) return;            // the ground
			float right = Vector3.Dot(p[0].point - c.transform.position, c.transform.right);
			WallHit w = new WallHit { i = i, f = f, side = right > 0.4f ? 1 : right < -0.4f ? -1 : 0 };
			for (int k = 0; k < s_walls.Count; k++) if (s_walls[k].i == i) { if (s_walls[k].f < f) s_walls[k] = w; return; }
			s_walls.Add(w);
		}

		// ten times a second: j touches i door to door and moves over his way = he pushes him along. Metres of it, half gone after a second; a car that moves to the wall by itself opens a gap
		private const float TOUCHING = 2.3f;
		private static readonly int[] s_pressBy = new int[N], s_pressSide = new int[N]; private static readonly float[] s_press = new float[N], s_wallAt = new float[N];
		private static void Press()
		{
			for (int i = 0; i < N; i++) s_press[i] *= 0.933f;
			for (int i = 0; i < N; i++)
			{
				if (s_cars[i] == IntPtr.Zero) continue;
				for (int j = i + 1; j < N; j++)
				{
					float ahead, lat, di, dj;
					if (s_cars[j] == IntPtr.Zero || !AiMistakes.Offset(s_cars[i], s_cars[j], out ahead, out lat) || !(Math.Abs(ahead) < 5f) || !(Math.Abs(lat) < TOUCHING) || !(Math.Abs(lat) > 1.2f) || !Drift(i, j, out di, out dj)) continue;
					int side = Math.Sign(lat);
					if (Math.Abs(lat) < 2.05f && s_now - s_rub[i, j] < 1.5f) s_rub[i, j] = s_now;      // still door to door: one touch is one report, however long it lasts
					if (di * side > 0.1f) Pressed(j, i, side, di * side * 0.1f, dj * side < di * side + 0.2f);
					if (dj * side < -0.1f) Pressed(i, j, -side, -dj * side * 0.1f, di * side > dj * side - 0.2f);
				}
			}
			Held();
		}
		private static void Pressed(int who, int by, int side, float metres, bool follows)
		{
			if (s_pressBy[who] != by || s_pressSide[who] != side) { if (s_press[who] > metres) return; s_press[who] = 0f; s_pressBy[who] = by; s_pressSide[who] = side; }
			s_press[who] += Math.Min(0.3f, metres);
			if (follows) Off(who, by, Math.Min(0.3f, metres));                               // one that moves off faster than he is pushed goes there by himself
		}

		// 2026-12-26 tester. Two ways: door to door, while they rub (0.6 m are free, then 0.07 for every 0.6 m: a lane is some 0.35), and by a hit (After)
		private const float LANE = 0.6f;
		private static readonly float[,] s_rub = new float[N, N];                        // last touch of these two, however light
		private static readonly int[] s_offBy = new int[N]; private static readonly float[] s_off = new float[N], s_offAt = new float[N], s_offPaid = new float[N], s_offFrom = new float[N], s_offSum = new float[N];
		private static void Off(int who, int by, float metres)
		{
			int lo = Math.Min(who, by), hi = Math.Max(who, by);
			if (!(s_now - s_rub[lo, hi] < 1.5f)) return;
			if (AiRacing.Payback(who, by)) return;                                             // he is the one leaning on you (test65: car 9 took 10 points for it)
			if (s_offBy[by] == who && s_now - s_offAt[by] < 4f) return;                       // he only comes back to the line he was pushed off
			if (s_offBy[who] != by) s_offSum[who] = 0f;
			if (s_offBy[who] != by || s_now - s_offAt[who] > 3f) { s_offBy[who] = by; s_off[who] = 0f; }
			s_offAt[who] = s_now; s_off[who] += metres;
			if (s_off[who] < 2f * LANE) return;
			s_off[who] -= LANE; s_offPaid[who] = s_now;
			if (s_now - s_offFrom[who] > 10f) { s_offFrom[who] = s_now; s_offSum[who] = 0f; }
			if (s_offSum[who] >= 0.27f) return;                                                // a lane's worth in 10 s (test62: -80 in 2 s, going up the track out of a corner)
			s_offSum[who] += 0.07f;
			by = Doer(who, by);
			Add(who, by, AiRacing.Payback(by, who) ? 0.035f : 0.07f, "pushed him off his line");
		}

		// side: where the wall is, 1 = to his right (Offset's lat), 0 = not clear
		private static void Walled(int i, float f, int side)
		{
			if (s_cars[i] == IntPtr.Zero || s_now - s_walled[i] < 2f || !(s_vel[i].magnitude > 15f)) return;
			int by = -1; float ahead = 0f, lat = 0f; bool beside = false;
			int j = s_pressBy[i];
			bool there = s_press[i] > 0.02f && j >= 0 && j < N && s_cars[j] != IntPtr.Zero && AiMistakes.Offset(s_cars[j], s_cars[i], out ahead, out lat) && Math.Abs(ahead) < 6f && Math.Abs(lat) < 3.2f;
			if (there && s_press[i] >= 0.12f && (side == 0 || side == s_pressSide[i])) { by = j; beside = true; }
			// or he was knocked there: hit in the last 2.5 s, and more the other one's fault. The hardest one counts
			float most = 0.2f;
			if (by < 0) foreach (Hit k in s_fresh) if (k.victim == i && !k.favor && k.scale >= most && k.by >= 0 && k.by < N) { by = k.by; most = k.scale; }
			string how = there ? " (" + Name(j) + " had moved him over " + s_press[i].ToString("0.00") + " m, wall " + (side == 0 ? "?" : side == s_pressSide[i] ? "on the far side" : "on the same side") + ")" : "";
			if (by < 0) { if (there && (j == s_me || i == s_me)) Say(Name(i) + " hit the wall (" + (f / 1000f).ToString("0.0") + " kN s), nobody's fault" + how); return; }
			by = Doer(i, by); if (by != j) beside = false;
			s_walled[i] = s_now;
			float x = 0.15f + 0.7f * Math.Min(1f, f * f / 3.6e7f);
			if (AiRacing.Payback(by, i)) x *= 0.5f;                                             // he had it coming
			if (by == s_me || i == s_me) Say(Name(by) + (beside ? " pushed " : " knocked ") + Name(i) + " into the wall (" + (f / 1000f).ToString("0.0") + " kN s)" + how);
			Add(i, by, x, "put him into the wall");
			if (beside) { s_heldBy[i] = by; s_heldTo[i] = s_now + 6f; s_held[i] = 0f; s_wallAt[i] = s_beside[i]; }
		}

		// still leaning on the car he put into the wall: 0.08 for every second of it. Over when he moves away or the other one is off the wall
		private static void Held()
		{
			for (int i = 0; i < N; i++)
			{
				if (s_now >= s_heldTo[i]) continue;
				int by = s_heldBy[i]; float ahead, lat, db, di;
				if (s_cars[i] == IntPtr.Zero || by < 0 || s_cars[by] == IntPtr.Zero || !AiMistakes.Offset(s_cars[by], s_cars[i], out ahead, out lat) || !(Math.Abs(ahead) < 5f) || !(Math.Abs(lat) < 2.2f) || !(PitRoad.F(s_cars[i], Eng.V) > 15f)
					|| (Drift(by, i, out db, out di) && db * Math.Sign(lat) < -0.15f) || Math.Abs(s_beside[i] - s_wallAt[i]) > 0.5f) { s_heldTo[i] = 0f; continue; }
				s_held[i] += 0.1f;
				if (s_held[i] >= 1f) { s_held[i] = 0f; Add(i, by, AiRacing.Payback(by, i) ? 0.04f : 0.08f, "held him against the wall"); }
			}
		}

		// 2026-12-25 tester: how fast each of the two moved into the other just before they touched, times its mass.
		// Sideways it is measured against the track (AI object +0xee4 = metres beside the line of the track), so following the corner is no push. Lengthways it is the closing speed of the one behind.
		private static void Contact(int i, int j, float f)
		{
			IntPtr a = s_cars[i], o = s_cars[j];
			float vi = s_vel[i].magnitude, vj = s_vel[j].magnitude;
			if (vi < 15f || vj < 15f) return;                                                  // a wreck that stands there: nobody's plan
			float ahead, lat;
			if (!AiMistakes.Offset(a, o, out ahead, out lat)) return;
			bool line = Math.Abs(ahead) > 3.8f;                                                  // one behind the other
			float dir = Math.Sign(lat), di = 0f, dj = 0f, pi = 0f, pj = 0f;
			bool known = Sudden(i, j, out di, out dj) || Drift(i, j, out di, out dj);
			if (known && (!line || Math.Abs(lat) > 0.8f)) { pi = Math.Max(0f, di * dir); pj = Math.Max(0f, -dj * dir); }
			float si = Math.Abs(AiMistakes.Slip(a)), sj = Math.Abs(AiMistakes.Slip(o));
			if (line)
			{
				Vector3 nose = new Vector3(PitRoad.F(a, Eng.FX), PitRoad.F(a, Eng.FY), PitRoad.F(a, Eng.FZ));
				float closing = Vector3.Dot(s_vel[i] - s_vel[j], nose) * Math.Sign(ahead);
				if (ahead > 0f) pi += Math.Max(0.3f, closing); else pj += Math.Max(0.3f, closing);
			}
			if (si > 0.35f) pi += 1.5f; if (sj > 0.35f) pj += 1.5f;                               // out of control: his own doing
			pi *= Mass(a); pj *= Mass(o);
			float share = pi + pj > 0.2f ? pi / (pi + pj) : 0.5f;                                 // i's part of it
			if (AiRacing.Attacks(a, o)) share = 1f; else if (AiRacing.Attacks(o, a)) share = 0f;    // meant to
			bool wi = s_now < s_wild[i] && si > 0.17f, wj = s_now < s_wild[j] && sj > 0.17f;
			if ((wi || wj) && !AiRacing.Attacks(a, o) && !AiRacing.Attacks(o, a))
			{
				int slides = wi ? i : j, other = wi ? j : i, cause = s_wildBy[slides];
				if ((wi && wj) || cause == other) { if (i == s_me || j == s_me) Say("contact with car " + (i == s_me ? j : i) + ": part of the same wreck"); return; }
				float y = Math.Max(0.01f, Math.Min(1f, f * f / 3.6e7f)) * 0.5f;
				if (cause == s_me || other == s_me) Say(Name(cause) + " sent car " + slides + " into " + Name(other));
				Add(other, cause, y, "sent car " + slides + " into him");
				return;
			}
			// loose before they touched, and nobody had made him so: his doing, whatever comes of it for him
			bool li = Loose(i, j), lj = Loose(j, i); string alone = "";
			if (li && Before(i) < 0.26f && pj > 3f && pj > 2f * pi) li = false; if (lj && Before(j) < 0.26f && pi > 3f && pi > 2f * pj) lj = false;      // under 15 degrees and the other one drove into him: that is no excuse
			if (li != lj && !AiRacing.Attacks(a, o) && !AiRacing.Attacks(o, a))
			{
				int slides = li ? i : j, other = li ? j : i; share = li ? 1f : 0f; alone = ", he was loose: " + (Before(slides) * 57.3f).ToString("0") + " degrees" + (AiMistakes.Errs(s_cars[slides]) ? ", a mistake" : "");
				s_own[slides] = s_now + OWN; s_ownWith[slides] = other;
				if (other == s_me && f > 1500f) Shoved(s_me, slides);                              // the car he sends you into has him to thank
			}
			else if (((s_now < s_own[j] && s_ownWith[j] == i) || (s_now < s_own[i] && s_ownWith[i] == j)) && !AiRacing.Attacks(a, o) && !AiRacing.Attacks(o, a)) { if (i == s_me || j == s_me) Say("contact with car " + (i == s_me ? j : i) + ": still from when he was loose"); return; }
			// a friend pushes you: nobody is upset, and the draft goes on counting
			if (line && (ahead > 0f ? j : i) == s_me && f < AiFavors.SOFT && AiFriends.Pushes(ahead > 0f ? i : j)) { s_last[Math.Min(i, j), Math.Max(i, j)] = s_now - 9f; return; }
			// a push: from the first touch on a (re)start, else when it lasts (AiFavors)
			if (line && (ahead > 0f ? i : j) == s_me && si < 0.1f && sj < 0.1f && !AiRacing.Attacks(a, o) && !AiRacing.Attacks(o, a))
			{
				int front = i == s_me ? j : i;
				if (AiFavors.Touch(front, ahead, f, s_greenFor, s_now)) { s_fresh.Add(new Hit { victim = front, by = s_me, v0 = ahead > 0f ? vj : vi, scale = 1f, favor = true }); return; }
			}
			// a gentle push in the draft helps him
			if (line && i != j && (ahead > 0f ? i : j) == s_me && Math.Min(vi, vj) > 80f && f < 2500f && si < 0.1f && sj < 0.1f && !AiRacing.Attacks(a, o) && !AiRacing.Attacks(o, a))
			{
				int his = i == s_me ? j : i;
				Like(his, 0.04f); CareerTexts.Good(his, 4f, "push"); Say("you gave car " + his + " a push (" + (f / 1000f).ToString("0.0") + " kN s)");
				return;
			}
			string how = line ? "hit him from behind" : "leaned on him";
			// 2026-12-26 tester. Until 1.5-test44 it grew evenly with the force (f / 5000: 1 kN s = 0.2, 2.6 = 0.52,
			// and a hothead takes 0.6). Now with its square: 1 kN s = 0.03, 2.6 = 0.19, 4 = 0.44, 6 = 1. A bump from behind on a straight that upsets nobody: half
			float x = Math.Max(0.01f, Math.Min(1f, f * f / 3.6e7f));
			if (line && f < 5000f && Straight(ahead > 0f ? o : a)) x *= 0.5f;
			if (Math.Max(vi, vj) > 75f) x *= 0.5f;                                              // pushing in the draft is part of it there
			if (i == s_me || j == s_me)
			{
				bool me = i == s_me; float mine = me ? share : 1f - share;
				Say("contact with car " + (me ? j : i) + ": " + (mine * 100f).ToString("0") + "% yours (" + (line ? ((ahead > 0f) == me ? "you behind" : "you in front") : "side by side") + ", " + (f / 1000f).ToString("0.0") + " kN s, towards each other: you "
					+ (me ? pi : pj).ToString("0.0") + ", he " + (me ? pj : pi).ToString("0.0") + " m/s" + (known ? "" : ", drift not known") + alone + ")");
			}
			bool even = (i == s_me && share >= 0.6f && s_anger[i, j] >= OWES) || (j == s_me && share <= 0.4f && s_anger[j, i] >= OWES);      // you paid him back: that settles it
			if (share >= 0.25f) Note(j, i, x, share, share < 0.6f ? "they touched" : how, vj);
			if (share <= 0.75f) Note(i, j, x, 1f - share, share > 0.4f ? "they touched" : how, vi);
			if (even) { if (i == s_me) s_anger[i, j] = 0f; else s_anger[j, i] = 0f; }
		}

		// this car is not cornering: less than 0.5 g sideways
		private static bool Straight(IntPtr c) { return Math.Abs(PitRoad.F(c, Eng.Spin) * PitRoad.F(c, Eng.V)) < 4.9f; }
		private static float Mass(IntPtr c) { float m = PitRoad.F(c, Eng.Mass); return m > 500f && m < 4000f ? m / 1550f : 1f; }

		// how fast both move sideways over the track, m/s along Offset's side axis; false = not known. Your car has no line of its own: the direction of the track comes from the other car
		private static bool Drift(int i, int j, out float di, out float dj)
		{
			di = dj = 0f;
			if (Math.Abs(s_sign) < 5) return false;
			float sg = Math.Sign(s_sign);
			if (i != s_me && s_ais[i] != IntPtr.Zero) di = s_drift[i] * sg; else if (i != s_me) return false;
			if (j != s_me && s_ais[j] != IntPtr.Zero) dj = s_drift[j] * sg; else if (j != s_me) return false;
			if (i == s_me) di = Mine(j, dj); else if (j == s_me) dj = Mine(i, di);
			return true;
		}

		private static float Mine(int other, float his) { return Across(s_vel[other], s_vel[s_me], his); }
		private static float Across(Vector3 v, Vector3 mine, float his)
		{
			float l = (float)Math.Sqrt(v.x * v.x + v.z * v.z);
			if (!(l > 5f)) return 0f;
			float ux = v.x / l, uz = v.z / l, sin = Math.Max(-0.3f, Math.Min(0.3f, his / l)), cos = (float)Math.Sqrt(1f - sin * sin);
			float nx = cos * uz + sin * ux, nz = -cos * ux + sin * uz;                               // across the track there: his own speed along it is "his"
			return mine.x * nx + mine.z * nz;
		}

		// which way +0xee4 counts: seen from two AI cars side by side
		private static void Learn()
		{
			for (int i = 0; i < N && Math.Abs(s_sign) < 30; i++)
			{
				if (s_ais[i] == IntPtr.Zero || s_cars[i] == IntPtr.Zero) continue;
				for (int j = i + 1; j < N; j++)
				{
					float ahead, lat;
					if (s_ais[j] == IntPtr.Zero || s_cars[j] == IntPtr.Zero || !AiMistakes.Offset(s_cars[i], s_cars[j], out ahead, out lat) || !(Math.Abs(ahead) < 5f && Math.Abs(lat) > 2f && Math.Abs(lat) < 6f)) continue;
					float d = PitRoad.F(s_ais[j], Eng.Beside) - PitRoad.F(s_ais[i], Eng.Beside);
					if (Math.Abs(d) > 1f && Math.Abs(d) < 8f) s_sign += Math.Sign(d * lat);
				}
			}
			if (Math.Abs(s_sign) >= 30 && !s_learned) { s_learned = true; Say("side of the track known (" + s_sign + ")"); }
		}

		// a driver paying you back drives you through the field: what you hit then is his doing (test62: Gase shoved the tester into Ragan and LaJoie, both were angry with the tester)
		private static readonly float[] s_shoved = new float[N]; private static readonly int[] s_shovedBy = new int[N];
		internal static void Shoved(int who, int by) { if (who < 0 || by < 0 || who >= N || by >= N) return; s_shoved[who] = s_now + 0.8f; s_shovedBy[who] = by; }
		private static int Doer(int victim, int by)
		{
			if (by < 0 || !(s_now < s_shoved[by]) || s_shovedBy[by] == victim) return by;
			if (by == s_me && s_now - s_shovedSaid > 2f) { s_shovedSaid = s_now; Say("not your doing: car " + s_shovedBy[by] + " shoved you into car " + victim); }
			return s_shovedBy[by];
		}
		private static float s_shovedSaid = -99f;

		private static void Note(int victim, int by, float x, float share, string why, float v)
		{
			by = Doer(victim, by);
			float scale = (v > 75f ? 0.5f : 1f) * share; x *= share;
			if (AiRacing.Payback(by, victim)) { x *= 0.5f; scale *= 0.5f; }                      // he had it coming: a feud dies out
			else if (by == s_me && s_anger[by, victim] >= OWES)
			{
				if (share >= 0.6f) { Say("you paid car " + victim + " back"); s_anger[by, victim] = 0f; }
				x *= 0.5f; scale *= 0.5f;
			}
			Add(victim, by, x, why);
			if (share >= 0.4f) s_fresh.Add(new Hit { victim = victim, by = by, v0 = v, scale = scale });
		}

		// -100 rival .. +100 friend: what the driver of this car thinks of you; false = not known
		internal static bool Score(int car, out int score)
		{
			score = 0;
			if (!s_active || s_you < 0 || car < 0 || car >= N || car == s_you || !(s_temper[car] > 0f)) return false;
			score = AiRacing.Payback(car, s_you) ? -100 : (int)Math.Round(Math.Max(-100f, Math.Min(100f, -100f * s_anger[car, s_you] / Can(car))));
			return true;
		}

		// he has had enough of you and will do something about it: races now, and the race has a payback left
		internal static int You { get { return s_active ? s_you : -1; } }
		internal static bool After(int who)
		{
			if (!s_active || s_you < 0 || who < 0 || who >= N || who == s_you || s_cars[who] == IntPtr.Zero || s_ais[who] == IntPtr.Zero || !(s_temper[who] > 0f)) return false;
			return AiRacing.Payback(who, s_you) || (s_anger[who, s_you] >= Can(who) && On);
		}

		// 0..1: how angry this driver is with that one
		internal static float Rage(int who, int with)
		{
			if (who < 0 || with < 0 || who >= N || with >= N || !(s_temper[who] > 0f)) return 0f;
			return Math.Max(0f, Math.Min(1f, s_anger[who, with] / Can(who)));
		}

		private static void Tell(int car) { if (!s_told[car] && H5Horsepower.Horsepower.Tags > 1) { s_told[car] = true; s_moved[car] = 0f; RivalTags.Alert(car); } }

		// 0..1: how much of a friend he is
		internal static float Friend(int car) { int s; return Score(car, out s) && s > 0 ? s / 100f : 0f; }

		// the better a friend he is already, the less one more favour does (1.5-test51: nearly everybody was one after eight races)
		private static void Like(int who, float part) { if (part > 0f && Set(who)) return; float can = Can(who), old = s_anger[who, s_you], is0 = Points(who, old); if (part > 0f) part *= Ties.Thanks(who, s_you); if (part > 0f) part *= s_hurt[who] ? 0.4f : is0 < 0f ? 0.7f : 1f; if (part > 0f && is0 > 0f) part *= Math.Max(0.15f, 1f - is0 / 100f); s_anger[who, s_you] = Math.Max(-can, old - part * can); s_moved[who] += Points(who, s_anger[who, s_you]) - Points(who, old); }

		// racing close without touching: he likes that, a point a second side by side, a quarter of it in line. Not for 10 s after a contact, and not once he has had enough
		private static void Clean()
		{
			if (s_me < 0 || s_cars[s_me] == IntPtr.Zero || !(PitRoad.F(s_cars[s_me], Eng.V) > 22f)) return;
			for (int i = 0; i < N; i++)
			{
				float ahead, lat;
				if (i == s_me || s_cars[i] == IntPtr.Zero || s_ais[i] == IntPtr.Zero || AiSlow.Stuck(i, s_me) || s_anger[i, s_me] >= Can(i) || s_now - s_last[Math.Min(i, s_me), Math.Max(i, s_me)] < 10f || AiRacing.Payback(i, s_me)) continue;
				if (!(PitRoad.F(s_cars[i], Eng.V) > 22f) || !AiMistakes.Offset(s_cars[s_me], s_cars[i], out ahead, out lat)) continue;
				ahead = Math.Abs(ahead); lat = Math.Abs(lat);
				if (ahead > 3.8f && lat < 1.6f && PitRoad.F(s_cars[s_me], Eng.V) > 45f) continue;      // in the draft: AiFavors
				if (ahead < 4.5f && lat < 4f) Like(i, 0.001f); else if (ahead < 14f && lat < 3f) Like(i, 0.00025f);
			}
		}

		// which career or championship race this is; false = another mode
		private static bool Where(out string key, out string season, out long order, out string stamp)
		{
			key = season = stamp = ""; order = 0;
			MGI.GameState.GSProxy.GameMode mode = MGI.GameState.GSProxy.GetCurrentGameMode();
			if (mode != MGI.GameState.GSProxy.GameMode.CAREER && mode != MGI.GameState.GSProxy.GameMode.CHAMPIONSHIP) return false;
			MGI.GameState.IGameState g = MGI.GameState.GSProxy.gameState;
			MGI.GameState.ISeasonProgress p = g.GetSeasonProgress();
			if (p == null) return false;
			int race = p.GetCurrentEventIdx();
			if (mode == MGI.GameState.GSProxy.GameMode.CAREER)
			{
				MGI.GameState.ICareerProgress c = g.GetCareerProgress();
				if (c == null) return false;
				key = "career";      // one for all series: the same driver can be in more than one
				order = c.GetCurrentSeasonCount() * 10000L + c.GetCurrentWeek() * 10L + (int)c.GetCurrentDay();
				stamp = order + " " + c.GetLeagueTypeForNextEvent() + " race " + race;
				return true;
			}
			MGI.GameState.ChampionshipState cs = g.GetChampionship() == null ? null : g.GetChampionship().GetCurrentChampionshipState();
			if (cs == null) return false;
			object slot = AccessTools.Field(typeof(ChampionshipStateProvider), "m_current_season_slot_idx").GetValue(g.GetChampionship());
			key = "championship " + ((int)slot + 1);
			season = AccessTools.Field(typeof(MGI.GameState.ChampionshipState), "m_season_id").GetValue(cs) + ""; order = race; stamp = "race " + race;
			return true;
		}

		// where the drivers stand with you at the start: the number of the level they are on (CareerTalk.Preset). The level comes from the game's own score in the career (CareerTalk puts the end of the
		// last race into it, your answers in the social media feed change it), in a championship from the end of the last race (RivalMemory). With time he goes back to half of it
		private static void Seed()
		{
			CarList l = CarList.GetGlobal();
			if (MGI.GameState.GSProxy.gameState == null || l == null) return;      // asked again
			s_seeded = true;
			RivalMemory.Close(); CareerTalk.New();
			string did = null;
			try
			{
				string key, season, stamp; long order;
				if (Where(out key, out season, out order, out stamp)) did = key + ", " + stamp + ": " + RivalMemory.Begin(System.IO.Path.Combine(Entrypoint.Dir(), "rivals.txt"), key, season, order, stamp);
			}
			catch (Exception ex) { Say("this race is not saved for the next one: " + ex.Message); }
			Ties.Read(l, s_you);
			int n = 0, kept = 0; Array.Clear(s_id, 0, N); Array.Clear(s_from, 0, N); Array.Clear(s_low, 0, N);
			try
			{
				MGI.GameState.ICareerProgress c = MGI.GameState.GSProxy.GetCurrentGameMode() == MGI.GameState.GSProxy.GameMode.CAREER ? MGI.GameState.GSProxy.gameState.GetCareerProgress() : null;
				for (int i = 0; i < N && i < l.Count(); i++)
				{
					if (i == s_you || l[i] == null || l[i].passport.persona_id == null) continue;
					s_id[i] = l[i].passport.persona_id.ToString();
					if (string.IsNullOrEmpty(s_id[i])) { s_id[i] = null; continue; }
					MGI.GameState.RelationDisplay d = null; float p;
					try { if (c != null) d = c.GetCurrentRelation(l[i].passport.persona_id); } catch (Exception) { }
					bool book = c != null && CareerTalk.Book; float start = book && d != null ? d.score : 0f;      // the career: the game's own score, it has the end of the last race and your answers
					if (start != 0f) n++;
					bool had = start != 0f;
					if (!book && RivalMemory.Get(s_id[i], out p)) { had = true; start = p; if (Math.Abs(start) >= 1f) kept++; }
					float tie = Ties.Begins(i, s_you), level = !had ? 0f : CareerTalk.Preset(start - tie);      // the level is what happened between you, the bonus comes on top: it must not add up from race to race
					start = Math.Max(-100f, Math.Min(100f, level + tie)); s_rest[i] = -Math.Max(-1f, Math.Min(1f, (0.5f * level + tie) / 100f)) * Can(i);
					s_anger[i, s_you] -= start / 100f * Can(i); s_from[i] = s_low[i] = Points(i, s_anger[i, s_you]);
				}
			}
			catch (Exception ex) { Say("career relationships not read: " + ex.Message); }
			try { Mood(); } catch (Exception ex) { s_mood = NEUTRAL; Say("quick race mood not set: " + ex.Message); }
			try { Bring(H5AllTracks.Duels.Moods); } catch (Exception ex) { Say("moods of the Duel not brought: " + ex.Message); }
			if (did != null) Say(did + "; " + kept + " drivers bring their opinion of you from the last race; everybody begins with the number of their level, teammates and the same make a little higher");
			if (n > 0) Say("career: " + n + " drivers are your friend or rival in the game's own book");
		}

		// The Daytona Duels (2026-12-30, tester): what happened in the Duel still counts in the 500. By driver, because the car numbers are others there; as a part of what he can take.
		// Take: when the Duel is over. Bring: when the 500 begins, or begins again; who was in the other Duel begins like in any race. With time he goes back half of the way
		internal sealed class Moods { public readonly Dictionary<string, float> you = new Dictionary<string, float>(); public readonly Dictionary<string, float> others = new Dictionary<string, float>(); }
		internal static Moods Take()
		{
			CarList l = CarList.GetGlobal(); if (!s_seeded || s_you < 0 || l == null) return null;
			Moods m = new Moods(); string list = "";
			for (int i = 0; i < N && i < l.Count(); i++)
			{
				if (i == s_you || s_id[i] == null || l[i] == null || !(s_temper[i] > 0f)) continue;
				m.you[s_id[i]] = s_anger[i, s_you] / Can(i); float p = Points(i, s_anger[i, s_you]); if (Math.Abs(p) >= 5f) list += (list == "" ? "" : ", ") + l[i].driver_name + " " + p.ToString("+0;-0");
				for (int j = 0; j < N; j++) if (j != i && j != s_you && s_id[j] != null && s_anger[i, j] > 0.05f * Can(i)) m.others[s_id[i] + "\t" + s_id[j]] = s_anger[i, j] / Can(i);
			}
			Say("for the 500, what they think of you: " + (list == "" ? "nothing special" : list) + "; " + m.others.Count + " grudges among the others"); return m;
		}
		private static void Bring(Moods m)
		{
			if (m == null || s_you < 0) return; int n = 0, pairs = 0; float a;
			for (int i = 0; i < N; i++)
			{
				if (i == s_you || s_id[i] == null || !(s_temper[i] > 0f)) continue;
				if (m.you.TryGetValue(s_id[i], out a)) { float now = a * Can(i); s_rest[i] += 0.5f * (Math.Max(-Can(i), Math.Min(Can(i), now)) - s_rest[i]); s_anger[i, s_you] = now; s_from[i] = s_low[i] = Points(i, now); n++; }
				for (int j = 0; j < N; j++) if (j != i && j != s_you && s_id[j] != null && m.others.TryGetValue(s_id[i] + "\t" + s_id[j], out a)) { s_anger[i, j] = a * Can(i); pairs++; }
			}
			Pin(); Say("from the Duel: " + n + " drivers keep their opinion of you, " + pairs + " grudges among the others");
		}
		private static readonly string[] s_id = new string[N];                          // the game's name for the driver in this car

		private static readonly float[] s_from = new float[N], s_low = new float[N];     // this race: at the start, the lowest
		// how the race went for this driver and you (CareerTalk)
		internal static bool Race(ParticipantId p, out PersonaId id, out string name, out int car, out int from, out int low, out int now, out bool owed)
		{
			id = null; car = -1; name = ""; from = low = now = 0; owed = false;
			CarList l = CarList.GetGlobal();
			if (!s_seeded || s_you < 0 || l == null) return false;
			for (int i = 0; i < N && i < l.Count(); i++)
			{
				if (i == s_you || s_id[i] == null || l[i] == null || !(l[i].passport.participant_id == p)) continue;
				float n = Points(i, s_anger[i, s_you]);
				owed = n <= -99.5f || AiRacing.Payback(i, s_you); id = l[i].passport.persona_id; if (owed) n = -100f;
				car = i; name = "car " + i + " " + l[i].driver_name; from = (int)Math.Round(s_from[i]); low = (int)Math.Round(Math.Min(s_low[i], n)); now = (int)Math.Round(n);
				return true;
			}
			return false;
		}

		private static void Keep()
		{
			if (!RivalMemory.Open || s_you < 0) return;
			CarList l = CarList.GetGlobal();
			for (int i = 0; i < N && l != null && i < l.Count(); i++)
				if (i != s_you && s_id[i] != null && s_temper[i] > 0f && l[i] != null) { float n = Points(i, s_anger[i, s_you]); s_low[i] = Math.Min(s_low[i], n); RivalMemory.Put(s_id[i], l[i].driver_name, n); }
			if (s_tick % 1800 == 0) RivalMemory.Save();      // to the disk every 30 s, and when the race goes (Clear)
		}

		// ten times a second when no other move runs; true = one was started
		// 1.5-test52, tester (until then the whole grudge was gone the moment he went after you). -80 after a payback that did not reach the other car,
		// -60 after one that did: still angry, hard to pass, and the next hard hit brings him back. Towards you it does not fade away in this race either: it comes to rest at -25, only favors lift it.
		private const float MISSED = 0.8f, HITBACK = 0.2f, GRUDGE = 0.25f;
		private static void Left(int who, int with, float anger)
		{
			s_anger[who, with] = anger;
			if (with != s_you) return;
			s_moved[who] = 0f;                                                                // no card "+20" for having been hit
			s_rest[who] = Math.Max(s_rest[who], GRUDGE * Can(who));                           // here and not when it is over: a caution can cut it short
			Pin(who);
		}
		// his payback is over (AiRacing.Release)
		internal static void Settled(int who, int with, bool hit, bool touched)
		{
			if (who < 0 || with < 0 || who >= N || with >= N || !(s_temper[who] > 0f)) return;
			float can = Can(who);
			if (hit) { Left(who, with, Math.Max(0f, s_anger[who, with] - HITBACK * can)); if (with == s_you) { s_hurt[who] = false; CareerTexts.Even(who); } }
			if (with != s_you) { Wait(who); return; }
			// 1.5-test60: one try that does not get to you is not the end of it. Up to three, then he lets it rest
			if (hit) s_tries[who] = 0;
			else
			{
				if (s_green) s_tries[who]++;                                                 // a caution in between does not count as a try
				if (s_tries[who] < 3) { s_anger[who, with] = Math.Max(s_anger[who, with], can * 1.01f); s_ready[who] = s_now + (touched ? 12f : 20f); } else s_tries[who] = 0;
			}
			Wait(who);
			Say("car " + who + (hit ? " paid you back" : touched ? " only brushed you" : " wanted to pay you back and did not reach you") + ", now " + Points(who, s_anger[who, with]).ToString("0"));
		}

		// setting Payback Cooldown (2026-12-27, tester): counted from the end of the try, hit or miss, and nothing he gets angry about makes it shorter.
		// Default (0): 30 s after going for you, 12-20 s after a try that missed, 90 s after one on another AI car
		private static void Wait(int who)
		{
			float c = H5Horsepower.Horsepower.PaybackWait;
			if (c > 0f) s_ready[who] = s_now + c;
		}

		internal static bool Try(IntPtr b, IntPtr h, float progress)
		{
			if (!On) return false;
			int ais; List<AiRacing.Racer> all = AiRacing.Racers(b, h, out ais);
			for (int i = 0; i < ais; i++)
			{
				int who = all[i].num;
				if (who < 0 || who >= N || s_now < s_ready[who]) continue;
				float can = Can(who);
				for (int j = 0; j < all.Count; j++)
				{
					int with = all[j].num;
					if (j == i || with < 0 || with >= N || !(s_anger[who, with] >= can)) continue;
					bool beside; float near;
					if (!AiRacing.InReach(all[i], all[j], out beside, out near) || s_rnd.NextDouble() > (with == s_you ? 0.12 : 0.05)) continue;      // some 2 s in reach
					float rage = Math.Min(1f, s_anger[who, with] / (2f * can));
					if (with == s_you) Tell(who);
					Left(who, with, can * MISSED); s_ready[who] = s_now + (with == s_you ? 30f : 90f); Wait(who);
					AiRacing.Begin(b, all[i], all[j], beside, near, (3.5f + 3f * rage) * Hard(who), progress, " to pay it back", rage);
					return true;
				}
			}
			return false;
		}

		// 2026-12-29 tester. Two faults: a car was only out of control from 20 degrees on, and what it did after the
		// touch (slide, spin, wall) went on your account; and a sudden move of his was partly counted as yours: his drift lagged 0.2 s behind his direction, and yours is measured against both.
		// Now: the last steps before the touch, for both cars over the same time
		private const int PAST = 8; private const float LOOSE = 0.14f, LOOSEDIRT = 0.5f, OWN = 2.5f;      // 8 / 29 degrees
		private static readonly float[,] s_pastSlip = new float[N, PAST], s_pastSide = new float[N, PAST]; private static readonly Vector3[,] s_pastVel = new Vector3[N, PAST];
		private static readonly int[] s_past = new int[N];                                // steps known in a row
		private static int s_pastAt;
		private static readonly float[] s_own = new float[N]; private static readonly int[] s_ownWith = new int[N];      // he slid into that car by himself: until then nothing that happens to him is its fault
		private static void Past()
		{
			int last = s_pastAt; s_pastAt = (s_pastAt + 1) % PAST;
			for (int i = 0; i < N; i++)
			{
				if (s_cars[i] == IntPtr.Zero) { s_past[i] = 0; continue; }
				float side = i == s_me || s_ais[i] == IntPtr.Zero ? 0f : PitRoad.F(s_ais[i], Eng.Beside);
				if (float.IsNaN(side)) { s_past[i] = 0; continue; }
				if (s_past[i] > 0 && Math.Abs(side - s_pastSide[i, last]) >= 0.4f) s_past[i] = 0;      // his line begins to count somewhere else
				s_pastSide[i, s_pastAt] = side; s_pastSlip[i, s_pastAt] = Math.Abs(AiMistakes.Slip(s_cars[i])); s_pastVel[i, s_pastAt] = s_vel[i];
				if (s_past[i] < PAST) s_past[i]++;
			}
		}
		// how sideways he was at most in the last steps before the touch, radians
		private static float Before(int i) { float m = 0f; for (int k = 0; k < s_past[i]; k++) m = Math.Max(m, s_pastSlip[i, (s_pastAt - k + PAST) % PAST]); return m; }
		// an AI car in trouble by itself: loose, or in one of the AI's mistakes; not when the other one hit it just before
		private static bool Loose(int i, int other)
		{
			if (i == s_me || s_ais[i] == IntPtr.Zero || (s_now < s_wild[i] && s_wildBy[i] == other)) return false;
			foreach (Hit k in s_fresh) if (k.victim == i && k.by == other) return false;
			return AiMistakes.Errs(s_cars[i]) || Before(i) > (AiMistakes.Dirt() ? LOOSEDIRT : LOOSE);
		}
		// as Drift, over the last steps; false = not known, Drift has to do
		private static bool Sudden(int i, int j, out float di, out float dj)
		{
			di = dj = 0f; if (Math.Abs(s_sign) < 5 || s_past[i] < PAST || s_past[j] < PAST || (i != s_me && s_ais[i] == IntPtr.Zero) || (j != s_me && s_ais[j] == IntPtr.Zero)) return false;
			int first = (s_pastAt + 1) % PAST; float sg = Math.Sign(s_sign), t = 60f / (PAST - 1);
			if (i != s_me) di = (s_pastSide[i, s_pastAt] - s_pastSide[i, first]) * t * sg;
			if (j != s_me) dj = (s_pastSide[j, s_pastAt] - s_pastSide[j, first]) * t * sg;
			if (i != s_me && j != s_me) return true;
			int o = i == s_me ? j : i; Vector3 his = Vector3.zero, mine = Vector3.zero;
			for (int k = 0; k < PAST; k++) if (k != first) { his += s_pastVel[o, k]; mine += s_pastVel[s_me, k]; }
			float m = Across(his / (PAST - 1), mine / (PAST - 1), i == s_me ? dj : di); if (i == s_me) di = m; else dj = m;
			return true;
		}

		// the car this driver goes after, or -1
		internal static bool Angry(int who, int with) { return who >= 0 && with >= 0 && who < N && with < N && s_temper[who] > 0f && On && s_now >= s_ready[who] && s_anger[who, with] >= Can(who); }

		private static void Say(string what) { Entrypoint.Log("AI anger: " + what); }
	}
}
