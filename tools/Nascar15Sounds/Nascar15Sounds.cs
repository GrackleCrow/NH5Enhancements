// The Windows half of get-nascar15-sounds: the same as the .py, compiled by PowerShell when it runs (C# 5, .NET Framework 4). See get-nascar15-sounds.py for the how.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

public static class Nascar15Sounds
{
	private static readonly string[] Tires = { "dam_tyre_blow", "tire_blow", "dam_tyre_flap", "tire_flap" };

	private static string Text(string file) { try { return File.Exists(file) ? File.ReadAllText(file) : ""; } catch (Exception) { return ""; } }
	private static IEnumerable<string> Libraries(string steam)
	{
		List<string> roots = new List<string>(), done = new List<string>();
		if (!string.IsNullOrEmpty(steam)) roots.Add(steam);
		roots.Add(@"C:\Program Files (x86)\Steam"); roots.Add(@"C:\Program Files\Steam");
		foreach (string r in roots)
		{
			List<string> libs = new List<string> { r };
			string vdf = Path.Combine(Path.Combine(r, "steamapps"), "libraryfolders.vdf");
			foreach (Match m in Regex.Matches(Text(vdf), "\"path\"\\s+\"([^\"]+)\"")) libs.Add(m.Groups[1].Value.Replace("\\\\", "\\"));
			foreach (string l in libs) if (Directory.Exists(l) && !done.Contains(l.ToLowerInvariant())) { done.Add(l.ToLowerInvariant()); yield return l; }
		}
	}
	private static string Find(string steam, string name, Predicate<string> test)
	{
		foreach (string l in Libraries(steam)) { string p = Path.Combine(Path.Combine(Path.Combine(l, "steamapps"), "common"), name); if (test(p)) return p; }
		return null;
	}
	private static string[] Archives(string p) { string d = Path.Combine(p, "data"); return Directory.Exists(d) ? Directory.GetFiles(d, "ARCHIVE*.AR") : new string[0]; }
	private static bool IsN15(string p) { return !string.IsNullOrEmpty(p) && Archives(p).Length > 0; }
	private static bool IsHeat5(string p) { return !string.IsNullOrEmpty(p) && File.Exists(Path.Combine(p, "NASCARHeat5.exe")); }

	private class Sound { public string name; public long at; public int size; }

	// where "FSB5" stands in the archive
	private static List<long> Banks(FileStream f)
	{
		List<long> r = new List<long>(); byte[] b = new byte[(1 << 22) + 3]; long start = 0; int keep = 0;
		f.Position = 0;
		while (true)
		{
			int n = f.Read(b, keep, b.Length - keep); if (n <= 0) return r;
			int have = keep + n;
			for (int i = Array.IndexOf(b, (byte)'F', 0, have); i >= 0 && i + 4 <= have; i = Array.IndexOf(b, (byte)'F', i + 1, have - i - 1))
				if (b[i + 1] == 'S' && b[i + 2] == 'B' && b[i + 3] == '5') r.Add(start + i);
			keep = Math.Min(3, have); Buffer.BlockCopy(b, have - keep, b, 0, keep); start += have - keep;
		}
	}
	private static byte[] Read(FileStream f, long at, int n)
	{
		byte[] b = new byte[n]; f.Position = at; int got = 0;
		while (got < n) { int k = f.Read(b, got, n - got); if (k <= 0) throw new EndOfStreamException("the archive ends too early"); got += k; }
		return b;
	}
	private static List<Sound> Sounds(FileStream f, long at)
	{
		List<Sound> r = new List<Sound>(); if (at + 64 > f.Length) return r;
		byte[] h = Read(f, at, 64); uint version = BitConverter.ToUInt32(h, 4), count = BitConverter.ToUInt32(h, 8), heads = BitConverter.ToUInt32(h, 12), names = BitConverter.ToUInt32(h, 16), data = BitConverter.ToUInt32(h, 20), mode = BitConverter.ToUInt32(h, 24);
		int size = version == 1 ? 60 : 64;
		if (version > 1 || mode != 11 || count == 0 || count >= 20000 || names == 0 || at + size + (long)heads + names + data > f.Length || (long)heads + names > (1 << 26)) return r;
		byte[] b = Read(f, at + size, (int)(heads + names)); long body = at + size + heads + names; int p = 0; long[] offs = new long[count + 1]; offs[count] = data;
		for (int i = 0; i < count; i++)
		{
			ulong v = BitConverter.ToUInt64(b, p); p += 8; offs[i] = (long)(v >> 6 & 0xFFFFFFF) * 16; bool more = (v & 1) != 0;
			while (more) { uint c = BitConverter.ToUInt32(b, p); p += 4 + (int)(c >> 1 & 0xFFFFFF); more = (c & 1) != 0; }
		}
		for (int i = 0; i < count; i++)
		{
			int q = (int)heads + (int)BitConverter.ToUInt32(b, (int)heads + 4 * i), e = Array.IndexOf(b, (byte)0, q); if (e < 0) e = b.Length;
			r.Add(new Sound { name = Encoding.ASCII.GetString(b, q, e - q), at = body + offs[i], size = (int)(offs[i + 1] - offs[i]) });
		}
		return r;
	}

