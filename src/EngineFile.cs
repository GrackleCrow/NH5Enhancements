using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using HarmonyLib;

// The game's physics engine in memory (physimpl.dll), one place for all parts (2026-12-29, the maker of the Late Model mod: it runs on SRX Racing's engine).
// Their Plugins/phys.dll switches between two engines, and both files are called physimpl.dll. Most of our parts know Heat 5's one only: in a race on the other one Find tells them "not loaded" and they do nothing. PitRoad.cs knows both.
// QualifyLaps loads Heat 5's file early and keeps it. Their switch looks its own engine up by the bare name to put its fixes in, and would be handed ours: so ours is let go before such a race
// and taken back before the next one on Heat 5's engine.
internal static class EngineFile
{
	[DllImport("kernel32", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandleW(string name);
	[DllImport("kernel32", CharSet = CharSet.Unicode)] private static extern IntPtr LoadLibraryW(string path);
	[DllImport("kernel32")] private static extern bool FreeLibrary(IntPtr module);
	[DllImport("phys")] private static extern int H5TL_PhysGetEngine();                     // only in the Late Model mod's phys.dll; 0 = Heat 5's, 1 = SRX's

	private const string NAME = "physimpl.dll";
	private const int BIG = 0x180000;                                                       // Heat 5's engine takes 0xaf000 in memory, SRX's 0x24f000
	private static IntPtr s_ours; private static string s_path; private static bool s_other, s_noSwitch;

	// Heat 5's engine, or zero: not loaded, or the race runs on another engine
	internal static IntPtr Find()
	{
		if (s_other) return IntPtr.Zero;
		IntPtr b = GetModuleHandleW(NAME);
		return b == IntPtr.Zero || Marshal.ReadInt32(b, Marshal.ReadInt32(b, 0x3c) + 0x50) > BIG ? IntPtr.Zero : b;
	}

	internal static bool Other { get { return s_other; } }
	// SRX's engine while a race runs on it, else zero
	internal static IntPtr FindSrx()
	{
		if (!s_other) return IntPtr.Zero;
		IntPtr b = GetModuleHandleW(NAME);
		return b == IntPtr.Zero || Marshal.ReadInt32(b, Marshal.ReadInt32(b, 0x3c) + 0x50) <= BIG ? IntPtr.Zero : b;
	}

	// true = loaded by this call
	internal static bool LoadEarly(string path)
	{
		s_path = path;
		if (s_ours != IntPtr.Zero || GetModuleHandleW(NAME) != IntPtr.Zero || !File.Exists(path)) return false;
		s_ours = LoadLibraryW(path);
		Log("physimpl.dll loaded early: " + (s_ours != IntPtr.Zero ? "ok" : "FAILED"));
		return s_ours != IntPtr.Zero;
	}

	// the constructor in which the game has its engine loaded, at the start of every session; the Late Model mod has chosen the engine by then (MGIProviderManager.start_phys_dll)
	internal static void Install(Harmony h)
	{
		Type t = AccessTools.TypeByName("DLLBridge+CMemSys"); ConstructorInfo c = t == null ? null : AccessTools.Constructor(t, new Type[0]);
		if (c == null) { Log("DLLBridge.CMemSys not found: a race on another engine is not noticed"); return; }
		h.Patch(c, new HarmonyMethod(typeof(EngineFile), "BeforeEngine"));
	}

	private static void BeforeEngine()
	{
		try
		{
			bool other = Asked();
			if (other)
			{
				if (!s_other) Log("this race runs on another physics engine (Late Model mod, SRX): only the parts that know it work in it");
				s_other = true;
				H5PitRoad.PitRoad.Forget();                                                      // no address into our copy may be used from here on
				H5AllStarQualifying.QualifyLaps.Forget();
				if (s_ours == IntPtr.Zero) return;
				FreeLibrary(s_ours); s_ours = IntPtr.Zero;
				Log(GetModuleHandleW(NAME) == IntPtr.Zero ? "Heat 5's physimpl.dll let go" : "Heat 5's physimpl.dll let go, but one is still loaded");
				return;
			}
			bool back = s_other; s_other = false;
			if (back) { Log("back on Heat 5's physics engine"); H5PitRoad.PitRoad.Forget(); }
			if (s_path != null && (LoadEarly(s_path) || back)) H5AllStarQualifying.QualifyLaps.Again();
		}
		catch (Exception ex) { Log("engine check failed: " + ex); }
	}

	private static bool Asked()
	{
		if (s_noSwitch) return false;
		try { return H5TL_PhysGetEngine() != 0; }
		catch (EntryPointNotFoundException) { s_noSwitch = true; }
		catch (DllNotFoundException) { s_noSwitch = true; Log("phys.dll was not found by this part: a race on another engine is only told by the size of its file"); }
		return false;
	}

	private static void Log(string line) { H5AllStarQualifying.Entrypoint.Log("engine: " + line); }
}
