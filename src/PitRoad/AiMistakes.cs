// NH5 Enhancements - AI Mistakes (2026-12-24, tester).
//
// How it works (physimpl.dll, read from its code): the AI cars run the engine's simple car model. Its tire limit is multiplied by two track values (sim_lite_grip,
// sim_lite_lateral_grip), both blended in by one value per car (+0x1530, normally 1). The engine lets that value climb back by 0.05 every step after a car had its
// wheels off the ground. Lowered for a moment it takes grip from that one car, and it comes back by itself within about a second.
// So: now and then, under green, one AI car makes a mistake; what follows is the game's own physics.
//   loose  = in a corner the rear steps out: less grip, and it turns faster than the corner until the car is as sideways as drawn, then it is let go (saved, or not)
//   wide   = in a corner the front washes out: less grip, and it turns slower than the corner for a moment
//   clears = "clears himself": with another car still at its rear quarter, yours too, it moves over on that car
// 2026-12-24 tester. Until 1.5-test11 loose and wide were one fixed push: all 7 in a
// race at Auto Club "kept going", 2-9 degrees sideways. Now each is steered until the car really does it (closed loop on speed +0xcc / turn rate +0xd8, written before the step).
// 2026-12-25 tester: few and small at the start, about four times as likely and more often big at the end; about the same number per race.
// 2026-12-25 tester: more pressure near the front and late: see Pick, and AiRacing.cs for the hard moves on the car ahead.
// Never your car, never on pit road, never under caution. Offline, one player. The setting is in horsepower.txt (mistakes), the log lines are in pit_road.log.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace H5PitRoad
{
	public static class AiMistakes
	{
		public static readonly string[] Labels = { "Off", "A Few", "Some", "A Lot" };
		public static readonly string[] Keys = { "off", "few", "some", "lot" };
		private static readonly float[] PerRace = { 0f, 3f, 8f, 16f };      // expected over the race distance, whole field

		internal const int RVA_AI = 0xa11e0, MAX_AI = 0x30;
		internal const int RVA_RACE_CONTROL = 0xa43e0;
		private const int RVA_AI_VT = 0x80a50, RVA_RACE_CONTROL_VT = 0x86ca8, RVA_RACE_MODE = 0x9f0d0;
		private const int RVA_LITE_GRIP = 0xa2fc8, RVA_LITE_LAT = 0xa2fc4, STATE = 0x1d80, FLAG_GREEN = 4, RM_RACE = 2;
		internal const int DIRTY = 0x8, DIRTY_VEL = 2;
		private const int DIRTY_SPIN = 4, SPIN = 0xdc;      // +0xd8..0xe0 = turn rate (rad/s, world; 0xdc = around the vertical), sent to PhysX when bit 4 of +8 is set. +0xe4 is the MASS (read as the turn rate until 1.5-test10: no car was ever picked)
		private const float STEP = 1f / 60f, SETTLE = 12f, WATCH = 6f;                    // no mistakes in the first seconds after a green

		private static readonly Random s_rnd = new Random();
		private static int s_tick, s_errors, s_count, s_startLap;
		private static float s_green, s_wait;      // seconds under this green / until the next mistake (< 0 = to be drawn)
		private static float s_run;                 // seconds since s_startLap, for the lap time
		private static IntPtr s_rc, s_base;
		private static int s_lap, s_laps, s_looks, s_missed;      // the lap seen last / looks without any car / looks without a car for the kind that was drawn

		// the one car that is making a mistake now, then watched for a few seconds to log how it ended
		private static IntPtr s_ai, s_car;
		private static int s_num;
		private static float s_t, s_maxSlip, s_v0, s_vMin;
		private const int LOOSE = 0, WIDE = 1, CLEARS = 2;
		private static int s_kind;
		private static bool s_lever, s_dirt; private static float s_maxTurn;      // for the log: grip could be lowered / fastest turn seen (rad/s)
		private static bool s_acting;                // still steered; false = let go
		private static float s_target, s_long, s_yaw0, s_turn, s_minTurn, s_free;      // slip wanted (rad) or share of the turn rate / longest time / turn rate and direction at the start
		private static IntPtr s_other; private static int s_otherNum; private static float s_side, s_gap;      // the car it moves over on (-1 = yours)

		internal static bool IsAi(IntPtr b, IntPtr ai) { return Marshal.ReadIntPtr(ai) == At(b, RVA_AI_VT); }
		private static void Leave(IntPtr b) { TireFailures.Idle(); AiWrecks.Clear(); if (s_rc == IntPtr.Zero) return; if (b != IntPtr.Zero && b == s_base) AiRacing.Off(b); Clear(); }
		internal static bool Errs(IntPtr car) { return s_ai != IntPtr.Zero && car == s_car; }
		internal static bool Acting(IntPtr car) { return s_ai != IntPtr.Zero && (car == s_car || car == s_other); }

		private static void Clear() { AiRacing.Clear(); AiWrecks.Clear(); s_ai = s_car = s_rc = IntPtr.Zero; s_green = s_run = s_guess = 0f; s_wait = -1f; s_count = 0; s_startLap = -1; s_lap = s_laps = s_looks = s_missed = 0; s_acting = false; s_other = IntPtr.Zero; }

		// before every physics step. b = physimpl.dll (checked), live = an offline race that runs, h = the only player's hybrid driver or 0
		internal static void Step(IntPtr b, bool live, IntPtr h)
		{
			if (live && h != IntPtr.Zero) RivalTags.Ready();
			LineUp.Step(b, live, h);
			AiDnf.Step(b, live, h);
			DamagePits.Step(b, live, h);
			if (s_errors > 3) return;
			try { Run(b, live, h); }
			catch (Exception ex)
			{
				s_errors++;
				try { if (b != IntPtr.Zero && b == s_base) AiRacing.Off(b); } catch (Exception) { }
				Clear();
				Entrypoint.Log("AI mistakes: step failed" + (s_errors > 3 ? " (part is off now)" : "") + ": " + ex);
			}
		}

		private static void Run(IntPtr b, bool live, IntPtr h)
		{
			int level = H5Horsepower.Horsepower.Mistakes, hard = H5Horsepower.Horsepower.Aggression;
			if (b == IntPtr.Zero || !live || h == IntPtr.Zero || (level <= 0 && hard <= 0 && H5Horsepower.Horsepower.Retaliation <= 0 && H5Horsepower.Horsepower.TireFailures <= 0 && H5Horsepower.Horsepower.BigWrecks <= 0)) { Leave(b); return; }
			IntPtr rc = Marshal.ReadIntPtr(b, RVA_RACE_CONTROL);
			if (rc == IntPtr.Zero || Marshal.ReadIntPtr(rc) != At(b, RVA_RACE_CONTROL_VT) || Marshal.ReadInt32(b, RVA_RACE_MODE) != RM_RACE) { Leave(b); return; }
			int tick = PitRoad.Tick();
			if (rc != s_rc || b != s_base || tick < s_tick) { Clear(); s_rc = rc; s_base = b; s_tick = tick; }      // another race
			if (tick == s_tick) return;                                                                                 // paused
			s_tick = tick;

			IntPtr info = Marshal.ReadIntPtr(h, 0x30);
			int lap = PitRoad.IsPitInfo(info) ? Marshal.ReadInt32(info, 0x40) : s_lap;
			if (lap < s_lap) { Clear(); s_rc = rc; }                                                               // the race was started again
			s_lap = lap; s_run += STEP;
			bool green = Marshal.ReadInt32(rc, STATE + 0x18) == FLAG_GREEN;
			s_green = green ? s_green + STEP : 0f;
			if (s_laps == 0) try { s_laps = MGIGameMaster.GetGlobal().GetNumLaps(); } catch (Exception) { s_laps = -1; }
			AiRacing.Step(b, h, hard, green, green && s_green >= (Progress() > 0.7f ? 7f : SETTLE), Progress(), RaceTime(), lap);
			AiWrecks.Step(b, h, green, green && s_green >= 3f);
			TireFailures.Step(b, h, green && s_green >= SETTLE, RaceTime(), PitRoad.IsPitInfo(info) ? lap : -1, CautionDrive.Cautions(b, rc));
			if (s_ai != IntPtr.Zero) { Watch(b, green, h); return; }
			if (!green || s_green < SETTLE) return;
			if (s_startLap < 0) { s_startLap = s_lap; s_run = 0f; }
			if (level <= 0) { s_wait = -1f; return; }
			if (s_wait < 0f) Draw(level);
			s_wait = Math.Max(0f, s_wait - STEP * Pace());      // stays at 0 until a car is found (below 0 = a new wait is drawn: until 2026-12-24 five of six mistakes were lost that way)
			if (s_wait > 0f || tick % 6 != 0) return;
			Pick(b, h);
		}

		// how far into the race, 0..1; 0.5 (= the average) when the race has no lap count. The lap goes on after a caution
		private static float Progress() { return s_laps > 0 && s_laps < 2000 ? Clamp(s_lap / (float)s_laps) : 0.5f; }
		internal static int Laps() { return s_laps > 0 && s_laps < 2000 ? s_laps : 0; }      // 0 = not known
		internal static int LapsLeft() { return Math.Max(0, Laps() - s_lap); }
		internal static float Pace() { return 0.4f + 1.2f * Progress(); }      // how fast the wait runs down: 0.4 at the start, 1.6 at the end, 1 on average

		// seconds to the next mistake: random around (race time / mistakes per race), so a short and a long race get about the same number
		private static void Draw(int level)
		{
			int laps = s_laps, lap = s_lap;
			try { laps = MGIGameMaster.GetGlobal().GetNumLaps(); } catch (Exception) { }
			s_laps = laps;
			float race = RaceTime(), mean = Math.Max(12f, race / PerRace[level]) - WATCH;
			s_wait = Math.Max(4f, Math.Min(4f * mean, (float)(-Math.Log(1.0 - s_rnd.NextDouble()) * mean)));      // WATCH: no new one starts while the last is followed
			double r = s_rnd.NextDouble(); s_kind = r < 0.4 ? LOOSE : r < 0.6 ? WIDE : CLEARS; s_missed = 0;
			if (s_count == 0) Say("on (" + Labels[level] + "): about " + PerRace[level].ToString("0") + " in this race of " + laps + " laps, one every " + (mean + WATCH).ToString("0") + " s or so; now lap " + lap + ", " + Pace().ToString("0.00") + " x that often");
		}

		// the game builds the race again after every caution, so the measured time is often not there: until 1.5-test16 that meant 50 s, a third of the mistakes on an 18 s lap
		private static float s_guess;
		internal static float RaceTime()
		{
			if (!(s_laps > 0 && s_laps < 2000)) return 1200f;
			if (s_startLap >= 0 && s_lap - s_startLap >= 2) return s_laps * Math.Max(12f, Math.Min(200f, s_run / (s_lap - s_startLap)));
			if (s_guess <= 0f) s_guess = Guess();
			return s_laps * s_guess;
		}

		private static void Pick(IntPtr b, IntPtr h)
		{
			IntPtr mine = Marshal.ReadIntPtr(h, 0x18), myCar = Marshal.ReadIntPtr(h, 0x48);
			List<IntPtr> ais = new List<IntPtr>(), cars = new List<IntPtr>();
			for (int i = 0; i < MAX_AI; i++)
			{
				IntPtr ai = Marshal.ReadIntPtr(b, RVA_AI + i * 8);
				if (ai == IntPtr.Zero || ai == mine || Marshal.ReadIntPtr(ai) != At(b, RVA_AI_VT) || Marshal.ReadInt32(ai, 0xf18) != i) continue;
				IntPtr car = Marshal.ReadIntPtr(ai, 0xf20);
				if (car == IntPtr.Zero || car == myCar) continue;
				ais.Add(ai); cars.Add(car);
			}
			List<int> pool = new List<int>(), side = new List<int>(), on = new List<int>();
			int racing = 0, turning = 0;
			float topV = 0f, topG = 0f;
			bool meOut = Marshal.ReadByte(h, 0x58) == 0;
			for (int i = 0; i < ais.Count; i++)
			{
				if ((uint)Marshal.ReadInt32(ais[i], 0xc34) >= 2) continue;                 // pits, or not racing
				IntPtr c = cars[i];
				racing++;
				float v = PitRoad.F(c, 0x1420), g = v * Math.Abs(PitRoad.F(c, SPIN));
				topV = Math.Max(topV, v); topG = Math.Max(topG, g);
				if (!(PitRoad.F(c, 0x1530) >= 0.99f) || !(Math.Abs(Slip(c)) < 0.12f)) continue;      // already unsettled
				if (v >= 30f && v < 150f && !AiRacing.Busy(c))
				{
					if (meOut && !AiRacing.Busy(myCar) && AtQuarter(c, myCar, v) && s_rnd.NextDouble() >= 0.9f * AiAnger.Friend(Marshal.ReadInt32(ais[i], 0xf18))) { side.Add(i); on.Add(-1); }
					for (int j = 0; j < ais.Count; j++)
						if (j != i && (uint)Marshal.ReadInt32(ais[j], 0xc34) < 2 && !AiRacing.Busy(cars[j]) && AtQuarter(c, cars[j], v)) { side.Add(i); on.Add(j); }
				}
				if (!(v >= 22f && v < 150f && g >= 6f && g < 80f)) continue;          // cornering, 50 mph or more
				turning++;
				pool.Add(i);
				if (AiRacing.Busy(c)) { pool.RemoveAt(pool.Count - 1); continue; }
				if (!Crowded(c, cars, ais) && !(meOut && Near(c, myCar, 12f))) continue;
				// racing somebody: three times as likely; with a place at the front at stake late in the race up to 17 times, so about half of the late ones are near the front (Iowa, test27: at most 8 times, and all were in P20 or worse) (2026-12-25 tester)
				float stake = AiRacing.Stake(AiRacing.Position(ais[i]), Progress());
				int more = 2 + (int)Math.Round(14f * Progress() * stake * stake);
				for (int n2 = 0; n2 < more; n2++) pool.Add(i);
			}
			if (pool.Count == 0 && side.Count == 0)                                     // nobody is in a corner or side by side now: next look in 0.1 s
			{
				if (++s_looks == 300) Say("no car to pick for 30 s: " + ais.Count + " AI cars, " + racing + " racing, " + turning + " in a corner (fastest " + (topV * 2.25f).ToString("0") + " mph, most " + (topG / 9.81f).ToString("0.0") + " g)");
				return;
			}
			s_looks = 0;
			if ((s_kind == CLEARS ? side.Count : pool.Count) == 0)
			{
				if (++s_missed < 100) return;                                              // 10 s without a car for this kind: the other kind then
				s_kind = s_kind == CLEARS ? LOOSE : CLEARS;
			}
			int n = s_rnd.Next(s_kind == CLEARS ? side.Count : pool.Count), k = s_kind == CLEARS ? side[n] : pool[n];
			IntPtr pick = cars[k];
			s_ai = ais[k]; s_car = pick; s_num = Marshal.ReadInt32(s_ai, 0xf18);
			s_t = s_free = s_maxSlip = 0f; s_v0 = s_vMin = PitRoad.F(pick, 0x1420); s_acting = true; s_other = IntPtr.Zero;
			s_yaw0 = PitRoad.F(pick, SPIN); s_turn = Math.Sign(s_yaw0); s_minTurn = 1f; s_maxTurn = 0f; s_lever = false; s_dirt = Dirt();
			s_count++; s_wait = -1f;
			string what = "#" + s_count + " (lap " + s_lap + "/" + s_laps + "): car " + s_num + " in P" + AiRacing.Position(s_ai), at = " at " + (s_v0 * 2.25f).ToString("0") + " mph, " + (s_v0 * Math.Abs(s_yaw0) / 9.81f).ToString("0.0") + " g";
			if (s_kind == LOOSE)
			{
				bool big = s_rnd.NextDouble() < 0.15f + 0.3f * Progress();      // most are a wiggle the driver can catch
				float deg = big ? 24f + 14f * (float)s_rnd.NextDouble() : 9f + 9f * (float)s_rnd.NextDouble();
				s_target = deg / 57.3f; s_long = 1.6f;
				Say(what + " gets loose" + at + ", rear out to " + deg.ToString("0") + " degrees");
			}
			else if (s_kind == WIDE)
			{
				s_target = 0.35f + 0.25f * (float)s_rnd.NextDouble(); s_long = 0.8f + 0.7f * (float)s_rnd.NextDouble();
				Say(what + " runs wide" + at + ", turns " + (s_target * 100f).ToString("0") + "% for " + s_long.ToString("0.0") + " s");
			}
			else
			{
				int o = on[n];
				s_other = o < 0 ? myCar : cars[o]; s_otherNum = o < 0 ? -1 : Marshal.ReadInt32(ais[o], 0xf18);
				float ahead, lat; Offset(pick, s_other, out ahead, out lat);
				s_side = Math.Sign(lat); s_gap = Math.Abs(lat); s_target = 1.1f + 0.7f * (float)s_rnd.NextDouble(); s_long = 3f;
				Say(what + " clears himself on " + Who() + at + ", " + (-ahead).ToString("0.0") + " m ahead of it, " + s_gap.ToString("0.0") + " m beside");
			}
		}

		private static string Who() { return s_otherNum < 0 ? "you" : "car " + s_otherNum; }

		// o is still at c's rear quarter, next to it and about as fast: the car a driver forgets
		private static bool AtQuarter(IntPtr c, IntPtr o, float v)
		{
			if (o == IntPtr.Zero || !(Math.Abs(PitRoad.F(o, 0x1420) - v) < 5f)) return false;
			if (!(PitRoad.F(c, 0xa0) * PitRoad.F(o, 0xa0) + PitRoad.F(c, 0xa8) * PitRoad.F(o, 0xa8) > 0.96f) || !(Math.Abs(PitRoad.F(c, 0xb0) - PitRoad.F(o, 0xb0)) < 1.5f)) return false;
			float ahead, lat; if (!Offset(c, o, out ahead, out lat)) return false;
			return ahead > -4.6f && ahead < -1f && Math.Abs(lat) > 2f && Math.Abs(lat) < 4.2f;
		}

		// where o is seen from c: metres ahead, metres to the side (along (fz, -fx))
		internal static bool Offset(IntPtr c, IntPtr o, out float ahead, out float lat)
		{
			float dx = PitRoad.F(o, 0xac) - PitRoad.F(c, 0xac), dz = PitRoad.F(o, 0xb4) - PitRoad.F(c, 0xb4), fx = PitRoad.F(c, 0xa0), fz = PitRoad.F(c, 0xa8), l = (float)Math.Sqrt(fx * fx + fz * fz);
			ahead = lat = 0f;
			if (!(l > 0.5f)) return false;
			ahead = (dx * fx + dz * fz) / l; lat = (dx * fz - dz * fx) / l;
			return true;
		}

		// the way the nose points against the way the car goes, rad; same sign as the turn rate = the rear is out
		internal static float Slip(IntPtr c)
		{
			float vx = PitRoad.F(c, 0xcc), vz = PitRoad.F(c, 0xd4), fx = PitRoad.F(c, 0xa0), fz = PitRoad.F(c, 0xa8);
			return vx * vx + vz * vz > 25f ? (float)Math.Atan2(fx * vz - fz * vx, vx * fx + vz * fz) : 0f;
		}

		private static float Clamp(float x) { return Math.Max(0f, Math.Min(1f, x)); }

		// seconds for a lap from the length of the track (miles): Bristol 18, Charlotte 30, Daytona 47, road courses 70-100
		private static float Guess()
		{
			try
			{
				MGIOptionsHub g = MGIOptionsHub.GetGlobal();
				IEventInfo e = g == null ? null : g.GetEventInfo();
				float mi = e == null || e.track == null ? 0f : e.track.trackLength;
				if (!(mi > 0.1f && mi < 15f)) return 50f;
				float mph = ((int)e.track.trackType & 3) == 3 ? 100f : Math.Min(190f, 75f + 70f * mi);
				return Math.Max(12f, Math.Min(200f, mi / mph * 3600f));
			}
			catch (Exception) { return 50f; }
		}

		// length of the track, 0 = not known
		internal static float Miles()
		{
			try { MGIOptionsHub g = MGIOptionsHub.GetGlobal(); IEventInfo e = g == null ? null : g.GetEventInfo(); return e == null || e.track == null ? 0f : e.track.trackLength; }
			catch (Exception) { return 0f; }
		}

		// the game's own mark for its dirt tracks
		internal static bool Dirt()
		{
			MGIOptionsHub g = MGIOptionsHub.GetGlobal();
			IEventInfo e = g == null ? null : g.GetEventInfo();
			return e != null && e.track != null && (((int)e.track.trackType & 0x10000) != 0 || DirtCoat.Bristol());      // TrackTypeConsts.DIRT_BIT
		}

		// lowered grip where the track allows it (both track values at 1.0: no lever, the car is only steered)
		private static bool Grip(IntPtr b, float share) { return Grip(b, s_car, share); }
		internal static bool Grip(IntPtr b, IntPtr car, float share)
		{
			float x;
			if (!Solve(PitRoad.F(b, RVA_LITE_GRIP), PitRoad.F(b, RVA_LITE_LAT) * PitRoad.F(car, 0x1538), share, out x)) return false;
			Put(car, 0x1530, x);
			return true;
		}

		private static void Spin(float w)
		{
			Put(s_car, SPIN, w);
			Marshal.WriteInt32(s_car, DIRTY, Marshal.ReadInt32(s_car, DIRTY) | DIRTY_SPIN);
		}

		// one step of the mistake; false = let the car go
		private static bool Act(IntPtr b, IntPtr h)
		{
			if (s_t > s_long || !(PitRoad.F(s_car, 0x1420) > 15f)) return false;
			float w = PitRoad.F(s_car, SPIN) * s_turn, w0 = Math.Abs(s_yaw0), slip = Slip(s_car) * s_turn;
			if (s_kind == LOOSE)
			{
				if (slip >= s_target) return false;
				// 2026-12-25 Bristol Dirt: 2 of 3 cars never reacted (1-4 degrees instead of 26-33). The longer nothing happens, the less grip and the harder the turn
				// (dirt tracks only, and only while the car still turns; faded out as the car comes round)
				float late = s_dirt && w > 0.5f * w0 ? Clamp((s_t - 0.4f) / 0.8f) * Clamp(2f - 3f * slip / s_target) : 0f;
				s_lever |= (late > 0f && Grip(b, 0.45f - 0.2f * late)) || Grip(b, 0.45f);
				float want = w0 + Math.Min(0.75f, 0.15f + 3.5f * (s_target - slip));      // turns in with the corner, and more
				if (want > w) Spin(s_turn * Math.Min(want, w + 0.07f + 0.18f * late));
			}
			else if (s_kind == WIDE)
			{
				Grip(b, 0.45f);
				float want = w0 * (1f - (1f - s_target) * Math.Min(1f, s_t / 0.3f));
				if (w > want) Spin(s_turn * Math.Max(want, w - 0.05f));
			}
			else
			{
				float ahead, lat;
				if (s_otherNum < 0 ? Marshal.ReadIntPtr(h, 0x48) != s_other || Marshal.ReadByte(h, 0x58) != 0 : !Runs(b, s_otherNum, s_other)) return false;
				if (!Offset(s_car, s_other, out ahead, out lat)) return false;
				s_gap = Math.Min(s_gap, Math.Abs(lat));
				if (ahead < -6.5f || ahead > 2f || lat * s_side < 1.8f || lat * s_side > 6f) return false;      // clear now, or into it
				float fx = PitRoad.F(s_car, 0xa0), fz = PitRoad.F(s_car, 0xa8), l = (float)Math.Sqrt(fx * fx + fz * fz), nx = s_side * fz / l, nz = -s_side * fx / l;
				float vx = PitRoad.F(s_car, 0xcc), vz = PitRoad.F(s_car, 0xd4), closing = (vx - PitRoad.F(s_other, 0xcc)) * nx + (vz - PitRoad.F(s_other, 0xd4)) * nz;
				float push = Math.Min(0.12f, s_target * Math.Min(1f, s_t / 0.5f) - closing);
				if (push > 0f)
				{
					Put(s_car, 0xcc, vx + nx * push); Put(s_car, 0xd4, vz + nz * push);
					Marshal.WriteInt32(s_car, DIRTY, Marshal.ReadInt32(s_car, DIRTY) | DIRTY_VEL);
				}
			}
			return true;
		}

		// AI number i is still there, drives this car, and races
		internal static bool Runs(IntPtr b, int i, IntPtr car)
		{
			IntPtr ai = Marshal.ReadIntPtr(b, RVA_AI + i * 8);
			return ai != IntPtr.Zero && !AiDnf.IsOut(i) && Marshal.ReadIntPtr(ai) == At(b, RVA_AI_VT) && Marshal.ReadIntPtr(ai, 0xf20) == car && (uint)Marshal.ReadInt32(ai, 0xc34) < 2;
		}

		// the per-car value that leaves this share of the car's grip: grip = (1 + (s-1) x) (1 + (l-1) x)
		private static bool Solve(float s, float l, float share, out float x)
		{
			x = 1f;
			if (!(s >= 1f && s < 3f && l > 0.5f && l < 4f)) return false;
			float goal = s * l * share;
			for (x = 1f; x > -8f; x -= 0.05f)
			{
				float p = 1f + (s - 1f) * x, q = 1f + (l - 1f) * x;
				if (p < 0.15f || q < 0.15f) return false;
				if (p * q <= goal) return true;
			}
			return false;
		}

		private static void Watch(IntPtr b, bool green, IntPtr h)
		{
			if (Marshal.ReadIntPtr(b, RVA_AI + s_num * 8) != s_ai || Marshal.ReadIntPtr(s_ai) != At(b, RVA_AI_VT) || Marshal.ReadIntPtr(s_ai, 0xf20) != s_car) { s_ai = s_car = s_other = IntPtr.Zero; s_acting = false; return; }
			s_t += STEP;
			if (s_acting && !(green && !AiWrecks.Wrecking(s_car) && Runs(b, s_num, s_car) && Act(b, h))) { s_acting = false; s_free = s_t; }
			float v = PitRoad.F(s_car, 0x1420);
			s_vMin = Math.Min(s_vMin, Math.Abs(v));
			s_maxTurn = Math.Max(s_maxTurn, PitRoad.F(s_car, SPIN) * s_turn);
			s_maxSlip = Math.Max(s_maxSlip, Math.Abs(Slip(s_car)) * 57.3f);
			if (Math.Abs(s_yaw0) > 0.01f && s_t < 2f) s_minTurn = Math.Min(s_minTurn, PitRoad.F(s_car, SPIN) / s_yaw0);
			if (s_t < WATCH && green) return;
			Say("#" + s_count + ": car " + s_num + (s_maxSlip > 60f ? " spun" : s_vMin < 10f ? " stopped or crashed" : s_maxSlip > 12f ? " slid and saved it" : " kept going") + (green ? "" : ", caution or end of race")
				+ (s_kind == CLEARS ? (s_gap < 2.1f ? ", into " : ", no contact with ") + Who() + " (closest " + s_gap.ToString("0.0") + " m)" : "")
				+ " (sideways up to " + s_maxSlip.ToString("0") + " degrees, slowest " + (s_vMin * 2.25f).ToString("0") + " mph" + (s_kind == WIDE ? ", least turn " + (s_minTurn * 100f).ToString("0") + "%" : "")
				+ (s_kind == LOOSE ? ", turn rate " + Math.Abs(s_yaw0).ToString("0.00") + " -> " + s_maxTurn.ToString("0.00") + ", grip " + (s_lever ? "lowered" : "NOT lowered") + " (track " + PitRoad.F(b, RVA_LITE_GRIP).ToString("0.00") + " x " + (PitRoad.F(b, RVA_LITE_LAT) * PitRoad.F(s_car, 0x1538)).ToString("0.00") + (s_dirt ? ", dirt)" : ")") : "")
				+ ", let go after " + s_free.ToString("0.0") + " s)");
			s_ai = s_car = s_other = IntPtr.Zero; s_acting = false;
		}

		private static bool Crowded(IntPtr c, List<IntPtr> cars, List<IntPtr> ais)
		{
			for (int i = 0; i < cars.Count; i++) if (cars[i] != c && (uint)Marshal.ReadInt32(ais[i], 0xc34) < 2 && Near(c, cars[i], 12f)) return true;
			return false;
		}

		private static bool Near(IntPtr a, IntPtr o, float d)
		{
			if (o == IntPtr.Zero) return false;
			float x = PitRoad.F(a, 0xac) - PitRoad.F(o, 0xac), z = PitRoad.F(a, 0xb4) - PitRoad.F(o, 0xb4);
			return x * x + z * z < d * d;
		}

		internal static void Put(IntPtr p, int off, float v) { if (!float.IsNaN(v) && !float.IsInfinity(v)) Marshal.WriteInt32(p, off, BitConverter.ToInt32(BitConverter.GetBytes(v), 0)); }
		private static IntPtr At(IntPtr p, int off) { return new IntPtr(p.ToInt64() + off); }
		private static void Say(string what) { Entrypoint.Log("AI mistakes: " + what); }
	}
}
