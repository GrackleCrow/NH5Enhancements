// Caution Calls = Smart: race control looks at what happened before the yellow comes out (rules: CautionJudge.cs). Offline races on Heat 5's engine.
// The engine's detector (observer = race control +0x1d68): +0x4930 cars in trouble it needs, +0x4934 step at which the yellow comes out (it is thrown when the step is EQUAL), +0x4938 kind (1 = asked for: debris, a car that
// cannot move, the engine's own failures; 2 = it saw a car in trouble), +0x4940 the car it names. Kind 1 is never touched. After a "no" the detector goes on and asks again by itself while the car is on its list (3 s).
using System;
using System.Runtime.InteropServices;

namespace H5PitRoad
{
	internal static class SmartCaution
	{
		public static readonly string[] Labels = { "Heat 5", "Smart" }, Keys = { "game", "smart" };
		private const int CALLED = 0x4934, KIND = 0x4938, SUBJECT = 0x4940, SAW = 2, EVERY = 6, AHEAD = 30;
		private static int s_set, s_steps, s_errors, s_yes, s_no, s_noAt = -9999; private static bool s_told, s_ruled, s_called; private static readonly CautionJudge s_judge = new CautionJudge(); private static readonly RacingLine s_line = new RacingLine(); private static string s_say = "", s_track = "";
		internal static float Held { get; private set; }      // for the caution replay: how many seconds before the ruling it began

		internal static int Setting { get { return s_set; } }
		internal static bool On { get { return s_set == 1 && s_errors <= 3; } }
		internal static bool Settled(int kind) { return !On || kind != SAW || s_ruled; }      // nothing more to look at (RaceBack)
		internal static void Set(int v) { if (v < 0 || v >= Keys.Length) return; s_set = v; PitRoad.Save(); }
		internal static void Read(string val) { s_set = Math.Max(0, Array.IndexOf(Keys, val)); }
		internal static void Reset() { s_set = 0; }
		internal static void New() { s_judge.Clear(); Held = 0f; s_say = ""; s_steps = 0; s_noAt = -9999; s_told = s_ruled = false; }

		// before every physics step of a race that runs. obs = the detector (checked), h = the only player's driver or 0
		internal static void Step(IntPtr b, IntPtr obs, bool green, IntPtr h)
		{
			if (!On || RaceBack.Holding) return;      // ruled, they race to the line
			if (!green) { if (s_steps != 0) { if (s_yes + s_no > 0) Say("since the game was started: " + s_yes + " yellows, " + s_no + " times none"); s_judge.Clear(); s_steps = 0; s_ruled = false; s_noAt = -9999; } return; }
			if (s_steps == 0) Held = 0f;
			if (s_steps++ % EVERY != 0) return;
			try
			{
				int now = PitRoad.Tick(), at = Marshal.ReadInt32(obs, CALLED); bool called = at >= 0 && Marshal.ReadInt32(obs, KIND) == SAW;
				if (!s_told) { s_told = true; string t = Where(); if (t != s_track) { s_track = t; s_line.Clear(); } s_judge.On = Kind(); Say("on (" + s_judge.On + "): a car that stands for " + s_judge.Wait(Spot.Line) + " s on the line, " + s_judge.Wait(Spot.Beside) + " beside it, " + s_judge.Wait(Spot.Away) + " away from it, or " + s_judge.Many + " in trouble, brings a yellow; a car that drives on does not"); }
				s_called = called; s_judge.Begin(); IntPtr mine = h == IntPtr.Zero ? IntPtr.Zero : Marshal.ReadIntPtr(h, 0x18), my = h == IntPtr.Zero ? IntPtr.Zero : Marshal.ReadIntPtr(h, 0x48);
				for (int i = 0; i < AiMistakes.MAX_AI; i++)
				{
					IntPtr ai = Marshal.ReadIntPtr(b, Eng.Table + i * 8); if (ai == IntPtr.Zero || ai == mine || !AiMistakes.IsAi(b, ai) || (uint)Marshal.ReadInt32(ai, Eng.Stage) >= 2) continue;
					IntPtr car = Marshal.ReadIntPtr(ai, Eng.Car); if (car != IntPtr.Zero && car != my) See(car);
				}
				if (my != IntPtr.Zero && Marshal.ReadByte(h, 0x58) == 0) See(my);
				Call c = s_judge.Look(EVERY / 60f, called);
				if (!called) { s_ruled = false; Held = 0f; s_say = ""; return; }
				if (s_ruled) return;                                                                 // it is on its way
				if (c == Call.Yellow)
				{
					s_ruled = true; s_yes++; Held = s_judge.Held; int car = s_judge.Car;
					if (car >= 0 && car != Marshal.ReadInt32(obs, SUBJECT) && car != Marshal.ReadInt32(obs, SUBJECT + 4)) Marshal.WriteInt32(obs, SUBJECT, car);      // for the replay: who it is about by now
					Say("yellow: " + s_judge.Why + " (out in " + Math.Max(0f, (at - now) / 60f).ToString("0.0") + " s)");
				}
				else if (c == Call.Green)
				{
					Marshal.WriteInt32(obs, CALLED, -1);
					if (now - s_noAt > 300 || now < s_noAt) { s_no++; Say("no yellow: " + s_judge.Why + " (the engine named car " + Marshal.ReadInt32(obs, SUBJECT) + ")"); }
					s_noAt = now;
				}
				else if (s_say != s_judge.Why) Say(s_say = s_judge.Why);
				if (c == Call.Wait && at < now + AHEAD) Marshal.WriteInt32(obs, CALLED, now + AHEAD);          // not clear yet: later
			}
			catch (Exception ex) { s_errors++; Say("" + ex); }
		}

