using System;
using UnityEngine;

namespace H5PitRoad
{
	// The driver's head for the Helmet Cam. Tester 2026-12-28, with two videos of real helmet cam wrecks: "should emulate the shaking and movement a normal helmet cam goes through", "also the shaking and rattling".
	// Measured in them (100 degrees of picture): 0.1 degrees of buzz up and down at speed, 0.3 to 0.6 when it gets rough; a hit throws the chin down 20 to 25 degrees in two or three pictures, then a second of wobbling;
	// the head turns 8 to 13 degrees to where the trouble is. So: a weight on a spring (the neck), pushed by what the car really does, and a rattle on top. Only numbers in here, so that it can be tested without the game.
	internal sealed class HeadMotion
	{
		private const float W = 25f, SOFT = 0.32f, STEP = 1f / 120f;              // neck: 4 swings a second, dying out in about four
		private Vector3 x, v; private float t, shock, rough; internal float Peak;
		internal Vector3 Offset, Turn;                                            // metres and degrees (x = chin down, y = right, z = left shoulder), in the car
		internal Vector3 Shell, ShellTurn;                                        // how the cabin itself rattles
		internal float Time { get { return t; } }
		internal void Reset(float at) { x = v = Vector3.zero; shock = rough = 0f; t = at; Peak = 0f; }

		// push: what throws the head about, in m/s2 in the car's own directions; speed in m/s; slide 0..1 = how far sideways. One step of STEP
		internal void Step(Vector3 push, float speed, float slide)
		{
			float g = push.magnitude; if (float.IsNaN(g) || g > 1500f) { push = Vector3.zero; g = 0f; } else if (g > 400f) { push *= 400f / g; g = 400f; }      // over that it was moved, not driven
			if (g > Peak) Peak = g;
			v += (push - x * (W * W) - v * (2f * SOFT * W)) * STEP; x += v * STEP; t += STEP;
			shock = Mathf.Max(shock * (1f - 3.5f * STEP), Mathf.Clamp((g - 30f) / 90f, 0f, 1f));
			float want = Mathf.Clamp(speed / 80f, 0f, 1.1f) * (1f + 1.8f * Mathf.Clamp(slide, 0f, 1f)); rough += (want - rough) * 6f * STEP;
		}
		internal bool Behind(float to) { return t + STEP * 0.5f < to; }

		internal void Pose()
		{
			Vector3 m = new Vector3(Limit(x.x, 0.09f), Limit(x.y, 0.05f), x.z > 0f ? Limit(x.z, 0.13f) : Limit(x.z, 0.035f));      // belts and head surround: little room to the back
			float buzz = 0.13f * rough + 0.75f * shock;                             // degrees
			Vector3 n = new Vector3(Noise(t, 0f), Noise(t, 11.3f), Noise(t, 23.9f));
			Offset = m + new Vector3(n.y * 0.0006f, n.x * 0.0012f, 0f) * (rough + 4f * shock);
			Turn = new Vector3(m.z * 185f - m.y * 90f + n.x * buzz, m.x * 45f + n.y * buzz * 0.8f, -m.x * 110f + n.z * buzz * 0.7f);
			Vector3 s = new Vector3(Noise(t, 41.7f), Noise(t, 57.1f), Noise(t, 71.9f)); float k = rough + 5f * shock;
			Shell = new Vector3(s.x * 0.0004f, s.y * 0.0009f, 0f) * k; ShellTurn = new Vector3(s.z * 0.035f, 0f, s.x * 0.05f) * k;
		}
		private static float Limit(float a, float most) { return most * (float)Math.Tanh(a / most); }
		// engine, tires and loose parts: swings that never meet, about 1 at rms
		private static float Noise(float t, float o)
		{
			double p = t * 2.0 * Math.PI;
			return (float)(0.75 * Math.Sin(p * 6.7 + o) + 0.8 * Math.Sin(p * 11.9 + o * 1.7 + Math.Sin(p * 1.3 + o)) + 0.7 * Math.Sin(p * 17.3 + o * 2.3 + 1.5 * Math.Sin(p * 2.1 + o * 3f))) * (float)(1.0 + 0.45 * Math.Sin(p * 0.83 + o * 5f));
		}
	}

