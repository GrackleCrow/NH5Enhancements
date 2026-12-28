// NH5 Enhancements - Tire Failures (2026-12-25, tester).
//
// How it works (physimpl.dll, read from its code): the engine has flat tires, the game just never gets there: a tire only goes at 0.1% rubber. Every wheel (car +0x378 + 0x350 x LF RF LR RR)
// has a mark at +0xc1 = blown. The full tire model then leaves it 20% of its grip and lowers that corner by 7.6 cm, the AI's simple model takes the grip away over a few seconds, the
// body around it is damaged, and new tires in the pits clear the mark. The game's own AI incidents use the same function and then send the car to the pits.
// So this part only draws WHEN and WHICH tire:
//   chance per second and tire = (failures per race / race time / tires in the field) x wear x heat x damage at that corner, plus what a hit to that corner left behind (fades, half in 40 s)
// Heat and wear are the engine's own values (PhysDLL.LMPhysicsGetCarComponentStatus, any car); the AI cars have no tire temperatures, so heat counts for your car only.
// Offline, one player, green flag only. The setting is in horsepower.txt (tire_failures), the log lines are in pit_road.log.
using System;
using MGI.CarManager;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using HarmonyLib;
using UnityEngine;

namespace H5PitRoad
{
	public static class TireFailures
	{
		public static readonly string[] Labels = { "Off", "Rare", "Some", "Often" }, Keys = { "off", "rare", "some", "often" };
		private static readonly float[] PerRace = { 0f, 1f, 3f, 7f }, Hits = { 0f, 0.4f, 1f, 2f };      // expected in a race, whole field, all tires half worn / how much a hit counts
		private static readonly int[] Most = { 0, 3, 8, 16 };                                              // AI cars, per race
		private static readonly string[] Names = { "left front", "right front", "left rear", "right rear" };

		private const int WHEEL = 0x378, WSIZE = 0x350, W_INDEX = 0x88, W_NUM = 0x8c, W_CAR = 0x90, W_BLOWN = 0xc1, W_WEAR = 0x344;
		private const int RVA_BLOW = 0x48560, RVA_REPAIR = 0x48580, RVA_INCIDENT = 0x11380, RVA_TELL = 0x44700;
		private const int FADE_TIMER = 0x16c8, N = 64;
		private const float WALL = 0.10f, CAR = 0.03f, FULL = 8000f, TOUCH = 1200f, HALF = 40f, SLOW = 25f;      // chance a full hit leaves / impulse (N s) of a full hit

