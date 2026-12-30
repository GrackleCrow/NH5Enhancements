// compiles the patched shaders with Microsoft's d3dcompiler_47.dll (run under wine): compile.exe SRCDIR OUTDIR
using System; using System.IO; using System.Runtime.InteropServices;
static class P {
	[StructLayout(LayoutKind.Sequential)] struct Macro { public IntPtr name, def; }
	[ComImport, Guid("8BA5FB08-5195-40e2-AC58-0D989C3A0102"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface Blob { [PreserveSig] IntPtr Ptr(); [PreserveSig] IntPtr Size(); }
	[DllImport("d3dcompiler_47.dll", CharSet = CharSet.Unicode)] static extern int D3DCompileFromFile(string file, Macro[] m, IntPtr inc, [MarshalAs(UnmanagedType.LPStr)] string entry, [MarshalAs(UnmanagedType.LPStr)] string target, uint f1, uint f2, out Blob code, out Blob err);
	[DllImport("d3dcompiler_47.dll")] static extern int D3DDisassemble(IntPtr data, IntPtr size, uint flags, IntPtr comments, out Blob text);
	static byte[] Get(Blob b) { var r = new byte[(int)b.Size()]; Marshal.Copy(b.Ptr(), r, 0, r.Length); return r; }
	static int Main(string[] a) {
		string[] pass = { "prepare_inputs", "luma_pyramid", "shading_change_pyramid", "shading_change", "prepare_reactivity", "luma_instability", "accumulate", "rcas", "clear" };
		string[] defs = { "FFX_FSR3UPSCALER_OPTION_LOW_RESOLUTION_MOTION_VECTORS", "FFX_FSR3UPSCALER_OPTION_INVERTED_DEPTH", "FFX_FSR3UPSCALER_OPTION_APPLY_SHARPENING", "FFX_FSR3UPSCALER_OPTION_HDR_COLOR_INPUT", "SHADER_API_D3D11" };
		int bad = 0;
		foreach (string p in pass) {
			var m = new Macro[defs.Length + 1]; for (int i = 0; i < defs.Length; i++) { m[i].name = Marshal.StringToHGlobalAnsi(defs[i]); m[i].def = Marshal.StringToHGlobalAnsi("1"); }
			Blob c, e; int hr = D3DCompileFromFile(a[0] + "\\" + p + ".hlsl", m, (IntPtr)1, "CS", "cs_5_0", 1u << 15, 0, out c, out e);
			if (e != null) File.WriteAllBytes(a[1] + "\\" + p + ".log", Get(e));
			Console.WriteLine(p + " " + hr.ToString("x")); if (hr != 0) { bad++; continue; }
			byte[] code = Get(c); File.WriteAllBytes(a[1] + "\\" + p + ".dxbc", code);
			Blob t; if (D3DDisassemble(c.Ptr(), c.Size(), 0, IntPtr.Zero, out t) == 0) File.WriteAllBytes(a[1] + "\\" + p + ".txt", Get(t));
		}
		return bad;
	}
}
