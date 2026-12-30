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
		// where things are, per engine (see PitRoad.Map). 2026-12-29 tester: also for the Late Models, whose races run on SRX Racing's engine. The parts that know Heat 5's engine only ask here too (Known, Cautions, Green):
		// they are not called in a race on SRX's, so the engine of the running race is always the right one.
		private class Map
		{
			public int forcePlayer, raceControl, raceControlVt, raceMode, now, green, flag, canSkip, cautions, marks, speed, playerVt, limit, slowMark; public float mph; public int[] sigRva; public string[] sig;
		}
		private static readonly Map Heat = new Map
		{
			forcePlayer = 0xa4136, raceControl = 0xa43e0, raceControlVt = 0x86ca8, raceMode = 0x9f0d0, now = 0x1d8c, green = 0x1d90, flag = 0x1d98, canSkip = 0x1d9d, cautions = 0x1da0, marks = 0x82, speed = 0x1420,
			playerVt = 0x84408, limit = 0x9d9c4, slowMark = 0x94, mph = 0.44444445f, sigRva = new int[0], sig = new string[0]
		};
		// race control's state is at +0x2950 there: +0 time now, +0x30 time of the green, +0x38 the flag, +0x3c can be skipped, +0x40 cautions. The code checked: driver selection (switch, race control, flag, mode),
		// the state's place, now, green, can skip, cautions, and the player's driver (speed, slow mark)
		private static readonly Map Srx = new Map
		{
			forcePlayer = 0x230f45, raceControl = 0x231208, raceControlVt = 0x1fdf40, raceMode = 0x229c04, now = 0x2950, green = 0x2980, flag = 0x2988, canSkip = 0x298c, cautions = 0x2990, marks = 0x84, speed = 0x16a4,
			playerVt = 0x1f8208, limit = 0x230718, slowMark = 0xa0, mph = 0.44703889f,
			sigRva = new int[] { 0x9f376, 0x9f3e8, 0x9f3fb, 0x108e00, 0x107280, 0x1072d4, 0x106ae0, 0x1070fc, 0xa3e9b, 0xa3ec8 },
			sig = new string[] { "803dc81b190000", "488b0d191e1900488b01ff504883783804", "8b0503a81800", "488d8150290000c3", "8b02898158290000", "8b4230898188290000", "c6819429000001c3", "ff8398290000", "f3440f109aa4160000", "c683a000000001" }
		};
		private static Map M { get { return EngineFile.Other ? Srx : Heat; } }
		private const int YELLOW_SPEED_SRX = 0x230714;                    // "yellow_flag_speed": only for the log
		private const int RM_RACE = 2;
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
		internal static bool Known(IntPtr b, IntPtr rc) { return rc != IntPtr.Zero && Marshal.ReadIntPtr(rc) == At(b, M.raceControlVt) && Marshal.ReadInt32(b, M.raceMode) == RM_RACE; }
		// 2026-12-29 tester's All-Star race: the engine counts wrecks only, no breaks between stages. After a break every part here took the race built again for a new one. So the breaks are counted here and added
		private static int s_breaks, s_seen = -1;
		private static void Breaks(int flag, int lap)
		{
			if (flag == FLAG_ROLLING && lap == 0 && s_breaks > 0) s_breaks = 0;                // rolls to the start of a race; after a break it is on a later lap from the first step on
			if (flag == FLAG_STAGE && s_seen != FLAG_STAGE) s_breaks++;
			s_seen = flag;
		}
		internal static int Cautions(IntPtr b, IntPtr rc)
		{
			if (!Known(b, rc)) return 0;
			return Marshal.ReadInt32(rc, M.cautions) + s_breaks;
		}

		internal static bool Racing() { IntPtr b = PitRoad.Engine(); return b != IntPtr.Zero && Marshal.ReadInt32(b, M.raceMode) == RM_RACE; }
		internal static int Flag(IntPtr rc) { return Marshal.ReadInt32(rc, M.flag); }      // only when Known
		internal static bool Green(IntPtr b, IntPtr rc) { return rc != IntPtr.Zero && Marshal.ReadIntPtr(rc) == At(b, M.raceControlVt) && Marshal.ReadInt32(rc, M.flag) == FLAG_GREEN; }

		private static IntPtr s_checked, s_unknown;
		// the engine leaves the memory (also from PitRoad.Forget): the next one may lie at the same place and be another
		internal static void Forget() { Lined = s_on = s_after = false; s_flag = -1; s_checked = s_unknown = s_hybrid = s_rc = IntPtr.Zero; }
		private static bool Ours(IntPtr b)
		{
			if (b == s_checked) return true;
			if (b == s_unknown) return false;
			Map m = M;
			for (int i = 0; i < m.sig.Length; i++)
				for (int k = 0; k < m.sig[i].Length / 2; k++)
					if (Marshal.ReadByte(b, m.sigRva[i] + k) != Convert.ToByte(m.sig[i].Substring(k * 2, 2), 16))
					{
						s_unknown = b;
						Say("this physimpl.dll is not the one this part knows (code at " + m.sigRva[i].ToString("x") + "): caution and restart driving are off");
						return false;
					}
			s_checked = b;
			return true;
		}

		// before every physics step, after the pit road part. b = physimpl.dll (checked), live = an offline race that runs, h = the only player's hybrid driver or 0
		internal static void Step(IntPtr b, bool live, IntPtr h)
		{
			Lined = PaceLap.Rolling = false;
			if (b == IntPtr.Zero) { Forget(); return; }      // the engine is not loaded (its switch went with it)
			if (!Ours(b)) return;
			bool want = false;
			try { if (s_errors <= 3) want = Want(b, live, h); }
			catch (Exception ex)
			{
				s_errors++;
				Entrypoint.Log("caution driving: step failed" + (s_errors > 3 ? " (part is off now)" : "") + ": " + ex);
			}
			if (!want && !s_on) return;                          // not our switch: leave it alone
			Marshal.WriteByte(b, M.forcePlayer, (byte)(want ? 1 : 0));
			s_on = want;
		}

		private static bool Want(IntPtr b, bool live, IntPtr h)
		{
			Map m = M; IntPtr rc = Marshal.ReadIntPtr(b, m.raceControl);
			if (!live || h == IntPtr.Zero || !Known(b, rc))
			{
				s_flag = -1;                                       // seen again after this (a replay): the caution count below tells a restart from the start
				return false;
			}
			IntPtr info = Marshal.ReadIntPtr(h, 0x30), car = Marshal.ReadIntPtr(h, 0x48);
			if (car == IntPtr.Zero || !PitRoad.IsPitInfo(info)) { s_flag = -1; return false; }

			int flag = Marshal.ReadInt32(rc, m.flag), now = Marshal.ReadInt32(rc, m.now);
			int tick = PitRoad.Tick(); Breaks(flag, Marshal.ReadInt32(info, 0x40));
			if (tick < s_tick || h != s_hybrid || rc != s_rc) { s_flag = -1; s_after = false; s_next = 0; s_held = s_marks = s_crawl = 0; s_ours = false; }      // another session
			s_tick = tick; s_hybrid = h; s_rc = rc;
			float left = flag == FLAG_ROLLING ? (Marshal.ReadInt32(rc, m.green) - now) * STEP : 0f;
			if (flag != s_flag)
			{
				if (flag == FLAG_ROLLING) s_after = s_flag == FLAG_STAGE || s_flag == FLAG_CAUTION || Cautions(b, rc) > 0 || Marshal.ReadInt32(info, 0x40) > 0;
				if (flag == FLAG_ROLLING && !s_after) StartCall.Rolling(); else if (flag == FLAG_GREEN && !s_after) StartCall.Green();      // the start of the race, no restart
				if (flag == FLAG_GREEN) s_after = PaceLap.Due = false;
				Say("flag " + Name(s_flag) + " -> " + Name(flag) + (flag == FLAG_ROLLING ? (s_after ? " after a caution" : " (start of the race: left to the game)") + ", green in " + left.ToString("0.0") + " s" + (m == Srx ? ", limit " + (PitRoad.F(b, m.limit) / m.mph).ToString("0") + " / yellow flag speed " + (PitRoad.F(b, YELLOW_SPEED_SRX) / m.mph).ToString("0") + " mph" : "") : "") + ". " + Where(rc, h, info, car));
				if (m != Srx) Say("order (game's car index):" + RaceBack.Order());
				s_flag = flag; s_next = tick + 300; s_said = false;
			}

			bool want = false, pace = PaceLap.Rolling = flag == FLAG_ROLLING && !s_after && PaceLap.Due;      // the pace lap: as before a restart
			if (flag == FLAG_STAGE || flag == FLAG_CAUTION) want = s_caution == 1;
			else if (flag == FLAG_ROLLING && (s_after || pace)) want = s_restart == 2 || (s_restart == 1 && left <= LAST_SECONDS && left > -1f);
			bool finished = Marshal.ReadByte(info, 0x7c) != 0 || Marshal.ReadByte(info, 0x7d) != 0;
			// pit road: the pit road part decides (you while it lets you drive, else the game: only the AI does a stop)
			bool pits = Marshal.ReadByte(h, 0x58) != 0;
			if (finished || PitRoad.ForceAi() || PitRoad.Stopping() || (pits && !PitRoad.PlayerOnPitRoad())) want = false;
			// 2026-12-27 tester
			if ((ReplayCard.Blind || CautionReplay.Covered || ChooseCone.Up) && flag != FLAG_GREEN) want = false;

			Lined = flag == FLAG_ROLLING && (s_after || pace) && s_restart != 0 && !finished && !pits && !PitRoad.ForceAi();
			if (Lined) { LinedCar = Marshal.ReadInt32(h, 0x40); LinedSpeed = Math.Abs(PitRoad.F(car, m.speed)); }

			if (want != s_on || (want && !s_said))
			{
				if (want || flag != FLAG_GREEN)
					Say((want ? "you drive" : "the game drives") + (flag == FLAG_ROLLING ? ", green in " + left.ToString("0.0") + " s" : "") + (finished ? " (finished)" : pits ? " (pit road)" : "") + ". " + Where(rc, h, info, car));
				s_said = true;
			}
			else if (s_caution + s_restart > 0 && (flag == FLAG_STAGE || flag == FLAG_CAUTION || s_after || pace) && tick >= s_next)            // every 5 s: how it goes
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
			if (you == IntPtr.Zero || Marshal.ReadIntPtr(you) != At(b, M.playerVt)) return;
			bool crawl = PitRoad.F(car, M.speed) < (lineup ? PitRoad.F(b, M.limit) * CRAWL : CRAWL_CAUTION);      // m/s; 4.4 = 10 mph
			s_held++;
			if (crawl) s_crawl++;
			else if (!s_ours && Marshal.ReadByte(you, M.slowMark) != 0) s_marks++;
			s_ours = crawl;
			Marshal.WriteByte(you, M.slowMark, (byte)(crawl ? 1 : 0));
		}

		private static string Where(IntPtr rc, IntPtr h, IntPtr info, IntPtr car)
		{
			IntPtr active = Marshal.ReadIntPtr(h, 0x28);
			return "P" + Marshal.ReadInt32(info, 0x44) + ", lap " + Marshal.ReadInt32(info, 0x40) + ", " + (PitRoad.F(car, M.speed) / M.mph).ToString("0") + " mph, driver now: "
				+ (active == Marshal.ReadIntPtr(h, 0x20) ? "you" : active == Marshal.ReadIntPtr(h, 0x18) ? "AI" : "?") + ", pits " + Marshal.ReadByte(h, 0x58) + "/" + Marshal.ReadByte(h, 0x59)
				+ ", marks " + (ushort)Marshal.ReadInt16(info, M.marks) + ", can skip " + Marshal.ReadByte(rc, M.canSkip);
		}

		private static string Name(int f) { return f >= 0 && f < FlagNames.Length ? FlagNames[f] : f == -1 ? "none" : f.ToString(); }
		private static IntPtr At(IntPtr p, int off) { return new IntPtr(p.ToInt64() + off); }
		private static void Say(string what) { Entrypoint.Log("caution: " + what); }
	}
}
