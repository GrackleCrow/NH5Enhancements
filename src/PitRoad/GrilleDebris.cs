// NH5 Enhancements - Grille Debris (2026-12-24, a player's suggestion, tester): wrappers, leaves and bits of tire rubber collect on the nose of every car and
// are gone after a pit stop. Looks only: nothing about the car's speed or engine changes.
// The game has names for this (a spotter phrase, an event) but no recording and no code behind them, so the pieces are this part's own (DebrisPile.cs). One small mesh per car, a
// child of the car's body. Body meshes cannot be read while the game runs: the nose shapes are in NoseTable.cs, a body that is not in it (dirt cars, IndyCar) stays clean.
// 2026-12-24 tester. A car that slides sideways or takes a hard hit leaves
// a wreck site every 40 m; a car that drives through one gets bits of other cars on its nose, more of them when it touched something there. On a bent nose the pieces
// follow the dents, with the body shader's own rule (Nose.Bend).
// 2026-12-24 tester: right behind another car the air that holds paper and leaves on the grille is gone and they fall off one by one.
// Bigger rubber, tape and bits of wrecked cars stay until the pit stop.
// 2026-12-24 tester: wheels on grass, sand or dirt throw soil and tufts on the nose (Soil), from the surface the game reports per wheel.
// 2026-12-24 tester: most of the soil is now a coat on the paint of the whole
// car (DirtCoat.cs); the bits here are only the clods and tufts that stick out of the nose, fewer than before.
// 2026-12-25 tester: the game builds the race again after a
// caution (new cars, clock from 0). Every driver's dirt and pieces are kept by name (Keep) and put on the new car (Adopt). Who pitted in the skipped laps comes from the caution summary.
// Who and where comes from the engine like in AiMistakes.cs: AI table (+0xf18 car index, +0xf20 car, +0xc34 state, 9 = the crew works), car +0x1420 speed.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using MGI.CarManager;
using HarmonyLib;
using UnityEngine;

namespace H5PitRoad
{
	public static class GrilleDebris
	{
		public static readonly string[] Labels = { "Off", "Some", "A Lot" };
		public static readonly string[] Keys = { "off", "some", "lot" };
		private static readonly float[] Metres = { 0f, 8000f, 2700f };      // driven per piece: about 5 miles / 1.7 miles
		private static readonly int[] Most = { 0, 9, 18 };

		private const int RVA_AI = 0xa11e0, RVA_AI_VT = 0x80a50, RVA_RACE_CONTROL = 0xa43e0, MAX_AI = 0x30, CREW = 9, EVERY = 6;
		private const float STEP = 0.01668335f;
		// wreck sites. HIT / TOUCH = N s (a hard hit: about 20 mph for a whole car / a real touch, not a rub)
		private const float SITE_R = 14f, SITE_GAP = 40f, SITE_LIFE = 45f, HIT = 14000f, TOUCH = 2500f, SLIDE = 45f;
		// tucked in = this far from car centre to car centre (a car is about 5 m long), this far to the side, at 90 mph or more
		private const float DRAFT_NEAR = 3f, DRAFT_FAR = 9.5f, DRAFT_SIDE = 1.1f, DRAFT_SPEED = 40f;
		private const int EXTRA = 8, MAX_SITES = 60;
		// off the pavement: metres (all four wheels) per bit of soil, and how much soil the nose holds. A dirt track is raced on: far slower
		private static readonly float[] SoilMetres = { 0f, 24f, 12f };
		private static readonly int[] MostSoil = { 0, 4, 7 };
		private const float DIRT_TRACK = 0.02f;
		private const string Name = "H5GrilleDebris";

