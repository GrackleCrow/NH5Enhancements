// NH5 Enhancements - setting FSR 3 (2026-12-30, tester): the race picture is drawn smaller and put together at full size from
// several frames by AMD's FSR 3.1 upscaler, which is also the anti-aliasing then. The upscaler only: AMD's frame generation needs DirectX 12.
// The passes are AMD FidelityFX FSR 3.1.3 (MIT) in the Unity version of Nico de Poel's FSR3Unity (MIT, github.com/ndepoel/FSR3Unity). Heat 5's Unity (2017.4) is older than that code: this file is written anew after it, and the shaders
// are changed so that it can bind them (tools/fsr3: patch, compile, pack as asset bundle = Fsr3.bin).
// How: LateUpdate makes the camera's part of the screen smaller and turns the game's own TAA off, the PostProcessLayer's OnPreCull, after which it (AfterLayer) moves the picture by a part of a pixel, OnRenderImage puts the camera right again and runs the passes on
// what the game would have shown. The HUD is drawn later at full size. Player's race camera only, not in split screen. Anything unexpected = the game's own picture and a line in pit_road.log.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

namespace H5PitRoad
{
	internal static class Fsr3
	{
		public static readonly string[] Labels = { "Off", "Native AA", "Quality", "Balanced", "Performance", "Ultra Performance", "Auto" }, Keys = { "off", "native", "quality", "balanced", "performance", "ultra", "auto" };
		private static readonly float[] Ratio = { 1f, 1f, 1.5f, 1.7f, 2f, 3f, 1f };
		private const int AUTO = 6;      // as small as it takes for the frame cap (FsrAuto.cs); without a cap for 60
		private static FsrAuto s_auto; private static int s_said;
		// Frame Cap (2026-12-30, tester): races only, menus and loading run free. Unity ignores its own limit while V-Sync is on, so that is off meanwhile
		private static bool s_capped; internal static bool Capped { get { return s_capped; } } private static int s_vsync, s_target, s_capWas; private static float s_capIdle; private static int s_capSaid;
		private static void Cap(Camera c)
		{
			int want = c == null ? 0 : H5Horsepower.Horsepower.FrameCap;
			if (want > 0)
			{
				s_capIdle = 0f; if (!s_capped) { s_capped = true; s_vsync = QualitySettings.vSyncCount; s_target = Application.targetFrameRate; s_capWas = 0; }
				else { if (QualitySettings.vSyncCount != 0) s_vsync = QualitySettings.vSyncCount; if (Application.targetFrameRate != s_capWas) s_target = Application.targetFrameRate; }      // the game has set its own again
				if (QualitySettings.vSyncCount != 0) QualitySettings.vSyncCount = 0; if (Application.targetFrameRate != want) Application.targetFrameRate = want;
				if (s_capWas != want) { s_capWas = want; Entrypoint.Log("frame cap: " + want + " pictures a second (" + (H5Horsepower.Horsepower.MatchDisplay ? "match display: " + Screen.currentResolution + "; " : "") + "the game's own: limit " + s_target + ", V-Sync " + s_vsync + ")"); }
			}
			else if (s_capped && (c != null || (s_capIdle += Time.unscaledDeltaTime) > 2f)) Free();
		}
		private static void Free() { if (!s_capped) return; s_capped = false; if (QualitySettings.vSyncCount == 0) QualitySettings.vSyncCount = s_vsync; if (Application.targetFrameRate == s_capWas) Application.targetFrameRate = s_target; Entrypoint.Log("frame cap: off, limit " + s_target + ", V-Sync " + s_vsync + " again"); }
		private const float SHARP = 0.6f;      // 0 .. 1

		private static GameObject s_go; private static bool s_broken; private static Passes s_run; private static Eye s_eye; private static float s_idle; private static int s_mode; private static bool s_hooked;

		internal static void Install() { UnityEngine.SceneManagement.SceneManager.sceneLoaded += (sc, mode) => { try { if (s_go == null) { s_go = new GameObject("H5Fsr3"); UnityEngine.Object.DontDestroyOnLoad(s_go); s_go.AddComponent<Pump>(); } } catch (Exception ex) { Entrypoint.Log("FSR 3 not started: " + ex.Message); } }; }

