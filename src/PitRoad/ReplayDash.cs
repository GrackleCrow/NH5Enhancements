// The gauges in the car of an on-board clip (2026-12-28, tester). The needles and numbers of an interior ask the game for the player's car (ADashGauge.get_focus_car_packet), which
// stands still while the replay runs. During the clip they get the recorded engine speed, gear and speed of the car they are in. Temperatures and fuel stay the player's: they are not recorded.
using System;
using System.Reflection;
using HarmonyLib;
using PhysType;
using UnityEngine;

namespace H5PitRoad
{
	internal static partial class CautionReplay
	{
		private static readonly float[] s_rpm = new float[CAP * MAX]; private static readonly sbyte[] s_gear = new sbyte[CAP * MAX];
		private static readonly LCarPacket s_dash = new LCarPacket(); private static bool s_dashOn; private static int s_dashLooks;

		private static void InstallDash(Harmony h)
		{
			MethodInfo m = AccessTools.Method(typeof(MGI.Dash.ADashGauge), "get_focus_car_packet"); if (m == null) { Entrypoint.Log("caution replay: gauges not found, they show your car"); return; }
			h.Patch(m, new HarmonyMethod(typeof(CautionReplay), "BeforeGauge"));
		}
		private static bool BeforeGauge(ref LCarPacket __result) { if (!s_dashOn) return true; __result = s_dash; return false; }

		// every picture of a clip with an interior
		private static void Gauges()
		{
			int at = Step() * MAX + s_who; s_dash.rpm = s_turn[at]; s_dash.ui_damage_redline_adjusted_rpm = s_rpm[at]; s_dash.throttle = s_gas[at]; s_dash.gear = s_gear[at]; s_dash.speed = Way(s_who, s_time).magnitude; s_dashOn = true;
			if (s_dashLooks <= 0 || --s_dashLooks > 25) return;                                         // its own Start has to run first
			foreach (DigitalDash d in s_cockpit.GetComponentsInChildren<DigitalDash>(true))
				foreach (string part in new[] { "m_digital_dash_cam", "m_digital_dash_canvas" }) { FieldInfo f = AccessTools.Field(typeof(DigitalDash), part); GameObject g = f == null ? null : f.GetValue(d) as GameObject; if (g != null && !g.activeSelf) g.SetActive(true); }
		}
		// the screen of a digital dash listens to the game's cameras; it must not be asked any more once it is gone
		private static void DropGauges()
		{
			s_dashOn = false; if (s_cockpit == null) return; MGIGameMaster gm = MGIGameMaster.TryGlobal(); MethodInfo told = AccessTools.Method(typeof(DigitalDash), "cb_notify_camera_change"); if (gm == null || told == null) return;
			foreach (DigitalDash d in s_cockpit.GetComponentsInChildren<DigitalDash>(true)) gm.CameraChangedEvent -= (Action<int, CamTypeProperties>)Delegate.CreateDelegate(typeof(Action<int, CamTypeProperties>), d, told);
		}
	}
}