		private class Car
		{
			public int index; public string driver, meshName; public GameObject root, go; public MeshRenderer body, mine; public Mesh mesh; public CarBlender blend; public DirtCoat coat;  public DebrisPile pile; public Nose nose;
			public float left, crew, tucked, drop; public int dropped; public float enter, touch, touchAt = -99f, visit, award = -99f; public float soil, off, offEnd; public int soilWas; public float last = -1f, heat, told; public bool dirtTrack; public bool player, inSite; public int near; public float[][] blends; public float[] bend;
		}
		private static readonly Dictionary<int, Car> s_cars = new Dictionary<int, Car>();
		private static readonly HashSet<string> s_unknown = new HashSet<string>();
		private static readonly System.Random s_rnd = new System.Random();
		private class Site { public float x, z, last; public int cars; public ulong who; }
		private static readonly List<Site> s_sites = new List<Site>();
		private static readonly Dictionary<int, float> s_hits = new Dictionary<int, float>();      // car index -> hardest contact since the last look
		private static readonly bool[] s_here = new bool[MAX_AI];
		private static readonly float[] s_x = new float[MAX_AI], s_z = new float[MAX_AI];
		private static float s_now;
		private class Kept { public float[] coat; public DebrisPile pile; public string mesh; }
		private static readonly Dictionary<string, Kept> s_kept = new Dictionary<string, Kept>();      // driver -> what was on the car when the game took it away
		private static readonly HashSet<string> s_pitted = new HashSet<string>();                      // drivers who pitted in this caution, from the game's summary screen
		private const int RVA_BURNOUT = 0xa36b5;      // set by PhysicsRestartNewRaceMode (0x3869a) for VRM_BURNOUT_MODE, cleared by the next restart
		private static bool s_goesOn, s_open, s_burnout; private static int s_rush, s_wait, s_badList, s_listed;
		private static Material s_mat;
		private static int s_tick, s_errors, s_stops, s_lap, s_badHits;
		private static IntPtr s_rc;
		private static bool s_said, s_hooked;

		// before every physics step. b = physimpl.dll (checked), live = an offline race that runs, h = the only player's hybrid driver or 0
		internal static void Step(IntPtr b, bool live, IntPtr h)
		{
			if (s_errors > 3) return;
			try { Run(b, live, h); }
			catch (Exception ex)
			{
				s_errors++;
				Entrypoint.Log("grille debris: step failed" + (s_errors > 3 ? " (part is off now)" : "") + ": " + ex);
				if (s_errors > 3) try { DropAll(); } catch (Exception) { }
			}
		}

		private static void Run(IntPtr b, bool live, IntPtr h)
		{
			int level = H5Horsepower.Horsepower.Debris;
			if (level <= 0) { if (s_cars.Count > 0) DropAll(); Forget(); return; }
			// the game hides the body in the in-car views: the pieces go with it (also in a replay)
			Coats();
			foreach (Car c in s_cars.Values)
				if (c.mine != null && c.body != null && c.mine.enabled != c.body.enabled) c.mine.enabled = c.body.enabled;
			if (b == IntPtr.Zero || !live) { s_hits.Clear(); return; }

			int tick = PitRoad.Tick();
			IntPtr rc = Marshal.ReadIntPtr(b, RVA_RACE_CONTROL), info = h == IntPtr.Zero ? IntPtr.Zero : Marshal.ReadIntPtr(h, 0x30);
			int lap = PitRoad.IsPitInfo(info) ? Marshal.ReadInt32(info, 0x40) : s_lap;
			// laps done or a caution behind us = the same race goes on, also when the game has just built it again
			// the winner's burnout is a session of its own (the engine runs it as practice, clock from 0). 2026-12-25 tester
			bool burnout = Marshal.ReadByte(b, RVA_BURNOUT) != 0;
			if (s_burnout && !burnout) Forget();                           // whoever had no car in the burnout
			s_burnout = burnout;
			s_goesOn = burnout || CautionDrive.Cautions(b, rc) > 0 || (PitRoad.IsPitInfo(info) && lap > 0);
			if (tick < s_tick || rc != s_rc || lap < s_lap)
			{
				foreach (Car c in s_cars.Values) Keep(c);
				DropAll(); s_tick = tick; s_rc = rc; s_open = true; s_wait = 0;
			}
			if (s_open)
			{
				if (!s_goesOn && !PitRoad.IsPitInfo(info) && s_wait++ < 120) { s_tick = tick; s_lap = lap; return; }      // the lap is not known yet
				s_open = false;
				if (burnout) Entrypoint.Log("dirt coat: burnout: dirt kept for " + s_kept.Count + " cars"); else if (s_goesOn) Carried(); else Forget();                      // another race, or this one from the start: clean cars
			}
			if (!burnout && CautionDrive.Green(b, rc)) Forget();                         // everybody has theirs back, and the list of pit stops is old
			s_lap = lap;
			if (!s_hooked) Hook();
			if (tick - s_tick < EVERY) return;
			float dt = Math.Min(0.5f, (tick - s_tick) * STEP);
			s_tick = tick; s_now += dt;
			for (int i = s_sites.Count - 1; i >= 0; i--) if (s_now - s_sites[i].last > SITE_LIFE) s_sites.RemoveAt(i);

			MGIPhysXProvider px = MGIPhysXProvider.GetGlobal();
			if (px == null) return;
			int me = -1; IntPtr vt = new IntPtr(b.ToInt64() + RVA_AI_VT);
			// where everybody is now, before any car is looked at
			for (int i = 0; i < MAX_AI; i++)
			{
				s_here[i] = false;
				IntPtr ai = Marshal.ReadIntPtr(b, RVA_AI + i * 8);
				if (ai != IntPtr.Zero && Marshal.ReadIntPtr(ai) == vt && Marshal.ReadInt32(ai, 0xf18) == i) Place(i, Marshal.ReadIntPtr(ai, 0xf20));
			}
			if (h != IntPtr.Zero)
			{
				me = Marshal.ReadInt32(h, 0x40);
				if (me >= 0 && me < MAX_AI) Place(me, Marshal.ReadIntPtr(h, 0x48));
				IntPtr mine = Marshal.ReadIntPtr(h, 0x18);
				if (mine != IntPtr.Zero && Marshal.ReadIntPtr(mine) == vt) One(px, level, me, true, mine, Marshal.ReadIntPtr(h, 0x48), Marshal.ReadByte(h, 0x58) != 0, dt);
			}
			for (int i = 0; i < MAX_AI; i++)
			{
				IntPtr ai = Marshal.ReadIntPtr(b, RVA_AI + i * 8);
				if (i == me || ai == IntPtr.Zero || Marshal.ReadIntPtr(ai) != vt || Marshal.ReadInt32(ai, 0xf18) != i) continue;
				One(px, level, i, false, ai, Marshal.ReadIntPtr(ai, 0xf20), (uint)Marshal.ReadInt32(ai, 0xc34) >= 2, dt);
			}
			s_hits.Clear();
		}