	private static readonly int[][] Rates = { new[] { 11025, 12000, 8000 }, null, new[] { 22050, 24000, 16000 }, new[] { 44100, 48000, 32000 } };
	private static readonly int[] V1L3 = { 0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320 }, V1L2 = { 0, 32, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320, 384 }, V2 = { 0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160 };
	private static int Frame(byte[] d, int i)
	{
		if (i + 4 > d.Length || d[i] != 0xFF || (d[i + 1] & 0xE0) != 0xE0) return 0;
		int ver = d[i + 1] >> 3 & 3, layer = 4 - (d[i + 1] >> 1 & 3), bits = d[i + 2] >> 4, rate = d[i + 2] >> 2 & 3;
		if (ver == 1 || (layer != 2 && layer != 3) || bits == 0 || bits == 15 || rate == 3) return 0;
		return (ver != 3 && layer == 3 ? 72 : 144) * (ver != 3 ? V2 : layer == 3 ? V1L3 : V1L2)[bits] * 1000 / Rates[ver][rate] + (d[i + 2] >> 1 & 1);
	}
	private static byte[] Mp3(byte[] d)
	{
		MemoryStream o = new MemoryStream(); int i = 0;
		while (i < d.Length) { int n = Frame(d, i); if (n > 0 && i + n <= d.Length) { o.Write(d, i, n); i += n; } else i++; }
		return o.ToArray();
	}

	// "" = done, else what went wrong. here = the folder with calls.txt, steam = Steam's folder from the registry or ""
	public static string Run(string here, string steam, string n15, string heat, bool remove)
	{
		try { return Work(here, steam, n15, heat, remove); }
		catch (UnauthorizedAccessException ex) { return "Stopped: " + ex.Message + "\nClose Heat 5, or right-click get-nascar15-sounds.bat and run it as administrator."; }
		catch (Exception ex) { return "Stopped: " + ex.Message; }
	}
	private static string Work(string here, string steam, string n15, string heat, bool remove)
	{
		const string both = "\nGive both folders:  get-nascar15-sounds.bat \"D:\\Games\\NASCAR 15\" \"D:\\Games\\NASCAR Heat 5\"";
		if (string.IsNullOrEmpty(heat)) heat = Find(steam, "NASCAR Heat 5", IsHeat5);
		if (!IsHeat5(heat)) return "NASCAR Heat 5 was not found." + both;
		string dir = Path.Combine(Path.Combine(heat, "H5TrackLoader"), "sounds"), calls = Path.Combine(dir, "start_call"), txt = Path.Combine(calls, "calls.txt");
		string stock = File.ReadAllText(Path.Combine(here, "calls.txt")); Dictionary<string, string> want = new Dictionary<string, string>();
		foreach (string raw in stock.Split('\n'))
		{
			string line = raw.Trim(); int at = line.IndexOf(':'); if (line.StartsWith("#") || at < 0 || line.StartsWith("volume")) continue;
			foreach (string x in line.Substring(at + 1).Split(',')) if (x.Trim() != "") want["boogity_" + x.Trim()] = Path.Combine(calls, x.Trim() + ".mp3");
		}
		for (int i = 0; i < Tires.Length; i += 2) want[Tires[i]] = Path.Combine(dir, Tires[i + 1] + ".mp3");
		if (remove)
		{
			int n = 0; foreach (string f in want.Values) if (File.Exists(f)) { File.Delete(f); n++; }
			if (File.Exists(txt) && File.ReadAllText(txt) == stock) File.Delete(txt);
			Console.WriteLine(n + " sounds removed."); return "";
		}
		if (string.IsNullOrEmpty(n15)) n15 = Find(steam, "NASCAR 15", IsN15);
		if (!IsN15(n15)) return "NASCAR '15 was not found." + both;
		if (!Directory.Exists(Path.Combine(heat, "H5TrackLoader"))) return "H5 Core is not installed in " + heat + ": install NH5 Enhancements first.";
		Console.WriteLine("NASCAR '15:    " + n15 + "\nNASCAR Heat 5: " + heat); Directory.CreateDirectory(calls);
		int all = want.Count; List<string> archives = new List<string>(Archives(n15)); archives.Sort((a, b) => a.Length != b.Length ? a.Length - b.Length : string.CompareOrdinal(a, b));
		foreach (string a in archives)
		{
			if (want.Count == 0) break;
			Console.WriteLine("reading " + Path.GetFileName(a) + " ...");
			using (FileStream f = new FileStream(a, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
				foreach (long at in Banks(f))
				{
					if (want.Count == 0) break;
					List<Sound> l; try { l = Sounds(f, at); } catch (ArgumentException) { continue; } catch (IndexOutOfRangeException) { continue; }
					foreach (Sound s in l)
					{
						string to; if (!want.TryGetValue(s.name, out to) || s.size <= 0 || s.at + s.size > f.Length) continue;
						byte[] d = Mp3(Read(f, s.at, s.size)); if (d.Length < 1000) continue;
						File.WriteAllBytes(to, d); want.Remove(s.name);
					}
				}
		}
		if (want.Count == all) return "No sounds found: this copy of NASCAR '15 stores them in another way.";
		Console.WriteLine((all - want.Count) + " of " + all + " sounds written to " + dir);
		if (want.Count > 0) Console.WriteLine("not found: " + string.Join(", ", new List<string>(want.Keys).ToArray()));
		if (File.Exists(txt)) Console.WriteLine("your calls.txt was kept"); else File.WriteAllText(txt, stock);
		Console.WriteLine("Done. They play the next time Heat 5 starts."); return "";
	}
}
