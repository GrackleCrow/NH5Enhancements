// Cars that are squeezed or hit in a wreck stay down.
// 2026-12-27, a mod tester; tester's clip (Talladega): a car pinned at the wall is thrown up and tumbles through the air.
// How it happens: Unity's PhysX works out the contacts of a step (Physics.Simulate), and the game hands the result to its own car physics as it is (PxObject.UpdatePXObject). The car bodies are
// rigid boxes that cannot crumple, so a car wedged between others, or with its nose under one, gets the whole push as speed: up, over, or round at up to 11 rad/s.
// Here, between the two: in a step in which a car touches another car or a wall, that step may not leave it going away from the track faster than UP, tipping faster than TIP or turning faster than
// TURN, unless it was doing so before. What it had from elsewhere (the lift of AI Blowovers, a tumble that has begun) is left alone, and so is everything along the track. After a landing: at most HOP.
// Offline only: online every player's game has to work out the same.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MGI.CarManager;
using UnityEngine;

namespace H5PitRoad
{
	internal static class CrashLift
	{
		public static readonly string[] Labels = { "On", "Off" }, Keys = { "low", "stock" };
		private const float UP = 1.5f, HOP = 3f, TIP = 0.6f, TURN = 4.5f;      // m/s, m/s, rad/s, rad/s
		private sealed class Car { public Rigidbody rb; public int num; public bool known, touch, ground; public GameObject by; public Vector3 v, w, n = Vector3.up; public float quiet, rest = float.NaN; public int n0; public Flight fly; }
		private static readonly Dictionary<MonoBehaviour, Car> s_cars = new Dictionary<MonoBehaviour, Car>();      // PxObject, a class of the game's own
		private static FieldInfo f_rb; private static bool s_offline; private static int s_frame = -1, s_set, s_errors, s_said, s_mask, s_held;

		internal static int Setting { get { return s_set; } }
		internal static void Set(int v) { if (v < 0 || v >= Keys.Length) return; s_set = v; PitRoad.Save(); }
		internal static void Read(string val) { s_set = Math.Max(0, Array.IndexOf(Keys, val)); }
		internal static void Reset() { s_set = 0; }

		internal static void Install(Harmony h)
		{
			Type px = AccessTools.TypeByName("PxObject"); if (px == null) { Say("the game's car bodies not found, left alone"); return; }
			MethodInfo hit = AccessTools.Method(px, "queue_collision"), step = AccessTools.Method(px, "UpdatePXObject"); f_rb = AccessTools.Field(px, "m_rb");
			if (hit == null || step == null || f_rb == null) { Say("the game's contact step is not as expected, left alone"); return; }
			h.Patch(hit, null, new HarmonyMethod(typeof(CrashLift), "AfterContact"));
			h.Patch(step, new HarmonyMethod(typeof(CrashLift), "BeforeUpdate"));
		}

		private static bool Offline() { if (s_frame != Time.frameCount) { s_frame = Time.frameCount; s_offline = !MGIOptionsHub.IsMultiplayer(); } return s_offline; }

		private static Car Of(MonoBehaviour p)
		{
			Car c; if (s_cars.TryGetValue(p, out c)) return c;
			List<MonoBehaviour> gone = new List<MonoBehaviour>(); foreach (MonoBehaviour o in s_cars.Keys) if (o == null) gone.Add(o);
			if (gone.Count > 0 && gone.Count == s_cars.Count) { if (s_held > 0) Say("held down " + s_held + " times in all"); s_held = s_said = s_errors = 0; }      // the field is built again
			foreach (MonoBehaviour o in gone) s_cars.Remove(o);
			s_mask = LayerMask.GetMask("Terrain");
			CarCollisionNotifier n = p.GetComponent<CarCollisionNotifier>();
			c = new Car { rb = f_rb.GetValue(p) as Rigidbody, num = n == null ? -1 : n.GetCarIndex() }; s_cars[p] = c; return c;
		}

		// for every contact of a step, also those that go on
		private static void AfterContact(MonoBehaviour __instance, Collision __0)
		{
			if (s_set != 0 || s_errors > 3 || !Offline()) return;
			try
			{
				GameObject g = __0.gameObject; if (g == null) return;
				Car c = Of(__instance);
				if ((s_mask & 1 << g.layer) != 0) { c.ground = true; return; }
				c.touch = true; c.by = g;
			}
			catch (Exception ex) { Bad(ex); }
		}

		// after the contacts are worked out, before the game takes the result over
		private static void BeforeUpdate(MonoBehaviour __instance)
		{
			if (s_set != 0 || s_errors > 3 || !Offline()) return;
			try
			{
				Car c = Of(__instance); if (c.rb == null) return;
				Vector3 v = c.rb.velocity, w = c.rb.angularVelocity;
				if (c.known && (c.touch || c.ground)) Hold(c, ref v, ref w);
				if (c.known) Fly(c, ref v, ref w);
				c.v = v; c.w = w; c.known = true; c.touch = c.ground = false; c.by = null; if (c.quiet > 0f) c.quiet -= 1f / 60f;
			}
			catch (Exception ex) { Bad(ex); }
		}