		// also in a replay: the view changes there too
		private static int s_look, s_large, s_medium, s_small; private static float s_told;
		private static void Coats()
		{
			s_look++;
			if (Time.frameCount > s_rush && s_look % EVERY != 0) return;      // right after a caution all cars get their dirt back within a moment
			int large = 0, medium = 0, small = 0; Car mine = null;
			foreach (Car c in s_cars.Values)      // your car first
				if (c.player && c.coat != null) { mine = c; if (c.body == null) c.coat.Drop(); else c.coat.Tick(); }
			for (int i = 0; i < MAX_AI; i++)
			{
				Car c;      // another car first each time, so all get their turn
				if (!s_cars.TryGetValue((i + s_look / EVERY * 7) % MAX_AI, out c) || c.coat == null || c == mine) continue;
				if (c.body == null) { c.coat.Drop(); continue; }      // the race scene is gone
				c.coat.Tick();
				if (c.coat.Width >= 2048) large++; else if (c.coat.Width >= 1024) medium++; else if (c.coat.Width > 0) small++;
			}
			if (Time.realtimeSinceStartup - s_told < 30f || (large == s_large && medium == s_medium && small == s_small)) return;
			s_told = Time.realtimeSinceStartup; s_large = large; s_medium = medium; s_small = small;
			Entrypoint.Log("dirt coat: " + (large + medium + small) + " other cars are dirty: " + large + " near, " + medium + " farther on the screen, " + small + " out of sight");
		}

		private static void One(MGIPhysXProvider px, int level, int index, bool player, IntPtr ai, IntPtr car, bool pits, float dt)
		{
			if (index < 0 || index >= MAX_AI || ai == IntPtr.Zero || car == IntPtr.Zero) return;
			Car c;
			GameObject root = px.GetCarGameObject(index);
			if (root == null) return;
			if (s_cars.TryGetValue(index, out c) && (c.root != root || ((c.pile != null || c.coat != null) && c.body == null))) { if (s_goesOn) Keep(c); Drop(c); s_cars.Remove(index); c = null; }      // the race was built again
			if (c == null)
			{
				s_cars[index] = c = Make(index, player, root);
				c.left = Next(level);
				if (s_goesOn) Adopt(c);
			}
			if (c.pile == null && c.coat == null) return;                             // neither a nose shape nor a paint map for this body

			// the crew works: the grille is cleaned a moment after they reach the car, or as it leaves after a very short stop
			bool crew = Marshal.ReadInt32(ai, 0xc34) == CREW, left = !crew && c.crew > 0f;
			c.crew = crew ? c.crew + dt : 0f;
			if ((c.crew > 1.5f || left) && c.coat != null) c.coat.CleanNose();
			if ((c.crew > 1.5f || left) && c.pile != null && c.pile.Count > 0)
			{
				if (c.player || s_stops++ == 0) Say(c, "pit stop: " + c.pile.Count + " pieces taken off the nose");
				Clean(c, level);
			}
			if (c.crew > 0f || pits) c.last = -1f;
			if (c.crew > 0f) return;

			float v = Math.Abs(PitRoad.F(car, 0x1420));
			if (!pits) { Soil(c, level, px.GetCarPacket(index), v, dt); Brakes(c, level, index, car, v, dt); }
			if (c.pile == null) return;
			Bend(c);
			if (pits) c.inSite = false; else Wrecks(c, level, index, car, dt);      // pit road can run right beside a wreck

			if (!pits) Draft(c, index, car, v, dt);
			if (!(v > 20f && v < 150f) || c.pile.Count - c.pile.Soil >= Most[level]) return;
			c.left -= v * dt;
			if (c.left > 0f) return;
			c.left = Next(level);
			c.pile.Add(DebrisPile.ROAD);
			Show(c);
			if (c.player || !s_said) { s_said = true; Say(c, "piece " + (c.pile.Count - c.pile.Soil) + " of up to " + Most[level]); }
		}

