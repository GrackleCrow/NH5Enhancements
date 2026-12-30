// The pit stop after the Caution Replay (2026-12-27, tester).
// Under a caution the game only works out the stop. Its picture of a stop is a scene of its own (PitAnimFactory): crew, a second car in your paint with your damage, a camera that moves by itself and the sounds, put at your stall.
// It needs nothing from the physics, so it is shown while the race is still held for the replay: made here the way PitAnimController does it, the race camera hangs on the scene's own camera. It ends with the
// event "AnimationOver" in its clip: 19 s for four tires, 11.5 s for two, 6.5 s for fuel only. Then the game goes on with the skip as always; the real stop and its time are the game's, as before.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using PitAnim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace H5PitRoad
{
	internal static partial class CautionReplay
	{
		private static GameObject s_crew; private static Animator[] s_people; private static bool s_pitAsked, s_crewRuns; private static float s_crewBegan, s_crewTime, s_crewEnd;

		// the replay is covered by the card: is there a stop to show? Asked once per replay
		private static bool ToPits()
		{
			if (s_pitAsked || s_fin || s_parts.Count > 0) return false; s_pitAsked = true;
			try { return Stop(); }
			catch (Exception ex)
			{
				Entrypoint.Log("caution replay: pit stop not shown: " + ex);
				CrewSounds.Stop(); if (s_cam != null) s_cam.SetParent(null, false); if (s_crew != null) UnityEngine.Object.Destroy(s_crew); s_crew = null; ReplayCard.Wait = false; return false;
			}
		}

		private static bool Pits(out PhysType.YFLeaderboard l)
		{
			int me = MGIGameMaster.GetGlobal().GetPlayerCar(0); PhysDLL.YFGetLeaderboard(out l); bool pits = false;
			if (l.e != null) for (int i = 0; i < l.cnt && i < l.e.Length; i++) if (l.e[i].car == me) pits = l.e[i].intends_to_pit;
			return pits;
		}
		private static bool Stop()
		{
			int me = MGIGameMaster.GetGlobal().GetPlayerCar(0); PhysType.YFLeaderboard l; if (!Pits(out l)) return false;
			NHostData.PitTasks t; ((NHostData.IPitTasksProvider)MGIProviderManager.GetGlobal().GetPitTasksProvider()).Get(out t, 0);
			string what = "tires " + t.tires + ", fuel " + t.fuel; PitAnimFactory made = PitAnimFactory.isInstantiated ? PitAnimFactory.Instance : null;
			if (made == null || !made.IsReady() || !MGIPitboxController.isInstantiated) { Entrypoint.Log("caution replay: you pit (" + what + "), but the crew is not loaded"); return false; }
			GameObject[] at = AccessTools.Field(typeof(MGIPitboxController), "m_anim_attach").GetValue(MGIPitboxController.Instance) as GameObject[];
			if (at == null || at.Length == 0 || at[0] == null) { Entrypoint.Log("caution replay: you pit (" + what + "), but there is no stall for you"); return false; }
			System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
			Unmount(); ReplayCard.Stay(); CrewSounds.Ready(); s_crew = made.FabricateAnimation(t.tires, t.fuel, 0); if (s_crew == null) { ReplayCard.Wait = false; Entrypoint.Log("caution replay: you pit for no tires and no fuel, nothing to show"); return false; }
			bool other = MGIOptionsHub.GetGlobal().GetEventInfo().track.mirrorPitBoxes, later = Later(); Transform x = s_crew.transform; x.SetParent(at[0].transform);      // the same places as in PitAnimController
			x.localPosition = other ? new Vector3(later ? 0.23f : 0.63f, 0.01f, 0.06f) : later ? new Vector3(-0.23f, 0.01f, -0.06f) : Vector3.zero; x.localRotation = Quaternion.identity;
			Animator[] all = s_crew.GetComponentsInChildren<Animator>(true); foreach (Animator a in all) a.enabled = false;
			for (int i = 0; i < x.childCount; i++) x.GetChild(i).gameObject.SetActive(true);
			Camera eye = s_crew.GetComponentInChildren<Camera>(true); PitAnimFinishedNotifier end = s_crew.GetComponentInChildren<PitAnimFinishedNotifier>(true); if (eye == null) throw new Exception("no camera in the scene"); CrewSounds.Scene = s_crew.transform;
			eye.enabled = false; s_crewEnd = 0f; float longest = 0f; Animator clock = end == null ? null : end.GetComponent<Animator>();
			if (clock != null && clock.runtimeAnimatorController != null) foreach (AnimationClip c in clock.runtimeAnimatorController.animationClips) { longest = Math.Max(longest, c.length); foreach (AnimationEvent e in c.events) if (e.functionName == "AnimationOver") s_crewEnd = Math.Max(s_crewEnd, e.time); }
			if (s_crewEnd < 2f) s_crewEnd = longest; if (s_crewEnd < 2f || s_crewEnd > 40f) s_crewEnd = 12f;
			// from here on the replay itself is over: the cars go back to where they are, its signs go
			ReplayEngines.Stop(); PutBack(); ClearSmoke(); try { RealLooks(); } catch (Exception ex) { Entrypoint.Log("caution replay: damage not put back: " + ex); }
			if (s_sign != null) UnityEngine.Object.Destroy(s_sign); s_slow = null; s_list = null; Hint();
			s_cam.SetParent(eye.transform, false); s_cam.localPosition = Vector3.zero; s_cam.localRotation = Quaternion.identity;
			RaceCameras.RaceCameraPackage cams = RaceCameras.RaceCameraPackage.Instance; Camera race = cams == null ? null : cams.GetCamera(0); if (race != null) race.fieldOfView = s_fov;
			try { MGI.Types.MonoLazySingleton<MGI.AtTrackEffects>.Instance.ResetTemporalEffects(0); } catch (Exception) { }
			try { Field(me, at[0].transform.position, l); } catch (Exception ex) { s_field = false; Entrypoint.Log("caution replay: the field behind your pit stop: " + ex); }
			s_people = all; s_crewRuns = false; s_crewTime = 0f; s_crewBegan = Time.unscaledTime; s_skipAt = -1f; s_skipCard = false; ReplayCard.Wait = true; s_phase = Phase.Pit;
			Entrypoint.Log("caution replay: your pit stop (" + what + "), " + s_crewEnd.ToString("0.0") + " s, view " + s_fov.ToString("0") + " degrees (the scene's own " + eye.fieldOfView.ToString("0") + ") [" + took.ElapsedMilliseconds + " ms]");
			return true;
		}

		private static bool Later()
		{
			try { return MGI.Types.LazySingleton<MGI.GameYearManager>.Instance.IsFutureYearActive(); }
			catch (Exception ex) { Entrypoint.Log("caution replay: pit stall of the year not known: " + ex.Message); return false; }
		}

		// every frame while the stop is shown
		private static void Crew(float now)
		{
			if (s_crew == null || s_cam == null) { Close("the pit stop is gone"); return; }
			if (!s_crewRuns)
			{
				if (now - s_crewBegan < 0.3f) return;
				s_crewRuns = true; foreach (Animator a in s_people) if (a != null) a.enabled = true;      // it begins when the card is about to open
				ReplayCard.Wait = false; ReplayCard.Hide(0.3f); return;
			}
			s_crewTime += Time.deltaTime;
			if (s_skipAt <= 0f && now - s_crewBegan > 0.8f && Pressed()) s_skipAt = now;
			if (!s_skipCard && !ReplayCard.Opening && !ReplayCard.Covering && (s_skipAt > 0f || s_crewTime >= s_crewEnd - ReplayCard.Lead)) { s_skipCard = true; s_cardAt = now; ReplayCard.Show(0.2f); }
			if (s_skipCard && (ReplayCard.Over || now - s_cardAt > 5f)) Close(s_skipAt > 0f ? "skipped in the pit stop after " + s_crewTime.ToString("0.0") + " s" : "shown to the end, with your pit stop");
			else if (now - s_crewBegan > s_crewEnd + 15f) Close("the pit stop took too long");
		}
		private static float s_cardAt;

		private static void Hint()
		{
			s_sign = new GameObject("H5ReplaySign"); Canvas v = s_sign.AddComponent<Canvas>(); v.renderMode = RenderMode.ScreenSpaceOverlay; v.sortingOrder = 5000;
			CanvasScaler sc = s_sign.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920f, 1080f); sc.matchWidthOrHeight = 1f;
			Image back = Back(new Vector2(1f, 0f), new Vector2(-56f, 48f), new Vector2(460f, 60f)); TextMeshProUGUI any = Text("PRESS ANY BUTTON TO SKIP", new Vector2(1f, 0f), new Vector2(-80f, 60f), 28f, TextAlignmentOptions.BottomRight);
			back.rectTransform.sizeDelta = new Vector2(Mathf.Clamp(any.GetPreferredValues().x, 200f, 900f) + 48f, 60f);
		}
	}
}
