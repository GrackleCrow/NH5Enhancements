// NH5 Enhancements - the race formats of the All-Star special events (2026-12-28, tester, with NASCAR's two format sheets). The sums are in SegmentMath.cs.
//   2015, Charlotte: 4 x 25 laps + 10. Every segment has its full laps; the average finish of the first four sets the order for a mandatory four-tire stop, and the order off pit road is the restart of the last one.
//   2020, Bristol: 55 + 35 + 35 + 15 laps, every segment its full laps from its own green, yellow laps inside the first three count, any number of green-white-checkered finishes (SegmentMath.Green), choose rule at every restart (the screen and the setting for all ovals: ChooseCone.cs). In both only laps under green count in the last segment.
//
// physimpl.dll, read from its code. Stages: 0xa4260 state (2 = break), 0xa4264 stage (moves on at the green), 0xa426c its end, 0xa4274 number, 0xa4278 ends (last lap + 1; the last stage has none), 0xa4238 the same as set up.
// The observer (race control +0x1d68): +0x46b8 laps of the race (a car is done when its lap is higher), +0x4934 step at which a called yellow comes out, +0x4960 overtime sign, +0x4961 somebody has finished;
// cars from +0x10, 0x170 each: +0 number, +4 flags (4 out, 8 has taken the yellow), +8 lap, +0x1c / +0x20 time and lap | sector he is ranked by, +0x34 answer (1 = pits), +0x38 menu, +0x44 time of the stop, +0x48 round.
// Byte 0xa43f0 = 1: the field is lined up in the next step (0x62960 makes the order: who stayed out, then the others by the time of the stop + half a second for every place). Offline races with one player only.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;

