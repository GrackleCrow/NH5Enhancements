// The cars and the track as they were in that moment, for the Caution Replay (2026-12-28, tester). Until now a car that wrecked was already bent when
// the replay began, and the marks of the wreck lay on the track before it happened.
// Damage: how far each part of a body is bent (CarBlender, 3 x 14 numbers) is noted whenever the game changes it, and drawn as it was at the time shown. What the car really looks like is put back afterwards.
// Marks: noted by the game's own rule (WheelArray.GenerateSkid) wherever a wheel makes one. In the replay the game's marks are not drawn, ours are, up to the time shown.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MGI.CarManager;
using PhysType;
using UnityEngine;

namespace H5PitRoad
{
	internal static partial class CautionReplay
	{
		// ------------------------------------------------------------------ damage
		private const int LEVELS = 3, SHAPES = 14; private sealed class Bent { internal int k; internal byte[] b; }
		private static readonly List<Bent>[] s_bent = new List<Bent>[MAX]; private static readonly CarBlender[] s_blender = new CarBlender[MAX]; private static readonly float[][][] s_blends = new float[MAX][][];
		
		private static readonly Bent[] s_bentNow = new Bent[MAX]; private static readonly float[][] s_bentReal = new float[MAX][]; private static FieldInfo f_blends, f_inRace; private static MethodInfo m_bend; private static bool s_noLooks; private static int s_looksOf;

		private static void InstallLooks(Harmony h)
		{
			f_blends = AccessTools.Field(typeof(CarBlender), "m_blends"); f_inRace = AccessTools.Field(typeof(CarBlender), "m_is_race"); m_bend = AccessTools.Method(typeof(CarBlender), "push_blend_states");
			if (f_blends == null || f_inRace == null || m_bend == null) { s_noLooks = true; Entrypoint.Log("caution replay: damage of the cars not found, shown as it is"); return; }
		}      // no hook on push_blend_states: hooking runs the type's initializer at the start, before the game is ready for it. Looked at 20 times a second instead

		// after a step was recorded, before it is counted
		private static void NoteLooks(MGIPhysXProvider px, int n)
		{
			if (s_noLooks) return;
			try
			{
				if (s_n == 0 || s_looksOf != n)
				{
					s_looksOf = n; for (int i = 0; i < n; i++) { s_bent[i] = null; Blender(px, i); }
				}
				bool again = s_n % (2 * HZ) == HZ; int old = s_n - CAP;
				for (int i = 0; i < n; i++)
				{
					if (s_blends[i] == null) { if (!again) continue; Blender(px, i); if (s_blends[i] == null) continue; }
					List<Bent> l = s_bent[i]; if (l != null && (s_n + i) % 3 != 0) continue;
					if (l == null) s_bent[i] = l = new List<Bent>(); else if (Alike(s_blends[i], l[l.Count - 1].b)) continue;
					byte[] b = new byte[LEVELS * SHAPES];
					for (int v = 0; v < LEVELS; v++) for (int s = 0; s < SHAPES; s++) b[v * SHAPES + s] = Small(s_blends[i][v][s]);
					l.Add(new Bent { k = s_n, b = b }); int cut = 0; while (cut + 1 < l.Count && l[cut + 1].k <= old) cut++; if (cut > 100 || (cut > 0 && l.Count > 400)) l.RemoveRange(0, cut);      // the last one before the recording begins stays
				}
			}
			catch (Exception ex) { s_noLooks = true; Entrypoint.Log("caution replay: damage not noted: " + ex); }
		}
		private static byte Small(float x) { return (byte)(Mathf.Clamp01(x) * 255f + 0.5f); }
		private static bool Alike(float[][] now, byte[] was) { for (int v = 0; v < LEVELS; v++) for (int s = 0; s < SHAPES; s++) if (Small(now[v][s]) != was[v * SHAPES + s]) return false; return true; }
		private static void Blender(MGIPhysXProvider px, int i)
		{
			if (s_blender[i] == null) { GameObject g = px.GetCarGameObject(i); s_blender[i] = g == null ? null : g.GetComponentInChildren<CarBlender>(true); }
			CarBlender c = s_blender[i]; float[][] f = c == null ? null : f_blends.GetValue(c) as float[][]; if (f != null && (f.Length < LEVELS || Array.Exists(f, v => v == null || v.Length < SHAPES))) f = null;
			s_blends[i] = f;
		}