		// 0 = paved or in the air, 1 = grass, 2 = sand or dirt, 3 = the road of a dirt track (the game's own surface numbers, PhysType.SurfaceType)
		internal static int Ground(PhysType.LWheelPacket w)
		{
			if ((w.wheel_flags & 4) == 0) return 0;
			switch ((int)w.surface)
			{
				case 10: case 11: case 20: case 21: return 1;
				case 1: case 2: case 3: case 13: case 15: case 23: case 25: return 2;
				case 6: return 3;
				default: return 0;
			}
		}

		// wheels on grass, sand or dirt throw soil on the nose
		private static void Soil(Car c, int level, PhysType.LCarPacket p, float v, float dt)
		{
			if (p == null || !(v < 150f)) return;
			int grass = 0, dirt = 0, track = 0;
			for (int i = 0; i < 4; i++)
			{
				int g = Ground(i == 0 ? p.wheel_lf : i == 1 ? p.wheel_rf : i == 2 ? p.wheel_lr : p.wheel_rr);
				if (g == 1) grass++; else if (g == 2) dirt++; else if (g == 3) track++;
			}
			float m = v * dt * 0.25f;
			if (grass + dirt > 0)
			{
				if (c.off <= 0f) c.soilWas = c.pile == null ? 0 : c.pile.Soil;
				c.off += v * dt; c.offEnd = 0f;
			}
			else if (c.off > 0f && (c.offEnd += dt) > 1f)
			{
				if (c.player && c.off > 5f) Say(c, "off the pavement for " + c.off.ToString("0") + " m: " + (c.pile == null ? "" : Math.Max(0, c.pile.Soil - c.soilWas) + " bits of soil, " + c.pile.Soil + " on the nose; ")
					+ (c.coat == null ? "no paint map for this body" : "dirt on the car: grille " + (c.coat.Nose * 100f).ToString("0") + "%, rest " + (c.coat.Rest * 100f).ToString("0") + "%"));
				c.off = 0f;
			}
			if (v >= 7f && c.coat != null && grass + dirt + track > 0) c.coat.Add(level, m * (grass + dirt + track * DIRT_TRACK), grass >= dirt + track);
			if (c.pile == null || (c.coat != null && c.coat.OnClay)) return;      // at Bristol the crust is on the paint, no loose clods in another colour
			if (c.pile.Soil >= MostSoil[level]) c.soil = 0f;                 // full: nothing is saved up for later
			if (v < 7f || c.pile.Soil >= MostSoil[level] || grass + dirt + track == 0) return;
			c.soil += m * (grass + dirt + track * DIRT_TRACK);
			bool more = false;
			while (c.soil >= SoilMetres[level] && c.pile.Soil < MostSoil[level])
			{
				c.soil -= SoilMetres[level] * (0.7f + 0.6f * (float)s_rnd.NextDouble()); more = true;
				c.pile.Add(grass >= dirt + track ? DebrisPile.GRASS : DebrisPile.DIRT);
			}
			if (more) Show(c);
		}

		// how hard this car brakes, from the speed it loses beyond what the air and the engine take. More than the brakes can do = it hit something
		private static void Brakes(Car c, int level, int index, IntPtr car, float v, float dt)
		{
			float was = c.last; c.last = v;
			if (c.coat == null || c.dirtTrack || was < 0f || !(v > 8f && was < 150f) || dt <= 0f || dt > 0.3f) return;      // dt: after a hitch or a pause the time is not right
			float a = (was - v) / dt, brakes = a - 1.2f - 0.0004f * v * v;
			if (!(brakes > 0.5f) || a > 16f) return;
			if (c.off > 0f || s_hits.ContainsKey(index)) return;                      // grass and walls slow it too
			float vx = PitRoad.F(car, 0xcc), vz = PitRoad.F(car, 0xd4), fx = PitRoad.F(car, 0xa0), fz = PitRoad.F(car, 0xa8);
			if (!(Math.Abs(vx * fz - vz * fx) < 0.2f * (vx * fx + vz * fz))) return;      // sliding (more than 11 degrees) or rolling back
			float heat = v * brakes * dt;
			c.heat += heat; c.coat.Brake(level, heat);
			if (!c.player || c.coat.Dust < c.told + 0.1f) return;
			c.told = c.coat.Dust;
			Say(c, "brake dust " + (c.told * 100f).ToString("0") + "% on lap " + s_lap + " (braking " + (c.heat / 1000f).ToString("0.0") + " kJ/kg since this car was made)");
		}