		// the layer puts the camera's projection back in its OnPreCull and which of two components is asked first is not certain, so ours comes right after it
		private static void Hook()
		{
			if (s_hooked) return; MethodInfo m = AccessTools.Method(typeof(PostProcessLayer), "OnPreCull"); if (m == null) throw new Exception("PostProcessLayer.OnPreCull not found");
			new Harmony("h5.fsr3").Patch(m, null, new HarmonyMethod(AccessTools.Method(typeof(Fsr3), "AfterLayer"))); s_hooked = true;
		}
		private static void AfterLayer(PostProcessLayer __instance) { try { if (s_eye != null && s_eye.layer == __instance) s_eye.Move(); } catch (Exception ex) { Fail("" + ex); } }

		private static string N(float f, string how) { return f.ToString(how, CultureInfo.InvariantCulture); }
		// 2026-12-30 tester: the game's own picture, and the reason stands in the About text of the setting (HelpTexts). null = nothing known against it.
		// The shaders need no optional DirectX 11 feature (linux/tools/fsr3/patch_shaders.py), so every card with full DirectX 11 should do.
		internal static string Problem
		{
			get
			{
				if (s_broken) return "It was turned off until the game is started again, because it did not work with this graphics card or driver. The game draws the picture itself. The reason is in pit_road.log.";
				string m = Missing(); return m == null ? null : "It needs " + m + ", which this graphics card or driver does not have. The game draws the picture itself, whatever is set here.";
			}
		}
		private static string Missing()
		{
			if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Direct3D11) return "DirectX 11";
			if (SystemInfo.graphicsShaderLevel < 50) return "shader model 5";
			if (!SystemInfo.supportsComputeShaders) return "compute shaders";
			foreach (RenderTextureFormat f in new[] { RenderTextureFormat.R8, RenderTextureFormat.RHalf, RenderTextureFormat.RFloat, RenderTextureFormat.RGHalf, RenderTextureFormat.ARGBHalf, RenderTextureFormat.RInt, RenderTextureFormat.ARGBFloat, RenderTextureFormat.ARGB32 })
				if (!SystemInfo.SupportsRenderTextureFormat(f)) return "the picture format " + f;
			if (!SystemInfo.usesReversedZBuffer) return "reversed depth";
			return null;
		}
		private static void Fail(string why) { if (s_broken) return; s_broken = true; Entrypoint.Log("FSR 3 turned off until the game is started again, the game's own picture is shown: " + why); }

		private sealed class Pump : MonoBehaviour
		{
			private void LateUpdate()
			{
				SeasonLoad.Tick();
				try { Tick(); } catch (Exception ex) { Fail("" + ex); try { Stop(); } catch (Exception) { } }
			}
			private void OnApplicationQuit() { Rate.Say("the end"); }
		}

