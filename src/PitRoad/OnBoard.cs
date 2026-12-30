// NH5 Enhancements - the on-board clip of the Caution Replay (2026-12-28, tester and a video of real on-board shots as candidates):
//   in the car  = low behind the driver's right shoulder: hands, wheel, dash, windshield. The game only builds an interior for the player's car, so the car gets one of its own for the clip,
//                 made by the game's own CreateCockpit; the body is not drawn meanwhile, only its hood (the game's own way for the in-car view). Hands and wheel follow the recorded front wheels.
//   helmet cam  = the driver's eyes, thrown about with the head (HeadMotion.cs);   hood cam = from the foot of the windshield;
//   bumper cam  = from the front or the rear bumper, whichever looks at more trouble, and it changes over in the clip.
// Tester, same day: "Make options, so helmet cam, hood cam, front/rear bumper (it can swap towards the chaos)". Auto = another one each time, the bumper when he is hit from behind.
// Cars without a stock car interior (IndyCar, midget, 1957) keep the camera on the roof instead of the one in the car with an interior or over the hood.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MGI;
using MGI.CarManager;
using UnityEngine;
using UnityEngine.Rendering;

namespace H5PitRoad
{
	internal static partial class CautionReplay
	{
		public static readonly string[] BoardLabels = { "Auto", "In Car", "Helmet Cam", "Hood Cam", "Bumper Cam" }, BoardKeys = { "auto", "incar", "helmet", "hood", "bumper" };
		private static int s_board; internal static int Board { get { return s_board; } }
		internal static void SetBoard(int v) { if (v < 0 || v >= BoardKeys.Length) return; s_board = v; PitRoad.Save(); }
		internal static void ReadBoard(string val) { s_board = Math.Max(0, Array.IndexOf(BoardKeys, val)); }

		private const int ROOF = 0, INSIDE = 1, HELMET = 2, HOOD = 3, BUMPER = 4; private static readonly string[] s_views = { "roof", "in car", "helmet cam", "hood cam", "bumper cam" };      // the same numbers as the setting
		private static int s_view, s_lastView, s_inCar = -1; private static bool s_back; private static float s_changed, s_front, s_rear; private static float s_near = -1f, s_yaw; private static Vector3 s_spot, s_look3; private static bool s_viewSet;
		private static GameObject s_cockpit, s_hoodHolder; private static CarInstancePlayer s_hoodDraw, s_player; private static Transform s_hoodOf; private static Camera s_hoodOn; private static bool s_bumped; private static Animator s_arms; private static Material s_mirror;
		private static readonly List<Renderer> s_bodyOff = new List<Renderer>(); private static Camera s_nearOf;
		private static MethodInfo m_hood; private static FieldInfo f_before, f_commands;

		// which camera: backwards when another car runs into his back in the clip, else in the car and over the hood in turn
		private static int ViewFor(int who, float a, float b)
		{
			if (s_board != 0) return s_board;
			int next = s_lastView % 3 + 1;                                                             // in car, helmet, hood
			foreach (Hit h in s_hits)
			{
				float t = h.k / (float)HZ; if (t < a + 0.8f || t > b - 0.3f || h.f < FULL * 0.15f || h.j < 0 || h.i >= s_cars || h.j >= s_cars || (h.i != who && h.j != who)) continue;
				int o = h.i == who ? h.j : h.i; Vector3 at = Quaternion.Inverse(Turn(who, t)) * (At(o, t) - At(who, t));
				if (at.z < -3f && Math.Abs(at.x) < 1.6f) { if (!s_bumped) next = BUMPER; break; }
			}
			s_bumped = next == BUMPER; if (!s_bumped) s_lastView = next; return next;
		}

