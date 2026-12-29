using System;

namespace H5PitRoad
{
	// Rounds of a championship in the order they are raced (tested outside the game: tools/test_round_order.cs).
	internal static class RoundOrder
	{
		// of = round of every race, playoff = is round i one of the playoffs. Returns the new list as old numbers, null = in order already, or not a list we understand (then why says so).
		internal static int[] Order(int[] of, bool[] playoff, out string why)
		{
			why = null; int n = playoff.Length; if (n < 2 || of.Length == 0) return null;
			int[] list = new int[n]; bool[] seen = new bool[n]; int k = 0;
			if (!playoff[0] && Array.IndexOf(of, 0) < 0) { list[k++] = 0; seen[0] = true; }		// a regular season without races stays in front
			for (int i = 0; i < of.Length; i++)
			{
				int r = of[i]; if (r < 0 || r >= n) { why = "race " + (i + 1) + " has round " + r + " of " + n; return null; }
				if (i > 0 && of[i - 1] == r) continue;
				if (seen[r]) { why = "round " + r + " is raced in two parts"; return null; }
				seen[r] = true; list[k++] = r;
			}
			if (k < n) { why = "a round without races"; return null; }
			for (int i = 0; i < n; i++) if (list[i] != i) return list;
			return null;
		}

		// new number of every old one
		internal static int[] Where(int[] order) { int[] w = new int[order.Length]; for (int i = 0; i < w.Length; i++) w[order[i]] = i; return w; }
		internal static int At(int[] where, int old) { return old >= 0 && old < where.Length ? where[old] : old; }		// -1 = no round reached
	}
}
