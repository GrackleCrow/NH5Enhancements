// NH5 Enhancements - Grille Debris: the dirt coat (2026-12-24, tester
// ). Driving through grass, sand or dirt puts a film and splashes of soil on the car: nose and hood front, low on the sides, behind the wheels, tail.
// How: every car's body and hood use one paint picture (material Body*, _MainTex, a material of its own per car). A dirty car gets a copy of that picture with the dirt drawn on it, so it
// follows dents, lights and every distance by itself. The copy exists only while the car is dirty; the paint itself is never changed.
// 2026-12-24 tester. Every dirty car has a copy, however many there are;
// only its size differs (Want): large for the cars on the screen near the camera, medium for the others on the screen, small for the ones nobody sees, ready for when the view changes.
// 2026-12-25 tester, with a photo of the #2 at a short track: "could we get something like this at short tracks with heavy braking?" A third picture: brake dust and rubber (Brake).
// The crew cleans the grille at a pit stop, the rest stays dirty until the race is over.
using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.Rendering;

namespace H5PitRoad
{
	internal class DirtCoat
	{
		// width of the copy and what it costs with its smaller steps: 4096 = 43 MB (your car), 2048 = 11, 1024 = 2.7, 512 = 0.7
		private const int MINE = 4096, NEAR = 2048, FAR = 1024, UNSEEN = 512, MOST_NEAR = 12, PER_FRAME = 4;
		private const float CLOSE = 30f, SHRINK = 5f;                       // metres to the camera for the large one / seconds before a copy gets smaller
		private static readonly float[] Metres = { 0f, 260f, 150f };        // with four wheels in it: about two thirds covered after this far
		private static readonly float[] Heat = { 0f, 110000f, 50000f };      // braking (J per kg of car) for about two thirds: some 25 laps of Martinsville with A Lot
		private static readonly Color Grass = new Color(0.36f, 0.31f, 0.20f), Dirt = new Color(0.55f, 0.44f, 0.31f), Clay = new Color(0.40f, 0.23f, 0.14f);

		private class Pictures { public volatile byte[][] raw; public Texture2D[] tex; public volatile bool failed; public bool told; }
		private static readonly Dictionary<string, Pictures> s_pics = new Dictionary<string, Pictures>();
		private static Material s_draw; private static Mesh s_quad;
		private static int s_near, s_errors, s_frame = -1, s_drawn, s_hidden, s_camFrame = -1;
		private static readonly List<Vector3> s_cams = new List<Vector3>();
		private static Camera[] s_all = new Camera[8];

		private readonly bool m_player; private readonly string m_key; private readonly byte[] m_runs, m_brakes; private readonly GameObject m_root; private readonly MeshRenderer m_body;
		private readonly Action<string> m_say;
		private Texture m_paint; private RenderTexture m_copy; private readonly List<Material> m_mats = new List<Material>();
		private float m_nose, m_rest, m_soil, m_grass, m_dust, m_shownNose, m_shownRest, m_shownDust;
		private readonly List<MeshRenderer> m_shows = new List<MeshRenderer>();      // every renderer of the body: one per distance step
		private int m_width; private float m_smaller = -1f;
		private bool m_told; private readonly bool m_clay;

		internal float Nose { get { return m_nose; } }
		internal int Width { get { return m_copy == null ? 0 : m_width; } }
		internal bool OnClay { get { return m_clay; } }
		internal float Rest { get { return m_rest; } }
		internal float Dust { get { return m_dust; } }

		internal static DirtCoat For(GameObject root, MeshRenderer body, Mesh mesh, bool player, Action<string> say)
		{
			byte[] runs = root == null || body == null || mesh == null ? null : DirtPicture.Find(mesh.name, mesh.vertexCount);
			return runs == null ? null : new DirtCoat(root, body, mesh.name + "|" + mesh.vertexCount, runs, AiMistakes.Dirt() ? null : DirtPicture.FindBrakes(mesh.name, mesh.vertexCount), player, Bristol(), say);
		}