		private static void Mount(int car, int view)
		{
			Unmount(); s_view = view; s_viewSet = false; if (view == ROOF) return;
			try
			{
				CarList l = CarList.GetGlobal(); CarEntry e = l == null || car < 0 || car >= l.Count() ? null : l[car]; CarInstance ci = e == null || car >= s_xf.Length || s_xf[car] == null ? null : s_xf[car].GetComponentInChildren<CarInstance>(true);
				ICarAppearance a = e == null ? null : CarAppearanceManager.GetCarAppearance(e.passport.appearance_id); if (ci == null || a == null) throw new Exception("no body or no appearance");
				string id = "" + e.passport.appearance_id; bool other = id.StartsWith("default_indycar_") || id.StartsWith("default_midget_") || id.StartsWith("default_gn57_");
				int league = Future() ? 0 : (int)a.league;
				if (view == BUMPER)
				{
					s_front = 2.4f; s_rear = -2.6f; foreach (MeshFilter f in ci.GetComponentsInChildren<MeshFilter>(true)) if (f.name == "Body_LOD0" && f.sharedMesh != null) { Bounds o = f.sharedMesh.bounds; s_rear = Mathf.Clamp(o.min.z, -3.2f, -1.8f); s_front = Mathf.Clamp(o.max.z, 1.8f, 3.2f); break; }
					s_back = Trouble(car, true) > Trouble(car, false); s_changed = s_time; End();
				}
				else if (other) { s_view = ROOF; Entrypoint.Log("caution replay: " + id + " has no stock car interior, camera on the roof"); return; }
				else
				{
					bool truck = league == 2, dirt = league == 3;
					if (view == HOOD) { s_spot = truck ? new Vector3(0.05f, 0.95f, 0.8f) : dirt ? new Vector3(-0.05f, 0.82f, 0.55f) : new Vector3(0.05f, 0.78f, 0.78f); s_look3 = new Vector3(3f, 0f, 0f); }
					else
					{
						s_spot = truck ? new Vector3(0.05f, 0.75f, -0.55f) : dirt ? new Vector3(-0.1f, 0.74f, -0.82f) : new Vector3(0.05f, 0.7f, -0.55f); s_look3 = new Vector3(dirt ? 4f : 2f, -6f, 0f);
						if (view == HELMET) { s_spot = truck ? new Vector3(-0.39f, 0.79f, -0.46f) : dirt ? new Vector3(-0.48f, 0.71f, -0.69f) : new Vector3(-0.39f, 0.74f, -0.46f); s_look3 = new Vector3(7f, 0f, 0f); }
						Inside(ci, a, league);
					}
				}
				s_inCar = car; s_viewSet = true; s_dashLooks = 30; Camera c = Cam();
				if (c != null) { s_nearOf = c; s_near = c.nearClipPlane; }
				Entrypoint.Log("caution replay: on board: " + s_views[s_view] + ", " + id + ", league " + league + (s_cockpit != null ? ", " + s_bodyOff.Count + " parts of the body hidden, hood " + (s_hoodDraw != null ? "drawn" : "NOT found") + ", arms " + (s_arms != null ? "moving" : "NOT found") : ""));
			}
			catch (Exception ex) { Unmount(); s_view = ROOF; Entrypoint.Log("caution replay: camera " + s_views[view] + " not possible, on the roof: " + ex); }
		}
		private static bool Future() { return MGI.Types.LazySingleton<GameYearManager>.Instance.IsFutureYearActive(); }
		private static Camera Cam() { RaceCameras.RaceCameraPackage p = RaceCameras.RaceCameraPackage.Instance; return p == null ? null : p.GetCamera(0); }