	internal static partial class CautionReplay
	{
		private static readonly HeadMotion s_head = new HeadMotion(); private static GameObject s_shellOf; private static Vector3 s_shellAt; private static Quaternion s_shellTurn; private static float s_gaze;
		private static float First { get { return Math.Max(0, s_n - CAP) / (float)HZ; } } private static float Last { get { return (s_n - 1) / (float)HZ; } }
		private static Vector3 HeadAt(float t) { return At(s_who, t) + Turn(s_who, t) * s_spot; }
		private static void HeadStep()
		{
			float t = s_head.Time; const float D = 0.025f; const float E = 1f / 120f;
			if (t - 2f * D - E < First || t + 2f * D + E > Last || Moved(s_who, t - 2f * D - E, t + 2f * D + E)) { s_head.Step(Vector3.zero, Way(s_who, t).magnitude, 0f); return; }      // the ends of the recording, or he was put somewhere else: no force in that
			Vector3 a = (HeadAt(t - 2f * D - E) + HeadAt(t - 2f * D + E)) * 0.5f, b = (HeadAt(t - E) + HeadAt(t + E)) * 0.5f, c = (HeadAt(t + 2f * D - E) + HeadAt(t + 2f * D + E)) * 0.5f;      // two neighbours each: positions come 60 times a second
			 Quaternion q = Turn(s_who, t), back = Quaternion.Inverse(q);
			Vector3 v = (c - a) / (4f * D), push = back * (Physics.gravity - (c - 2f * b + a) / (4f * D * D)) - Physics.gravity;      // what he feels, less what he feels standing still
			if (v.sqrMagnitude > 16900f) { v = Vector3.zero; push = Vector3.zero; }
			Vector3 way = back * v; way.y = 0f; float speed = way.magnitude; s_head.Step(push, speed, speed > 6f ? Mathf.Clamp01((Vector3.Angle(way, way.z < 0f ? Vector3.back : Vector3.forward) - 4f) / 25f) : 0f);
		}
		// the camera in the helmet, every picture; the clip may run slower than the race, so everything goes by the time of the race
		private static void Helmet(bool cut)
		{
			Transform t = s_cockpit.transform; if (s_shellOf != s_cockpit) { s_shellOf = s_cockpit; s_shellAt = t.localPosition; s_shellTurn = t.localRotation; cut = true; }
			t.localPosition = s_shellAt; t.localRotation = s_shellTurn;
			float gone = s_time - s_head.Time; if (cut || gone < -0.1f || gone > 1f) { s_head.Reset(Mathf.Max(First, s_time - 1f)); cut = true; }      // a second of run-up, so that he does not start from rest
			float before = s_head.Time; while (s_head.Behind(s_time)) HeadStep(); s_head.Pose();
			// he looks where the car is going: into the corner, and in a slide to where it slides
			Vector3 to = Quaternion.Inverse(Turn(s_who, s_time)) * (At(s_who, s_time + 0.7f) - At(s_who, s_time)); to.y = 0f; float far = to.magnitude;
			float want = far < 4f || far > 90f ? 0f : Mathf.Clamp(Mathf.Atan2(to.x, Mathf.Abs(to.z)) * Mathf.Rad2Deg * 0.7f, -20f, 20f);
			s_gaze = cut ? want : Mathf.Lerp(s_gaze, want, 1f - Mathf.Exp(-4f * Mathf.Max(0f, s_head.Time - before)));
			s_cam.SetPositionAndRotation(t.TransformPoint(s_spot + s_head.Offset), t.rotation * Quaternion.Euler(s_look3.x + s_head.Turn.x, s_look3.y + s_gaze + s_head.Turn.y, s_head.Turn.z));
			t.localPosition = s_shellAt + s_head.Shell; t.localRotation = s_shellTurn * Quaternion.Euler(s_head.ShellTurn);      // the camera first: the cabin rattles around him
		}
	}
}