		private static void See(IntPtr car)
		{
			int num = TireFailures.Number(car); if (num < 0 || AiDnf.IsOut(num)) return;                  // a retired car that is in the way asks for its own yellow (AiDnf)
			float vx = PitRoad.F(car, Eng.VX), vz = PitRoad.F(car, Eng.VZ), v = (float)Math.Sqrt(vx * vx + vz * vz), slip = AiMistakes.Slip(car);
			s_line.Pass(num, PitRoad.F(car, Eng.X), PitRoad.F(car, Eng.Z), v > 15f && Math.Abs(slip) < 0.3f && !Soft(num));
			s_judge.See(num, v, slip, s_called && v < 25f ? Where(car, num) : Spot.Line);      // only asked for while a yellow is being thought about
		}
		private static Spot Where(IntPtr car, int num) { return RacingLine.Where(s_line.Off(PitRoad.F(car, Eng.X), PitRoad.F(car, Eng.Z)), Soft(num)); }

		// three wheels or more on grass, sand or gravel (PhysType.SurfaceType, what the game itself uses for the tracks in the grass)
		private static bool Soft(int num)
		{
			MGIPhysXProvider px = MGIPhysXProvider.GetGlobal(); if (px == null) return false; PhysType.LCarPacket p = px.GetCarPacket(num);
			return Soil(p.wheel_lf) + Soil(p.wheel_rf) + Soil(p.wheel_lr) + Soil(p.wheel_rr) >= 3;
		}
		private static int Soil(PhysType.LWheelPacket w) { int g = GrilleDebris.Ground(w); return g == 1 || g == 2 ? 1 : 0; }

		private static string Where() { IEventInfo e = MGIOptionsHub.GetGlobal().GetEventInfo(); return e == null || e.track == null ? "" : e.track.resourceId; }
		private static Track Kind() { float mi = AiMistakes.Miles(); return AiWrecks.Road() ? Track.Road : AiMistakes.Dirt() ? Track.Dirt : mi >= 2.3f ? Track.Big : mi > 0f && mi < 1f ? Track.Short : Track.Oval; }

		// AiDnf: half seconds a retired car may stand on the track before it asks for a yellow (16 as always; Smart: longer where it is in nobody's way)
		internal static int Still(IntPtr car, int num)
		{
			if (!On || !s_told) return 16;
			try { return Math.Max(16, (int)(2f * s_judge.Wait(Where(car, num)))); } catch (Exception ex) { s_errors++; Say("" + ex); return 16; }
		}
		private static void Say(string s) { Entrypoint.Log("smart cautions: " + s); }
	}
}
