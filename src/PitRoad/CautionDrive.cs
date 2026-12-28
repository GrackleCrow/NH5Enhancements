// NH5 Enhancements - Caution Driving / Restart Driving (2026-12-23): keep driving your own car under caution and before a restart.
//
// How the engine does it (physimpl.dll, read from its code): on every physics step it chooses who drives the player's car; under any flag that is not green that is the AI.
// Before the flag it looks at its own switch "game/force_player" (one byte for all players): 1 = the player drives, whatever the flag, the pits or the finish say.
// This part sets that switch before each step while you should drive and clears it otherwise: never for a finished car, never while the game has the car on pit road.
// Race control's state: +0x0c time now, +0x10 time of the green (both in steps of 1/60 s), +0x18 the flag, +0x1d the caution can be skipped.
// After a caution the game puts the field in its rows and shows the green 10 s later, by the clock.
// Offline, one player. The settings are kept in pit_road.txt, the log lines are in pit_road.log.
using System;
using System.Runtime.InteropServices;

namespace H5PitRoad
{
	public static class CautionDrive
	{
		private const int RVA_FORCE_PLAYER = 0xa4136, RVA_RACE_CONTROL = 0xa43e0, RVA_RACE_CONTROL_VT = 0x86ca8, RVA_RACE_MODE = 0x9f0d0;
		private const int STATE = 0x1d80, RM_RACE = 2;
		private const int FLAG_ROLLING = 0, FLAG_STAGE = 1, FLAG_CAUTION = 2, FLAG_GREEN = 4;
		private const float STEP = 0.01668335f, LAST_SECONDS = 5f;
		private static readonly string[] FlagNames = { "rolling start", "stage caution", "caution", "end of race", "green" };

		public static readonly string[] CautionLabels = { "Automatic", "You Drive" };
		public static readonly string[] CautionKeys = { "auto", "manual" };
		public static readonly string[] RestartLabels = { "Automatic", "Last 5 Seconds", "Full 10 Seconds" };
		public static readonly string[] RestartKeys = { "auto", "last5", "full" };
		private static int s_caution, s_restart;

		private static bool s_on, s_after, s_said;     // our switch is set / the running rolling start follows a caution
		private static int s_flag = -1, s_tick, s_next, s_errors;
		private static IntPtr s_hybrid, s_rc;

		// 2026-12-25 tester: at restarts while they drive, the cars behind are far behind and stacked up. Measured + read: the engine's driver for a human ("update_slow_player", 0x4137a) marks
		// the track behind them as "slow car ahead" whenever they do less than 70% of racing speed, and every AI car behind brakes for the mark (0x18000e044), down to about 10 mph.
		// In the lineup and under caution everybody is that slow, so you always got the mark. The byte says "was up to speed, may be marked"; the engine also starts it at 0.
		private const int RVA_PLAYER_VT = 0x84408, RVA_LIMIT = 0x9d9c4, SLOW_MARK = 0x94;
		private const float CRAWL = 0.6f, CRAWL_CAUTION = 4.4f;             // below this part of the restart speed you really are in the way: keep the mark (cars in the lineup do not brake for a car ahead)
		private static int s_held, s_marks, s_crawl;
		private static bool s_ours;                    // the mark is on because we put it on

		// 2026-12-25 tester: the field is lined up after a caution and Restart Driving is on
		internal static bool Lined { get; private set; }
		internal static int LinedCar { get; private set; }
		internal static float LinedSpeed { get; private set; }

		public static int Caution { get { return s_caution; } }
		public static int Restart { get { return s_restart; } }
		public static void SetCaution(int v) { if (v < 0 || v >= CautionKeys.Length) return; s_caution = v; PitRoad.Save(); }
		public static void SetRestart(int v) { if (v < 0 || v >= RestartKeys.Length) return; s_restart = v; PitRoad.Save(); }

		internal static void Reset() { s_caution = s_restart = 0; }
		internal static void Read(string key, string val)
		{
			if (key == "caution_driving") s_caution = Math.Max(0, Array.IndexOf(CautionKeys, val));
			else if (key == "restart_driving") s_restart = Math.Max(0, Array.IndexOf(RestartKeys, val));
		}