		private static void Tick()
		{
			if (s_eye != null) s_eye.Back();      // was not drawn last frame
			RaceCameras.RaceCameraPackage p = RaceCameras.RaceCameraPackage.Instance; Camera c = p == null || (int)p.GetMode() == 1 ? null : p.GetCamera(0);
			if (c != null && !c.isActiveAndEnabled) c = null;
			int mode = s_broken ? 0 : H5Horsepower.Horsepower.Fsr;
			Rate.Tick(c, mode);
			try { Cap(c); } catch (Exception ex) { if (s_capSaid++ < 3) Entrypoint.Log("frame cap: " + ex.Message); }
			if (mode == 0 || c == null) { if (s_run != null && (mode == 0 || (s_idle += Time.unscaledDeltaTime) > 3f)) Stop(); return; }
			s_idle = 0f; Hook();
			if (c.targetTexture != null || c.rect != new Rect(0f, 0f, 1f, 1f)) return;      // not a plain full screen camera now
			if (s_eye == null || s_eye.cam != c) { if (s_eye != null) s_eye.Off(); s_eye = c.GetComponent<Eye>() ?? c.gameObject.AddComponent<Eye>(); s_eye.cam = c; s_eye.layer = c.GetComponent<PostProcessLayer>(); s_eye.enabled = true; if (s_run != null) s_run.reset = true; }
			int u = c.pixelWidth, v = c.pixelHeight; if (u < 320 || v < 200) return; float ratio = Ratio[mode];
			if (mode != AUTO) s_auto = null;
			else
			{
				if (s_auto == null) { s_auto = new FsrAuto(); s_said = 0; }
				int cap = H5Horsepower.Horsepower.FrameCap; float was = FsrAuto.Steps[s_auto.Step];
				if (Time.timeScale < 0.5f || !Application.isFocused || s_run == null) s_auto.Pause();
				else if (s_auto.Tick(Time.unscaledDeltaTime, cap > 0 ? cap : 60f, v, H5Horsepower.Horsepower.MatchDisplay) && s_said++ < 60) Entrypoint.Log("FSR 3 Auto: " + Mathf.RoundToInt(u / was) + "x" + Mathf.RoundToInt(v / was) + " -> " + Mathf.RoundToInt(u / FsrAuto.Steps[s_auto.Step]) + "x" + Mathf.RoundToInt(v / FsrAuto.Steps[s_auto.Step]) + ": " + s_auto.Why);
				if (s_auto.News != "") { if (s_said++ < 60) Entrypoint.Log("FSR 3 Auto: " + s_auto.News); s_auto.News = ""; }
				ratio = FsrAuto.Steps[s_auto.Step];
			}
			int r = Mathf.RoundToInt(u / ratio), q = Mathf.RoundToInt(v / ratio), mr = mode == AUTO ? u : 0, mq = mode == AUTO ? v : 0;
			s_eye.Small(u, v, r, q); r = c.pixelWidth; q = c.pixelHeight; if (mode != AUTO) { mr = r; mq = q; } else if (r > mr || q > mq) throw new Exception("drawn larger than the screen: " + r + "x" + q);
			if (s_run == null || s_run.U != u || s_run.V != v || s_run.MR != mr || s_run.MQ != mq || s_mode != mode)
			{
				if (s_run != null) s_run.Free(); s_run = null; Passes n = new Passes(); n.Make(mr, mq, u, v); n.Size(r, q); s_run = n; s_mode = mode; Mips.On(mode == AUTO ? Mathf.RoundToInt(u / 1.5f) : r, u);      // Auto: for the middle size, 2000 textures are not touched at every change
				Entrypoint.Log("FSR 3 " + Labels[mode] + ": drawn at " + r + "x" + q + ", shown at " + u + "x" + v + "; camera " + c.name + ", " + c.actualRenderingPath + ", HDR " + c.allowHDR + ", " + QualitySettings.activeColorSpace + ", TAA " + (s_eye.layer != null ? "" + s_eye.aa : "no layer") + ", textures sharper: " + Mips.Count);
			}
			else { s_run.Size(r, q); Mips.Tick(r, u); }
			if (++s_eye.waited > 5) { Fail("the picture never came (OnRenderImage not called)"); Stop(); }
		}

		private static void Stop()
		{
			if (s_eye != null) { s_eye.Back(); s_eye.Off(); } s_eye = null; s_idle = 0f; Mips.Off(); if (s_auto != null) { s_auto = new FsrAuto { Step = s_auto.Step }; s_said = 0; }      // the next race starts with the size that fitted
			if (s_run != null) { s_run.Free(); s_run = null; Entrypoint.Log("FSR 3: stopped, the camera is as before"); }
		}

		// on the camera
		private sealed class Eye : MonoBehaviour
		{
			internal Camera cam; internal PostProcessLayer layer; internal PostProcessLayer.Antialiasing aa; internal int waited; private bool m_small, m_took, m_trans, m_moved; private Vector2 m_jit; private Vector3 m_at; private Quaternion m_turn; private int m_frame;

			internal void Small(int u, int v, int r, int q)
			{
				if (layer != null && layer.antialiasingMode != PostProcessLayer.Antialiasing.None) { aa = layer.antialiasingMode; m_took = true; layer.antialiasingMode = PostProcessLayer.Antialiasing.None; }
				cam.depthTextureMode |= DepthTextureMode.Depth | DepthTextureMode.MotionVectors;
				m_trans = cam.useJitteredProjectionMatrixForTransparentRendering; m_small = true;
				if (r != u || q != v) cam.rect = new Rect(0f, 0f, r / (float)u, q / (float)v);
				cam.aspect = u / (float)v;
			}

