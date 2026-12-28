// NH5 Enhancements - a damaged AI car pits under the caution (2026-12-26, tester).
//
// physimpl.dll, read from its code: when the yellow comes out every AI driver decides once whether to pit (0x18000c72f -> 0x180011650 -> 0x180046cc0). That only looks at the laps left in the tires and in the
// tank, never at damage. The answer goes to race control as an event, reporter +0x40 (step, 1 = pit / 2 = stay out, what the crew does); the same call is made for your car by the caution menu, which may
// change its mind, so the last one counts. When the laps of the caution are skipped, race control sorts the field from these answers and the crew does what was asked for, repair included (it takes longer
// the more is broken, so he loses places for it).
// So a damaged car that stays out gets a second answer: pit, full tank, four tires, repair. Offline races only, no setting of its own.
using System;
using System.Runtime.InteropServices;

namespace H5PitRoad
{
	internal static class DamagePits
	{
		private const int N = 64, STATE = 0x1d80, FLAG_STAGE = 1, FLAG_CAUTION = 2, FLAG_GREEN = 4;
		private const int RVA_REPORTER_VT = 0x86b80, RVA_INTENT = 0x61350, MENU = 0xc0c, MENU_SIZE = 0x28;
		private const int REPORTER = 0xf10, DECIDED = 0xed0, OUT = 0xf5f, STAGE = 0xc34, CAR = 0xf20, WHEEL = 0x378, WSIZE = 0x350, W_BENT = 0xc0;
		private const float HURT = 0.12f, MORE = 0.08f;      // part of a zone that is broken: light scrapes are 3 to 10% / so much more than at his last stop, else he would come in at every caution
		private static readonly int[] Zones = { 0, 1, 6, 7, 8, 9 };
		private static readonly string[] ZoneNames = { "radiator", "engine", "front", "rear", "left side", "right side" };