		private static void Place(int i, IntPtr car)
		{
			if (car == IntPtr.Zero) return;
			s_x[i] = PitRoad.F(car, 0xac); s_z[i] = PitRoad.F(car, 0xb4); s_here[i] = true;
		}

		private static void Draft(Car c, int index, IntPtr car, float v, float dt)
		{
			bool tucked = false;
			if (v > DRAFT_SPEED && c.pile.Loose > 0)
			{
				float x = PitRoad.F(car, 0xac), z = PitRoad.F(car, 0xb4), fx = PitRoad.F(car, 0xa0), fz = PitRoad.F(car, 0xa8), l = (float)Math.Sqrt(fx * fx + fz * fz);
				if (l > 0.1f)
					for (int i = 0; i < MAX_AI && !tucked; i++)
					{
						if (i == index || !s_here[i]) continue;
						float dx = s_x[i] - x, dz = s_z[i] - z, ahead = (dx * fx + dz * fz) / l;
						tucked = ahead > DRAFT_NEAR && ahead < DRAFT_FAR && Math.Abs(dx * fz - dz * fx) / l < DRAFT_SIDE;
					}
			}
			if (!tucked)
			{
				// a short wobble out of line does not start it all over
				c.tucked = Math.Max(0f, c.tucked - dt);
				if (c.tucked <= 0f && c.dropped > 0) { if (c.player) Say(c, "behind another car: " + c.dropped + " loose pieces fell off, " + c.pile.Count + " left on the nose"); c.dropped = 0; }
				return;
			}
			if (c.tucked <= 0f) c.drop = 1.5f + 1.5f * (float)s_rnd.NextDouble();
			c.tucked = Math.Min(1f, c.tucked + dt);
			c.drop -= dt;
			if (c.drop > 0f) return;
			c.drop = 1f + 2f * (float)s_rnd.NextDouble();
			if (!c.pile.DropLoose()) return;
			c.dropped++;
			if (c.pile.Count > 0) Show(c); else if (c.go != null) c.go.SetActive(false);
		}

		// ------------------------------------------------------------------ wrecks
		private static void Hook()
		{
			s_hooked = true;
			System.Reflection.MethodInfo sum = AccessTools.Method(typeof(CautionSummaryController), "update_rows");
			if (sum == null) Entrypoint.Log("grille debris: caution summary not found - pit stops in the skipped laps are not seen");
			else new Harmony("h5.grilledebris.caution").Patch(sum, null, new HarmonyMethod(typeof(GrilleDebris), "AfterSummary"));
			System.Reflection.MethodInfo m = AccessTools.Method(typeof(CarCollisionNotifier), "OnCollisionEnter");
			if (m == null) { Entrypoint.Log("grille debris: contact reports not found - wrecks are seen by sliding cars only"); return; }
			new Harmony("h5.grilledebris").Patch(m, null, new HarmonyMethod(typeof(GrilleDebris), "AfterContact"));
		}

		// Unity's contact report of every car, main thread
		private static void AfterContact(CarCollisionNotifier __instance, Collision __0)
		{
			if (s_errors > 3 || s_badHits > 3 || H5Horsepower.Horsepower.Debris <= 0) return;
			try
			{
				float f = __0.impulse.magnitude, old;
				if (!(f >= TOUCH)) return;
				int i = __instance.GetCarIndex();
				if (!s_hits.TryGetValue(i, out old) || f > old) s_hits[i] = f;
			}
			catch (Exception ex) { s_badHits++; Entrypoint.Log("grille debris: contact report failed: " + ex.Message); }
		}