		// 2026-12-25 tester, with a photo of the real race: clay packed on the lower front, everything else nearly clean - "and that's just for Bristol dirt"
		internal static bool Bristol()
		{
			MGIOptionsHub g = MGIOptionsHub.GetGlobal();
			IEventInfo e = g == null ? null : g.GetEventInfo();
			return e != null && e.track != null && e.track.resourceId == "BristolDirt";
		}

		private DirtCoat(GameObject root, MeshRenderer body, string key, byte[] runs, byte[] brakes, bool player, bool clay, Action<string> say) { m_root = root; m_body = body; m_clay = clay; m_key = key + (clay ? "|clay" : "") + (brakes == null ? "|no brakes" : ""); m_runs = runs; m_brakes = brakes; m_player = player; m_say = say; }

		// driven this far with this much of the car in it (metres x share of the wheels)
		internal void Add(int level, float metres, bool grass)
		{
			float k = 1f - (float)Math.Exp(-metres / Metres[level]);
			m_nose += (1f - m_nose) * k; m_rest += (1f - m_rest) * k;
			m_soil = Math.Min(400f, m_soil + metres); m_grass += ((grass ? 1f : 0f) - m_grass) * Math.Min(1f, metres / Math.Max(1f, m_soil));
		}

		// braked this hard (J per kg)
		internal void Brake(int level, float heat) { if (m_brakes != null) m_dust += (1f - m_dust) * (1f - (float)Math.Exp(-heat / Heat[level])); }

		internal void CleanNose() { m_nose = 0f; }      // m_nose = the lower intake opening

		// carried over to the car the game makes after a caution
		internal float[] State() { return new[] { m_nose, m_rest, m_soil, m_grass, m_dust }; }
		internal void Restore(float[] s) { m_nose = s[0]; m_rest = s[1]; m_soil = s[2]; m_grass = s[3]; m_dust = s[4]; }

		// now and then: draws the copy again when the dirt has changed enough to see. One car per picture of the game
		internal void Tick()
		{
			if (s_errors > 3) { Drop(); return; }
			try
			{
				if (m_nose <= 0f && m_rest <= 0f && m_dust <= 0.05f) return;
				if (m_body == null) return;
				bool lost = m_copy != null && !m_copy.IsCreated(), seen;
				int want = Want(out seen);
				bool changed = Math.Abs(m_nose - m_shownNose) > 0.04f || Math.Abs(m_rest - m_shownRest) > 0.04f || Math.Abs(m_dust - m_shownDust) > 0.04f || (m_nose <= 0f && m_shownNose > 0f);
				if (!lost && !changed && (m_copy == null || want == m_width) && !(m_copy != null && Now() != m_copy)) return;
				if (s_frame != Time.frameCount) { s_frame = Time.frameCount; s_drawn = s_hidden = 0; }
				if (m_player || seen ? s_drawn >= PER_FRAME : s_hidden >= 2) return;      // a few at a time; the ones out of sight have their own turn
				Pictures p = Ready();
				if (p == null) return;
				if (!Bind(want)) return;
				if (m_player || seen) s_drawn++; else s_hidden++;
				Draw(p);
				m_shownNose = m_nose; m_shownRest = m_rest; m_shownDust = m_dust;
				if (m_player && !m_told) { m_told = true; m_say("dirt on the paint (" + m_copy.width + " x " + m_copy.height + ", " + m_mats.Count + " materials)"); }
			}
			catch (Exception ex)
			{
				s_errors++; Drop();
				Entrypoint.Log("dirt coat: failed" + (s_errors > 3 ? " (part is off now)" : "") + ": " + ex);
			}
		}

