// The line-up after a caution: every car comes out of it whole.
// 2026-12-27 (test53), tester. Two different things:
// 1. The game changes a car between solid and see-through (CarInstance.set_transparent) with a list of the car's parts that it made once. A part that is gone by then ends the call with an error,
//    and the rest of the work for this car in this step is lost: he stays see-through, and the engine's word that he was put somewhere else (given only once) is not used, so his body keeps the
//    direction it had while the wheels point down the track. Here the game is made to look for the parts again when one of them is gone.
// 2. A car can come into the line-up still on the full physics model (the AI Blowovers mod holds a wrecked car there until it has settled). Every other AI car is on the simple model at that
//    moment. Here he is put back on it with the engine's own switch in the first step of the line-up.
// And who does not get going after the green is written to the log with his state, and brings out a caution when he cannot be helped (tester).
using System;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using HarmonyLib;
using MGI.CarManager;
using UnityEngine;

namespace H5PitRoad
{
	internal static class LineUp
	{
		private const int N = 64, STATE = 0x1d80, ROLLING = 0, GREEN = 4, RVA_SWITCH = 0x1f570, FULL = 0x1534, CAR = 0xf20, OUT = 0xf5f, STAGE = 0xc34, ASK = 0xc48, WISH = 0xec0, PARKED = 0xf5d, V = 0x1420;
		[UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void SwitchFn(IntPtr car, byte full);
		private static SwitchFn s_switch; private static IntPtr s_base; private static bool s_off;
		private static int s_errors, s_tick = -1, s_flag = -1, s_flagAt, s_cautions, s_mended; private static bool s_after;
		private static readonly int[] s_still = new int[N], s_stood = new int[N]; private static readonly bool[] s_called = new bool[N];

		private static FieldInfo f_parts; private static Func<CarInstance, bool> s_clear;

		internal static void Install(Harmony h)
		{
			MethodInfo m = AccessTools.Method(typeof(CarInstance), "set_transparent"); FieldInfo clear = AccessTools.Field(typeof(CarInstance), "m_use_clip_transparency");
			f_parts = AccessTools.Field(typeof(CarInstance), "m_renderers");
			if (m == null || clear == null || clear.FieldType != typeof(bool) || f_parts == null) { Entrypoint.Log("line-up: the game's see-through switch is not as expected, left alone"); return; }
			DynamicMethod d = new DynamicMethod("H5IsClear", typeof(bool), new Type[] { typeof(CarInstance) }, typeof(CarInstance), true);      // asked 40 times a step: no garbage
			ILGenerator g = d.GetILGenerator(); g.Emit(OpCodes.Ldarg_0); g.Emit(OpCodes.Ldfld, clear); g.Emit(OpCodes.Ret);
			s_clear = (Func<CarInstance, bool>)d.CreateDelegate(typeof(Func<CarInstance, bool>));
			h.Patch(m, new HarmonyMethod(typeof(LineUp), "BeforeTransparent"));
		}

		private static void BeforeTransparent(CarInstance __instance, bool __0)
		{
			try
			{
				if (f_parts == null || s_clear(__instance) == __0) return;                              // nothing changes, as nearly always
				Renderer[] r = f_parts.GetValue(__instance) as Renderer[]; if (r == null) return;
				int gone = 0; for (int i = 0; i < r.Length; i++) if (r[i] == null) gone++;
				if (gone == 0) return;
				f_parts.SetValue(__instance, null);                                                      // the game makes the list again
				if (s_mended++ < 12) Entrypoint.Log("line-up: " + __instance.name + " turns " + (__0 ? "see-through" : "solid") + ": " + gone + " of " + r.Length + " parts on the game's list are gone, list made again");
			}
			catch (Exception ex) { f_parts = null; Entrypoint.Log("line-up: list of car parts: " + ex); }
		}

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
			if (!CautionDrive.Known(b, rc)) return;
			if (s_base != b)
			{
				if (!TireFailures.Is(b, RVA_SWITCH, "48895c2408574883ec200fb6fa488bd93a9134150000")) { s_off = true; Say("this physimpl.dll is not the one this part knows: off"); return; }
				s_switch = (SwitchFn)Marshal.GetDelegateForFunctionPointer(new IntPtr(b.ToInt64() + RVA_SWITCH), typeof(SwitchFn)); s_base = b;
			}
			int tick = PitRoad.Tick(), flag = Marshal.ReadInt32(rc, STATE + 0x18), cautions = CautionDrive.Cautions(b, rc);
			if (tick == s_tick) return;                                                         // paused
			if (cautions < s_cautions || (cautions == 0 && tick < s_tick)) { Array.Clear(s_called, 0, N); s_after = false; s_flag = -1; AiDnf.Asked = -9999; }      // another race, or this one again
			if (tick < s_tick) { s_flagAt = tick; AiDnf.Asked = -9999; }
			s_tick = tick; s_cautions = cautions;
			if (flag != s_flag) { if (flag == ROLLING) s_after = cautions > 0; s_flag = flag; s_flagAt = tick; Array.Clear(s_still, 0, N); Array.Clear(s_stood, 0, N); }
			if (!s_after) return;
			int since = tick - s_flagAt;
			if (flag == ROLLING && since < 30) Settle(b, h);
			else if (flag == GREEN && since >= 180 && since < 2400 && tick % 30 == 0) Watch(b, h, tick, since);
		}