		[UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void WheelFn(IntPtr wheel);
		[UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void TellFn(int what, int wheel, int car);
		[UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void YellowFn(IntPtr reporter, int tick, int steps);
		private static WheelFn s_blow, s_repair;
		// 2026-12-26 tester: some of them do, by the engine's own request. s_debris = seconds until it is made, s_debrisCar = whose tire
		private const int RVA_FLAGS = 0xa36cc, YELLOW_STEPS = 0x12b, F_ALL = 2, F_STRICT = 3;      // the race's flag setting: 0 none, 1 black only, 2 all, 3 all with strict yellows, 4 manual
		private static float s_debris; private static int s_debrisCar = -1;
		private static TellFn s_tell;
		private static IntPtr s_base;

		private struct Hit { public int car; public float f; public bool wall; public Vector3 at; }
		private static readonly List<Hit> s_new = new List<Hit>();
		private static readonly System.Random s_rnd = new System.Random();
		private static readonly float[,] s_rub = new float[N, 4], s_wear = new float[N, 4];
		private static readonly float[] s_lastHit = new float[N], s_on = new float[N];      // s_on = seconds an AI car runs on a flat
		private static readonly bool[] s_flat = new bool[N], s_pits = new bool[N];
		private static bool s_hooked, s_green, s_off, s_left;
		private static int s_steps, s_errors, s_bad, s_lap = -1, s_cautions, s_done, s_said, s_hitSaid;
		private static float s_now, s_pause;

		// a new race: everything is forgotten. A caution is not a new race (the laps go on)
		private static void New(int level, float raceTime)
		{
			Array.Clear(s_rub, 0, s_rub.Length); Array.Clear(s_flat, 0, N); Array.Clear(s_pits, 0, N); Array.Clear(s_on, 0, N); for (int i = 0; i < N; i++) for (int k = 0; k < 4; k++) s_wear[i, k] = 1f;
			for (int i = 0; i < N; i++) s_lastHit[i] = -99f;
			s_new.Clear(); s_now = s_pause = 0f; s_done = s_hitSaid = 0; s_debrisCar = -1; s_said = -1;
			Say("on (" + Labels[level] + "): about " + PerRace[level].ToString("0") + " in this race of about " + (raceTime / 60f).ToString("0") + " minutes, more after hits; at most " + Most[level] + " AI cars");
		}

		// not in a race now, or the game builds it again after a caution (that is not a new race)
		internal static void Idle() { s_green = false; s_left = true; s_debrisCar = -1; s_new.Clear(); }

		// every physics step of an offline race. lap = -1: not known yet (just after a caution). green = the flag is green for some seconds; me = the only player's hybrid driver
		internal static void Step(IntPtr b, IntPtr h, bool green, float raceTime, int lap, int cautions)
		{
			int level = H5Horsepower.Horsepower.TireFailures;
			if (level <= 0 || s_errors > 3 || s_off || lap < 0) { Idle(); return; }
			s_green = green;
			try
			{
				if (!s_hooked) Hook();
				if (s_base != b && !Find(b)) return;
				if (s_lap < 0 || lap < s_lap || cautions < s_cautions || (s_left && lap == 0 && cautions == 0)) New(level, raceTime);
				s_left = false; TirePop.Ready();
				s_lap = lap; s_cautions = cautions;
				if (++s_flapSteps % 6 == 0)
				{
					IntPtr my = Marshal.ReadIntPtr(h, 0x48); bool flat = false;
					for (int k = 0; k < 4 && my != IntPtr.Zero; k++) flat |= Marshal.ReadByte(my, WHEEL + k * WSIZE + W_BLOWN) != 0;
					TirePop.Flap(flat, flat ? PitRoad.F(my, 0x1420) : 0f);
				}
				if (!green) { s_debrisCar = -1; s_new.Clear(); if (++s_steps % 60 == 0) Look(b, h, level, raceTime, false); return; }
				s_now += 1f / 60f;
				if (++s_steps % 60 != 0) return;
				Look(b, h, level, raceTime, true);
			}
			catch (Exception ex) { s_errors++; Say("step failed" + (s_errors > 3 ? " (part is off now)" : "") + ": " + ex); }
		}

		private static IntPtr s_my; private static int s_flapSteps;
		// metres from your car, a car length at least
		private static float Far(IntPtr car)
		{
			if (s_my == IntPtr.Zero) return 999f;
			float x = PitRoad.F(car, 0xac) - PitRoad.F(s_my, 0xac), y = PitRoad.F(car, 0xb0) - PitRoad.F(s_my, 0xb0), z = PitRoad.F(car, 0xb4) - PitRoad.F(s_my, 0xb4);
			return Math.Max(4f, (float)Math.Sqrt(x * x + y * y + z * z));
		}

		private static void Look(IntPtr b, IntPtr h, int level, float raceTime, bool green)
		{
			IntPtr mine = Marshal.ReadIntPtr(h, 0x18), myCar = Marshal.ReadIntPtr(h, 0x48); s_my = myCar;
			List<IntPtr> cars = new List<IntPtr>(), ais = new List<IntPtr>();
			for (int i = 0; i < AiMistakes.MAX_AI; i++)
			{
				IntPtr ai = Marshal.ReadIntPtr(b, AiMistakes.RVA_AI + i * 8);
				if (ai == IntPtr.Zero || ai == mine || !AiMistakes.IsAi(b, ai)) continue;
				IntPtr car = Marshal.ReadIntPtr(ai, 0xf20);
				if (car == IntPtr.Zero || car == myCar) continue;
				cars.Add(car); ais.Add(ai);
			}
			int others = cars.Count;
			if (myCar != IntPtr.Zero) { cars.Add(myCar); ais.Add(IntPtr.Zero); }
			foreach (Hit q in s_new) for (int i = 0; i < cars.Count; i++) if (Number(cars[i]) == q.car) { Took(q, ais[i] == IntPtr.Zero, level); break; }
			s_new.Clear();
			if (s_debrisCar >= 0 && green && (s_debris -= 1f) <= 0f)
			{
				IntPtr dirty = IntPtr.Zero;
				if (!LastLap.NoCaution) foreach (IntPtr c in cars) if (Number(c) == s_debrisCar) dirty = c;
				if (dirty != IntPtr.Zero) Yellow(b, dirty); else s_debrisCar = -1;
			}
			if (s_pause > 0f) s_pause -= 1f;
			float tires = Math.Max(1, cars.Count) * 4f, each = PerRace[level] / Math.Max(120f, raceTime) / tires, fade = (float)Math.Pow(0.5, 1.0 / HALF);
			int first = s_rnd.Next(Math.Max(1, cars.Count));
			for (int n = 0; n < cars.Count; n++)
			{
				int i = (first + n) % cars.Count, num = Number(cars[i]);
				if (num < 0) continue;
				IntPtr car = cars[i], ai = ais[i];
				bool me = ai == IntPtr.Zero, blown = false, inPits = me ? Marshal.ReadByte(h, 0x58) != 0 : (uint)Marshal.ReadInt32(ai, 0xc34) >= 2;
				for (int k = 0; k < 4; k++) blown |= Marshal.ReadByte(car, WHEEL + k * WSIZE + W_BLOWN) != 0;
				if (blown && !me)
				{
					if (inPits) { if (!s_pits[num]) Say("car " + num + " brings the flat to the pits"); s_pits[num] = true; }
					else if (s_pits[num])      // stopped and left the bad tire on: he would crawl to the end
					{
						for (int k = 0; k < 4; k++) if (Marshal.ReadByte(car, WHEEL + k * WSIZE + W_BLOWN) != 0) s_repair(At(car, WHEEL + k * WSIZE));
						blown = false; Say("car " + num + " left the pits on the flat: changed for him");
					}
				}
				if (s_flat[num] && !blown) { s_flat[num] = false; Say((me ? "you have" : "car " + num + " has") + " new tires"); }
				if (!blown) { s_pits[num] = false; s_on[num] = 0f; }
				// New Hampshire 2026-12-26: a car ran more than 3 minutes on a flat, through a caution. The wish to pit is gone when the game builds the race again: tell him again
				if (blown && !me && !inPits && green && ++s_on[num] >= 25f)
				{
					s_on[num] = 0f;
					WantsPit(b, ai, car);
					Say("car " + num + " in P" + AiRacing.Position(ai) + " is still out on a flat at " + (PitRoad.F(car, 0x1420) * 2.25f).ToString("0") + " mph: told to pit (" + Marshal.ReadInt32(ai, 0xec0) + "/" + Marshal.ReadInt32(ai, 0xc48) + "/" + Marshal.ReadInt32(ai, 0xc68) + ")");
				}
				if (blown && !s_flat[num]) { s_flat[num] = true; TirePop.Play(me ? 0f : Far(car)); Say((me ? "your tire" : "a tire of car " + num + " in P" + AiRacing.Position(ai)) + " went flat, not from here: worn out or one of the game's own AI failures"); }
				PhysType.LCarComponentStatus st;
				PhysDLL.LMPhysicsGetCarComponentStatus(out st, num);
				if (st.tire_status == null || st.damage_amount == null || st.tire_status.Length < 4 || st.damage_amount.Length < 10) continue;
				bool roll = green && s_pause <= 0f && PitRoad.F(car, 0x1420) > SLOW, may = roll && !blown && !inPits && (me || s_done < Most[level]);
				string line = me && s_said != s_lap / 5 ? "" : null;
				for (int k = 0; k < 4; k++)
				{
					float wear = Clamp(st.tire_status[k].wear), hot = Heat(st.tire_status[k]);
					if (wear > s_wear[num, k] + 0.05f) s_rub[num, k] = 0f;      // a new tire
					s_wear[num, k] = wear;
					float hurt = 0.5f * (Clamp(st.damage_amount[k < 2 ? 6 : 7]) + Clamp(st.damage_amount[k % 2 == 0 ? 8 : 9]));
					float fw = WearFactor(wear), fh = HeatFactor(hot), fd = 1f + 4f * hurt, rub = s_rub[num, k] * (1f - fade);
					float p = each * fw * fh * fd + rub;
					if (roll) s_rub[num, k] *= fade;      // fades only while it counts
					if (line != null) line += (k == 0 ? "" : ", ") + Names[k] + " " + (wear * 100f).ToString("0") + "% / " + hot.ToString("0") + " F / damage " + (hurt * 100f).ToString("0") + "% = x" + (fw * fh * fd).ToString("0.0") + (s_rub[num, k] > 0.003f ? " + hit " + (s_rub[num, k] * 100f).ToString("0.0") + "%" : "");
					if (!may || !(s_rnd.NextDouble() < p)) continue;
					may = false;
					Blow(b, car, ai, num, k, Math.Min(20f, 0.2f * Math.Max(120f, raceTime) / PerRace[level]), "wear left " + (wear * 100f).ToString("0") + "% x" + fw.ToString("0.0") + (me ? ", " + hot.ToString("0") + " F x" + fh.ToString("0.0") : "") + ", damage x" + fd.ToString("0.0") + ", hits " + (100f * rub / p).ToString("0") + "% of the cause");
				}
				if (line != null) { s_said = s_lap / 5; Say("your tires on lap " + s_lap + ": " + line); }
			}
		}

		// 0.4 new, 1.2 at 50% left, 3.5 at 20%, 6.4 gone: about 1 on average over a race with pit stops
		private static float WearFactor(float left) { float u = 1f - left; return 0.4f + 6f * u * u * u; }
		// 1 up to 260 F, 1.4 at 280 F, 5 at 320 F. New Hampshire 2026-12-26: a right front runs at 258-280 F there, that is not too hot yet
		private static float HeatFactor(float f) { if (!(f > 260f)) return 1f; float x = (f - 260f) / 30f; return Math.Min(10f, 1f + x * x); }
		private static float Heat(PhysType.LTireStatus t) { float f = Math.Max(t.inner_temp, Math.Max(t.middle_temp, t.outer_temp)); return f > 0f && f < 1000f ? f : 0f; }

		// the driver wants to pit: what the engine's own AI failure (0x11380) does after the tire is gone, step by step. 2026-12-26: until 1.5-test45 that function was called itself, but it also
		// asks race control for a caution 299 steps later (reporter +0x38, 0x12b) with some race settings: every AI failure brought a yellow after exactly 5 s
		private static void WantsPit(IntPtr b, IntPtr ai, IntPtr car)
		{
			Marshal.WriteInt32(ai, 0xb44, Marshal.ReadInt32(ai, 0xed8));
			Plan(b, ai, car);
		}
		internal static void Plan(IntPtr b, IntPtr ai, IntPtr car)
		{
			if (AiDnf.IsOut(Number(car))) return;                                                // his race is over
			IntPtr state = Marshal.ReadIntPtr(ai, 0xf08);
			bool races = Marshal.ReadInt32(car, 0x158) == 0x50 ? state != IntPtr.Zero && Marshal.ReadByte(state, 0x3c) != 0 : Marshal.ReadByte(ai, 0xf5f) == 0;
			if (!races) return;
			int plan = Marshal.ReadInt32(ai, 0xc68);
			if (Marshal.ReadByte(b, 0xa13e5) != 0 || (Marshal.ReadByte(ai, 0xc4c) != 0 && plan != 0)) { Marshal.WriteInt32(ai, 0xc48, plan); return; }
			if (plan != 0) return;
			Marshal.WriteInt32(ai, 0xc48, 0);
			if (Marshal.ReadInt32(ai, 0xec0) == 0) Marshal.WriteInt32(ai, 0xec0, 1);
		}

		// rubber on the track? Half of the failures with strict yellows, a third with all flags, half as likely below 80 mph
		private static void Debris(IntPtr b, int num, float mph)
		{
			int flags = Marshal.ReadInt32(b, RVA_FLAGS);
			float chance = (flags == F_STRICT ? 0.5f : flags == F_ALL ? 0.35f : 0f) * (mph < 80f ? 0.5f : 1f);
			bool yes = s_debrisCar < 0 && !LastLap.NoCaution && s_rnd.NextDouble() < chance;
			if (yes) { s_debrisCar = num; s_debris = 6f * (float)s_rnd.NextDouble(); }
			Say((yes ? "debris on the track: caution in about " + (s_debris + 5f).ToString("0") + " s" : "no debris caution") + " (chance " + (chance * 100f).ToString("0") + "%, flags " + flags + ")");
		}

		// the same request as the engine's own AI failure makes (0x180011559): the car's reporter, slot +0x38, this step, 299 steps
		// for a retired car that stands on the track (AiDnf). false = this race has no cautions, or not now
		internal static bool Stranded(IntPtr b, IntPtr car)
		{
			int flags = Marshal.ReadInt32(b, RVA_FLAGS); if (LastLap.NoCaution || (flags != F_ALL && flags != F_STRICT)) return false;
			return Yellow(b, car, "stranded car");
		}
		private static bool Yellow(IntPtr b, IntPtr car, string what = "debris")
		{
			s_debrisCar = -1;
			IntPtr r = Marshal.ReadIntPtr(car, 0x150), vt = r == IntPtr.Zero ? IntPtr.Zero : Marshal.ReadIntPtr(r);
			long at = vt.ToInt64() - b.ToInt64();
			if (at < 0x80000 || at > 0x9d000) { Say(what + ": no race control for this car, no caution"); return false; }
			IntPtr fn = Marshal.ReadIntPtr(vt, 0x38); at = fn.ToInt64() - b.ToInt64();
			if (at < 0x1000 || at >= 0x80000) { Say(what + ": caution request not as expected, no caution"); return false; }
			((YellowFn)Marshal.GetDelegateForFunctionPointer(fn, typeof(YellowFn)))(r, PitRoad.Tick(), YELLOW_STEPS);
			Say(what + ": caution asked for"); CautionReplay.Cause(Number(car)); return true;
		}

		private static void Blow(IntPtr b, IntPtr car, IntPtr ai, int num, int k, float pause, string why)
		{
			bool me = ai == IntPtr.Zero;
			float mph = PitRoad.F(car, 0x1420) * 2.25f;
			s_blow(At(car, WHEEL + k * WSIZE));
			TirePop.Play(me ? 0f : Far(car)); CautionReplay.Blown(num);
			s_flat[num] = true; s_pits[num] = false; s_pause = pause; s_rub[num, k] = 0f;
			// 2026-12-26 tester: spotter and 0% in the menu came, the warning on the screen did not: that one (VSDamageIndicators) only looks at the rubber that is left.
			// So the rubber goes too, to where the engine lets a tire go by itself (0.001 or less); new tires bring it back
			if (me) AiMistakes.Put(car, WHEEL + k * WSIZE + W_WEAR, 0.0005f);
			if (me) s_tell(1, k, num);      // the engine's own message and spotter call, as for a tire at 0% (tester: no extra sign)
			else
			{
				s_done++;
				AiMistakes.Put(car, FADE_TIMER, 0f);
				WantsPit(b, ai, car);
			}
			Say("lap " + s_lap + ": " + (me ? "YOUR " : "car " + num + " in P" + AiRacing.Position(ai) + ", ") + Names[k] + " tire goes at " + mph.ToString("0") + " mph (" + why + ")" + (me ? "" : ", AI failure " + s_done));
			Debris(b, num, mph);
		}

		// a hit makes the tire at that corner likelier to go for the next minute or two
		private static void Took(Hit q, bool me, int level)
		{
			float ahead = q.at.x, lat = q.at.y, share = Clamp((q.f - TOUCH) / FULL);      // metres from the middle of the car, taken at the contact
			bool known = Math.Abs(ahead) < 4f && Math.Abs(lat) < 2f;
			int front = known && Math.Abs(ahead) > 0.3f ? (ahead > 0f ? 0 : 2) : 2 * s_rnd.Next(2), side = known && Math.Abs(lat) > 0.3f ? (lat > 0f ? 1 : 0) : s_rnd.Next(2), k = front + side, num = q.car;
			s_rub[num, k] = Math.Min(0.35f, s_rub[num, k] + (q.wall ? WALL : CAR) * share * Hits[level]);
			if (me && s_hitSaid < 60 && share > 0.02f) { s_hitSaid++; Say("you hit " + (q.wall ? "the wall" : "a car") + " with the " + Names[k] + (known ? "" : " (corner not known)") + ", " + (q.f / 1000f).ToString("0.0") + " kN s: " + (s_rub[num, k] * 100f).ToString("0.0") + "% that this tire goes from it"); }
		}

		private static void Hook()
		{
			s_hooked = true;
			System.Reflection.MethodInfo m = AccessTools.Method(typeof(CarCollisionNotifier), "OnCollisionEnter");
			if (m == null) { Say("contact reports not found: hits do not count"); return; }
			new Harmony("h5.tirefailures").Patch(m, null, new HarmonyMethod(typeof(TireFailures), "AfterContact"));
		}

		// Unity's contact report of every car, main thread
		private static void AfterContact(CarCollisionNotifier __instance, Collision __0)
		{
			if (!s_green || s_bad > 3) return;
			try
			{
				float f = __0.impulse.magnitude;
				if (!(f > TOUCH)) return;
				int i = __instance.GetCarIndex();
				if (i < 0 || i >= N) return;
				int same = -1;
				if (s_now - s_lastHit[i] < 1f)      // the same knock: only the hardest report of it counts
				{
					for (int n = 0; n < s_new.Count; n++) if (s_new[n].car == i) same = n;
					if (same < 0 || s_new[same].f >= f) return;
				}
				ContactPoint[] p = __0.contacts;
				if (p == null || p.Length == 0) return;
				GameObject go = __0.gameObject;
				bool wall = go == null || go.GetComponent<CarCollisionNotifier>() == null;
				if (wall && Math.Abs(p[0].normal.y) > 0.7f) return;      // the ground
				s_lastHit[i] = s_now;
				Transform t = __instance.transform;
				Vector3 d = p[0].point - t.position;
				if (same >= 0) s_new.RemoveAt(same);
				s_new.Add(new Hit { car = i, f = f, wall = wall, at = new Vector3(Vector3.Dot(d, t.forward), Vector3.Dot(d, t.right), 0f) });
			}
			catch (Exception ex) { s_bad++; Say("contact report failed: " + ex.Message); }
		}

		// the car's number, -1 = not laid out as this part knows it
		internal static int Number(IntPtr car)
		{
			for (int k = 0; k < 4; k++) { int w = WHEEL + k * WSIZE; if (Marshal.ReadIntPtr(car, w + W_CAR) != car || Marshal.ReadInt32(car, w + W_INDEX) != k) return -1; }
			int n = Marshal.ReadInt32(car, WHEEL + W_NUM);
			return n >= 0 && n < N ? n : -1;
		}

		private static bool Find(IntPtr b)
		{
			if (!Is(b, RVA_BLOW, "8b9188000000c681c100000001") || !Is(b, RVA_REPAIR, "c681c100000000e9") || !Is(b, RVA_INCIDENT, "48895c240848896c2410") || !Is(b, RVA_TELL, "48895c240848896c2410"))
			{ s_off = true; Say("this physimpl.dll is not the one this part knows: off"); return false; }
			s_blow = (WheelFn)Marshal.GetDelegateForFunctionPointer(At(b, RVA_BLOW), typeof(WheelFn));
			s_repair = (WheelFn)Marshal.GetDelegateForFunctionPointer(At(b, RVA_REPAIR), typeof(WheelFn));
			s_tell = (TellFn)Marshal.GetDelegateForFunctionPointer(At(b, RVA_TELL), typeof(TellFn));
			s_base = b;
			return true;
		}

		internal static bool Is(IntPtr b, int rva, string hex)
		{
			for (int i = 0; i < hex.Length / 2; i++) if (Marshal.ReadByte(b, rva + i) != Convert.ToByte(hex.Substring(i * 2, 2), 16)) return false;
			return true;
		}

		private static float Clamp(float x) { return x > 0f ? Math.Min(1f, x) : 0f; }
		private static IntPtr At(IntPtr p, int off) { return new IntPtr(p.ToInt64() + off); }
		private static void Say(string what) { Entrypoint.Log("tire failures: " + what); }
	}
}