		private static void ShowLooks()
		{
			if (s_noLooks) return; int k = Mathf.Clamp(Mathf.RoundToInt(s_time * HZ), 0, s_n - 1);
			for (int i = 0; i < s_cars; i++)
			{
				List<Bent> l = s_bent[i]; if (l == null || l.Count == 0 || s_blender[i] == null || s_blends[i] == null) continue;
				int a = 0, b = l.Count - 1; while (a < b) { int m = (a + b + 1) / 2; if (l[m].k <= k) a = m; else b = m - 1; }
				Bent x = l[a]; if (ReferenceEquals(x, s_bentNow[i])) continue;
				if (s_bentReal[i] == null) { float[] own = new float[LEVELS * SHAPES]; for (int v = 0; v < LEVELS; v++) Array.Copy(s_blends[i][v], 0, own, v * SHAPES, SHAPES); s_bentReal[i] = own; }
				for (int v = 0; v < LEVELS; v++) for (int s = 0; s < SHAPES; s++) s_blends[i][v][s] = x.b[v * SHAPES + s] / 255f;
				s_bentNow[i] = x; Bend(s_blender[i]);
			}
		}
		// the game would write it into its own replay of the race too: not while it thinks there is no race
		private static void Bend(CarBlender c) { object race = f_inRace.GetValue(c); f_inRace.SetValue(c, false); try { m_bend.Invoke(c, null); } finally { f_inRace.SetValue(c, race); } }

		private static void BackLooks()
		{
			Exception bad = null;
			for (int i = 0; i < MAX; i++)
			{
				float[] own = s_bentReal[i]; s_bentReal[i] = null; s_bentNow[i] = null; if (own == null) continue;
				try { if (s_blender[i] == null) continue; for (int v = 0; v < LEVELS; v++) Array.Copy(own, v * SHAPES, s_blends[i][v], 0, SHAPES); Bend(s_blender[i]); }
				catch (Exception ex) { bad = ex; }
			}
			if (bad != null) throw bad;
		}

		// ------------------------------------------------------------------ tire marks
		private const int ROAD = 1, DIRT = 2, GRASS = 3, MOST = 30000, QUADS = 500, SKIDS = 27;           // the kinds; marks kept, in one mesh; the layer the game draws them on
		private struct Mark { internal int k, kind; internal Vector3 a, b, ra, rb, n; internal float va, vb; internal byte ta, tb; }      // from a to b, to the right of it there, up, place in the picture of the mark, how dark
		private struct Tread { internal int kind, k; internal Vector3 at, r; internal float v; internal byte dark; }
		private static readonly List<Mark> s_marks = new List<Mark>(); private static readonly Tread[] s_tread = new Tread[MAX * 4]; private static bool s_noMarks; private static int s_lost;
		private sealed class Patch { internal Mesh mesh; internal int kind, shown; internal int[] k, tri; }
		private static readonly List<Patch> s_patches = new List<Patch>(); private static readonly List<MGISkidController> s_theirs = new List<MGISkidController>(); private static readonly Material[] s_markMat = new Material[4]; private static readonly List<int> s_some = new List<int>();

		private static void NoteMarks(int car, ref LCarPacket p, Vector3 at, Quaternion q)
		{
			if (s_noMarks) return; Vector3 up = q * Vector3.up;
			NoteMark(car * 4, ref p.wheel_lf, at, up); NoteMark(car * 4 + 1, ref p.wheel_rf, at, up); NoteMark(car * 4 + 2, ref p.wheel_lr, at, up); NoteMark(car * 4 + 3, ref p.wheel_rr, at, up);
		}
		private static void NoteMark(int w, ref LWheelPacket p, Vector3 car, Vector3 up)
		{
			int kind = 0;
			if ((p.wheel_flags & 4) != 0)
			{
				if ((int)p.surface == 6) kind = p.skid_amount > 0.25f ? DIRT : 0;
				else if ((w & 3) >= 2 && (int)p.surface == 10 && (p.speed > 75f || p.speed < -22f)) kind = GRASS;
				else if ((p.wheel_flags & 1) != 0) kind = ROAD;
			}
			Tread t = s_tread[w]; if (kind == 0 && t.kind == 0) return;
			Vector3 at = p.f.pos.Convert() - up * 0.3302f; byte dark = (byte)(Mathf.Clamp01(0.1f + 0.07f * p.skid_amount) * 255f);
			if ((at - car).sqrMagnitude > 16f) { s_tread[w] = new Tread(); if (++s_lost < 200) return; s_noMarks = true; Entrypoint.Log("caution replay: the wheels are not where they should be (" + (at - car).magnitude.ToString("0") + " m from the car), no tire marks"); return; }
			Vector3 d = at - t.at; float far = d.magnitude;
			if (t.kind != 0 && t.k < s_n && far < 8f)
			{
				if (kind == t.kind && (far < 0.3f || s_n - t.k < 3)) return;                              // 20 times a second is enough
				if (far > 0.05f)
				{
					Vector3 r = Vector3.Cross(up, d).normalized; byte end = kind == t.kind ? dark : (byte)0; float v = t.v + far * 0.25f;
					if (s_marks.Count >= MOST) s_marks.RemoveRange(0, MOST / 6);
					s_marks.Add(new Mark { k = s_n, kind = t.kind, a = t.at, b = at, ra = t.r == Vector3.zero ? r : t.r, rb = r, n = up, va = t.v, vb = v, ta = t.dark, tb = end });
					t.r = r; t.v = v; t.dark = end;
				}
			}
			else { t.r = Vector3.zero; t.v = 0f; t.dark = 0; }
			if (kind != t.kind) { t.r = Vector3.zero; t.v = 0f; t.dark = 0; }
			t.kind = kind; t.at = at; t.k = s_n; s_tread[w] = t;
		}
		private static void ForgetMarks() { s_lost = 0; s_marks.Clear(); Array.Clear(s_tread, 0, s_tread.Length); }