		// ------------------------------------------------------------------ cautions
		// the caution summary is on the screen: the game has just asked for the same list
		private static void AfterSummary()
		{
			if (s_errors > 3 || s_badList > 3 || H5Horsepower.Horsepower.Debris <= 0) return;
			try
			{
				PhysType.YFLeaderboard l;
				PhysDLL.YFGetLeaderboard(out l);
				if (l.e == null) return;
				s_pitted.Clear();
				for (int i = 0; i < l.cnt && i < l.e.Length; i++)
					if (l.e[i].action_summary == PhysType.YellowFlagCarActionSummary.Pitted) { string d = Driver(l.e[i].car); if (d != null) s_pitted.Add(d); }
				int seen = 0; bool me = false;
				foreach (Car c in s_cars.Values)      // on the car right away, whether the game builds the race again before or after this screen
					if (c.driver != null && s_pitted.Contains(c.driver))
					{
						if (c.coat != null) c.coat.CleanNose();
						if (c.pile != null && c.pile.Count > 0) Clean(c, H5Horsepower.Horsepower.Debris);
						seen++; me |= c.driver == "*player";
					}
				if (s_pitted.Count != s_listed) { s_listed = s_pitted.Count; Entrypoint.Log("dirt coat: caution summary: " + s_pitted.Count + " drivers pitted" + (me ? ", you too" : "") + ", intake cleaned on " + seen + " cars" + (seen < s_pitted.Count ? ", the others when the game has built them" : "")); }
			}
			catch (Exception ex) { s_badList++; Entrypoint.Log("grille debris: caution summary failed: " + ex.Message); }
		}

		private static string Driver(int index)
		{
			CarList l = CarList.GetGlobal();
			if (l == null || index < 0 || index >= l.Count()) return null;
			CarEntry e = l[index];
			if (e == null) return null;
			return e.IsPlayerCar() ? "*player" : string.IsNullOrEmpty(e.driver_name) ? null : e.driver_name + "|" + e.passport.appearance_id;      // the same name can be in two classes
		}

		private static void Keep(Car c)
		{
			if (c.driver == null) return;
			bool dirt = c.coat != null && (c.coat.Nose > 0f || c.coat.Rest > 0f || c.coat.Dust > 0f), bits = c.pile != null && c.pile.Count > 0;
			if (!dirt && !bits) return;                               // what is kept from before stays, it was not on this car yet
			Kept k = new Kept(); k.mesh = c.meshName;
			if (dirt) k.coat = c.coat.State();
			if (bits) k.pile = c.pile;
			if (s_pitted.Contains(c.driver)) { k.pile = null; if (dirt) k.coat[0] = 0f; }      // the crew cleaned the grille
			s_kept[c.driver] = k;
		}

		private static void Carried()
		{
			int pitted = 0;
			foreach (string d in s_pitted) if (s_kept.ContainsKey(d)) pitted++;
			if (s_kept.Count > 0) Entrypoint.Log("dirt coat: the race goes on after a caution: dirt kept for " + s_kept.Count + " cars, " + pitted + " of them pitted" + (s_pitted.Count == 0 ? " (list comes with the summary screen)" : ""));
			// s_pitted stays until the green flag (Forget): the summary may have come already, and Adopt still needs it
		}

		private static void Forget() { s_kept.Clear(); s_pitted.Clear(); s_listed = 0; }

		// the driver's dirt on the car the game has just made
		private static void Adopt(Car c)
		{
			Kept k;
			if (c.driver == null || !s_kept.TryGetValue(c.driver, out k)) return;
			s_kept.Remove(c.driver);
			bool pitted = s_pitted.Contains(c.driver);      // the summary came after Keep and before this car was there (test 16: 1 pitted, 0 cleaned)
			if (k.coat != null && c.coat != null) { c.coat.Restore(k.coat); c.told = c.coat.Dust; if (pitted) c.coat.CleanNose(); s_rush = Time.frameCount + 60; }
			if (pitted) Entrypoint.Log("dirt coat: " + (c.player ? "your car" : c.driver) + ": intake cleaned, pitted under the caution");
			else if (k.pile != null && c.pile != null && k.mesh == c.meshName) { c.pile = k.pile; Show(c); }
		}