		internal static string Now() { return "caution: " + CautionLabels[s_caution] + ", restart: " + RestartLabels[s_restart]; }

		// cautions so far in this race, 0 when there is no race
		internal static bool Known(IntPtr b, IntPtr rc) { return rc != IntPtr.Zero && Marshal.ReadIntPtr(rc) == At(b, RVA_RACE_CONTROL_VT) && Marshal.ReadInt32(b, RVA_RACE_MODE) == RM_RACE; }
		internal static int Cautions(IntPtr b, IntPtr rc)
		{
			if (rc == IntPtr.Zero || Marshal.ReadIntPtr(rc) != At(b, RVA_RACE_CONTROL_VT) || Marshal.ReadInt32(b, RVA_RACE_MODE) != RM_RACE) return 0;
			return Marshal.ReadInt32(rc, STATE + 0x20);
		}

		internal static bool Green(IntPtr b, IntPtr rc) { return rc != IntPtr.Zero && Marshal.ReadIntPtr(rc) == At(b, RVA_RACE_CONTROL_VT) && Marshal.ReadInt32(rc, STATE + 0x18) == FLAG_GREEN; }

		// before every physics step, after the pit road part. b = physimpl.dll (checked), live = an offline race that runs, h = the only player's hybrid driver or 0
		internal static void Step(IntPtr b, bool live, IntPtr h)
		{
			Lined = false;
			if (b == IntPtr.Zero) { s_on = s_after = false; s_flag = -1; return; }      // the engine is not loaded (its switch went with it)
			bool want = false;
			try { if (s_errors <= 3) want = Want(b, live, h); }
			catch (Exception ex)
			{
				s_errors++;
				Entrypoint.Log("caution driving: step failed" + (s_errors > 3 ? " (part is off now)" : "") + ": " + ex);
			}
			if (!want && !s_on) return;                          // not our switch: leave it alone
			Marshal.WriteByte(b, RVA_FORCE_PLAYER, (byte)(want ? 1 : 0));
			s_on = want;
		}

		private static bool Want(IntPtr b, bool live, IntPtr h)
		{
			IntPtr rc = Marshal.ReadIntPtr(b, RVA_RACE_CONTROL);
			if (!live || h == IntPtr.Zero || rc == IntPtr.Zero || Marshal.ReadIntPtr(rc) != At(b, RVA_RACE_CONTROL_VT) || Marshal.ReadInt32(b, RVA_RACE_MODE) != RM_RACE)
			{
				s_flag = -1;                                       // seen again after this (a replay): the caution count below tells a restart from the start
				return false;
			}
			IntPtr info = Marshal.ReadIntPtr(h, 0x30), car = Marshal.ReadIntPtr(h, 0x48);
			if (car == IntPtr.Zero || !PitRoad.IsPitInfo(info)) { s_flag = -1; return false; }

			int flag = Marshal.ReadInt32(rc, STATE + 0x18), now = Marshal.ReadInt32(rc, STATE + 0x0c);
			int tick = PitRoad.Tick();
			if (tick < s_tick || h != s_hybrid || rc != s_rc) { s_flag = -1; s_after = false; s_next = 0; s_held = s_marks = s_crawl = 0; s_ours = false; }      // another session
			s_tick = tick; s_hybrid = h; s_rc = rc;
			float left = flag == FLAG_ROLLING ? (Marshal.ReadInt32(rc, STATE + 0x10) - now) * STEP : 0f;
			if (flag != s_flag)
			{
				if (flag == FLAG_ROLLING) s_after = s_flag == FLAG_STAGE || s_flag == FLAG_CAUTION || Marshal.ReadInt32(rc, STATE + 0x20) > 0;      // +0x20 = cautions so far
				else if (flag == FLAG_GREEN) s_after = false;
				Say("flag " + Name(s_flag) + " -> " + Name(flag) + (flag == FLAG_ROLLING ? (s_after ? " after a caution" : " (start of the race: left to the game)") + ", green in " + left.ToString("0.0") + " s" : "") + ". " + Where(rc, h, info, car));
				s_flag = flag; s_next = tick + 300; s_said = false;
			}

			bool want = false;
			if (flag == FLAG_STAGE || flag == FLAG_CAUTION) want = s_caution == 1;
			else if (flag == FLAG_ROLLING && s_after) want = s_restart == 2 || (s_restart == 1 && left <= LAST_SECONDS && left > -1f);
			bool finished = Marshal.ReadByte(info, 0x7c) != 0 || Marshal.ReadByte(info, 0x7d) != 0;
			// pit road: the pit road part decides (you while it lets you drive, else the game: only the AI does a stop)
			bool pits = Marshal.ReadByte(h, 0x58) != 0;
			if (finished || PitRoad.ForceAi() || PitRoad.Stopping() || (pits && !PitRoad.PlayerOnPitRoad())) want = false;
			// 2026-12-27 tester
			if ((ReplayCard.Blind || CautionReplay.Covered) && flag != FLAG_GREEN) want = false;

			Lined = flag == FLAG_ROLLING && s_after && s_restart != 0 && !finished && !pits && !PitRoad.ForceAi();
			if (Lined) { LinedCar = Marshal.ReadInt32(h, 0x40); LinedSpeed = Math.Abs(PitRoad.F(car, 0x1420)); }

			if (want != s_on || (want && !s_said))
			{
				if (want || flag != FLAG_GREEN)
					Say((want ? "you drive" : "the game drives") + (flag == FLAG_ROLLING ? ", green in " + left.ToString("0.0") + " s" : "") + (finished ? " (finished)" : pits ? " (pit road)" : "") + ". " + Where(rc, h, info, car));
				s_said = true;
			}
			else if (s_caution + s_restart > 0 && (flag == FLAG_STAGE || flag == FLAG_CAUTION || s_after) && tick >= s_next)            // every 5 s: how it goes
			{
				s_next = tick + 300;
				Say((want ? "you drive" : "the game drives") + ". " + Where(rc, h, info, car));
			}
			if (want) SlowMark(b, h, car, flag == FLAG_ROLLING);
			else if (s_held > 0)
			{
				Say("slow car mark: held back " + s_marks + " times, on for " + s_crawl + " steps because you were crawling (" + s_held + " steps watched)");
				s_held = s_marks = s_crawl = 0; s_ours = false;
			}
			return want;
		}