		private static void Hold(Car c, ref Vector3 v, ref Vector3 w)
		{
			if (!Finite(v) || !Finite(w)) return;
			RaycastHit hit; if (Physics.Raycast(c.rb.position + Vector3.up, Vector3.down, out hit, 40f, s_mask, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.5f) c.n = hit.normal; Vector3 n = c.n;      // away from the track, not straight up: the banking
			float up = Vector3.Dot(v, n), most = Math.Max(Vector3.Dot(c.v, n), c.touch ? UP : HOP), over = up - most;
			if (over > 0.05f) { v -= n * over; c.rb.velocity = v; } else over = 0f;
			float tip = 0f, turn = 0f;
			if (c.touch)
			{
				float yaw = Vector3.Dot(w, n), was = Vector3.Dot(c.w, n); Vector3 lean = w - n * yaw; float rate = lean.magnitude, mostTip = Math.Max((c.w - n * was).magnitude, TIP), mostTurn = Math.Max(Math.Abs(was), TURN);
				if (rate > mostTip + 0.02f) { tip = rate; lean *= mostTip / rate; }
				if (Math.Abs(yaw) > mostTurn + 0.02f) { turn = yaw; yaw = Math.Sign(yaw) * mostTurn; }
				if (tip > 0f || turn != 0f) { w = lean + n * yaw; c.rb.angularVelocity = w; }
			}
			if (over < 1f && tip < 1.5f && turn == 0f) return;                                       // too little to speak of
			s_held++; if (c.quiet > 0f || s_said >= 80) return; c.quiet = 2f; s_said++;
			CarCollisionNotifier other = c.by == null ? null : c.by.GetComponent<CarCollisionNotifier>();
			Say("car " + c.num + (c.touch ? other != null ? " and car " + other.GetCarIndex() : " and the wall" : " landing") + ": up " + up.ToString("0.0") + " -> " + (up - over).ToString("0.0") + " m/s"
				+ (tip > 0f ? ", tipping " + tip.ToString("0.0") + " -> " + (w - n * Vector3.Dot(w, n)).magnitude.ToString("0.0") + " rad/s" : "") + (turn != 0f ? ", turning " + turn.ToString("0.0") + " -> " + Vector3.Dot(w, n).ToString("0.0") + " rad/s" : "") + ", " + (v.magnitude * 2.237f).ToString("0") + " mph");
		}

		// long and double blowovers (Flight.cs)
		private static void Fly(Car c, ref Vector3 v, ref Vector3 w)
		{
			Vector3 up = c.rb.rotation * Vector3.up; bool calm = c.fly == null && up.y > 0.8f && Math.Abs(v.y - c.v.y) < 0.3f && Math.Abs(v.y) < 1.5f; if (calm && c.n0++ % 30 != 0) return;      // nothing to see: most cars, most of the time
			if (!Finite(v) || !Finite(w)) return;
			RaycastHit hit; float high = float.NaN; if (Physics.Raycast(c.rb.position + Vector3.up, Vector3.down, out hit, 40f, s_mask, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.5f) { c.n = hit.normal; high = hit.distance - 1f; }
			if (calm) { if (!float.IsNaN(high) && high < 3f && (float.IsNaN(c.rest) || Math.Abs(high - c.rest) < 0.5f)) c.rest = float.IsNaN(c.rest) ? high : c.rest + (high - c.rest) * 0.2f; return; }      // how high he sits when he just drives
			if (float.IsNaN(c.rest)) return; high -= c.rest;
			if (c.fly == null) { if (float.IsNaN(high) || !Flight.Starts(up, c.n, high)) return; c.fly = new Flight(); }
			Vector3 v0 = v, w0 = w; bool on = c.fly.Step(c.num, c.rb.position, up, c.n, high, c.ground, ref v, ref w);
			if (v != v0) c.rb.velocity = v; if (w != w0) c.rb.angularVelocity = w;
			if (!on) { if (s_said < 80) { s_said++; Say("car " + c.num + " " + c.fly.Report()); } c.fly = null; }
		}

		private static bool Finite(Vector3 a) { float s = a.x + a.y + a.z; return !float.IsNaN(s) && !float.IsInfinity(s); }
		private static void Bad(Exception ex) { s_errors++; Say("step failed" + (s_errors > 3 ? " (part is off now)" : "") + ": " + ex); }
		private static void Say(string what) { Entrypoint.Log("crash lift: " + what); }
	}
}