		[UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void IntentFn(IntPtr reporter, int tick, int what, IntPtr menu);
		private static IntentFn s_intent; private static IntPtr s_base, s_menu;
		private static readonly bool[] s_stays = new bool[N];
		private static readonly bool[] s_asked = new bool[N]; private static readonly float[] s_had = new float[N];      // asked in this caution / damage when he was sent in last, 0 = never
		private static int s_errors, s_tick = -1, s_next, s_cautions, s_count, s_greenAt = -1;
		private static bool s_off, s_yellow, s_check, s_listed, s_told;

		// before every physics step. b = physimpl.dll (checked), live = an offline race that runs, h = the only player's hybrid driver or 0
		internal static void Step(IntPtr b, bool live, IntPtr h)
		{
			if (s_off || s_errors > 3 || b == IntPtr.Zero || !live || h == IntPtr.Zero) return;
			try { Run(b, h); }
			catch (Exception ex) { s_errors++; Say("step failed" + (s_errors > 3 ? " (part is off now)" : "") + ": " + ex); }
		}

		private static void Run(IntPtr b, IntPtr h)
		{
			IntPtr rc = Marshal.ReadIntPtr(b, AiMistakes.RVA_RACE_CONTROL);
			if (!CautionDrive.Known(b, rc)) return;                                             // also while the game builds the race again after a caution: nothing is forgotten
			int tick = PitRoad.Tick(), flag = Marshal.ReadInt32(rc, STATE + 0x18), cautions = CautionDrive.Cautions(b, rc);
			if (tick == s_tick) return;                                                         // paused
			if (tick < s_tick) { s_next = 0; s_greenAt = -1; }
			s_tick = tick;
			if (cautions < s_cautions || (cautions == 0 && flag != FLAG_STAGE && flag != FLAG_CAUTION)) { Array.Clear(s_had, 0, N); s_check = s_yellow = false; s_count = 0; }      // another race
			bool yellow = flag == FLAG_STAGE || flag == FLAG_CAUTION, more = cautions > s_cautions;
			s_cautions = cautions;
			if (yellow && (!s_yellow || more)) { Array.Clear(s_asked, 0, N); Array.Clear(s_stays, 0, N); s_count = 0; s_listed = s_told = false; s_next = tick + 30; }
			if (!yellow && s_yellow) s_check = s_count > 0;
			s_yellow = yellow;
			if (flag != FLAG_GREEN) s_greenAt = -1; else if (s_greenAt < 0) s_greenAt = tick;
			if (s_check && s_greenAt >= 0 && tick > s_greenAt + 60) { s_check = false; After(b, h); return; }
			if (!yellow || tick < s_next) return;
			s_next = tick + 30;                                                                 // twice a second: a wreck goes on after the yellow is out
			if (s_base != b && !Find(b)) return;
			Look(b, h, tick);
		}

		private static void Look(IntPtr b, IntPtr h, int tick)
		{
			PhysType.YFLeaderboard l; bool known = false; string list = "";
			IntPtr mine = Marshal.ReadIntPtr(h, 0x18), myCar = Marshal.ReadIntPtr(h, 0x48);
			PhysDLL.YFGetLeaderboard(out l);
			int seen = 0;
			if (s_count > 0 && !s_told)                                                         // half a second later: did race control take the answers?
			{
				s_told = true; string no = ""; int yes = 0;
				for (int k = 0; k < N; k++) if (s_asked[k]) { if (Pits(l, k)) yes++; else no += " " + k; }
				Say("race control has " + yes + " of the damaged cars down for a stop" + (no == "" ? "" : ", not:" + no));
			}
			for (int i = 0; i < AiMistakes.MAX_AI; i++)
			{
				IntPtr ai = Marshal.ReadIntPtr(b, AiMistakes.RVA_AI + i * 8);
				if (ai == IntPtr.Zero || ai == mine || !AiMistakes.IsAi(b, ai)) continue;
				IntPtr car = Marshal.ReadIntPtr(ai, CAR);
				if (car == IntPtr.Zero || car == myCar || Marshal.ReadInt32(ai, DECIDED) != 1) continue;      // he has not made up his mind yet: his own answer would come after this one
				known = true;
				int num = TireFailures.Number(car);
				if (num < 0 || s_asked[num] || AiDnf.IsOut(num)) continue;
				string what; float hurt = Hurt(car, num, out what);
				if (hurt >= 0.05f && !s_listed) { seen++; list += (list == "" ? "" : ", ") + "car " + num + " " + what; }
				if (hurt >= HURT && hurt < Enough()) { if (!s_stays[num]) Say("car " + num + " in P" + AiRacing.Position(ai) + " (" + what + ") stays out: with " + AiMistakes.LapsLeft() + " laps left only from " + (Enough() * 100f).ToString("0") + "%"); s_stays[num] = true; continue; }
				if (hurt < HURT || (s_had[num] > 0f && hurt < s_had[num] + MORE)) continue;
				if (Marshal.ReadByte(ai, OUT) != 0 || (uint)Marshal.ReadInt32(ai, STAGE) >= 2) continue;       // out of the race / in the pits
				s_asked[num] = true;
				if (Pits(l, num)) { s_had[num] = hurt; s_count++; Say("car " + num + " (" + what + ") pits anyway"); continue; }
				if (!Ask(b, ai, car, tick)) continue;
				s_had[num] = hurt; s_count++;
				Say("car " + num + " in P" + AiRacing.Position(ai) + " is damaged (" + what + "): told to pit and repair");
			}
			if (known && !s_listed) { s_listed = true; if (seen > 0) Say("yellow, damage of 5% and more: " + list); }
		}

		// 2026-12-26, test69: with 6 laps to go Kurt Busch gave up P6 for a rear end that was 12% broken and came out P37. Up to half distance 12% is enough, then more and more: 24% with a quarter
		// of the race left, 37% at the end
		private static float Enough()
		{
			int laps = AiMistakes.Laps(), left = AiMistakes.LapsLeft();
			return laps <= 0 ? HURT : HURT + 0.25f * Math.Max(0f, Math.Min(1f, 1f - 2f * left / laps));
		}

		private static bool Pits(PhysType.YFLeaderboard l, int num)
		{
			if (l.e != null) for (int i = 0; i < l.cnt && i < l.e.Length; i++) if (l.e[i].car == num) return l.e[i].intends_to_pit;
			return false;
		}

		private static bool Ask(IntPtr b, IntPtr ai, IntPtr car, int tick)
		{
			IntPtr r = Marshal.ReadIntPtr(ai, REPORTER);
			if (r == IntPtr.Zero || Marshal.ReadIntPtr(r) != At(b, RVA_REPORTER_VT)) { Say("no race control for this car: he stays out"); return false; }
			Marshal.WriteInt32(ai, MENU, 0); Marshal.WriteInt32(ai, MENU + 4, 0); Marshal.WriteInt32(ai, MENU + 8, 0);      // PitTasks: fill it up, four tires, repair; the rest (wedge, pressures, tape) stays his
			for (int i = 0; i < MENU_SIZE; i += 4) Marshal.WriteInt32(s_menu, i, Marshal.ReadInt32(ai, MENU + i));
			TireFailures.Plan(b, ai, car);                                                      // the engine does this too for a driver who decides to pit: he heads for pit road
			Marshal.WriteByte(car, 0x10dd, 0);
			s_intent(r, tick, 1, s_menu);
			return true;
		}

		// the worst zone, 0..1; a bent wheel counts as damaged enough
		internal static float Hurt(IntPtr car, int num, out string what)
		{
			PhysType.LCarComponentStatus st; float most = 0f; what = "";
			PhysDLL.LMPhysicsGetCarComponentStatus(out st, num);
			if (st.damage_amount != null && st.damage_amount.Length >= 10)
				for (int k = 0; k < Zones.Length; k++) { float d = st.damage_amount[Zones[k]]; if (d > most) { most = Math.Min(1f, d); what = ZoneNames[k] + " " + (most * 100f).ToString("0") + "%"; } }
			for (int k = 0; k < 4; k++) if (Marshal.ReadByte(car, WHEEL + k * WSIZE + W_BENT) != 0) { most = Math.Max(most, 0.5f); what += (what == "" ? "" : " + ") + "bent wheel"; break; }
			return most;
		}

		// the race goes on: what became of them
		private static void After(IntPtr b, IntPtr h)
		{
			PhysType.YFLeaderboard l; PhysDLL.YFGetLeaderboard(out l);
			IntPtr mine = Marshal.ReadIntPtr(h, 0x18); string list = "";
			for (int i = 0; i < AiMistakes.MAX_AI; i++)
			{
				IntPtr ai = Marshal.ReadIntPtr(b, AiMistakes.RVA_AI + i * 8);
				if (ai == IntPtr.Zero || ai == mine || !AiMistakes.IsAi(b, ai)) continue;
				IntPtr car = Marshal.ReadIntPtr(ai, CAR); int num = car == IntPtr.Zero ? -1 : TireFailures.Number(car);
				if (num < 0 || !s_asked[num]) continue;
				string what; float left = Hurt(car, num, out what);
				if (left < HURT) s_had[num] = 0f;                                               // repaired: new damage counts from the start
				list += (list == "" ? "" : ", ") + "car " + num + " P" + AiRacing.Position(ai) + ", " + (what == "" ? "repaired" : "left: " + what);
			}
			if (list != "") Say("green again: " + list);
		}

		private static bool Find(IntPtr b)
		{
			if (Marshal.ReadIntPtr(At(b, RVA_REPORTER_VT), 0x40) != At(b, RVA_INTENT) || !TireFailures.Is(b, RVA_INTENT, "48895c2418555657"))
			{ s_off = true; Say("this physimpl.dll is not the one this part knows: off"); return false; }
			s_intent = (IntentFn)Marshal.GetDelegateForFunctionPointer(At(b, RVA_INTENT), typeof(IntentFn));
			if (s_menu == IntPtr.Zero) s_menu = Marshal.AllocHGlobal(MENU_SIZE + 24);
			s_base = b;
			return true;
		}

		private static IntPtr At(IntPtr p, int off) { return new IntPtr(p.ToInt64() + off); }
		private static void Say(string what) { Entrypoint.Log("damage pits: " + what); }
	}
}
