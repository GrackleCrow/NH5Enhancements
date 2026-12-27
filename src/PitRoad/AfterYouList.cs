// NH5 Enhancements - setting Rival Tags: who is after you, above the place of the rival card (2026-12-26, tester
// ). It took the place of the tag over the car (1.5-test57 to 60).
// How far = along the track. The game gives every car's place on the track in units of its own: what one is in metres is learned from your own car's way in the first seconds. Not known yet or not believable: the straight line.
using System;
using MGI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace H5PitRoad
{
	internal static class AfterYouList
	{
		internal const int MOST = 2; private const int N = 64;
		private const float EVERY = 0.2f, STAY = 12f;                                         // s; metres another one must be closer to take a place
		internal static readonly int[] Car = { -1, -1 }; internal static readonly string[] Name = { "", "" }, Far = { "", "" };
		internal static int Shown, Version;                                                 // how many lines; changes with every new text
		private static float s_next; private static int s_errors; private static ulong s_said;
		private static bool s_has; private static float s_long, s_way, s_units; private static Vector3 s_pos; private static float s_metres, s_round; private static int s_me = -1;
		private static readonly float[] s_last = new float[N]; private static readonly bool[] s_moves = new bool[N];

		internal static void Clear() { Shown = 0; Car[0] = Car[1] = -1; Version++; s_said = 0UL; s_has = false; s_way = s_units = s_metres = s_round = 0f; s_me = -1; s_errors = 0; s_lapAt = -99f; Array.Clear(s_moves, 0, N); Array.Clear(s_last, 0, N); }

		// every physics step
		internal static void Step()
		{
			if (s_errors > 3 || (Time.time < s_next && Time.time > s_next - 1f)) return;
			s_next = Time.time + EVERY;
			try { Run(); } catch (Exception ex) { s_errors++; None(); Entrypoint.Log("after you list: " + ex); }
		}
		private static void None() { if (Shown == 0) return; Shown = 0; Car[0] = Car[1] = -1; Version++; }

		private static void Run()
		{
			int me = AiAnger.You; MGIPhysXProvider cars = MGIPhysXProvider.GetGlobal();
			if (H5Horsepower.Horsepower.Tags <= 0 || H5Horsepower.Horsepower.Retaliation <= 0 || me < 0 || cars == null) { None(); return; }
			Rigidbody mine = cars.GetRigidBody(me); PhysType.LCarPacket p = cars.GetCarPacket(me);
			if (mine == null || p == null) { None(); return; }
			Learn(me, p.longitude, mine.transform.position);

			int a = -1, b = -1; float da = 0f, db = 0f, sa = 0f, sb = 0f;
			for (int i = 0; i < N; i++)
			{
				if (!AiAnger.After(i)) continue;
				float behind; if (!Gap(cars, i, p.longitude, mine.transform.position, out behind)) continue;
				float d = Math.Abs(behind) - (i == Car[0] || i == Car[1] ? STAY : 0f);
				if (a < 0 || d < da) { b = a; db = da; sb = sa; a = i; da = d; sa = behind; }
				else if (b < 0 || d < db) { b = i; db = d; sb = behind; }
			}
			if (a >= 0 && a == Car[1] && b == Car[0] && b >= 0 && Math.Abs(sa) > Math.Abs(sb) - STAY) { int c = a; a = b; b = c; float s = sa; sa = sb; sb = s; }      // the two do not change places all the time
			int n = a < 0 ? 0 : b < 0 ? 1 : 2;
			if (n != Shown) { Shown = n; Version++; }
			Set(0, a, sa); Set(1, b, sb);
		}

		private static void Set(int k, int car, float behind)
		{
			if (car < 0) { Car[k] = -1; return; }
			if (car != Car[k]) { Car[k] = car; Name[k] = Who(car); Version++; }
			string far = Text(behind);
			if (far != Far[k]) { Far[k] = far; Version++; }
			if ((s_said & (1UL << car)) != 0UL) return;
			s_said |= 1UL << car; Entrypoint.Log("after you list: " + Name[k] + " (car " + car + ") " + far + " (" + behind.ToString("0") + " m, one unit = " + s_metres.ToString("0.000") + " m)");
		}

		private static string Text(float behind)
		{
			float ft = Math.Abs(behind) * 3.28084f;
			string side = behind >= 0f ? " BACK" : " AHEAD";
			if (ft >= 5280f) return (ft / 5280f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " MI" + side;
			return Math.Max(10, (int)Math.Round(ft / 10f) * 10) + " FT" + side;
		}

		// metres in one unit of the game's place on the track, with its sign; from some 400 m of your own way
		private static void Learn(int me, float at, Vector3 pos)
		{
			if (s_me != me) { s_me = me; s_has = false; }
			if (s_has)
			{
				float way = Vector3.Distance(pos, s_pos), units = at - s_long;
				if (way > 2f && way < 40f && units != 0f)
				{
					float one = way / units, known = s_metres != 0f ? s_metres : s_units != 0f ? s_way / s_units : 0f;
					if (known == 0f || (one / known > 0.5f && one / known < 2f)) { s_way += way; s_units += units; }      // not the jump at the line
					else if (s_metres != 0f && Math.Sign(units) != Math.Sign(s_metres) && Math.Abs(units) > 20f * Math.Abs(way / s_metres)) s_round = Math.Abs(units) + Math.Abs(way / s_metres);      // over the line: a lap in units
					else if (s_metres == 0f) { s_way = s_units = 0f; }
					if (s_way > 400f) { s_metres = s_way / s_units; if (s_way > 4000f) { s_way *= 0.5f; s_units *= 0.5f; } }
				}
			}
			s_has = true; s_long = at; s_pos = pos;
		}

		// metres he is behind you, negative = ahead
		private static bool Gap(MGIPhysXProvider cars, int car, float mine, Vector3 pos, out float behind)
		{
			behind = 0f;
			Rigidbody r = cars.GetRigidBody(car); PhysType.LCarPacket p = cars.GetCarPacket(car);
			if (r == null || p == null) return false;
			Vector3 to = r.transform.position - pos; float line = to.magnitude;
			if (p.longitude != s_last[car]) { s_moves[car] = s_last[car] != 0f; s_last[car] = p.longitude; }
			Rigidbody me = cars.GetRigidBody(s_me);
			behind = me != null && Vector3.Dot(to, me.transform.forward) > 0f ? -line : line;
			float lap = Lap();
			if (s_metres == 0f || !s_moves[car] || line < 15f || !(lap > 100f)) return true;       // door to door the straight line is better
			float units = mine - p.longitude, round = s_round > 0f ? s_round : Math.Abs(lap / s_metres);      // measured at the line, the length on paper until then
			if (s_round == 0f && line < 150f) return true;
			units -= round * (float)Math.Round(units / round);
			float along = units * s_metres;
			if (Math.Abs(along) > line * 0.9f - 10f) behind = along;                             // never shorter than the straight line
			return true;
		}

		private static float s_lap; private static float s_lapAt = -99f;
		private static float Lap()
		{
			if (Time.time - s_lapAt < 10f && Time.time >= s_lapAt) return s_lap;
			s_lapAt = Time.time;
			MGIOptionsHub g = MGIOptionsHub.GetGlobal(); IEventInfo e = g == null ? null : g.GetEventInfo();
			return s_lap = e == null || e.track == null ? 0f : e.track.trackLength * 1609.34f;
		}

		// both Busches in the race: the whole name
		private static string Who(int car)
		{
			string n = RivalTags.NameOf(car); CarList l = CarList.GetGlobal();
			for (int i = 0; l != null && car < l.Count() && i < l.Count(); i++)
				if (i != car && RivalTags.NameOf(i) == n && l[car] != null && !string.IsNullOrEmpty(l[car].driver_name)) return l[car].driver_name.Trim().Replace("<", "").ToUpperInvariant();
			return n;
		}
	}

	// the lines of one speed display, as wide as the card and right above its place
	internal sealed class AfterYouLines
	{
		private const float W = 290f, H = 32f, GAP = 3f;
		private static readonly Color Red = new Color(1f, 0.27f, 0.22f, 1f);
		private readonly GameObject[] go = new GameObject[AfterYouList.MOST]; private readonly TextMeshProUGUI[] name = new TextMeshProUGUI[AfterYouList.MOST], far = new TextMeshProUGUI[AfterYouList.MOST];
		private readonly bool[] level = new bool[AfterYouList.MOST]; private readonly int[] tries = new int[AfterYouList.MOST];

		internal AfterYouLines(GameObject root, TextMeshProUGUI src, bool inCar)
		{
			for (int i = 0; i < AfterYouList.MOST; i++)
			{
				Transform old = root.transform.Find("H5AfterYou" + i);                       // a split-screen copy
				if (old != null) { old.gameObject.SetActive(false); UnityEngine.Object.Destroy(old.gameObject); }
				go[i] = RivalCard.Box("H5AfterYou" + i, root.transform, 0f, 0f, W, H);
				go[i].SetActive(false);
				RectTransform r = (RectTransform)go[i].transform;
				r.anchorMin = r.anchorMax = r.pivot = new Vector2(1f, 0f);
				r.anchoredPosition = new Vector2(0f, (inCar ? 68f : 250f) + 84f + 6f + (H + GAP) * i);      // the card is 84 high
				RivalCard.Picture("Back", go[i].transform, 0f, 0f, W, H).color = new Color(0.05f, 0.05f, 0.06f, 0.8f);
				name[i] = RivalCard.Text("Name", go[i].transform, src, 10f, 0f, 118f, H, 22f);
				far[i] = RivalCard.Text("Far", go[i].transform, src, 130f, 0f, 150f, H, 19f);
				far[i].enableAutoSizing = false; far[i].fontSize = 19f; far[i].overflowMode = TextOverflowModes.Overflow;      // one size: centred once, the number changes often
				far[i].alignment = TextAlignmentOptions.CaplineRight;
				name[i].color = far[i].color = Red;
			}
		}

		// the closest one is the lower line, next to the card
		internal void Show()
		{
			for (int i = 0; i < AfterYouList.MOST; i++)
			{
				if (go[i] == null) continue;
				bool on = i < AfterYouList.Shown;
				if (!on) { if (go[i].activeSelf) go[i].SetActive(false); continue; }
				if (far[i].text != AfterYouList.Far[i]) far[i].text = AfterYouList.Far[i];
				if (name[i].text != AfterYouList.Name[i]) { name[i].text = AfterYouList.Name[i]; level[i] = false; tries[i] = 0; }
				if (!go[i].activeSelf) { go[i].SetActive(true); far[i].alignment = TextAlignmentOptions.CaplineRight; name[i].alignment = TextAlignmentOptions.CaplineLeft; }      // TMP changes it on the first start
				if (level[i] || !go[i].activeInHierarchy) continue;
				bool a = RivalCard.Level(name[i], 0f, H), b = RivalCard.Level(far[i], 0f, H);
				level[i] = (a && b) || ++tries[i] > 5;
			}
		}
	}
}