			internal void Back()
			{
				if (!m_small) return; m_small = false; if (cam == null) return;
				cam.rect = new Rect(0f, 0f, 1f, 1f); cam.ResetAspect(); if (m_moved) { m_moved = false; cam.ResetProjectionMatrix(); cam.useJitteredProjectionMatrixForTransparentRendering = m_trans; }
			}

			internal void Off() { if (m_took && layer != null && layer.antialiasingMode == PostProcessLayer.Antialiasing.None) { layer.antialiasingMode = aa; layer.ResetHistory(); } m_took = false; enabled = false; }

			private void OnDisable() { Back(); }
			private void OnPreCull() { if (layer == null || !layer.isActiveAndEnabled) Move(); }

			internal void Move()
			{
				if (!m_small || m_moved || s_run == null || cam == null) return; cam.ResetProjectionMatrix();
				m_jit = s_run.Next(); Matrix4x4 p = cam.projectionMatrix, j = Matrix4x4.identity; j.m03 = 2f * m_jit.x / s_run.R; j.m13 = 2f * m_jit.y / s_run.Q;
				cam.nonJitteredProjectionMatrix = p; cam.projectionMatrix = j * p; cam.useJitteredProjectionMatrixForTransparentRendering = true; m_moved = true;
			}

			private void OnRenderImage(RenderTexture src, RenderTexture dst)
			{
				waited = 0; bool ours = m_small && m_moved && s_run != null; float near = 0.1f, far = 1000f, fov = 60f;
				if (ours) { near = cam.nearClipPlane; far = cam.farClipPlane; fov = cam.fieldOfView; }
				Back();
				if (!ours) { Graphics.Blit(src, dst); return; }
				try
				{
					if (src.width != s_run.R || src.height != s_run.Q) throw new Exception("the picture is " + src.width + "x" + src.height + " instead of " + s_run.R + "x" + s_run.Q);
					// another view: nothing of the old picture may stay
					Transform t = cam.transform; if (Time.frameCount - m_frame > 3 || (t.position - m_at).sqrMagnitude > 225f || Quaternion.Angle(t.rotation, m_turn) > 40f) s_run.reset = true;
					m_frame = Time.frameCount; m_at = t.position; m_turn = t.rotation;
					RenderTexture o = s_run.Run(src, m_jit, near, far, fov * Mathf.Deg2Rad, dst);
					Graphics.Blit(o, dst);
				}
				catch (Exception ex) { Fail("" + ex); Graphics.Blit(src, dst); }
			}
		}

		// the eight passes and what they keep from frame to frame
		private sealed class Passes
		{
			internal int R, Q, U, V, MR, MQ; internal bool reset = true;      // R x Q drawn now, MR x MQ the largest there is room for, U x V shown
			private int m_wasR, m_wasQ, m_bad, m_again;
			internal void Size(int r, int q) { if (R == r && Q == q) return; R = r; Q = q; m_phases = Math.Max(1, (int)(8f * Mathf.Pow(U / (float)r, 2f))); }
			private static readonly string[] s_names = { "prepare_inputs", "luma_pyramid", "shading_change_pyramid", "shading_change", "prepare_reactivity", "luma_instability", "accumulate", "rcas", "clear" };
			private static ComputeShader[] s_cs; private static int[] s_kernel;
			private readonly List<RenderTexture> m_all = new List<RenderTexture>(); private readonly RenderTexture[] m_spd = new RenderTexture[6], m_acc = new RenderTexture[2], m_luma = new RenderTexture[2], m_up = new RenderTexture[2], m_hist = new RenderTexture[2];
			private RenderTexture m_atom, m_mv, m_depth, m_prev, m_info, m_infoWas, m_inter, m_shade, m_locks, m_far, m_masks, m_out, m_none;
			private int m_n, m_count, m_step, m_phases; private float m_frames; private Vector2 m_jitBefore; private bool m_first = true;

			private RenderTexture T(string n, int w, int h, RenderTextureFormat f)
			{
				RenderTexture t = new RenderTexture(Math.Max(1, w), Math.Max(1, h), 0, f, RenderTextureReadWrite.Linear); t.name = "H5Fsr3_" + n; t.enableRandomWrite = true; t.filterMode = FilterMode.Bilinear; t.wrapMode = TextureWrapMode.Clamp; t.useMipMap = false; m_all.Add(t);
				if (!t.Create() || !t.IsCreated()) throw new Exception("no picture memory for " + n + " " + w + "x" + h + " " + f); return t;
			}

