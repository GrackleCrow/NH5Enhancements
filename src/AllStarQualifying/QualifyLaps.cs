// 2026-12-07 (tester - first step
// towards All-Star style qualifying): the lap count of Heat 5's classic single-car qualifying is decided inside the native engine,
// physimpl.dll make_classic_qualify_seq (RVA 0x590c0 ..): laps = (track type != superspeedway) ? 1 : 2, as
//     0x590e1  neg r8d         (41 F7 D8)
//     0x590f1  sbb eax,eax     (1B C0)        <- patched to  xor eax,eax  (31 C0)
//     0x590f8  add eax,2       (83 C0 02)     <- its 02 (RVA 0x590fa) patched to N
// (the compiler interleaved two movdqa between them, so it is two small edits, not one mov). No game file changes: the bytes are
// rewritten in memory just before the race-day qualifying screen starts the sequence (RaceDayOverlay.on_activate calls
// QMStartQualifySequence), from slot.txt "qualify_laps = N" (an own-slot track) or H5TrackLoader\qualifying.txt "laps = N" (all
// tracks); with neither, the original bytes go back. Only when the expected bytes (stock or our own patch) are found - another engine
// build is left alone, and the log says so.
using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using HarmonyLib;
using MGI;

namespace H5AllStarQualifying
{
	public static class QualifyLaps
	{
		[DllImport("kernel32", CharSet = CharSet.Unicode)]
		private static extern IntPtr GetModuleHandleW(string name);

		[DllImport("kernel32", CharSet = CharSet.Unicode)]
		private static extern IntPtr LoadLibraryW(string path);

		[DllImport("kernel32")]
		private static extern bool VirtualProtect(IntPtr addr, UIntPtr size, uint newProtect, out uint oldProtect);

		[DllImport("kernel32")]
		private static extern IntPtr GetCurrentProcess();

		[DllImport("kernel32")]
		private static extern bool FlushInstructionCache(IntPtr process, IntPtr addr, UIntPtr size);

		private const int RVA_SBB = 0x590f1, RVA_ADD = 0x590f8;
		private const uint PAGE_EXECUTE_READWRITE = 0x40;
		private static int s_applied = -1;          // laps currently in memory (-1 = stock / unknown)
		private static bool s_warnedNotLoaded;