		// the two pictures of this body: made on another thread the first time a car of this kind gets dirty
		private Pictures Ready()
		{
			Pictures p;
			if (!s_pics.TryGetValue(m_key, out p))
			{
				s_pics[m_key] = p = new Pictures();
				Pictures job = p; byte[] runs = m_runs, brakes = m_brakes; bool clay = m_clay;
				ThreadPool.QueueUserWorkItem(delegate { try { job.raw = Work(runs, brakes, clay); } catch (Exception) { job.failed = true; } });
				return null;
			}
			if (p.tex != null) return p;
			if (p.failed) { if (!p.told) { p.told = true; Entrypoint.Log("dirt coat: pictures for " + m_key + " not made, these cars get none"); } return null; }
			if (p.raw == null) return null;
			Texture2D[] t = new Texture2D[p.raw.Length];
			for (int i = 0; i < t.Length; i++)
			{
				t[i] = new Texture2D(DirtPicture.W, DirtPicture.H, TextureFormat.RGBA32, true); t[i].name = "H5Dirt"; t[i].wrapMode = TextureWrapMode.Clamp; t[i].hideFlags = HideFlags.HideAndDontSave;
				Color32[] c = new Color32[DirtPicture.W * DirtPicture.H]; byte[] b = p.raw[i];
				for (int k = 0; k < c.Length; k++) c[k] = new Color32(b[k * 4], b[k * 4 + 1], b[k * 4 + 2], b[k * 4 + 3]);
				t[i].SetPixels32(c); t[i].Apply(true, true);
			}
			p.tex = t; p.raw = null;
			return p;
		}
		private static readonly object s_lock = new object();
		private static byte[][] Work(byte[] runs, byte[] brakes, bool clay) { lock (s_lock) { byte[][] a = DirtPicture.Make(runs, clay); return brakes == null ? a : new[] { a[0], a[1], DirtPicture.MakeBrakes(brakes) }; } }

		// the copy is in place of the paint on all of this car's materials that show it
		private bool Bind(int want)
		{
			Texture now = Now();
			if (m_copy != null && (now != m_copy || m_paint == null)) { bool ours = now == m_copy; Drop(); if (ours) return false; }      // the game gave the car its paint again, or took the old one away
			if (now == null) return false;
			if (m_copy != null && m_width == want) { if (!m_copy.IsCreated() && !m_copy.Create()) throw new Exception("no graphics memory for a copy"); return true; }
			if (m_copy == null)
			{
				m_paint = now;
				foreach (MeshRenderer r in m_root.GetComponentsInChildren<MeshRenderer>(true))
					foreach (Material m in r.sharedMaterials) if (Ours(m) && m.mainTexture == m_paint && !m_mats.Contains(m)) m_mats.Add(m);
			}
			// a new copy; the materials get it when it is drawn, only then the old one goes
			int w = m_paint.width, h = m_paint.height;
			while (w > want) { w /= 2; h /= 2; }
			RenderTexture from = m_paint as RenderTexture, old = m_copy;
			RenderTexture c = new RenderTexture(w, Math.Max(1, h), 0, RenderTextureFormat.ARGB32, from != null && !from.sRGB ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.Default);
			c.useMipMap = true; c.autoGenerateMips = true; c.wrapMode = m_paint.wrapMode; c.filterMode = FilterMode.Trilinear; c.anisoLevel = Math.Max(4, m_paint.anisoLevel);
			c.name = "H5DirtCopy"; c.hideFlags = HideFlags.HideAndDontSave;
			Count(-1); m_copy = c; m_width = want; Count(1);
			if (old != null) { foreach (Material m in m_mats) if (m != null && m.mainTexture == old) m.mainTexture = c; Free(old); }      // drawn in this same frame, before anything shows
			if (!c.Create()) throw new Exception("no graphics memory for a copy");      // Tick gives the car its own paint back
			return true;
		}

		private static void Free(RenderTexture t) { t.Release(); UnityEngine.Object.Destroy(t); }
		private void Count(int n) { if (m_copy != null && !m_player && m_width == NEAR) s_near += n; }

		// the paint picture the car shows now
		private Texture Now()
		{
			foreach (Material m in m_body.sharedMaterials) if (Ours(m)) return m.mainTexture;
			return null;
		}

