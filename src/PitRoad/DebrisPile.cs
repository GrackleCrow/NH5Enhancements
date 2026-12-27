// NH5 Enhancements - Grille Debris: the pieces themselves (2026-12-24). Plain numbers only (no Unity), so tools/debris_preview.sh can draw them on a body without the game.
// A piece is a small crumpled patch that follows the nose: every point is put on the body's own front surface (NoseTable.cs) plus a few mm.
using System;
using System.Collections.Generic;

namespace H5PitRoad
{
	internal sealed class Nose
	{
		public const int NX = 25, NY = 9;
		public const float X0 = -0.48f, CELL = 0.04f;
		private readonly float[] m_z; private readonly float m_y0; private readonly byte[] m_dent;
		private const int DX = 13, DY = 5, REC = 11;               // dents: 3 levels x (x y z) in 2.6 mm, 2 damage zones
		public const int ZONES = 13;
		public float Y0 { get { return m_y0; } }
		public float Y1 { get { return m_y0 + (NY - 1) * CELL; } }

		private Nose(float y0, float[] z, byte[] dent) { m_y0 = y0; m_z = z; m_dent = dent; }

		// by mesh name and vertex count; a body that is not in the table = null
		public static Nose Find(string mesh, int verts)
		{
			mesh = mesh.Replace("(Clone)", "").Replace(" Instance", "").Trim();
			string key = mesh + "|" + verts + "|";
			foreach (string d in NoseTable.Data)
			{
				if (!d.StartsWith(key, StringComparison.Ordinal)) continue;
				string[] p = d.Split('|');
				byte[] b = Convert.FromBase64String(p[3]);
				byte[] dent = p.Length > 4 ? Convert.FromBase64String(p[4]) : null;
				if (b.Length != NX * NY * 2 || dent == null || dent.Length != DX * DY * REC) return null;
				float[] z = new float[NX * NY];
				for (int i = 0; i < z.Length; i++) z[i] = BitConverter.ToUInt16(b, i * 2) * 0.001f;
				return new Nose(float.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture), z, dent);
			}
			return null;
		}

		public float Z(float x, float y)
		{
			float u = Math.Max(0f, Math.Min(NX - 1.001f, (x - X0) / CELL)), v = Math.Max(0f, Math.Min(NY - 1.001f, (y - m_y0) / CELL));
			int i = (int)u, j = (int)v; u -= i; v -= j;
			return (m_z[j * NX + i] * (1 - u) + m_z[j * NX + i + 1] * u) * (1 - v) + (m_z[(j + 1) * NX + i] * (1 - u) + m_z[(j + 1) * NX + i + 1] * u) * v;
		}

		// how far the game's body shader moves each dent point now. blends = 3 levels x ZONES (0-1), its own rule: per level the stronger of the point's two zones,
		// all three scaled down together when they add up to more than 1
		public float[] Bend(float[][] blends)
		{
			float[] o = new float[DX * DY * 3];
			for (int i = 0; i < DX * DY; i++)
			{
				int at = i * REC, a = Math.Min(ZONES - 1, (int)m_dent[at + 9]), b = Math.Min(ZONES - 1, (int)m_dent[at + 10]);
				float w0 = Math.Max(blends[0][a], blends[0][b]), w1 = Math.Max(blends[1][a], blends[1][b]), w2 = Math.Max(blends[2][a], blends[2][b]), sum = Math.Max(1f, w0 + w1 + w2);
				for (int k = 0; k < 3; k++)
					o[i * 3 + k] = ((sbyte)m_dent[at + k] * w0 + (sbyte)m_dent[at + 3 + k] * w1 + (sbyte)m_dent[at + 6 + k] * w2) / sum * 0.0026f;
			}
			return o;
		}

		// adds that move to a point
		public void Move(float[] bend, ref float x, ref float y, ref float z)
		{
			float u = Math.Max(0f, Math.Min(DX - 1.001f, (x - X0) / (2 * CELL))), v = Math.Max(0f, Math.Min(DY - 1.001f, (y - m_y0) / (2 * CELL)));
			int i = (int)u, j = (int)v, a = (j * DX + i) * 3, b = a + DX * 3; u -= i; v -= j;
			float w00 = (1 - u) * (1 - v), w10 = u * (1 - v), w01 = (1 - u) * v, w11 = u * v;
			x += bend[a] * w00 + bend[a + 3] * w10 + bend[b] * w01 + bend[b + 3] * w11;
			y += bend[a + 1] * w00 + bend[a + 4] * w10 + bend[b + 1] * w01 + bend[b + 4] * w11;
			z += bend[a + 2] * w00 + bend[a + 5] * w10 + bend[b + 2] * w01 + bend[b + 5] * w11;
		}

