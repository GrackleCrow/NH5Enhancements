// Start Formation: how the field lines up for the start and for every restart: 2 Wide (the game), Single File, 3 Wide, 4 Wide.
// 2026-12-27, a mod tester.
// physimpl.dll has one formula for the place of a car in the line, in two spots: 0x18004f8d0 (puts the cars there) and 0x18004fa30 (AI drivers, and your car while the game drives it, hold it until
// the green): row = place / 2, two fixed distances from the middle of the track (track +0x94 / +0x9c), a row every 5.2 + 2.9 m, the second car 2.6 m back. Both spots are changed here to read
// the distance and the metres behind the leader from a table, one line per place. Nothing of the mod is called from the engine. The game's own bytes come back with 2 Wide and online.
// How many fit is worked out per track: half the width of the track (every piece has it, +0x54) at its narrowest where the field lines up.
using System;
using System.Runtime.InteropServices;
using HarmonyLib;

namespace H5PitRoad
{
	internal static class StartFormation
	{
		public static readonly string[] Labels = { "2 Wide", "Single File", "3 Wide", "4 Wide", "2000s" }, Keys = { "2wide", "single", "3wide", "4wide", "2000s" };
		internal const int OLD = 4;      // two wide at the start, restarts as NASCAR had them until June 2009 (SegmentRace.Old). 2026-12-29, tester
		private static readonly int[] Wide = { 2, 1, 3, 4, 2 };
		private const int PLACES = 64, RVA_PLACE = 0x4f8d0, RVA_SLOT = 0x4fac1, RVA_TRACK = 0xa3aa8, RVA_LINE = 0xa4420, RVA_VALID = 0xa4440, RVA_TIME = 0x85cb8, RVA_RC = 0xa43e0, STATE = 0x1d80;
		private const float EDGE = 1.6f, LEAST = 3f, MOST = 3.6f, CAR = 5.2009f, GAP = 2.9055f, BACK = 2.6005f;      // middle of a car to the edge / between two cars side by side, at least and at most / the game's own row
		private const string PLACE_OLD = "f30f1005504b0500448bc2f30f1015414b05000f57dbf30f5cc38bc29941f6d02bc2d1f8f30f5905244b0500f30f5cd04180e0017508f30f101d2e4b0500f30f100d1e4b0500660f6ec0f30f580d164b05000f5bc0f30f59c8f30f5cd1f30f58d34584c07415f30f1005ee4a0500488bc1f30f1101f30f115104c3f30f1005dd4a0500488bc1f30f1101f30f115104c3";
		private const string SLOT_OLD = "8b4e10f30f10055c490500f30f101550490500660f6ec88bc199f6d12bc20f5bc9d1f8f30f590db40d0300f30f5cc1f30f590528490500f30f5cd080e10174050f57dbeb08f30f101d2e490500f30f100d1e490500660f6ec0f30f580d164905000f5bc0f30f59c8f30f5cd1f30f58d384c9740bf3440f1015ee480500eb09f3440f1015e7480500";
		// and edx,63 / mov rax,table / xmm2 = [a4424] - [a4428] * [a4420] - table[edx].back / xmm1 = table[edx].side / store both, return rcx
		private const string PLACE_NEW = "83e23f48b8TTTTTTTTf30f1005434b0500f30f5905334b0500f30f10152f4b0500f30f5cd0f30f100cd0f30f5c54d004f30f1109f30f1151044889c8c3";
		// ecx = [rsi+10h] and 63 / xmm2 = [a4424] - ([a4428] - eax / 60) * [a4420] - table[ecx].back / xmm10 = table[ecx].side / jump to where the old code went on
		private const string SLOT_NEW = "8b4e1083e13f0f57c9f30f2ac8f30f590dca0d0300f30f10054a490500f30f5cc1f30f590536490500f30f101532490500f30f5cd048b8TTTTTTTTf3440f1014c8f30f5c54c804eb3b";

		[DllImport("kernel32.dll", SetLastError = true)] private static extern bool VirtualProtect(IntPtr addr, UIntPtr size, uint newProtect, out uint oldProtect);

		private static int s_set, s_errors, s_wait, s_flag = -1; private static bool s_off;
		private static IntPtr s_table, s_track, s_known; private static string s_said = "";