namespace H5PitRoad
{
	internal static class SegmentRace
	{
		private const int N = 64, STATE = 0x1d80, ROLLING = 0, STAGE = 1, CAUTION = 2, GREEN = 4, OBSERVER = 0x1d68, RVA_OBSERVER_VT = 0x86668, RVA_SORT = 0x5dd20, RVA_ORDER = 0x62960, RVA_GREEN = 0x466e0;
		private const int BREAK = 0xa4260, NOW = 0xa4264, END = 0xa426c, COUNT = 0xa4274, ENDS = 0xa4278, SET_COUNT = 0xa4238, SET_ENDS = 0xa423c, RVA_SKIP = 0xa43f0;
		private const int CARS = 0x4510, FIRST = 0x10, SIZE = 0x170, LAPS = 0x46b8, CALLED = 0x4934, OVERTIME = 0x4960, FINISHED = 0x4961;
		private const float REAR = 90f, OUTSIDE = 0.3f;                                                    // seconds: behind every other stop / rows a driver gives away for the outside lane, on average
		[UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void SortFn(IntPtr obs);
		private static SortFn s_sort; private static IntPtr s_base; private static bool s_off;
		internal static void Forget() { s_base = IntPtr.Zero; Step(IntPtr.Zero, false, IntPtr.Zero); }
		private static H5AllTracks.SpecialEvents.Format s_f; private static readonly Random s_rnd = new Random();
		private static int s_errors, s_tick = -1, s_cautions, s_flag = -1, s_laps, s_was, s_at, s_rolled, s_raised, s_raisedAt, s_segments, s_gwc, s_me = -1; private static bool s_fan, s_break, s_last, s_noted, s_final, s_rear, s_told;
		private static readonly int[,] s_places = new int[8, N]; private static readonly bool[] s_sent = new bool[N]; private static readonly float[] s_taste = new float[N];
		private static readonly int[] s_col = new int[N], s_row = new int[N], s_lane = new int[N], s_force = new int[N];

		internal static bool On { get { return s_f != null && s_f.green; } }                               // laps are added here: no overtime
		internal static bool Event { get { return s_f != null; } }                                             // an All-Star format runs
		internal static int RaceLaps(IntPtr obs) { return Marshal.ReadInt32(obs, LAPS); }
		internal static bool MustStop { get { return s_f != null && s_f.average && s_break && s_last; } }      // four tires for everybody: Pit Strategy keeps out of it

		// before every physics step, after the parts that decide the AI's stops. b = physimpl.dll (checked), live = an offline race that runs, h = the only player's hybrid driver or 0
		internal static void Step(IntPtr b, bool live, IntPtr h)
		{
			if (b == IntPtr.Zero) { s_f = null; s_tick = s_flag = s_me = -1; s_cautions = s_at = 0; SegmentSign.Clear(); return; }
			if (s_off || s_errors > 3 || !live || h == IntPtr.Zero) return;
			try { Run(b, h); }
			catch (Exception ex) { s_errors++; if (s_errors > 3) { s_f = null; SegmentSign.Clear(); } Say("step failed" + (s_errors > 3 ? " (part is off now)" : "") + ": " + ex); }
		}

		private static void Run(IntPtr b, IntPtr h)
		{
			IntPtr rc = Marshal.ReadIntPtr(b, AiMistakes.RVA_RACE_CONTROL); if (!CautionDrive.Known(b, rc)) return;
			int tick = PitRoad.Tick(); if (tick == s_tick) return;                              // paused
			IntPtr obs = Marshal.ReadIntPtr(rc, OBSERVER); if (obs == IntPtr.Zero || Marshal.ReadIntPtr(obs).ToInt64() != b.ToInt64() + RVA_OBSERVER_VT) return;
			int flag = Marshal.ReadInt32(rc, STATE + 0x18), cautions = CautionDrive.Cautions(b, rc), lead = Lead(obs); bool yellow = flag == STAGE || flag == CAUTION;
			if (s_tick < 0 || cautions < s_cautions || (cautions == 0 && !yellow && (tick < s_tick || lead < s_at - 1)))      // another race, or this one again
			{
				if (!New(b, obs)) { s_f = null; return; }
			}
			int was = s_flag; s_tick = tick; s_cautions = cautions; s_flag = flag; if (!yellow && cautions == 0) s_at = lead;
			if (s_f == null) return;
			IntPtr myCar = Marshal.ReadIntPtr(h, 0x48); int me = myCar == IntPtr.Zero ? -1 : TireFailures.Number(myCar);
			int count = Marshal.ReadInt32(b, COUNT), stage = Marshal.ReadInt32(b, NOW); if (count < 0 || count > 8 || stage < 0 || stage > 8) return;
			s_me = me; s_final = s_f.green && (count == 0 || stage >= count - 1);

			if (s_fan && !yellow && cautions == 0 && PitLimitLabel.Font != null)
			{
				s_fan = false; string who = H5AllTracks.FanVote.Name; int from = H5AllTracks.FanVote.Starts;
				if (!string.IsNullOrEmpty(who) && !H5AllTracks.FanStory.Told) SegmentSign.Show("FAN VOTE: " + who.ToUpperInvariant(), from > 0 ? "voted into the race, starts " + Place(from).ToLowerInvariant() : "voted into the race", 9f);
			}
			if (yellow && was != STAGE && was != CAUTION) Yellow(b, obs, count, stage, lead);
			if (s_f.green && (yellow || flag == ROLLING)) Marshal.WriteByte(obs, OVERTIME, 0);
			if (yellow)
			{
				if (!s_break && Marshal.ReadInt32(b, BREAK) == 2) Break(count, stage);
				if (MustStop) Send(b, h, tick, myCar);
				bool lines = Marshal.ReadByte(b, RVA_SKIP) == 1;
				if (s_break && !s_noted && (lines || AllIn(obs))) Note(obs, me);
				if (lines) LineUp(obs, me);
			}
			else if (flag == ROLLING)
			{
				if (was != ROLLING) { s_rolled = lead; if (s_final && s_was > 0 && cautions > 0) Laps(obs, SegmentMath.Green(s_was, s_at, lead), "only green laps count: yellow on lap " + s_at + " of " + s_was + ", back on lap " + lead); }
			}
			else if (flag == GREEN)
			{
				if (was == ROLLING && cautions > 0) Restart(b, obs, count, stage);
				Last(obs, tick, lead);
			}
		}

		private static bool New(IntPtr b, IntPtr obs)
		{
			s_f = null; s_flag = -1; s_break = s_last = s_noted = s_final = s_rear = s_told = false; s_was = s_at = s_rolled = s_raised = s_segments = s_gwc = 0; s_fan = false; NoLanes(); Array.Clear(s_places, 0, s_places.Length); SegmentSign.Clear(); s_laps = 0;
			H5AllTracks.SpecialEvents.Format f = ChooseCone.Rules(); if (f == null) return true;
			if (s_base != b)
			{
				if (!TireFailures.Is(b, RVA_SORT, "48895c24104889742418574883ec2080b96449000000488d") || !TireFailures.Is(b, RVA_ORDER, "48895c2410488974241855574156488dac2490f1ffff4881") || !TireFailures.Is(b, RVA_GREEN, "40534883ec20418bd84c8bd9448b0581db050048630d6adb"))
				{ s_off = true; Say("this physimpl.dll is not the one this part knows: off"); return false; }
				s_sort = (SortFn)Marshal.GetDelegateForFunctionPointer(new IntPtr(b.ToInt64() + RVA_SORT), typeof(SortFn)); s_base = b;
			}
			for (int i = 0; i < N; i++) s_taste[i] = OUTSIDE + 1.6f * ((float)s_rnd.NextDouble() - 0.5f);
			if (!f.green) { s_f = f; Say(f.old ? "2000s restarts: the lead lap single file on the outside, laps down inside" : "choose rule at every restart"); return true; }
			int laps = Marshal.ReadInt32(obs, LAPS), n = Marshal.ReadInt32(b, SET_COUNT); if (laps < 1) { s_tick = -1; return false; }      // not set up yet: asked again in the next step
			if (laps > 2000 || n < 0 || n > 8) return true;
			s_f = f; s_laps = laps; s_fan = H5AllTracks.FanVote.Name != null;
			string list = ""; for (int i = 0; i < Math.Max(1, n); i++) list += (i == 0 ? "" : " + ") + Length(b, i, n);
			Say(f.name + ": " + list + " laps, only green laps count in the last segment" + (f.average ? ", average finish and four-tire stop before it" : "") + (f.choose ? ", choose rule" : f.old ? ", 2000s restarts" : ""));
			return true;
		}
		private static int Length(IntPtr b, int i, int n)
		{
			int[] ends = new int[8]; for (int k = 0; k < n - 1; k++) ends[k] = Marshal.ReadInt32(b, SET_ENDS + k * 4) - 1;
			return SegmentMath.Laps(ends, Math.Max(0, n - 1), s_laps, i);
		}

		private static void Yellow(IntPtr b, IntPtr obs, int count, int stage, int lead)
		{
			s_break = s_last = s_noted = s_rear = s_told = false; NoLanes(); Array.Clear(s_sent, 0, N);
			s_was = s_raised > 0 ? s_raised : Marshal.ReadInt32(obs, LAPS); s_raised = 0; s_at = lead;
			if (Marshal.ReadByte(obs, FINISHED) != 0) s_was = 0;                              // it is over
		}
		private static void Break(int count, int stage)
		{
			s_break = true; s_last = stage == count - 2;
			if (MustStop) SegmentSign.Show("MANDATORY PIT STOP: TAKE FOUR TIRES", "or you start the final segment from the rear", 12f);
		}

		// the segment is over and every car has come round (or the field is about to be lined up): who finished it where
		private static void Note(IntPtr obs, int me)
		{
			s_noted = true; if (!s_f.average || s_segments >= 8) return;
			List<SegmentMath.Entry> field = Field(obs), order = SegmentMath.Order(field); int seg = s_segments++; string list = "";
			for (int i = 0; i < order.Count; i++) { s_places[seg, order[i].car] = i + 1; if (i < 10) list += " " + order[i].car; }
			Say("segment " + (seg + 1) + " over, cars in order:" + list);
			if (s_last)
			{
				List<SegmentMath.Entry> l = SegmentMath.ByAverage(field, s_places, s_segments); list = "";
				foreach (SegmentMath.Entry e in l) { IntPtr c = Car(obs, e.car); Marshal.WriteInt32(c, 0x1c, e.time); Marshal.WriteInt32(c, 0x20, (e.lap & 0xffff) | (e.sector << 16)); list += " " + e.car + " (" + Av(e.car) + ")"; }
				s_sort(obs); order = SegmentMath.Order(Field(obs)); Say("order by average finish:" + list);
			}
			int at = order.FindIndex(x => x.car == me); if (at < 0) return;
			if (s_last) SegmentSign.Show("AVERAGE FINISH " + Av(me) + ": " + Place(at + 1), "four-tire stop now, the order off pit road starts the final segment", 10f);
			else SegmentSign.Show("SEGMENT " + (seg + 1) + ": " + Place(at + 1), "average finish so far " + Av(me), 8f);
		}
		private static string Av(int car) { return SegmentMath.Average(s_places, s_segments, car).ToString("0.##", CultureInfo.InvariantCulture); }
		private static string Place(int p) { int t = p % 100; return p + (t >= 11 && t <= 13 ? "TH" : p % 10 == 1 ? "ST" : p % 10 == 2 ? "ND" : p % 10 == 3 ? "RD" : "TH"); }

		// the mandatory stop: every AI driver who has made up his mind otherwise gets another answer
		private static void Send(IntPtr b, IntPtr h, int tick, IntPtr myCar)
		{
			if (tick % 20 != 0) return;
			PhysType.YFLeaderboard l; PhysDLL.YFGetLeaderboard(out l); IntPtr mine = Marshal.ReadIntPtr(h, 0x18); int n = 0;
			for (int i = 0; i < AiMistakes.MAX_AI; i++)
			{
				IntPtr ai = Marshal.ReadIntPtr(b, AiMistakes.RVA_AI + i * 8); if (ai == IntPtr.Zero || ai == mine || !AiMistakes.IsAi(b, ai)) continue;
				IntPtr car = Marshal.ReadIntPtr(ai, 0xf20); if (car == IntPtr.Zero || car == myCar || Marshal.ReadInt32(ai, 0xed0) != 1 || Marshal.ReadByte(ai, 0xf5f) != 0) continue;      // not decided yet / the pace car
				int num = TireFailures.Number(car); if (num < 0 || num >= N || s_sent[num] || AiDnf.IsOut(num) || (uint)Marshal.ReadInt32(ai, 0xc34) >= 2) continue;
				s_sent[num] = true; if (DamagePits.Pits(l, num) && Marshal.ReadInt32(ai, 0xc0c + 4) == 0) continue;
				if (DamagePits.Ask(b, ai, car, tick, 0, 0, 0)) n++;
			}
			if (n > 0) Say("mandatory stop: " + n + " AI cars sent in for four tires");
		}

		// the next step lines the field up
		private static void LineUp(IntPtr obs, int me)
		{
			if (MustStop && me >= 0 && !s_rear)
			{
				IntPtr e = Car(obs, me);
				if (e != IntPtr.Zero && (Marshal.ReadInt32(e, 4) & 4) == 0 && (Marshal.ReadInt32(e, 0x34) != SegmentMath.PITS || Marshal.ReadInt32(e, 0x3c) != 0))
				{
					int was = Marshal.ReadInt32(e, 0x34), tires = Marshal.ReadInt32(e, 0x3c); s_rear = true; Marshal.WriteInt32(e, 0x34, SegmentMath.PITS); AiMistakes.Put(e, 0x44, REAR); Marshal.WriteInt32(e, 0x48, 2);
					Say("you did not take four tires (answer " + was + ", tires " + tires + "): to the rear"); SegmentSign.Show("NO FOUR-TIRE STOP", "you start the final segment from the rear", 8f);
				}
			}
			if (MustStop)      // an AI car that got past it: the engine would line it up in front of everybody who stopped
			{
				string late = "";
				for (int i = 0; i < Number(obs); i++)
				{
					IntPtr e = At(obs, i); int num = Marshal.ReadInt32(e); if (num == me || (Marshal.ReadInt32(e, 4) & 4) != 0 || Marshal.ReadInt32(e, 0x34) == SegmentMath.PITS) continue;
					Marshal.WriteInt32(e, 0x34, SegmentMath.PITS); AiMistakes.Put(e, 0x44, REAR); Marshal.WriteInt32(e, 0x48, 2); late += " " + num;
				}
				if (late != "") Say("no mandatory stop, to the rear: car" + late);
			}
			if (s_f.old) { Old(obs); return; }
			if (!s_f.choose) return;
			List<int> order = SegmentMath.LineUp(Field(obs)); int n = Math.Min(order.Count, N); float[] taste = Taste(order, n); for (int p = 0; p < n; p++) s_force[p] = s_lane[order[p]];
			SegmentMath.Choose(n, taste, s_force, s_col, s_row); StartFormation.Lanes(n, s_col, s_row);
			if (s_told) return; s_told = true;
			string a = "", z = ""; for (int p = 0; p < n; p++) if (s_col[p] == 0) a += " " + order[p]; else z += " " + order[p];
			Say("choose rule, first lane:" + a + " / second lane:" + z + (me >= 0 && me < N && s_lane[me] != SegmentMath.AUTO ? ", as on the choose screen" : ", no choose screen"));
		}
		private static void Old(IntPtr obs)
		{
			Dictionary<int, int> kinds; List<SegmentMath.Entry> field = Field(obs); List<int> order = SegmentMath.LineUp(field, out kinds); int n = Math.Min(order.Count, N), go = Marshal.ReadInt32(obs, LAPS) - Lead(obs); int[] kind = new int[N], down = new int[N];
			SegmentMath.OldKinds(field, order, kinds, kind, down);
			SegmentMath.Old(n, kind, go, s_col, s_row); int left = StartFormation.Left(Right()); StartFormation.Old(n, s_col, s_row, left);
			if (s_told) return; s_told = true;
			string a = "", z = "", t = ""; for (int p = 0; p < n; p++) if (s_col[p] == 1) z += " " + order[p] + " (" + down[p] + (kinds[order[p]] >= 2 ? ", one back" : "") + ")"; else if (kind[p] >= 2) t += " " + order[p] + " (" + down[p] + ")"; else a += " " + order[p];
			Say("2000s restart, " + go + " laps to go" + (go <= SegmentMath.LATE ? " (one line)" : "") + ", outside:" + a + " / inside, laps down:" + (z == "" ? " nobody" : z) + (t == "" ? "" : " / free pass and wave-around at the tail:" + t));
			int at = s_me < 0 ? -1 : order.IndexOf(s_me); if (at < 0 || at >= n || kinds[s_me] < 2) return;
			SegmentSign.Show(kinds[s_me] == 2 ? "FREE PASS" : "WAVE-AROUND", "you get a lap back" + (go <= SegmentMath.LATE ? "" : s_col[at] == 1 ? ", still laps down: inside line" : ", back on the lead lap: tail of the field"), 8f);
		}
		private static void NoLanes() { for (int i = 0; i < N; i++) s_lane[i] = SegmentMath.AUTO; }
		private static float[] Taste(List<int> order, int n) { float side = StartFormation.Left(Right()) == 0 ? 1f : -1f; float[] t = new float[n]; for (int p = 0; p < n; p++) t[p] = side * s_taste[order[p]]; return t; }
		// which way the engine's metres beside the middle of the track count: most of the AI cars decide
		private static int Right()
		{
			float sum = 0f; if (s_base == IntPtr.Zero) return 1;
			for (int i = 0; i < AiMistakes.MAX_AI; i++)
			{
				IntPtr ai = Marshal.ReadIntPtr(s_base, AiMistakes.RVA_AI + i * 8); if (ai == IntPtr.Zero || !AiMistakes.IsAi(s_base, ai)) continue;
				IntPtr car = Marshal.ReadIntPtr(ai, 0xf20); if (car != IntPtr.Zero && Marshal.ReadByte(ai, 0xf5f) == 0) sum += AiPanic.Right(ai, car);
			}
			return sum >= 0f ? 1 : -1;
		}
		// for the choose screen: the order of the restart, what suits each place, your place in it, and which lane is on the left. false = nothing to choose
		internal static bool Restart(out List<int> order, out float[] taste, out int you, out int left)
		{
			order = null; taste = null; you = -1; left = 0;
			if (s_off || s_errors > 3 || s_f == null || !s_f.choose || !StartFormation.Ready || s_base == IntPtr.Zero || PitRoad.Engine() != s_base || (s_flag != STAGE && s_flag != CAUTION)) return false;
			IntPtr rc = Marshal.ReadIntPtr(s_base, AiMistakes.RVA_RACE_CONTROL); if (!CautionDrive.Known(s_base, rc)) return false;
			IntPtr obs = Marshal.ReadIntPtr(rc, OBSERVER); if (obs == IntPtr.Zero || Marshal.ReadIntPtr(obs).ToInt64() != s_base.ToInt64() + RVA_OBSERVER_VT) return false;
			order = SegmentMath.LineUp(Field(obs)); int n = Math.Min(order.Count, N); if (order.Count > n) order.RemoveRange(n, order.Count - n);
			you = order.IndexOf(s_me); if (n < 2 || you < 0) return false;
			taste = Taste(order, n); left = StartFormation.Left(Right()); return true;
		}
		internal static void Take(int car, int lane) { if (car >= 0 && car < N) s_lane[car] = lane; }

		// the green after a caution: the laps of the segment that begins
		private static void Restart(IntPtr b, IntPtr obs, int count, int stage)
		{
			int laps = Marshal.ReadInt32(obs, LAPS);
			if (s_break && Marshal.ReadInt32(b, BREAK) == 2) { stage++; s_final = s_f.green && stage >= count - 1; }      // the engine has not moved on yet
			if (s_break && stage > 0 && stage < 8)
			{
				int len = Length(b, stage, Marshal.ReadInt32(b, SET_COUNT));
				if (s_final) { Laps(obs, s_rolled + len, "final segment, " + len + " laps"); SegmentSign.Show("FINAL SEGMENT: " + len + " LAPS", "only laps under green count", 7f); }
				else if (s_f.green)
				{
					int more = s_rolled + len + 1 - Marshal.ReadInt32(b, ENDS + stage * 4);
					if (more != 0 && Math.Abs(more) < 40) { for (int i = stage; i < count - 1; i++) Marshal.WriteInt32(b, ENDS + i * 4, Marshal.ReadInt32(b, ENDS + i * 4) + more); Marshal.WriteInt32(b, END, s_rolled + len + 1); Laps(obs, laps + more, "segment " + (stage + 1) + ", " + len + " laps from lap " + s_rolled); }
				}
			}
			else if (s_final && s_was > 0)
			{
				int end = SegmentMath.Green(s_was, s_at, s_rolled); Laps(obs, end, "after the green");
				if (SegmentMath.Overtime(end, s_rolled)) { s_gwc++; Say("green-white-checkered, attempt " + s_gwc + ": lap " + s_rolled + " of " + end); SegmentSign.Show("GREEN-WHITE-CHECKERED", "attempt " + s_gwc + ", two laps under green", 7f); }
			}
			s_break = s_last = false; s_was = 0; s_noted = false; if (s_f.choose || s_f.old) StartFormation.Plain();
		}
		private static void Laps(IntPtr obs, int laps, string why)
		{
			int old = Marshal.ReadInt32(obs, LAPS); if (laps == old || laps < 1 || laps > 4000) return;
			Marshal.WriteInt32(obs, LAPS, laps); Say(why + ": the race ends after lap " + laps + ", not " + old);
		}

		// a yellow is about to come out on the last lap: the game would end the race there. Two laps more for that moment, and the restart sets it right
		private static void Last(IntPtr obs, int tick, int lead)
		{
			if (s_raised > 0) { if (tick > s_raisedAt + 10 || tick < s_raisedAt) { Marshal.WriteInt32(obs, LAPS, s_raised); s_raised = 0; } return; }      // it did not come
			if (!s_final) return;
			int at = Marshal.ReadInt32(obs, CALLED), laps = Marshal.ReadInt32(obs, LAPS); if (at < tick || at - tick > 2 || lead < laps || Marshal.ReadByte(obs, FINISHED) != 0) return;
			s_raised = laps; s_raisedAt = tick; Marshal.WriteInt32(obs, LAPS, laps + 2); Say("yellow on the last lap: the race goes on");
		}

		private static int Number(IntPtr obs) { int n = Marshal.ReadInt32(obs, CARS); return n < 0 || n > 48 ? 0 : n; }
		private static IntPtr At(IntPtr obs, int i) { return new IntPtr(obs.ToInt64() + FIRST + i * SIZE); }
		private static IntPtr Car(IntPtr obs, int num) { for (int i = 0; i < Number(obs); i++) if (Marshal.ReadInt32(At(obs, i)) == num) return At(obs, i); return IntPtr.Zero; }
		// the engine's own list of the cars, Zero = no race
		internal static IntPtr Observer(IntPtr b)
		{
			IntPtr rc = Marshal.ReadIntPtr(b, AiMistakes.RVA_RACE_CONTROL); if (!CautionDrive.Known(b, rc)) return IntPtr.Zero;
			IntPtr obs = Marshal.ReadIntPtr(rc, OBSERVER); return obs == IntPtr.Zero || Marshal.ReadIntPtr(obs).ToInt64() != b.ToInt64() + RVA_OBSERVER_VT ? IntPtr.Zero : obs;
		}
		// Heat 5's own overtime sign: 1 = the race went past its last lap under yellow, 0 = no, -1 = not known
		internal static int OvertimeSign()
		{
			IntPtr b = PitRoad.Engine(); if (b == IntPtr.Zero) return -1; IntPtr obs = Observer(b); return obs == IntPtr.Zero ? -1 : Marshal.ReadByte(obs, OVERTIME) != 0 ? 1 : 0;
		}
		internal static int Lead(IntPtr obs) { int m = 0; for (int i = 0; i < Number(obs); i++) m = Math.Max(m, Marshal.ReadInt32(At(obs, i), 8)); return m; }
		private static bool AllIn(IntPtr obs) { for (int i = 0; i < Number(obs); i++) if ((Marshal.ReadInt32(At(obs, i), 4) & 12) == 0) return false; return true; }
		private static List<SegmentMath.Entry> Field(IntPtr obs)
		{
			List<SegmentMath.Entry> l = new List<SegmentMath.Entry>();
			for (int i = 0; i < Number(obs); i++)
			{
				IntPtr e = At(obs, i); int num = Marshal.ReadInt32(e), lap = Marshal.ReadInt32(e, 0x20); if (num < 0 || num >= N || (Marshal.ReadInt32(e, 4) & 4) != 0) continue;
				l.Add(new SegmentMath.Entry { car = num, lap = (short)(lap & 0xffff), sector = lap >> 16, time = Marshal.ReadInt32(e, 0x1c), what = Marshal.ReadInt32(e, 0x34), stop = PitRoad.F(e, 0x44), round = Marshal.ReadInt32(e, 0x48), noPass = false });
			}
			return l;
		}
		private static void Say(string what) { Entrypoint.Log("segments: " + what); }
	}
}