		private static void Inside(CarInstance ci, ICarAppearance a, int league)
		{
			s_cockpit = CarManager.CreateCockpit(a); if (s_cockpit == null) throw new Exception("no interior");
			s_cockpit.name = "H5ReplayCockpit"; Transform t = s_cockpit.transform; t.SetParent(ci.transform); t.localPosition = new Vector3(0f, 0f, league == 1 ? -0.105f : 0f); t.localRotation = Quaternion.identity;      // CarGraphicalObjectCreator does the same
			foreach (SteeringWheelController w in s_cockpit.GetComponentsInChildren<SteeringWheelController>(true)) w.enabled = false;      // it would follow the player's own wheel
			int seen = 0; foreach (MeshRenderer r in s_cockpit.GetComponentsInChildren<MeshRenderer>(true)) if (r.enabled && r.gameObject.activeInHierarchy) seen++;
			if (seen < 8) throw new Exception("the interior has only " + seen + " parts");
			DriverDashUniform u = s_cockpit.GetComponentInChildren<DriverDashUniform>(); if (u != null) try { u.SetUniform(a.uniform); } catch (Exception ex) { Entrypoint.Log("caution replay: driver's suit: " + ex.Message); }
			foreach (Animator m in s_cockpit.GetComponentsInChildren<Animator>(true)) if (m.name == "DriverAnimation" && m.gameObject.activeInHierarchy && m.runtimeAnimatorController != null) { s_arms = m; m.cullingMode = AnimatorCullingMode.AlwaysAnimate; m.enabled = true; }
			foreach (MeshRenderer r in s_cockpit.GetComponentsInChildren<MeshRenderer>(true))
				if (r.name.StartsWith("Mirror"))                                                      // it shows what is behind the player's car
				{
					if (s_mirror == null) { Shader s = Shader.Find("Standard"); if (s != null) { s_mirror = new Material(s); s_mirror.name = "H5Mirror"; s_mirror.color = new Color(0.1f, 0.11f, 0.13f); s_mirror.hideFlags = HideFlags.HideAndDontSave; } }
					if (s_mirror != null) r.sharedMaterial = s_mirror; else r.enabled = false;
				}
			foreach (Renderer r in ci.GetComponentsInChildren<Renderer>(true)) if (r.enabled && !r.transform.IsChildOf(t)) s_bodyOff.Add(r);
			s_player = ci.GetComponentInParent<CarInstancePlayer>(); if (s_player != null) s_player.SetVisibility((CarInstancePlayer.VIS_REQUESTOR)0, false);      // the player's own car shows and hides itself in every picture
			try { Hood(ci); } catch (Exception ex) { DropHood(); Entrypoint.Log("caution replay: hood: " + ex); }
		}

		// the game's own drawing of the hood in the in-car view (it also tells the motion blur how the hood moves); it lives on a switched-off object, so that it does nothing by itself and nobody finds it
		private static void Hood(CarInstance ci)
		{
			Type T = typeof(CarInstancePlayer); if (m_hood == null) { m_hood = AccessTools.Method(T, "draw_hood"); f_before = AccessTools.Field(T, "m_hood_previous_xform"); f_commands = AccessTools.Field(T, "m_hood_motion_vector_commands"); }
			int sub, flap; Material mat, flapMat; Mesh hood = ci.GetHoodSubmesh(out sub, out mat), flaps = ci.SearchForFlapSubmesh(out flap, out flapMat); if (hood == null || mat == null) return;
			s_hoodHolder = new GameObject("H5ReplayHood"); s_hoodHolder.SetActive(false); CarInstancePlayer p = s_hoodHolder.AddComponent<CarInstancePlayer>(); CarBlender b = ci.GetCarBlender(); CarBlender.CarPropertyBlockHandler look = b == null ? null : b.GetCarPropertyBlockHandler(CarLOD.LOD0); if (look == null) { DropHood(); return; }
			b.SetCarProperties(look); if (flap < 0 || flapMat == null) flaps = null;
			object[] set = { "m_ci", ci, "m_transform", ci.transform, "m_hood_mesh", hood, "m_hood_submesh", sub, "m_hood_mat", mat, "m_flap_mesh", flaps, "m_flap_submesh", flap, "m_flap_mat", flapMat, "m_car_blender", b,
				"m_hood_pbh", look, "m_found_hood_components", true, "m_car_number", -1, "m_hood_previous_xform", ci.transform.localToWorldMatrix, "m_hood_motion_vector_commands", new CommandBuffer { name = "H5 hood" } };
			for (int i = 0; i < set.Length; i += 2) AccessTools.Field(T, (string)set[i]).SetValue(p, set[i + 1]);
			s_hoodDraw = p; s_hoodOf = ci.transform;
		}
		private static void DropHood()
		{
			try { CommandBuffer cb = s_hoodDraw == null ? null : f_commands.GetValue(s_hoodDraw) as CommandBuffer; if (cb != null) { if (s_hoodOn != null) s_hoodOn.RemoveCommandBuffer(CameraEvent.BeforeImageEffectsOpaque, cb); cb.Release(); } } catch (Exception ex) { Entrypoint.Log("caution replay: hood not taken off: " + ex.Message); }
			s_hoodDraw = null; s_hoodOf = null; s_hoodOn = null; if (s_hoodHolder != null) UnityEngine.Object.Destroy(s_hoodHolder); s_hoodHolder = null;
		}