		internal static int Rows { get { return s_n > 0 ? s_n : Math.Min(2, Wide[s_set]); } }      // s_n = what fits on the track that is loaded
		internal static float Row { get { return s_row; } }
		private static int s_n;
		// Road Course Pole (2026-12-30, a mod tester). The game works the two rows out from the width of the track alone, the first car
		// always on the left (minus), as on an oval. Right: the rows change sides on road courses, at the start and at every restart.
		public static readonly string[] PoleLabels = { "Left", "Right" }, PoleKeys = { "left", "right" };
		private static int s_pole; private static bool s_swap;
		internal static int Pole { get { return s_pole; } }
		internal static void SetPole(int v) { if (v < 0 || v >= PoleKeys.Length) return; s_pole = v; s_wait = 0; s_track = IntPtr.Zero; PitRoad.Save(); }
		internal static void ReadPole(string val) { s_pole = Math.Max(0, Array.IndexOf(PoleKeys, val)); }
		private static bool Swap { get { return s_pole == 1 && s_set != 1 && AiWrecks.Road(); } }      // single file: there is no side
		internal static int Setting { get { return s_set; } }
		internal static void Set(int v) { if (v < 0 || v >= Keys.Length) return; s_set = v; s_wait = 0; s_track = IntPtr.Zero; PitRoad.Save(); }
		internal static void Read(string val) { s_set = Math.Max(0, Array.IndexOf(Keys, val)); }
		internal static void Reset() { s_set = s_pole = 0; }

		internal static void Install(Harmony h)
		{
			System.Reflection.MethodInfo m = AccessTools.Method(typeof(MGICarCreator), "CreateCars");
			if (m == null) { Say("where the cars are made was not found, the first start may still be the game's"); return; }
			h.Patch(m, new HarmonyMethod(typeof(StartFormation), "BeforeCars"));
		}
		// the track is loaded, the cars are not on it yet
		private static void BeforeCars() { s_n = 0; s_row = 0f; s_wait = 0; s_track = IntPtr.Zero; Step(); }

		// before every physics step and before the cars are made
		internal static void Step()
		{
			if (s_off || s_errors > 3) return;
			try
			{
				IntPtr b = PitRoad.Engine(); if (b == IntPtr.Zero) return;
				Watch(b);
				if (s_wait-- > 0) return;
				s_wait = 30;
				bool choose = Chooses(), swap = Swap; if (choose != s_choose || swap != s_swap) { s_choose = choose; s_swap = swap; s_track = IntPtr.Zero; }
				bool want = (s_set != 0 || choose || swap) && !MGIOptionsHub.IsMultiplayer();
				if (!want) { if (s_known == b && Patched(b)) { Write(b, RVA_PLACE, PLACE_OLD); Write(b, RVA_SLOT, SLOT_OLD); s_track = IntPtr.Zero; Say("the game's own two rows again"); } return; }
				IntPtr track = Marshal.ReadIntPtr(b, RVA_TRACK);
				if (track == IntPtr.Zero) { s_track = IntPtr.Zero; return; }
				if (track == s_track && Patched(b)) return;
				s_row = 0f; s_n = 0; if (!Fill(b, track)) { s_row = 0f; s_track = track; if (Patched(b)) { Write(b, RVA_PLACE, PLACE_OLD); Write(b, RVA_SLOT, SLOT_OLD); } return; }
				if (!Patched(b))
				{
					if (!Same(b, RVA_PLACE, PLACE_OLD) || !Same(b, RVA_SLOT, SLOT_OLD)) { s_off = true; Say("this physimpl.dll is not the one this part knows: off"); return; }
					Write(b, RVA_PLACE, PLACE_NEW); try { Write(b, RVA_SLOT, SLOT_NEW); } catch (Exception) { Write(b, RVA_PLACE, PLACE_OLD); throw; } s_known = b;
				}
				s_track = track;
			}
			catch (Exception ex) { s_errors++; Say("failed" + (s_errors > 3 ? " (part is off now)" : "") + ": " + ex); }
		}

