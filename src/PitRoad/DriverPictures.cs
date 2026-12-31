// NH5 Enhancements - 2026-12-30, tester. Without the 60 frames limit (SeasonLoad, test3) a series still took 4.5 s: PersonaAssetWarehouse.LoadAssetsForLeague asks for one driver's file, waits, for his
// photo, waits, for his number, waits, about five frames for each of 190 drivers, and a frame takes 17 ms there. The files are 250 kB with hardly any unpacking: here they are read at once, as many as fit into 30 ms, then the next frame.
// The game's own coroutine still begins (it knows the season, and the track loader's hook on it makes Xfinity and Trucks use their 2020 drivers in 2022). Whatever cannot be read this way is loaded as the game does it. Only when the season is changed: at its start the game loads them quickly enough by itself.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MGI;
using MGI.Utility.AssetBundles;
using UnityEngine;

namespace H5PitRoad
{
	internal static class DriverPictures
	{
		private const float SLICE = 0.03f;      // seconds of reading in one frame
		private static ConstructorInfo s_box; private static MethodInfo s_path; private static FieldInfo s_root, s_loaded, s_all; private static int s_errors;

		internal static void Install()
		{
			Type w = typeof(PersonaAssetWarehouse), box = w.GetNestedType("PersonaAssetContainer", AccessTools.all);
			s_box = box == null ? null : box.GetConstructor(AccessTools.all, null, new[] { typeof(Sprite), typeof(Sprite) }, null);
			s_path = AccessTools.Method(typeof(AssetBundleManager), "make_file_path"); s_root = AccessTools.Field(typeof(AssetBundleManager), "m_pathToBundles");
			s_loaded = AccessTools.Field(w, "m_loaded_assets"); s_all = AccessTools.Field(w, "m_warehouse"); MethodInfo m = AccessTools.Method(w, "LoadAssetsForLeague");
			if (s_box == null || s_path == null || s_root == null || s_loaded == null || s_all == null || m == null) { Entrypoint.Log("driver pictures: this game is not the one this part knows: loaded as before"); return; }
			new Harmony("h5.driverpictures").Patch(m, null, new HarmonyMethod(typeof(DriverPictures), "AfterStart"));
		}

		private static void AfterStart(LeagueType league, ref IEnumerator __result) { if (__result != null && s_errors < 3 && ApplicationState.isInstantiated && ApplicationState.IsSwitchingGameYear()) __result = Run(__result, league); }

		private static object Field(object o, string part)
		{
			foreach (FieldInfo f in o.GetType().GetFields(AccessTools.all)) if (f.Name.IndexOf(part, StringComparison.Ordinal) >= 0) return f.GetValue(o);
			throw new Exception("no " + part + " in " + o.GetType().Name);
		}

		private static IEnumerator Run(IEnumerator game, LeagueType league)
		{
			float began = Time.realtimeSinceStartup;
			if (!game.MoveNext()) yield break;
			yield return game.Current;      // the first driver's file, or the clean-up when there is nobody to load
			List<PersonaAssetWarehouseInfo> todo = Todo(game, league);
			if (todo == null) { while (game.MoveNext()) yield return game.Current; yield break; }
			int fast = 0; List<PersonaAssetWarehouseInfo> slow = new List<PersonaAssetWarehouseInfo>(); float t = Time.realtimeSinceStartup;
			foreach (PersonaAssetWarehouseInfo p in todo)
			{
				if (Read(p)) fast++; else slow.Add(p);
				if (Time.realtimeSinceStartup - t < SLICE) continue;
				yield return null; t = Time.realtimeSinceStartup;
			}
			foreach (PersonaAssetWarehouseInfo p in slow)      // as the game does it
			{
				string file = "PersonaAssets/" + p.bundleName;
				yield return AssetBundleManager.LoadBundleAsync(file);
				if (!AssetBundleManager.IsBundleLoaded(file)) { Keep(p, null, null); continue; }
				AssetBundleRequest photo = AssetBundleManager.GetAssetFromBundleAsync<Sprite>(file, p.headshotName); yield return photo;
				AssetBundleRequest number = AssetBundleManager.GetAssetFromBundleAsync<Sprite>(file, p.carNumberName); yield return number;
				Keep(p, photo == null ? null : photo.asset as Sprite, number == null ? null : number.asset as Sprite); AssetBundleManager.UnloadBundle(file);
			}
			yield return Resources.UnloadUnusedAssets();
			Entrypoint.Log("driver pictures: " + league + ", " + fast + " drivers" + (slow.Count > 0 ? " and " + slow.Count + " the game's way" : "") + " in " + (Time.realtimeSinceStartup - began).ToString("0.0") + " s");
		}

		// who has to be loaded, from what the game's coroutine worked out on its first step; null = it has to go on by itself
		private static List<PersonaAssetWarehouseInfo> Todo(IEnumerator game, LeagueType league)
		{
			try
			{
				if ((int)Field(game, "$PC") != 1) return null;
				bool future = (bool)Field(game, "<isFutureYear>"); string mark = (string)Field(game, "<newSeasonSuffix>"), first = (string)Field(game, "<bundle_name>"); int i = (int)Field(game, "<i>");
				List<PersonaAssetWarehouseInfo> all = ((Dictionary<LeagueType, List<PersonaAssetWarehouseInfo>>)s_all.GetValue(PersonaAssetWarehouse.Instance))[league], l = new List<PersonaAssetWarehouseInfo>();
				for (; i < all.Count; i++) if (all[i].bundleName.EndsWith(mark) == future) l.Add(all[i]);
				if (l.Count == 0 || first != "PersonaAssets/" + l[0].bundleName) return null;
				if (AssetBundleManager.IsBundleLoaded(first)) AssetBundleManager.UnloadBundle(first);      // the one the game has just opened: read again below
				return l;
			}
			catch (Exception ex) { s_errors++; Entrypoint.Log("driver pictures: " + league + " loaded the game's way: " + ex); return null; }
		}

		private static bool Read(PersonaAssetWarehouseInfo p)
		{
			AssetBundle b = null;
			try
			{
				string file = "PersonaAssets/" + p.bundleName; if (AssetBundleManager.IsBundleLoaded(file)) return false;
				AssetBundleManager m = AssetBundleManager.Instance; string path = (string)s_path.Invoke(m, new object[] { file, s_root.GetValue(m) });
				if (!System.IO.File.Exists(path) || (b = AssetBundle.LoadFromFile(path)) == null) return false;
				Sprite photo = b.LoadAsset<Sprite>(p.headshotName), number = b.LoadAsset<Sprite>(p.carNumberName);
				Keep(p, photo, number); return true;
			}
			catch (Exception ex) { if (s_errors++ < 3) Entrypoint.Log("driver pictures: " + p.bundleName + ": " + ex.Message); return false; }
			finally { if (b != null) b.Unload(false); }
		}

		private static void Keep(PersonaAssetWarehouseInfo p, Sprite photo, Sprite number) { ((IDictionary)s_loaded.GetValue(PersonaAssetWarehouse.Instance))[p.id] = s_box.Invoke(new object[] { photo, number }); }
	}
}