			private static void Load()
			{
				if (s_cs != null) return; string no = Missing(); if (no != null) throw new Exception("this graphics card or driver has no " + no + " (" + SystemInfo.graphicsDeviceName + ", " + SystemInfo.graphicsDeviceVersion + ")");
				byte[] raw; using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Fsr3.bin")) { if (s == null) throw new Exception("the shaders are not in the plugin"); raw = new byte[s.Length]; int at = 0, k; while (at < raw.Length && (k = s.Read(raw, at, raw.Length - at)) > 0) at += k; }
				AssetBundle b = AssetBundle.LoadFromMemory(raw); if (b == null) throw new Exception("the shaders were not loaded (bundle)");
				try
				{
					ComputeShader[] cs = new ComputeShader[s_names.Length]; int[] kn = new int[cs.Length];
					for (int i = 0; i < cs.Length; i++) { cs[i] = b.LoadAsset<ComputeShader>("assets/fsr3_" + s_names[i] + ".compute"); if (cs[i] == null) throw new Exception("shader " + s_names[i] + " missing"); if (!cs[i].HasKernel("CS")) throw new Exception("shader " + s_names[i] + " not usable here"); kn[i] = cs[i].FindKernel("CS"); }
					s_kernel = kn; s_cs = cs;
				}
				finally { b.Unload(false); }
				Entrypoint.Log("FSR 3: " + s_cs.Length + " shaders loaded");
			}

			internal void Make(int r, int q, int u, int v)
			{
				Load(); MR = r; MQ = q; U = u; V = v; RenderTexture before = RenderTexture.active;
				try
				{
					const RenderTextureFormat R8 = RenderTextureFormat.R8, RH = RenderTextureFormat.RHalf, RF = RenderTextureFormat.RFloat, RG = RenderTextureFormat.RGHalf, H4 = RenderTextureFormat.ARGBHalf, I = RenderTextureFormat.RInt;
					m_atom = T("Atom", 1, 1, I); m_mv = T("Motion", r, q, RG); m_depth = T("Depth", r, q, RF); m_prev = T("Nearest", r, q, I); m_info = T("Info", 1, 1, RenderTextureFormat.ARGBFloat); m_infoWas = T("InfoWas", 1, 1, RenderTextureFormat.ARGBFloat); m_inter = T("Between", r, q, RH); m_shade = T("Shading", r / 2, q / 2, R8);
					m_locks = T("Locks", u, v, R8); m_far = T("Far", r / 2, q / 2, RH); m_masks = T("Masks", r, q, RenderTextureFormat.ARGB32); m_out = T("Out", u, v, H4); m_none = T("None", 1, 1, R8);
					for (int i = 0; i < 6; i++) m_spd[i] = T("Level" + i, (r / 2) >> i, (q / 2) >> i, i == 5 ? I : RG);      // level 5: two halves in one whole number
					for (int i = 0; i < 2; i++) { m_acc[i] = T("Steady" + i, r, q, R8); m_luma[i] = T("Light" + i, r, q, RH); m_up[i] = T("Full" + i, u, v, H4); m_hist[i] = T("Past" + i, r, q, H4); }
					foreach (RenderTexture t in m_all) Clear(t, Color.clear); RenderTexture.active = null; Zero(m_atom); Zero(m_spd[5]);
					Size(r, q);
				}
				catch (Exception) { Free(); throw; }
				finally { RenderTexture.active = before; }
			}

			internal void Free() { foreach (RenderTexture t in m_all) if (t != null) { t.Release(); UnityEngine.Object.Destroy(t); } m_all.Clear(); }
			private static void Clear(RenderTexture t, Color c) { RenderTexture.active = t; GL.Clear(false, true, c); }
			private void Zero(RenderTexture t) { Put(8, "rw_t", t); Go(8, (t.width + 7) / 8, (t.height + 7) / 8); }
			private static float Halton(int i, int b) { float f = 1f, r = 0f; for (; i > 0; i /= b) { f /= b; r += f * (i % b); } return r; }
			internal Vector2 Next() { m_step = (m_step + 1) % m_phases; return new Vector2(Halton(m_step + 1, 2) - 0.5f, Halton(m_step + 1, 3) - 0.5f); }

