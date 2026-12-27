// NH5 Enhancements - the pictures of the "Classic" tag (2026-12-26, tester's photo of an old NASCAR game: a dark green balloon with a glowing edge and a point at the bottom, in it an oval in the colour of
// the car with the number). Drawn here, no file. Grey / white, so that the Image colour makes them green, red or the colour of the car. Row 0 is the bottom one, as in a Unity texture.
using System;

namespace H5PitRoad
{
	internal static class PinPicture
	{
		internal const int W = 280, H = 200;
		internal const float CX = 140f, TIP = 25f, CY = 111f;                               // the point, the middle of both ovals
		internal const float OA = 95f, OB = 50f;                                            // the inner oval: half width, half height
		private const float A = 110f, B = 63f, GLOW = 24f;

		// red = green = blue = brightness, then alpha
		internal static byte[] Balloon(bool glow)
		{
			byte[] o = new byte[W * H * 4];
			double k = A / B, deep = (CY - TIP) * k, sin = A / deep, cos = Math.Sqrt(1 - sin * sin), len = deep * cos;      // stretched in y the oval is a circle, and the sides touch it as straight lines
			for (int y = 0; y < H; y++)
				for (int x = 0; x < W; x++)
				{
					double px = Math.Abs(x + 0.5 - CX), py = (y + 0.5 - TIP) * k, t = px * sin + py * cos, d, nx, ny;
					if (t < 0) { d = Math.Sqrt(px * px + py * py); nx = px / Math.Max(d, 1e-6); ny = py / Math.Max(d, 1e-6); }
					else if (t < len) { d = px * cos - py * sin; nx = cos; ny = -sin; }
					else { double r = Math.Sqrt(px * px + (py - deep) * (py - deep)); d = r - A; nx = px / Math.Max(r, 1e-6); ny = (py - deep) / Math.Max(r, 1e-6); }
					d /= Math.Max(0.2, Math.Sqrt(nx * nx + ny * ny * k * k));                    // back to pixels, below 0 = inside
					double edge = glow ? Step(-5, 0.5, d) : 0, v = 0.5 + 0.5 * edge, a;                     // dark inside, bright at the edge
					if (!glow) a = Math.Max(0, Math.Min(1, 0.5 - d)); else if (d <= 0) a = 1; else { double g = Math.Max(0, 1 - d / GLOW); a = 0.85 * g * g + 0.15 * Math.Max(0, 1 - d); }
					Put(o, x, y, v, a * (1 - OvalAt(x, y, 2.5)));                                 // nothing under the oval: half faded it would shine through
				}
			return o;
		}

		// the oval in the plate's colour with the number in it, one picture (two on top of each other show their overlap while the tag fades: tester's screenshots of test71). number: w x h, row 0 at the bottom
		internal static byte[] Oval(byte pr, byte pg, byte pb, byte[] number, int w, int h)
		{
			byte[] o = new byte[W * H * 4];
			int left = (int)Math.Round(CX - w * 0.5), low = (int)Math.Round(CY - h * 0.5);
			for (int y = (int)(CY - OB) - 2; y < CY + OB + 2; y++)
				for (int x = (int)(CX - OA) - 2; x < CX + OA + 2; x++)
				{
					int i = (y * W + x) * 4, u = x - left, v = y - low, n = u >= 0 && v >= 0 && u < w && v < h ? (v * w + u) * 4 : -1, a = n < 0 ? 0 : number[n + 3];
					o[i] = Mix(pr, n < 0 ? pr : number[n], a); o[i + 1] = Mix(pg, n < 0 ? pg : number[n + 1], a); o[i + 2] = Mix(pb, n < 0 ? pb : number[n + 2], a);
					o[i + 3] = (byte)(255 * OvalAt(x, y, 0));
				}
			return o;
		}

		private static byte Mix(int under, int over, int a) { return (byte)((under * (255 - a) + over * a + 127) / 255); }

		// 1 inside the oval, 0 outside, soft over a pixel; smaller by "less" pixels
		private static double OvalAt(int x, int y, double less)
		{
			double px = (x + 0.5 - CX) / OA, py = (y + 0.5 - CY) / OB, r = Math.Sqrt(px * px + py * py), g = Math.Sqrt(px * px / (OA * OA) + py * py / (OB * OB));
			return r < 1e-6 ? 1 : Math.Max(0, Math.Min(1, 0.5 - less - (r - 1) * r / Math.Max(g, 1e-9)));
		}

		private static void Put(byte[] o, int x, int y, double v, double a) { int i = (y * W + x) * 4; o[i] = o[i + 1] = o[i + 2] = (byte)(255 * v); o[i + 3] = (byte)(255 * a); }
		private static double Step(double a, double b, double x) { double t = Math.Max(0, Math.Min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t); }
	}
}
