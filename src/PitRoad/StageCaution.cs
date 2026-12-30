// Stage Cautions = Last 10 Laps: a caution in the last 10 laps of a stage ends the stage there. 2026-12-29 tester
// . The engine has that rule already, with 4 laps: 0x46766 "lea eax,[leader's lap + 4]; cmp eax,[stage end = its last lap + 1]; jl no", asked when a yellow comes out.
// So only that number is changed, in memory, while an offline race runs; the last stage is never asked. Stage points, choose rule and the rest follow as at any stage end. The next stage starts early and
// keeps its own end, so the race does not get longer.
using System;
using System.Runtime.InteropServices;

namespace H5PitRoad
{
	internal static class StageCaution
	{
		public static readonly string[] Labels = { "Last 4 Laps (Game)", "Last 10 Laps" }, Keys = { "4", "10" };
		private static readonly byte[] Laps = { 4, 10 };
		private const int RVA_CODE = 0x46766, RVA_LAPS = RVA_CODE + 3, BREAK = 0xa4260, STAGE = 0xa4264, END = 0xa426c, COUNT = 0xa4274;
		private static int s_set, s_errors, s_state = -1; private static IntPtr s_known;

		[DllImport("kernel32.dll", SetLastError = true)] private static extern bool VirtualProtect(IntPtr addr, UIntPtr size, uint newProtect, out uint oldProtect);

		internal static int Setting { get { return s_set; } }
		internal static void Set(int v) { if (v < 0 || v >= Keys.Length) return; s_set = v; PitRoad.Save(); }
		internal static void Read(string val) { s_set = Math.Max(0, Array.IndexOf(Keys, val)); }
		internal static void Reset() { s_set = 0; }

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
				}
				if (!live) { if (MGIOptionsHub.IsMultiplayer()) Write(b, Laps[0]); s_state = -1; return; }      // paused: nothing asks
				Write(b, Laps[s_set]);
				int state = Marshal.ReadInt32(b, BREAK), was = s_state; s_state = state;
				if (state == 2 && was == 0)                                                                     // 1 = the leader has run the stage out
				{
					IntPtr obs = SegmentRace.Observer(b); int end = Marshal.ReadInt32(b, END) - 1;
					Entrypoint.Log("stage cautions: a caution ends stage " + (Marshal.ReadInt32(b, STAGE) + 1) + " of " + Marshal.ReadInt32(b, COUNT) + (obs == IntPtr.Zero ? "" : " on lap " + SegmentRace.Lead(obs)) + ", planned lap " + end + " (setting: last " + Laps[s_set] + " laps)");
				}
			}
			catch (Exception ex) { s_errors++; Entrypoint.Log("stage cautions: " + ex); }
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