		// how wide this car's copy should be: is it on the screen (any camera, the mirror too), and how near
		private int Want(out bool seen)
		{
			if (m_shows.Count == 0)
				foreach (MeshRenderer r in m_root.GetComponentsInChildren<MeshRenderer>(true))
					foreach (Material m in r.sharedMaterials) if (Ours(m)) { m_shows.Add(r); break; }
			seen = false;
			foreach (MeshRenderer r in m_shows) if (r != null && r.isVisible) { seen = true; break; }
			if (m_player) return MINE;
			int want = UNSEEN;
			if (seen)
			{
				float d = Distance(m_body.transform.position), close = m_width == NEAR ? CLOSE * 1.3f : CLOSE;      // no going back and forth at the limit
				want = d < close && (m_width == NEAR || s_near < MOST_NEAR) ? NEAR : FAR;
			}
			if (m_copy == null || want >= m_width) { m_smaller = -1f; return want; }
			if (m_smaller < 0f) m_smaller = Time.realtimeSinceStartup;                  // smaller only after a while: the view may come back
			return Time.realtimeSinceStartup - m_smaller < SHRINK ? m_width : want;
		}

		private static float Distance(Vector3 at)
		{
			if (s_camFrame != Time.frameCount)
			{
				s_camFrame = Time.frameCount; s_cams.Clear();
				if (Camera.allCamerasCount > s_all.Length) s_all = new Camera[Camera.allCamerasCount + 4];
				int n = Camera.GetAllCameras(s_all);
				for (int i = 0; i < n; i++) if (s_all[i] != null && !s_all[i].orthographic) s_cams.Add(s_all[i].transform.position);
			}
			float best = float.MaxValue;
			foreach (Vector3 c in s_cams) best = Math.Min(best, (c - at).sqrMagnitude);
			return best == float.MaxValue ? best : (float)Math.Sqrt(best);
		}

		private static bool Ours(Material m) { return m != null && m.name.StartsWith("Body") && m.HasProperty("_MainTex"); }

		private void Draw(Pictures p)
		{
			if (s_draw == null)
			{
				Shader s = Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default");
				if (s == null) { s_errors = 99; throw new Exception("no shader to draw with"); }
				s_draw = new Material(s); s_draw.name = "H5Dirt"; s_draw.hideFlags = HideFlags.HideAndDontSave;
				s_quad = new Mesh(); s_quad.name = "H5Dirt"; s_quad.hideFlags = HideFlags.HideAndDontSave;
				s_quad.vertices = new[] { new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 1, 0), new Vector3(1, 1, 0) };
				s_quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
				s_quad.colors = new[] { Color.white, Color.white, Color.white, Color.white };
				s_quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
			}
			RenderTexture was = RenderTexture.active;
			try
			{
			Graphics.Blit(m_paint, m_copy);
			Color soil = m_clay ? Clay : Color.Lerp(Dirt, Grass, m_grass);
			if (p.tex.Length > 2) for (float a = 1.35f * m_dust; a > 0.01f; a -= 1f) One(p.tex[2], new Color(1f, 1f, 1f, Math.Min(1f, a)));      // under the soil
			for (int i = 0; i < 2; i++)
				for (float a = 1.35f * (i == 0 ? m_nose : m_rest); a > 0.01f; a -= 1f) One(p.tex[i], new Color(soil.r, soil.g, soil.b, Math.Min(1f, a)));      // more than 1 = a second coat over the first
			}
			finally { RenderTexture.active = was; }
			foreach (Material m in m_mats) if (m != null) m.mainTexture = m_copy;
		}

		private void One(Texture2D t, Color c)
		{
			s_draw.mainTexture = t; s_draw.color = c;
			CommandBuffer cb = new CommandBuffer(); cb.name = "H5Dirt";
			cb.SetRenderTarget(m_copy);
			cb.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.Ortho(0f, 1f, 0f, 1f, -1f, 1f));
			cb.DrawMesh(s_quad, Matrix4x4.identity, s_draw, 0, 0);
			try { Graphics.ExecuteCommandBuffer(cb); } finally { cb.Release(); }
		}

		// the car has its own paint back
		internal void Drop()
		{
			if (m_copy == null) return;
			foreach (Material m in m_mats) if (m != null && m.mainTexture == m_copy) m.mainTexture = m_paint;
			Count(-1); m_mats.Clear(); Free(m_copy); m_copy = null; m_paint = null; m_width = 0; m_smaller = -1f;
			m_shownNose = m_shownRest = m_shownDust = 0f;
		}
	}
}