		// every picture, after the cars are in their places; false = nothing mounted, the roof it is
		private static bool Ride(float dt)
		{
			if (!s_viewSet || s_inCar != s_who || s_xf[s_who] == null) return false;
			Vector3 at = At(s_who, s_time); Quaternion q = Turn(s_who, s_time); bool cut = s_zoom <= 0f; s_zoom = s_view == INSIDE ? 64f : s_view == HELMET ? 76f : s_view == BUMPER ? 66f : 62f; if (s_view == BUMPER) Swap();
			if (s_cockpit != null && s_view == HELMET) Helmet(cut);
			else if (s_cockpit != null) { Transform t = s_cockpit.transform; s_cam.SetPositionAndRotation(t.TransformPoint(s_spot), t.rotation * Quaternion.Euler(s_look3)); }
			else s_cam.SetPositionAndRotation(at + q * s_spot, q * Quaternion.Euler(s_look3));
			Camera c = Cam(); if (c != null) { if (c != s_nearOf) { DropNear(); s_nearOf = c; s_near = c.nearClipPlane; } c.nearClipPlane = 0.08f; }
			if (s_cockpit == null) return true; Gauges();
			foreach (Renderer r in s_bodyOff) if (r != null) r.enabled = false;
			MGIWheelDrawer.SetWheelsVisible(false, s_who);
			if (s_arms != null)
			{
				float want = Mathf.Clamp(FrontWheels() * 12f, -88f, 88f); s_yaw = cut ? want : Mathf.Lerp(s_yaw, want, 1f - Mathf.Exp(-12f * dt));      // 12 : 1, the picture of the arms goes to 90 degrees each way, right first
				s_arms.Play("Steering", 0, 0.5f - 0.5f * s_yaw / 90f); s_arms.Update(0f);
			}
			if (s_hoodDraw != null && s_hoodOf != null && c != null)
			{
				Matrix4x4 now = s_hoodOf.localToWorldMatrix; CommandBuffer cb = (CommandBuffer)f_commands.GetValue(s_hoodDraw); if (s_hoodOn != null) s_hoodOn.RemoveCommandBuffer(CameraEvent.BeforeImageEffectsOpaque, cb); s_hoodOn = c;
				if (cut) f_before.SetValue(s_hoodDraw, now);
				m_hood.Invoke(s_hoodDraw, new object[] { c }); f_before.SetValue(s_hoodDraw, now);
			}
			return true;
		}
		// how far the front wheels are turned against the rear ones, in degrees, right = plus
		private static float FrontWheels()
		{
			int w = (Step() * MAX + s_who) * 4; Vector3 f = s_wq[w].Convert() * Vector3.right, r = s_wq[w + 2].Convert() * Vector3.right; if (Vector3.Dot(f, r) < 0f) f = -f;
			return Mathf.Clamp(Mathf.Asin(Mathf.Clamp(Vector3.Cross(r, f).y, -1f, 1f)) * Mathf.Rad2Deg, -30f, 30f);
		}
		// how much goes on in front of or behind the car just now and in the next moment: near cars count, sliding, turning and stopping ones far more, and most of all the one that hits that end
		private static float Trouble(int car, bool back)
		{
			float sum = 0f, t = Mathf.Min(s_time + 0.35f, Last - 0.06f); Vector3 me = At(car, t); Quaternion q = Quaternion.Inverse(Turn(car, t));
			for (int i = 0; i < s_cars; i++)
			{
				if (i == car) continue; Vector3 at = q * (At(i, t) - me); float far = at.magnitude; if (far > 70f || (at.z < 0f) != back || Mathf.Abs(at.x) > Mathf.Abs(at.z) * 1.1f + 1.5f) continue;
				Vector3 v = Way(i, t), was = Way(i, t - 0.3f), nose = Turn(i, t) * Vector3.forward; float wild = 0.15f; bool up = (Turn(i, t) * Vector3.up).y > 0.6f; v.y = was.y = nose.y = 0f;
				if (!up) wild += 2f; else if (v.magnitude > 6f) wild += Mathf.Clamp(Vector3.Angle(nose, v) - 8f, 0f, 90f) / 45f;
				wild += Mathf.Clamp(was.magnitude - v.magnitude, 0f, 12f) / 8f; sum += wild * 12f / (12f + far);
			}
			foreach (Hit h in s_hits)
			{
				float k = h.k / (float)HZ; if (Mathf.Abs(k - t) > 0.6f || h.f < FULL * 0.1f || h.j < 0 || h.i >= s_cars || h.j >= s_cars || (h.i != car && h.j != car)) continue;
				Vector3 at = Quaternion.Inverse(Turn(car, k)) * (At(h.i == car ? h.j : h.i, k) - At(car, k)); if ((at.z < 0f) == back && Mathf.Abs(at.z) > 2.5f) sum += 2f;
			}
			return sum;
		}
		private static Vector3 Way(int i, float t) { Vector3 v = (At(i, t + 0.05f) - At(i, t - 0.05f)) * 10f; return v.sqrMagnitude > 16900f ? Vector3.zero : v; }
		// the other bumper when clearly more goes on there; never twice within a second and a half
		private static void Swap()
		{
			if (s_time >= s_changed && s_time - s_changed < 1.5f) return; float here = Trouble(s_who, s_back), there = Trouble(s_who, !s_back); if (there < 0.5f || there < here * 1.5f + 0.2f) return;
			s_back = !s_back; s_changed = s_time; End(); try { MGI.Types.MonoLazySingleton<AtTrackEffects>.Instance.ResetTemporalEffects(0); } catch (Exception) { }      // no smear of the last picture
			Entrypoint.Log("caution replay: bumper cam: now the " + (s_back ? "rear" : "front") + " one (" + there.ToString("0.0") + " against " + here.ToString("0.0") + ")");
		}
		private static void End() { s_spot = s_back ? new Vector3(0f, 0.4f, s_rear - 0.04f) : new Vector3(0f, 0.22f, s_front + 0.04f); s_look3 = new Vector3(s_back ? 1f : 0f, s_back ? 180f : 0f, 0f); }
		private static void DropNear() { if (s_nearOf != null && s_near > 0f) s_nearOf.nearClipPlane = s_near; s_nearOf = null; s_near = -1f; }

		private static void Unmount()
		{
			try { DropGauges(); } catch (Exception ex) { Entrypoint.Log("caution replay: gauges: " + ex.Message); }
			if (s_cockpit != null && s_inCar >= 0) try { MGIWheelDrawer.SetWheelsVisible(true, s_inCar); } catch (Exception ex) { Entrypoint.Log("caution replay: wheels: " + ex.Message); }
			if (s_player != null) s_player.SetVisibility((CarInstancePlayer.VIS_REQUESTOR)0, true);
			s_player = null; DropHood(); foreach (Renderer r in s_bodyOff) if (r != null) r.enabled = true;
			s_bodyOff.Clear(); if (s_cockpit != null) { s_cockpit.SetActive(false); UnityEngine.Object.Destroy(s_cockpit); }
			s_cockpit = null; s_shellOf = null; s_arms = null; DropNear(); s_inCar = -1; s_viewSet = false; s_view = ROOF;
		}
	}
}
