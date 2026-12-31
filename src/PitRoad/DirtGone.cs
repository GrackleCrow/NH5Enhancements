// Dirt tracks: who is out of the race is taken off the track (2026-12-30, tester).
// A car that is out stands in his pit stall until the end, and on dirt the stalls are on the racing surface; the AI does not even steer around him there (0x11288: parked cars are skipped).
// The engine keeps a list of reasons for each car to stay a ghost (no contact with other cars, no draft): bits in one number, 0x2519f / SRX 0x548f2. It touches only its own bits, so one that nobody
// uses is ours. 2026-12-30, race at Eldora, tester: in a race without pit stops (no AI car has a pit side, Eldora has stalls on the track but no pit lane) the engine only
// knows "pull off", to 3.5 m past the inside edge. He eases down there (AiDnf.Ease) and is gone, without contact, when he is slow, at the latest after 8 s (until 1.8.1 he was see-through after 1.5 s, at full speed; tester). Else he is in his stall first.
// Bits nobody Heat 5 turns the contact off through a fade (alpha +0x334, under 0.99 = no contact) whose length +0x148c is 0 until somebody sets it, and with 0 the car is solid again in the same step (0x2522c):
// the length goes with the bit, as everywhere in the engine (test3 did not do it: cars could be hit). SRX has no such length. The body, the wheels and the nameplate are not drawn. He stays where he is: who was repaired comes back into the picture in his stall and goes out as before, solid again after the engine's own fade.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace H5PitRoad
{
	internal static class DirtGone
	{
		private const int N = 64, OURS = 0x100, FADE = 0x148c, STALL = 9, SOON = 2, LATE = 20, STANDS = 10, FREE = 6, AWAY = 16; private const float SLOW = 10f;      // half seconds he has to stand: in his stall / anywhere else
		private static readonly bool[] s_out = new bool[N], s_hidden = new bool[N], s_checked = new bool[N], s_gone = new bool[N]; private static readonly int[] s_still = new int[N], s_leave = new int[N];
		private static readonly List<Renderer>[] s_parts = new List<Renderer>[N];
		private static IntPtr s_base, s_rc; private static bool s_ok, s_dirt, s_show; private static int s_tick, s_next, s_cautions, s_errors, s_count, s_frame; private static MGIPhysXProvider s_px;

		internal static bool Free(int car) { return car >= 0 && car < N && s_out[car]; }      // nobody can hit him
		internal static bool Hidden(int car) { return car >= 0 && car < N && s_hidden[car]; }

		// before every physics step, after AiDnf. b = the engine (checked, 0 = not known well enough), live = an offline race that runs
		internal static void Step(IntPtr b, bool live, IntPtr h)
		{
			if (s_errors > 3 || !live || b == IntPtr.Zero || h == IntPtr.Zero) return;
			try { Run(b, h); }
			catch (Exception ex) { s_errors++; Entrypoint.Log("dirt, out of the race: step failed" + (s_errors > 3 ? " (part is off now)" : "") + ": " + ex); }
		}

		private static void Run(IntPtr b, IntPtr h)
		{
			if (b != s_base)
			{
				s_base = b; s_ok = TireFailures.Is(b, EngineFile.Other ? 0x548f2 : 0x2519f, EngineFile.Other ? "8b8b0018000084c07405" : "8b8ba015000084c07415");
				if (!s_ok) Entrypoint.Log("dirt, out of the race: this engine is not the one this part knows: off");
			}
			if (!s_ok) return;
			IntPtr rc = Marshal.ReadIntPtr(b, AiMistakes.RVA_RACE_CONTROL); if (!CautionDrive.Known(b, rc)) return;
			int tick = PitRoad.Tick(), cautions = CautionDrive.Cautions(b, rc); if (tick == s_tick) return;
			if (rc != s_rc || cautions < s_cautions || (cautions == 0 && tick < s_tick)) { Reset(); s_rc = rc; s_dirt = AiMistakes.Dirt(); }      // another race, or this one again: the engine starts with clean cars
			if (tick < s_tick) s_next = 0;
			s_tick = tick; s_cautions = cautions; if (!s_dirt || tick < s_next) return; s_next = tick + 30;
			IntPtr mine = Marshal.ReadIntPtr(h, 0x18), myCar = Marshal.ReadIntPtr(h, 0x48); int why = EngineFile.Other ? 0x1800 : 0x15a0;
			for (int i = 0; i < AiMistakes.MAX_AI; i++)
			{
				IntPtr ai = Marshal.ReadIntPtr(b, Eng.Table + i * 8); if (ai == IntPtr.Zero || ai == mine || !AiMistakes.IsAi(b, ai) || Marshal.ReadByte(ai, Eng.Out) != 0) continue;
				IntPtr car = Marshal.ReadIntPtr(ai, Eng.Car); int num = car == IntPtr.Zero || car == myCar ? -1 : TireFailures.Number(car); if (num < 0 || num >= N) continue;
				bool reported = Marshal.ReadByte(ai, Eng.Reported) != 0, stands = reported && PitRoad.F(car, Eng.V) < 1f, stall = Marshal.ReadByte(ai, Eng.Parked) != 0 || Marshal.ReadInt32(ai, Eng.Stage) == STALL;
				bool leaves = AiDnf.IsOut(num) && Marshal.ReadInt32(ai, Eng.Side) == 0; float v = PitRoad.F(car, Eng.V); s_leave[num] = leaves ? s_leave[num] + 1 : 0;
				s_still[num] = stands ? s_still[num] + 1 : 0; bool gone = (reported || leaves) && (s_out[num] || s_still[num] >= (stall ? SOON : LATE) || s_leave[num] >= (v < 1f ? STANDS : v < SLOW ? FREE : AWAY));      // once gone he stays gone until the crew sends him out
				int old = Marshal.ReadInt32(car, why), now = gone ? old | OURS : old & ~OURS; if (now != old) Marshal.WriteInt32(car, why, now);
				if (gone && !EngineFile.Other && PitRoad.F(car, FADE) < 1f) AiMistakes.Put(car, FADE, 6f);      // before the engine's next step
				if (gone && s_out[num] && !s_checked[num])
				{
					s_checked[num] = true; bool free = EngineFile.Other ? Marshal.ReadByte(car, 0x13d) == 0 : PitRoad.F(car, 0x334) < 0.99f;
					Entrypoint.Log("dirt, out of the race: car " + num + (free ? " has no contact now" : " CAN STILL BE HIT") + (EngineFile.Other ? "" : ", alpha " + PitRoad.F(car, 0x334).ToString("0.00")));
				}
				s_gone[num] = gone && (s_gone[num] || !leaves || v < SLOW || s_leave[num] >= AWAY);
				if (gone == s_out[num]) continue;
				s_checked[num] = false;
				s_out[num] = gone; s_count += gone ? 1 : -1;
				Entrypoint.Log("dirt, out of the race: car " + num + " " + RivalTags.NameOf(num) + (gone ? (leaves && !stands ? " pulls off, no pit road here, " + (v * 2.25f).ToString("0") + " mph" : " taken off the track, stood " + (stall ? "in his stall" : "beside it")) : " is back in his stall") + ", " + s_count + " gone");
			}
		}

		private static void Reset() { for (int n = 0; n < N; n++) { if (s_hidden[n]) try { Show(n); } catch (Exception) { s_hidden[n] = false; s_parts[n] = null; } s_out[n] = s_gone[n] = false; s_still[n] = s_leave[n] = 0; } s_count = s_next = 0; }

		// every picture; replay = the wreck is shown again, there he is in it
		internal static void Picture(MGIPhysXProvider px, bool replay)
		{
			if (s_errors > 3) return;
			try
			{
				if (!ReferenceEquals(px, s_px)) { for (int n = 0; n < N; n++) { s_hidden[n] = s_out[n] = s_gone[n] = false; s_parts[n] = null; s_still[n] = s_leave[n] = 0; } s_count = 0; s_px = px; }      // another session, other cars
				if (px == null) return;
				MGIReplayController r = s_count > 0 ? MGIReplayController.GetGlobal() : null; bool show = replay || (r != null && r.IsPlaybackMode()), again = show != s_show || Time.frameCount - s_frame >= 30; s_show = show;
				if (again) s_frame = Time.frameCount;
				for (int n = 0; n < N; n++)
				{
					bool hide = s_gone[n] && !show;
					if (!hide) { if (s_hidden[n]) Show(n); }
					else if (!s_hidden[n] || again) Hide(px, n);      // now and then again: the game swaps parts, and smoke begins
				}
			}
			catch (Exception ex) { s_errors++; Entrypoint.Log("dirt, out of the race: not hidden" + (s_errors > 3 ? " (part is off now)" : "") + ": " + ex); }
		}
		private static void Hide(MGIPhysXProvider px, int n)
		{
			GameObject g = px.GetCarGameObject(n); if (g == null) return;
			if (s_parts[n] == null) s_parts[n] = new List<Renderer>();
			foreach (Renderer x in g.GetComponentsInChildren<Renderer>(true)) if (x.enabled) { x.enabled = false; if (!s_parts[n].Contains(x)) s_parts[n].Add(x); }
			if (!s_hidden[n]) { s_hidden[n] = true; MGIWheelDrawer.SetWheelsVisible(false, n); }
		}
		private static void Show(int n)
		{
			s_hidden[n] = false; List<Renderer> l = s_parts[n]; s_parts[n] = null;
			if (l != null) foreach (Renderer x in l) if (x != null) x.enabled = true;
			MGIWheelDrawer.SetWheelsVisible(true, n);
		}
	}
}