		public static void Install(Harmony h)
		{
			var m = AccessTools.Method(AccessTools.TypeByName("RaceDayOverlay"), "on_activate");
			if (m == null)
			{
				Entrypoint.Log("qualify laps: RaceDayOverlay.on_activate not found - not hooked");
				return;
			}
			h.Patch(m, new HarmonyMethod(typeof(QualifyLaps), "Before"), new HarmonyMethod(typeof(QualifyLaps), "AfterActivate"));
			// 2026-12-07 first test ("running Charlotte qualifying still had only one lap"; the log showed the patch in place before the run):
			// on_activate only calls QMStartQualifySequence when should_restart_qualify_sequence - the engine had already built the
			// sequence when the session switched to qualifying, after the track loaded -> also patched as soon as a scene loads
			UnityEngine.SceneManagement.SceneManager.sceneLoaded += (sc, mode) => Before();
			// 2026-12-07 second test (log: "physimpl.dll not loaded" at every scene load; the engine loads it when the session starts and
			// builds the qualifying sequence right away, before any hook could patch it): the loader loads the engine itself, from the game's
			// Plugins folder, and patches it at once - when phys.dll loads it later, Windows hands back this same (patched) module
			try
			{
				string dll = Path.Combine(Path.Combine(Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Entrypoint.LogPath())),
					"NASCARHeat5_Data"), "Plugins"), "physimpl.dll");
				if (GetModuleHandleW("physimpl.dll") == IntPtr.Zero && File.Exists(dll))
				{
					Entrypoint.Log("qualify laps: physimpl.dll loaded early: " + (LoadLibraryW(dll) != IntPtr.Zero ? "ok" : "FAILED"));
				}
				Before();
			}
			catch (Exception ex)
			{
				Entrypoint.Log("qualify laps: early load failed: " + ex.Message);
			}
			var t = AccessTools.Method(AccessTools.TypeByName("VSQualifyRaceDayTitle"), "OnEnable");
			if (t != null)
			{
				h.Patch(t, null, new HarmonyMethod(typeof(QualifyLaps), "LogStatusTitle"));
			}
			var r = AccessTools.Method(AccessTools.TypeByName("VSQualifySessionResults"), "OnEnable");
			if (r != null)
			{
				h.Patch(r, null, new HarmonyMethod(typeof(QualifyLaps), "LogStatusResults"));
			}
			Entrypoint.Log("qualify laps: hooked (slot.txt qualify_laps / H5TrackLoader\\qualifying.txt laps set classic qualifying's lap count; "
				+ "applied when a scene loads and when the qualifying screen opens)");
		}

		private static int Wanted()
		{
			try
			{
				IEventInfo ev = MGIOptionsHub.GetGlobal().GetEventInfo();
				string cur = (ev == null || ev.track == null) ? null : ev.track.resourceId;
				if (cur != null)
				{
					foreach (Tracks.Slot slot in Tracks.Slots())
					{
						if (slot.S("id") == cur && slot.S("qualify_laps") != null)
						{
							return int.Parse(slot.S("qualify_laps").Trim(), CultureInfo.InvariantCulture);
						}
					}
				}
			}
			catch (Exception)
			{
				// no event yet (menus at start-up): the qualifying.txt value below still counts
			}
			try
			{
				string f = Path.Combine(Path.GetDirectoryName(Entrypoint.LogPath()), "qualifying.txt");
				if (File.Exists(f))
				{
					foreach (string raw in File.ReadAllLines(f))
					{
						string l = raw.Trim();
						if (!l.StartsWith("#") && l.StartsWith("laps"))
						{
							string[] kv = l.Split(new char[] { '=' }, 2);
							if (kv.Length == 2)
							{
								return int.Parse(kv[1].Trim(), CultureInfo.InvariantCulture);
							}
						}
					}
				}
			}
			catch (Exception ex)
			{
				Entrypoint.Log("qualify laps: qualifying.txt not read: " + ex.Message);
			}
			return 0;                                  // stock
		}

		private static void AfterActivate()
		{
			LogStatus("qualifying screen opened");
		}

		private static void LogStatusTitle()
		{
			LogStatus("qualifying run title");
		}

		private static void LogStatusResults()
		{
			LogStatus("qualifying results");
		}

		// what the engine itself says about the session (PhysDLL.QMGetQualifyStatus: state, rounds, max laps, time limit) and the
		// qualifying type the game asked for - to see whether the lap count took
		private static void LogStatus(string when)
		{
			try
			{
				Type pd = AccessTools.TypeByName("PhysDLL");
				var gs = pd == null ? null : AccessTools.Method(pd, "QMGetQualifyStatus");
				string st = "?";
				if (gs != null)
				{
					object[] args = new object[] { Activator.CreateInstance(gs.GetParameters()[0].ParameterType.GetElementType()) };
					gs.Invoke(null, args);
					var sb = new System.Text.StringBuilder();
					foreach (var f in args[0].GetType().GetFields())
					{
						sb.Append(f.Name).Append('=').Append(f.GetValue(args[0])).Append(' ');
					}
					st = sb.ToString().Trim();
				}
				object qt = null;
				try
				{
					qt = AccessTools.Method(typeof(MGIOptionsHub), "GetQualifyType").Invoke(MGIOptionsHub.GetGlobal(), null);
				}
				catch
				{
				}
				Entrypoint.Log("qualify laps: " + when + " - type " + qt + ", engine status: " + st + " (patched laps " + (s_applied < 0 ? "stock" : s_applied.ToString()) + ")");
			}
			catch (Exception ex)
			{
				Entrypoint.Log("qualify laps: status not read: " + ex.Message);
			}
		}

		private static void Before()
		{
			try
			{
				int n = Wanted();
				if (n == 0)
				{
					AllStarQualifying.Cfg c = AllStarQualifying.Read();      // 2026-12-07: All-Star formats run 3 laps unless laps says otherwise
					if (c.AllStar)
					{
						n = c.laps;
					}
				}
				if (n < 0 || n > 20)
				{
					Entrypoint.Log("qualify laps: " + n + " is out of range (1-20, 0 = stock) - stock");
					n = 0;
				}
				Apply(n);
			}
			catch (Exception ex)
			{
				Entrypoint.Log("qualify laps failed: " + ex.Message);
			}
		}

		private static void Apply(int n)
		{
			if (n == s_applied || (n == 0 && s_applied == -1))
			{
				return;
			}
			IntPtr mod = GetModuleHandleW("physimpl.dll");
			if (mod == IntPtr.Zero)
			{
				if (!s_warnedNotLoaded)
				{
					s_warnedNotLoaded = true;
					Entrypoint.Log("qualify laps: physimpl.dll not loaded yet - nothing changed (said once)");
				}
				return;
			}
			IntPtr pSbb = new IntPtr(mod.ToInt64() + RVA_SBB), pAdd = new IntPtr(mod.ToInt64() + RVA_ADD);
			byte s0 = Marshal.ReadByte(pSbb), s1 = Marshal.ReadByte(pSbb, 1);
			byte a0 = Marshal.ReadByte(pAdd), a1 = Marshal.ReadByte(pAdd, 1), a2 = Marshal.ReadByte(pAdd, 2);
			bool stock = s0 == 0x1B && s1 == 0xC0 && a0 == 0x83 && a1 == 0xC0 && a2 == 0x02;
			bool ours = s0 == 0x31 && s1 == 0xC0 && a0 == 0x83 && a1 == 0xC0;
			if (!stock && !ours)
			{
				Entrypoint.Log(string.Format("qualify laps: unexpected engine bytes {0:X2} {1:X2} / {2:X2} {3:X2} {4:X2} - another physimpl.dll build? Left alone",
					s0, s1, a0, a1, a2));
				return;
			}
			uint old;
			VirtualProtect(pSbb, new UIntPtr(16), PAGE_EXECUTE_READWRITE, out old);
			if (n == 0)
			{
				Marshal.WriteByte(pSbb, 0x1B); Marshal.WriteByte(pAdd, 2, 0x02);       // the original: 1 lap, 2 at superspeedways
			}
			else
			{
				Marshal.WriteByte(pSbb, 0x31); Marshal.WriteByte(pAdd, 2, (byte)n);      // xor eax,eax ; add eax,n
			}
			uint dummy;
			VirtualProtect(pSbb, new UIntPtr(16), old, out dummy);
			FlushInstructionCache(GetCurrentProcess(), pSbb, new UIntPtr(16));
			s_applied = n == 0 ? -1 : n;
			Entrypoint.Log(n == 0 ? "qualify laps: stock (1 lap, 2 at superspeedways)" : "qualify laps: classic qualifying runs " + n + " laps on every track");
		}
	}
}