		// the point h metres off the surface
		public void Point(float x, float y, float h, out float px, out float py, out float pz)
		{
			x = Math.Max(-0.47f, Math.Min(0.47f, x)); y = Math.Max(m_y0, Math.Min(Y1, y));
			float nx = -(Z(x + 0.02f, y) - Z(x - 0.02f, y)) / 0.04f, ny = -(Z(x, y + 0.02f) - Z(x, y - 0.02f)) / 0.04f;
			float l = (float)Math.Sqrt(nx * nx + ny * ny + 1f);
			px = x + nx / l * h; py = y + ny / l * h; pz = Z(x, y) + h / l;
		}
	}

	internal sealed class DebrisPile
	{
		private struct Kind { public int cell, weight, corners; public float min, max, aspect, lift; public Kind(int c, int w, float a, float b, float asp, float l, int k) { cell = c; weight = w; min = a; max = b; aspect = asp; lift = l; corners = k; } }
		// texture cell, how often, half length in m, length / width, how far it stands off, 4 = rectangle, 2 = leaf, 0 = irregular
		private static readonly Kind[] Kinds = {
			new Kind(0, 3, 0.035f, 0.070f, 1.5f, 0.012f, 4),       // paper wrapper
			new Kind(1, 2, 0.028f, 0.055f, 1.3f, 0.014f, 4),       // foil
			new Kind(2, 1, 0.040f, 0.060f, 1.4f, 0.012f, 4),       // snack bag
			new Kind(3, 5, 0.025f, 0.040f, 1.7f, 0.007f, 2),       // leaf, brown
			new Kind(4, 4, 0.025f, 0.040f, 1.7f, 0.007f, 2),       // leaf, tan
			new Kind(5, 7, 0.018f, 0.045f, 2.8f, 0.007f, 0),       // tire rubber
			new Kind(6, 2, 0.040f, 0.080f, 1.2f, 0.016f, 0),       // plastic bag
			new Kind(7, 2, 0.025f, 0.045f, 1.6f, 0.010f, 0) };     // grass
		// from a wreck: bits of other cars
		private static readonly Kind[] Wreck = {
			new Kind(8, 4, 0.025f, 0.070f, 1.5f, 0.014f, 0),       // painted body panel, light
			new Kind(9, 4, 0.025f, 0.075f, 1.7f, 0.014f, 0),       // painted body panel, two colours
			new Kind(10, 5, 0.020f, 0.065f, 1.9f, 0.012f, 0),      // black plastic
			new Kind(11, 2, 0.035f, 0.060f, 2.6f, 0.012f, 4),      // tape
			new Kind(RUBBER, 3, 0.025f, 0.050f, 2.8f, 0.009f, 0) };
		// from beside the track (2026-12-24 tester): grass = dark soil and tufts, sand and dirt = lighter soil
		private static readonly Kind[] Grass = {
			new Kind(12, 4, 0.035f, 0.090f, 1.5f, 0.004f, 0),      // smear
			new Kind(13, 5, 0.012f, 0.032f, 1.2f, 0.016f, 0),      // clod
			new Kind(TUFT, 4, 0.022f, 0.050f, 2.4f, 0.012f, 0) };
		private static readonly Kind[] Dirt = {
			new Kind(15, 6, 0.040f, 0.100f, 1.5f, 0.004f, 0),
			new Kind(13, 3, 0.010f, 0.028f, 1.2f, 0.014f, 0) };
		public const int ROAD = 0, WRECK = 1, GRASS = 2, DIRT = 3;
		private const int RUBBER = 5, SEG = 10, TUFT = 14;

		private readonly Nose m_nose; private readonly Random m_rnd;
		private readonly List<float[]> m_spots = new List<float[]>();
		public readonly List<float> Pos = new List<float>(), Uv = new List<float>();       // triangles, 3 points each, not shared (a hard crease between them)
		public int Count { get { return m_spots.Count; } }
		public int Soil { get { int n = 0; foreach (float[] s in m_spots) if (s[5] > 0f) n++; return n; } }

		// the points where they are on the bent nose
		public float[] Bent(float[] bend)
		{
			float[] o = Pos.ToArray();
			for (int i = 0; i + 2 < o.Length; i += 3) m_nose.Move(bend, ref o[i], ref o[i + 1], ref o[i + 2]);
			return o;
		}

		public DebrisPile(Nose nose, int seed) { m_nose = nose; m_rnd = new Random(seed); }

		public void Clear() { m_spots.Clear(); Pos.Clear(); Uv.Clear(); }

		private float R(float a, float b) { return a + (b - a) * (float)m_rnd.NextDouble(); }

		// one more piece, with a few bits of rubber around the grille (soil: specks of it)
		public void Add(int from_)
		{
			bool wreck = from_ == WRECK, soil = from_ == GRASS || from_ == DIRT;
			Kind[] set = wreck ? Wreck : from_ == GRASS ? Grass : from_ == DIRT ? Dirt : Kinds;
			int sum = 0, k = 0;
			foreach (Kind q in set) sum += q.weight;
			int r = m_rnd.Next(sum);
			while (r >= set[k].weight) r -= set[k++].weight;
			Kind kind = set[k];
			float size = R(kind.min, kind.max), x = 0f, y = 0f, best = -9f;
			for (int t = 0; t < 12; t++)                           // the freest of 12 places, near the middle
			{
				float cx = Math.Max(-0.36f, Math.Min(0.36f, (R(-1f, 1f) + R(-1f, 1f)) * 0.24f)), cy = R(m_nose.Y0 + 0.04f, m_nose.Y1 - 0.05f), free = 1f;
				if (soil) { cx = R(-0.42f, 0.42f); cy = Low(); }       // thrown up from below, over the whole width
				foreach (float[] s in m_spots) free = Math.Min(free, (float)Math.Sqrt((s[0] - cx) * (s[0] - cx) + (s[1] - cy) * (s[1] - cy)) - s[2] - size);
				if (free > best) { best = free; x = cx; y = cy; }
				if (best > 0f) break;
			}
			int from = Pos.Count;
			if (soil && (kind.cell == 12 || kind.cell == 15)) Spatter(kind, x, y, size);
			else Patch(kind, x, y, size, R(0f, 6.283f), SEG);
			if (soil)
				for (int i = m_rnd.Next(8, 15); i > 0; i--)
					Patch(from_ == GRASS ? Grass[1] : Dirt[0], R(-0.45f, 0.45f), Low(), R(0.003f, 0.009f), R(0f, 6.283f), 5);
			else for (int i = m_rnd.Next(4, 9); i > 0; i--)
				Patch(Kinds[RUBBER], R(-0.42f, 0.42f), R(m_nose.Y0 + 0.01f, m_nose.Y1 - 0.02f), R(0.004f, 0.010f), R(0f, 6.283f), 5);
			m_spots.Add(new float[] { x, y, size * 0.8f, (soil ? kind.cell == TUFT : !wreck && k != RUBBER) ? 1f : 0f, Pos.Count - from, soil ? 1f : 0f });      // place, size, loose (paper, plastic, leaves, grass), numbers in Pos, soil
		}

		// a splash of soil: a small splat and fine bits around it, thinner further out (one big patch looked like a rock)
		private void Spatter(Kind kind, float x, float y, float size)
		{
			Patch(kind, x, y, size * R(0.18f, 0.28f), R(0f, 6.283f), SEG);
			float turn = R(0.9f, 2.2f), ca = (float)Math.Cos(turn), sa = (float)Math.Sin(turn);      // drawn out mostly upwards
			for (int i = m_rnd.Next(26, 40); i > 0; i--)
			{
				float a = R(0f, 6.283f), d = R(0.1f, 1f) * R(0.5f, 1.3f) * size, u = (float)Math.Cos(a) * d * 1.3f, v = (float)Math.Sin(a) * d * 0.7f;
				Patch(kind, x + u * ca - v * sa, y + u * sa + v * ca, R(0.003f, 0.012f) * (1.25f - 0.6f * Math.Min(1f, d / size)), turn + R(-0.5f, 0.5f), 5);
			}
		}

		private float Low() { float f = R(0f, 1f); return m_nose.Y0 + 0.01f + (m_nose.Y1 - m_nose.Y0 - 0.04f) * f * (0.35f + 0.65f * f); }

		public int Loose { get { int n = 0; foreach (float[] s in m_spots) if (s[3] > 0f) n++; return n; } }

		// one loose piece falls off, with the bits that came with it; false = nothing loose is left
		public bool DropLoose()
		{
			int n = Loose;
			if (n == 0) return false;
			n = m_rnd.Next(n);
			for (int i = 0, at = 0; i < m_spots.Count; at += (int)m_spots[i++][4])
			{
				if (m_spots[i][3] <= 0f || n-- > 0) continue;
				int len = (int)m_spots[i][4];
				Pos.RemoveRange(at, len); Uv.RemoveRange(at / 3 * 2, len / 3 * 2);
				m_spots.RemoveAt(i);
				return true;
			}
			return false;
		}

		private void Patch(Kind kind, float cx, float cy, float size, float turn, int seg)
		{
			float ca = (float)Math.Cos(turn), sa = (float)Math.Sin(turn), wide = size / kind.aspect * R(0.85f, 1.15f), lift = Math.Min(kind.lift, size * 0.5f);
			float[,] ring = new float[2 * seg, 5];                 // inner and outer ring: x y z u v
			float[] mid = new float[5];
			Fill(cx, cy, R(0.4f, 1f) * lift, 0f, 0f, mid);
			for (int i = 0; i < seg; i++)
			{
				double a = i * 2 * Math.PI / seg + 0.35;
				float c = (float)Math.Cos(a), s = (float)Math.Sin(a), rad;
				if (kind.corners == 4) rad = Math.Min(1.35f, 1f / Math.Max(Math.Abs(c), Math.Abs(s))) * R(0.88f, 1.02f);
				else if (kind.corners == 2) { rad = R(0.92f, 1.05f); s *= 0.35f + 0.65f * Math.Abs(s); }
				else rad = R(0.65f, 1.1f);
				for (int o = 0; o < 2; o++)
				{
					float f = o == 0 ? R(0.45f, 0.62f) : rad, u = c * f, v = s * f, lx = u * size, ly = v * wide;
					float h = o == 0 ? R(0.15f, 1f) * lift : 0.002f + R(0f, 1f) * R(0f, 1f) * lift;      // most of the edge lies on the body, some corners stand up
					float[] p = new float[5];
					Fill(cx + lx * ca - ly * sa, cy + lx * sa + ly * ca, h, u, v, p);
					for (int n = 0; n < 5; n++) ring[o * seg + i, n] = p[n];
				}
			}
			for (int i = 0; i < seg; i++)
			{
				int j = (i + 1) % seg;
				if (seg < SEG) { Tri(kind.cell, mid, Row(ring, seg + i), Row(ring, seg + j)); continue; }      // tiny bits: no inner ring
				Tri(kind.cell, mid, Row(ring, i), Row(ring, j));
				Tri(kind.cell, Row(ring, i), Row(ring, seg + i), Row(ring, seg + j));
				Tri(kind.cell, Row(ring, i), Row(ring, seg + j), Row(ring, j));
			}
		}

		private static float[] Row(float[,] a, int i) { return new float[] { a[i, 0], a[i, 1], a[i, 2], a[i, 3], a[i, 4] }; }

		private void Fill(float x, float y, float h, float u, float v, float[] p)
		{
			m_nose.Point(x, y, Math.Max(0.0015f, h), out p[0], out p[1], out p[2]);
			p[3] = u; p[4] = v;
		}

		// Unity: x right, y up, z forward (left-handed), a face is seen from the side where its points run clockwise. Seen from the front of the car x runs to the left,
		// so the rings, which turn from x to y, already run clockwise there.
		private void Tri(int cell, float[] a, float[] b, float[] c)
		{
			foreach (float[] p in new float[][] { a, b, c })
			{
				Pos.Add(p[0]); Pos.Add(p[1]); Pos.Add(p[2]);
				Uv.Add((cell % 4 + 0.5f + Math.Max(-1f, Math.Min(1f, p[3] / 1.4f)) * 0.46f) / 4f);
				Uv.Add((cell / 4 + 0.5f + Math.Max(-1f, Math.Min(1f, p[4] / 1.4f)) * 0.46f) / 4f);
			}
		}

		// ------------------------------------------------------------------ picture of the pieces: 4 x 4 cells of 64 pixels, r g b per pixel, first row = bottom
		public const int TEX = 256;
		public static byte[] Picture()
		{
			byte[] o = new byte[TEX * TEX * 3];
			Random rnd = new Random(5);
			float[] noise = new float[17 * 17];
			for (int cell = 0; cell < 16; cell++)
			{
				for (int i = 0; i < noise.Length; i++) noise[i] = (float)rnd.NextDouble();
				for (int y = 0; y < 64; y++)
					for (int x = 0; x < 64; x++)
					{
						float u = (x - 31.5f) / 32f, v = (y - 31.5f) / 32f, r, g, b;
						float fx = x / 4f, fy = y / 4f; int ix = (int)fx, iy = (int)fy; fx -= ix; fy -= iy;
						float n = (noise[iy * 17 + ix] * (1 - fx) + noise[iy * 17 + ix + 1] * fx) * (1 - fy) + (noise[(iy + 1) * 17 + ix] * (1 - fx) + noise[(iy + 1) * 17 + ix + 1] * fx) * fy;
						float grain = (float)rnd.NextDouble();
						switch (cell)
						{
							case 0: r = 0.66f; g = 0.62f; b = 0.54f; if (Math.Abs(v) < 0.16f || Math.Abs(Math.Abs(v) - 0.30f) < 0.04f) { r = 0.45f; g = 0.15f; b = 0.12f; } break;
							case 1: r = 0.55f; g = 0.56f; b = 0.58f; if (Math.Abs(u + v * 0.3f) < 0.14f) { r = 0.16f; g = 0.24f; b = 0.45f; } break;
							case 2: r = 0.52f; g = 0.36f; b = 0.12f; if (u * u + v * v < 0.10f) { r = 0.55f; g = 0.48f; b = 0.36f; } break;
							case 3: r = 0.30f; g = 0.17f; b = 0.07f; if (Math.Abs(v) < 0.03f || Math.Abs(Math.Abs(v) - Math.Abs((u * 3f + 9f) % 1f - 0.5f) * 0.4f) < 0.02f) { r = 0.40f; g = 0.27f; b = 0.13f; } break;
							case 4: r = 0.48f; g = 0.33f; b = 0.14f; if (Math.Abs(v) < 0.03f) { r = 0.33f; g = 0.21f; b = 0.09f; } break;
							case 5: r = g = b = 0.045f; break;
							case 6: r = 0.56f; g = 0.55f; b = 0.52f; break;
							case 7: r = 0.24f; g = 0.27f; b = 0.09f; if ((x * 7 + y) % 9 < 3) { r = 0.38f; g = 0.35f; b = 0.16f; } break;
							case 8: r = 0.60f; g = 0.59f; b = 0.57f; if (v > 0.35f + u * 0.4f) { r = 0.10f; g = 0.12f; b = 0.22f; } break;
							case 9: r = 0.45f; g = 0.08f; b = 0.07f; if (v < -0.1f + u * 0.7f) { r = 0.09f; g = 0.16f; b = 0.40f; } break;
							case 10: r = g = b = 0.075f; if (Math.Abs(u - v * 0.5f) < 0.03f) r = g = b = 0.17f; break;
							case 11: r = 0.42f; g = 0.43f; b = 0.44f; break;
							case 12: r = 0.29f; g = 0.20f; b = 0.12f; break;
							case 13: r = 0.22f; g = 0.15f; b = 0.09f; break;
							case 14: r = 0.20f; g = 0.30f; b = 0.08f; if ((x * 5 + y) % 11 < 4) { r = 0.32f; g = 0.36f; b = 0.13f; } break;
							case 15: r = 0.46f; g = 0.35f; b = 0.23f; break;
							default: r = g = b = 0.2f; break;
						}
						float m = (0.38f + 0.62f * n) * (0.92f + 0.08f * grain);        // road dirt
						int at = (((cell / 4) * 64 + y) * TEX + (cell % 4) * 64 + x) * 3;
						o[at] = (byte)(r * m * 255f); o[at + 1] = (byte)(g * m * 255f); o[at + 2] = (byte)(b * m * 255f);
					}
			}
			return o;
		}
	}
}
