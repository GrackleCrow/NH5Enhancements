// NH5 Enhancements - setting Rival Tags: the tag of a driver who is after you stays up (2026-12-26, tester).
// The game has one nameplate, for the car right ahead of you, and it fades from 5 m on until it is gone at 50 m. Every driver who is after you (the two nearest) gets a copy of it: up to 100 m, at full
// strength until shortly before, whoever is in between, and also behind you when you look back. The copy goes through the same code as the original, so it is the Heat 5 tag or the Classic one as set.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace H5PitRoad
{
	internal static class AfterYouTag
	{
		private const float FAR = 100f, FULL = 88f, STAY = 8f, FADE = 3f; private const int MOST = 2, N = 64;      // m; metres another one must be nearer to take the place; per s
		private sealed class Copy { public CarHat hat; public int car = -1; public float alpha; public bool wanted; }
		private static readonly Copy[] s_copies = new Copy[MOST];
		private static readonly Dictionary<CarHat, float> s_force = new Dictionary<CarHat, float>();      // the alpha a nameplate has to take: copies, and 0 for the original over a car that has a copy
		private static readonly FieldInfo f_hat = AccessTools.Field(typeof(CarHatsController), "m_hat"), f_last = AccessTools.Field(typeof(CarHat), "m_last_car_idx");
		private static MethodInfo m_update, m_alpha;
		private static CarHatsController s_owner; private static int s_errors; private static ulong s_said;
		private static readonly object[] s_arg = new object[1];

		internal static void Hook(Harmony h, MethodInfo update, MethodInfo alpha)
		{
			MethodInfo m = AccessTools.Method(typeof(CarHatsController), "Update"), off = AccessTools.Method(typeof(CarHatsController), "OnDisable");
			if (m == null || off == null || f_hat == null || f_last == null) { Entrypoint.Log("after you tag: nameplates not as expected, off"); return; }
			m_update = update; m_alpha = alpha;
			h.Patch(update, new HarmonyMethod(typeof(AfterYouTag), "BeforeHat"));
			h.Patch(alpha, new HarmonyMethod(typeof(AfterYouTag), "BeforeAlpha"));
			h.Patch(m, null, new HarmonyMethod(typeof(AfterYouTag), "AfterController"));
			h.Patch(off, null, new HarmonyMethod(typeof(AfterYouTag), "Hide"));
		}

		// the game's own nameplate is about to be drawn for this car
		private static void BeforeHat(CarHat __instance, int __0)
		{
			foreach (Copy c in s_copies) if (c != null && ReferenceEquals(c.hat, __instance)) return;
			bool copy = false;
			foreach (Copy c in s_copies) if (c != null && c.wanted && c.car == __0) copy = true;
			if (copy || DirtGone.Hidden(__0)) s_force[__instance] = 0f; else s_force.Remove(__instance);
		}

		private static void BeforeAlpha(CarHat __instance, ref float __0) { float a; if (s_force.Count > 0 && s_force.TryGetValue(__instance, out a)) __0 = a; }

		private static void AfterController(CarHatsController __instance)
		{
			if (s_owner != __instance) { Drop(); s_owner = __instance; s_errors = 0; s_said = 0UL; }
			if (s_errors > 3) return;
			try { Run(__instance); }
			catch (Exception ex) { s_errors++; try { Drop(); } catch (Exception) { } Entrypoint.Log("after you tag failed" + (s_errors > 3 ? " (off for this race)" : "") + ": " + ex); }
		}

		private static void Drop()
		{
			for (int i = 0; i < MOST; i++) { if (s_copies[i] != null && s_copies[i].hat != null) UnityEngine.Object.Destroy(s_copies[i].hat.gameObject); s_copies[i] = null; }
			s_force.Clear();
		}

		private static void Hide()
		{
			foreach (Copy c in s_copies) if (c != null) { c.wanted = false; c.car = -1; c.alpha = 0f; if (c.hat != null && c.hat.gameObject.activeSelf) c.hat.gameObject.SetActive(false); }
			if (s_force.Count > 0) s_force.Clear();
		}

		private static void Run(CarHatsController owner)
		{
			MGIReplayController replay = MGIReplayController.GetGlobal(); MGIPhysXProvider cars = MGIPhysXProvider.GetGlobal(); RaceCameras.RaceCameraPackage cams = RaceCameras.RaceCameraPackage.Instance;
			int me = AiAnger.You; Rigidbody mine = cars == null || me < 0 ? null : cars.GetRigidBody(me);
			Camera cam = cams == null || (int)cams.GetMode() == 1 ? null : cams.GetCamera(0);
			if (H5Horsepower.Horsepower.Tags <= 0 || H5Horsepower.Horsepower.Retaliation <= 0 || (replay != null && replay.IsPlaybackMode()) || mine == null || cam == null
				|| (int)MGI.GameState.GSProxy.playerState.GetSettingsData().carHats == 0) { Hide(); return; }

			// the two nearest who are after you
			int a = -1, b = -1; float da = 0f, db = 0f; Vector3 at = mine.transform.position;
			for (int i = 0; i < N; i++)
			{
				if (i == me || !AiAnger.After(i)) continue;
				Rigidbody r = cars.GetRigidBody(i); if (r == null) continue;
				float d = Vector3.Distance(r.transform.position, at); if (!(d < FAR)) continue;
				foreach (Copy c in s_copies) if (c != null && c.wanted && c.car == i) d -= STAY;
				if (a < 0 || d < da) { b = a; db = da; a = i; da = d; } else if (b < 0 || d < db) { b = i; db = d; }
			}
			foreach (Copy c in s_copies) if (c != null) c.wanted = c.car >= 0 && (c.car == a || c.car == b);
			Want(owner, a); Want(owner, b);

			CarHat own = f_hat.GetValue(owner) as CarHat; int original = own == null ? -1 : (int)f_last.GetValue(own);
			foreach (Copy c in s_copies)
			{
				if (c == null || c.hat == null || c.car < 0) continue;
				Rigidbody r = cars.GetRigidBody(c.car); float d = r == null ? FAR : Vector3.Distance(r.transform.position, at);
				bool seen = r != null && cam.WorldToScreenPoint(r.transform.position).z > 0.5f;      // in front of the camera
				c.alpha = Mathf.MoveTowards(c.alpha, c.wanted ? Mathf.InverseLerp(FAR, FULL, d) : 0f, Time.unscaledDeltaTime * FADE);
				if (!c.wanted && original == c.car) c.alpha = 0f;                                    // the game's own tag takes over in the same place
				if (!c.wanted && c.alpha <= 0f) { c.car = -1; seen = false; }
				if (c.hat.gameObject.activeSelf != seen) c.hat.gameObject.SetActive(seen);
				if (!seen) continue;
				s_force[c.hat] = c.alpha;
				s_arg[0] = c.car; m_update.Invoke(c.hat, s_arg);                                     // name, position, place in the picture; RivalTags and ClassicTag follow
				s_arg[0] = c.alpha; m_alpha.Invoke(c.hat, s_arg);
				if ((s_said & (1UL << c.car)) == 0UL) { s_said |= 1UL << c.car; Entrypoint.Log("after you tag: " + RivalTags.NameOf(c.car) + " (car " + c.car + "), " + d.ToString("0") + " m away"); }
			}
		}

		private static void Want(CarHatsController owner, int car)
		{
			if (car < 0) return;
			int free = -1;
			for (int i = 0; i < MOST; i++)
			{
				if (s_copies[i] != null && s_copies[i].hat == null) s_copies[i] = null;
				if (s_copies[i] != null && s_copies[i].car == car) return;
				if (free < 0 && (s_copies[i] == null || s_copies[i].car < 0)) free = i;
			}
			if (free < 0) return;                                                               // the last one is still fading
			if (s_copies[free] == null)
			{
				CarHat hat = f_hat.GetValue(owner) as CarHat;
				if (hat == null || !hat.gameObject.activeInHierarchy) return;
				GameObject g = UnityEngine.Object.Instantiate(hat.gameObject, hat.transform.parent, false); g.name = "H5AfterYou";
				for (int i = g.transform.childCount - 1; i >= 0; i--) { GameObject k = g.transform.GetChild(i).gameObject; if (k.name.StartsWith("H5", StringComparison.Ordinal)) { k.SetActive(false); UnityEngine.Object.Destroy(k); } }      // copies get their own
				s_copies[free] = new Copy { hat = g.GetComponent<CarHat>() };
			}
			s_copies[free].car = car; s_copies[free].alpha = 0f; s_copies[free].wanted = true;
		}
	}
}