		// before the physics step, only while our switch lets you drive before the green
		private static void SlowMark(IntPtr b, IntPtr h, IntPtr car, bool lineup)
		{
			IntPtr you = Marshal.ReadIntPtr(h, 0x20);
			if (you == IntPtr.Zero || Marshal.ReadIntPtr(you) != At(b, RVA_PLAYER_VT)) return;
			bool crawl = PitRoad.F(car, 0x1420) < (lineup ? PitRoad.F(b, RVA_LIMIT) * CRAWL : CRAWL_CAUTION);      // m/s; 4.4 = 10 mph
			s_held++;
			if (crawl) s_crawl++;
			else if (!s_ours && Marshal.ReadByte(you, SLOW_MARK) != 0) s_marks++;
			s_ours = crawl;
			Marshal.WriteByte(you, SLOW_MARK, (byte)(crawl ? 1 : 0));
		}

		private static string Where(IntPtr rc, IntPtr h, IntPtr info, IntPtr car)
		{
			IntPtr active = Marshal.ReadIntPtr(h, 0x28);
			return "P" + Marshal.ReadInt32(info, 0x44) + ", lap " + Marshal.ReadInt32(info, 0x40) + ", " + (PitRoad.F(car, 0x1420) * 2.25f).ToString("0") + " mph, driver now: "
				+ (active == Marshal.ReadIntPtr(h, 0x20) ? "you" : active == Marshal.ReadIntPtr(h, 0x18) ? "AI" : "?") + ", pits " + Marshal.ReadByte(h, 0x58) + "/" + Marshal.ReadByte(h, 0x59)
				+ ", marks " + (ushort)Marshal.ReadInt16(info, 0x82) + ", can skip " + Marshal.ReadByte(rc, STATE + 0x1d);
		}

		private static string Name(int f) { return f >= 0 && f < FlagNames.Length ? FlagNames[f] : f == -1 ? "none" : f.ToString(); }
		private static IntPtr At(IntPtr p, int off) { return new IntPtr(p.ToInt64() + off); }
		private static void Say(string what) { Entrypoint.Log("caution: " + what); }
	}
}
