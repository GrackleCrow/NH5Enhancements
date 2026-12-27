// NH5 Enhancements - Grille Debris: the pictures of the dirt coat, plain numbers without Unity (tools/dirt_preview.cs shows them without the game).
// Where dirt lands on a body, in the layout of its paint, is in DirtMaps.bin (tools/make_dirt_maps.py). Here it becomes two pictures: the grille opening (cleaned at a pit stop) and the rest.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace H5PitRoad
{
	internal static class DirtPicture
	{
		internal const int W = 1024, H = 512, MAP = 128, OPEN = 256;
		private static readonly Dictionary<string, byte[]>[] s_files = new Dictionary<string, byte[]>[2];      // mesh name | vertex count -> runs
		private static float[] s_dust, s_spots;                // the same grain for every body, made once

		internal static byte[] Find(string mesh, int vertices) { return Find(0, "DirtMaps.bin", mesh, vertices); }
		internal static byte[] FindBrakes(string mesh, int vertices) { return Find(1, "BrakeMaps.bin", mesh, vertices); }

		private static byte[] Find(int file, string name, string mesh, int vertices)
		{
			if (s_files[file] == null)
			{
				Dictionary<string, byte[]> m = new Dictionary<string, byte[]>();
				using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
				{
					BinaryReader r = new BinaryReader(s);
					if (r.ReadUInt32() != 0x4d443548) throw new Exception(name + " is damaged");
					for (int n = r.ReadUInt16(); n > 0; n--)
					{
						string k = Encoding.ASCII.GetString(r.ReadBytes(r.ReadByte()));
						m[k] = r.ReadBytes(r.ReadInt32());
					}
				}
				s_files[file] = m;
			}
			byte[] b;
			return s_files[file].TryGetValue(mesh + "|" + vertices, out b) ? b : null;
		}

		// intake opening and everything else as RGBA, bottom row first. White-ish: the colour of the soil comes with the drawing. Slow (about 0.15 s): not on the game's own thread
		// crust = the packed clay of the Bristol dirt race (tester's photo, 2026-12-25), else dirt from beside the track
		internal static byte[][] Make(byte[] runs, bool crust)
		{
			float[] m = new float[MAP * MAP], open = new float[OPEN * OPEN];
			int o = 0;
			for (int i = 0; i + 1 < runs.Length; i += 2)
				for (int k = runs[i + 1]; k >= 0; k--, o++)
					if (o < m.Length) { int v = crust ? runs[i] & 15 : runs[i] >> 4; m[o] = v * v / 225f; }      // stored as square roots
					else if (o - m.Length < open.Length) open[o - m.Length] = runs[i] / 7f;
			Grain();
			m = Smooth(m);
			float[] wide = new float[open.Length];      // one step wider, so no clean line shows between the two before a stop
			for (int y = 0; y < OPEN; y++) for (int x = 0; x < OPEN; x++)
				for (int j = Math.Max(0, y - 1); j <= Math.Min(OPEN - 1, y + 1); j++) for (int i = Math.Max(0, x - 1); i <= Math.Min(OPEN - 1, x + 1); i++) wide[y * OPEN + x] = Math.Max(wide[y * OPEN + x], open[j * OPEN + i]);
			return new byte[][] { Layer(m, wide, false, crust), Layer(m, open, true, crust) };
		}

		// 2026-12-25 tester, with a photo of the #2 at a short track: "could we get something like this at short tracks with heavy braking?" Brake dust as a grey, grainy film behind and around the
		// wheels and low on the doors, black bits of rubber at the wheel openings and low on the nose. RGBA with its own colours. Same thread rule as Make
		internal static byte[] MakeBrakes(byte[] runs)
		{
			float[] film = new float[MAP * MAP], rub = new float[MAP * MAP];
			int o = 0;
			for (int i = 0; i + 1 < runs.Length; i += 2)
				for (int k = runs[i + 1]; k >= 0 && o < film.Length; k--, o++) { int a = runs[i] >> 4, b = runs[i] & 15; film[o] = a * a / 225f; rub[o] = b * b / 225f; }
			Grain();
			film = Smooth(film); rub = Smooth(rub);
			byte[] p = new byte[W * H * 4];
			Random r = new Random(11);
			for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
			{
				int i = y * W + x, j = ((y + H / 2) % H) * W + (x + W / 3) % W;      // not the same splashes as the soil
				float f = At(film, MAP, x, y), b = At(rub, MAP, x, y), fine = (float)r.NextDouble();
				float dust = Math.Min(0.80f, f * (0.35f + 0.55f * s_dust[i] + 0.75f * fine * fine));                    // grainy, like in the photo
				float bit = b <= 0.03f ? 0f : Step(1.13f - 0.79f * b, 1.18f - 0.79f * b, s_spots[j]) * 0.93f;      // hard edges: stuck on, not sprayed
				float al = 1f - (1f - dust) * (1f - bit), l = al <= 0.001f ? 0.1f : (0.17f * dust * (1f - bit) + 0.05f * bit) / al;
				p[i * 4] = (byte)(255f * l * 1.04f); p[i * 4 + 1] = (byte)(255f * l); p[i * 4 + 2] = (byte)(255f * l * 0.95f); p[i * 4 + 3] = (byte)(255f * al);
			}
			return p;
		}

		private static float[] Smooth(float[] m)      // the map has few steps
		{
			float[] r = new float[m.Length];
			for (int y = 0; y < MAP; y++) for (int x = 0; x < MAP; x++)
			{
				float s = 0f; int n = 0;
				for (int j = Math.Max(0, y - 1); j <= Math.Min(MAP - 1, y + 1); j++) for (int i = Math.Max(0, x - 1); i <= Math.Min(MAP - 1, x + 1); i++) { s += m[j * MAP + i]; n++; }
				r[y * MAP + x] = s / n;
			}
			return r;
		}

		private static float At(float[] m, int n, int x, int y)
		{
			float fy = Math.Max(0f, Math.Min(n - 1.001f, (y + 0.5f) * n / H - 0.5f)), fx = Math.Max(0f, Math.Min(n - 1.001f, (x + 0.5f) * n / W - 0.5f));
			int iy = (int)fy, ix = (int)fx, k = iy * n + ix; fy -= iy; fx -= ix;
			return (m[k] * (1f - fx) + m[k + 1] * fx) * (1f - fy) + (m[k + n] * (1f - fx) + m[k + n + 1] * fx) * fy;
		}

		// how much the crust rises here against a little further along: gives it light and dark sides
		private static float Lump(int i) { int j = (i + 3 * W + 2) % (W * H); return Math.Max(-0.25f, Math.Min(0.35f, 0.5f * (s_spots[i] - s_spots[j]) + 0.9f * (s_dust[i] - s_dust[j]) + 0.12f)); }

		private static byte[] Layer(float[] m, float[] open, bool outside, bool crusted)
		{
			byte[] p = new byte[W * H * 4];
			for (int y = 0; y < H; y++)
			{
				for (int x = 0; x < W; x++)
				{
					int i = y * W + x;
					float w = At(m, MAP, x, y), part = At(open, OPEN, x, y), al, l;
					if (outside) part = 1f - part;
					if (part <= 0.004f || w <= 0.001f) { p[i * 4] = p[i * 4 + 1] = p[i * 4 + 2] = 200; continue; }      // no dark rim where the picture is stretched
					if (crusted)
					{
						float film = w * 0.35f * (0.4f + s_dust[i]);                                        // thin, uneven
						float spot = Step(1.02f - 0.95f * w, 1.12f - 0.95f * w, s_spots[i]) * 0.95f;      // splashes, more and closer where much lands
						float crust = Step(0.44f, 0.54f, w + 0.55f * (s_dust[i] - 0.5f) + 0.22f * (s_spots[i] - 0.35f));      // packed on, with a torn edge
						al = Math.Min(0.99f, 1f - (1f - film) * (1f - spot) * (1f - crust));
						l = 0.62f + 0.30f * s_dust[i]; if (crust > 0f) l += crust * (0.7f * (Lump(i) - 0.12f) - 0.06f);      // lumps, lit from above
					}
					else
					{
						float dust = w * (0.5f + 0.8f * s_dust[i]);                                      // a film, uneven
						float spot = Step(1.02f - 0.95f * w, 1.12f - 0.95f * w, s_spots[i]) * 0.85f;      // splashes, more and closer where much lands
						al = Math.Min(0.94f, 1f - (1f - Math.Min(0.9f, dust)) * (1f - spot));
						l = 0.80f + 0.25f * s_dust[i] - 0.13f * spot;
					}
					al *= part;
					byte c = (byte)(255f * Math.Max(0f, Math.Min(1f, l)));
					p[i * 4] = p[i * 4 + 1] = p[i * 4 + 2] = c; p[i * 4 + 3] = (byte)(255f * al);
				}
			}
			return p;
		}

		private static float Step(float a, float b, float x) { x = Math.Max(0f, Math.Min(1f, (x - a) / (b - a))); return x * x * (3f - 2f * x); }

		private static void Grain()
		{
			if (s_spots != null) return;
			Random r = new Random(5);
			float[] d = new float[W * H], s = new float[W * H];
			float amp = 0.4f, sum = 0f;
			for (int cell = 128; cell >= 4; cell /= 2)      // cloudy film
			{
				int cw = W / cell, ch = H / cell; float[] g = new float[cw * ch];
				for (int i = 0; i < g.Length; i++) g[i] = (float)r.NextDouble();
				for (int y = 0; y < H; y++)
				{
					int y0 = y / cell, y1 = (y0 + 1) % ch; float fy = Step(0f, 1f, (y % cell) / (float)cell);
					for (int x = 0; x < W; x++)
					{
						int x0 = x / cell, x1 = (x0 + 1) % cw; float fx = Step(0f, 1f, (x % cell) / (float)cell);
						d[y * W + x] += amp * ((g[y0 * cw + x0] * (1f - fx) + g[y0 * cw + x1] * fx) * (1f - fy) + (g[y1 * cw + x0] * (1f - fx) + g[y1 * cw + x1] * fx) * fy);
					}
				}
				sum += amp; amp *= 0.72f;
			}
			for (int i = 0; i < d.Length; i++) d[i] = Math.Max(0f, Math.Min(1f, (d[i] / sum - 0.5f) * 2f + 0.5f));
			for (int n = 0; n < 70000; n++)      // splashes: many specks, few drops, drawn out along the car. v = from which amount on it is there
			{
				double q = r.NextDouble(); float rad = 0.35f + (float)(q * q * q * q * q) * 1.9f, len = rad * (1f + 2.5f * (float)(r.NextDouble() * r.NextDouble())), v = 0.12f + 0.88f * (float)r.NextDouble();
				int cx = r.Next(W), cy = r.Next(H), kx = (int)len + 1, ky = (int)rad + 1;
				for (int y = -ky; y <= ky; y++) for (int x = -kx; x <= kx; x++)
				{
					float ex = x / (len + 0.5f), ey = y / (rad + 0.5f), e = 1f - (float)Math.Sqrt(ex * ex + ey * ey);
					if (e <= 0f) continue;
					int i = ((cy + y + H) % H) * W + (cx + x + W) % W;
					s[i] = Math.Max(s[i], v * Math.Min(1f, 0.7f + 0.9f * e) * (0.8f + 0.4f * d[i]));
				}
			}
			s_dust = d; s_spots = s;
		}
	}
}
