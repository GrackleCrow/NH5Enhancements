// Last Lap Cautions = Off: from the moment the leader starts the last lap no caution comes out, the race is run to the line.
// 2026-12-27 tester (a yellow there ends the race where everybody is).
// The engine's caution detector is part of the observer at race control +0x1d68: +0x4930 = cars in trouble next to each other that it takes (2, strict 1; 49 = never, what the game sets without flags),
// +0x4934 = the step at which a yellow that is called comes out (-1 = none), about 3 s later. Asked for yellows (debris) use the same field. Offline races only.
using System;
using System.Runtime.InteropServices;
using PhysType;

namespace H5PitRoad
{
	internal static class LastLap
	{
		public static readonly string[] Labels = { "On", "Off" }, Keys = { "on", "off" };
		private const int RVA_RACE_CONTROL = 0xa43e0, OBSERVER = 0x1d68, RVA_OBSERVER_VT = 0x86668, NEEDED = 0x4930, CALLED = 0x4934, NEVER = 0x31;
		private static int s_set, s_steps, s_was, s_errors; private static bool s_last; private static IntPtr s_obs;
		private static readonly LCarStats s_stats = new LCarStats();

		internal static int Setting { get { return s_set; } }
		internal static void Set(int v) { if (v < 0 || v >= Keys.Length) return; s_set = v; PitRoad.Save(); }
		internal static void Read(string val) { s_set = Math.Max(0, Array.IndexOf(Keys, val)); }
		internal static void Reset() { s_set = 0; }
		internal static bool NoCaution { get { return s_last; } }      // for the debris of a flat tire

		// before every physics step. b = physimpl.dll (checked), live = an offline race that runs
		internal static void Step(IntPtr b, bool live, IntPtr h = default(IntPtr))
		{
			if (b == IntPtr.Zero) { s_last = false; s_obs = IntPtr.Zero; RaceBack.Stop(); return; }
			if (s_errors > 3) return;
			try
			{
				IntPtr rc = Marshal.ReadIntPtr(b, RVA_RACE_CONTROL);
				if (!CautionDrive.Known(b, rc)) { s_last = false; s_obs = IntPtr.Zero; RaceBack.Stop(); return; }                       // no race: its detector is gone
				IntPtr obs = live ? Marshal.ReadIntPtr(rc, OBSERVER) : IntPtr.Zero;
				if (obs != IntPtr.Zero && Marshal.ReadIntPtr(obs).ToInt64() != b.ToInt64() + RVA_OBSERVER_VT) obs = IntPtr.Zero;
				if (obs == IntPtr.Zero) { s_steps = 0; return; }                                                        // paused, or between races: look again at once afterwards
				if (obs != s_obs) { s_obs = obs; s_last = false; s_steps = 0; SmartCaution.New(); RaceBack.Stop(); }                                    // another race: a new detector
				if (s_steps++ % 6 == 0)
				{
					bool last = s_set == 1 && CautionDrive.Green(b, rc) && !RaceBack.Pending && Leader();      // Pending: called on the lap before
					if (last && !s_last) { s_was = Marshal.ReadInt32(obs, NEEDED); if (s_was < 1 || s_was > NEVER) { Entrypoint.Log("last lap: caution detector not as expected (" + s_was + "), left alone"); s_errors = 9; return; } Entrypoint.Log("last lap: the leader is on it, no more cautions (detector " + s_was + " -> " + NEVER + ", called " + (Marshal.ReadInt32(obs, CALLED) >= 0) + ")"); }
					if (!last && s_last && Marshal.ReadInt32(obs, NEEDED) == NEVER) Marshal.WriteInt32(obs, NEEDED, s_was);                                     // the race was started again, or the setting was changed
					s_last = last;
				}
				if (!s_last && s_steps % 6 == 1) Needed(obs, b);
				if (!s_last) SmartCaution.Step(b, obs, CautionDrive.Green(b, rc), h);
				if (!s_last) RaceBack.Step(obs, CautionDrive.Green(b, rc)); else RaceBack.Stop();
				if (!s_last) return;
				Marshal.WriteInt32(obs, NEEDED, NEVER);
				if (Marshal.ReadInt32(obs, CALLED) >= 0) { Marshal.WriteInt32(obs, CALLED, -1); Entrypoint.Log("last lap: a caution was called and taken back"); }
			}
			catch (Exception ex)
			{
				Entrypoint.Log("last lap: " + ex); if (++s_errors <= 3) return;
				if (s_last && s_obs != IntPtr.Zero && Marshal.ReadInt32(s_obs, NEEDED) == NEVER) Marshal.WriteInt32(s_obs, NEEDED, s_was);      // given up: the game has its cautions back
				s_last = false;
			}
		}

		// Smart cautions: every car in trouble is looked at (SmartCaution.cs), with All Flags too. If not, the Cup race on the Bristol clay: one more car in trouble until a caution comes out (ClayCup.cs). The value belongs to this race's detector, nothing has to be put back
		private static IntPtr s_clay;
		private static void Needed(IntPtr obs, IntPtr b)
		{
			bool smart = SmartCaution.On; int flags = Marshal.ReadInt32(b, Eng.Flags), game = flags == 3 ? 1 : flags == 2 ? 2 : 0, now = Marshal.ReadInt32(obs, NEEDED);
			if (game == 0 || (now != game && now != game + ClayCup.MORE && now != 1)) return;
			if (smart) { if (now != 1) Marshal.WriteInt32(obs, NEEDED, 1); return; }
			if (!smart && now == 1 && game == 2) { Marshal.WriteInt32(obs, NEEDED, 2); return; }      // Smart was switched off in the race
			if (now != game || !ClayCup.On) return; Marshal.WriteInt32(obs, NEEDED, game + ClayCup.MORE);
			if (s_clay != obs) { s_clay = obs; Entrypoint.Log("bristol dirt: a caution needs " + (game + ClayCup.MORE) + " cars in trouble next to each other instead of " + game + "; fewer spins from rubbing, fewer mistakes"); }
		}

		// the car in first place is on the last lap, or over the line
		internal static bool Leader()
		{
			MGIGameMaster gm = MGIGameMaster.GetGlobal(); if (gm == null || gm.IsContestTimeLimited()) return false;
			int laps = gm.GetNumLaps(); LPlaceList p; PhysDLL.LMPhysicsGetPlaceList(out p); if (laps < 1 || p.car_by_place == null || p.cnt < 1) return false;
			PhysDLL.LMPhysicsGetCarStats(s_stats, p.car_by_place[0]); return s_stats.cur_lap >= laps;
		}
	}
}
