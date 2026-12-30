// The Daytona Duels in numbers (tools/test_duels.cs). A driver is known here by his place in qualifying, 0 = pole.
using System;
using System.Collections.Generic;

namespace H5AllTracks
{
	internal static class DuelMath
	{
		// odd places into the first Duel, even ones into the second. Split screen: both players into the same one, the second one trades with the driver next to him
		internal static List<int>[] Split(int n, IList<int> players)
		{
			int[] duel = new int[n]; for (int i = 0; i < n; i++) duel[i] = i % 2;
			for (int k = 1; k < players.Count; k++)
			{
				int p = players[k]; if (duel[p] == duel[players[0]]) continue;
				int with = (p ^ 1) < n ? p ^ 1 : p - 1; if (with < 0 || players.Contains(with) || duel[with] == duel[p]) { with = -1; for (int i = 0; i < n && with < 0; i++) if (duel[i] != duel[p] && !players.Contains(i)) with = i; }
				if (with < 0) continue; int d = duel[p]; duel[p] = duel[with]; duel[with] = d;
			}
			List<int>[] r = { new List<int>(), new List<int>() }; for (int i = 0; i < n; i++) r[duel[i]].Add(i); return r;
		}

		// the Duel nobody sees: from the start order, with the draft's luck, and about one in eight in a wreck
		internal static List<int> Simulate(IList<int> start, Random rnd)
		{
			List<KeyValuePair<double, int>> l = new List<KeyValuePair<double, int>>();
			for (int i = 0; i < start.Count; i++)
			{
				double luck = (rnd.NextDouble() + rnd.NextDouble() + rnd.NextDouble() - 1.5) * start.Count * 0.9; if (rnd.Next(8) == 0) luck += start.Count;
				l.Add(new KeyValuePair<double, int>(i + luck, start[i]));
			}
			l.Sort((a, b) => a.Key != b.Key ? a.Key.CompareTo(b.Key) : a.Value.CompareTo(b.Value)); List<int> r = new List<int>(); foreach (KeyValuePair<double, int> k in l) r.Add(k.Value); return r;
		}

		// the 500: first row = the two fastest of qualifying, behind them the first Duel on the inside, the second on the outside
		internal static List<int> Grid(int n, IList<int> one, IList<int> two)
		{
			List<int> g = new List<int>(); for (int i = 0; i < 2 && i < n; i++) g.Add(i);
			List<int> a = Rest(one, g), b = Rest(two, g);
			for (int i = 0; i < a.Count || i < b.Count; i++) { if (i < a.Count) g.Add(a[i]); if (i < b.Count) g.Add(b[i]); }
			for (int i = 0; i < n; i++) if (!g.Contains(i)) g.Add(i);                              // nobody is lost
			return g;
		}
		private static List<int> Rest(IList<int> l, List<int> without) { List<int> r = new List<int>(); foreach (int i in l) if (!without.Contains(i) && !r.Contains(i)) r.Add(i); return r; }
	}
}