		private static void Wrecks(Car c, int level, int index, IntPtr car, float dt)
		{
			float x = PitRoad.F(car, 0xac), z = PitRoad.F(car, 0xb4), vx = PitRoad.F(car, 0xcc), vz = PitRoad.F(car, 0xd4), fx = PitRoad.F(car, 0xa0), fz = PitRoad.F(car, 0xa8), hit;
			float v2 = vx * vx + vz * vz;
			if (float.IsNaN(x + z + v2 + fx + fz)) return;
			if (s_hits.TryGetValue(index, out hit)) { c.touch = s_now - c.touchAt > 3f ? hit : Math.Max(c.touch, hit); c.touchAt = s_now; }

			// this car is wrecking: sideways at 25 mph or more, or a hard hit
			bool slide = v2 > 121f && v2 < 22500f && Math.Abs(Math.Atan2(vx * fz - vz * fx, vx * fx + vz * fz)) * 57.3 > SLIDE;
			if (slide || hit >= HIT) Mark(index, x, z);

			// through a site: counted when the car is out of it (or after 3 s), so a contact on the way is known
			Site at = null;
			foreach (Site s in s_sites)
			{
				if (s.cars == 1 && (s.who & (1UL << index)) != 0) continue;      // its own slide, nobody else in it
				float dx = s.x - x, dz = s.z - z;
				if (dx * dx + dz * dz < SITE_R * SITE_R && (at == null || s.cars > at.cars)) at = s;
			}
			if (at != null && v2 > 100f)
			{
				if (!c.inSite) { c.inSite = true; c.enter = s_now; c.visit = 0f; c.near = 0; }
				c.near = Math.Max(c.near, at.cars);
			}
			if (!c.inSite) return;
			c.visit += dt;
			if (at != null && v2 > 100f && c.visit < 3f) return;
			c.inSite = false;
			if (s_now - c.award < 20f) return;                            // one wreck, not one award for each of its sites
			c.award = s_now;
			bool touched = c.touchAt >= c.enter - 0.5f;                   // in the wreck, not a bump on the way to it
			int n = touched ? s_rnd.Next(3, 6) : s_rnd.Next(0, 3) + (c.near > 2 ? 1 : 0);
			if (level > 1) n += n > 0 ? 1 : 0;
			n = Math.Min(n, Most[level] + EXTRA - (c.pile.Count - c.pile.Soil));
			for (int i = 0; i < n; i++) c.pile.Add(DebrisPile.WRECK);
			if (n > 0) Show(c);
			if (c.player) Say(c, "through a wreck (" + c.near + (c.near == 1 ? " car" : " cars") + "), " + (touched ? "contact " + (c.touch / 1000f).ToString("0.0") + " kN s" : "no contact") + ": " + Math.Max(0, n) + " pieces, " + c.pile.Count + " on the nose");
		}

		private static void Mark(int index, float x, float z)
		{
			foreach (Site s in s_sites)
			{
				float dx = s.x - x, dz = s.z - z;
				if (dx * dx + dz * dz > SITE_GAP * SITE_GAP) continue;
				if ((s.who & (1UL << index)) == 0) { s.who |= 1UL << index; s.cars++; }
				s.last = s_now;
				return;
			}
			if (s_sites.Count >= MAX_SITES)
			{
				int old = 0;
				for (int i = 1; i < s_sites.Count; i++) if (s_sites[i].last < s_sites[old].last) old = i;
				s_sites.RemoveAt(old);
			}
			Site n = new Site(); n.x = x; n.z = z; n.last = s_now; n.cars = 1; n.who = 1UL << index;
			s_sites.Add(n);
		}

		// the car's damage values now; the pieces are moved with the dents when they change
		private static void Bend(Car c)
		{
			if (c.blend == null) return;
			bool changed = false;
			for (int l = 0; l < 3; l++)
				for (int k = 0; k < Nose.ZONES; k++)
				{
					float v = c.blend.DebugGetBlendForSphere((CarBlendShape)k, (CarDamageLevel)l);
					if (Math.Abs(v - c.blends[l][k]) > 0.004f) { c.blends[l][k] = v; changed = true; }
				}
			if (!changed) return;
			c.bend = c.nose.Bend(c.blends);
			if (c.pile.Count > 0) Show(c);
		}

		// random around the setting's distance, never two at once and never a very long wait
		private static float Next(int level) { return Metres[level] * Math.Max(0.15f, Math.Min(2.5f, (float)-Math.Log(1.0 - s_rnd.NextDouble()))); }

		private static Car Make(int index, bool player, GameObject root)
		{
			Car c = new Car(); c.driver = Driver(index); c.index = index; c.player = player; c.root = root;
			MeshFilter found = null;
			foreach (MeshFilter f in root.GetComponentsInChildren<MeshFilter>(true)) if (f.name == "Body_LOD0") { found = f; break; }
			Mesh m = found == null ? null : found.sharedMesh;
			c.meshName = m == null ? null : m.name + "|" + m.vertexCount;
			c.body = found == null ? null : found.GetComponent<MeshRenderer>();
			c.dirtTrack = AiMistakes.Dirt();
			c.coat = DirtCoat.For(root, c.body, m, player, delegate(string what) { Say(c, what); });
			Nose nose = m == null || c.body == null ? null : Nose.Find(m.name, m.vertexCount);
			if (nose == null)
			{
				string what = m == null ? "no body found" : m.name + " (" + m.vertexCount + " points)";
				if (s_unknown.Add(what)) Say(c, "no nose shape for " + what + ", " + (c.coat == null ? "this car stays clean" : "dirt on the paint only"));
				return c;
			}
			c.blend = root.GetComponentInChildren<CarBlender>(true);
			c.nose = nose; c.pile = new DebrisPile(nose, s_rnd.Next());
			c.blends = new float[][] { new float[Nose.ZONES], new float[Nose.ZONES], new float[Nose.ZONES] };
			c.bend = nose.Bend(c.blends);
			if (player) Say(c, "on (" + Labels[H5Horsepower.Horsepower.Debris] + ") for " + m.name + (c.blend == null ? ", damage not known" : ""));
			return c;
		}

