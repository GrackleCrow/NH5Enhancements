// NH5 Enhancements - the bang of a tire that goes (2026-12-26 tester).
//
// The game has no such sound: "TIRE_BLOWN" is only the spotter. So it is put together from recordings the game has in its FMOD banks: two bangs of the failing engine (slowed down), two hard
// suspension hits for the thump, and gravel for the pieces of rubber. They are read from the player's own bank files, nothing of the game is copied into this plugin.
// Instead of that a file of the player's own is used when there is one: H5TrackLoader/sounds/tire_blow.wav (.mp3, .ogg). tire_flap there = a loop while you drive on a flat.
// tools/Nascar15Sounds gets both out of the player's own NASCAR '15.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace H5PitRoad
{
	internal static class TirePop
	{
		internal struct Part { public string bank, name; public float pitch, volume; public FMOD.Sound sound; public bool ok; }
		private static readonly Part[] s_parts =
		{
			P("vehicles_cup", "failure_engine_01a_regioned_mono_38", 0.5f, 0.9f), P("vehicles_cup", "failure_engine_01a_regioned_mono_07", 0.75f, 0.55f),
			P("vehicles_misc", "susp_imp_lrg_06", 0.75f, 1f), P("vehicles_misc", "susp_imp_lrg_16", 1.1f, 0.6f), P("surfaces", "sfc_grav_kup_lrg_007", 0.7f, 0.5f)
		};
		private const float LOUD = 0.8f, FAR = 70f;      // FAR = metres from which another car's tire is not heard any more
		private static bool s_tried, s_ready, s_busOk, s_own;
		private static FMOD.Sound s_file;
		private static FMOD.Studio.Bus s_bus;

		internal static Part P(string bank, string name, float pitch, float volume) { return new Part { bank = bank, name = name, pitch = pitch, volume = volume }; }
		private static void Say(string what) { Entrypoint.Log("tire sound: " + what); }

		// before the race gets going, so nothing has to be read when the tire goes
		internal static void Ready()
		{
			if (s_tried) return;
			s_tried = true;
			try
			{
				string dir = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(typeof(UnityEngine.Object).Assembly.Location)), "StreamingAssets/PC/FMOD");
				string mine = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(typeof(UnityEngine.Object).Assembly.Location))), "H5TrackLoader/sounds"), own = Own(mine, "tire_blow"), flap = Own(mine, "tire_flap");
				if (flap != null)
				{
					FMOD.RESULT r = FMODUnity.RuntimeManager.LowlevelSystem.createSound(flap, FMOD.MODE.CREATESAMPLE | FMOD.MODE._2D | FMOD.MODE.LOOP_NORMAL, out s_flap);
					FMOD.SPEAKERMODE sm; int raw;
					s_hasFlap = r == FMOD.RESULT.OK && FMODUnity.RuntimeManager.LowlevelSystem.getSoftwareFormat(out s_rate, out sm, out raw) == FMOD.RESULT.OK && s_rate > 0;
					if (s_hasFlap && !flap.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)) Blend(s_flap);
					Say("sounds/" + Path.GetFileName(flap) + (s_hasFlap ? ": used while you drive on a flat" : ": " + r));
				}
				if (own != null)
				{
					FMOD.RESULT r = FMODUnity.RuntimeManager.LowlevelSystem.createSound(own, FMOD.MODE.CREATESAMPLE | FMOD.MODE._2D | FMOD.MODE.LOOP_OFF, out s_file);
					s_own = s_ready = r == FMOD.RESULT.OK;
					Say("sounds/" + Path.GetFileName(own) + (s_own ? ": used" : ": " + r + ", the game's sounds instead"));
					if (s_own) return;
				}
				int have = 0;
				foreach (string bank in new[] { "vehicles_cup", "vehicles_misc", "surfaces" }) have += Load(Path.Combine(dir, bank + ".assets.bank"), bank, s_parts);
				s_ready = have > 0;
				Say(have + " of " + s_parts.Length + " parts found in the game's sound banks" + (s_ready ? "" : ": no sound"));
			}
			catch (Exception ex) { Say("not available: " + ex); }
		}

		// the player's own recording of that name, null = none
		internal static string Own(string dir, string name)
		{
			foreach (string e in new[] { "", ".wav", ".mp3", ".ogg" }) if ((e != "" || Path.HasExtension(name)) && File.Exists(Path.Combine(dir, name + e))) return Path.Combine(dir, name + e);
			return null;
		}
		// a recording that was not made as a loop: its last 60 ms fade into what comes before the loop's start, so it goes round without a click
		private static void Blend(FMOD.Sound s)
		{
			FMOD.SOUND_TYPE t; FMOD.SOUND_FORMAT f; int ch, bits; uint len; float rate; int prio;
			if (s.getFormat(out t, out f, out ch, out bits) != FMOD.RESULT.OK || f != FMOD.SOUND_FORMAT.PCM16 || ch < 1 || s.getLength(out len, FMOD.TIMEUNIT.PCM) != FMOD.RESULT.OK || s.getDefaults(out rate, out prio) != FMOD.RESULT.OK) return;
			int n = (int)(rate * 0.06f), all = (int)len; if (n < 1 || all < n * 6) return;
			IntPtr p, q; uint a, b; if (s.@lock(0, len * 2 * (uint)ch, out p, out q, out a, out b) != FMOD.RESULT.OK) return;
			try
			{
				if (a < len * 2 * (uint)ch) return;
				short[] x = new short[all * ch]; Marshal.Copy(p, x, 0, x.Length);
				for (int i = 0; i < n; i++) for (int c = 0; c < ch; c++) { int e = (all - n + i) * ch + c; float k = (i + 1f) / n; x[e] = (short)(x[e] * (1f - k) + x[i * ch + c] * k); }
				Marshal.Copy(x, 0, p, x.Length);
			}
			finally { s.unlock(p, q, a, b); }
			s.setLoopPoints((uint)n, FMOD.TIMEUNIT.PCM, len - 1, FMOD.TIMEUNIT.PCM);
		}

		// a bank file is a small header and then an FSB5 block: 60 bytes, sample headers, names, data
		internal static int Load(string file, string bank, Part[] parts)
		{
			if (!File.Exists(file)) { Say("no " + file); return 0; }
			long at = -1; uint length = 0; int count = 0; List<string> names = new List<string>();
			using (FileStream f = File.OpenRead(file))
			{
				byte[] d = new byte[(int)Math.Min(f.Length, 1 << 20)]; int n = 0, r;
				while (n < d.Length && (r = f.Read(d, n, d.Length - n)) > 0) n += r;
				for (int i = 0; i + 64 < n && at < 0; i++) if (d[i] == 'F' && d[i + 1] == 'S' && d[i + 2] == 'B' && d[i + 3] == '5') at = i;
				if (at < 0) { Say(bank + ": no sounds inside"); return 0; }
				int p = (int)at, head = BitConverter.ToInt32(d, p + 4) == 0 ? 64 : 60, samples = BitConverter.ToInt32(d, p + 12), table = BitConverter.ToInt32(d, p + 16), data = BitConverter.ToInt32(d, p + 20);
				count = BitConverter.ToInt32(d, p + 8);
				long start = p + (long)head + samples;
				if (count <= 0 || count > 5000 || samples < 0 || table <= 0 || data <= 0 || start + table > n || at + head + samples + table + (long)data > f.Length) { Say(bank + ": not as expected"); return 0; }
				length = (uint)(head + samples + table + data);
				for (int i = 0; i < count; i++)
				{
					int o = (int)start + BitConverter.ToInt32(d, (int)start + 4 * i), e = o;
					if (o < start || o >= start + table) { names.Add(""); continue; }
					while (e < start + table && d[e] != 0) e++;
					names.Add(Encoding.ASCII.GetString(d, o, e - o));
				}
			}
			List<int> want = new List<int>();
			foreach (Part q in parts) if (q.bank == bank && names.IndexOf(q.name) >= 0) want.Add(names.IndexOf(q.name));
			if (want.Count == 0) { Say(bank + ": none of the sounds in it"); return 0; }
			want.Sort();
			FMOD.CREATESOUNDEXINFO x = new FMOD.CREATESOUNDEXINFO();
			x.cbsize = Marshal.SizeOf(typeof(FMOD.CREATESOUNDEXINFO)); x.fileoffset = (uint)at; x.length = length; x.suggestedsoundtype = FMOD.SOUND_TYPE.FSB; x.inclusionlistnum = want.Count;
			GCHandle list = GCHandle.Alloc(want.ToArray(), GCHandleType.Pinned);
			FMOD.Sound all; FMOD.RESULT res;
			try
			{
				x.inclusionlist = list.AddrOfPinnedObject();
				res = FMODUnity.RuntimeManager.LowlevelSystem.createSound(file, FMOD.MODE.CREATESAMPLE | FMOD.MODE._2D | FMOD.MODE.LOOP_OFF, ref x, out all);
			}
			finally { list.Free(); }
			if (res != FMOD.RESULT.OK) { Say(bank + ": " + res); return 0; }
			int got = 0;
			for (int i = 0; i < parts.Length; i++)
				if (parts[i].bank == bank && names.IndexOf(parts[i].name) >= 0 && all.getSubSound(names.IndexOf(parts[i].name), out parts[i].sound) == FMOD.RESULT.OK) { parts[i].ok = true; got++; }
			return got;
		}

		// into the game's effects, so the Effects Volume setting and the pause menu count
		internal static FMOD.ChannelGroup Group()
		{
			FMOD.ChannelGroup g;
			if (!s_busOk)
			{
				FMOD.Studio.System sys = FMODUnity.RuntimeManager.StudioSystem;
				if (sys.getBus("bus:/SUB_MASTER/SFX_Post", out s_bus) == FMOD.RESULT.OK) { s_bus.lockChannelGroup(); sys.flushCommands(); s_busOk = true; }
			}
			if (s_busOk && s_bus.getChannelGroup(out g) == FMOD.RESULT.OK) return g;
			s_busOk = false;      // looked for again next time
			FMODUnity.RuntimeManager.LowlevelSystem.getMasterChannelGroup(out g);
			return g;
		}

		private static FMOD.Sound s_flap; private static FMOD.Channel s_flapCh; private static bool s_hasFlap, s_flapping; private static int s_rate, s_flapBad;
		private const float FLAP = 0.45f, KEEP = 0.4f;

		// 2026-12-26 tester. Ten times a second in a race: your car, v = its speed in m/s. The sound always gets only KEEP seconds more, so it ends by itself when
		// the race stops, pauses or is left (no more steps, nobody to stop it)
		internal static void Flap(bool flat, float v)
		{
			if (!s_hasFlap || (!flat && !s_flapping)) return;
			try
			{
				bool on = false;
				if (s_flapping && (s_flapCh.isPlaying(out on) != FMOD.RESULT.OK)) on = false;
				if (!flat || !(v > 2f))      // new tires, or he stands
				{
					if (on) s_flapCh.stop();
					if (s_flapping && !flat) Say("flapping ends");
					if (!flat) s_flapping = false;
					return;
				}
				if (!on)
				{
					if (FMODUnity.RuntimeManager.LowlevelSystem.playSound(s_flap, Group(), true, out s_flapCh) != FMOD.RESULT.OK) return;
					s_flapCh.setPriority(1);
					if (!s_flapping) Say("flapping" + (s_busOk ? "" : ", effects bus not found"));
					s_flapping = true;
				}
				s_flapCh.setVolume(FLAP * Math.Min(1f, v / 25f)); s_flapCh.setPitch(Math.Min(1.3f, 0.55f + v / 70f));
				ulong own, clock;
				if (s_flapCh.getDSPClock(out own, out clock) != FMOD.RESULT.OK || s_flapCh.setDelay(0, clock + (ulong)(KEEP * s_rate), true) != FMOD.RESULT.OK) { s_flapCh.stop(); if (++s_flapBad > 20) { s_hasFlap = false; Say("flapping: no end time, off"); } return; }      // lost: again in 0.1 s
				if (!on) s_flapCh.setPaused(false);
			}
			catch (Exception ex) { s_hasFlap = false; Say("flapping failed, off now: " + ex); }
		}

		// the hits in a Caution Replay (2026-12-27: silent twice; the game turns its vehicle sounds off while the race is paused). So the game's own recordings go straight to the output,
		// past all of its mixers, as loud as its Effects Volume says
		private const string Metal = "destruction";
		private static readonly Part[] s_hits =
		{
			P(Metal, "imp_metalmix_small_01a_mono", 1f, 0.6f), P(Metal, "imp_metalmix_small_04a_mono", 1f, 0.6f), P(Metal, "imp_metalmix_small_07a_mono", 1f, 0.6f),
			P(Metal, "imp_metalmix_medium_01a_mono", 1f, 0.8f), P(Metal, "imp_metalmix_medium_03a_mono", 1f, 0.8f), P(Metal, "imp_metalmix_medium_04a_mono", 1f, 0.8f),
			P(Metal, "imp_metalmix_large_01a_mono", 1f, 1f), P(Metal, "imp_metalmix_large_04a_mono", 1f, 1f), P(Metal, "imp_metalmix_large_07a_mono", 1f, 1f)
		};
		private static bool s_hitsTried; private static int s_hitsHave, s_hitNo, s_hitSaid; private static float s_effectsSet = 1f, s_hitAt, s_hitLast;

		internal static float EffectsSet { get { return s_effectsSet; } }
		internal static void HitsReady()
		{
			s_hitSaid = 0;
			try
			{
				System.Reflection.MethodInfo m = HarmonyLib.AccessTools.Method(typeof(MGI.AudioSystem.MGIMixerManager), "get_volume_from_settings");
				if (m != null) s_effectsSet = UnityEngine.Mathf.Clamp01(Convert.ToSingle(m.Invoke(null, new object[] { MGI.AudioSystem.Mixer.EFFECTS })));
			}
			catch (Exception ex) { Say("effects volume not read: " + ex.Message); }
			if (s_hitsTried) return;
			s_hitsTried = true;
			try
			{
				string dir = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(typeof(UnityEngine.Object).Assembly.Location)), "StreamingAssets/PC/FMOD");
				s_hitsHave = Load(Path.Combine(dir, Metal + ".assets.bank"), Metal, s_hits); Say("replay: " + s_hitsHave + " of " + s_hits.Length + " crash sounds found");
			}
			catch (Exception ex) { Say("replay: crash sounds not available: " + ex); }
		}

		// force 0..1, metres from the camera
		internal static void Hit(float force, float metres, float pitch)
		{
			if (s_hitsHave == 0) return;
			float now = UnityEngine.Time.unscaledTime; if (now - s_hitAt < 0.12f && force <= s_hitLast * 1.5f) return;      // cars that rub: not a machine gun
			s_hitAt = now; s_hitLast = force;
			int size = force < 0.15f ? 0 : force < 0.45f ? 1 : 2, i = size * 3 + s_hitNo++ % 3; if (!s_hits[i].ok) return;
			float loud = s_hits[i].volume * (0.35f + 0.65f * force) * s_effectsSet / (1f + Math.Max(0f, metres - 15f) / 60f);
			FMOD.System low = FMODUnity.RuntimeManager.LowlevelSystem; FMOD.ChannelGroup g; low.getMasterChannelGroup(out g);
			FMOD.Channel c; FMOD.RESULT r = low.playSound(s_hits[i].sound, g, true, out c); bool on = false;
			if (r == FMOD.RESULT.OK) { c.setPitch(pitch); c.setVolume(loud); c.setPriority(0); r = c.setPaused(false); c.isPlaying(out on); }
			if (s_hitSaid++ < 6) Say("replay: hit, force " + force.ToString("0.00") + ", " + metres.ToString("0") + " m, volume " + loud.ToString("0.00") + " (Effects Volume " + s_effectsSet.ToString("0.00") + "): " + r + (on ? ", playing" : ", NOT playing"));
		}

		// metres = how far away it goes, 0 = your own
		internal static void Play(float metres)
		{
			if (!s_ready || !(metres < FAR)) return;
			try
			{
				float near = 1f - metres / FAR, loud = LOUD * (metres > 0f ? 0.8f * near * near : 1f);
				FMOD.ChannelGroup g = Group();
				if (s_own)
				{
					FMOD.Channel o; FMOD.RESULT r = FMODUnity.RuntimeManager.LowlevelSystem.playSound(s_file, g, true, out o);
					if (r == FMOD.RESULT.OK) { o.setVolume(loud); o.setPriority(0); o.setPaused(false); }
					Say((metres > 0f ? "a tire " + metres.ToString("0") + " m away" : "yours") + ", own file: " + r + (s_busOk ? "" : ", effects bus not found"));
					return;
				}
				FMOD.Channel[] c = new FMOD.Channel[s_parts.Length]; bool[] on = new bool[c.Length]; int n = 0;
				for (int i = 0; i < c.Length; i++)
				{
					if (!s_parts[i].ok || FMODUnity.RuntimeManager.LowlevelSystem.playSound(s_parts[i].sound, g, true, out c[i]) != FMOD.RESULT.OK) continue;
					c[i].setPitch(s_parts[i].pitch); c[i].setVolume(s_parts[i].volume * loud); c[i].setPriority(0); on[i] = true; n++;
				}
				for (int i = 0; i < c.Length; i++) if (on[i]) c[i].setPaused(false);
				Say(metres > 0f ? "a tire " + metres.ToString("0") + " m away, " + n + " parts" : "yours, " + n + " parts" + (s_busOk ? "" : ", effects bus not found"));
			}
			catch (Exception ex) { s_ready = false; Say("failed, off now: " + ex); }
		}
	}
}
