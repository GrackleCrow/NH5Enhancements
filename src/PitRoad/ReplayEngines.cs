// NH5 Enhancements - engines and tires in a Caution Replay (2026-12-27 tester).
//
// The game turns its own engines off while the race is paused, and the replay runs in the pause. So the cars nearest to the camera get their sound from the game's own recordings: exhaust and engine,
// one steady loop for each engine speed (the two around the recorded speed mixed and tuned to it), the roar of a car going by, and screaming tires while it slides.
// First version (test31): exhaust only. It was in the tester's clip, but nearly all below 400 Hz, and the tester did not hear it: so the engine, the roar and more volume came to it.
// Read from the player's own bank files, played past the game's mixers, as loud as its Effects Volume. A sound always gets only KEEP seconds more, so nothing is left running whatever happens.
using System;
using System.IO;
using UnityEngine;

namespace H5PitRoad
{
	internal static class ReplayEngines
	{
		private const string CARS = "vehicles_cup", ROAD = "surfaces"; private const int VOICES = 5; private const float LOUD = 0.4f, KEEP = 0.4f, FAR = 260f;
		private const float EXHAUST = 0.5f, ENGINE = 1f, ROAR = 0.7f, SCREAM = 0.55f;
		private static readonly int[] s_exh = { 2005, 3001, 3998, 5002, 5999, 7004, 8008, 9005 }, s_eng = { 2003, 3002, 4001, 5000, 5999, 7005, 8004, 8504 };
		private const int R = 8, AIR = 16, TAR = 17, DIRT = 18, ALL = 19;                          // 0..7 exhaust, 8..15 engine
		private static TirePop.Part[] s_loops;
		private sealed class Voice { public int car = -1; public float volume, gas, scream, metres = -1f, bend = 1f; public readonly FMOD.Channel[] ch = new FMOD.Channel[ALL]; public readonly bool[] on = new bool[ALL]; }
		private static readonly Voice[] s_v = new Voice[VOICES];
		private static bool s_tried, s_have; private static int s_rate, s_said; private static float s_top, s_most;

