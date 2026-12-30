// NH5 Enhancements - the arithmetic of the all-star race formats (2026-12-28), without the game: tools/test_segments.cs runs it. The rest is in SegmentRace.cs.
using System;
using System.Collections.Generic;

namespace H5PitRoad
{
	internal static class SegmentMath
	{
		// one car as race control has it when it lines up the field. Times are steps of the engine.
		internal struct Entry { public int car, what, round, lap, sector, time; public float stop; public bool noPass; }
		internal const int PITS = 1;

		private static int Ahead(Entry a, Entry b)
		{
			if (a.lap != b.lap) return b.lap.CompareTo(a.lap);
			if (a.sector != b.sector) return b.sector.CompareTo(a.sector);
			return a.time != b.time ? a.time.CompareTo(b.time) : a.car.CompareTo(b.car);
		}
		internal static List<Entry> Order(List<Entry> field) { List<Entry> l = new List<Entry>(field); l.Sort(Ahead); return l; }

		// the order of the restart, as the engine's own function (0x62960) makes it: who stayed out, then who pitted by the time of the stop, then the lapped cars, the free pass, the wave-around
		internal static List<int> LineUp(List<Entry> field) { Dictionary<int, int> kind; return LineUp(field, out kind); }
		// kind by car: 0 = lead lap, 1 = laps down, 2 = free pass, 3 = waved around
		internal static List<int> LineUp(List<Entry> field, out Dictionary<int, int> kind)
		{
			kind = new Dictionary<int, int>(); Dictionary<int, int> k_ = kind; List<Entry> l = Order(field); int n = l.Count; if (n == 0) return new List<int>();
			 Entry first = l[0]; int lucky = -1;
			foreach (Entry e in l) kind[e.car] = Lead(first, e) ? 0 : 1;
			foreach (Entry e in l) if (kind[e.car] == 1 && !e.noPass) { lucky = e.car; break; }
			if (lucky >= 0) { kind[lucky] = 2; int i = l.FindIndex(x => x.car == lucky); Entry e = l[i]; l.RemoveAt(i); l.Add(e); }
			for (int r = 0; r <= 2; r++) Stops(l, r, x => k_[x.car] == 0);
			bool all = true; foreach (Entry e in l) if (kind[e.car] == 0 && e.what != PITS) all = false;
			if (all)
			{
				List<Entry> wave = l.FindAll(x => k_[x.car] == 1 && x.what != PITS);
				foreach (Entry e in wave) { kind[e.car] = 3; l.Remove(e); l.Add(e); }
			}
			for (int r = 0; r <= 2; r++) Stops(l, r, x => k_[x.car] != 0);
			List<int> order = new List<int>(); for (int k = 0; k <= 3; k++) foreach (Entry e in l) if (kind[e.car] == k) order.Add(e.car);
			return order;
		}
		private static bool Lead(Entry first, Entry e) { return Down(first, e) == 0; }
		private static int Down(Entry first, Entry e)
		{
			int d = first.lap - e.lap; if (d != 0 && (e.sector > first.sector || (e.sector == first.sector && e.time < first.time))) d--;
			return d;
		}
		private static void Stops(List<Entry> l, int round, Predicate<Entry> who)
		{
			List<KeyValuePair<float, Entry>> out_ = new List<KeyValuePair<float, Entry>>();
			for (int i = 0; i < l.Count; i++) if (who(l[i]) && l[i].what == PITS && l[i].round == round) { out_.Add(new KeyValuePair<float, Entry>((out_.Count + 1) * 0.5f + l[i].stop, l[i])); l.RemoveAt(i--); }
			for (int k = 1; k < out_.Count; k++) for (int j = k; j > 0 && out_[j].Key < out_[j - 1].Key; j--) { KeyValuePair<float, Entry> t = out_[j]; out_[j] = out_[j - 1]; out_[j - 1] = t; }      // a stable sort
			foreach (KeyValuePair<float, Entry> p in out_) l.Add(p.Value);
		}

