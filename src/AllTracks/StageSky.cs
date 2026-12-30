// The skies of the later stages (2026-12-29, tester). The game loads the skies of practice, qualifying and the first stage with the track, and those of all stages only on
// the way from qualifying to the race (TimeOfDayToggle.Preload). A track that is loaded straight into the race, as after the fan vote, never gets them: at the first stage break the game asks for a sky that is not there,
// throws in the middle of its step to the restart and stays black. Here a sky that is missing is loaded at that moment, behind the game's own black fade.
using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace H5AllTracks
{
	internal static class StageSky
	{
		private static FieldInfo s_loaded; private static MethodInfo s_name; private static int s_errors;

		internal static void Install(Harmony h)
		{
			s_loaded = AccessTools.Field(typeof(MGIPhysicsPrefabWarehouse), "m_loaded_skyboxes"); s_name = AccessTools.Method(typeof(MGIPhysicsPrefabWarehouse), "get_sky_package_name");
			MethodInfo make = AccessTools.Method(typeof(MGIPhysicsPrefabWarehouse), "InstantiateRaceSkyBox");
			if (s_loaded == null || s_name == null || make == null) { Entrypoint.Log("stage sky: not everything found in the game"); return; }
			h.Patch(make, new HarmonyMethod(typeof(StageSky), "BeforeSky")); Entrypoint.Log("stage sky: hooked");
		}

		private static void BeforeSky(MGIPhysicsPrefabWarehouse __instance, ref int __1)
		{
			try
			{
				Transform[] all = s_loaded.GetValue(__instance) as Transform[]; if (all == null || (__1 >= 0 && __1 < all.Length && all[__1] != null)) return;
				if (__1 >= 0 && __1 < all.Length)
				{
					string name = "PhysicsPrefabs/" + s_name.Invoke(s_name.IsStatic ? null : __instance, new object[] { __1 }); all[__1] = Resources.Load<Transform>(name);
					if (s_errors < 8) Entrypoint.Log("stage sky: " + name + " was not loaded: " + (all[__1] != null ? "loaded now" : "not found")); if (all[__1] != null) return;
				}
				for (int i = 0; i < all.Length; i++) if (all[i] != null) { if (s_errors++ < 8) Entrypoint.Log("stage sky: sky " + __1 + " is not to be had, " + i + " instead"); __1 = i; return; }
			}
			catch (Exception ex) { if (s_errors++ < 8) Entrypoint.Log("stage sky: failed: " + ex); }
		}
	}
}