			private static readonly int A = Id("_F3A"), B = Id("_F3B"), C = Id("_F3C"), D = Id("_F3D"), E = Id("_F3E"), F = Id("_F3F"), G = Id("_F3G"), H = Id("_F3H"), J = Id("_F3I"), K = Id("_F3R"), S = Id("_F3S"), S2 = Id("_F3T"), CamDepth = Id("_CameraDepthTexture"), CamMotion = Id("_CameraMotionVectorsTexture");
			private static int Id(string s) { return Shader.PropertyToID(s); }
			private void Put(int pass, string name, Texture t) { s_cs[pass].SetTexture(s_kernel[pass], name, t); }
			private void Go(int pass, int x, int y) { s_cs[pass].Dispatch(s_kernel[pass], x, y, 1); }

			internal RenderTexture Run(RenderTexture src, Vector2 jit, float near, float far, float fov, RenderTexture dst)
			{
				bool again = reset || m_first; int a = m_n, b = a ^ 1;
				if (again) { Clear(m_acc[b], Color.clear); for (int i = 0; i < 5; i++) Clear(m_spd[i], Color.clear); Clear(m_info, new Color(0f, 1f, 0f, 0f)); m_jitBefore = jit; m_frames = 0f; } else m_frames++;
				RenderTexture.active = null; if (again) { Zero(m_atom); Zero(m_spd[5]); } RenderTexture was = m_info; m_info = m_infoWas; m_infoWas = was; Zero(m_prev);      // 0 = farthest: the depth runs backwards
				float asp = R / (float)Q, tan = Mathf.Tan(fov * 0.5f), k = near / (far - near); bool back = SystemInfo.usesReversedZBuffer; if (!back) throw new Exception("the depth runs forwards on this graphics card");
				Vector4 v1 = new Vector4(R, Q, m_wasR, m_wasQ), v2 = new Vector4(U, V, m_first ? 0 : U, m_first ? 0 : V), v3 = new Vector4(MR, MQ, U, V), v4 = new Vector4(-k, k * far, asp * tan, tan), v5 = new Vector4(jit.x, jit.y, m_jitBefore.x, m_jitBefore.y),
					v6 = new Vector4(-1f, -1f, R / (float)U, Q / (float)V), v7 = new Vector4(0f, 0f, asp * tan, m_phases), v8 = new Vector4(Mathf.Clamp01(Time.unscaledDeltaTime), 1f, 1f, m_frames), v9 = new Vector4(1f, 0f, 0f, 0f);
				int gx = (R - 1) / 64 + 1, gy = (Q - 1) / 64 + 1, sx = (R + 7) / 8, sy = (Q + 7) / 8;
				for (int n = 0; n < 8; n++) { ComputeShader c = s_cs[n]; c.SetVector(A, v1); c.SetVector(B, v2); c.SetVector(C, v3); c.SetVector(D, v4); c.SetVector(E, v5); c.SetVector(F, v6); c.SetVector(G, v7); c.SetVector(H, v8); c.SetVector(J, v9); }
				Vector4 s1 = new Vector4(Math.Min(12, Mathf.FloorToInt(Mathf.Log(Math.Max(R, Q), 2f))), gx * gy, 0f, 0f), s2 = new Vector4(R, Q, 0f, 0f);
				for (int i = 1; i < 3; i++) { s_cs[i].SetVector(S, s1); s_cs[i].SetVector(S2, s2); }
				s_cs[7].SetVector(K, new Vector4(Mathf.Pow(2f, -2f * (1f - SHARP)), 0f, 0f, 0f)); m_jitBefore = jit; m_wasR = R; m_wasQ = Q;

				s_cs[0].SetTextureFromGlobal(s_kernel[0], Id("r_input_motion_vectors"), CamMotion); s_cs[0].SetTextureFromGlobal(s_kernel[0], Id("r_input_depth"), CamDepth); Put(0, "r_input_color_jittered", src);
				Put(0, "rw_dilated_motion_vectors", m_mv); Put(0, "rw_dilated_depth", m_depth); Put(0, "rw_reconstructed_previous_nearest_depth", m_prev); Put(0, "rw_farthest_depth", m_inter); Put(0, "rw_current_luma", m_luma[a]); Go(0, sx, sy);
				Put(1, "r_current_luma", m_luma[a]); Put(1, "r_farthest_depth", m_inter); Put(1, "rw_spd_global_atomic", m_atom); Put(1, "r_frame_info_before", m_infoWas); Put(1, "rw_frame_info", m_info); Put(1, "rw_spd_mip5", m_spd[5]); Put(1, "rw_farthest_depth_mip1", m_far); Go(1, gx, gy);
				Put(2, "r_current_luma", m_luma[a]); Put(2, "r_previous_luma", m_luma[b]); Put(2, "r_dilated_motion_vectors", m_mv); Put(2, "r_input_exposure", m_info); Put(2, "rw_spd_global_atomic", m_atom); for (int i = 0; i < 6; i++) Put(2, "rw_spd_mip" + i, m_spd[i]); Go(2, gx, gy);
				for (int i = 0; i < 3; i++) Put(3, "r_spd_mips" + i, m_spd[i]); Put(3, "rw_shading_change", m_shade); Go(3, (R / 2 + 7) / 8, (Q / 2 + 7) / 8);
				Put(4, "r_reconstructed_previous_nearest_depth", m_prev); Put(4, "r_dilated_motion_vectors", m_mv); Put(4, "r_dilated_depth", m_depth); Put(4, "r_reactive_mask", m_none); Put(4, "r_transparency_and_composition_mask", m_none); Put(4, "r_accumulation", m_acc[b]);
				Put(4, "r_shading_change", m_shade); Put(4, "r_current_luma", m_luma[a]); Put(4, "r_input_exposure", m_info); Put(4, "rw_dilated_reactive_masks", m_masks); Put(4, "rw_new_locks", m_locks); Put(4, "rw_accumulation", m_acc[a]); Go(4, sx, sy);
				Put(5, "r_input_exposure", m_info); Put(5, "r_dilated_reactive_masks", m_masks); Put(5, "r_dilated_motion_vectors", m_mv); Put(5, "r_luma_history", m_hist[b]); Put(5, "r_current_luma", m_luma[a]); Put(5, "rw_luma_history", m_hist[a]); Put(5, "rw_luma_instability", m_inter); Go(5, sx, sy);
				Put(6, "r_input_exposure", m_info); Put(6, "r_dilated_reactive_masks", m_masks); Put(6, "r_dilated_motion_vectors", m_mv); Put(6, "r_internal_upscaled_color", m_up[b]); Put(6, "r_farthest_depth_mip1", m_far); Put(6, "r_luma_instability", m_inter); Put(6, "r_input_color_jittered", src);
				Put(6, "rw_internal_upscaled_color", m_up[a]); Put(6, "rw_new_locks", m_locks); Go(6, (U + 7) / 8, (V + 7) / 8);
				Put(7, "r_input_exposure", m_info); Put(7, "r_rcas_input", m_up[a]); Put(7, "rw_upscaled_output", m_out); Go(7, (U + 15) / 16, (V + 15) / 16);
				m_n = b; reset = m_first = false; m_count++;
				if (m_count == 3 || m_count == 30 || m_count == 600 || m_count == 6000 || m_count == m_again) Look(src, dst);
				return m_out;
			}

