// Stage Cautions = Last 10 Laps: a caution in the last 10 laps of a stage ends the stage there. 2026-12-29 tester
// . The engine has that rule already, with 4 laps: 0x46766 "lea eax,[leader's lap + 4]; cmp eax,[stage end = its last lap + 1]; jl no", asked when a yellow comes out.
// So only that number is changed, in memory, while an offline race runs; the last stage is never asked. Stage points, choose rule and the rest follow as at any stage end. The next stage starts early and
// keeps its own end, so the race does not get longer.
//
// Stage Laps = Fixed: 2026-12-30 tester. It is one: at the green after a stage break 0x46840 looks at
// what is left of the new stage; 81 % of its length or less = it gets its full length back, and the ends of the stages after it and the race move by as much. The choice is one instruction, 0x468cd
// "cmovae eax,ecx" (the full length in place of what is left): three nops there and the stage keeps what is left. The engine's floor of 2 laps right behind it stays: a stage whose end is already behind
// the leader would never end. The All-Star formats count their own laps: the game's rule there.
using System;
using System.Runtime.InteropServices;

namespace H5PitRoad
{
	internal static class StageCaution
	{
		public static readonly string[] Labels = { "Last 4 Laps (Game)", "Last 10 Laps" }, Keys = { "4", "10" };
		private static readonly byte[] Laps = { 4, 10 };
		private const int RVA_CODE = 0x46766, RVA_LAPS = RVA_CODE + 3, BREAK = 0xa4260, STAGE = 0xa4264, END = 0xa426c, COUNT = 0xa4274;
		public static readonly string[] LengthLabels = { "Restored (Game)", "Fixed" }, LengthKeys = { "game", "fixed" };
		private const int RVA_FULL = 0x468cd; private static readonly byte[] Full = { 0x0f, 0x43, 0xc1 }, Left = { 0x0f, 0x1f, 0x00 };      // cmovae eax,ecx / nop
		private static int s_length, s_raceWas; private static bool s_fullOff;
		internal static int Length { get { return s_length; } }
		internal static void SetLength(int v) { if (v < 0 || v >= LengthKeys.Length) return; s_length = v; PitRoad.Save(); }
		internal static void ReadLength(string val) { s_length = Math.Max(0, Array.IndexOf(LengthKeys, val)); }
		private static int s_set, s_errors, s_state = -1; private static IntPtr s_known;

		[DllImport("kernel32.dll", SetLastError = true)] private static extern bool VirtualProtect(IntPtr addr, UIntPtr size, uint newProtect, out uint oldProtect);

		internal static int Setting { get { return s_set; } }
		internal static void Set(int v) { if (v < 0 || v >= Keys.Length) return; s_set = v; PitRoad.Save(); }
		internal static void Read(string val) { s_set = Math.Max(0, Array.IndexOf(Keys, val)); }
		internal static void Reset() { s_set = 0; s_length = 0; }

		// before every physics step. b = physimpl.dll (checked), live = an offline race that runs
		internal static void Step(IntPtr b, bool live)
		{
			if (b == IntPtr.Zero || s_errors > 3) return;
			try
			{
				if (s_known != b)
				{
					if (!TireFailures.Is(b, RVA_CODE, "418d4104413bc27ce2")) { Entrypoint.Log("stage cautions: this physimpl.dll is not the one this part knows: off"); s_errors = 9; return; }
					s_known = b;
					s_fullOff = !TireFailures.Is(b, RVA_FULL - 3, "0f2fc10f43c1413bc0") && !TireFailures.Is(b, RVA_FULL - 3, "0f2fc10f1f00413bc0"); if (s_fullOff) Entrypoint.Log("stage laps: this physimpl.dll is not the one this part knows: off");
				}
				if (!live) { if (MGIOptionsHub.IsMultiplayer()) { Write(b, Laps[0]); Rule(b, false); } s_state = -1; return; }      // paused: nothing asks
				Write(b, Laps[s_set]); Rule(b, s_length == 1 && !SegmentRace.Event);
				int state = Marshal.ReadInt32(b, BREAK), was = s_state; s_state = state;
				IntPtr race = SegmentRace.Observer(b); int laps = race == IntPtr.Zero ? 0 : SegmentRace.RaceLaps(race);
				if (state == 0 && was == 2) Entrypoint.Log("stage laps: green on lap " + (race == IntPtr.Zero ? 0 : SegmentRace.Lead(race)) + ", stage " + (Marshal.ReadInt32(b, STAGE) + 1) + " of " + Marshal.ReadInt32(b, COUNT) + " ends on lap " + (Marshal.ReadInt32(b, END) - 1) + ", the race " + s_raceWas + " -> " + laps + " laps (rule: " + (Marshal.ReadByte(b, RVA_FULL + 1) == Left[1] ? "fixed" : "the game's") + ")");
				s_raceWas = laps;
				if (state == 2 && was == 0)                                                                     // 1 = the leader has run the stage out
				{
					IntPtr obs = SegmentRace.Observer(b); int end = Marshal.ReadInt32(b, END) - 1;
					Entrypoint.Log("stage cautions: a caution ends stage " + (Marshal.ReadInt32(b, STAGE) + 1) + " of " + Marshal.ReadInt32(b, COUNT) + (obs == IntPtr.Zero ? "" : " on lap " + SegmentRace.Lead(obs)) + ", planned lap " + end + " (setting: last " + Laps[s_set] + " laps)");
				}
			}
			catch (Exception ex) { s_errors++; Entrypoint.Log("stage cautions: " + ex); }
		}

		private static void Rule(IntPtr b, bool keep)
		{
			if (s_fullOff) return; byte[] want = keep ? Left : Full; if (Marshal.ReadByte(b, RVA_FULL + 1) == want[1]) return;
			IntPtr at = new IntPtr(b.ToInt64() + RVA_FULL); uint old, dummy; UIntPtr three = new UIntPtr(3);
			if (!VirtualProtect(at, three, 0x40, out old)) throw new InvalidOperationException("the code could not be opened for writing");
			Marshal.Copy(want, 0, at, 3); VirtualProtect(at, three, old, out dummy);
			Entrypoint.Log("stage laps: " + (keep ? "a stage keeps its planned end after a long stage caution" : "the game's rule, a stage gets its laps back after a long stage caution"));
		}

		private static void Write(IntPtr b, byte laps)
		{
			if (Marshal.ReadByte(b, RVA_LAPS) == laps) return;
			IntPtr at = new IntPtr(b.ToInt64() + RVA_LAPS); uint old, dummy; UIntPtr one = new UIntPtr(1);
			if (!VirtualProtect(at, one, 0x40, out old)) throw new InvalidOperationException("the code could not be opened for writing");
			Marshal.WriteByte(at, laps); VirtualProtect(at, one, old, out dummy);
			Entrypoint.Log("stage cautions: a caution in the last " + laps + " laps of a stage ends it");
		}
	}
}
