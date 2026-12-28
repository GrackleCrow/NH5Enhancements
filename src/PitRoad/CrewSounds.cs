// The sounds of the pit stop after a Caution Replay (2026-12-27: the tester's clip was silent there). The scene's clips call AnimationSoundPlayer.Play("impact_loosen01") and so on, which goes through the game's
// mixer, and that is quiet while the race is paused. So for our scene the same recordings go straight to the output, as TirePop.Hit does it. Read from the player's own banks; how loud each is comes from the
// scene's own (unused) sound sources.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace H5PitRoad
{
	internal static class CrewSounds
	{
		private const string A = "Raceday Bank";
		private static readonly TirePop.Part[] s_parts =
		{
			TirePop.P(A, "car_in", 1f, 0.7f), TirePop.P(A, "impact_loosen01", 1f, 0.3f), TirePop.P(A, "impact_loosen02", 1f, 0.3f), TirePop.P(A, "impact_tighten01", 1f, 0.3f), TirePop.P(A, "impact_tighten02", 1f, 0.3f),
			TirePop.P(A, "AI_1_eng_idle", 1f, 0.15f), TirePop.P(A, "jack_car_up", 1f, 0.1f), TirePop.P(A, "jack_car_drop", 1f, 0.1f), TirePop.P(A, "wheel_on01", 1f, 0.15f), TirePop.P(A, "wheel_on02", 1f, 0.2f),
			TirePop.P(A, "trolley_jack_floor", 1f, 1f), TirePop.P(A, "jack_lever_push03", 1f, 1f)
		};
		private static readonly TirePop.Part[] s_air = { TirePop.P(A, "pitstop_ambient", 1f, 1f) };      // the place itself; in the bank of the long ones
		private static bool s_tried; private static int s_have, s_played;
		private static readonly List<FMOD.Channel> s_on = new List<FMOD.Channel>();
		internal static Transform Scene;                                                            // our scene; every other one keeps the game's way

		internal static void Install(Harmony h)
		{
			MethodInfo m = AccessTools.Method(typeof(AnimationSoundPlayer), "play", new Type[] { typeof(string), typeof(int) });
			if (m != null) h.Patch(m, new HarmonyMethod(typeof(CrewSounds), "BeforePlay")); else Entrypoint.Log("sounds of the pit stop: the game's player not found");
		}

		internal static void Ready()
		{
			s_played = 0; if (s_tried) return; s_tried = true;
			try
			{
				System.Diagnostics.Stopwatch t = System.Diagnostics.Stopwatch.StartNew(); string dir = Path.Combine(Application.streamingAssetsPath, "PC/FMOD");
				s_have = TirePop.Load(Path.Combine(dir, A + ".assets.bank"), A, s_parts) + TirePop.Load(Path.Combine(dir, A + ".streams.bank"), A, s_air);
				Entrypoint.Log("pit stop sounds: " + s_have + " of " + (s_parts.Length + 1) + " found [" + t.ElapsedMilliseconds + " ms]");
			}
			catch (Exception ex) { Entrypoint.Log("pit stop sounds not available: " + ex); }
		}

		private static bool BeforePlay(AnimationSoundPlayer __instance, string __0, int __1)
		{
			try
			{
				if (Scene == null || s_have == 0 || !__instance.transform.IsChildOf(Scene)) return true;
				foreach (TirePop.Part[] all in new TirePop.Part[][] { s_parts, s_air })
					foreach (TirePop.Part p in all)
					{
						if (p.name != __0) continue;
						if (!p.ok) return true;
						FMOD.System low = FMODUnity.RuntimeManager.LowlevelSystem; FMOD.ChannelGroup g; low.getMasterChannelGroup(out g); FMOD.Channel c;
						FMOD.RESULT r = low.playSound(p.sound, g, true, out c);
						if (r == FMOD.RESULT.OK) { if (__1 > 0) c.setPosition((uint)__1, FMOD.TIMEUNIT.MS); c.setVolume(p.volume * TirePop.EffectsSet); c.setPriority(0); r = c.setPaused(false); s_on.Add(c); }
						if (s_played++ < 4 || r != FMOD.RESULT.OK) Entrypoint.Log("pit stop sounds: " + __0 + ": " + r);
						return false;
					}
			}
			catch (Exception ex) { Scene = null; Entrypoint.Log("pit stop sounds: " + ex); }
			return true;
		}

		internal static void Stop() { Scene = null; foreach (FMOD.Channel c in s_on) try { c.stop(); } catch (Exception) { } s_on.Clear(); }
	}
}
