using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using HarmonyLib;
using MGI;
using NHostData;
using PhysicsObjects;
using PhysType;

namespace H5Horsepower
{
	internal static class Horsepower
	{
		private static readonly string[] Labels = { "100% (Default)", "105%", "110%", "115%", "120%", "130%", "150%", "175%", "200%", "250%", "300%", "400%", "500%" };
		private static readonly float[] Pct = { 100f, 105f, 110f, 115f, 120f, 130f, 150f, 175f, 200f, 250f, 300f, 400f, 500f };
		private static float s_pct = 100f;
		// gearing = auto (default) | stock: auto lengthens the final drive (rear_end_ratio / power^(1/3)) so the extra power moves the rev limiter's speed up
		// with the speed the power can reach (drag-limited top speed ~ power^(1/3)); without it the engine hits the limiter first and nothing is felt
		private static bool s_gear = true;
		private static int s_gearLogged;
		// ai = follow (default) | off: the AI drives to a skill target, not to what its engine can do, so its skill table is raised by power^(1/3)
		// (the same speed gain the power gives a car) - the table lever IndyCarH5 uses for its AI
		private static bool s_ai = true;
		// grip = auto (default) | stock | <percent, 25-1000>: tire friction (Axle.frict_k1 / frict_k2 / long_frict, every axle set) - auto = power^(2/3),
		// so cornering speed (~sqrt(grip)) rises as much as the drag-limited straight speed (~power^(1/3)) does
		private static string s_gripCfg = "auto";
		// ss = 0..3 superspeedway stability (Daytona / Talladega spin easily with the extra power, tester 2026-12-17): the restrictor-plate engine sets get only
		// power^exp of the gain (exp 1 / .75 / .5 / .25) and BodySuperspeedway's lift values (negative = downforce) are multiplied (x1 / 1.25 / 1.5 / 2, rear +10%)
		private static int s_ss = 2;
		// short = 0-3, default 2: Short Track Power - on short tracks (the track's driver-ranking category DRC_SHORT / dirt short) the engine, gearing
		// and AI get power^{1, .75, .5, .25} instead of the full power (tester 2026-12-19 at 300%)
		private static int s_short = 2;
		// smooth = 0-2, default 1: Smooth Power - the engine's peak torque (torque_max) gets power^{1, .75, .5} while peak power (power_max) gets the full
		// power: less shove at low revs (corner exits), the same top end (tester 2026-12-19, controller + Expert aids: "Spins on throttle" even on Impossible grip)
		private static int s_smooth = 1;
		private static bool s_moreRows;
		private static float StiffExp = 0.5f;
		// cg = auto (default) | stock: with x grip the car corners at x the g, so x the weight moves to the outside tires and the inside rear goes light -
		// the springs and centre of gravity are built for stock grip (tester 2026-12-19; stock
		// grip and power did not spin). auto lowers Chassis.cm_height by / grip, so the load transfer per corner stays stock.
		// tester 2026-12-19 after trying it: "That brought back the looseness" -> default stock, auto stays as an option
		private static bool s_cg = false;
		private static Chassis LowerCg(Chassis c)
		{
			try
			{
				if (c == null || !s_cg) return c;
				foreach (object o in s_done) if (ReferenceEquals(o, c)) return c;
				s_done.Add(c);
				float g = GripFactor;
				if (g <= 1.001f) return c;
				float h0 = c.cm_height;
				c.cm_height = h0 / g;
				Entrypoint.Log("centre of gravity / " + g.ToString("0.00", CultureInfo.InvariantCulture) + " (same load transfer as stock at the higher grip): cm_height " + h0.ToString("0.###", CultureInfo.InvariantCulture) + " -> " + c.cm_height.ToString("0.###", CultureInfo.InvariantCulture));
			}
			catch (Exception ex) { Entrypoint.Log("centre of gravity not changed: " + ex.Message); }
			return c;
		}
		private static float ReadStiff()
		{
			try { string v = ReadKeyRaw("stiff"); if (v == null) return 0.5f; v = v.ToLowerInvariant(); if (v == "full") return 1f; if (v == "none") return 0f; float f; if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f) && f >= 0f && f <= 1f) return f; } catch (Exception) { }
			return 0.5f;
		}
		private static readonly string[] SmoothLabels = { "Off", "Mild", "Strong" };
		private static readonly float[] SmoothExp = { 1f, 0.75f, 0.5f };
		private static readonly string[] ShortLabels = { "Full", "Mild", "Strong", "Max" };
		// setup = own (default) | ai: the player's garage setup differs from the AI's (Auto Club log: left tires 19 psi vs 25-27, springs, trackbar, ride height);
		// "ai" gives the player the setup the AI cars get (tester)
		private static bool s_setupAi;
		// balance = -3..3 (0 default): + moves grip to the FRONT axle (cures understeer: front friction + stiffness x(1 + 0.06 n)), - to the REAR (cures oversteer)
		private static int s_bal;
		// ss_balance = -3..3, default -2 (rear +2): the same as balance but used on Daytona / Talladega in its place - the tester was tight at
		// Auto Club and loose at Talladega ("the back starts kicking out, and if i let off i lose position", 2026-12-19)
		private static int s_ssBal = -2;
		// heat = 0 auto (default) | 1 stock | 2 low (x0.75) | 3 lower (x0.5): the track physics table's per-tire heat values (Physics.heat_lf / rf / lr / rr)
		// - more grip and speed = more heat (tester 2026-12-19: right rear 300, the others high 200s at Talladega). auto = / the power grip factor
		private static int s_heat;
		private static readonly string[] HeatLabels = { "Auto (matches grip)", "Stock", "Low", "Lower", "Capped", "Capped Low" };
		private static readonly string[] HeatKeys = { "auto", "stock", "low", "lower", "cap", "caplow" };
		// Capped / Capped Low (tester 2026-12-19, Bristol on Stock: "maybe we can cap the tire heat because the right rear can get up to 280"): the tire
		// temperature itself is native and read-only, so the cap is on the track's per-tire heat values - no tire heats faster than HeatCap (1.0 = the
		// left front's usual value, 0.8); tires already below it stay stock (Bristol stock LF/RF/LR/RR 1/0.4/1.3/1.3 -> Capped 1/0.4/1/1)
		private static readonly float[] HeatCap = { 99f, 99f, 99f, 99f, 1.0f, 0.8f };
		// physics = full (default) | lite: Heat 5 drives the AI cars on its simplified "lite" model (Lite axle sets: tire friction 1.46 / 1.4 vs the
		// player's 1.2 / 1.1, plus the track's sim_lite_grip factors). lite puts the player's car on the same model through the game's own
		// PhysDLL.PlayerCarSetLitePhysics (a developer key in the editor), set every time the race-day overlay opens (tester 2026-12-19)
		private static bool s_lite, s_liteOn;
		// match = on (default) | off: the full-sim axle sets (Front / Rear) are only used by the player's car - the AI drives the Lite sets, whose
		// friction is higher (1.46 / 1.4 vs 1.2 / 1.1). on = the player's tires get the Lite friction (stiffness by the same ratio, so the car does
		// not go loose) before the grip setting: the same grip as the AI, on the full model (Lite itself was undrivable: tester's clip 2026-12-19)
		private static bool s_match = true;
		private static bool s_inSetup;
		private static MethodInfo s_getSetup;
		private static readonly float[] SsExp = { 1f, 0.75f, 0.5f, 0.25f };
		private static readonly float[] SsDown = { 1f, 1.25f, 1.5f, 2f };
		private static float SsFactor { get { return (float)Math.Pow(Factor, SsExp[s_ss]); } }
		private static int s_gripLogged;
		private static float GripFactor
		{
			get
			{
				if (s_gripCfg == "stock") return 1f;
				// impossible (tester 2026-12-19): 5x Heat 5's grip,
				// on top of Player Grip = Match AI (friction and stiffness alike, so the car does not get loose). The engine power does not change it.
				if (s_gripCfg == "impossible") return 5f;
				float f;
				if (s_gripCfg != "auto" && float.TryParse(s_gripCfg.Replace("%", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out f) && f >= 25f && f <= 1000f) return f / 100f;
				return (float)Math.Pow(Factor, 2.0 / 3.0);
			}
		}
		// less grip picked by hand (grip = 25-99, tester 2026-12-24): only the full-sim tires (yours) lose grip.
		// The AI cars keep theirs - they drive to a target speed, not to what the tires hold, and would crash - and are slowed by about what the grip
		// costs in lap time instead, grip^(1/4) (1.5: 1/3, a user on 60-70 % and 120 % power was a second faster than the AI at 105); not at Daytona / Talladega, which stay flat out. With physics = lite you share the AI's tires: all lose it.
		private static bool LessGrip { get { float f; return float.TryParse(s_gripCfg.Replace("%", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out f) && f >= 25f && f < 99.9f; } }
		private static int s_logged;
		private static bool s_active;
		// engines already scaled (by reference): a shared / cached Engine is never multiplied twice (review)
		private static readonly List<object> s_done = new List<object>();

		public static float Factor { get { return s_pct / 100f; } }

		private static string CfgPath() { return Path.Combine(Entrypoint.Dir(), "horsepower.txt"); }

		private static float ReadPct()
		{
			try
			{
				if (!File.Exists(CfgPath())) return 100f;
				foreach (string raw in File.ReadAllLines(CfgPath()))
				{
					string t = raw.Trim();
					int eq = t.IndexOf('=');
					if (t.StartsWith("#") || eq < 0 || t.Substring(0, eq).Trim() != "power") continue;
					string v = t.Substring(eq + 1).Split('#')[0].Trim().Replace("%", "").Trim();
					float f;
					if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f) && f >= 25f && f <= 500f) return f;
					Entrypoint.Log("horsepower.txt: power '" + v + "' is not 25-500, using 100");
					return 100f;
				}
			}
			catch (Exception ex) { Entrypoint.Log("horsepower.txt not read: " + ex.Message); }
			return 100f;
		}

		private static bool ReadMatch()
		{
			try { string v = ReadKeyRaw("match"); return v == null || v.ToLowerInvariant() != "off"; } catch (Exception) { return true; }
		}

		private static Axle MatchLite(Axle a, Axle lite, string what)
		{
			if (!s_match || a == null || lite == null || a.frict_k1 <= 0f || a.long_frict <= 0f) return a;
			foreach (object o in s_done) if (ReferenceEquals(o, a)) return a;
			float r = lite.frict_k1 / a.frict_k1, rl = lite.long_frict / a.long_frict;
			if (r <= 1.001f && rl <= 1.001f) return a;
			a.frict_k1 = lite.frict_k1; a.frict_k2 = lite.frict_k2; a.long_frict = lite.long_frict;
			a.stiff_c1 *= r; a.stiff_c2 *= r; a.camber_stiff *= r; a.long_stiff *= rl;
			Entrypoint.Log("player tires = AI grip (" + what + "): friction x" + r.ToString("0.00", CultureInfo.InvariantCulture) + ", long x" + rl.ToString("0.00", CultureInfo.InvariantCulture));
			return a;
		}

		private static bool ReadLite()
		{
			try { string v = ReadKeyRaw("physics"); return v != null && v.ToLowerInvariant() == "lite"; } catch (Exception) { return false; }
		}

		// applied when the race-day overlay opens and once more 2 s later (review: the overlay may open before the player car is fully set up)
		private static UnityEngine.GameObject s_liteGo;
		private static float s_liteAgain = -1f;

		private static void AfterRaceDay()
		{
			if (!s_lite && !s_liteOn) return;
			SetLite("race-day overlay");
			s_liteAgain = UnityEngine.Time.realtimeSinceStartup + 2f;
			try
			{
				if (s_liteGo == null) { s_liteGo = new UnityEngine.GameObject("H5Horsepower_Lite"); UnityEngine.Object.DontDestroyOnLoad(s_liteGo); s_liteGo.AddComponent<LitePump>(); }
			}
			catch (Exception) { }
		}

		private static void SetLite(string when)
		{
			try
			{
				PhysDLL.PlayerCarSetLitePhysics(s_lite);
				s_liteOn = s_lite;
				Entrypoint.Log("player car physics: " + (s_lite ? "LITE (the AI's model)" : "full sim") + " (" + when + ")");
			}
			catch (Exception ex) { Entrypoint.Log("lite physics switch failed: " + ex.Message); }
		}

		private class LitePump : UnityEngine.MonoBehaviour
		{
			private void Update()
			{
				if (s_liteAgain > 0f && UnityEngine.Time.realtimeSinceStartup >= s_liteAgain) { s_liteAgain = -1f; SetLite("2 s later"); }
			}
		}

		private static int ReadHeat()
		{
			try { string v = ReadKeyRaw("heat"); if (v == null) return 0; v = v.ToLowerInvariant(); for (int i = 0; i < HeatKeys.Length; i++) if (v == HeatKeys[i]) return i; } catch (Exception) { }
			return 0;
		}

		private static float HeatFactor
		{
			get
			{
				if (s_heat == 1 || s_heat >= 4) return 1f;
				if (s_heat == 2) return 0.75f;
				if (s_heat == 3) return 0.5f;
				float g = GripFactor;
				return g > 1f ? 1f / g : 1f;
			}
		}

		// the track's physics table, after Heat 5 builds it for the session (MGIProviderManager.add_track_info_objects)
		private static readonly List<object> s_heatTab = new List<object>();
		private static readonly List<float[]> s_heatStock = new List<float[]>();

		private static void AfterTrackInfo(MGIProviderManager __instance)
		{
			try
			{
				D2DConvertedDataWarehouse.Physics ph = AccessTools.Field(typeof(MGIProviderManager), "m_track_physics_table").GetValue(__instance) as D2DConvertedDataWarehouse.Physics;
				if (ph == null) { Entrypoint.Log("tire heat: no track physics table"); return; }
				// the table object may be reused between sessions: its stock values are kept the first time it is seen, every setting starts from them
				float[] st = null;
				for (int i = 0; i < s_heatTab.Count; i++) if (ReferenceEquals(s_heatTab[i], ph)) { st = s_heatStock[i]; break; }
				if (st == null) { st = new float[] { ph.heat_lf, ph.heat_rf, ph.heat_lr, ph.heat_rr }; s_heatTab.Add(ph); s_heatStock.Add(st); }
				float f = HeatFactor, cap = HeatCap[Math.Max(0, Math.Min(HeatCap.Length - 1, s_heat))];
				float[] n = new float[4];
				for (int i = 0; i < 4; i++) n[i] = Math.Min(st[i] * f, cap);
				ph.heat_lf = n[0]; ph.heat_rf = n[1]; ph.heat_lr = n[2]; ph.heat_rr = n[3];
				string sv = F(st[0]) + "/" + F(st[1]) + "/" + F(st[2]) + "/" + F(st[3]);
				string nv = F(n[0]) + "/" + F(n[1]) + "/" + F(n[2]) + "/" + F(n[3]);
				// 2026-12-19 diagnosis (tester: spins off throttle into Bristol's turns, on throttle at Auto Club, with 5x grip): the track's arcade / aid values
				Entrypoint.Log("track aid values: arcade_on_throttle " + F(ph.arcade_on_throttle) + ", arcade_off_throttle " + F(ph.arcade_off_throttle) + ", arcade_oversteer_bias " + F(ph.arcade_oversteer_bias) + ", arcade_brake_oversteer " + F(ph.arcade_brake_oversteer) + ", arcade_total_yaw_force " + F(ph.arcade_total_yaw_force) + ", arcade_grip " + F(ph.arcade_grip) + ", arcade_power " + F(ph.arcade_power) + ", intermediate_yaw_control " + F(ph.intermediate_yaw_control) + ", sim_lite_grip " + F(ph.sim_lite_grip) + ", lite_hangout_effect_enabled " + ph.lite_hangout_effect_enabled);
				Entrypoint.Log("tire heat " + HeatLabels[s_heat] + ": heat LF/RF/LR/RR " + sv + (sv == nv ? " (unchanged)" : " -> " + nv) + ", wear " + F(ph.wear_factor) + ", grip_factor " + F(ph.grip_factor));
			}
			catch (Exception ex) { Entrypoint.Log("tire heat: " + ex.Message); }
		}

		private static int ReadSsBal()
		{
			try { int i; string v = ReadKeyRaw("ss_balance"); if (v != null && int.TryParse(v, out i) && i >= -3 && i <= 3) return i; } catch (Exception) { }
			return -2;
		}

		private static int ReadBal()
		{
			try { int i; string v = ReadKeyRaw("balance"); if (v != null && int.TryParse(v, out i) && i >= -3 && i <= 3) return i; } catch (Exception) { }
			return 0;
		}

		private static bool ReadSetupAi()
		{
			try { string v = ReadKeyRaw("setup"); return v != null && v.ToLowerInvariant() == "ai"; } catch (Exception) { return false; }
		}

		private static int ReadSs()
		{
			try
			{
				string v = ReadKeyRaw("ss");
				int i;
				if (v != null && int.TryParse(v, out i) && i >= 0 && i <= 3) return i;
			}
			catch (Exception) { }
			return 2;
		}

		private static int ReadShort()
		{
			try { int i; string v = ReadKeyRaw("short"); if (v != null && int.TryParse(v, out i) && i >= 0 && i <= 3) return i; } catch (Exception) { }
			return 2;
		}

		private static int ReadSmooth()
		{
			try { string v = ReadKeyRaw("smooth"); if (v == null) return 1; v = v.ToLowerInvariant(); for (int i = 0; i < SmoothLabels.Length; i++) if (v == SmoothLabels[i].ToLowerInvariant() || v == i.ToString()) return i; } catch (Exception) { }
			return 1;
		}

		private static float ShortFactor { get { return (float)Math.Pow(Factor, SsExp[s_short]); } }

		// short track: ITrackInfo.driverRankingCategory 0 (DRC_SHORT) or 4 (dirt short), the category Heat 5 rates its drivers by
		private static bool IsShort()
		{
			try
			{
				IEventInfo ei = MGIOptionsHub.GetGlobal().GetEventInfo();
				object tr = ei == null ? null : ei.track;
				if (tr == null) return false;
				PropertyInfo pr = tr.GetType().GetProperty("driverRankingCategory");
				if (pr == null) { foreach (Type it in tr.GetType().GetInterfaces()) { pr = it.GetProperty("driverRankingCategory"); if (pr != null) break; } }
				if (pr == null) return false;
				int c = Convert.ToInt32(pr.GetValue(tr, null));
				if (s_shortLogged != c) { s_shortLogged = c; Entrypoint.Log("track ranking category " + c + (c == 0 || c == 4 ? " = short track" : "")); }
				return c == 0 || c == 4;
			}
			catch (Exception ex) { Entrypoint.Log("short track check: " + ex.Message); return false; }
		}
		private static int s_shortLogged = -1;

		// the power for this race's main engine, gearing and AI: short tracks use Short Track Power
		private static float EngFactor { get { return IsShort() ? ShortFactor : Factor; } }

		private static string ReadKeyRaw(string key)
		{
			if (!File.Exists(CfgPath())) return null;
			foreach (string raw in File.ReadAllLines(CfgPath()))
			{
				string t = raw.Trim();
				int eq = t.IndexOf('=');
				if (t.StartsWith("#") || eq < 0 || t.Substring(0, eq).Trim() != key) continue;
				return t.Substring(eq + 1).Split('#')[0].Trim();
			}
			return null;
		}

		private static bool ReadAi()
		{
			try
			{
				if (File.Exists(CfgPath()))
					foreach (string raw in File.ReadAllLines(CfgPath()))
					{
						string t = raw.Trim();
						int eq = t.IndexOf('=');
						if (t.StartsWith("#") || eq < 0 || t.Substring(0, eq).Trim() != "ai") continue;
						return t.Substring(eq + 1).Split('#')[0].Trim().ToLowerInvariant() != "off";
					}
			}
			catch (Exception) { }
			return true;
		}

		// tables already scaled and by how much: the game may hand the same table object to every race, so a repeat only applies the change
		private static readonly List<object> s_skTab = new List<object>();
		private static readonly List<float> s_skApplied = new List<float>();

		// Daytona (oval) / Talladega: the track's resource id, read like the track loader's WooPhysics.TrackId
		private static bool IsSuper()
		{
			try
			{
				IEventInfo ei = MGIOptionsHub.GetGlobal().GetEventInfo();
				object tr = ei == null ? null : ei.track;
				if (tr == null) return false;
				PropertyInfo pr = tr.GetType().GetProperty("resourceId");
				object o = pr != null ? pr.GetValue(tr, null) : tr.ToString();
				string id = (o == null ? "" : o.ToString()).ToLowerInvariant().Replace(" ", "_");
				bool sup = (id.Contains("daytona") && !id.Contains("rc") && !id.Contains("imsa") && !id.Contains("road")) || id.Contains("talladega");
				if (s_trackLogged != id) { s_trackLogged = id; Entrypoint.Log("track " + id + (sup ? " = superspeedway" : "")); }
				return sup;
			}
			catch (Exception) { return false; }
		}
		private static string s_trackLogged;

		private static void AfterSkillTable(D2DConvertedDataWarehouse.SkillTable st)
		{
			try
			{
				if (st == null) return;
				bool sup = IsSuper();
				float want = s_ai ? (float)Math.Pow(sup ? SsFactor : EngFactor, 1.0 / 3.0) : 1f, have = 1f;
				if (s_ai && !sup && LessGrip) want *= (float)Math.Pow(GripFactor, 1.0 / 4.0);
				want *= s_pace / 100f;
				int idx = -1;
				for (int i = 0; i < s_skTab.Count; i++) if (ReferenceEquals(s_skTab[i], st)) { idx = i; have = s_skApplied[i]; break; }
				if (Math.Abs(want - have) < 0.001f) return;
				float f = want / have, before = st.speed_factor;
				st.AdjustSkillFactor(f);
				st.max_adjusted_skill *= f;
				if (idx < 0) { s_skTab.Add(st); s_skApplied.Add(want); } else s_skApplied[idx] = want;
				Entrypoint.Log("AI skill table x" + f.ToString("0.00", CultureInfo.InvariantCulture) + " (total x" + want.ToString("0.00", CultureInfo.InvariantCulture) + "): speed factor " + before.ToString("0.000", CultureInfo.InvariantCulture) + " -> " + st.speed_factor.ToString("0.000", CultureInfo.InvariantCulture));
			}
			catch (Exception ex) { Entrypoint.Log("AI skill hook error: " + ex.Message); }
		}

		private static string ReadGrip()
		{
			try
			{
				if (File.Exists(CfgPath()))
					foreach (string raw in File.ReadAllLines(CfgPath()))
					{
						string t = raw.Trim();
						int eq = t.IndexOf('=');
						if (t.StartsWith("#") || eq < 0 || t.Substring(0, eq).Trim() != "grip") continue;
						return t.Substring(eq + 1).Split('#')[0].Trim().ToLowerInvariant().Replace("%", "").Trim();
					}
			}
			catch (Exception) { }
			return "auto";
		}

		private static bool ReadGear()
		{
			try
			{
				if (File.Exists(CfgPath()))
					foreach (string raw in File.ReadAllLines(CfgPath()))
					{
						string t = raw.Trim();
						int eq = t.IndexOf('=');
						if (t.StartsWith("#") || eq < 0 || t.Substring(0, eq).Trim() != "gearing") continue;
						return t.Substring(eq + 1).Split('#')[0].Trim().ToLowerInvariant() != "stock";
					}
			}
			catch (Exception) { }
			return true;
		}

		// ---- player vs AI comparison (tester 2026-12-17): the chassis / tire data above is shared by every car;
		// what can differ per car is the setup (GetSetupByCarNumber) and the upgrades (GetUpgradesByCarNumber: the player gets the career upgrades, AI the defaults)
		private static MethodInfo s_isPlayer;
		private static int s_cmpLogged, s_cmpAi;
		internal static bool IsPlayerCar(int car)
		{
			try
			{
				if (s_isPlayer == null) s_isPlayer = AccessTools.Method(typeof(CarDataProvider), "is_player_car");
				return s_isPlayer != null && (bool)s_isPlayer.Invoke(null, new object[] { car });
			}
			catch (Exception) { return false; }
		}

		private static string F(float v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

		private static void AfterUpgrades(ref CarUpgrades up, int car_number)
		{
			try
			{
				bool pl = IsPlayerCar(car_number);
				if (pl ? s_cmpLogged++ >= 2 : s_cmpAi++ >= 2) return;
				Entrypoint.Log("upgrades " + (pl ? "PLAYER" : "AI") + " car " + car_number + ": power " + F(up.power_factor) + " redline " + F(up.redline_factor) + " mass " + F(up.mass_factor) + " drag " + F(up.drag_factor)
					+ " grip front " + F(up.front_grip) + " rear " + F(up.rear_grip) + " downforce " + F(up.front_downforce) + "/" + F(up.rear_downforce) + " compliance " + F(up.front_compliance) + "/" + F(up.rear_compliance) + " brakes " + F(up.brake_force));
			}
			catch (Exception ex) { Entrypoint.Log("upgrade log error: " + ex.Message); }
		}

		private static int s_setupCmp;
		private static void LogSetup(GarageSetup g, int car)
		{
			if (s_setupCmp >= 6) return;
			bool pl = IsPlayerCar(car);
			s_setupCmp++;
			Entrypoint.Log("setup " + (pl ? "PLAYER" : "AI") + " car " + car + ": camber LF/RF/LR/RR " + F(g.wheel_lf.camber) + "/" + F(g.wheel_rf.camber) + "/" + F(g.wheel_lr.camber) + "/" + F(g.wheel_rr.camber)
				+ ", pressure " + F(g.wheel_lf.tire_pressure) + "/" + F(g.wheel_rf.tire_pressure) + "/" + F(g.wheel_lr.tire_pressure) + "/" + F(g.wheel_rr.tire_pressure)
				+ ", spring " + F(g.wheel_lf.spring) + "/" + F(g.wheel_rf.spring) + "/" + F(g.wheel_lr.spring) + "/" + F(g.wheel_rr.spring)
				+ ", spoiler " + F(g.front.spoiler) + "/" + F(g.rear.spoiler) + ", height " + F(g.front.height) + "/" + F(g.rear.height) + ", toe " + F(g.front.toe) + "/" + F(g.rear.toe)
				+ ", trackbar " + F(g.trackbar_l) + "/" + F(g.trackbar_r) + ", wedge " + F(g.wedge) + ", nose " + F(g.nose_weight) + " left " + F(g.left_weight) + ", brake bias " + F(g.brake_bias));
		}

		private static void AfterSetup(ref GarageSetup setup, int car_idx)
		{
			try
			{
				if (s_setupAi && !s_inSetup && IsPlayerCar(car_idx))
				{
					if (s_getSetup == null) s_getSetup = AccessTools.Method(typeof(CarDataProvider), "NHostData.ICarDataProvider.GetSetupByCarNumber") ?? AccessTools.Method(typeof(CarDataProvider), "GetSetupByCarNumber");
					CarDataProvider cdp = CarDataProvider.GetGlobal();
					if (s_getSetup != null && cdp != null)
					{
						s_inSetup = true;
						try
						{
							for (int c = 0; c < 6; c++)
							{
								if (c == car_idx || IsPlayerCar(c)) continue;
								object[] a = new object[] { default(GarageSetup), c };
								s_getSetup.Invoke(cdp, a);
								setup = (GarageSetup)a[0];
								Entrypoint.Log("player setup replaced by the AI's (car " + c + ")");
								break;
							}
						}
						catch (Exception ex) { Entrypoint.Log("AI setup for the player failed: " + ex.Message); }
						finally { s_inSetup = false; }
					}
				}
				if (s_active) LogSetup(setup, car_idx);
				if (s_inSetup) return;   // the AI setup being fetched for the player: the outer call scales its gearing once (was twice: 3.33 -> 2.643 -> 2.098)
				if (!s_gear || !s_active || setup.rear_end_ratio <= 0f) return;
				float old = setup.rear_end_ratio;
				setup.rear_end_ratio = old / (float)Math.Pow(IsSuper() ? SsFactor : EngFactor, 1.0 / 3.0);   // Daytona / Talladega: the plate engines get SsFactor (1.3, review)
				if (s_gearLogged++ < 3) Entrypoint.Log("gearing car " + car_idx + ": final drive " + old.ToString("0.000", CultureInfo.InvariantCulture) + " -> " + setup.rear_end_ratio.ToString("0.000", CultureInfo.InvariantCulture));
			}
			catch (Exception ex) { if (s_gearLogged++ < 3) Entrypoint.Log("gearing hook error: " + ex.Message); }
		}

		// the keys Save writes itself; other lines of the file are kept
		private static readonly string[] Saved = { "power", "big_wrecks", "gearing", "grip", "heat", "ss_balance", "match", "physics", "balance", "setup", "ss", "short", "smooth", "more_rows", "advanced", "stiff", "cg", "hold_up", "breakaway", "tire_failures", "mistakes", "aggression", "retaliation", "payback_cooldown", "rival_tags", "quick_mood", "name_tag", "position", "lap_counter", "speedometer", "ticker", "ticker_sponsor", "grille_debris", "fsr3", "frame_cap", "ai", "ai_pace" };
		// AI Pace (1.6, tester 2026-12-27): the AI drivers' target speed in percent, on top of everything else
		private const int PACE_MIN = 90, PACE_MAX = 115;
		private static int s_pace = 100;
		private static int ReadPace()
		{
			try { float f; string t = ReadKeyRaw("ai_pace"); if (t != null && float.TryParse(t.Replace("%", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out f)) return (int)Math.Round(Math.Max(PACE_MIN, Math.Min(PACE_MAX, f))); } catch (Exception) { }
			return 100;
		}
		private static void Save()
		{
			List<string> l = new List<string>();
			if (File.Exists(CfgPath()))
				foreach (string s in File.ReadAllLines(CfgPath())) { string t = s.Trim(); if (!t.Contains("=") || Array.IndexOf(Saved, t.Substring(0, t.IndexOf('=')).Trim()) < 0) l.Add(s); }
			if (l.Count == 0) l.Add("# H5 Horsepower: engine power and torque as a percentage of Heat 5's own (25-500). Also set in Options > Driving > Engine Power.");
			l.Add("ai = " + (s_ai ? "follow" : "off") + "   # follow: AI skill raised with the power so the AI cars keep up; off: AI unchanged");
			l.Add("ai_pace = " + s_pace + "   # how fast the AI cars drive, in percent (90-115), on top of the game's difficulty and the ai line");
			l.Add("advanced = " + (s_moreRows ? "on" : "off") + "   # on: Options > Driving also shows Gearing, Player Grip, Player Physics, Player Setup and AI Cars (after a game restart)");
			l.Add("hold_up = " + (s_hold ? "on" : "off") + "   # on (default): stiffer AI springs and longer bump stops for you as power and downforce go up, so the cars do not drag on the track, your tires keep their hold under the higher load at Daytona / Talladega, and AI cars that slide sideways lose the added grip instead of rolling over | off");
			l.Add("cg = " + (s_cg ? "auto" : "stock") + "   # centre of gravity: stock (default) | auto (lowered as Tire Grip goes up - made the car loose, 2026-12-19)");
			l.Add("stiff = " + (StiffExp == 1f ? "full" : StiffExp == 0f ? "none" : StiffExp == 0.5f ? "half" : StiffExp.ToString(CultureInfo.InvariantCulture)) + "   # tire stiffness with Tire Grip: full (x grip) | half (x square root of grip, default) | none | 0-1");
			l.Add("smooth = " + SmoothLabels[s_smooth].ToLowerInvariant() + "   # smooth power: off | mild | strong - less of the extra torque at low revs, same top-end power");
			l.Add("short = " + s_short + "   # short track power 0-3: Full, Mild, Strong, Max - less of the extra power on short tracks (Bristol, Martinsville ...)");
			l.Add("ss = " + s_ss + "   # superspeedway stability 0-3: less power gain on restrictor-plate engines + more downforce at Daytona / Talladega");
			l.Add("setup = " + (s_setupAi ? "ai" : "own") + "   # own: your garage setup; ai: you get the setup the AI cars use");
			l.Add("balance = " + s_bal + "   # -3..3: + more grip at the front (less understeer), - more at the rear (less oversteer)");
			l.Add("physics = " + (s_lite ? "lite" : "full") + "   # full: Heat 5's sim model for your car; lite: the simpler model the AI cars drive on");
			l.Add("match = " + (s_match ? "on" : "off") + "   # on: your tires get the AI cars' grip (the AI drives Heat 5's lite tire sets, which grip more); off: Heat 5's");
			l.Add("ss_balance = " + s_ssBal + "   # -3..3, Daytona / Talladega only (in place of balance): - more rear grip (less loose)");
			l.Add("heat = " + HeatKeys[s_heat] + "   # tire heat: auto (lower as grip goes up) | stock | low | lower | cap (no tire heats faster than 1.0) | caplow (0.8)");
			l.Add("grip = " + s_gripCfg + "   # auto: tire grip x power^(2/3) so corners keep up with the straights; stock; impossible (5x, as planted as it gets); or a percent e.g. 150. Below 100: your tires only, the AI cars slow down to match");
			l.Add("breakaway = " + BreakKeys[s_break] + "   # how suddenly your tires let go past their limit: stock (they never drop off) | snappy | very");
			l.Add("tire_failures = " + H5PitRoad.TireFailures.Keys[s_flats] + "   # tires that go flat during a race: off | rare | some | often");
			l.Add("big_wrecks = " + H5PitRoad.AiWrecks.Keys[s_wrecks] + "   # AI cars that are hit hard lose control instead of bouncing off: off | some | lot");
			l.Add("mistakes = " + H5PitRoad.AiMistakes.Keys[s_mistakes] + "   # AI cars that lose grip in a corner now and then: off | few | some | lot");
			l.Add("aggression = " + LevelKeys[s_aggression] + "   # AI cars race harder late in the race and near the front: off | low | medium | high");
			l.Add("retaliation = " + LevelKeys[s_retaliation] + "   # drivers pay back whoever was rough with them, you too: off | low | medium | high");
			l.Add("payback_cooldown = " + WaitKeys[s_payback] + "   # how long a driver waits after a payback before he tries again (needs retaliation): default (30 s, 12-20 after a miss) | 5 | 15 | 30 | 60 | 120 | 300 seconds");
			l.Add("quick_mood = " + MoodKeys[s_quickmood] + "   # what all drivers think of you at the start of a quick race (needs retaliation): fan_favorite (+100, never drops) | clean (+50) | neutral | rough (-50) | hocevar (all after you, all race long)");
			l.Add("rival_tags = " + TagKeys[s_tags] + "   # -100 rival .. +100 friend on the nameplate of the driver ahead (needs retaliation): off | tags | alerts");
			l.Add("name_tag = " + NameTagKeys[s_nametag] + "   # the tag over the car ahead of you: heat5 | classic (a balloon with the car number) | nascar15 (number and name) | heat2 (flat plate with position and name) | ignition (position, number, name, gap)");
			l.Add("position = " + PositionKeys[s_position] + "   # top right corner: heat5 (the game's counter) | nascar15 (leader, car ahead, you, car behind, with times) | ignition (the seven cars around you, with number and gap) | nascar26 (box with position and number of cars)");
			l.Add("lap_counter = " + LapKeys[s_lapcounter] + "   # top left corner: off (for the tickers with the lap; the other pages stay) | heat5 (the game's) | thunder04 (card with flag light, position and lap) | nascar08 (card with a round logo, position and lap) | nascar26 (panel with the logo of the race, lap, stage)");
			l.Add("speedometer = " + SpeedKeys[s_speedometer] + "   # bottom right corner: heat5 (the game's) | thunder04 (dial with draft meter and fuel) | nascar08 (dial with warning lights) | nascar09 (one panel with speed, gear, revs, lap and position) | heat2 (glowing dial of Heat Evolution and Heat 2) | heat3 (blue dial with the speed in a ring) | nascar21 (NASCAR 21: Ignition: bent rev band, shift lights, temperatures, tires, fuel) | nascar26 (panel with revs, gear, speed, draft sign)");
			l.Add("ticker = " + TickerKeys[s_ticker] + "   # the running order as a bar that scrolls at the top of the screen: off | fox01 | tnt01 (speeds) | nbc01 (three cars at a time) | tnt04 (gaps below) | nbc05 | tnt07 | speed08 (silver, places gained and lost) | espn08 (lap and leader above, gaps, sponsors) | tnt09 (with your own place) | espn11 | fox13 (lap and top 3 above) | tnt13 (leader above) | nbc15 (pages of five cars) | fox16 (box at the left, top 3 and pages of four cars) | fox18 (tower at the left) | fox20 (flag and race name above) | nascar25 (tower) | cw25 (25 cars at once) | fox26 (tower). Playoff drivers are marked as that network did it");
			l.Add("ticker_sponsor = " + SponsorSecs[s_sponsor] + "   # seconds until the ticker shows the next sponsor: 3 | 5 | 10 | 15 | 20 | 30 | 60 (pictures of your own: H5TrackLoader\\hud_logos)");
			l.Add("grille_debris = " + H5PitRoad.GrilleDebris.Keys[s_debris] + "   # wrappers, leaves and rubber on the nose of the cars until a pit stop, looks only: off | some | lot");
			l.Add("fsr3 = " + H5PitRoad.Fsr3.Keys[s_fsr] + "   # AMD FSR 3 upscaling: off (the game draws every pixel) | native (full size, anti-aliasing only) | quality (1.5 times smaller) | balanced (1.7) | performance (2) | ultra (3) | auto (as small as it takes for the frame cap, 60 without one)");
			l.Add("frame_cap = " + CapKeys[s_cap] + "   # most pictures a second in a race: off | display (as many as the screen shows a second) | 30 | 40 | 45 | 50 | 60 | 72 | 75 | 90 | 120 | 144 (V-Sync is off meanwhile)");
			l.Add("gearing = " + (s_gear ? "auto" : "stock") + "   # auto: longer final drive with more power, so the limiter does not eat the gain; stock: the setup's own");
			l.Add("power = " + s_pct.ToString("0.#", CultureInfo.InvariantCulture));
			File.WriteAllLines(CfgPath(), l.ToArray());
		}

		private static int Index()
		{
			int best = 0;
			for (int i = 1; i < Pct.Length; i++) if (Math.Abs(Pct[i] - s_pct) < Math.Abs(Pct[best] - s_pct)) best = i;
			return best;
		}

		public static void Install(Harmony h)
		{
			s_pct = ReadPct();
			s_gear = ReadGear();
			s_ai = ReadAi(); s_pace = ReadPace();
			s_ss = ReadSs();
			s_short = ReadShort();
			s_smooth = ReadSmooth();
			StiffExp = ReadStiff();
			try { string hu = ReadKeyRaw("hold_up"); s_hold = hu == null || hu.ToLowerInvariant() != "off"; } catch (Exception) { s_hold = true; }
			try { string cg = ReadKeyRaw("cg"); s_cg = cg != null && cg.ToLowerInvariant() == "auto"; } catch (Exception) { s_cg = false; }
			try { string mr = ReadKeyRaw("advanced") ?? ReadKeyRaw("more_rows"); s_moreRows = mr != null && (mr.ToLowerInvariant() == "on" || mr.ToLowerInvariant() == "yes" || mr == "1"); } catch (Exception) { s_moreRows = false; }
			s_setupAi = ReadSetupAi();
			s_break = ReadPick("breakaway", BreakKeys);
			s_flats = ReadPick("tire_failures", H5PitRoad.TireFailures.Keys);      // off until it is picked, like the other new settings
			s_wrecks = ReadPick("big_wrecks", H5PitRoad.AiWrecks.Keys);
			s_mistakes = ReadPick("mistakes", H5PitRoad.AiMistakes.Keys);
			// not in the file yet (up to 1.5-test31 AI Mistakes did all three): as strong as AI Mistakes is set
			s_aggression = ReadKeyRaw("aggression") == null ? s_mistakes : ReadPick("aggression", LevelKeys);
			s_retaliation = ReadKeyRaw("retaliation") == null ? s_mistakes : ReadPick("retaliation", LevelKeys);
			s_payback = ReadPick("payback_cooldown", WaitKeys);
			s_nametag = Math.Max(0, Array.IndexOf(NameTagKeys, ReadKeyRaw("name_tag")));
			s_position = ReadPick("position", PositionKeys);
			s_lapcounter = ReadPick("lap_counter", LapKeys); s_speedometer = ReadPick("speedometer", SpeedKeys); s_ticker = ReadPick("ticker", TickerKeys); s_sponsor = Array.IndexOf(SponsorSecs, (ReadKeyRaw("ticker_sponsor") ?? "").Trim()); if (s_sponsor < 0) s_sponsor = 2;
			s_quickmood = ReadKeyRaw("quick_mood") == null || Array.IndexOf(MoodKeys, ReadKeyRaw("quick_mood").ToLowerInvariant()) < 0 ? 2 : ReadPick("quick_mood", MoodKeys);
			s_tags = ReadKeyRaw("rival_tags") == null ? 2 : ReadPick("rival_tags", TagKeys);
			Entrypoint.Log("tire failures " + H5PitRoad.TireFailures.Labels[s_flats] + "; big wrecks " + H5PitRoad.AiWrecks.Labels[s_wrecks] + "; AI drivers: mistakes " + H5PitRoad.AiMistakes.Labels[s_mistakes] + ", aggression " + LevelLabels[s_aggression] + ", retaliation " + LevelLabels[s_retaliation] + ", payback cooldown " + WaitLabels[s_payback] + ", rival tags " + TagLabels[s_tags]);
			s_debris = ReadPick("grille_debris", H5PitRoad.GrilleDebris.Keys); s_fsr = ReadPick("fsr3", H5PitRoad.Fsr3.Keys); s_cap = ReadPick("frame_cap", CapKeys);
			s_bal = ReadBal();
			s_ssBal = ReadSsBal();
			s_heat = ReadHeat();
			s_lite = ReadLite();
			s_match = ReadMatch();
			s_gripCfg = ReadGrip();
			Entrypoint.Log("engine power: " + s_pct.ToString("0.#", CultureInfo.InvariantCulture) + "%, gearing " + (s_gear ? "auto" : "stock") + ", AI " + (s_ai ? "follow" : "off") + ", AI pace " + s_pace + "%, grip " + s_gripCfg + ", smooth power " + SmoothLabels[s_smooth] + ", stiffness exp " + StiffExp.ToString(CultureInfo.InvariantCulture) + ", short track power " + ShortLabels[s_short] + ", superspeedway stability " + s_ss + ", balance " + s_bal + ", superspeedway balance " + s_ssBal + ", setup " + (s_setupAi ? "ai" : "own") + ", physics " + (s_lite ? "lite" : "full"));
			MethodInfo ov = AccessTools.Method(AccessTools.TypeByName("RaceDayOverlay"), "on_activate");
			if (ov != null) h.Patch(ov, null, new HarmonyMethod(typeof(Horsepower), "AfterRaceDay")); else Entrypoint.Log("RaceDayOverlay.on_activate not found - no lite physics switch");
			MethodInfo gu = AccessTools.Method(typeof(CarDataProvider), "NHostData.ICarDataProvider.GetUpgradesByCarNumber") ?? AccessTools.Method(typeof(CarDataProvider), "GetUpgradesByCarNumber");
			if (gu != null) h.Patch(gu, null, new HarmonyMethod(typeof(Horsepower), "AfterUpgrades")); else Entrypoint.Log("GetUpgradesByCarNumber not found - no upgrade comparison");
			MethodInfo ati = AccessTools.Method(typeof(MGIProviderManager), "add_track_info_objects");
			if (ati != null) h.Patch(ati, null, new HarmonyMethod(typeof(Horsepower), "AfterTrackInfo")); else Entrypoint.Log("add_track_info_objects not found - no tire heat setting");
			MethodInfo ast = AccessTools.Method(typeof(MGIGhostDataProvider), "AdjustSkillTable");
			if (ast != null) { h.Patch(ast, null, new HarmonyMethod(typeof(Horsepower), "AfterSkillTable")); Entrypoint.Log("AI skill table hook installed"); }
			else Entrypoint.Log("AdjustSkillTable not found - the AI is not sped up");
			MethodInfo gs = AccessTools.Method(typeof(CarDataProvider), "NHostData.ICarDataProvider.GetSetupByCarNumber") ?? AccessTools.Method(typeof(CarDataProvider), "GetSetupByCarNumber");
			if (gs != null) h.Patch(gs, null, new HarmonyMethod(typeof(Horsepower), "AfterSetup")); else Entrypoint.Log("setup hook not found - no gearing change");
			MethodInfo m = AccessTools.Method(AccessTools.TypeByName("DLLGameDataHelper"), "GetDefaultChassisData");
			if (m == null) { Entrypoint.Log("DLLGameDataHelper.GetDefaultChassisData not found - no effect"); return; }
			// last postfix: wraps whatever a series loader already put there
			HarmonyMethod post = new HarmonyMethod(typeof(Horsepower), "AfterChassis");
			post.priority = Priority.Last;
			h.Patch(m, null, post);
			try { HelpTexts.Install(h); } catch (Exception ex) { Entrypoint.Log("about texts not hooked: " + ex.Message); }
			Func<int> get = () => Index();
			Action<int> set = v =>
			{
				s_pct = Pct[Math.Max(0, Math.Min(Pct.Length - 1, v))];
				try { Save(); } catch (Exception ex) { Entrypoint.Log("not saved: " + ex.Message); }
				Entrypoint.Log("engine power set to " + s_pct.ToString("0.#", CultureInfo.InvariantCulture) + "%");
			};
			string[] gl = { "Auto (matches power)", "50%", "60%", "70%", "80%", "90%", "Stock", "110%", "125%", "150%", "200%", "250%", "300%", "Impossible" };
			string[] gv = { "auto", "50", "60", "70", "80", "90", "stock", "110", "125", "150", "200", "250", "300", "impossible" };
			// 2026-12-19 tester - Gearing, Player Grip, Player Physics, Player Setup and AI Cars
			// are no longer rows (their tested defaults: auto, match AI, full, own, follow); they still work from horsepower.txt
			try
			{
				if (!DrivingRow.Install(h, "   Engine Power", "Engine Power", Labels, get, set)) { Entrypoint.Log("no in-game row - edit horsepower.txt instead"); return; }
				DrivingRow.Needs("Smooth Power", () => s_pct > 100.01f);      // only shape the extra power
				DrivingRow.Needs("Short Track Power", () => Math.Abs(s_pct - 100f) > 0.01f);
				DrivingRow.Needs("Gearing", () => Math.Abs(s_pct - 100f) > 0.01f);
				DrivingRow.Needs("AI Cars", () => Math.Abs(s_pct - 100f) > 0.01f || LessGrip);
				DrivingRow.Needs("Tire Breakaway", () => !s_lite);            // both work on the full model's tires
				DrivingRow.Needs("Player Grip", () => !s_lite);
				DrivingRow.Needs("Payback Cooldown", () => s_retaliation > 0);
				DrivingRow.Needs("Name Tag", () => DrivingRow.Hats);          // Rival Tags stays: its cards and list are shown without the nameplate
				DrivingRow.Needs("Rival Tags", () => s_retaliation > 0);
				DrivingRow.Needs("Quick Race Mood", () => s_retaliation > 0);
				DrivingRow.Install(h, "   Tire Grip", "Tire Grip", gl,
					() => { int i = Array.IndexOf(gv, s_gripCfg); return i < 0 ? 0 : i; },
					v => { s_gripCfg = gv[Math.Max(0, Math.Min(gv.Length - 1, v))]; try { Save(); } catch (Exception) { } Entrypoint.Log("tire grip set to " + s_gripCfg); });
				DrivingRow.Install(h, "   Tire Breakaway", "Tire Breakaway", BreakLabels,
					() => s_break,
					v => { s_break = Math.Max(0, Math.Min(BreakLabels.Length - 1, v)); try { Save(); } catch (Exception) { } Entrypoint.Log("tire breakaway set to " + BreakLabels[s_break]); });
				DrivingRow.Install(h, "   Big Wrecks", "Big Wrecks", H5PitRoad.AiWrecks.Labels,
					() => s_wrecks,
					v => { s_wrecks = Math.Max(0, Math.Min(2, v)); try { Save(); } catch (Exception) { } Entrypoint.Log("big wrecks set to " + H5PitRoad.AiWrecks.Labels[s_wrecks]); });
				DrivingRow.Install(h, "   Tire Failures", "Tire Failures", H5PitRoad.TireFailures.Labels,
					() => s_flats,
					v => { s_flats = Math.Max(0, Math.Min(3, v)); try { Save(); } catch (Exception) { } Entrypoint.Log("tire failures set to " + H5PitRoad.TireFailures.Labels[s_flats]); });
				string[] paces = new string[PACE_MAX - PACE_MIN + 1];
				for (int i = 0; i < paces.Length; i++) paces[i] = (PACE_MIN + i) + "%";
				DrivingRow.Install(h, "   AI Pace", "AI Pace", paces,
					() => s_pace - PACE_MIN,
					v => { s_pace = Math.Max(PACE_MIN, Math.Min(PACE_MAX, PACE_MIN + v)); try { Save(); } catch (Exception) { } Entrypoint.Log("AI pace set to " + s_pace + "%"); });
				DrivingRow.Install(h, "   AI Mistakes", "AI Mistakes", H5PitRoad.AiMistakes.Labels,
					() => s_mistakes,
					v => { s_mistakes = Math.Max(0, Math.Min(H5PitRoad.AiMistakes.Labels.Length - 1, v)); try { Save(); } catch (Exception) { } Entrypoint.Log("AI mistakes set to " + H5PitRoad.AiMistakes.Labels[s_mistakes]); });
				DrivingRow.Install(h, "   AI Aggression", "AI Aggression", LevelLabels,
					() => s_aggression,
					v => { s_aggression = Math.Max(0, Math.Min(3, v)); try { Save(); } catch (Exception) { } Entrypoint.Log("AI aggression set to " + LevelLabels[s_aggression]); });
				DrivingRow.Install(h, "   AI Retaliation", "AI Retaliation", LevelLabels,
					() => s_retaliation,
					v => { s_retaliation = Math.Max(0, Math.Min(3, v)); try { Save(); } catch (Exception) { } Entrypoint.Log("AI retaliation set to " + LevelLabels[s_retaliation]); });
				DrivingRow.Install(h, "   Payback Cooldown", "Payback Cooldown", WaitLabels,
					() => s_payback,
					v => { s_payback = Math.Max(0, Math.Min(WaitKeys.Length - 1, v)); try { Save(); } catch (Exception) { } Entrypoint.Log("payback cooldown set to " + WaitLabels[s_payback]); });
				DrivingRow.Install(h, "   Rival Tags", "Rival Tags", TagLabels,
					() => s_tags,
					v => { s_tags = Math.Max(0, Math.Min(2, v)); try { Save(); } catch (Exception) { } Entrypoint.Log("rival tags set to " + TagLabels[s_tags]); });
				DrivingRow.Install(h, "   Name Tag", "Name Tag", InOrder(NameTagLabels, NameTagOrder),
					() => Array.IndexOf(NameTagOrder, s_nametag),
					v => { s_nametag = NameTagOrder[Math.Max(0, Math.Min(NameTagOrder.Length - 1, v))]; try { Save(); } catch (Exception) { } Entrypoint.Log("name tag set to " + NameTagLabels[s_nametag]); });
				DrivingRow.Install(h, "   Position Counter", "Position Counter", InOrder(PositionLabels, PositionOrder),
					() => Array.IndexOf(PositionOrder, s_position),
					v => { s_position = PositionOrder[Math.Max(0, Math.Min(PositionOrder.Length - 1, v))]; try { Save(); } catch (Exception) { } Entrypoint.Log("position counter set to " + PositionLabels[s_position]); });
				DrivingRow.Install(h, "   Lap Counter", "Lap Counter", InOrder(LapLabels, LapOrder),
					() => Array.IndexOf(LapOrder, s_lapcounter),
					v => { s_lapcounter = LapOrder[Math.Max(0, Math.Min(LapOrder.Length - 1, v))]; try { Save(); } catch (Exception) { } Entrypoint.Log("lap counter set to " + LapLabels[s_lapcounter]); });
				DrivingRow.Install(h, "   Speedometer", "Speedometer", InOrder(SpeedLabels, SpeedOrder),
					() => Array.IndexOf(SpeedOrder, s_speedometer),
					v => { s_speedometer = SpeedOrder[Math.Max(0, Math.Min(SpeedOrder.Length - 1, v))]; try { Save(); } catch (Exception) { } Entrypoint.Log("speedometer set to " + SpeedLabels[s_speedometer]); });
				DrivingRow.Install(h, "   Ticker", "Ticker", InOrder(TickerLabels, TickerOrder),
					() => Array.IndexOf(TickerOrder, s_ticker),
					v => { s_ticker = TickerOrder[Math.Max(0, Math.Min(TickerOrder.Length - 1, v))]; try { Save(); } catch (Exception) { } Entrypoint.Log("ticker set to " + TickerLabels[s_ticker]); });
				DrivingRow.Install(h, "   Ticker Sponsor Speed", "Ticker Sponsor Speed", SponsorLabels,
					() => s_sponsor,
					v => { s_sponsor = Math.Max(0, Math.Min(SponsorSecs.Length - 1, v)); try { Save(); } catch (Exception) { } Entrypoint.Log("ticker sponsor speed set to " + SponsorLabels[s_sponsor]); });
				DrivingRow.Needs("Ticker Sponsor Speed", () => Array.IndexOf(NoSponsor, s_ticker) < 0);
				DrivingRow.Install(h, "   Quick Race Mood", "Quick Race Mood", MoodLabels,
					() => s_quickmood,
					v => { s_quickmood = Math.Max(0, Math.Min(MoodKeys.Length - 1, v)); try { Save(); } catch (Exception) { } Entrypoint.Log("quick race mood set to " + MoodLabels[s_quickmood]); });
				DrivingRow.Install(h, "   Grille Debris", "Grille Debris", H5PitRoad.GrilleDebris.Labels,
					() => s_debris,
					v => { s_debris = Math.Max(0, Math.Min(H5PitRoad.GrilleDebris.Labels.Length - 1, v)); try { Save(); } catch (Exception) { } Entrypoint.Log("grille debris set to " + H5PitRoad.GrilleDebris.Labels[s_debris]); });
				DrivingRow.Install(h, "   FSR 3", "FSR 3", H5PitRoad.Fsr3.Labels,
					() => s_fsr,
					v => { s_fsr = Math.Max(0, Math.Min(H5PitRoad.Fsr3.Labels.Length - 1, v)); try { Save(); } catch (Exception) { } Entrypoint.Log("FSR 3 set to " + H5PitRoad.Fsr3.Labels[s_fsr]); });
				DrivingRow.Install(h, "   Frame Cap", "Frame Cap", CapLabels,
					() => s_cap,
					v => { s_cap = Math.Max(0, Math.Min(CapKeys.Length - 1, v)); try { Save(); } catch (Exception) { } Entrypoint.Log("frame cap set to " + CapLabels[s_cap]); });
				DrivingRow.Install(h, "   Smooth Power", "Smooth Power", SmoothLabels,
					() => s_smooth,
					v => { s_smooth = Math.Max(0, Math.Min(SmoothLabels.Length - 1, v)); try { Save(); } catch (Exception) { } Entrypoint.Log("smooth power set to " + SmoothLabels[s_smooth]); });
				DrivingRow.Install(h, "   Short Track Power", "Short Track Power", ShortLabels,
					() => s_short,
					v => { s_short = Math.Max(0, Math.Min(3, v)); try { Save(); } catch (Exception) { } Entrypoint.Log("short track power set to " + ShortLabels[s_short]); });
				DrivingRow.Install(h, "   Superspeedway Stability", "Superspeedway Stability", new string[] { "Off", "Mild", "Strong", "Max" },
					() => s_ss,
					v => { s_ss = Math.Max(0, Math.Min(3, v)); try { Save(); } catch (Exception) { } Entrypoint.Log("superspeedway stability set to " + s_ss); });
				DrivingRow.Install(h, "   Handling Balance", "Handling Balance", new string[] { "Rear +3", "Rear +2", "Rear +1", "Neutral", "Front +1", "Front +2", "Front +3" },
					() => s_bal + 3,
					v => { s_bal = Math.Max(-3, Math.Min(3, v - 3)); try { Save(); } catch (Exception) { } Entrypoint.Log("handling balance set to " + s_bal); });
				DrivingRow.Install(h, "   Superspeedway Balance", "Superspeedway Balance", new string[] { "Rear +3", "Rear +2", "Rear +1", "Neutral", "Front +1", "Front +2", "Front +3" },
					() => s_ssBal + 3,
					v => { s_ssBal = Math.Max(-3, Math.Min(3, v - 3)); try { Save(); } catch (Exception) { } Entrypoint.Log("superspeedway balance set to " + s_ssBal); });
				DrivingRow.Install(h, "   Tire Heat", "Tire Heat", HeatLabels,
					() => s_heat,
					v => { s_heat = Math.Max(0, Math.Min(HeatLabels.Length - 1, v)); try { Save(); } catch (Exception) { } Entrypoint.Log("tire heat set to " + HeatLabels[s_heat]); });
				// advanced = on in horsepower.txt (was more_rows; still read) brings the five hidden rows back (tester 2026-12-19)
				if (!s_moreRows) { Entrypoint.Log("5 advanced rows hidden (advanced = on in horsepower.txt shows them)"); return; }
				string[] yn = { "Auto", "Stock" }, ai = { "Follow power", "Off" };
				DrivingRow.Install(h, "   Gearing", "Gearing", yn,
					() => s_gear ? 0 : 1,
					v => { s_gear = v == 0; try { Save(); } catch (Exception) { } Entrypoint.Log("gearing set to " + (s_gear ? "auto" : "stock")); });
				DrivingRow.Install(h, "   Player Grip", "Player Grip", new string[] { "Match AI", "Stock" },
					() => s_match ? 0 : 1,
					v => { s_match = v == 0; try { Save(); } catch (Exception) { } Entrypoint.Log("player grip set to " + (s_match ? "match AI" : "stock")); });
				DrivingRow.Install(h, "   Player Physics", "Player Physics", new string[] { "Full Sim", "Lite (same as AI)" },
					() => s_lite ? 1 : 0,
					v => { s_lite = v == 1; try { Save(); } catch (Exception) { } Entrypoint.Log("player physics set to " + (s_lite ? "lite" : "full") + " (from the next session)"); });
				DrivingRow.Install(h, "   Player Setup", "Player Setup", new string[] { "My Own", "Same as AI" },
					() => s_setupAi ? 1 : 0,
					v => { s_setupAi = v == 1; try { Save(); } catch (Exception) { } Entrypoint.Log("player setup set to " + (s_setupAi ? "AI" : "own")); });
				DrivingRow.Install(h, "   AI Cars", "AI Cars", ai,
					() => s_ai ? 0 : 1,
					v => { s_ai = v == 0; try { Save(); } catch (Exception) { } Entrypoint.Log("AI cars set to " + (s_ai ? "follow" : "off")); });
				Entrypoint.Log("5 advanced rows shown (advanced = on)");
			}
			catch (Exception ex) { Entrypoint.Log("driving options not hooked: " + ex.Message); }
		}

		private static void AfterChassis(ref ICarPhysicsData __result)
		{
			try
			{
				s_active = Math.Abs(s_pct - 100f) >= 0.01f;
				s_active = s_active || Math.Abs(GripFactor - 1f) > 0.001f || s_bal != 0 || s_ssBal != 0 || s_match || s_break != 0 || (IsSuper() && H5DraftEffect.Feature.Times > 1f);
				if (!s_active) PushGrip = LoadCap = 1f;      // nobody calls Load then
				if (__result == null || __result is Wrap || !s_active) return;
				s_logged = 0; s_gearLogged = 0; s_cmpLogged = 0; s_cmpAi = 0; s_setupCmp = 0; s_gripLogged = 0; s_breakLogged = 0;
				s_done.Clear(); s_held.Clear(); s_loaded.Clear(); s_holdLogged = 0;
				string inner = __result.GetType().Name;
				float ef = EngFactor;
				__result = new Wrap(__result, ef);
				Entrypoint.Log("engine power x" + ef.ToString("0.00", CultureInfo.InvariantCulture) + (Math.Abs(ef - Factor) > 0.001f ? " (short track power " + ShortLabels[s_short] + ")" : "") + " on " + inner);
			}
			catch (Exception ex) { Entrypoint.Log("chassis hook failed, Heat 5's engines: " + ex.Message); }
		}

		private static Engine Scale(Engine e, float f, string what)
		{
			if (e == null) return e;
			foreach (object o in s_done) if (ReferenceEquals(o, e)) return e;
			s_done.Add(e);
			float p0 = e.power_max;
			float t0 = e.torque_max, tf = f > 1f ? (float)Math.Pow(f, SmoothExp[s_smooth]) : f;
			e.power_max *= f;
			e.torque_max *= tf;
			if (s_logged++ < 6) Entrypoint.Log(what + ": power_max " + p0.ToString("0") + " @" + e.power_rpm.ToString("0") + " -> " + e.power_max.ToString("0") + ", torque_max " + t0.ToString("0") + " @" + e.torque_rpm.ToString("0") + " -> " + e.torque_max.ToString("0") + " (x" + tf.ToString("0.00", CultureInfo.InvariantCulture) + ", smooth power " + SmoothLabels[s_smooth] + "), redline " + e.redline.ToString("0"));
			return e;
		}

		// Tire Breakaway (2026-12-24, a user wants the car "snappy"): the full model's side force is sin(C atan(B x)) with Heat 5's C = 1, B = 1: it levels off and never
		// drops, so nothing snaps. C over 1 gives a peak with less grip behind it; B = 1 / C keeps the feel below the limit. Only the full-sim tires (yours) use it:
		// the AI's simple model cuts off at the limit. (Axle.grip_fade is NOT this: the engine applies it to the wheel's tilt.)
		private static readonly string[] BreakLabels = { "Stock", "Snappy", "Very Snappy" }, BreakKeys = { "stock", "snappy", "very" };
		private static readonly float[] BreakC = { 1f, 1.5f, 1.75f };
		private static int s_break, s_breakLogged;
		// Tire Failures (PitRoad\TireFailures.cs)
		private static int s_flats;
		internal static int TireFailures { get { return s_flats; } }
		// AI Mistakes (PitRoad\AiMistakes.cs)
		private static int s_wrecks;
		internal static int BigWrecks { get { return s_wrecks; } }
		private static int s_mistakes;
		internal static int Mistakes { get { return s_mistakes; } }
		// AI Aggression (PitRoad\AiRacing.cs), AI Retaliation (PitRoad\AiAnger.cs), Rival Tags (PitRoad\RivalTags.cs)
		private static readonly string[] LevelLabels = { "Off", "Low", "Medium", "High" }, LevelKeys = { "off", "low", "medium", "high" }, TagLabels = { "Off", "Tags Only", "Tags + Alerts" }, TagKeys = { "off", "tags", "alerts" };
		private static int s_aggression, s_retaliation, s_tags;
		internal static int Aggression { get { return s_aggression; } }
		internal static int Retaliation { get { return s_retaliation; } }
		internal static int Tags { get { return s_tags; } }
		// Payback Cooldown (PitRoad\AiAnger.cs)
		private static readonly string[] WaitKeys = { "default", "5", "15", "30", "60", "120", "300" }, WaitLabels = { "Default", "5 Seconds", "15 Seconds", "30 Seconds", "1 Minute", "2 Minutes", "5 Minutes" };
		private static readonly float[] WaitFor = { 0f, 5f, 15f, 30f, 60f, 120f, 300f };
		private static int s_payback;
		internal static float PaybackWait { get { return WaitFor[s_payback]; } }      // s, 0 = Default
		// Quick Race Mood (PitRoad\AiAnger.cs)
		private static readonly string[] MoodKeys = { "fan_favorite", "clean", "neutral", "rough", "hocevar" }, MoodLabels = { "Fan Favorite", "Clean Driver", "Neutral", "Rough Driver", "Hocevar" };
		private static int s_quickmood = 2;
		internal static int QuickMood { get { return s_quickmood; } }
		internal static string QuickMoodLabel { get { return MoodLabels[s_quickmood]; } }
		// Name Tag (PitRoad\ClassicTag.cs, CardTag.cs)
		private static readonly string[] NameTagKeys = { "heat5", "classic", "ignition", "nascar15", "heat2" }, NameTagLabels = { "Heat 5", "Classic", "Ignition", "NASCAR '15", "Heat 2" };
		private static int s_nametag;
		internal static int NameTag { get { return s_nametag; } }
		internal static bool ClassicTag { get { return s_nametag == 1; } }
		// Position Counter (PitRoad\PositionBox.cs, RunningOrder.cs)
		private static readonly string[] PositionKeys = { "heat5", "nascar26", "nascar15", "ignition" }, PositionLabels = { "Heat 5", "NASCAR 26", "NASCAR '15", "Ignition" };
		private static int s_position;
		internal static int Position { get { return s_position; } }
		// Lap Counter (PitRoad\LapPanel.cs)
		private static readonly string[] LapKeys = { "heat5", "nascar26", "nascar08", "thunder04", "off" }, LapLabels = { "Heat 5", "NASCAR 26", "NASCAR 08", "Thunder 2004", "Off" };
		private static int s_lapcounter;
		internal static int LapCounter { get { return s_lapcounter < 2 ? s_lapcounter : s_lapcounter + 1; } }      // the styles have the numbers of Speedometer: 1 NASCAR 26, 3 NASCAR 08, 4 Thunder 2004, 5 off (NASCAR 09 has the lap in its speed panel)
		// Speedometer (PitRoad\HudNine.cs)
		private static readonly string[] SpeedKeys = { "heat5", "nascar26", "nascar09", "nascar08", "thunder04", "heat2", "heat3", "nascar21" }, SpeedLabels = { "Heat 5", "NASCAR 26", "NASCAR 09", "NASCAR 08", "Thunder 2004", "Heat 2", "Heat 3", "NASCAR 21" };
		private static readonly string[] TickerKeys = { "off", "fox13", "fox20", "espn08", "speed08", "tnt01", "tnt04", "tnt07", "tnt09", "tnt13", "fox16", "nbc15", "fox01", "nbc01", "nbc05", "espn11", "fox18", "nascar25", "cw25", "fox26" }; internal static readonly string[] TickerLabels = { "Off", "FOX 2013", "FOX 2020", "ESPN 2008", "SPEED 2008", "TNT 2001", "TNT 2004", "TNT 2007", "TNT 2009", "TNT 2013", "FOX 2016", "NBC 2015", "FOX 2001", "NBC 2001", "NBC 2005", "ESPN 2011", "FOX 2018", "NASCAR 2025", "The CW 2025", "FOX 2026" };
		private static int s_ticker;
		// 2026-12-30 tester
		private static readonly string[] SponsorSecs = { "3", "5", "10", "15", "20", "30", "60" }, SponsorLabels = { "3 Seconds", "5 Seconds", "10 Seconds", "15 Seconds", "20 Seconds", "30 Seconds", "60 Seconds" };
		private static readonly int[] NoSponsor = { 0, 1, 10, 12, 17, 18 };      // off, FOX 2013, FOX 2016, FOX 2001, NASCAR 2025, The CW 2025
		private static int s_sponsor = 2; internal static float SponsorTime { get { return float.Parse(SponsorSecs[s_sponsor], CultureInfo.InvariantCulture); } }
		internal static int Ticker { get { return s_ticker; } }
		private static int s_speedometer;
		internal static int Speedometer { get { return s_speedometer; } }
		// Grille Debris (PitRoad\GrilleDebris.cs)
		private static int s_debris;
		private static readonly string[] CapKeys = { "off", "display", "30", "40", "45", "50", "60", "72", "75", "90", "120", "144" }, CapLabels = { "Off", "Match Display", "30 FPS", "40 FPS", "45 FPS", "50 FPS", "60 FPS", "72 FPS", "75 FPS", "90 FPS", "120 FPS", "144 FPS" };
		private static int s_cap; internal static bool MatchDisplay { get { return s_cap == 1; } }
		internal static int FrameCap { get { return s_cap == 0 ? 0 : MatchDisplay ? H5PitRoad.DisplayRate.Now : int.Parse(CapKeys[s_cap], CultureInfo.InvariantCulture); } }
		private static int s_fsr; internal static int Fsr { get { return s_fsr; } }      // PitRoad\Fsr3.cs
		internal static int Debris { get { return s_debris; } }
		// the menu shows the looks by year, the game's own first; the numbers are the styles in PitRoad\ and stay as they are
		private static readonly int[] NameTagOrder = { 0, 1, 3, 4, 2 }, PositionOrder = { 0, 2, 3, 1 }, LapOrder = { 4, 0, 3, 2, 1 }, SpeedOrder = { 0, 4, 3, 2, 5, 6, 7, 1 }, TickerOrder = { 0, 12, 5, 13, 6, 14, 7, 4, 3, 8, 15, 1, 9, 11, 10, 16, 2, 17, 18, 19 };
		private static string[] InOrder(string[] labels, int[] order) { return Array.ConvertAll(order, i => labels[i]); }
		private static int ReadPick(string key, string[] keys) { try { string v = ReadKeyRaw(key); return v == null ? 0 : Math.Max(0, Array.IndexOf(keys, v.ToLowerInvariant())); } catch (Exception) { return 0; } }

		// ---- hold the cars up (2026-12-28, a mod tester). More speed in the banking and
		// the downforce of Superspeedway Stability press the car down harder, on Heat 5's own springs: the body has 5 inches to the track (ride) and touches it. Sparks = the body on the track.
		// NEED = pounds more on an outside wheel: 0.4 of what comes on top of a corner like Talladega's (about 5200 lb from the banking, 911 lb of downforce at 200 mph); speed^2 goes with power^(2/3).
		// The full model (yours) has bump stops: they reach higher, so the garage springs and the car's balance stay as they are until it is well down. The AI's simple model (the Lite axles, which only
		// AI cars get) has none: its springs get stiffer. The ride height at rest does not change: the engine sets the springs' preload for it (0x180048dd0).
		private const float BANK = 5200f, AERO = 911f;
		private static bool s_hold = true; private static int s_holdLogged; private static readonly List<object> s_held = new List<object>();
		internal static float Need(float power, float down) { float v2 = (float)Math.Pow(Math.Max(0.25f, power), 2.0 / 3.0); return Math.Max(0f, 0.4f * (BANK * (v2 - 1f) + AERO * (v2 * down - 1f))); }
		internal static void Stops(float need, float rate, float height, float ride, out float r, out float h)
		{
			// long and soft before short and hard: 2000 lb/in over 3 inches carried the car at 336 mph but made it bounce (test9). 1300 over 4 carries the same (tools/re/spin_model/bounce.py)
			float most = Math.Max(height, Math.Min(4f, 0.8f * ride)); r = rate; h = Math.Min(most, height + need / Math.Max(100f, rate));
			if (h >= most) r = Math.Min(1300f, Math.Max(rate, 0.8f * need / Math.Max(1f, most)));
		}
		// Stiffer springs and bump stops on Heat 5's own dampers make the car bounce, about 5 times a second at the 2400 lb/in of test9, and the tires lose and find the road each time: "insane wiggle in the turns" (2026-12-30).
		// A corner of the car = 950 lb, k = springs and stops together in lb/in. The engine's damper (0x1800275d0, 0x180026ea0) pushes back with 0.8 x its number per foot a second. A third of what stops a bounce at once: Heat 5
		// has about that, and more hands every bump of the road on to the tires. The garage's slider still goes from soft to hard around it. was = the spring rate Heat 5 made the dampers for: nothing changes when k is not above it
		internal static float Damper(float k) { return 0.35f * 2f * (float)Math.Sqrt(Math.Min(2600f, k) * 950f / 386f) * 12f / 0.8f; }
		private static string Damp(Axle a, float was, float k)
		{
			float w = Math.Max(0f, Math.Min(1f, k / was - 1f)), t = Damper(k); if (w < 0.02f) return "";
			a.bump = Damp(a.bump, t, w); a.rebound = Damp(a.rebound, t, w); return ", dampers " + F(a.bump.x) + "-" + F(a.bump.y);
		}
		private static MGIGeom.Point2D Damp(MGIGeom.Point2D p, float t, float w) { return new MGIGeom.Point2D(p.x + Math.Max(0f, 0.7f * t - p.x) * w, p.y + Math.Max(0f, 1.2f * t - p.y) * w); }
		private static Axle Hold(Axle a, string what)
		{
			if (a == null || !s_hold || a.ride.x < 3f || a.ride.x > 8f) return a;      // the dirt cars stand 12 inches up
			foreach (object o in s_held) if (ReferenceEquals(o, a)) return a;
			s_held.Add(a);
			bool sup = IsSuper(); float need = sup ? 0.4f * AERO * Math.Max(0f, (float)Math.Pow(Math.Max(1f, SsNeed), 2.0 / 3.0) * (s_ss == 0 ? 1f : 1.064f * SsDown[s_ss]) - 1f) : Need(EngFactor, 1f);      // Daytona / Talladega: only the downforce, the corner itself is PitRoad/CornerCarry.cs
			if (need < 20f) return a;
			string was;
			if (what.StartsWith("Lite", StringComparison.Ordinal))
			{
				float k = Math.Min(2f, 1f + need / 2000f), top = a.rate.y;
				 was = "springs " + F(a.rate.x) + "-" + F(a.rate.y); a.rate = new MGIGeom.Point2D(a.rate.x * k, a.rate.y * k); was += " -> " + F(a.rate.x) + "-" + F(a.rate.y) + Damp(a, top, a.rate.y);
			}
			else
			{
				if (!(a.rubber_rate > 0f)) return a;
				float r, h; Stops(need, a.rubber_rate, a.rubber_height, a.ride.x, out r, out h); float soft = 0.5f * (a.rate.x + a.rate.y); string damp = Damp(a, soft + a.rubber_rate, soft + r); was = "bump stops " + F(a.rubber_rate) + " lb/in over " + F(a.rubber_height) + " in -> " + F(r) + " over " + F(h) + damp; a.rubber_rate = r; a.rubber_height = h;
			}
			if (s_holdLogged++ < 4) Entrypoint.Log("hold up (" + what + "): " + need.ToString("0") + " lb more on a wheel, " + was);
			return a;
		}
		// The AI's tires on the full model (only AI Blowovers puts AI cars on it): the force is sin(C atan(B x)), so far past the limit it levels off at sin(C pi/2). C is picked so that what is left there is
		// Heat 5's own grip and not the raised one: a car that is round slides instead of digging in and going over. B = 1 / C keeps the feel below the limit. Your tires are not touched.
		internal static float FadeC(float g) { return g <= 1.05f ? 1f : (float)(2.0 - Math.Asin(1.0 / g) * 2.0 / Math.PI); }
		private static Axle Fade(Axle a)
		{
			if (a == null || !s_hold || Math.Abs(a.magic_c - 1f) > 0.001f) return a;
			float c = FadeC(AiGrip); if (c > 1f) { a.magic_c = c; a.magic_b = a.magic_b / c; }
			return a;
		}
		// how much more the AI's tires grip than Heat 5's, 1 = not more
		internal static float AiGrip { get { return !s_hold || LessGrip || !s_active ? 1f : Math.Max(1f, GripFactor); } }

		// 2026-12-30, "the super speedways with super power is still too loose": a tire's cornering stiffness is a parabola in the wheel's load through (stiff_load1, stiff_c1) and (stiff_load2, stiff_c2)
		// (physimpl 0x1800473c0, no floor): most at 2300 lb, nothing at 4590 lb, backwards above, and the engine lets a wheel carry 5000 lb. The outside wheels in the banking carry about 3450 lb at 205 mph
		// and 5000 or more with 200 % power. The curve is stretched along the load by as much as the load grows (speed^2 = power^(2/3)): both points move out together; at 1500-2000 lb a tire gets up to 29 % stiffer with it.
		// Daytona / Talladega only, the full model's tires only (yours); nothing changes at 100 %. Off with hold_up = off.
		private static readonly List<object> s_loaded = new List<object>();
		// how much more your tires grip than Heat 5's at Daytona / Talladega, 1 = elsewhere: for PitRoad/GripLimit.cs. Known once the cars are made
		internal static float PushGrip = 1f;
		// The AI's tires (Lite axles): most at 1970 lb, nothing at 3940, backwards above. 2026-12-30 tester, 500 % power, "everyone died", "we just need to fix the issue with more power": at 250 mph in the
		// banking the outside wheels carry 4600 lb, the back tires of an AI car hold next to nothing together, the car comes around by itself and takes the pack with it. And no wheel, yours or theirs, may
		// carry more than 5000 lb (22250 N, the engine's constant): at 300 mph the banking asks for 6500, so the cars go through their springs. LoadCap = times that, set by PitRoad/GripLimit.cs.
		internal static float LoadCap = 1f;
		// The Draft Effect makes the cars faster as well: 300 -> 336 mph at 5x (test8 at Talladega), speed^2 x1.25. As power that would be: Daytona / Talladega only
		internal static float DraftSpeed(float draft) { return 1f + 0.0625f * Math.Max(0f, Math.Min(5f, draft) - 1f); }
		private static float SsNeed { get { return SsFactor * (float)Math.Pow(DraftSpeed(H5DraftEffect.Feature.Times), 1.5); } }
		internal static float More(float power, float most) { return Math.Max(1f, Math.Min(most, (float)Math.Pow(Math.Max(1f, power), 2.0 / 3.0))); }
		private static Axle Load(Axle a, string what)
		{
			LoadCap = s_hold && s_active && IsSuper() ? More(SsNeed, 2f) : 1f;
			PushGrip = s_hold && s_active && IsSuper() ? Math.Max(1f, GripFactor) : 1f;
			if (a == null || !s_hold || !IsSuper() || !(a.stiff_load1 > 0f) || !(a.stiff_load2 > a.stiff_load1)) return a;
			float s = More(SsNeed, 1.6f); if (s < 1.01f) return a;
			foreach (object o in s_loaded) if (ReferenceEquals(o, a)) return a;
			s_loaded.Add(a);
			a.stiff_load1 *= s; a.stiff_load2 *= s; a.stiff_c1 *= s; a.stiff_c2 *= s;
			Entrypoint.Log("tire load (" + what + "): stiffness curve stretched x" + F(s) + ", now " + F(a.stiff_c1) + " at " + F(a.stiff_load1) + " lb, " + F(a.stiff_c2) + " at " + F(a.stiff_load2) + " lb");
			return a;
		}

		private static Axle Break(Axle a, string what)
		{
			if (a == null || s_break == 0) return a;
			if (Math.Abs(a.magic_c - 1f) > 0.001f) return a;      // done already, or a car with its own tire curve
			a.magic_c = BreakC[s_break]; a.magic_b = a.magic_b / BreakC[s_break];
			if (s_breakLogged++ < 2) Entrypoint.Log("tire breakaway " + BreakLabels[s_break] + " (" + what + "): curve c 1 -> " + F(a.magic_c) + ", b " + F(a.magic_b) + ", d " + F(a.magic_d) + ", e " + F(a.magic_e));
			return a;
		}

		private static Axle Grip(Axle a, string what)
		{
			if (a == null) return a;
			float g = GripFactor;
			if (LessGrip && !s_lite && what.IndexOf("Lite", StringComparison.Ordinal) >= 0) g = 1f;   // the AI's tires
			bool front = what.IndexOf("Front", StringComparison.Ordinal) >= 0;
			int bal = IsSuper() ? s_ssBal : s_bal;
			if (bal != 0) g *= 1f + 0.06f * (front ? Math.Max(0, bal) : Math.Max(0, -bal));
			if (Math.Abs(g - 1f) < 0.001f) return a;
			foreach (object o in s_done) if (ReferenceEquals(o, a)) return a;
			s_done.Add(a);
			float k0 = a.frict_k1, l0 = a.long_frict;
			a.frict_k1 *= g; a.frict_k2 *= g; a.long_frict *= g;
			// cornering / longitudinal stiffness follows the friction: with more grip and the same stiffness the tire needs a bigger slip angle to reach its
			// peak (Pacejka B falls) = the car feels loose and spins easily (tester 2026-12-17, Dega turn 3, grip x2.08)
			float c0 = a.stiff_c1;
			// Lite axles (the AI's model, and the player's with physics = lite): friction only, stiffness stays stock - scaled stiffness made the
			// lite car "WAY TOO SENSITIVE" for the player (tester 2026-12-19); the AI's line is scripted, so it does not need it
			// stiffness gets grip^StiffExp (2026-12-19: x grip in full made the car snap round at Bristol / Auto Club - stock grip was fine, 5x grip still spun:
			// a very stiff tire reacts too fast; none (x1) made Talladega loose on 2026-12-17). stiff = full (1) | half (0.5, default) | none (0) in horsepower.txt
			float sg = (float)Math.Pow(g, StiffExp);
			if (what.IndexOf("Lite", StringComparison.Ordinal) < 0) { a.stiff_c1 *= sg; a.stiff_c2 *= sg; a.long_stiff *= sg; a.camber_stiff *= sg; }
			if (s_gripLogged++ < 5) Entrypoint.Log("tire grip x" + g.ToString("0.00", CultureInfo.InvariantCulture) + " (" + what + "): frict_k1 " + k0.ToString("0.###", CultureInfo.InvariantCulture) + " -> " + a.frict_k1.ToString("0.###", CultureInfo.InvariantCulture) + ", stiff_c1 " + c0.ToString("0.###", CultureInfo.InvariantCulture) + " -> " + a.stiff_c1.ToString("0.###", CultureInfo.InvariantCulture) + ", long_frict " + l0.ToString("0.###", CultureInfo.InvariantCulture) + " -> " + a.long_frict.ToString("0.###", CultureInfo.InvariantCulture));
			return a;
		}

		private static void Downforce(Body b)
		{
			foreach (object o in s_done) if (ReferenceEquals(o, b)) return;
			s_done.Add(b);
			if (s_ss == 0) return;
			float m = SsDown[s_ss], f0 = b.front_lift, r0 = b.rear_lift;
			b.front_lift = f0 < 0f ? f0 * m : f0 / m;
			b.rear_lift = r0 < 0f ? r0 * m * 1.1f : r0 / (m * 1.1f);
			Entrypoint.Log("superspeedway body (ss " + s_ss + "): front_lift " + f0.ToString("0.###", CultureInfo.InvariantCulture) + " -> " + b.front_lift.ToString("0.###", CultureInfo.InvariantCulture) + ", rear_lift " + r0.ToString("0.###", CultureInfo.InvariantCulture) + " -> " + b.rear_lift.ToString("0.###", CultureInfo.InvariantCulture));
		}

		private class Wrap : ICarPhysicsData
		{
			private readonly ICarPhysicsData m_in;
			private readonly float m_f;
			public Wrap(ICarPhysicsData inner, float f) { m_in = inner; m_f = f; }

			string ICarPhysicsData.FriendlyName() { return m_in.FriendlyName(); }
			Chassis ICarPhysicsData.MakeChassis() { return LowerCg(m_in.MakeChassis()); }
			Transmission ICarPhysicsData.MakeTransmission() { return m_in.MakeTransmission(); }
			Axle ICarPhysicsData.MakeLiteFrontAxle() { return Hold(Load(Fade(Grip(m_in.MakeLiteFrontAxle(), "LiteFrontAxle")), "AI front"), "LiteFrontAxle"); }
			Axle ICarPhysicsData.MakeLiteRearAxle() { return Hold(Load(Fade(Grip(m_in.MakeLiteRearAxle(), "LiteRearAxle")), "AI rear"), "LiteRearAxle"); }
			Axle ICarPhysicsData.MakeFrontAxle() { return Hold(Break(Load(Grip(MatchLite(m_in.MakeFrontAxle(), s_match ? m_in.MakeLiteFrontAxle() : null, "front"), "FrontAxle"), "front"), "front"), "FrontAxle"); }
			Axle ICarPhysicsData.MakeRearAxle() { return Hold(Break(Load(Grip(MatchLite(m_in.MakeRearAxle(), s_match ? m_in.MakeLiteRearAxle() : null, "rear"), "RearAxle"), "rear"), "rear"), "RearAxle"); }
			Engine ICarPhysicsData.MakeEngine() { return Scale(m_in.MakeEngine(), m_f, "engine"); }
			List<OnCarTVCamera> ICarPhysicsData.GetOnCarTVCameras() { return m_in.GetOnCarTVCameras(); }

			void ICarPhysicsData.AddExtraObjects(CValueFileObjectCollection dst)
			{
				m_in.AddExtraObjects(dst);
				try
				{
					FieldInfo fd = AccessTools.Field(typeof(CValueFileObjectCollection), "m_dict");
					IDictionary d = fd == null || dst == null ? null : fd.GetValue(dst) as IDictionary;
					if (dst == null || d == null) { Entrypoint.Log("extra objects: dictionary not found - restrictor engines unchanged"); return; }
					foreach (object k in new ArrayList(d.Keys))
					{
						Engine e = d[k] as Engine;
						if (e != null) Scale(e, SsFactor, "extra engine " + k + " (ss " + s_ss + ")");
						Body b = d[k] as Body;
						if (b != null && k.ToString().IndexOf("Superspeedway", StringComparison.OrdinalIgnoreCase) >= 0) Downforce(b);
					}
				}
				catch (Exception ex) { Entrypoint.Log("extra engines not scaled: " + ex.Message); }
			}
		}
	}
}