		// the average finish of the segments so far, 0 = none known. places[segment, car], 1 = the winner. Not in a segment (garage) = one place behind its last car
		internal static float Average(int[,] places, int segments, int car)
		{
			int sum = 0; for (int s = 0; s < segments; s++) { int p = places[s, car]; if (p <= 0) { for (int c = 0; c < places.GetLength(1); c++) p = Math.Max(p, places[s, c]); p++; } sum += p; }
			return segments <= 0 ? 0f : (float)sum / segments;
		}
		// the whole field by average, a tie goes to the better finish of the last segment (2026-12-29, tester's rule sheet: "the running order ... will be repositioned based on the average finish"; until test44 only the cars on the lead lap).
		// They share out what the lead-lap cars were ranked by (lap, sector, time); the others line up behind the last of those by time, so nobody is a lap down: the engine gives the laps back itself (0x62960: laps of the rank - laps driven)
		internal static List<Entry> ByAverage(List<Entry> field, int[,] places, int segments)
		{
			List<Entry> l = Order(field), lead = new List<Entry>(); foreach (Entry e in l) if (Lead(l[0], e)) lead.Add(e);
			List<Entry> spots = new List<Entry>(lead); lead = l;
			lead.Sort((a, b) =>
			{
				float x = Average(places, segments, a.car), y = Average(places, segments, b.car); if (x <= 0f) x = 999f; if (y <= 0f) y = 999f;
				return Math.Abs(x - y) > 0.001f ? x.CompareTo(y) : Ahead(a, b);
			});
			for (int i = 0; i < lead.Count; i++) { Entry e = lead[i], at = spots[Math.Min(i, spots.Count - 1)]; e.lap = at.lap; e.sector = at.sector; e.time = at.time; if (i > 0 && e.lap == lead[i - 1].lap && e.sector == lead[i - 1].sector && e.time <= lead[i - 1].time) e.time = lead[i - 1].time + 1; lead[i] = e; }
			return lead;
		}

		// laps of segment i of a race that has breaks after the laps ends[0..n-1]
		internal static int Laps(int[] ends, int n, int total, int i) { return (i < n ? ends[i] : total) - (i == 0 ? 0 : ends[i - 1]); }
		// a race whose last laps must be under green: its length after a caution. was = length when the yellow came out, at = the lap the leader was on then, now = the lap he is on when the field is lined up
		internal static int Green(int was, int at, int now) { return Math.Max(was + (now - at) + 1, now + 2); }

		// two laps or less were left: a green-white-checkered finish
		// the laps the race counts as planned, after it was found to have `laps` of them with the leader on lap `at`. Heat 5's engine adds laps only at the end (overtime); the Late Model mod's engine adds the caution's laps wherever it was: 33 became 35 on lap 8, and the ticker said OVERTIME for the rest of the race (tester's picture 2026-12-29)
		internal static int Planned(int planned, int before, int laps, int at) { return planned <= 0 || at <= 1 || laps < planned || (laps > before && before - at > 2) ? laps : planned; }
		internal static bool Overtime(int end, int now) { return end - now <= 2; }

		// NASCAR's restarts until June 2009: the lead lap single file on the outside, who is laps down beside them on the inside; free pass and wave-around at the tail. With LATE laps or less to go
		// one line, the lead lap in front. kind[place] as LineUp gives it; col 0 = outside, 1 = inside
		internal const int LATE = 10;
		// kind[place] for Old: the free pass and the wave-around give one lap back; who is still laps down after it belongs on the inside (tester 2026-12-29). down[place] = laps down before it
		internal static void OldKinds(List<Entry> field, List<int> order, Dictionary<int, int> kinds, int[] kind, int[] down)
		{
			if (field.Count == 0) return; Entry first = Order(field)[0];
			for (int p = 0; p < order.Count && p < kind.Length; p++) { int car = order[p], k = kinds[car]; down[p] = Down(first, field.Find(x => x.car == car)); kind[p] = k >= 2 && down[p] >= 2 ? 1 : k; }
		}
		internal static void Old(int n, int[] kind, int toGo, int[] col, int[] row)
		{
			int a = 0, b = 0; bool tail = false;
			for (int p = 0; p < n; p++)
			{
				if (toGo > LATE && kind[p] == 1) { col[p] = 1; row[p] = b++; continue; }
				if (kind[p] >= 2 && !tail) { tail = true; a = Math.Max(a, b); }
				col[p] = 0; row[p] = a++;
			}
		}

		internal const int AUTO = -1;
		// the choose rule: place by place every driver takes the lane that suits him. taste[place] = how many rows further back he would go for column 1 (minus: for column 0). want[place] = already chosen, or AUTO
		internal static void Choose(int n, float[] taste, int[] want, int[] col, int[] row)
		{
			int a = 0, b = 0;
			for (int p = 0; p < n; p++)
			{
				int c = want[p] != AUTO ? want[p] : a <= b - taste[p] ? 0 : 1;
				col[p] = c; row[p] = c == 0 ? a++ : b++;
			}
		}
	}
}