		internal static void Ready()
		{
			Stop(); s_said = 0; s_top = s_most = 0f; if (s_tried) return;
			s_tried = true;
			try
			{
				s_loops = new TirePop.Part[ALL];
				for (int i = 0; i < R; i++) { s_loops[i] = TirePop.P(CARS, "cup_01_exh_up_" + s_exh[i].ToString("00000") + "_mono", 1f, 1f); s_loops[R + i] = TirePop.P(CARS, "cup_01_eng_up_" + s_eng[i].ToString("00000") + "_mono", 1f, 1f); }
				s_loops[AIR] = TirePop.P(CARS, "nascar_passby_01_away_highfreq_loop_02a", 1f, 1f); s_loops[TAR] = TirePop.P(ROAD, "sfc_skid_tarm_05a", 1f, 1f); s_loops[DIRT] = TirePop.P(ROAD, "sfc_dirt_skid_01_01", 1f, 1f);
				string dir = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(typeof(UnityEngine.Object).Assembly.Location)), "StreamingAssets/PC/FMOD");
				int n = TirePop.Load(Path.Combine(dir, CARS + ".assets.bank"), CARS, s_loops), m = TirePop.Load(Path.Combine(dir, ROAD + ".assets.bank"), ROAD, s_loops); FMOD.SPEAKERMODE mode; int raw;
				s_have = n > 0 && FMODUnity.RuntimeManager.LowlevelSystem.getSoftwareFormat(out s_rate, out mode, out raw) == FMOD.RESULT.OK && s_rate > 0;
				for (int i = 0; i < VOICES; i++) s_v[i] = new Voice();
				Entrypoint.Log("replay engines: " + n + " of 17 engine sounds and " + m + " of 2 tire sounds found" + (s_have ? "" : ", no engines"));
			}
			catch (Exception ex) { s_have = false; Entrypoint.Log("replay engines: not available: " + ex); }
		}

		internal static void Cut() { foreach (Voice v in s_v) if (v != null) { v.metres = -1f; v.bend = 1f; } }      // another camera, the same moment
		internal static void Stop()
		{
			if (s_most > 0f) { Entrypoint.Log("replay engines: that clip: " + s_top.ToString("0") + " rpm at most, loudest " + s_most.ToString("0.00")); s_top = s_most = 0f; }
			foreach (Voice v in s_v) if (v != null) { for (int i = 0; i < ALL; i++) if (v.on[i]) Out(v, i); v.car = -1; v.volume = v.gas = v.scream = 0f; v.metres = -1f; v.bend = 1f; }
		}

		// every picture of the replay. where / way = the cars now and how they move, rpm / gas / slide = theirs, still = the camera stands, zoom = its opening angle, speed = of the replay, dt = real time, moved = replay time since the last picture
		internal static void Play(Transform cam, int cars, Func<int, Vector3> where, Func<int, Vector3> way, Func<int, float> rpm, Func<int, float> gas, Func<int, float> slide, bool still, float zoom, float speed, float dt, float moved)
		{
			if (!s_have || cam == null || dt <= 0f) return;
			float near = Mathf.Clamp(zoom / 50f, 0.3f, 1f); Vector3 eye = cam.position, right = cam.right;                  // a zoomed picture is a near one
			for (int n = 0; n < VOICES; n++)
			{
				Voice v = s_v[n];
				if (v.car >= cars || (v.car >= 0 && v.volume < 0.004f && Rank(v.car, cars, where, eye) >= VOICES)) { for (int i = 0; i < ALL; i++) if (v.on[i]) Out(v, i); v.car = -1; }
				if (v.car < 0) { v.car = Next(cars, where, eye); v.volume = v.scream = 0f; v.metres = -1f; v.bend = 1f; if (v.car >= 0) v.gas = Mathf.Clamp01(gas(v.car)); }
				if (v.car < 0) continue;
				Vector3 to = where(v.car) - eye; float d = to.magnitude, turn = rpm(v.car), soft = 1f - Mathf.Exp(-9f * dt), slip = slide(v.car);
				if (turn > s_top) s_top = turn;
				float want = d > FAR || Rank(v.car, cars, where, eye) >= VOICES ? 0f : LOUD * TirePop.EffectsSet / (1f + Mathf.Max(0f, d * near - 10f) / 35f);
				v.volume = Mathf.Lerp(v.volume, want, soft); v.gas = Mathf.Lerp(v.gas, turn < 700f ? 0f : 0.6f + 0.4f * Mathf.Clamp01(gas(v.car)), soft); v.scream = Mathf.Lerp(v.scream, Math.Abs(slip), soft);
				if (v.volume > s_most) s_most = v.volume;
				if (still && v.metres >= 0f && moved > 0.0001f) v.bend = Mathf.Lerp(v.bend, 343f / (343f + Mathf.Clamp((d - v.metres) / moved, -110f, 110f)), 1f - Mathf.Exp(-14f * dt));      // it comes: higher, it goes: lower
				else if (!still) v.bend = 1f;
				v.metres = d;
				float r = Mathf.Clamp(turn, 1200f, 9900f), pitch = (speed < 1f ? 0.7f : 1f) * v.bend, pan = d > 0.1f ? Mathf.Clamp(Vector3.Dot(to / d, right), -1f, 1f) * 0.6f : 0f, fast = Mathf.Clamp01(way(v.car).magnitude / 75f);
				Mix(v, 0, s_exh, r, v.volume * v.gas * EXHAUST, pitch, pan); Mix(v, R, s_eng, r, v.volume * v.gas * ENGINE, pitch, pan);
				One(v, AIR, v.volume * ROAR * fast * fast, pitch * (0.7f + 0.35f * fast), pan);
				One(v, TAR, slip < 0f ? 0f : v.volume * SCREAM * v.scream, pitch * (0.8f + 0.2f * v.scream), pan); One(v, DIRT, slip < 0f ? v.volume * SCREAM * v.scream : 0f, pitch, pan);
			}
			if (s_said == 0 && s_v[0].volume > 0.02f) { s_said = 1; int all, real; bool on = false; for (int i = 0; i < R; i++) if (s_v[0].on[i] && s_v[0].ch[i].isPlaying(out on) == FMOD.RESULT.OK && on) break; FMODUnity.RuntimeManager.LowlevelSystem.getChannelsPlaying(out all, out real);
				Entrypoint.Log("replay engines: running, nearest car " + s_v[0].car + ", " + s_v[0].metres.ToString("0") + " m, engine " + (on ? "playing" : "NOT playing") + ", " + real + " of " + all + " sounds heard"); }
		}

		private static void Mix(Voice v, int first, int[] at, float rpm, float volume, float pitch, float pan)
		{
			int hi = 0; while (hi < R - 1 && at[hi] < rpm) hi++;
			int lo = Math.Max(0, hi - 1); float part = hi == lo ? 1f : Mathf.Clamp01((rpm - at[lo]) / (at[hi] - at[lo]));
			for (int i = 0; i < R; i++) One(v, first + i, volume * (i == hi ? Mathf.Sqrt(part) : i == lo ? Mathf.Sqrt(1f - part) : 0f), rpm / at[i] * pitch, pan);
		}

		private static void One(Voice v, int i, float volume, float pitch, float pan)
		{
			if (!s_loops[i].ok) return;
			if (volume < 0.002f) { if (v.on[i]) Out(v, i); return; }
			bool playing = false; if (v.on[i] && (v.ch[i].isPlaying(out playing) != FMOD.RESULT.OK || !playing)) v.on[i] = false;
			bool fresh = !v.on[i];
			if (fresh)
			{
				FMOD.ChannelGroup g; FMOD.System low = FMODUnity.RuntimeManager.LowlevelSystem; low.getMasterChannelGroup(out g); uint length;
				if (low.playSound(s_loops[i].sound, g, true, out v.ch[i]) != FMOD.RESULT.OK) return;
				v.on[i] = true; v.ch[i].setMode(FMOD.MODE.LOOP_NORMAL); v.ch[i].setLoopCount(-1); v.ch[i].setPriority(20);
				if (s_loops[i].sound.getLength(out length, FMOD.TIMEUNIT.PCM) == FMOD.RESULT.OK && length > 1) v.ch[i].setPosition((uint)(UnityEngine.Random.value * (length - 1)), FMOD.TIMEUNIT.PCM);      // not all in step
			}
			v.ch[i].setPitch(pitch); v.ch[i].setVolume(volume); v.ch[i].setPan(pan);
			ulong own, clock;
			if (v.ch[i].getDSPClock(out own, out clock) != FMOD.RESULT.OK || v.ch[i].setDelay(0, clock + (ulong)(KEEP * s_rate), true) != FMOD.RESULT.OK) { v.ch[i].stop(); v.on[i] = false; return; }
			if (fresh) v.ch[i].setPaused(false);
		}

		// out in a fiftieth of a second: a hard stop clicks
		private static void Out(Voice v, int i)
		{
			ulong own, clock, end; v.on[i] = false; FMOD.Channel c = v.ch[i];
			if (c.getDSPClock(out own, out clock) != FMOD.RESULT.OK) { c.stop(); return; }
			end = clock + (ulong)(s_rate / 50);
			if (c.addFadePoint(clock, 1f) != FMOD.RESULT.OK || c.addFadePoint(end, 0f) != FMOD.RESULT.OK || c.setDelay(0, end, true) != FMOD.RESULT.OK) c.stop();
		}
		private static int Rank(int car, int cars, Func<int, Vector3> where, Vector3 eye) { float d = (where(car) - eye).sqrMagnitude; int n = 0; for (int i = 0; i < cars; i++) if (i != car && (where(i) - eye).sqrMagnitude < d) n++; return n; }
		private static int Next(int cars, Func<int, Vector3> where, Vector3 eye)
		{
			int best = -1; float d = FAR * FAR;
			for (int i = 0; i < cars; i++)
			{
				float e = (where(i) - eye).sqrMagnitude; if (e >= d) continue;
				bool taken = false; foreach (Voice v in s_v) if (v.car == i) taken = true;
				if (!taken) { best = i; d = e; }
			}
			return best;
		}
	}
}
