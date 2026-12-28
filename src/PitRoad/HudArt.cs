// NH5 Enhancements - the drawn parts of the NASCAR 08 and 09 displays (HudEight.bin, HudNine.bin; made by tools/make_hud_eight.py and make_hud_nine.py): RGBA pictures one after the other, bottom row first, packed with deflate.
using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using UnityEngine;

namespace H5PitRoad
{
	internal static class HudArt
	{
		// sizes = width, height, width, height ...
		internal static byte[][] Read(string file, params int[] sizes)
		{
			byte[][] all = new byte[sizes.Length / 2][];
			using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(file)) using (DeflateStream d = new DeflateStream(s, CompressionMode.Decompress))
				for (int i = 0; i < all.Length; i++)
				{
					byte[] b = all[i] = new byte[sizes[i * 2] * sizes[i * 2 + 1] * 4]; int n = 0, k;
					while (n < b.Length && (k = d.Read(b, n, b.Length - n)) > 0) n += k;
					if (n != b.Length) throw new Exception(file + " is damaged");
				}
			return all;
		}
		internal static Texture2D Texture(byte[] raw, int w, int h, string name)
		{
			Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, true); t.name = name; t.wrapMode = TextureWrapMode.Clamp; t.hideFlags = HideFlags.HideAndDontSave;
			Color32[] c = new Color32[w * h]; for (int i = 0; i < c.Length; i++) c[i] = new Color32(raw[i * 4], raw[i * 4 + 1], raw[i * 4 + 2], raw[i * 4 + 3]);
			t.SetPixels32(c); t.Apply(true, true); return t;
		}
		internal static Sprite Sprite(Texture2D t, Rect r) { Sprite s = UnityEngine.Sprite.Create(t, r, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect); s.name = t.name; s.hideFlags = HideFlags.HideAndDontSave; return s; }
		internal static Sprite Sprite(Texture2D t) { return Sprite(t, new Rect(0f, 0f, t.width, t.height)); }
	}
}
