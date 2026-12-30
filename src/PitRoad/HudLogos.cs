// NH5 Enhancements - the round logo on the NASCAR 08 card (2026-12-27, tester). Another one every race, from
//   - the game's own pictures: round sponsor stickers of the paint booth (paintkit_decal_base.rab) and round track logos, read from the player's game, nothing is shipped with the mod;
//   - every .png in H5TrackLoader\hud_logos, for logos of your own.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace H5PitRoad
{
	internal static class HudLogos
	{
		private sealed class Entry
		{
			public string name, sprite, decal, file; public float x0, y0, x1, y1;      // the part that is shown, in % from the top left
			public Entry(string name, string sprite, string decal, float x0, float y0, float x1, float y1) { this.name = name; this.sprite = sprite; this.decal = decal; this.x0 = x0; this.y0 = y0; this.x1 = x1; this.y1 = y1; }
		}
		private static readonly Entry[] Game =
		{
			new Entry("Rheem", null, "00_dec_24", 18.1f, 19.1f, 82.1f, 83.1f), new Entry("Miller Welders", null, "00_dec_41", 1.7f, 30f, 41.5f, 69.8f), new Entry("Kelley Blue Book", null, "00_dec_31", 1.1f, 22.6f, 42.6f, 77.2f),
			new Entry("NAPA", null, "00_dec_06", 11.8f, 18.8f, 88f, 81.2f), new Entry("Mid-Ohio", "mid_ohio_logo", null, 20.3f, 20.4f, 79.8f, 79.7f), new Entry("Eldora", "eldora_logo", null, 15.4f, 20f, 84.6f, 80f),
		};
		private const string Bundle = "paintkit_decal_base.rab", Decals = "assets/paintkitassets/decals_base/";
		private const int SIZE = 256;
		private static string s_last; private static Texture2D s_mine;

		// null = nothing could be read. big = the file brings its own ring
		internal static Texture2D Pick(out string name, out bool big)
		{
			name = null; big = false; List<Entry> all = new List<Entry>(Game);
			try
			{
				string dir = Path.Combine(Path.Combine(Path.GetDirectoryName(Application.dataPath), "H5TrackLoader"), "hud_logos");
				if (Directory.Exists(dir)) foreach (string f in Directory.GetFiles(dir, "*.png")) all.Add(new Entry(Path.GetFileNameWithoutExtension(f), null, null, 0f, 0f, 100f, 100f) { file = f });
			}
			catch (Exception ex) { Entrypoint.Log("hud logos: folder not read: " + ex.Message); }
			System.Random r = new System.Random(Guid.NewGuid().GetHashCode());                             // not the game's own dice
			for (int i = all.Count - 1; i > 0; i--) { int k = r.Next(i + 1); Entry e = all[i]; all[i] = all[k]; all[k] = e; }
			int again = all.FindIndex(e => e.name == s_last); if (again >= 0) { Entry e = all[again]; all.RemoveAt(again); all.Add(e); }      // not twice in a row
			foreach (Entry e in all)
			{
				Texture2D t = null;
				try { t = Load(e); } catch (Exception ex) { Entrypoint.Log("hud logos: " + e.name + ": " + ex.Message); }
				if (t == null) continue;
				if (s_mine != null) UnityEngine.Object.Destroy(s_mine);
				s_mine = t; s_last = name = e.name; big = e.file != null; return t;
			}
			return null;
		}

		// 2026-12-27 tester, sponsor place of the ESPN ticker: "can have it cycle through different brands?": stickers of the paint booth that can be read on black, and the player's own files. The caller destroys them
		private static readonly int[] Wide = { 1, 2, 3, 5, 6, 7, 8, 9, 10, 11, 12, 13, 15, 16, 17, 18, 21, 22, 23, 24, 25, 26, 27, 29, 32, 33, 34, 35, 36, 37, 38, 43, 45, 47, 51, 53 };
		internal static List<Texture2D> Some(int most, out string names)
		{
			List<Texture2D> l = new List<Texture2D>(); names = ""; List<string> all = new List<string>(); System.Random r = new System.Random(Guid.NewGuid().GetHashCode()); AssetBundle b = null; bool ours = false;
			try
			{
				foreach (int i in Wide) all.Add(Decals + "00_dec_" + i.ToString("00") + ".tga");
				string dir = Path.Combine(Path.Combine(Path.GetDirectoryName(Application.dataPath), "H5TrackLoader"), "hud_logos"); if (Directory.Exists(dir)) all.AddRange(Directory.GetFiles(dir, "*.png"));
				for (int i = all.Count - 1; i > 0; i--) { int k = r.Next(i + 1); string s = all[i]; all[i] = all[k]; all[k] = s; }
				foreach (AssetBundle x in AssetBundle.GetAllLoadedAssetBundles()) if (x != null && x.Contains(Decals + "00_dec_06.tga")) { b = x; break; }
				if (b == null) { string p = Path.Combine(Path.Combine(Path.Combine(Application.streamingAssetsPath, "PC"), "AssetBundles"), Bundle); if (File.Exists(p)) { b = AssetBundle.LoadFromFile(p); ours = b != null; } }
				foreach (string s in all)
				{
					if (l.Count >= most) break; Texture2D t = null;
					try { if (!s.StartsWith(Decals, StringComparison.Ordinal)) t = Load(new Entry("", null, null, 0f, 0f, 100f, 100f) { file = s }); else if (b != null) { Texture2D d = b.LoadAsset<Texture2D>(s); if (d != null) t = Cut(d, new Rect(0f, 0f, 1f, 1f)); } }
					catch (Exception ex) { Entrypoint.Log("hud logos: " + Path.GetFileName(s) + ": " + ex.Message); }
					if (t != null) { l.Add(t); names += (names == "" ? "" : ", ") + Path.GetFileNameWithoutExtension(s); }
				}
			}
			catch (Exception ex) { Entrypoint.Log("hud logos: no brands: " + ex.Message); }
			finally { if (ours) b.Unload(true); }
			if (names == "") names = "none"; return l;
		}

		// 2026-12-28 tester. The colour a picture stands on: the one of its own edge if it brings a background, else a dark shade of its main colour, white or
		// black - whichever most of the picture can be told apart from (contrast above 3). A white logo on the white box was not to be seen. Tried on all stickers of Wide.
		internal static readonly Color White = new Color(0.96f, 0.96f, 0.97f), Dark = new Color(0.055f, 0.07f, 0.1f);
		internal static Color Behind(Texture2D t, Rect uv)
		{
			const int N = 96; RenderTexture old = RenderTexture.active, rt = null; Texture2D c = null; bool srgb = GL.sRGBWrite; Color[] p;
			try
			{
				rt = RenderTexture.GetTemporary(N, N, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); GL.sRGBWrite = true; Graphics.Blit(t, rt, new Vector2(uv.width, uv.height), new Vector2(uv.x, uv.y));
				RenderTexture.active = rt; c = new Texture2D(N, N, TextureFormat.RGBA32, false); c.ReadPixels(new Rect(0f, 0f, N, N), 0, 0, false); p = c.GetPixels();
			}
			catch (Exception ex) { Entrypoint.Log("hud logos: background: " + ex.Message); return White; }
			finally { GL.sRGBWrite = srgb; RenderTexture.active = old; if (rt != null) RenderTexture.ReleaseTemporary(rt); if (c != null) UnityEngine.Object.Destroy(c); }
			return Behind(p, N);
		}
		internal static Color Behind(Color[] p, int n)
		{
			List<Color> all = new List<Color>(), edge = new List<Color>(); int border = 0;
			for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
			{
				int d = Math.Min(Math.Min(x, y), Math.Min(n - 1 - x, n - 1 - y)); bool rim = d == 1 || d == 2; if (rim) border++; Color q = p[y * n + x]; if (q.a <= 0.78f) continue; all.Add(q); if (rim) edge.Add(q);
			}
			if (all.Count == 0) return White;
			if (edge.Count > 0.85f * border)
			{
				float r = 0f, g = 0f, b = 0f; foreach (Color q in edge) { r += q.r; g += q.g; b += q.b; } Color m = new Color(r / edge.Count, g / edge.Count, b / edge.Count); int same = 0;
				foreach (Color q in edge) if (Math.Abs(q.r - m.r) + Math.Abs(q.g - m.g) + Math.Abs(q.b - m.b) < 0.25f) same++; if (same > 0.8f * edge.Count) return m;
			}
			int[] hues = new int[12]; Vector3[] sum = new Vector3[12]; int coloured = 0, k = 0;
			foreach (Color q in all)
			{
				float h, s, v; Color.RGBToHSV(q, out h, out s, out v); if (s <= 0.45f || v <= 0.3f) continue; coloured++; int i = (int)(h * 12f + 0.5f) % 12; hues[i]++; sum[i] += new Vector3(q.r, q.g, q.b);
			}
			for (int i = 1; i < 12; i++) if (hues[i] > hues[k]) k = i;
			float white = Told(all, White) + 0.03f, dark = Told(all, Dark); Color best = white >= dark ? White : Dark; float most = Math.Max(white, dark);
			if (coloured > 0.04f * all.Count && hues[k] < 0.4f * all.Count)                                    // a logo all of one colour is too faint on its own dark shade
			{
				Vector3 m = sum[k] / hues[k]; float light = 0.3f * m.x + 0.59f * m.y + 0.11f * m.z; m *= Math.Min(1f, 0.17f / Math.Max(light, 0.01f)); Color deep = new Color(m.x, m.y, m.z); if (Told(all, deep) + 0.05f > most) best = deep;
			}
			return best;
		}
		private static float Light(Color c) { return 0.05f + 0.2126f * Mathf.Pow(c.r, 2.2f) + 0.7152f * Mathf.Pow(c.g, 2.2f) + 0.0722f * Mathf.Pow(c.b, 2.2f); }
		private static float Told(List<Color> all, Color back)      // the share of the picture that can be told apart from it
		{
			float b = Light(back); int k = 0; foreach (Color q in all) { float a = Light(q); if ((a > b ? a / b : b / a) > 3f) k++; } return k / (float)all.Count;
		}

		private static Texture2D Load(Entry e)
		{
			if (e.file != null)
			{
				Texture2D f = new Texture2D(2, 2, TextureFormat.RGBA32, false);
				try { return ImageConversion.LoadImage(f, File.ReadAllBytes(e.file)) && f.width > 8 && f.height > 8 ? Cut(f, new Rect(0f, 0f, 1f, 1f)) : null; } finally { UnityEngine.Object.Destroy(f); }
			}
			Rect part = new Rect(e.x0 / 100f, 1f - e.y1 / 100f, (e.x1 - e.x0) / 100f, (e.y1 - e.y0) / 100f);
			if (e.sprite != null)
			{
				foreach (Texture2D t in Resources.FindObjectsOfTypeAll<Texture2D>()) if (t != null && t.name == e.sprite) return Cut(t, part);      // there only while the game has it loaded
				return null;
			}
			AssetBundle b = null; bool ours = false;
			foreach (AssetBundle x in AssetBundle.GetAllLoadedAssetBundles()) if (x != null && x.Contains(Decals + e.decal + ".tga")) { b = x; break; }
			if (b == null)
			{
				string p = Path.Combine(Path.Combine(Path.Combine(Application.streamingAssetsPath, "PC"), "AssetBundles"), Bundle); if (!File.Exists(p)) return null;
				b = AssetBundle.LoadFromFile(p); ours = b != null; if (b == null) return null;
			}
			Texture2D d = null;
			try { d = b.LoadAsset<Texture2D>(Decals + e.decal + ".tga"); return d == null ? null : Cut(d, part); } finally { if (ours) b.Unload(true); }      // ours is a copy
		}

		// a small copy of one part, with the smaller sizes a picture needs to look clean at 90 pixels
		private static Texture2D Cut(Texture2D t, Rect part)
		{
			float w = part.width * t.width, h = part.height * t.height, k = SIZE / Math.Max(w, h); int tw = Math.Max(16, Mathf.RoundToInt(w * k)), th = Math.Max(16, Mathf.RoundToInt(h * k));
			RenderTexture old = RenderTexture.active, rt = RenderTexture.GetTemporary(tw, th, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); bool srgb = GL.sRGBWrite;
			try
			{
				GL.sRGBWrite = true; Graphics.Blit(t, rt, new Vector2(part.width, part.height), new Vector2(part.x, part.y)); RenderTexture.active = rt;
				Texture2D c = new Texture2D(tw, th, TextureFormat.RGBA32, true); c.name = "H5Logo"; c.wrapMode = TextureWrapMode.Clamp; c.hideFlags = HideFlags.HideAndDontSave;
				c.ReadPixels(new Rect(0f, 0f, tw, th), 0, 0, false); c.Apply(true, true); return c;
			}
			finally { GL.sRGBWrite = srgb; RenderTexture.active = old; RenderTexture.ReleaseTemporary(rt); }
		}
	}
}
