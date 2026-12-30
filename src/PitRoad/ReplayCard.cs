// NH5 Enhancements - the picture between the parts of a Caution Replay (2026-12-27, tester).
// The picture of the track is the one the game's own loading screen just showed (its own, or the one that came with an added track). Logo: the one of the added series that is on, else the game's.
// Own pictures and short videos (tester): any file in H5TrackLoader\replay_screens, another one every replay.
// Wipes (tester: panels that "flip in over your own replay like on TV"): a video with see-through parts runs over the replay itself, and the picture under it changes while it covers everything.
// Whether it does is looked up in the running video, or set in replay_screens\settings.txt (tester).
using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using MGI;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace H5PitRoad
{
	internal sealed class ReplayCard : MonoBehaviour
	{
		private static Sprite s_photo, s_logo, s_file; private static string s_fileKey = "";
		private static ReplayCard s_card;
		private const float LONGEST = 5f;                                                            // s of a video, before it is waited for no longer
		private static readonly string[] Pictures = { ".png", ".jpg", ".jpeg" }, Videos = { ".webm", ".mp4", ".m4v", ".mov" };
		private static string s_last = "";
		private enum Film { None, Loading, Ready }
		private Film film; private VideoPlayer player; private RawImage screen; private Texture2D own; private float made, begun, length; private Image ground; private RenderTexture small; private Texture2D read; private string mode = "auto"; private bool wipe, asked, running, shut, opened, held, letGo; private float shutAt = -1f, openAt = -1f, at;
		private bool last, logoOn, rewound, ran; private string file;
		private CanvasGroup group; private float want, speed, full, until = float.MaxValue; private int shown;

		internal static void Install(Harmony h)
		{
			MakeFolder();
			System.Reflection.MethodInfo m = AccessTools.Method(typeof(LevelLoadingIndicator_Track), "SetInformation");
			if (m == null) { Entrypoint.Log("replay card: loading screen not found, dark background instead"); return; }
			HarmonyMethod after = new HarmonyMethod(typeof(ReplayCard), "AfterInformation"); after.priority = Priority.Last;      // the track loader puts its own pictures in first
			h.Patch(m, null, after);
		}

		private static void AfterInformation(LevelLoadingIndicator_Track __instance)
		{
			try { Image i = AccessTools.Field(typeof(LevelLoadingIndicator_Track), "m_large_image").GetValue(__instance) as Image; if (i != null && i.sprite != null) s_photo = i.sprite; }
			catch (Exception ex) { Entrypoint.Log("replay card: picture: " + ex.Message); }
		}

		// seen long enough; whole = a video first runs to its end
		internal static bool Full(bool whole)
		{
			ReplayCard c = s_card; float now = Time.unscaledTime; if (c == null) return true;
			if (c.wipe) return c.shut;                                                             // everything under it is covered, or was
			if (c.group.alpha < 1f || now - c.full < 0.6f) return false;
			return !whole || c.film == Film.None || (c.film == Film.Ready && now - c.begun >= c.length);
		}
		// how long before the end of a look the card has to start
		internal static float Lead { get { return s_card != null && s_card.wipe ? Mathf.Clamp(s_card.shutAt, 0.2f, 2.5f) : 0.2f; } }
		internal static bool Covering { get { return s_card != null && s_card.wipe && s_card.running && s_card.shut && !s_card.opened; } }      // the next look waits until it opens
		internal static bool Wait;                                                                  // the replay under the card is not ready yet: it stays shut
		internal static Sprite Photo { get { return s_photo; } }                                 // the track's loading picture, null = not known
		internal static bool Blind { get; private set; }                                           // the last card is still over the race
		// the last one: the race is set up behind it, which takes a moment, so it is let go on only shortly before the card opens
		internal static bool Over { get { ReplayCard c = s_card; return c == null || !c.wipe ? Full(false) : c.shut && (c.opened || !c.running || c.openAt < 0f || c.at >= c.openAt - 0.6f); } }
		internal static void Stay() { ReplayCard c = s_card; Wait = true; if (c != null && c.wipe && c.running && c.shut && !c.opened && !c.held) { c.held = true; c.player.Pause(); } }      // stops where it covers everything: what comes now takes a moment
		internal static bool Opening { get { ReplayCard c = s_card; return c != null && c.wipe && c.running && c.opened; } }      // still running from before, and already past the part that covers
		internal static bool Quick { get { return s_card != null && s_card.wipe && !s_card.running; } }      // skipped in the middle of a look: no wipe for that
		internal static Canvas Own { get { return s_card == null ? null : s_card.GetComponent<Canvas>(); } }

		internal static void Show(float seconds)
		{
			if (s_card == null) Make();
			s_card.want = 1f; s_card.speed = 1f / Math.Max(0.01f, seconds); s_card.until = float.MaxValue; s_card.last = false;
			if (s_card.wipe) { if (!s_card.running) s_card.shut = s_card.opened = false; return; }      // what the last run covered does not count for this one
			if (seconds <= 0f) { if (s_card.group.alpha < 1f) s_card.full = Time.unscaledTime; s_card.group.alpha = 1f; }
		}
		internal static void Hide(float seconds) { if (s_card == null) return; s_card.letGo = true; if (s_card.wipe) return; s_card.want = 0f; s_card.speed = 1f / Math.Max(0.01f, seconds); }
		internal static void HideBy(float seconds) { if (s_card != null) { s_card.until = Time.unscaledTime + seconds; s_card.last = true; s_card.letGo = false; Blind = true; } }
		internal static void Remove() { Blind = Wait = false; if (s_card != null) Destroy(s_card.gameObject); s_card = null; }

		private void Update()
		{
			if (Time.unscaledTime > until) { want = 0f; speed = 3f; until = float.MaxValue; letGo = true; if (last && group.alpha <= 0f) { Remove(); return; } }
			try { Roll(); } catch (Exception ex) { Broken(ex.Message); }
			if (this == null || s_card != this) return;
			if (wipe) { group.alpha = running && ran ? 1f : 0f; return; }
			if (film != Film.None && !asked && mode != "off") { group.alpha = 0f; return; }             // not known yet: nothing over the replay
			if (shown++ == 0) return;                                                                  // the first picture may have taken long to make
			float a = group.alpha, b = Mathf.MoveTowards(a, want, Math.Min(0.1f, Time.unscaledDeltaTime) * speed); if (a == b) return;
			group.alpha = b; if (b >= 1f) full = Time.unscaledTime;
			if (b <= 0f && last) Remove();                                                             // over for this caution
		}

		// the video: from its start every time the card comes up, back to the start while it is hidden
		private void Roll()
		{
			if (film == Film.None) return;
			if (film == Film.Loading)
			{
				if (Time.unscaledTime - made > 2.5f) { Broken("not ready after 2.5 s"); return; }
				if (!player.isPrepared) return;
				length = player.frameRate > 0f ? Mathf.Clamp((float)player.frameCount / player.frameRate, 0.6f, LONGEST) : LONGEST;
				film = Film.Ready; rewound = true;
				Entrypoint.Log("replay card: video " + Path.GetFileName(file) + ", shown for " + length.ToString("0.0") + " s");
			}
			Texture now = player.texture;                                                              // may be there only once it plays
			if (now != null && screen.texture != now) { screen.texture = now; screen.enabled = true; Fill(screen.gameObject, now.width, now.height); Entrypoint.Log("replay card: video picture " + now.width + " x " + now.height); }
			float gone = Time.unscaledTime - begun;
			if (!rewound && !ran && want > 0f) { if (player.frame > 0 && screen.enabled && (player.frameRate <= 0f || player.frame / player.frameRate < gone + 0.4f)) ran = true;      // not the frame number of the run before
				else if (gone > 2.5f) { Broken("does not run"); return; } }
			if (ran && !asked && !rewound)
			{
				asked = true; bool gaps = !Solid(); wipe = mode == "on" || (mode != "off" && gaps);
				Entrypoint.Log("replay card: see_through = " + mode + ", the video " + (gaps ? "has" : "has no") + " see-through parts: " + (wipe ? "runs over the replay" : "shown as a full picture"));
				if (wipe) { ground.enabled = false; running = true; shut = opened = held = false; }
			}
			if (wipe) { Wipe(); return; }
			if (want > 0f) { if (rewound) { rewound = false; ran = false; begun = Time.unscaledTime; player.Play(); } }
			else if (group.alpha <= 0f && !rewound) { rewound = true; if (player.canSetTime) { player.Pause(); player.time = 0.0; } else player.Stop(); }
		}

		private void Wipe()
		{
			at = player.frameRate > 0f ? Math.Max(0L, player.frame) / player.frameRate : Time.unscaledTime - begun;
			if (!running)
			{
				if (want <= 0f) return;
				running = true; rewound = ran = shut = opened = held = false; begun = Time.unscaledTime; player.Play(); return;
			}
			if (held)                                                                                  // the last one stays shut until the game shows the race again
			{
				if (Wait || (last && !letGo)) return;
				held = false; begun = Time.unscaledTime - at; player.Play();
			}
			if (!ran) return;
			bool solid = Solid();
			if (!shut && (solid || at > length * 0.5f)) { shut = true; if (shutAt < 0f) { shutAt = at; Entrypoint.Log("replay card: covers everything after " + at.ToString("0.00") + " s" + (solid ? "" : " (never does, taken as the middle)")); } }
			float open = openAt > 0f ? openAt : Math.Max(shutAt, length - shutAt);                     // before it was seen to open: as long as it took to shut
			if (Wait && shut && !opened && (!solid || at >= open - 0.12f)) { held = true; player.Pause(); return; }
			if (shut && !opened && !solid && at > shutAt) { opened = true; if (openAt < 0f) openAt = at; }
			if (last && shut && !opened && !letGo && at >= (openAt > 0f ? openAt - 0.12f : shutAt)) { held = true; player.Pause(); return; }
			if (at < length - 0.05f && Time.unscaledTime - begun < length + 1f) return;
			running = false; opened = true; want = 0f; rewound = true; group.alpha = 0f;
			if (last) { Remove(); return; }
			if (player.canSetTime) { player.Pause(); player.time = 0.0; } else player.Stop();
		}

		// no see-through part anywhere in the picture that is on now
		private bool Solid()
		{
			const int w = 640, h = 12; Texture t = player.texture; if (t == null) return false;
			if (small == null) { small = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32); read = new Texture2D(w, h, TextureFormat.RGBA32, false); small.hideFlags = read.hideFlags = HideFlags.HideAndDontSave; }
			RenderTexture old = RenderTexture.active;
			try { Graphics.Blit(t, small); RenderTexture.active = small; read.ReadPixels(new Rect(0f, 0f, w, h), 0, 0, false); } finally { RenderTexture.active = old; }
			foreach (Color32 c in read.GetPixels32()) if (c.a < 190) return false;
			return true;
		}

		private void Broken(string why)
		{
			if (wipe) { wipe = running = false; group.alpha = want; full = Time.unscaledTime; } if (ground != null) ground.enabled = true;
			Entrypoint.Log("replay card: " + Path.GetFileName(file) + " cannot be shown (" + why + "), the loading screen instead" + (player != null ? ". A .webm video (VP8) works everywhere" : ""));
			film = Film.None; if (own != null) Destroy(own); own = null; if (player != null) Destroy(player); player = null; if (screen != null) Destroy(screen.gameObject); screen = null;
			try { Stock(); } catch (Exception ex) { Entrypoint.Log("replay card: " + ex.Message); }
		}

		private void OnDestroy() { if (own != null) Destroy(own); if (small != null) { small.Release(); Destroy(small); } if (read != null) Destroy(read); if (s_card == this) { s_card = null; Blind = Wait = false; } }

		private static void Make()
		{
			GameObject g = new GameObject("H5ReplayCard"); Canvas v = g.AddComponent<Canvas>(); v.renderMode = RenderMode.ScreenSpaceOverlay; v.sortingOrder = 5001;
			CanvasScaler sc = g.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920f, 1080f); sc.matchWidthOrHeight = 1f;
			s_card = g.AddComponent<ReplayCard>(); s_card.group = g.AddComponent<CanvasGroup>(); s_card.group.alpha = 0f; s_card.group.blocksRaycasts = false;
			s_card.ground = Picture(g.transform, "ground", null, new Color(0.04f, 0.05f, 0.07f, 1f));
			s_card.made = Time.unscaledTime;
			try { if (s_card.Import()) return; } catch (Exception ex) { s_card.Broken(ex.Message); return; }
			s_card.Stock();
		}

		private static string Folder { get { return Path.Combine(Path.Combine(Path.GetDirectoryName(Application.dataPath), "H5TrackLoader"), "replay_screens"); } }
		private static bool Is(string f, string[] kinds) { return Array.IndexOf(kinds, Path.GetExtension(f).ToLowerInvariant()) >= 0; }

		internal static void MakeFolder()
		{
			try
			{
				Directory.CreateDirectory(Folder);
				string set = Path.Combine(Folder, "settings.txt");
				if (!File.Exists(set)) File.WriteAllText(set, "# Caution Replay: how the videos in this folder are shown. Read again at every caution.\r\n#\r\n"
					+ "# see_through = auto   a video with see-through parts runs over the replay like a TV wipe, any other one is a full picture\r\n"
					+ "# see_through = on     always over the replay\r\n"
					+ "# see_through = off    always a full picture that fades in and out. Use this if a video looks wrong\r\n\r\n"
					+ "see_through = auto\r\n\r\n"
					+ "# For one video only, its file name instead (without the # in front):\r\n# myvideo.webm = off\r\n");
				string note = Path.Combine(Folder, "READ ME.txt"); if (File.Exists(note)) return;
				File.WriteAllText(note, "Pictures and short videos for the Caution Replay (NH5 Enhancements)\r\n\r\n"
					+ "Put your own files in this folder. They are shown before, between and after the parts of the replay\r\ninstead of the loading screen. With more than one file, each replay picks another one.\r\n\r\n"
					+ "Pictures: .png .jpg   (1920 x 1080 fits best, other shapes are cut to fill the screen)\r\n"
					+ "Videos:   .webm .mp4   (up to 5 seconds are shown, without sound)\r\n"
					+ "          .webm with VP8 works on every PC. .mp4 (H.264) needs the video support of Windows.\r\n\r\n"
					+ "Wipes: a .webm (VP8) with see-through parts, saved with an alpha channel, runs over the replay itself.\r\n"
					+ "It should cover the whole picture for a moment in the middle: that is when the replay changes behind it.\r\n"
					+ "Does a video look wrong? settings.txt in this folder turns that off, for all videos or for one.\r\n\r\n"
					+ "Want the series logo on top? End the file name with _logo, for example  mytrack_logo.jpg\r\n\r\n"
					+ "A new file is found at the next caution. Empty folder = the loading screen with the series logo.\r\n");
			}
			catch (Exception ex) { Entrypoint.Log("replay card: folder not made: " + ex.Message); }
		}

		private static string Mode(string file)
		{
			string all = "auto", one = null, name = Path.GetFileName(file), set = Path.Combine(Folder, "settings.txt");
			try
			{
				if (File.Exists(set)) foreach (string line in File.ReadAllLines(set))
				{
					string l = line.Trim(); int k = l.LastIndexOf('='); if (k <= 0 || l[0] == '#') continue;
					string key = l.Substring(0, k).Trim(), v = l.Substring(k + 1).Trim().ToLowerInvariant();
					if (v == "yes" || v == "true") v = "on"; else if (v == "no" || v == "false") v = "off";
					if (v != "auto" && v != "on" && v != "off") { Entrypoint.Log("replay card: settings.txt: \"" + l + "\" not understood, use auto, on or off"); continue; }
					if (string.Equals(key, "see_through", StringComparison.OrdinalIgnoreCase)) all = v; else if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase)) one = v;
				}
			}
			catch (Exception ex) { Entrypoint.Log("replay card: settings.txt not read: " + ex.Message); }
			return one ?? all;
		}

		private bool Import()
		{
			if (!Directory.Exists(Folder)) return false;
			List<string> all = new List<string>(); foreach (string f in Directory.GetFiles(Folder)) if (Is(f, Pictures) || Is(f, Videos)) all.Add(f);
			if (all.Count == 0) return false;
			if (all.Count > 1) all.Remove(s_last);                                                    // not twice in a row
			file = s_last = all[new System.Random(Guid.NewGuid().GetHashCode()).Next(all.Count)];
			logoOn = Path.GetFileNameWithoutExtension(file).EndsWith("_logo", StringComparison.OrdinalIgnoreCase);
			GameObject g = new GameObject("own", typeof(RectTransform)); g.transform.SetParent(transform, false); screen = g.AddComponent<RawImage>(); screen.raycastTarget = false;
			if (Is(file, Pictures))
			{
				own = new Texture2D(2, 2, TextureFormat.RGBA32, true); if (!ImageConversion.LoadImage(own, File.ReadAllBytes(file), true) || own.width <= 8) throw new Exception("not a picture");
				own.wrapMode = TextureWrapMode.Clamp; screen.texture = own; Fill(g, own.width, own.height); Entrypoint.Log("replay card: picture " + Path.GetFileName(file) + ", " + own.width + " x " + own.height);
			}
			else
			{
				screen.enabled = false; film = Film.Loading; mode = Mode(file); player = gameObject.AddComponent<VideoPlayer>(); player.playOnAwake = false; player.isLooping = false; player.waitForFirstFrame = true;
				player.audioOutputMode = VideoAudioOutputMode.None; player.renderMode = VideoRenderMode.APIOnly; player.source = VideoSource.Url; player.url = file;
				player.errorReceived += delegate(VideoPlayer v, string why) { if (this != null && film != Film.None) Broken(why); };
				player.Prepare();
			}
			if (logoOn) Emblem();
			return true;
		}

		// fills any screen, never squeezed
		private static void Fill(GameObject g, float w, float h)
		{
			AspectRatioFitter f = g.GetComponent<AspectRatioFitter>(); if (f == null) f = g.AddComponent<AspectRatioFitter>();
			f.aspectRatio = w / Math.Max(1f, h); f.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
		}

		private void Stock()
		{
			GameObject g = gameObject; Transform old = transform.Find("logo"); if (old != null) Destroy(old.gameObject);
			if (s_photo != null)
			{
				Image p = Picture(g.transform, "track", s_photo, Color.white); Fill(p.gameObject, s_photo.rect.width, s_photo.rect.height);
				p.rectTransform.localScale = new Vector3(1.09f, 1.09f, 1f);                            // the game's pictures have a black edge of 64 / 28 pixels
				Picture(g.transform, "shade", null, new Color(0f, 0f, 0f, 0.45f));
			}
			Emblem(); Entrypoint.Log("replay card: track picture " + (s_photo == null ? "none" : s_photo.rect.width + " x " + s_photo.rect.height));
		}

		private void Emblem()
		{
			string from; Sprite logo = Logo(out from);
			if (logo != null)
			{
				Image l = Picture(transform, "logo", logo, Color.white); l.preserveAspect = true;
				RectTransform r = l.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(1200f, 760f); r.anchoredPosition = Vector2.zero;
			}
			Entrypoint.Log("replay card: logo " + from);
		}

		private static Image Picture(Transform at, string name, Sprite s, Color c)
		{
			GameObject g = new GameObject(name, typeof(RectTransform)); g.transform.SetParent(at, false);
			RectTransform r = g.GetComponent<RectTransform>(); r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
			Image i = g.AddComponent<Image>(); i.sprite = s; i.color = c; i.raycastTarget = false; return i;
		}

		// without the empty edges: these logos leave room around them and came out half as large as the game's
		private static Rect Seen(Texture2D t)
		{
			Color32[] c = t.GetPixels32(); int w = t.width, h = t.height, l = w, r = -1, b = h, u = -1;
			for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (c[y * w + x].a > 24) { if (x < l) l = x; if (x > r) r = x; if (y < b) b = y; if (y > u) u = y; }
			return r - l < 8 || u - b < 8 ? new Rect(0f, 0f, w, h) : new Rect(l, b, r - l + 1, u - b + 1);
		}

		internal static Sprite Logo(out string from)
		{
			from = "none";
			try
			{
				string key = "";
				Type mods = AccessTools.TypeByName("H5TrackLoader.SteamNetMods"); System.Reflection.MethodInfo which = mods == null ? null : AccessTools.Method(mods, "ActiveKeyForCurrentLeague");
				if (which != null) try { key = which.Invoke(null, null) as string ?? ""; } catch (Exception) { }
				string late = H5AllTracks.LateModelTracks.LogoFile(); if (late != null) key = "Late Models";
				if (key != "" && key.IndexOfAny(Path.GetInvalidFileNameChars()) < 0)
				{
					if (s_file == null || s_fileKey != key)
					{
						string file = Path.Combine(Path.Combine(Path.Combine(Path.GetDirectoryName(Application.dataPath), "H5TrackLoader"), key), key + "_series_logo.png"); if (late != null) file = late;
						if (File.Exists(file))
						{
							if (s_file != null) { Destroy(s_file.texture); Destroy(s_file); s_file = null; }
							Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, true); t.hideFlags = HideFlags.HideAndDontSave;
							if (ImageConversion.LoadImage(t, File.ReadAllBytes(file)) && t.width > 8) { t.wrapMode = TextureWrapMode.Clamp; s_file = Sprite.Create(t, Seen(t), new Vector2(0.5f, 0.5f)); s_file.hideFlags = HideFlags.HideAndDontSave; s_fileKey = key; }
							else Destroy(t);
						}
					}
					if (s_file != null && s_fileKey == key) { from = "of the added series " + key; return s_file; }
				}
				ILeagueInfo l = MGI.Types.InterfaceSingleton<LeagueManager, ILeagueManager>.Instance.GetCurrentLeagueInfo();
				if (l != null) s_logo = l.logo;
				if (s_logo != null) from = "of the game: " + s_logo.name;
				return s_logo;
			}
			catch (Exception ex) { from = "failed: " + ex.Message; return null; }
		}
	}
}