		private static void Settle(IntPtr b, IntPtr h)
		{
			string list = "";
			for (int i = 0; i < AiMistakes.MAX_AI; i++)
			{
				IntPtr ai, car; int num; if (!Of(b, h, i, out ai, out car, out num)) continue;
				bool full = Marshal.ReadByte(car, FULL) == 1; if (!Release(car) && !full) continue;
				if (full) s_switch(car, 0);
				list += (list == "" ? "" : ", ") + num;
			}
			if (list != "") Say("back on normal AI physics after their wreck: car " + list);
		}

		// 2026-12-27 (test56 race): AI Blowovers lets go of a car only while it is on full physics; one put back from here stayed on its list for the rest of the race, could not go over again and had the
		// lift written into it all the time. So it is let go the way that mod does it itself: the two lift values as they were, off the list. Only in memory, and only when the mod is there.
		private static bool Release(IntPtr car)
		{
			if (!s_looked)
			{
				s_looked = true; Type t = AccessTools.TypeByName("AIBlowovers.Main"); FieldInfo f = t == null ? null : AccessTools.Field(t, "s_ours"); s_held = f == null ? null : f.GetValue(null) as System.Collections.IDictionary;
				if (t != null && s_held == null) Say("AI Blowovers is there, its list of cars is not as expected");
			}
			object key = car.ToInt64(); if (s_held == null || !s_held.Contains(key)) return false;
			object o = s_held[key]; FieldInfo a = AccessTools.Field(o.GetType(), "add0F"), z = AccessTools.Field(o.GetType(), "add0R");
			if (a == null || z == null) { s_held = null; Say("AI Blowovers' list is not as expected, left alone"); return false; }
			AiMistakes.Put(car, 0x1550, (float)a.GetValue(o)); AiMistakes.Put(car, 0x1554, (float)z.GetValue(o)); s_held.Remove(key); return true;
		}
		private static System.Collections.IDictionary s_held; private static bool s_looked;

		// twice a second in the first 40 s after a restart
		private static void Watch(IntPtr b, IntPtr h, int tick, int since)
		{
			for (int i = 0; i < AiMistakes.MAX_AI; i++)
			{
				IntPtr ai, car; int num; if (!Of(b, h, i, out ai, out car, out num)) continue;
				if (Marshal.ReadByte(ai, OUT) != 0 || AiDnf.IsOut(num) || (uint)Marshal.ReadInt32(ai, STAGE) >= 2 || !(PitRoad.F(car, V) < 8f)) { s_still[num] = s_stood[num] = 0; continue; }
				int n = ++s_still[num], stood = s_stood[num] = PitRoad.F(car, V) < 2f ? s_stood[num] + 1 : 0;      // slow in a check-up is not standing
				if (n == 4) Say("car " + num + " does not get going, " + (since / 60) + " s after the green: " + State(ai, car, num));
				if (stood < 16 || s_called[num] || tick - AiDnf.Asked < 600) continue;                   // 8 s; the same car brings out one caution in a race
				bool asked = s_called[num] = TireFailures.Stranded(b, car);
				if (asked) { AiDnf.Asked = tick; CautionReplay.Stuck(600); }
				if (asked || stood == 16) Say("car " + num + " stands on the track: " + (asked ? "caution asked for" : "no caution in this race or on this lap") + "; " + State(ai, car, num));
			}
		}

		private static bool Of(IntPtr b, IntPtr h, int i, out IntPtr ai, out IntPtr car, out int num)
		{
			car = IntPtr.Zero; num = -1; ai = Marshal.ReadIntPtr(b, AiMistakes.RVA_AI + i * 8);
			if (ai == IntPtr.Zero || ai == Marshal.ReadIntPtr(h, 0x18) || !AiMistakes.IsAi(b, ai)) return false;
			car = Marshal.ReadIntPtr(ai, CAR); if (car == IntPtr.Zero || car == Marshal.ReadIntPtr(h, 0x48)) return false;
			num = TireFailures.Number(car); return num >= 0;
		}

		private static string State(IntPtr ai, IntPtr car, int num)
		{
			string what; float hurt = DamagePits.Hurt(car, num, out what);
			return (PitRoad.F(car, V) * 2.25f).ToString("0") + " mph, " + (Marshal.ReadByte(car, FULL) != 0 ? "full" : "normal") + " physics, gear " + Marshal.ReadInt32(car, 0x13c0) + ", gas " + PitRoad.F(ai, 0xbec).ToString("0.00")
				+ ", grip " + PitRoad.F(car, 0x1530).ToString("0.00") + ", solid " + PitRoad.F(car, 0x334).ToString("0.00") + ", ghost " + Marshal.ReadInt32(car, 0x15a0) + ", wish " + Marshal.ReadInt32(ai, WISH)
				+ ", parked " + Marshal.ReadByte(ai, PARKED) + ", pits " + Marshal.ReadInt32(ai, STAGE) + "/" + Marshal.ReadInt32(ai, ASK) + ", damage " + (hurt <= 0f ? "none" : what);
		}

		private static void Say(string what) { Entrypoint.Log("line-up: " + what); }
	}
}