		// the table for this track; false = leave the game's own
		private static bool Fill(IntPtr b, IntPtr track)
		{
			float a = PitRoad.F(track, 0x94), z = PitRoad.F(track, 0x9c), len = PitRoad.F(track, 0x44);
			if (!(Math.Abs(a) < 40f && Math.Abs(z) < 40f && len > 200f && len < 20000f)) { Tell("no lineup data for this track (" + a + ", " + z + ", " + len + "): the game's own"); return false; }
			bool valid = Marshal.ReadByte(b, RVA_VALID) != 0; float row = CAR + GAP, back = BACK;
			if (valid)
			{
				float r = PitRoad.F(b, RVA_LINE + 0x14) + PitRoad.F(b, RVA_LINE + 0x18), s = -PitRoad.F(b, RVA_LINE + 0x1c);
				if (r > 5f && r < 40f) row = r; if (s >= 0f && s < 20f) back = s;
			}
			bool swap = Swap; if (swap) { float t = a; a = z; z = t; }
			float half = Narrowest(track, len, PaceLap.On ? len : Math.Min(len, 400f)), room = half - EDGE;
			int n = s_choose ? 2 : Wide[s_set]; float mid = 0.5f * (a + z), apart = Math.Abs(z - a), step = s_choose ? apart : Math.Min(MOST, Math.Max(LEAST, apart)); string note = "";
			if (n > 2)
			{
				if (half <= 0f && !swap) { Tell("the width of this track is not known: the game's own two rows"); return false; }
				while (n > 2 && (n - 1) * LEAST > 2f * room) n--;
				if (n < Wide[s_set]) note = ", " + Wide[s_set] + " do not fit";
				if (n == 2 && !swap) { Tell("two rows as in the game" + note + " (half width " + half.ToString("0.0") + " m)"); return false; }
				if (n > 2) { step = Math.Min(step, 2f * room / (n - 1)); float span = 0.5f * (n - 1) * step; mid = Math.Max(span - room, Math.Min(room - span, mid)); }
			}
			if (n == 2) step = apart;      // the game's own two rows
			if (n == 1) row = Math.Max(6.2f, Math.Min(row, 0.6f * len / 43f));                      // a long line on a short track: closer together
			s_n = n; s_row = row; s_back = back; s_a = a; s_z = z; s_len = len;
			float sign = z >= a ? 1f : -1f; string list = "";
			if (s_table == IntPtr.Zero) s_table = Marshal.AllocHGlobal(PLACES * 8);
			for (int p = 0; p < PLACES; p++)
			{
				int c = p % n; float side = n == 1 ? a : mid + sign * (c - 0.5f * (n - 1)) * step, behind = p / n * row + (n == 1 ? 0f : back * c / (n - 1));
				Put(s_table, p * 8, side); Put(s_table, p * 8 + 4, behind);
				if (p < n) list += (p == 0 ? "" : " / ") + side.ToString("0.0");
			}
			Tell((n == 1 ? "single file" : n + " wide") + note + ": " + list + " m from the middle" + (swap ? ", pole on the right" : "") + ", a row every " + row.ToString("0.0") + " m (the game: " + (swap ? z : a).ToString("0.0") + " / " + (swap ? a : z).ToString("0.0") + "; half width " + half.ToString("0.0") + " m, lap " + len.ToString("0") + " m)");
			return true;
		}

		// the choose rule (SegmentRace): two rows, the first n places as the drivers chose; lane 0 is the game's own first one
		private static bool s_choose; private static float s_row, s_back, s_a, s_z, s_len;
		private static bool Chooses() { H5AllTracks.SpecialEvents.Format f = ChooseCone.Rules(); return f != null && (f.choose || f.old); }
		// the lane on the left of the cars (the inside of an oval); right = +1 when the engine's metres beside the middle count to the right
		internal static int Left(int right) { return right * (s_z - s_a) > 0f ? 0 : 1; }
		internal static bool Ready { get { return s_choose && !s_off && s_errors <= 3 && s_known != IntPtr.Zero && s_track != IntPtr.Zero && s_row > 0f && Patched(s_known); } }
		internal static void Plain() { s_track = IntPtr.Zero; s_wait = 0; }      // the green is out: the usual places again
		internal static void Lanes(int n, int[] col, int[] row)
		{
			if (!s_choose || s_off || s_table == IntPtr.Zero || !(s_row > 0f)) return;
			for (int p = 0; p < n && p < PLACES; p++) { Put(s_table, p * 8, col[p] == 0 ? s_a : s_z); Put(s_table, p * 8 + 4, row[p] * s_row + (col[p] == 0 ? 0f : s_back)); }
		}

		// 2000s: col 0 = the outside, the leader in front; left = the game's row on the left of the cars. A long line on a short track moves closer together, as Single File
		internal static void Old(int n, int[] col, int[] row, int left)
		{
			if (!s_choose || s_off || s_table == IntPtr.Zero || !(s_row > 0f)) return;
			float inside = left == 0 ? s_a : s_z, outside = left == 0 ? s_z : s_a, step = Math.Max(6.2f, Math.Min(s_row, 0.6f * s_len / 43f));
			for (int p = 0; p < n && p < PLACES; p++) { Put(s_table, p * 8, col[p] == 0 ? outside : inside); Put(s_table, p * 8 + 4, row[p] * step + (col[p] == 0 ? 0f : s_back)); }
		}