			// a few points of what went in and came out, for the log; a picture without light or with broken numbers is not shown
			private void Look(RenderTexture src, RenderTexture dst)
			{
				float[] s = Points(src), o = Points(m_out), d = Points(m_depth), m = Points(m_mv), i = Points(m_info);
				Entrypoint.Log("FSR 3 picture " + m_count + ": light in " + N(s[0], "0.000") + " (max " + N(s[1], "0.00") + "), out " + N(o[0], "0.000") + " (max " + N(o[1], "0.00") + "), depth " + N(d[0], "0.00000") + " (max " + N(d[1], "0.0000") + "), motion " + N(m[0], "0.00000") + " (max " + N(m[1], "0.0000") + "), exposure " + N(i[0], "0.000") + "; from " + src.format + " to " + (dst == null ? "the screen" : dst.width + "x" + dst.height + " " + dst.format));
				if (float.IsNaN(o[0]) || float.IsInfinity(o[0]) || (s[1] > 0.02f && o[1] < 0.0001f) || (s[0] > 0.02f && (o[0] < s[0] * 0.2f || o[0] > s[0] * 5f))) { if (++m_bad >= 3) throw new Exception("the picture that came out is wrong"); m_again = m_count + 2; }      // one odd look (a cut, a fade) is no proof: three in a row
				else m_bad = 0;
			}
			private static float[] Points(RenderTexture t)      // mean of red and the largest of all colours, 16 x 16 points
			{
				RenderTexture before = RenderTexture.active, small = RenderTexture.GetTemporary(16, 16, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear); Texture2D x = new Texture2D(16, 16, TextureFormat.RGBAFloat, false, true);
				try { Graphics.Blit(t, small); RenderTexture.active = small; x.ReadPixels(new Rect(0f, 0f, 16f, 16f), 0, 0, false); float sum = 0f, max = 0f; foreach (Color c in x.GetPixels()) { float v = c.r + c.g + c.b, w = Math.Max(Math.Abs(c.r), Math.Max(Math.Abs(c.g), Math.Abs(c.b))); sum += float.IsNaN(v) || float.IsInfinity(v) ? float.NaN : c.r; max = Math.Max(max, w); } return new float[] { sum / 256f, max }; }
				finally { RenderTexture.active = before; RenderTexture.ReleaseTemporary(small); UnityEngine.Object.Destroy(x); }
			}
		}

