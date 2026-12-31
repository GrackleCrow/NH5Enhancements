// NH5 Enhancements - setting AI Aggression: harder racing late in a race and near the front (2026-12-25, tester
// ). The mistakes under pressure are in AiMistakes.Pick; this file has the moves.
//
// How it works (physimpl.dll, read from its code): every AI car has one "hated car" (+0xbbc, a car number or -1; career rivals use it, AISetHatingCar). For that one car it
//   - skips the check for a car ahead (0x111d0), so it does not lift for it, and
//   - leaves 0.1 m beside it in place of 1 m (0xda70).
// A move = one AI car gets the car just ahead as its hated car for a few seconds and carries a little more speed until they touch. The contact is the game's own physics.
// For the whole field, step by step with the laps: less patience before a pass (pass_hys_min / max) and less giving way (moveout_factor).
// 2026-12-25 Iowa (test27): 8 moves, 3 reached the car ahead, nobody was upset by it: too little speed for the gap. Since test28 it closes in faster, from nearer, and keeps in line.
// Gaps / Hunt: a car one place back first closes up, then follows, then makes its move; one that is too far back holds its place.
// Never in the first seconds of a green, never on pit road, never under caution; offline, one player. Your car can be the one that is hit; it is never steered.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace H5PitRoad
{
	public static class AiRacing
	{
		private static readonly float[] PerRace = { 0f, 2f, 5f, 10f };       // moves over the race distance, whole field
		private static int HATED { get { return Eng.Hated; } } private static int STATE { get { return Eng.State; } }                       // +0xf08 -> +0 lap, +4 position
		private static int[] Globals { get { return Eng.Patience; } }  // pass_hys_min, pass_hys_max, moveout_factor
		private const float STEP = 1f / 60f, LONG = 5f, WATCH = 5f, LENGTH = 5.2f;

		private static readonly Random s_rnd = new Random();
		private static readonly float[] s_stock = new float[3], s_wrote = { float.NaN, float.NaN, float.NaN };
		private static float s_wait = -1f, s_t, s_end, s_touch, s_closing, s_want, s_gap, s_hisSlip, s_mySlip, s_hisMin, s_hisV0;
		private static int s_count, s_num, s_target, s_old, s_pos, s_hisPos, s_fieldTick, s_none, s_extra;      // s_extra: tries for the win in the last laps, on top of the usual number
		private static float s_hit; private static string s_why = "";      // closing speed at the contact, m/s / why the move ended
		private static bool s_on, s_said, s_me, s_lean, s_paid;      // the car is still hated / logged once / the car ahead is yours
		private static IntPtr s_ai, s_car, s_other;       // the car that makes the move, the car ahead

		// the race is gone or was built again: the AI objects may be freed, nothing is written here
		internal static void Clear() { s_ai = s_car = s_other = IntPtr.Zero; s_on = false; s_wait = -1f; s_count = 0; s_said = false; s_hunt.Clear(); Array.Clear(s_near, 0, s_near.Length); s_logLap = -1; s_none = 0; AiAnger.Clear(); AiDefend.Clear(); AiFriends.Clear(); }

		internal static void Forget() { for (int i = 0; i < 3; i++) s_wrote[i] = float.NaN; }
		internal static bool Busy(IntPtr car) { return s_ai != IntPtr.Zero && (car == s_car || car == s_other); }

		// 0..1: what is at stake for the car in this place, the more so the later it is
		internal static float Stake(int pos, float progress)
		{
			float w = pos <= 0 ? 0.15f : pos <= 2 ? 1f : pos == 3 ? 0.8f : pos <= 5 ? 0.6f : pos <= 10 ? 0.4f : 0.15f;
			return 0.3f + (w - 0.3f) * progress;
		}

		internal static float Stake(int num, int pos, float progress) { return Math.Max(Stake(pos, progress), Desperation.Stake(num, progress)); }
		// he has followed this car for a second
		internal static bool Settled(int num, int prey) { return num >= 0 && num < s_near.Length && s_prey[num] == prey && s_near[num] >= 1f; }

		internal static int Position(IntPtr ai)
		{
			IntPtr st = Marshal.ReadIntPtr(ai, STATE);
			int p = st == IntPtr.Zero ? 0 : Marshal.ReadInt32(st, 4);
			return p > 0 && p <= 60 ? p : 0;
		}

		// every physics step of an offline race; settled = green for some seconds
		internal static void Step(IntPtr b, IntPtr h, int level, bool green, bool settled, float progress, float raceSeconds, int lap)
		{
			if (H5Horsepower.Horsepower.Retaliation > 0) AiAnger.Step(b, h, green, lap); else AiAnger.Off();
			Desperation.Step(level, green, progress, lap);
			if (++s_fieldTick >= 60) { s_fieldTick = 0; Field(b, level, progress); }
			AiDefend.Step(b, h, settled, s_fieldTick % 6 == 1);
			AiFriends.Step(b, h, green, settled, s_fieldTick % 6 == 2);
			if (!settled) { s_hunt.Clear(); Array.Clear(s_near, 0, s_near.Length); }
			else { if (s_fieldTick % 6 == 0) Gaps(b, h, progress, lap); Hunt(b, h); }
			if (s_ai != IntPtr.Zero) { Follow(b, h, green); return; }
			if (progress < 0.5f) s_extra = 0;
			if (!settled) return;
			if (s_fieldTick % 6 == 3 && AiAnger.Try(b, h, progress)) return;
			if (s_fieldTick % 6 == 4 && Desperation.Try(b, h, level, progress)) return;
			if (level <= 0) { s_wait = -1f; return; }                                          // AI Aggression off: only paybacks
			if (s_wait < 0f)
			{
				float many = PerRace[level] * AiMistakes.Short(raceSeconds), mean = Math.Max(12f, raceSeconds / many) - 7f;      // 7: about how long a move is followed
				s_wait = Math.Max(3f, Math.Min(4f * mean, (float)(-Math.Log(1.0 - s_rnd.NextDouble()) * mean)));
				if (!s_said) { s_said = true; Say("on: about " + many.ToString("0") + " hard moves in this race, most of them late and near the front"); }
			}
			s_wait = Math.Max(0f, s_wait - STEP * (0.2f + 2.4f * progress * progress));      // 0.2 at the start, 2.6 at the end, 1 on average
			if (s_fieldTick % 6 == 0 && (s_wait <= 0f || (progress >= 0.9f && s_extra < level))) Pick(b, h, progress);
		}

		// less patience and less giving way as the laps go by. The game writes its own values when it builds a race: those are the base
		private static void Field(IntPtr b, int level, float progress)
		{
			float k = level <= 0 ? 0f : progress * (level == 1 ? 0.5f : 1f);
			for (int i = 0; i < 3; i++)
			{
				float now = PitRoad.F(b, Globals[i]);
				if (!(now >= 0f && now < 100f)) continue;
				if (now != s_wrote[i]) s_stock[i] = now;
				float v = i == 2 ? s_stock[i] * (1f - 0.6f * k) : s_stock[i] / (1f + 0.6f * k);
				AiMistakes.Put(b, Globals[i], v);
				s_wrote[i] = v;
			}
		}

		// the race is over, the setting was switched off or a step failed: everything back as the game had it
		internal static void Off(IntPtr b)
		{
			s_hunt.Clear(); Array.Clear(s_near, 0, s_near.Length);
			AiDefend.Off(b); AiFriends.Off(b);
			if (s_on && Mine(b)) Release();
			s_on = false; s_ai = s_car = s_other = IntPtr.Zero;
			for (int i = 0; i < 3; i++) { if (PitRoad.F(b, Globals[i]) == s_wrote[i]) AiMistakes.Put(b, Globals[i], s_stock[i]); s_wrote[i] = float.NaN; }
		}

		// the car that makes the move is still the same object in the engine's table
		private static bool Mine(IntPtr b) { return s_ai != IntPtr.Zero && Marshal.ReadIntPtr(b, AiMistakes.RVA_AI + s_num * 8) == s_ai && AiMistakes.IsAi(b, s_ai) && Marshal.ReadIntPtr(s_ai, Eng.Car) == s_car; }

		internal struct Racer { public IntPtr ai, car; public int num, pos; }

		// all cars that race now: the AI cars first (ais of them), then yours when it is out of the pits
		internal static List<Racer> Racers(IntPtr b, IntPtr h, out int ais)
		{
			IntPtr mine = Marshal.ReadIntPtr(h, 0x18), myCar = Marshal.ReadIntPtr(h, 0x48), info = Marshal.ReadIntPtr(h, 0x30);
			List<Racer> all = new List<Racer>();
			for (int i = 0; i < AiMistakes.MAX_AI; i++)
			{
				IntPtr ai = Marshal.ReadIntPtr(b, AiMistakes.RVA_AI + i * 8);
				if (ai == IntPtr.Zero || ai == mine || !AiMistakes.IsAi(b, ai) || Marshal.ReadInt32(ai, Eng.Num) != i) continue;
				IntPtr car = Marshal.ReadIntPtr(ai, Eng.Car);
				if (car == IntPtr.Zero || car == myCar || !AiMistakes.Runs(b, i, car)) continue;
				all.Add(new Racer { ai = ai, car = car, num = i, pos = Position(ai) });
			}
			ais = all.Count;
			if (myCar != IntPtr.Zero && Marshal.ReadByte(h, 0x58) == 0 && PitRoad.IsPitInfo(info))
				all.Add(new Racer { ai = IntPtr.Zero, car = myCar, num = Marshal.ReadInt32(h, 0x40), pos = Math.Max(0, Math.Min(60, Marshal.ReadInt32(info, 0x44))) });
			return all;
		}

		// 2026-12-25 tester.
		// The gap to the car one place ahead decides: up to STRIKE = follows it, and after a second there a move can come; up to CHASE seconds back = pushes to close up; farther = holds its place.
		private const float STRIKE = 11f, CHASE = 1.5f;
		private sealed class Hunter { public IntPtr ai, car, other; public int num, prey; public bool me; public float push; }
		private static readonly List<Hunter> s_hunt = new List<Hunter>();
		private static readonly float[] s_near = new float[AiMistakes.MAX_AI];       // seconds in striking distance of the car one place ahead
		private static readonly int[] s_prey = new int[AiMistakes.MAX_AI];
		private static int s_logLap = -1;

		// ten times a second
		private static void Gaps(IntPtr b, IntPtr h, float progress, int lap)
		{
			s_hunt.Clear();
			int ais; List<Racer> all = Racers(b, h, out ais);
			string front = "";
			for (int i = 0; i < ais; i++)
			{
				Racer a = all[i];
				int k = -1;
				for (int j = 0; j < all.Count && a.pos > 1; j++) if (j != i && all[j].pos == a.pos - 1) { k = j; break; }
				float gap = k < 0 ? 9999f : Distance(a.car, all[k].car), v = PitRoad.F(a.car, Eng.V);
				bool near = gap <= STRIKE + 0.6f;      // + the lane beside
				float ahead = 0f, lat = 0f;
				bool behind = near && AiMistakes.Offset(a.car, all[k].car, out ahead, out lat) && ahead > -2.5f;      // behind him or beside him
				if (!behind || s_prey[a.num] != all[k].num) s_near[a.num] = 0f; else s_near[a.num] += 0.1f;
				s_prey[a.num] = k < 0 ? -1 : all[k].num;
				bool chase = !near && v >= 22f && gap <= CHASE * v && gap < 130f;
				if (chase && (a.pos <= 10 || Desperation.Need(a.num) >= 0.3f) && H5Horsepower.Horsepower.Aggression > 0)
				{
					// up to 0.5 m/s more each second (some 60 hp; 0.2 until test28: at Iowa P2 fell back from 17 to 46 m in 6 laps with it) while it is on the throttle: a few metres a lap, less far back in the field and early on; fades out as it gets there
					float push = 0.5f * AiRacing.Stake(a.num, a.pos, progress) * progress * Math.Min(1f, (gap - STRIKE) / 7f + 0.1f);
					if (v > 75f) push *= 0.5f;
					s_hunt.Add(new Hunter { ai = a.ai, car = a.car, num = a.num, other = all[k].car, prey = all[k].num, me = all[k].ai == IntPtr.Zero, push = push });
				}
				for (int j = 0; j < all.Count; j++)
				{
					// an angry driver goes after his man when that one is ahead and within reach of a chase, whatever the place
					if (j == i || !AiAnger.Angry(a.num, all[j].num)) continue;
					float ahead2, lat2, far = Distance(a.car, all[j].car);
					bool you = all[j].ai == IntPtr.Zero;                                       // 1.5-test60: he comes after you from farther back (test59: four drivers at -100 for up to 29 laps, none got to the tester)
					if (!(far > STRIKE && far <= (you ? 4f : CHASE) * v && far < (you ? 300f : 130f) && v >= 22f) || !AiMistakes.Offset(a.car, all[j].car, out ahead2, out lat2) || !(ahead2 > 0f)) continue;
					if (s_hunt.Count > 0 && s_hunt[s_hunt.Count - 1].num == a.num) s_hunt.RemoveAt(s_hunt.Count - 1);      // one push per car
					s_hunt.Add(new Hunter { ai = a.ai, car = a.car, num = a.num, other = all[j].car, prey = all[j].num, me = all[j].ai == IntPtr.Zero, push = you ? (v > 75f ? 0.3f : 0.9f) : v > 75f ? 0.2f : 0.4f });      // test64, short track: with 0.4 two of them fell from 48 to 139 m back
					break;
				}
				if (k >= 0 && a.pos <= 5) front += (front == "" ? "" : ", ") + "P" + a.pos + " car " + a.num + " " + gap.ToString("0") + " m back (" + (gap < LENGTH ? "side by side" : near ? "striking distance" : chase ? "closing up" : "holds its place") + ")";
			}
			if (lap != s_logLap && front != "")
			{
				string after = ""; int y = all.FindIndex(r => r.ai == IntPtr.Zero);
				for (int i = 0; i < ais && y >= 0; i++)
					if (AiAnger.After(all[i].num)) after += (after == "" ? "" : ", ") + "car " + all[i].num + " P" + all[i].pos + " " + Distance(all[i].car, all[y].car).ToString("0") + " m " + (all[i].pos > all[y].pos ? "behind" : "ahead") + (s_hunt.Exists(q => q.me && q.num == all[i].num) ? " (coming)" : "");
				if (after != "") Say("lap " + lap + ", after you (P" + all[y].pos + "): " + after);
			}
			if (lap != s_logLap && front != "") { s_logLap = lap; Say("lap " + lap + ": " + front); }
		}

		private static float Distance(IntPtr a, IntPtr o)
		{
			float x = PitRoad.F(a, Eng.X) - PitRoad.F(o, Eng.X), y = PitRoad.F(a, Eng.Y) - PitRoad.F(o, Eng.Y), z = PitRoad.F(a, Eng.Z) - PitRoad.F(o, Eng.Z);
			float d = (float)Math.Sqrt(x * x + y * y + z * z);
			return d >= 0f ? d : 9999f;
		}

		// every step: the ones that close up. Only on the throttle and going straight on, so the corner speeds stay the game's own
		private static void Hunt(IntPtr b, IntPtr h)
		{
			foreach (Hunter t in s_hunt)
			{
				if (Marshal.ReadIntPtr(b, AiMistakes.RVA_AI + t.num * 8) != t.ai || !AiMistakes.Runs(b, t.num, t.car) || AiMistakes.Acting(t.car) || Busy(t.car) || AiDefend.Beside(t.num, t.car) || AiFriends.Active(t.num) || (t.me ? Marshal.ReadIntPtr(h, 0x48) != t.other || Marshal.ReadByte(h, 0x58) != 0 : !AiMistakes.Runs(b, t.prey, t.other))) continue;
				float v = PitRoad.F(t.car, Eng.V);
				if (!(PitRoad.F(t.ai, Eng.Gas) > 0.6f) || !(PitRoad.F(t.ai, Eng.Brake) < 0.05f) || !(v >= 22f && v < 110f) || !(v - PitRoad.F(t.other, Eng.V) < 2.5f)) continue;
				if (!(v * Math.Abs(PitRoad.F(t.car, Eng.Spin)) < 8f) || !(Math.Abs(AiMistakes.Slip(t.car)) < 0.08f)) continue;
				float add = t.push * STEP;
				for (int i = 0; i < 3; i++) AiMistakes.Put(t.car, Eng.VX + i * 4, PitRoad.F(t.car, Eng.VX + i * 4) + PitRoad.F(t.car, Eng.FX + i * 4) * add);
				Marshal.WriteInt32(t.car, AiMistakes.DIRTY, Marshal.ReadInt32(t.car, AiMistakes.DIRTY) | AiMistakes.DIRTY_VEL);
			}
		}

		private static void Pick(IntPtr b, IntPtr h, float progress)
		{
			int ais; List<Racer> all = Racers(b, h, out ais);

			int from = -1, to = -1; bool lean = false; float sum = 0f, dist = 99f; bool win = false;
			for (int i = 0; i < ais; i++)
			{
				Racer a = all[i];
				float v = PitRoad.F(a.car, Eng.V);
				if (!(v >= 22f && v < 150f) || !(Math.Abs(AiMistakes.Slip(a.car)) < 0.12f) || AiMistakes.Acting(a.car)) continue;
				int best = -1; float near = STRIKE; bool beside = false;
				for (int j = 0; j < all.Count; j++)
				{
					float ahead, lat;
					if (j == i || !AiMistakes.Offset(a.car, all[j].car, out ahead, out lat) || !(Math.Abs(PitRoad.F(a.car, Eng.Y) - PitRoad.F(all[j].car, Eng.Y)) < 2.2f)) continue;
					lat = Math.Abs(lat);
					bool his = a.pos > 1 && all[j].pos == a.pos - 1;                                    // the car he races for the place: also from the next lane, or door to door
					if (his && ahead > -2.5f && ahead <= LENGTH && lat > 2.15f && lat < 3.8f) { best = j; near = lat; beside = true; break; }
					if (!(ahead > LENGTH && ahead < STRIKE)) continue;
					if (his && lat < 3.4f) { best = j; near = ahead; break; }
					if (lat < 1.6f && ahead < near) { near = ahead; best = j; }
				}
				if (best < 0) continue;
				Racer o = all[best];
				float ov = PitRoad.F(o.car, Eng.V);
				if (!(ov >= 20f && v - ov > (beside ? -3f : -1.5f) && v - ov < 6f) || !(Math.Abs(AiMistakes.Slip(o.car)) < 0.12f) || AiMistakes.Acting(o.car)) continue;
				bool place = a.pos > 0 && o.pos == a.pos - 1;                                         // for the position
				if (place && s_near[a.num] < 1f) continue;                                            // first settles in behind it
				bool forWin = place && o.pos == 1 && progress >= 0.9f;
				if (s_wait > 0f && !(forWin && s_rnd.NextDouble() < 0.02)) continue;                  // the last laps for the win: tried about every 5 s, next to the usual ones
				float w = Stake(a.num, a.pos, progress) * (place ? 1f : 0.3f) * (forWin ? 3f : 1f) * (1f + 2f * AiAnger.Rage(a.num, o.num)) * Ties.Target(a.num, o.num);      // rather on somebody he cannot stand
				if (s_rnd.NextDouble() < (o.ai == IntPtr.Zero ? 0.9f * AiAnger.Friend(a.num) : 0f)) continue;      // a friend of yours mostly leaves you alone
				sum += w;
				if (s_rnd.NextDouble() * sum < w) { from = i; to = best; dist = near; lean = beside; win = forWin; }
			}
			if (s_wait <= 0f && from < 0 && ++s_none == 200) Say("a move is due, but no car was close enough for 20 s (" + ais + " AI cars race)");
			if (from < 0) return;
			s_none = 0; s_lean = lean;
			if (s_wait > 0f) s_extra++; else s_wait = -1f;
			Begin(b, all[from], all[to], s_lean, dist, 2.5f + (1.5f + 2.5f * (float)s_rnd.NextDouble()) * Stake(all[from].num, all[from].pos, progress) * (0.4f + 0.6f * progress), progress, win ? ", for the win" : "");      // 6-8 mph early, 9-15 mph for the win at the end
		}

		// a may start a move on o now: o is just ahead, or beside, at about the same speed, and both are settled
		internal static bool InReach(Racer a, Racer o, out bool beside, out float near)
		{
			beside = false; near = 0f;
			float v = PitRoad.F(a.car, Eng.V), ov = PitRoad.F(o.car, Eng.V), ahead, lat;
			if (!(v >= 22f && v < 150f && ov >= 20f) || !(Math.Abs(v - ov) < (o.ai == IntPtr.Zero && AiAnger.After(a.num) ? 7f : 4f)) || AiMistakes.Acting(a.car) || AiMistakes.Acting(o.car)) return false;
			if (!(Math.Abs(AiMistakes.Slip(a.car)) < 0.12f) || !(Math.Abs(AiMistakes.Slip(o.car)) < 0.12f) || !(Math.Abs(PitRoad.F(a.car, Eng.Y) - PitRoad.F(o.car, Eng.Y)) < 2.2f)) return false;
			if (!AiMistakes.Offset(a.car, o.car, out ahead, out lat)) return false;
			lat = Math.Abs(lat);
			if (ahead > STRIKE && v - ov < -1f) return false;                                 // you pull away: not from that far
			beside = Math.Abs(ahead) <= LENGTH && ahead > -2.5f && lat > 2.15f && lat < 3.8f;
			near = beside ? lat : ahead;
			return beside || (ahead > LENGTH && ahead < (o.ai == IntPtr.Zero && AiAnger.After(a.num) ? 18f : STRIKE) && lat < 3.4f);
		}

		internal static bool Attacks(IntPtr car, IntPtr on) { return s_ai != IntPtr.Zero && car == s_car && on == s_other; }
		// the move that runs now is this driver's revenge on that one
		internal static bool Payback(int driver, int on) { return s_ai != IntPtr.Zero && s_paid && s_num == driver && s_target == on; }

		// want = how much faster it may close in on the car ahead, m/s
		internal static void Begin(IntPtr b, Racer m, Racer t, bool lean, float dist, float want, float progress, string why, float rage = 0f, float dump = 0f)
		{
			AiDefend.Drop(b, m.num, null); AiFriends.Drop(b, m.num);
			s_ai = m.ai; s_car = m.car; s_num = m.num; s_pos = m.pos; s_other = t.car; s_target = t.num; s_hisPos = t.pos; s_me = t.ai == IntPtr.Zero;
			s_lean = lean; s_want = want; s_paid = why == " to pay it back";
			float speed = PitRoad.F(s_car, Eng.V);
			if (s_lean) s_want = 0.8f + 1.2f * (s_want - 2.5f) / 4f;                                       // sideways: 2-4 mph
			if (speed > 75f) s_want = Math.Min(s_want, s_lean ? 1.2f : 3f);                                             // at the fast tracks a tap is enough
			// 2026-12-26 tester: he comes in faster, stays on it after the first
			// contact (s_plow seconds) and does not give up so soon. Only when it is you he goes after; the faster the track, the less of it
			s_plow = s_shove = 0f; s_power = 0.13f; s_dump = dump > 0f;
			if (s_paid && s_me)
			{
				float miles = AiMistakes.Miles(), hard = AiAnger.Hard(s_num) * Fury[Math.Max(0, Math.Min(3, H5Horsepower.Horsepower.Retaliation))]; bool small = miles > 0f && miles <= 1.1f && speed < 75f;
				s_plow = (small ? 2.6f : speed < 75f ? 1.6f : 0.6f) * Math.Min(1.2f, hard);
				s_power = small ? 0.25f : speed < 75f ? 0.2f : 0.13f;                      // m/s more each step: 15 / 12 / 8 m/s in a second; with 8 the hit was hardly harder than before (simulated)
				s_want = s_lean ? Math.Min(speed > 75f ? 1.6f : 4f, (small ? 2.4f + 1.6f * rage : 1.8f + 1.2f * rage) * hard) : speed > 75f ? Math.Min(4.5f, 4f * hard) : Math.Min(small ? 11f : 9f, (small ? 6.5f + 4f * rage : 5f + 3f * rage) * hard);
			}
			else if (dump > 0f)                                                                // Desperation: on anybody, shorter than a payback on you
			{
				float miles = AiMistakes.Miles(); bool small = miles > 0f && miles <= 1.1f && speed < 75f;
				s_plow = small ? 1.4f : speed < 75f ? 1f : 0.4f; s_power = small ? 0.2f : speed < 75f ? 0.17f : 0.13f;
				s_want = s_lean ? (speed > 75f ? 1.5f : 2f + dump) : speed > 75f ? 4f : (small ? 5f : 4.5f) + 2f * dump;
			}
			s_old = Marshal.ReadInt32(s_ai, HATED); Marshal.WriteInt32(s_ai, HATED, s_target);
			s_on = true; s_t = s_end = s_hisSlip = s_mySlip = 0f; s_touch = -1f; s_hit = 0f; s_why = ""; s_gap = dist; s_closing = s_lean ? 0f : speed - PitRoad.F(s_other, Eng.V); s_hisV0 = s_hisMin = PitRoad.F(s_other, Eng.V);
			s_count++;
			Say("#" + s_count + " (" + (progress * 100f).ToString("0") + "% of the race): car " + s_num + " in P" + s_pos + (s_lean ? " leans on " : " does not lift for ") + Who() + " in P" + s_hisPos + why + ", at "
				+ (speed * 2.25f).ToString("0") + " mph, " + (s_want * 2.25f).ToString("0") + (s_lean ? " mph sideways at most" : " mph faster at most"));
		}

		private static readonly float[] Fury = { 0f, 0.75f, 1f, 1.2f };                      // by AI Retaliation: Low, Medium, High
		private static float s_endAhead, s_endLat;
		private static bool s_dump;
		private static float s_plow, s_shove, s_power = 0.13f;      // s_shove: s in contact while he pushes
		private static bool Turns() { return Math.Abs(PitRoad.F(s_car, Eng.Spin)) * PitRoad.F(s_car, Eng.V) > 4f; }
		 private static bool s_hitSide;                                                        // s he keeps pushing after the contact, 0 = lets go (every other move)
		private static string Who() { return s_me ? "you" : "car " + s_target; }

		private static void Release()
		{
			if (s_on && Marshal.ReadInt32(s_ai, HATED) == s_target) Marshal.WriteInt32(s_ai, HATED, s_old);
			if (s_on && s_paid) AiAnger.Settled(s_num, s_target, s_touch >= 0f && (!s_me || s_hit >= (s_power < 0.15f ? 1f : 2f) || s_hisSlip > 0.12f || s_shove >= 1.2f), s_touch >= 0f);      // a brush is no payback
			if (s_on && s_dump && s_touch >= 0f) Desperation.Dumped(s_num);
			s_on = false; s_end = s_t;
		}

		private static void Follow(IntPtr b, IntPtr h, bool green)
		{
			// the attacker is gone (race built again): nothing to give back
			if (!Mine(b)) { s_ai = s_car = s_other = IntPtr.Zero; s_on = false; return; }
			bool there = s_me ? Marshal.ReadIntPtr(h, 0x48) == s_other && Marshal.ReadByte(h, 0x58) == 0 : AiMistakes.Runs(b, s_target, s_other);
			s_t += STEP;
			float ahead = 99f, lat = 0f, v = PitRoad.F(s_car, Eng.V);
			if (there && AiMistakes.Offset(s_car, s_other, out ahead, out lat))
			{
				float ov = PitRoad.F(s_other, Eng.V), slip = Math.Abs(AiMistakes.Slip(s_other));
				s_hisSlip = Math.Max(s_hisSlip, slip); s_hisMin = Math.Min(s_hisMin, ov);
				s_mySlip = Math.Max(s_mySlip, Math.Abs(AiMistakes.Slip(s_car)));
				if (s_on && s_lean) { if (Math.Abs(ahead) <= LENGTH) s_gap = Math.Min(s_gap, Math.Abs(lat)); }
				else if (s_on && Math.Abs(lat) < 2f && ahead > 0f) s_gap = Math.Min(s_gap, ahead);
				if (s_on && s_touch < 0f && s_gap < (s_lean ? 2.05f : LENGTH)) { s_touch = s_t; s_hit = s_closing; s_hitSide = s_lean; }
				s_closing = s_lean ? Sideways(lat) : v - ov;                                              // of the step before: the contact itself changes it
				if (s_on && s_plow > 0f && !s_lean && ahead < 2f && ahead > -2.5f && Math.Abs(lat) > 1.7f && Math.Abs(lat) < 3.8f)      // his nose got beside you: now with the door
				{ s_lean = true; s_want = Math.Min(v > 75f ? 1.6f : 4f, 2f + 0.2f * s_want); s_gap = Math.Min(s_gap, Math.Abs(lat)); s_closing = Sideways(lat); }
				bool rage = s_plow > 0f;
				if (s_on && rage && s_touch >= 0f && (s_lean ? Math.Abs(ahead) < LENGTH && Math.Abs(lat) < 2.1f : ahead < LENGTH + 0.2f && Math.Abs(lat) < 2f)) s_shove += STEP;
				if (s_on && rage && s_lean && s_touch >= 0f && Math.Abs(ahead) < LENGTH && Math.Abs(lat) < 2.3f && s_closing > s_hit) { s_hit = s_closing; s_hitSide = true; }      // the hardest one, not the first brush
				if (s_on && rage && s_touch >= 0f) AiAnger.Shoved(s_target, s_num);
				if (s_on)
				{
					// let go: time is up, the contact was made, he is beside or past or away, or he is in trouble (nobody aims at a spinning car)
					s_why = s_paid && H5Horsepower.Horsepower.Retaliation <= 0 ? "retaliation is off" : !green ? "caution" : !AiMistakes.Runs(b, s_num, s_car) ? "pits" : s_touch >= 0f && s_t > s_touch + Math.Max(0.6f, s_plow) ? "contact made" : s_touch < 0f && s_t > (rage ? 9f : LONG) ? "time is up" : s_lean ? (Math.Abs(ahead) > 5.6f ? "clear of him" : Math.Abs(lat) > 4.5f ? "another lane" : slip > (rage ? 0.35f : 0.25f) || s_mySlip > (rage ? 0.3f : 0.2f) ? "one of them slides" : "") : ahead < 2f ? "beside him" : ahead > (rage ? 28f : 18f) ? "he got away"
						: Math.Abs(lat) > (rage && ahead > 7f && Turns() ? 4f + 0.3f * ahead : 4f) ? "another lane" : slip > (rage ? 0.35f : 0.25f) ? "he slides" : v - ov > (rage ? 16f : 10f) || ov < 18f ? "he is slow" : s_mySlip > (rage ? 0.27f : 0.2f) ? "slides himself" : "";
					s_endAhead = ahead; s_endLat = lat;
					if (s_why != "") Release();
					else if ((s_touch < 0f || rage) && v > 18f) { if (s_lean) { if (rage) Beside(ahead, v - ov, ov); Lean(lat); } else Push(v - ov, lat, ahead); }
				}
			}
			else if (s_on) { s_why = "he is gone"; Release(); }
			if (green && there && (s_on || s_t < s_end + WATCH)) return;
			int now = AiMistakes.Runs(b, s_num, s_car) ? Position(s_ai) : 0;
			float hisDeg = s_hisSlip * 57.3f, myDeg = s_mySlip * 57.3f;
			Say("#" + s_count + ": car " + s_num + (s_touch >= 0f ? " hit " : " did not reach ") + Who() + (s_touch >= 0f ? " after " + s_touch.ToString("0.0") + " s, " + (s_hit * 2.25f).ToString("0") + (s_hitSide ? " mph sideways" : " mph faster") + (s_plow > 0f ? ", kept pushing " + Math.Max(0f, s_end - s_touch).ToString("0.0") + " s" : "") : " (closest " + s_gap.ToString("0.0") + " m, at the end " + s_endAhead.ToString("0.0") + " m ahead, " + s_endLat.ToString("0.0") + " m beside)") + ", let go after " + s_end.ToString("0.0") + " s: " + s_why
				+ "; " + Who() + (hisDeg > 60f ? " spun" : s_hisMin < 10f ? " stopped or crashed" : hisDeg > 12f ? " slid and saved it" : " kept going") + " (sideways up to " + hisDeg.ToString("0") + " degrees, " + (s_hisV0 * 2.25f).ToString("0") + " -> "
				+ (s_hisMin * 2.25f).ToString("0") + " mph), car " + s_num + (myDeg > 60f ? " spun too" : " sideways up to " + myDeg.ToString("0") + " degrees") + ", P" + s_pos + " -> P" + now + (green ? "" : ", caution or end of race"));
			s_ai = s_car = s_other = IntPtr.Zero; s_on = false;
		}

		// more speed along the nose until it closes in as fast as drawn (at most 8 m/s more each second), and a drift of up to 1.6 m/s into the line of the car ahead
		private static void Push(float closing, float lat, float lead)
		{
			// test65: three of four tries from behind ran out of time 8 to 12 m back, because he only sped up when straight behind you. After you he comes in the next lane too,
			// slower the closer he gets, and once his nose is beside you he leans on you
			bool lane = Math.Abs(lat) < (s_plow > 0f && lead > 7f && Turns() ? 2.2f + 0.2f * lead : 2.2f), next = !lane && s_plow > 0f && lead > 0f;
			float add = lane || next ? Math.Max(0f, Math.Min(s_power, (next ? Math.Min(s_want, 1f + 0.3f * lead) : s_want) - closing)) : 0f;
			float fx = PitRoad.F(s_car, Eng.FX), fz = PitRoad.F(s_car, Eng.FZ), l = (float)Math.Sqrt(fx * fx + fz * fz);
			if (!(l > 0.5f)) return;
			float side = Math.Sign(lat), nx = side * fz / l, nz = -side * fx / l;
			float drift = (PitRoad.F(s_car, Eng.VX) - PitRoad.F(s_other, Eng.VX)) * nx + (PitRoad.F(s_car, Eng.VZ) - PitRoad.F(s_other, Eng.VZ)) * nz;
			float over = Math.Abs(lat) > 0.6f ? Math.Max(0f, Math.Min(0.05f, Math.Min(1.6f, Math.Abs(lat) - 0.5f) - drift)) : 0f;
			if (!(add > 0f)) add = 0f;
			if (s_plow > 0f && Math.Abs(PitRoad.F(s_car, Eng.Spin)) * PitRoad.F(s_car, Eng.V) > 9f) add *= 0.6f;      // in a corner: hard, but not straight into the wall
			if (!(over > 0f)) over = 0f;
			if (add + over <= 0f) return;
			for (int i = 0; i < 3; i++) AiMistakes.Put(s_car, Eng.VX + i * 4, PitRoad.F(s_car, Eng.VX + i * 4) + PitRoad.F(s_car, Eng.FX + i * 4) * add + (i == 0 ? nx * over : i == 2 ? nz * over : 0f));
			Marshal.WriteInt32(s_car, AiMistakes.DIRTY, Marshal.ReadInt32(s_car, AiMistakes.DIRTY) | AiMistakes.DIRTY_VEL);
		}

		// how fast it moves sideways towards the other car, m/s
		private static float Sideways(float lat)
		{
			float fx = PitRoad.F(s_car, Eng.FX), fz = PitRoad.F(s_car, Eng.FZ), l = (float)Math.Sqrt(fx * fx + fz * fz);
			return l > 0.5f ? Math.Sign(lat) * ((PitRoad.F(s_car, Eng.VX) - PitRoad.F(s_other, Eng.VX)) * fz - (PitRoad.F(s_car, Eng.VZ) - PitRoad.F(s_other, Eng.VZ)) * fx) / l : 0f;
		}

		// test65: two leans were over after half a second because one of them drove clear of the other: he stays beside you, up to 6 m/s faster or slower in a second
		private static void Beside(float ahead, float closing, float his)
		{
			float most = 0.4f * s_power, add = Math.Max(-most, Math.Min(most, Math.Max(-3f, Math.Min(3f, 0.8f * ahead)) - closing));
			if (float.IsNaN(add) || (add < 0f && his < 20f)) return;                          // you brake hard or crash: he does not stop in traffic for that
			for (int i = 0; i < 3; i++) AiMistakes.Put(s_car, Eng.VX + i * 4, PitRoad.F(s_car, Eng.VX + i * 4) + PitRoad.F(s_car, Eng.FX + i * 4) * add);
			Marshal.WriteInt32(s_car, AiMistakes.DIRTY, Marshal.ReadInt32(s_car, AiMistakes.DIRTY) | AiMistakes.DIRTY_VEL);
		}

		// door to door: moves over until they touch
		private static void Lean(float lat)
		{
			float fx = PitRoad.F(s_car, Eng.FX), fz = PitRoad.F(s_car, Eng.FZ), l = (float)Math.Sqrt(fx * fx + fz * fz), side = Math.Sign(lat);
			// a payback on you: harder on the short tracks (test63 at 71 mph: 4 mph at the contact, 2.8 s of push, and the tester only lost 8 mph)
			float most = s_plow <= 0f ? 0.12f : s_power > 0.22f ? 0.26f : s_power > 0.15f ? 0.2f : 0.12f, soon = s_plow > 0f ? 0.25f : 0.5f;
			if (s_plow > 0f && Math.Abs(lat) < 1.2f) return;                                    // not door to door any more
			if (s_plow > 0f && Math.Abs(PitRoad.F(s_car, Eng.Spin)) * PitRoad.F(s_car, Eng.V) > 9f) most *= s_power > 0.22f ? 1.15f : 0.85f;      // in a corner: slow on a short track, and the tires work against it (test64 with 0.13: 2 and 0 mph sideways, nothing came of it)
			float push = Math.Min(most, s_want * Math.Min(1f, s_t / soon) - Sideways(lat));
			if (!(l > 0.5f) || !(push > 0f)) return;
			AiMistakes.Put(s_car, Eng.VX, PitRoad.F(s_car, Eng.VX) + side * fz / l * push); AiMistakes.Put(s_car, Eng.VZ, PitRoad.F(s_car, Eng.VZ) - side * fx / l * push);
			Marshal.WriteInt32(s_car, AiMistakes.DIRTY, Marshal.ReadInt32(s_car, AiMistakes.DIRTY) | AiMistakes.DIRTY_VEL);
		}

		private static void Say(string what) { Entrypoint.Log("AI racing: " + what); }
	}
}
