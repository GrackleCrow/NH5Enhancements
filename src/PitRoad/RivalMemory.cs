// NH5 Enhancements - setting AI Retaliation: what the drivers think of you is kept from race to race in a career and in a championship (2026-12-26, tester
// ). A small text file next to the other settings; the game's own saves are only read, never written.
// Every driver has two numbers: before = when the race began, after = where he stands now. The same race again (a restart, or left and driven later) begins with "before", the next one with "after".
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace H5PitRoad
{
	internal static class RivalMemory
	{
		private sealed class Driver { public float before, after; public string name = ""; }
		private sealed class Book { public string season = "", stamp = ""; public long order = -1; public readonly Dictionary<string, Driver> drivers = new Dictionary<string, Driver>(); }
		private static Dictionary<string, Book> s_books; private static Book s_open; private static bool s_changed, s_broken;
		private static string s_file;

		internal static bool Open { get { return s_open != null; } }
		internal static void Close() { if (s_open != null) Save(); s_open = null; }

		// key: "career" or "championship 2"; season: another one in the same place = a new championship; order: grows with every race; stamp: this race. Returns what it did, for the log
		internal static string Begin(string file, string key, string season, long order, string stamp)
		{
			s_file = file; s_open = null;
			if (s_books == null) Load();
			Book b; string did;
			if (!s_books.TryGetValue(key, out b)) { s_books[key] = b = new Book(); did = "first race"; }
			else if (b.season != season || order < b.order) { s_books[key] = b = new Book(); did = "a new one: everybody starts at 0"; }
			else if (b.stamp == stamp) { foreach (Driver d in b.drivers.Values) d.after = d.before; did = "the same race again: as it was before it"; }
			else { foreach (Driver d in b.drivers.Values) d.before = d.after; did = "next race"; }
			b.season = season; b.order = order; b.stamp = stamp;
			s_open = b; s_changed = true;
			return did;
		}

		internal static bool Get(string id, out float points)
		{
			points = 0f; Driver d;
			if (s_open == null || !s_open.drivers.TryGetValue(id, out d)) return false;
			points = d.before; return true;
		}

		internal static void Put(string id, string name, float points)
		{
			if (s_open == null || float.IsNaN(points)) return;
			points = Math.Max(-100f, Math.Min(100f, points)); name = name ?? "";
			Driver d;
			if (!s_open.drivers.TryGetValue(id, out d)) { if (Math.Abs(points) < 1f) return; s_open.drivers[id] = d = new Driver(); }
			if (Math.Abs(d.after - points) >= 0.5f || d.name != name) { d.after = points; d.name = name; s_changed = true; }
		}

		internal static void Save()
		{
			if (!s_changed || s_broken || s_file == null || s_books == null) return;
			try
			{
				StringBuilder t = new StringBuilder("# NH5 Enhancements: what the drivers think of you, career and championships. -100 rival .. 100 friend. Delete this file to start over.\r\n");
				foreach (KeyValuePair<string, Book> k in s_books)
				{
					Book b = k.Value;
					t.Append("[race]\t" + k.Key + "\t" + Clean(b.season) + "\t" + b.order.ToString(CultureInfo.InvariantCulture) + "\t" + Clean(b.stamp) + "\r\n");
					foreach (KeyValuePair<string, Driver> d in b.drivers)
						t.Append(Clean(d.Key) + "\t" + Num(d.Value.before) + "\t" + Num(d.Value.after) + "\t" + Clean(d.Value.name) + "\r\n");
				}
				string part = s_file + ".new";
				File.WriteAllText(part, t.ToString(), new UTF8Encoding(false));
				if (File.Exists(s_file)) File.Delete(s_file);
				File.Move(part, s_file);
				s_changed = false;
			}
			catch (Exception ex) { s_broken = true; Entrypoint.Log("AI anger: " + Path.GetFileName(s_file) + " not written: " + ex.Message); }
		}

		private static void Load()
		{
			s_books = new Dictionary<string, Book>(); s_broken = false;
			try
			{
				string from = File.Exists(s_file) ? s_file : s_file + ".new";                     // the game went down between the two steps of a save
				if (!File.Exists(from)) return;
				Book b = null;
				foreach (string line in File.ReadAllLines(from))
				{
					if (line.Length == 0 || line[0] == '#') continue;
					string[] c = line.Split('\t'); long o; float x, y;
					if (c[0] == "[race]")
					{
						b = null;
						if (c.Length >= 5 && long.TryParse(c[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out o)) { b = new Book(); b.season = c[2]; b.order = o; b.stamp = c[4]; s_books[c[1]] = b; }
					}
					else if (b != null && c.Length >= 3 && float.TryParse(c[1], NumberStyles.Float, CultureInfo.InvariantCulture, out x) && float.TryParse(c[2], NumberStyles.Float, CultureInfo.InvariantCulture, out y))
						b.drivers[c[0]] = new Driver { before = Math.Max(-100f, Math.Min(100f, x)), after = Math.Max(-100f, Math.Min(100f, y)), name = c.Length > 3 ? c[3] : "" };
				}
			}
			catch (Exception ex) { s_broken = true; Entrypoint.Log("AI anger: " + Path.GetFileName(s_file) + " not read, nothing is saved: " + ex.Message); }
		}

		private static string Num(float f) { return f.ToString("0.#", CultureInfo.InvariantCulture); }
		private static string Clean(string s) { return (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '); }
	}
}
