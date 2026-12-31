// NH5 Enhancements - AI Mistakes (2026-12-24, tester).
//
// How it works (physimpl.dll, read from its code): the AI cars run the engine's simple car model. Its tire limit is multiplied by two track values (sim_lite_grip,
// sim_lite_lateral_grip), both blended in by one value per car (+0x1530, normally 1). The engine lets that value climb back by 0.05 every step after a car had its
// wheels off the ground. Lowered for a moment it takes grip from that one car, and it comes back by itself within about a second.
// So: now and then, under green, one AI car makes a mistake; what follows is the game's own physics.
//   loose  = in a corner the rear steps out: less grip, and it turns faster than the corner until the car is as sideways as drawn, then it is let go (saved, or not)
//   wide   = in a corner the front washes out: less grip, and it turns slower than the corner for a moment
//   hooks  = at the rear corner of the car next to him he comes down on it, and turns it round (never yours)
//   snaps  = saves a slide with too much wheel: the car grips and goes round the other way, up the track
//   tight  = loose because of the car close on the outside;   edge = loose with two wheels on the edge of the track
//            (2026-12-27 tester)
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

		internal const int MAX_AI = 0x30;      // offsets: Eng.cs, one set for each engine
		internal static int RVA_AI { get { return Eng.Table; } }
		internal static int RVA_RACE_CONTROL { get { return Eng.RaceControl; } }
		private const int RM_RACE = 2; internal static bool IsRace(IntPtr b) { return Marshal.ReadInt32(b, Eng.RaceMode) == RM_RACE; }
		internal const int DIRTY = 0x8, DIRTY_VEL = 2;
		private const int DIRTY_SPIN = 4; private static int SPIN { get { return Eng.Spin; } }      // +0xd8..0xe0 = turn rate (rad/s, world; 0xdc = around the vertical), sent to PhysX when bit 4 of +8 is set. +0xe4 is the MASS (read as the turn rate until 1.5-test10: no car was ever picked)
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
		private const int LOOSE = 0, WIDE = 1, CLEARS = 2, HOOKS = 3, SNAPS = 4, TIGHT = 5, EDGE = 6; private static int s_phase; private static float s_phaseAt, s_dir, s_far, s_otherSlip; private static bool s_tapped;
		private static int s_kind;
		private static bool s_lever, s_dirt; private static float s_maxTurn;      // for the log: grip could be lowered / fastest turn seen (rad/s)
		private static bool s_acting;                // still steered; false = let go
		private static float s_target, s_long, s_yaw0, s_turn, s_minTurn, s_free;      // slip wanted (rad) or share of the turn rate / longest time / turn rate and direction at the start
		private static IntPtr s_other; private static int s_otherNum; private static float s_side, s_gap;      // the car it moves over on (-1 = yours)

		internal static bool IsAi(IntPtr b, IntPtr ai) { return Marshal.ReadIntPtr(ai) == At(b, Eng.AiVt); }
		// the engine leaves the memory (from PitRoad.Forget): nothing is written into it any more, the next one may lie at the same place
		internal static void Forget() { AiRacing.Forget(); Clear(); s_base = IntPtr.Zero; s_tick = 0; }
		private static void Leave(IntPtr b) { TireFailures.Idle(); AiWrecks.Clear(); if (s_rc == IntPtr.Zero) return; if (b != IntPtr.Zero && b == s_base) AiRacing.Off(b); Clear(); }
		internal static bool Errs(IntPtr car) { return s_ai != IntPtr.Zero && car == s_car; }
		internal static bool Acting(IntPtr car) { return s_ai != IntPtr.Zero && (car == s_car || car == s_other); }

		// the laps the race was planned for. Overtime makes it longer with every caution (Lime Rock 2026-12-29: 13 laps became 83): until 1.7-test42 everything that comes "so many times a race" got rarer with each one
		private static int s_planned;
		private static void Clear() { AiRacing.Clear(); AiWrecks.Clear(); s_ai = s_car = s_rc = IntPtr.Zero; s_green = s_run = s_guess = 0f; s_wait = -1f; s_count = 0; s_startLap = -1; s_lap = s_laps = s_looks = s_missed = 0; s_acting = false; s_other = IntPtr.Zero; }

		// before every physics step. b = physimpl.dll (checked), live = an offline race that runs, h = the only player's hybrid driver or 0
		internal static void Step(IntPtr b, bool live, IntPtr h)
		{
			if (live && h != IntPtr.Zero) RivalTags.Ready();
			bool heat = !EngineFile.Other, stops = heat || Eng.Stops; IntPtr b5 = heat ? b : IntPtr.Zero, h5 = heat ? h : IntPtr.Zero;      // LineUp and SegmentRace know Heat 5's engine only
			if (s_srx == heat) { s_srx = !heat; TireFailures.Switch(); AiDnf.Switch(); DamagePits.Switch(); PitStrategy.Switch(); PlayerRepair.Switch(); }      // another engine than in the last race
			IntPtr bs = stops ? b : IntPtr.Zero;
			LineUp.Step(b5, live && heat, h5);
			AiDnf.Step(bs, live, h);
			DirtGone.Step(bs, live, h);
			DamagePits.Step(bs, live, h);
			PitStrategy.Step(bs, live, h);
			SegmentRace.Step(b5, live && heat, h5);
			PlayerRepair.Step(bs, live, h);
			if (s_errors <= 3) Racing(b, live, h);
			SlideGrip.Step(b, live, h);      // last: it only takes away what the others left
		}
		private static bool s_srx;
		// an AI car that rolls out: 2.5 m/s each second, and what his engine puts in; most = m/s
		internal static void RollOut(IntPtr ai, IntPtr car, float most)
		{
			float v = PitRoad.F(car, Eng.V); if (!(v > most) || v > 130f) return;
			float less = Math.Min(v - most, (2.5f + 5f * Math.Max(0f, Math.Min(1f, PitRoad.F(ai, Eng.Gas))) * Math.Max(0f, 1f - v / 95f)) / 60f), k = 1f - less / v;
			for (int n = 0; n < 3; n++) Put(car, Eng.VX + n * 4, PitRoad.F(car, Eng.VX + n * 4) * k);
			Marshal.WriteInt32(car, DIRTY, Marshal.ReadInt32(car, DIRTY) | DIRTY_VEL);
		}
		private static void Racing(IntPtr b, bool live, IntPtr h)
		{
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
			if (!CautionDrive.Known(b, rc)) { Leave(b); return; }
			int tick = PitRoad.Tick();
			if (rc != s_rc || b != s_base || tick < s_tick) { Clear(); s_rc = rc; s_base = b; s_tick = tick; }      // another race
			if (tick == s_tick) return;                                                                                 // paused
			s_tick = tick;

			IntPtr info = Marshal.ReadIntPtr(h, 0x30);
			int lap = PitRoad.IsPitInfo(info) ? Marshal.ReadInt32(info, 0x40) : s_lap;
			if (lap < s_lap) { Clear(); s_rc = rc; }                                                               // the race was started again
			s_lap = lap; s_run += STEP;
			bool green = CautionDrive.Green(b, rc);
			s_green = green ? s_green + STEP : 0f;
			if (s_laps == 0 || tick % 60 == 0) try { s_laps = MGIGameMaster.GetGlobal().GetNumLaps(); } catch (Exception) { if (s_laps == 0) s_laps = -1; }
			if (s_laps > 0 && (s_planned <= 0 || s_laps < s_planned || CautionDrive.Cautions(b, rc) == 0)) s_planned = s_laps;
			AiRacing.Step(b, h, hard, green, green && s_green >= (Progress() > 0.7f ? 7f : SETTLE), Progress(), RaceTime(), lap);
			AiWrecks.Step(b, h, green, green && s_green >= 3f);
			if (!Eng.Stops) TireFailures.Idle(); else TireFailures.Step(b, h, green && s_green >= SETTLE, RaceTime(), PitRoad.IsPitInfo(info) ? lap : -1, CautionDrive.Cautions(b, rc));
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
			float race = RaceTime(), many = PerRace[level] * Short(race), mean = Math.Max(12f, race / many) * (ClayCup.On ? ClayCup.MISTAKES : 1f) - WATCH;
			s_wait = Math.Max(4f, Math.Min(4f * mean, (float)(-Math.Log(1.0 - s_rnd.NextDouble()) * mean)));      // WATCH: no new one starts while the last is followed
			double r = s_rnd.NextDouble(); s_kind = r < 0.2 ? LOOSE : r < 0.32 ? WIDE : r < 0.55 ? CLEARS : r < 0.7 ? HOOKS : r < 0.82 ? SNAPS : r < 0.92 ? TIGHT : EDGE; s_missed = 0;
			if (s_count == 0) Say("on (" + Labels[level] + "): about " + (many / (ClayCup.On ? ClayCup.MISTAKES : 1f)).ToString("0") + " in this race of " + (s_planned > 0 && s_planned < laps ? s_planned + " (now " + laps + ")" : laps.ToString()) + " laps, one every " + (mean + WATCH).ToString("0") + " s or so; now lap " + lap + ", " + Pace().ToString("0.00") + " x that often");
		}

		// the game builds the race again after every caution, so the measured time is often not there: until 1.5-test16 that meant 50 s, a third of the mistakes on an 18 s lap
		private static float s_guess;
		internal static float RaceTime()
		{
			if (!(s_laps > 0 && s_laps < 2000)) return 1200f;
			int laps = s_planned > 0 ? Math.Min(s_planned, s_laps) : s_laps;
			if (s_startLap >= 0 && s_lap - s_startLap >= 2) return laps * Math.Max(12f, Math.Min(200f, s_run / (s_lap - s_startLap)));
			if (s_guess <= 0f) s_guess = Guess();
			return laps * s_guess;
		}

		// 2026-12-30, 7 laps on Charlotte Dirt (2 minutes), tester: the numbers per race are meant for a race of some length.
		// Under six minutes there are fewer of them (a third at two minutes), and nothing breaks by itself before lap 3 (EARLY)
		internal const int EARLY = 3;
		internal static float Short(float raceTime) { return Math.Min(1f, Math.Max(120f, raceTime) / 360f); }

		private static void Pick(IntPtr b, IntPtr h)
		{
			IntPtr mine = Marshal.ReadIntPtr(h, 0x18), myCar = Marshal.ReadIntPtr(h, 0x48);
			List<IntPtr> ais = new List<IntPtr>(), cars = new List<IntPtr>();
			for (int i = 0; i < MAX_AI; i++)
			{
				IntPtr ai = Marshal.ReadIntPtr(b, RVA_AI + i * 8);
				if (ai == IntPtr.Zero || ai == mine || Marshal.ReadIntPtr(ai) != At(b, Eng.AiVt) || Marshal.ReadInt32(ai, Eng.Num) != i) continue;
				IntPtr car = Marshal.ReadIntPtr(ai, Eng.Car);
				if (car == IntPtr.Zero || car == myCar) continue;
				ais.Add(ai); cars.Add(car);
			}
			List<int> pool = new List<int>(), side = new List<int>(), on = new List<int>(), hook = new List<int>(), under = new List<int>(), under2 = new List<int>(), edge = new List<int>();
			int racing = 0, turning = 0;
			float topV = 0f, topG = 0f;
			bool meOut = Marshal.ReadByte(h, 0x58) == 0;
			for (int i = 0; i < ais.Count; i++)
			{
				if ((uint)Marshal.ReadInt32(ais[i], Eng.Stage) >= 2) continue;                 // pits, or not racing
				IntPtr c = cars[i];
				racing++;
				float v = PitRoad.F(c, Eng.V), g = v * Math.Abs(PitRoad.F(c, SPIN));
				topV = Math.Max(topV, v); topG = Math.Max(topG, g);
				if (!(PitRoad.F(c, Eng.Blend) >= 0.99f) || !(Math.Abs(Slip(c)) < 0.12f)) continue;      // already unsettled
				if (v >= 30f && v < 150f && !AiRacing.Busy(c) && !AiPanic.Busy(c))
				{
					if (meOut && !AiRacing.Busy(myCar) && AtQuarter(c, myCar, v) && s_rnd.NextDouble() >= 0.9f * AiAnger.Friend(Marshal.ReadInt32(ais[i], Eng.Num))) { side.Add(i); on.Add(-1); }
					for (int j = 0; j < ais.Count; j++)
						if (j != i && (uint)Marshal.ReadInt32(ais[j], Eng.Stage) < 2 && !AiRacing.Busy(cars[j]) && AtQuarter(c, cars[j], v)) { side.Add(i); on.Add(j); float d1, d2; if (!AiPanic.Busy(cars[j]) && Offset(c, cars[j], out d1, out d2) && Math.Abs(d2) > 2.3f) hook.Add(side.Count - 1); }
				}
				if (!(v >= 22f && v < 150f && g >= 6f && g < 80f)) continue;          // cornering, 50 mph or more
				turning++;
				if (AiRacing.Busy(c) || AiPanic.Busy(c)) continue;
				pool.Add(i);
				if (Math.Abs(PitRoad.F(ais[i], Eng.Beside)) > PitRoad.F(ais[i], Eng.Half) - 0.4f) edge.Add(i);
				float outside = -Math.Sign(PitRoad.F(c, SPIN)), far1, lat1;
				for (int j = 0; j <= ais.Count; j++)
				{
					IntPtr o1 = j < ais.Count ? cars[j] : meOut ? myCar : IntPtr.Zero; if (o1 == IntPtr.Zero || o1 == c || (j < ais.Count && (uint)Marshal.ReadInt32(ais[j], Eng.Stage) >= 2)) continue;
					if (Offset(c, o1, out far1, out lat1) && far1 > -2.5f && far1 < 3f && lat1 * outside > 1.8f && lat1 * outside < 2.9f) { under.Add(i); under2.Add(j < ais.Count ? j : -1); break; }
				}
				if (!Crowded(c, cars, ais) && !(meOut && Near(c, myCar, 12f))) continue;
				// racing somebody: three times as likely; with a place at the front at stake late in the race up to 17 times, so about half of the late ones are near the front (Iowa, test27: at most 8 times, and all were in P20 or worse) (2026-12-25 tester)
				float stake = AiRacing.Stake(Marshal.ReadInt32(ais[i], Eng.Num), AiRacing.Position(ais[i]), Progress());
				int more = 2 + (int)Math.Round(14f * Progress() * stake * stake);
				for (int n2 = 0; n2 < more; n2++) pool.Add(i);
			}
			if (pool.Count == 0 && side.Count == 0)                                     // nobody is in a corner or side by side now: next look in 0.1 s
			{
				if (++s_looks == 300) Say("no car to pick for 30 s: " + ais.Count + " AI cars, " + racing + " racing, " + turning + " in a corner (fastest " + (topV * 2.25f).ToString("0") + " mph, most " + (topG / 9.81f).ToString("0.0") + " g)");
				return;
			}
			s_looks = 0;
			int found = s_kind == CLEARS ? side.Count : s_kind == HOOKS ? hook.Count : s_kind == TIGHT ? under.Count : s_kind == EDGE ? edge.Count : pool.Count;
			if (found == 0)
			{
				if (++s_missed < (s_kind > CLEARS ? 50 : 100)) return;                                              // 10 s without a car for this kind: the other kind then
				s_missed = 0; s_kind = s_kind == LOOSE || s_kind == WIDE ? CLEARS : LOOSE; found = s_kind == CLEARS ? side.Count : pool.Count; if (found == 0) return;
			}
			int n = s_rnd.Next(found), pair = -1; if (s_kind == HOOKS) { pair = hook[n]; n = pair; }
			int k = s_kind == CLEARS ? side[n] : s_kind == HOOKS ? on[n] : s_kind == TIGHT ? under[n] : s_kind == EDGE ? edge[n] : pool[n];      // hooks: it is the one behind who does it
			IntPtr pick = cars[k];
			s_ai = ais[k]; s_car = pick; s_num = Marshal.ReadInt32(s_ai, Eng.Num);
			s_t = s_free = s_maxSlip = 0f; s_v0 = s_vMin = PitRoad.F(pick, Eng.V); s_acting = true; s_other = IntPtr.Zero;
			s_yaw0 = PitRoad.F(pick, SPIN); s_turn = Math.Sign(s_yaw0); s_minTurn = 1f; s_maxTurn = 0f; s_lever = false; s_dirt = Dirt(); s_phase = 0; s_phaseAt = s_otherSlip = 0f; s_tapped = false;
			s_count++; s_wait = -1f;
			string what = "#" + s_count + " (lap " + s_lap + "/" + s_laps + "): car " + s_num + " in P" + AiRacing.Position(s_ai), at = " at " + (s_v0 * 2.25f).ToString("0") + " mph, " + (s_v0 * Math.Abs(s_yaw0) / 9.81f).ToString("0.0") + " g";
			if (s_kind == LOOSE)
			{
				bool big = s_rnd.NextDouble() < 0.15f + 0.3f * Progress();      // most are a wiggle the driver can catch
				float deg = big ? 24f + 14f * (float)s_rnd.NextDouble() : 9f + 9f * (float)s_rnd.NextDouble();
				s_target = deg / 57.3f; s_long = 1.6f;
				Say(what + " gets loose" + at + ", rear out to " + deg.ToString("0") + " degrees");
			}
			else if (s_kind == SNAPS)
			{
				s_target = (10f + 7f * (float)s_rnd.NextDouble()) / 57.3f; s_long = 1.4f; s_far = (30f + 45f * (float)s_rnd.NextDouble()) / 57.3f;
				Say(what + " gets loose" + at + " and saves it with too much wheel, " + (s_far * 57.3f).ToString("0") + " degrees the other way");
			}
			else if (s_kind == TIGHT || s_kind == EDGE)
			{
				float deg = 12f + (14f + 16f * Progress()) * (float)s_rnd.NextDouble(); s_target = deg / 57.3f; s_long = 1.6f;
				Say(what + " gets loose" + at + (s_kind == EDGE ? " on the edge of the track" : " under " + (under2[n] < 0 ? "you" : "car " + Marshal.ReadInt32(ais[under2[n]], Eng.Num))) + ", rear out to " + deg.ToString("0") + " degrees");
			}
			else if (s_kind == HOOKS)
			{
				int o = side[pair]; s_other = cars[o]; s_otherNum = Marshal.ReadInt32(ais[o], Eng.Num); float ahead, lat; Offset(pick, s_other, out ahead, out lat);
				s_side = Math.Sign(lat); s_gap = Math.Abs(lat); s_target = 1.3f + 0.7f * (float)s_rnd.NextDouble(); s_long = 2.5f; s_far = (20f + (30f + 25f * Progress()) * (float)s_rnd.NextDouble()) / 57.3f;
				Say(what + " comes down on the rear corner of car " + s_otherNum + at + ", " + ahead.ToString("0.0") + " m behind it, " + s_gap.ToString("0.0") + " m beside");
			}
			else if (s_kind == WIDE)
			{
				s_target = 0.35f + 0.25f * (float)s_rnd.NextDouble(); s_long = 0.8f + 0.7f * (float)s_rnd.NextDouble();
				Say(what + " runs wide" + at + ", turns " + (s_target * 100f).ToString("0") + "% for " + s_long.ToString("0.0") + " s");
			}
			else
			{
				int o = on[n];
				s_other = o < 0 ? myCar : cars[o]; s_otherNum = o < 0 ? -1 : Marshal.ReadInt32(ais[o], Eng.Num);
				float ahead, lat; Offset(pick, s_other, out ahead, out lat);
				s_side = Math.Sign(lat); s_gap = Math.Abs(lat); s_target = 1.1f + 0.7f * (float)s_rnd.NextDouble(); s_long = 3f;
				Say(what + " clears himself on " + Who() + at + ", " + (-ahead).ToString("0.0") + " m ahead of it, " + s_gap.ToString("0.0") + " m beside");
			}
		}

		private static string Who() { return s_otherNum < 0 ? "you" : "car " + s_otherNum; }

		// o is still at c's rear quarter, next to it and about as fast: the car a driver forgets
		private static bool AtQuarter(IntPtr c, IntPtr o, float v)
		{
			if (o == IntPtr.Zero || !(Math.Abs(PitRoad.F(o, Eng.V) - v) < 5f)) return false;
			if (!(PitRoad.F(c, Eng.FX) * PitRoad.F(o, Eng.FX) + PitRoad.F(c, Eng.FZ) * PitRoad.F(o, Eng.FZ) > 0.96f) || !(Math.Abs(PitRoad.F(c, Eng.Y) - PitRoad.F(o, Eng.Y)) < 1.5f)) return false;
			float ahead, lat; if (!Offset(c, o, out ahead, out lat)) return false;
			return ahead > -4.6f && ahead < -1f && Math.Abs(lat) > 2f && Math.Abs(lat) < 4.2f;
		}

		// where o is seen from c: metres ahead, metres to the side (along (fz, -fx))
		internal static bool Offset(IntPtr c, IntPtr o, out float ahead, out float lat)
		{
			float dx = PitRoad.F(o, Eng.X) - PitRoad.F(c, Eng.X), dz = PitRoad.F(o, Eng.Z) - PitRoad.F(c, Eng.Z), fx = PitRoad.F(c, Eng.FX), fz = PitRoad.F(c, Eng.FZ), l = (float)Math.Sqrt(fx * fx + fz * fz);
			ahead = lat = 0f;
			if (!(l > 0.5f)) return false;
			ahead = (dx * fx + dz * fz) / l; lat = (dx * fz - dz * fx) / l;
			return true;
		}

		// the way the nose points against the way the car goes, rad; same sign as the turn rate = the rear is out
		internal static float Slip(IntPtr c)
		{
			float vx = PitRoad.F(c, Eng.VX), vz = PitRoad.F(c, Eng.VZ), fx = PitRoad.F(c, Eng.FX), fz = PitRoad.F(c, Eng.FZ);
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
			if (!Solve(PitRoad.F(b, Eng.LiteGrip), PitRoad.F(b, Eng.LiteLat) * PitRoad.F(car, Eng.Lat), share, out x)) return false;
			Put(car, Eng.Blend, x);
			return true;
		}

		// the same, but only when the car has more than this share now
		internal static bool Lower(IntPtr b, IntPtr car, float share)
		{
			float s = PitRoad.F(b, Eng.LiteGrip), l = PitRoad.F(b, Eng.LiteLat) * PitRoad.F(car, Eng.Lat), now = PitRoad.F(car, Eng.Blend), x;
			if (!Solve(s, l, share, out x) || !((1f + (s - 1f) * x) * (1f + (l - 1f) * x) < (1f + (s - 1f) * now) * (1f + (l - 1f) * now))) return false;
			Put(car, Eng.Blend, x); return true;
		}

		private static void Spin(float w)
		{
			Put(s_car, SPIN, w);
			Marshal.WriteInt32(s_car, DIRTY, Marshal.ReadInt32(s_car, DIRTY) | DIRTY_SPIN);
		}

		// one step of the mistake; false = let the car go
		private static bool Act(IntPtr b, IntPtr h)
		{
			if (s_t - s_phaseAt > s_long || !(PitRoad.F(s_car, Eng.V) > 15f)) return false;
			if (s_kind == HOOKS && s_phase == 1)      // the car he touched: its rear is pushed away, its nose comes round towards him
			{
				if (!Runs(b, s_otherNum, s_other) || AiWrecks.Wrecking(s_other)) return false;
				float round = Slip(s_other) * s_dir; if (round >= s_far) return false;
				Grip(b, s_other, 0.45f); AiPanic.Turn(s_other, s_dir, 0.25f + 2f * (s_far - round), 0.07f); return true;
			}
			if (s_kind == SNAPS && s_phase == 1)
			{
				float round = -Slip(s_car) * s_turn; if (round >= s_far) return false;
				Grip(b, 0.5f); AiPanic.Turn(s_car, -s_turn, 0.35f + 1.8f * (s_far - Math.Max(0f, round)), 0.1f); return true;
			}
			float w = PitRoad.F(s_car, SPIN) * s_turn, w0 = Math.Abs(s_yaw0), slip = Slip(s_car) * s_turn;
			if (s_kind == LOOSE || s_kind >= SNAPS)
			{
				if (slip >= s_target) { if (s_kind != SNAPS) return false; s_phase = 1; s_phaseAt = s_t; s_long = 1.3f; return true; }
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
				if (s_kind == HOOKS && s_gap < 2.12f && ahead > 0.3f && ahead < 6.5f) { s_phase = 1; s_phaseAt = s_t; s_long = 1.2f; s_tapped = true; s_dir = -s_side; return true; }
				if ((s_kind == HOOKS ? ahead > 6.5f || ahead < 0.3f : ahead < -6.5f || ahead > 2f) || lat * s_side < 1.8f || lat * s_side > 6f) return false;      // clear now, or into it
				float fx = PitRoad.F(s_car, Eng.FX), fz = PitRoad.F(s_car, Eng.FZ), l = (float)Math.Sqrt(fx * fx + fz * fz), nx = s_side * fz / l, nz = -s_side * fx / l;
				float vx = PitRoad.F(s_car, Eng.VX), vz = PitRoad.F(s_car, Eng.VZ), closing = (vx - PitRoad.F(s_other, Eng.VX)) * nx + (vz - PitRoad.F(s_other, Eng.VZ)) * nz;
				float push = Math.Min(0.12f, s_target * Math.Min(1f, s_t / 0.5f) - closing);
				if (push > 0f)
				{
					Put(s_car, Eng.VX, vx + nx * push); Put(s_car, Eng.VZ, vz + nz * push);
					Marshal.WriteInt32(s_car, DIRTY, Marshal.ReadInt32(s_car, DIRTY) | DIRTY_VEL);
				}
			}
			return true;
		}

		// AI number i is still there, drives this car, and races
		internal static bool Runs(IntPtr b, int i, IntPtr car)
		{
			IntPtr ai = Marshal.ReadIntPtr(b, RVA_AI + i * 8);
			return ai != IntPtr.Zero && !AiDnf.IsOut(i) && Marshal.ReadIntPtr(ai) == At(b, Eng.AiVt) && Marshal.ReadIntPtr(ai, Eng.Car) == car && (uint)Marshal.ReadInt32(ai, Eng.Stage) < 2;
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
			if (Marshal.ReadIntPtr(b, RVA_AI + s_num * 8) != s_ai || Marshal.ReadIntPtr(s_ai) != At(b, Eng.AiVt) || Marshal.ReadIntPtr(s_ai, Eng.Car) != s_car) { s_ai = s_car = s_other = IntPtr.Zero; s_acting = false; return; }
			s_t += STEP;
			if (s_acting && !(green && !AiWrecks.Wrecking(s_car) && Runs(b, s_num, s_car) && Act(b, h))) { s_acting = false; s_free = s_t; }
			if (s_tapped && Runs(b, s_otherNum, s_other)) s_otherSlip = Math.Max(s_otherSlip, Math.Abs(Slip(s_other)) * 57.3f);
			float v = PitRoad.F(s_car, Eng.V);
			s_vMin = Math.Min(s_vMin, Math.Abs(v));
			s_maxTurn = Math.Max(s_maxTurn, PitRoad.F(s_car, SPIN) * s_turn);
			s_maxSlip = Math.Max(s_maxSlip, Math.Abs(Slip(s_car)) * 57.3f);
			if (Math.Abs(s_yaw0) > 0.01f && s_t < 2f) s_minTurn = Math.Min(s_minTurn, PitRoad.F(s_car, SPIN) / s_yaw0);
			if (s_t < WATCH && green) return;
			Say("#" + s_count + ": car " + s_num + (s_maxSlip > 60f ? " spun" : s_vMin < 10f ? " stopped or crashed" : s_maxSlip > 12f ? " slid and saved it" : " kept going") + (green ? "" : ", caution or end of race")
				+ (s_kind == CLEARS || s_kind == HOOKS ? (s_gap < 2.1f ? ", into " : ", no contact with ") + Who() + " (closest " + s_gap.ToString("0.0") + " m)" : "")
				+ " (sideways up to " + s_maxSlip.ToString("0") + " degrees, slowest " + (s_vMin * 2.25f).ToString("0") + " mph" + (s_kind == WIDE ? ", least turn " + (s_minTurn * 100f).ToString("0") + "%" : "")
				+ (s_tapped ? "; car " + s_otherNum + " sideways up to " + s_otherSlip.ToString("0") + " degrees" : "")
				+ (s_kind == LOOSE || s_kind >= SNAPS ? ", turn rate " + Math.Abs(s_yaw0).ToString("0.00") + " -> " + s_maxTurn.ToString("0.00") + ", grip " + (s_lever ? "lowered" : "NOT lowered") + " (track " + PitRoad.F(b, Eng.LiteGrip).ToString("0.00") + " x " + (PitRoad.F(b, Eng.LiteLat) * PitRoad.F(s_car, Eng.Lat)).ToString("0.00") + (s_dirt ? ", dirt)" : ")") : "")
				+ ", let go after " + s_free.ToString("0.0") + " s)");
			s_ai = s_car = s_other = IntPtr.Zero; s_acting = false;
		}

		private static bool Crowded(IntPtr c, List<IntPtr> cars, List<IntPtr> ais)
		{
			for (int i = 0; i < cars.Count; i++) if (cars[i] != c && (uint)Marshal.ReadInt32(ais[i], Eng.Stage) < 2 && Near(c, cars[i], 12f)) return true;
			return false;
		}

		private static bool Near(IntPtr a, IntPtr o, float d)
		{
			if (o == IntPtr.Zero) return false;
			float x = PitRoad.F(a, Eng.X) - PitRoad.F(o, Eng.X), z = PitRoad.F(a, Eng.Z) - PitRoad.F(o, Eng.Z);
			return x * x + z * z < d * d;
		}

		internal static void Put(IntPtr p, int off, float v) { if (!float.IsNaN(v) && !float.IsInfinity(v)) Marshal.WriteInt32(p, off, BitConverter.ToInt32(BitConverter.GetBytes(v), 0)); }
		private static IntPtr At(IntPtr p, int off) { return new IntPtr(p.ToInt64() + off); }
		private static void Say(string what) { Entrypoint.Log("AI mistakes: " + what); }
	}
}