		private static void Show(Car c)
		{
			if (s_mat == null && !MakeMaterial()) { c.pile = null; return; }
			if (c.go == null)
			{
				c.go = new GameObject(Name);
				c.go.layer = c.body.gameObject.layer;
				c.go.transform.SetParent(c.body.transform, false);
				c.mesh = new Mesh(); c.mesh.name = Name; c.mesh.MarkDynamic();
				c.go.AddComponent<MeshFilter>().sharedMesh = c.mesh;
				c.mine = c.go.AddComponent<MeshRenderer>();
				c.mine.sharedMaterial = s_mat;
				c.mine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
				c.mine.enabled = c.body.enabled;
				LODGroup g = c.go.AddComponent<LODGroup>();                       // not drawn on cars far away
				g.SetLODs(new LOD[] { new LOD(0.012f, new Renderer[] { c.mine }) });
			}
			float[] p = c.pile.Bent(c.bend); List<float> t = c.pile.Uv;
			int n = p.Length / 3;
			Vector3[] v = new Vector3[n]; Vector2[] uv = new Vector2[n]; int[] tri = new int[n];
			for (int i = 0; i < n; i++) { v[i] = new Vector3(p[i * 3], p[i * 3 + 1], p[i * 3 + 2]); uv[i] = new Vector2(t[i * 2], t[i * 2 + 1]); tri[i] = i; }
			c.mesh.Clear();
			c.mesh.vertices = v; c.mesh.uv = uv; c.mesh.triangles = tri;
			c.mesh.RecalculateNormals(); c.mesh.RecalculateBounds();
			c.go.GetComponent<LODGroup>().RecalculateBounds();
			c.go.SetActive(true);
		}

		private static bool MakeMaterial()
		{
			Shader s = Shader.Find("Standard");
			if (s == null) s = Shader.Find("Legacy Shaders/Diffuse");
			if (s == null) { Entrypoint.Log("grille debris: no shader found - part is off"); s_errors = 99; return false; }
			Texture2D t = new Texture2D(DebrisPile.TEX, DebrisPile.TEX, TextureFormat.RGB24, true);
			byte[] b = DebrisPile.Picture();
			Color32[] px = new Color32[DebrisPile.TEX * DebrisPile.TEX];
			for (int i = 0; i < px.Length; i++) px[i] = new Color32(b[i * 3], b[i * 3 + 1], b[i * 3 + 2], 255);
			t.SetPixels32(px); t.wrapMode = TextureWrapMode.Clamp; t.Apply(true, true); t.name = Name;
			s_mat = new Material(s); s_mat.name = Name; s_mat.mainTexture = t;
			if (s_mat.HasProperty("_Glossiness")) s_mat.SetFloat("_Glossiness", 0.25f);
			t.hideFlags = s_mat.hideFlags = HideFlags.HideAndDontSave;              // stays when the game clears unused things between scenes
			Entrypoint.Log("grille debris: material made (" + s.name + ")");
			return true;
		}

		private static void Clean(Car c, int level)
		{
			c.pile.Clear(); c.left = Next(level); c.inSite = false; c.tucked = 0f; c.dropped = 0; c.soil = c.off = 0f;
			if (c.go != null) c.go.SetActive(false);
		}

		private static void Drop(Car c)
		{
			if (c.coat != null) c.coat.Drop();
			if (c.go != null) UnityEngine.Object.Destroy(c.go);
			if (c.mesh != null) UnityEngine.Object.Destroy(c.mesh);
		}

		private static void DropAll()
		{
			foreach (Car c in s_cars.Values) Drop(c);
			s_cars.Clear(); s_sites.Clear(); s_hits.Clear(); s_said = false; s_stops = 0; s_now = 0f;
		}

		private static void Say(Car c, string what) { Entrypoint.Log("grille debris: " + (c.player ? "your car" : "car " + c.index) + ": " + what); }
	}
}
