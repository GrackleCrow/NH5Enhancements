// NH5 Enhancements - the points of a season as the cars run now, by the game's own rules (SeasonProgress: calc_points_for_finish_position, SortStandingsInfoForBracket). Numbers only, no game types: tested outside the
// game (tools/test_points_now.cs). Used by AsTheyRun.cs.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace H5PitRoad
{
	internal static class PointsNow
	{
		internal const int FINISH = 1, STAGE = 2;                                       // SeasonBracket.PointsRulesFlags
		internal const int LEADER_SAFE = 0, WINS = 1, POINTS = 2;                       // SeasonBracket.AdvancementRules
		internal sealed class Driver { public int id, points, wins, run = -1, stage, car = -1, rival = -1; public float need; public bool win, inside; public string why; public bool alive = true, counts = true; public int now; }      // run = place in the race from 0, -1 = not in it; alive = still in the playoffs, counts = high enough in points for a win to count
		internal sealed class Row { public int place; public Driver who; public string value; public bool inside, mine; }
		internal sealed class Page { public string title; public readonly List<Row> rows = new List<Row>(); public bool cut; }
		// what the round is: rules = its points, advance = how one gets on, keep = how many get on (0 = no cut), field = drivers still in, top = place in points a win needs, playoffs = this round is one, last = the title is decided, title = a season without playoffs: points alone decide
		internal struct Round { public int rules, advance, keep, field, top, left, races, pool; public bool playoffs, last, title; }

		// the round after this one in the order they are raced, -1 = this is the last. of = round of every race of the season. The list of rounds is not in that order in a championship of your own: the game's builder puts the
		// regular season first, then the last round, the one before it ... (2026-12-28, tester)
		internal static int Next(int[] of, int now, out int races, out int left)
		{
			races = left = 0; int next = -1;
			for (int i = 0; i < of.Length; i++) { if (of[i] == of[now]) { races++; if (i >= now) left++; } else if (i > now && next < 0) next = of[i]; }
			return next;
		}
		// pool = so many of the first in points the game sorts by wins (0 = all): when they all get on, points alone decide
		internal static int Rule(int advance, int pool, int keep) { return advance == WINS && pool > 0 && pool <= keep ? POINTS : advance; }

		internal static int ForPlace(int place) { return place == 0 ? 40 : place < 0 ? 1 : Math.Max(1, 35 - (place - 1)); }

		// the regular season shows the cut line in its last fifth, at least in the last two races
		internal static bool Near(Round r) { return r.playoffs || r.left <= Math.Max(2, (r.races + 4) / 5); }

		private static void Count(List<Driver> all, Round r)
		{
			foreach (Driver d in all)
			{
				d.now = d.points; if (d.run < 0) continue;                                 // not in this race: no points
				if ((r.rules & FINISH) != 0) d.now += ForPlace(d.run);
				if ((r.rules & STAGE) != 0) d.now += d.stage;
			}
		}

		// how much each driver has at stake as they run now: need 0..1, rival = who takes it from him or holds what he needs, win = only a win helps (Desperation.cs)
		internal static void Wants(List<Driver> all, int me, Round r)
		{
			foreach (Driver d in all) { d.need = 0f; d.rival = -1; d.win = d.inside = false; d.why = ""; }
			Count(all, r); float late = 1f / (1f + 0.6f * Math.Max(0, r.left - 1)); int reach = 20 + 25 * Math.Max(0, r.left - 1);      // points that can still turn around
			List<Driver> table = new List<Driver>(all); table.Sort(delegate(Driver a, Driver b) { return ByPoints(a, b, me); });
			if (table.Count < 2 || !Near(r)) return;
			if (r.playoffs && r.last)
			{
				List<Driver> f = table.FindAll(delegate(Driver d) { return d.alive && d.run >= 0; }); if (f.Count < 2) return;
				f.Sort(delegate(Driver a, Driver b) { return a.run.CompareTo(b.run); });
				for (int i = 0; i < f.Count; i++) Give(f[i], i == 0 ? 0.7f * late : (f[i].run - f[0].run <= 5 ? 1f : 0.8f) * late, f[i == 0 ? 1 : 0], i == 0 ? "leads the title" : "races for the title");
				return;
			}
			if (r.keep > 0)
			{
				List<Driver> order = Order(table, r, me); if (order.Count <= r.keep) return;
				Driver last = order[r.keep - 1], out1 = order[r.keep]; bool wins = r.advance != POINTS;
				for (int i = 0; i < order.Count; i++)
				{
					Driver d = order[i]; if (d.run < 0) continue;
					if (i < r.keep)
					{
						if (r.advance == LEADER_SAFE && i == 0 || wins && d.counts && Wins(d) > (out1.counts ? Wins(out1) : 0)) continue;      // is in
						int lead = d.now - out1.now; Give(d, 0.7f * late * Part(lead, 12), out1, "in by " + Num(lead)); d.inside = true;
						continue;
					}
					int gap = last.now - d.now; bool shut = wins && (Wins(last) > Wins(d) || last.counts && !d.counts); float points = shut ? 0f : late * Part(gap, reach);
					if (points > 0f) Give(d, points, last, "out by " + Num(gap));
					if (!wins || r.left > (r.playoffs ? 3 : 2) || d.run > 14) continue;
					float win = late * (d.run <= 2 ? 1f : d.run <= 5 ? 0.85f : d.run <= 9 ? 0.6f : 0.3f); if (win > d.need && Helps(d, all, r, me)) { Give(d, win, null, "needs the win"); d.win = true; }
				}
				return;
			}
			if (!r.title) return;
			for (int i = 0; i < table.Count; i++)
			{
				if (table[i].run < 0) continue; int gap = table[0].now - table[i].now, lead = table[0].now - table[1].now;
				if (i == 0) Give(table[0], 0.7f * late * Part(lead, reach), table[1], "leads the points by " + Num(lead)); else Give(table[i], late * Part(gap, reach), table[0], Num(gap) + " behind in points");
			}
		}
		private static float Part(int gap, int of) { return Math.Max(0f, Math.Min(1f, 1f - Math.Max(0, gap) / (float)of)); }
		private static void Give(Driver d, float need, Driver rival, string why) { d.need = need; d.rival = rival == null || rival.run < 0 ? -1 : rival.id; d.why = why; }
		// would he be in if he won this race?
		private static bool Helps(Driver d, List<Driver> all, Round r, int me)
		{
			Driver first = all.Find(delegate(Driver x) { return x.run == 0; }); int run = d.run; if (first == null || first == d) return false;
			try
			{
				first.run = run; d.run = 0; Count(all, r);
				List<Driver> t = new List<Driver>(all); t.Sort(delegate(Driver a, Driver b) { return ByPoints(a, b, me); });
				int at = Order(t, r, me).IndexOf(d); return at >= 0 && at < r.keep;
			}
			finally { first.run = 0; d.run = run; Count(all, r); Order2(all, r, me); }
		}
		private static void Order2(List<Driver> all, Round r, int me) { List<Driver> t = new List<Driver>(all); t.Sort(delegate(Driver a, Driver b) { return ByPoints(a, b, me); }); Order(t, r, me); }      // Driver.counts as it was

		internal static Page Make(List<Driver> all, int me, Round r, int rows)
		{
			Count(all, r);
			List<Driver> table = new List<Driver>(all); table.Sort(delegate(Driver a, Driver b) { return ByPoints(a, b, me); });
			Page p = new Page(); int mine = table.FindIndex(delegate(Driver d) { return d.id == me; });
			if (r.playoffs && r.last) { Final(p, table, mine, me, rows); return p; }
			if (r.keep > 0 && Near(r))
			{
				List<Driver> order = Order(table, r, me);
				if (order.Count > r.keep) { Bubble(p, order, table, mine, r, me, rows); return p; }
			}
			if (r.title && Near(r)) { Title(p, table, mine, me, rows); return p; }
			p.title = "As They Run"; int from = Math.Max(0, Math.Min(mine - rows / 2, table.Count - rows));
			if (r.title && from > 0 && mine > 0) { Add(p, 0, table[0], me, Gap(table[0].now - table[mine].now), false); from++; rows--; from = Math.Min(from, mine - 1); }      // the leader stays in sight; one row less around you
			for (int i = from; i < table.Count && i < from + rows; i++) Add(p, i, table[i], me, i == mine ? Num(table[i].now) : mine < 0 ? Num(table[i].now) : Gap(table[i].now - table[mine].now), false);
			return p;
		}

		private static int Wins(Driver d) { return d.wins + (d.run == 0 ? 1 : 0); }      // the leader has won, as they run
		private static int ByPoints(Driver a, Driver b, int me) { if (a.now != b.now) return b.now.CompareTo(a.now); if (a.id == b.id) return 0; return a.id == me ? -1 : b.id == me ? 1 : a.id.CompareTo(b.id); }
		private static int ByWins(Driver a, Driver b, int me) { int x = Wins(b).CompareTo(Wins(a)); return x != 0 ? x : ByPoints(a, b, me); }

		// who would get on, best first. Leader safe: the leader in points is in, then wins count, but only from the first places in points
		private static List<Driver> Order(List<Driver> table, Round r, int me)
		{
			List<Driver> l = new List<Driver>();
			if (r.playoffs) { foreach (Driver d in table) if (d.alive) l.Add(d); } else l.AddRange(table);
			if (r.advance == POINTS || l.Count < 1) return l;
			if (r.advance == WINS) { int f0 = r.pool > 0 ? r.pool : r.field, n = f0 > 0 ? Math.Min(f0, l.Count) : l.Count; List<Driver> f = l.GetRange(0, n); f.Sort(delegate(Driver a, Driver b) { return ByWins(a, b, me); }); f.AddRange(l.GetRange(n, l.Count - n)); return f; }
			Dictionary<int, int> at = new Dictionary<int, int>(); for (int i = 0; i < table.Count; i++) at[table[i].id] = i;
			int first = table[0].id; foreach (Driver d in l) d.counts = r.top <= 0 || at[d.id] < r.top;
			l.Sort(delegate(Driver a, Driver b)
			{
				if (a.id == b.id) return 0; if (a.id == first) return -1; if (b.id == first) return 1;
				if (a.counts != b.counts) return a.counts ? -1 : 1;
				return ByWins(a, b, me);
			});
			return l;
		}

		// around the cut line; you are always on it: at the top when you are safe, at the bottom when you are far off or out
		private static void Bubble(Page p, List<Driver> order, List<Driver> table, int mine, Round r, int me, int rows)
		{
			p.cut = true; p.title = r.playoffs ? "Round of " + Num(r.field > 0 ? r.field : order.Count) + " - Top " + Num(r.keep) : "The Bubble - Top " + Num(r.keep);
			int n = order.Count, k = r.keep, at = order.FindIndex(delegate(Driver d) { return d.id == me; }), from = k - 2, to = k + rows - 3;      // two above the line, three below
			if (at == from - 1) { from--; to--; } else if (at < from || at > to) to--;                                       // one row is yours
			List<int> show = new List<int>(); for (int i = Math.Max(0, from); i <= to && i < n; i++) show.Add(i);
			if (at >= 0 && !show.Contains(at)) show.Add(at);
			show.Sort(); int want = at < 0 && mine >= 0 ? rows - 1 : rows;
			for (int i = show[0] - 1; i >= 0 && show.Count < want; i--) if (!show.Contains(i)) show.Insert(0, i);             // few cars below the line
			for (int i = k - 1; i >= 0 && show.Count < want; i--) if (!show.Contains(i)) { show.Add(i); show.Sort(); }
			foreach (int i in show) Put(p, order, i, r, me);
			if (at < 0 && mine >= 0) Add(p, mine, table[mine], me, Num(table[mine].now), false);                             // out of the playoffs: place and points of the season
		}
		private static void Put(Page p, List<Driver> order, int i, Round r, int me)
		{
			Driver d = order[i], last = order[r.keep - 1], out1 = order[r.keep]; bool inside = i < r.keep, wins = r.advance != POINTS; string v;
			if (inside) v = wins && d.counts && Wins(d) > (out1.counts ? Wins(out1) : 0) ? "Win" : Gap(d.now - out1.now);                      // more winners than places: points decide
			else v = wins && (Wins(last) > Wins(d) || last.counts && !d.counts) ? "Out" : Gap(d.now - last.now, true);      // every place is taken by a winner
			Add(p, i, d, me, v, inside);
		}

		// the last round: the best of those still in wins the title, so the place on the track is what counts
		private static void Final(Page p, List<Driver> table, int mine, int me, int rows)
		{
			int n = 0; bool there = false; foreach (Driver d in table) if (d.alive) n++;
			p.title = "Championship " + Num(n); int k = 0;
			foreach (Driver d in table)
			{
				if (!d.alive) continue; if (p.rows.Count >= rows) break;
				Add(p, k++, d, me, d.run < 0 ? "---" : "P" + Num(d.run + 1), true); if (d.id == me) there = true;
			}
			if (!there && mine >= 0) { if (p.rows.Count >= rows) p.rows.RemoveAt(rows - 1); Add(p, mine, table[mine], me, table[mine].run < 0 ? "---" : "P" + Num(table[mine].run + 1), false); }
		}

		// the last races without playoffs: the top of the table and what each is behind, you at the bottom when you are further back
		private static void Title(Page p, List<Driver> table, int mine, int me, int rows)
		{
			p.title = "Title Race";
			for (int i = 0; i < table.Count && i < rows; i++)
			{
				int k = i == rows - 1 && mine >= rows ? mine : i;
				Add(p, k, table[k], me, k == 0 ? Num(table[0].now) : Gap(table[k].now - table[0].now, true), false);
			}
		}

		private static void Add(Page p, int i, Driver d, int me, string v, bool inside) { p.rows.Add(new Row { place = i + 1, who = d, value = v, inside = inside, mine = d.id == me }); }
		private static string Num(int n) { return n.ToString(CultureInfo.InvariantCulture); }
		private static string Gap(int n) { return Gap(n, false); }
		private static string Gap(int n, bool below) { return n > 0 ? "+" + Num(n) : n == 0 && below ? "-0" : n == 0 ? "+0" : Num(n); }
	}
}