		// half the width of the track where it is narrowest, from `reach` metres before the line to a little after it; 0 = not known
		private static float Narrowest(IntPtr track, float len, float reach)
		{
			IntPtr first = Marshal.ReadIntPtr(track, 0x38), node = first; int way = Marshal.ReadInt32(track, 0x40); float least = float.MaxValue; int seen = 0;
			if (first == IntPtr.Zero || way < 0 || way > 5) return 0f;
			for (int i = 0; i < 20000 && node != IntPtr.Zero; i++)
			{
				float lon = PitRoad.F(node, 0x48), w = PitRoad.F(node, 0x54);
				if (lon <= 60f || lon + PitRoad.F(node, 0x44) >= len - reach) { if (!(w > 2f && w < 60f)) return 0f; seen++; least = Math.Min(least, w); }
				node = Marshal.ReadIntPtr(node, way * 8);
				if (node == first || node == IntPtr.Zero || Marshal.ReadInt32(node, 0x30) == 0) break;
			}
			return seen > 0 ? least : 0f;
		}

		// the green comes out: where the first cars really are, for the log
		private static void Watch(IntPtr b)
		{
			IntPtr rc = Marshal.ReadIntPtr(b, RVA_RC);
			if (!CautionDrive.Known(b, rc)) { s_flag = -1; return; }
			int flag = Marshal.ReadInt32(rc, STATE + 0x18), was = s_flag; s_flag = flag;
			if (was != 0 || flag != 4 || s_known != b || !Patched(b)) return;
			string[] at = new string[12]; float right = 0f;
			for (int i = 0; i < AiMistakes.MAX_AI; i++)
			{
				IntPtr ai = Marshal.ReadIntPtr(b, AiMistakes.RVA_AI + i * 8); if (ai == IntPtr.Zero || !AiMistakes.IsAi(b, ai)) continue;
				IntPtr car = Marshal.ReadIntPtr(ai, Eng.Car); if (car != IntPtr.Zero) right += AiPanic.Right(ai, car);
				int p = AiRacing.Position(ai); if (p >= 1 && p <= at.Length) at[p - 1] = "P" + p + " " + PitRoad.F(ai, 0xee4).ToString("0.0") + " (edge " + PitRoad.F(ai, 0xee0).ToString("0.0") + ")";
			}
			Say("green, metres from the middle: " + string.Join(", ", Array.FindAll(at, x => x != null)) + (right >= 0f ? "; plus = right" : "; plus = LEFT"));
		}

		internal static void Forget() { s_known = s_track = IntPtr.Zero; s_wait = 0; }
		private static bool Patched(IntPtr b) { return s_table != IntPtr.Zero && Same(b, RVA_PLACE, PLACE_NEW) && Same(b, RVA_SLOT, SLOT_NEW); }
		private static string Hex(string code) { return code.Replace("TTTTTTTT", BitConverter.ToString(BitConverter.GetBytes(s_table.ToInt64())).Replace("-", "").ToLowerInvariant()); }
		private static bool Same(IntPtr b, int rva, string code) { return TireFailures.Is(b, rva, Hex(code)); }
		private static void Write(IntPtr b, int rva, string code)
		{
			string hex = Hex(code); byte[] bytes = new byte[hex.Length / 2]; for (int i = 0; i < bytes.Length; i++) bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
			IntPtr at = new IntPtr(b.ToInt64() + rva); uint old, dummy; UIntPtr size = new UIntPtr((uint)bytes.Length);
			if (!VirtualProtect(at, size, 0x40, out old)) throw new InvalidOperationException("the code could not be opened for writing");
			Marshal.Copy(bytes, 0, at, bytes.Length);
			VirtualProtect(at, size, old, out dummy);
		}
		private static void Put(IntPtr p, int off, float v) { Marshal.WriteInt32(p, off, BitConverter.ToInt32(BitConverter.GetBytes(v), 0)); }
		private static void Tell(string what) { if (what != s_said) { s_said = what; Say(what); } }
		private static void Say(string what) { Entrypoint.Log("start formation: " + what); }
	}
}