		// a smaller picture reads coarser textures: AMD wants them sharper by the size of the step (their extra -1 flickers on fences and grass here)
		private static class Mips
		{
			private static readonly Dictionary<int, Texture2D> s_done = new Dictionary<int, Texture2D>(); private static float s_bias, s_next; private static int s_rounds; internal static int Count { get { return s_done.Count; } }
			internal static void On(int r, int u) { Off(); s_bias = r >= u ? 0f : Mathf.Log(r / (float)u, 2f) - 0.25f; s_rounds = 0; Go(); }
			internal static void Tick(int r, int u) { if (s_rounds < 3 && Time.unscaledTime > s_next) Go(); }      // textures that came later
			private static void Go()
			{
				if (s_bias == 0f) { s_rounds = 3; return; }
				s_next = Time.unscaledTime + (s_rounds++ == 0 ? 10f : 30f);
				foreach (UnityEngine.Object o in Resources.FindObjectsOfTypeAll(typeof(Texture2D))) { Texture2D t = o as Texture2D; if (t == null || t.mipmapCount < 2 || s_done.ContainsKey(t.GetInstanceID())) continue; t.mipMapBias += s_bias; s_done[t.GetInstanceID()] = t; }
			}
			internal static void Off() { foreach (Texture2D t in s_done.Values) if (t != null) t.mipMapBias -= s_bias; s_done.Clear(); }
		}

		// frame rate in the log, with and without FSR, so two races can be compared
		private static class Rate
		{
			private static readonly List<float> s_t = new List<float>(4000); private static float s_sum; private static int s_mode = -1; private static string s_size = "";
			internal static void Tick(Camera c, int mode)
			{
				if (c == null) { if (s_t.Count > 300) Say("left"); s_t.Clear(); s_sum = 0f; return; }
				if (mode != s_mode) { Say("changed"); s_mode = mode; }
				if (Time.timeScale < 0.5f || !Application.isFocused) return;
				float d = Time.unscaledDeltaTime; if (d <= 0f || d > 0.5f) return; s_size = Screen.width + "x" + Screen.height; s_t.Add(d); s_sum += d; if (s_sum >= 60f) Say(null);
			}
			internal static void Say(string why)
			{
				if (s_t.Count > 300) { s_t.Sort(); int k = Math.Max(1, s_t.Count / 100); float slow = 0f; for (int i = 0; i < k; i++) slow += s_t[s_t.Count - 1 - i]; Entrypoint.Log("frame rate, FSR 3 " + Labels[Math.Max(0, s_mode)] + ", " + s_size + (s_capped ? ", cap " + s_capWas : "") + (s_auto != null && s_run != null ? ", drawn at " + s_run.R + "x" + s_run.Q + " now" : "") + ": " + N(s_t.Count / s_sum, "0.0") + " pictures a second over " + N(s_sum, "0") + " s, slowest 1 %: " + N(k / slow, "0.0")); }
				s_t.Clear(); s_sum = 0f;
			}
		}
	}
}