		// behind the card, when the replay begins
		private static void LayMarks()
		{
			if (s_noMarks) return; float wide = 0.3f; Array.Clear(s_markMat, 0, 4);
			FieldInfo width = AccessTools.Field(typeof(MGISkidController), "m_skid_width");
			foreach (MGISkidController c in UnityEngine.Object.FindObjectsOfType<MGISkidController>())
			{
				int kind = c.name.StartsWith("Road") ? ROAD : c.name.StartsWith("Dirt") ? DIRT : c.name.StartsWith("Grass") ? GRASS : 0; if (kind != 0 && s_markMat[kind] == null) s_markMat[kind] = c.m_skid_mat;
				if (kind == ROAD && width != null) wide = Mathf.Clamp((float)width.GetValue(c) + 0.1f, 0.1f, 0.6f);
				if (c.enabled) { c.enabled = false; s_theirs.Add(c); }                                   // it only draws; the marks themselves stay
			}
			int first = Math.Max(0, s_n - CAP), all = 0;
			for (int kind = ROAD; kind <= GRASS; kind++)
			{
				if (s_markMat[kind] == null) continue; List<Mark> l = new List<Mark>(); foreach (Mark m in s_marks) if (m.kind == kind && m.k >= first) l.Add(m);
				for (int from = 0; from < l.Count; from += QUADS) s_patches.Add(Lay(l, from, Math.Min(QUADS, l.Count - from), wide, kind)); all += l.Count;
			}
			Entrypoint.Log("caution replay: " + all + " pieces of tire marks, " + s_theirs.Count + " of the game's own hidden meanwhile, " + (wide * 100f).ToString("0") + " cm wide");
		}
		private static Patch Lay(List<Mark> l, int from, int n, float wide, int kind)
		{
			Vector3[] p = new Vector3[n * 4], up = new Vector3[n * 4]; Vector2[] uv = new Vector2[n * 4]; Vector4[] tan = new Vector4[n * 4]; Color32[] col = new Color32[n * 4]; Patch x = new Patch { kind = kind, shown = 0, k = new int[n], tri = new int[n * 6] };
			for (int i = 0; i < n; i++)
			{
				Mark m = l[from + i]; int v = i * 4, t = i * 6; Vector3 a = m.ra * wide * 0.5f, b = m.rb * wide * 0.5f; x.k[i] = m.k;
				p[v] = m.a + a; p[v + 1] = m.a - a; p[v + 2] = m.b + b; p[v + 3] = m.b - b; uv[v] = new Vector2(0f, m.va); uv[v + 1] = new Vector2(1f, m.va); uv[v + 2] = new Vector2(0f, m.vb); uv[v + 3] = new Vector2(1f, m.vb);
				for (int j = 0; j < 4; j++) { Vector3 r = j < 2 ? m.ra : m.rb; up[v + j] = m.n; tan[v + j] = new Vector4(r.x, r.y, r.z, 1f); col[v + j] = new Color32(255, 255, 255, j < 2 ? m.ta : m.tb); }
				x.tri[t] = v; x.tri[t + 1] = v + 1; x.tri[t + 2] = v + 3; x.tri[t + 3] = v; x.tri[t + 4] = v + 3; x.tri[t + 5] = v + 2;
			}
			Mesh e = new Mesh { name = "H5Marks" }; e.MarkDynamic(); e.vertices = p; e.normals = up; e.uv = uv; e.tangents = tan; e.colors32 = col; e.RecalculateBounds(); x.mesh = e; return x;
		}
		private static void DrawMarks()
		{
			int now = Mathf.RoundToInt(s_time * HZ);
			foreach (Patch x in s_patches)
			{
				int n = 0; if (x.k[x.k.Length - 1] <= now) n = x.k.Length; else if (x.k[0] <= now) { int a = 0, b = x.k.Length - 1; while (a < b) { int m = (a + b + 1) / 2; if (x.k[m] <= now) a = m; else b = m - 1; } n = a + 1; }
				if (n != x.shown) { s_some.Clear(); for (int i = 0; i < n * 6; i++) s_some.Add(x.tri[i]); x.mesh.SetTriangles(s_some, 0, false); x.shown = n; }
				if (n > 0) Graphics.DrawMesh(x.mesh, Vector3.zero, Quaternion.identity, s_markMat[x.kind], SKIDS);
			}
		}
		private static void LiftMarks()
		{
			foreach (MGISkidController c in s_theirs) if (c != null) c.enabled = true;
			s_theirs.Clear(); foreach (Patch x in s_patches) if (x.mesh != null) UnityEngine.Object.Destroy(x.mesh); s_patches.Clear(); Array.Clear(s_markMat, 0, 4);
		}

		// the replay is over, or goes on to the pit stop: everything as it is now
		private static void RealLooks() { try { BackLooks(); } finally { LiftMarks(); } }
	}
}
