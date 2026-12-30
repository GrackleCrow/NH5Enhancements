// Where the AI parts (mistakes, moves, rivals, big wrecks, panic, slide grip) find things in the physics engine that runs now: one set for Heat 5's physimpl.dll, one for SRX Racing's, on
// which the Late Models race. 1.7-test62 (2026-12-29), step 3 of the tester's.
// Both engines are the same code of different years: the same objects, moved. Read from the code side by side (linux/tools/re/fnmap.py, strx.py):
//   the AI's own step 0xdaf0 = SRX 0x1c790, AISetHatingCar 0x13158 = 0x2ab20 (table, hated car), pedals 0xd895 = 0x28b67, off the pedals after a crash 0x95e0 = 0x28965, room beside 0xce00 = 0x254f2,
//   no look at the hated car ahead 0x111d0 = 0x275a7, the list of wrecks 0xa9b0 = 0x269e0, tires of the simple car model 0x238b6 = 0x4e555, setters of speed and turn rate 0xf74c = 0x10b40 / 0x10b60.
using System;
using System.Runtime.InteropServices;

namespace H5PitRoad
{
	internal static class Eng
	{
		// in the engine's file: table of the AI drivers, their class, race control, kind of session, the track's two grip values of the simple car model, { pass_hys_min, pass_hys_max, moveout_factor }
		internal static int Table, AiVt, RaceControl, RaceMode, LiteGrip, LiteLat; internal static int[] Patience;
		// car: speed, forward, place, velocity, turn rate around the vertical, mass, how much of the track's grip values it gets, its share of the sideways one, full car model on
		internal static int V, FX, FY, FZ, X, Y, Z, VX, VY, VZ, Spin, Mass, Blend, Lat, Full;
		// AI driver: number, car, stage of his stop, -> lap and position, hated car, pedals, metres beside the middle, how far out he may go, time, time of the last crash, axis to the side, list of wrecks ahead (Most entries)
		internal static int Num, Car, Stage, State, Hated, Gas, Brake, Beside, Half, Time, Crashed, SideX, SideZ, List, Count, Most;

		// 1.7-test63, step 4: tire failures, DNFs, stops.
		// car: first wheel, size of one, in it the mark "flat", the mark "bent" (-1 = none there) and the rubber left; race control's ear on the car, kind of driver, damage by zone, "body changed" (-1 = always looked at),
		// engine state, engine blown, engine heat, a mark that is cleared with a pit call, seconds of the stop (fuel, tires, repair)
		internal static int Wheel, WheelSize, Flat, Bent, Rubber, CarReport, Kind, Damage, AeroNew, EngineState, EngineBlown, Heated, Refused, TimeFuel, TimeTires, TimeRepair;
		// AI driver: his ear, "race control was told he is out", parked, has to stop (flat, damage, no fuel), out for good, what the crew does, end of the stop, kind of stop, seconds over to the inside, pit side he asks for,
		// may ask, the pit side there is, wish to leave the track, his answer in this caution, time of his last failure
		internal static int Report, Reported, Parked, Broken, Out, Menu, StopEnd, StopKind, Fork, Ask, Allow, Side, Wish, Decided, Failed;
		// in the engine's file: class of the ear, its calls "out", "caution please", "I pit", the crew's work, what is over at once to the inside, race's flags, cars may pit as they like, new tire;
		// for the way back into a race: two classes behind the ear, the observer in race control, its class, its number of cars
		internal static int ReportVt, OutFn, CautionFn, PitFn, Service, ForkEdge, Flags, MayPit, NewTire, InfoVt, InfoOut, BoxVt, BoxOut, Observer, ObserverVt, ObserverCars;

		static Eng() { Heat(); }
		private static void Heat()
		{
			Table = 0xa11e0; AiVt = 0x80a50; RaceControl = 0xa43e0; RaceMode = 0x9f0d0; LiteGrip = 0xa2fc8; LiteLat = 0xa2fc4; Patience = new int[] { 0xa138c, 0xa1390, 0xa1388 };
			V = 0x1420; FX = 0xa0; X = 0xac; VX = 0xcc; Spin = 0xdc; Mass = 0xe4; Blend = 0x1530; Lat = 0x1538; Full = 0x1534;
			Wheel = 0x378; WheelSize = 0x350; Flat = 0xc1; Bent = 0xc0; Rubber = 0x344; CarReport = 0x150; Kind = 0x158; Damage = 0x2b0; AeroNew = 0x320; EngineState = 0x1194; EngineBlown = 0x1192; Heated = 0x1154; Refused = 0x10dd;
			TimeFuel = 0x1580; TimeTires = 0x1584; TimeRepair = 0x1588;
			Report = 0xf10; Reported = 0xf30; Parked = 0xf5d; Broken = 0xf5e; Out = 0xf5f; Menu = 0xc0c; StopEnd = 0xbfc; StopKind = 0xb48; Fork = 0xc44; Ask = 0xc48; Allow = 0xc4c; Side = 0xc68; Wish = 0xec0; Decided = 0xed0; Failed = 0xb44;
			ReportVt = 0x86b80; OutFn = 0x611c0; CautionFn = 0x611e0; PitFn = 0x61350; Service = 0x265a0; ForkEdge = 0xa136c; Flags = 0xa36cc; MayPit = 0xa13e5; NewTire = 0x48580;
			InfoVt = 0x868a8; InfoOut = 0x5eba0; BoxVt = 0x86928; BoxOut = 0x5efa0; Observer = 0x1d68; ObserverVt = 0x86668; ObserverCars = 0x4510;
			Num = 0xf18; Car = 0xf20; Stage = 0xc34; State = 0xf08; Hated = 0xbbc; Gas = 0xbec; Brake = 0xbe8; Beside = 0xee4; Half = 0xee0; Time = 0xed8; Crashed = 0xb14; SideX = 0x78; List = 0x118; Count = 0x898; Most = 48;
			Rest();
		}
		private static void Srx()
		{
			Table = 0x22d3c0; AiVt = 0x1ef6a8; RaceControl = 0x231208; RaceMode = 0x229c04; LiteGrip = 0x22ffe0; LiteLat = 0x22ffe8; Patience = new int[] { 0x22f334, 0x22eec4, 0x22ee60 };
			V = 0x16a4; FX = 0x9c; X = 0x78; VX = 0xbc; Spin = 0xcc; Mass = 0xd4; Blend = 0x17a8; Lat = 0x17b0; Full = 0x17ac;
			Wheel = 0x3a8; WheelSize = 0x3e8; Flat = 0x238; Bent = -1; Rubber = 0x3dc; CarReport = 0x148; Kind = 0x150; Damage = 0x324; AeroNew = -1; EngineState = 0x1440; EngineBlown = 0x143e; Heated = 0x140c; Refused = 0x136d;
			TimeFuel = 0x17dc; TimeTires = 0x17e0; TimeRepair = 0x17e4;
			Report = 0x11c0; Reported = 0x11e0; Parked = 0x121d; Broken = 0x121e; Out = 0x1220; Menu = 0xec0; StopEnd = 0xeb0; StopKind = 0xdf8; Fork = 0xef8; Ask = 0xefc; Allow = 0xf00; Side = 0xf20; Wish = 0x1178; Decided = 0x117c; Failed = 0xdf4;
			ReportVt = 0x1fdd90; OutFn = 0x104c60; CautionFn = 0x104d60; PitFn = 0x104e40; Service = 0x10f80; ForkEdge = 0x22f104; Flags = 0x230364; MayPit = 0x22ee6a; NewTire = 0xb3b80;
			InfoVt = 0x1fd700; InfoOut = 0x1013d0; BoxVt = 0x1fd848; BoxOut = 0x101b30; Observer = 0x2928; ObserverVt = 0x1fd190; ObserverCars = 0x5c10;
			Num = 0x11c8; Car = 0x11d0; Stage = 0xee8; State = 0x11b8; Hated = 0xe6c; Gas = 0xea0; Brake = 0xe9c; Beside = 0x1194; Half = 0x1190; Time = 0x1188; Crashed = 0xdc4; SideX = 0x88; List = 0x130; Count = 0xb30; Most = 64;
			Rest();
		}
		private static void Rest() { FY = FX + 4; FZ = FX + 8; Y = X + 4; Z = X + 8; VY = VX + 4; VZ = VX + 8; SideZ = SideX + 4; }

		// SRX's code that uses each of the places above: table, hated car, number, car, state, time + crash, crash_aftershock, half width, beside, side axis (two), gas, brake, the list (used, mind), its count,
		// blend, grip, sideways grip + the car's share, full model, velocity, turn rate, pass_hys_max, pass_hys_min, moveout_factor, mass, place
		private static readonly int[] SigRva = { 0x2ab6c, 0x2ab8b, 0x1cd7d, 0x1cc84, 0x1c894, 0x28965, 0x28978, 0x1ca5b, 0x1c8ee, 0x1c9ac, 0x1c9c0, 0x28b67, 0x28bb1, 0x26bcd, 0x26b99, 0x4e555, 0x4e5c8, 0x4e696, 0x4acde, 0x10b40, 0x10b60, 0x23e41, 0x23e50, 0x1a688, 0x524c9, 0x518a9 };
		private static readonly string[] Sig = { "488d1d4d282000", "898b6c0e0000", "486383c8110000", "488b83d0110000", "488b83b8110000", "f30f109388110000f30f1083c40d0000", "f30f5c0ddc642000", "f30f108390110000", "f30f108394110000",
			"f30f109b8c000000", "f30f109388000000", "f30f1083a00e0000", "f30f10839c0e0000", "80bc333001000000751ff30f1084334c01", "443bbb300b0000", "f30f10aba8170000", "f30f1005101a1e00", "f3440f102549191e000f28c3f3440f59a3",
			"0fb689ac170000", "f20f1002f20f1181bc0000008b4208834908028981c4000000c3", "f20f1002f20f1181c80000008b4208834908048981d0000000c3", "f30f10357bb02000", "f30f103ddcb42000", "f3440f5905cf472100", "f30f118bd4000000", "4c8d4378" };

		// step 4. SRX only: a tire of the simple car model goes (five seconds with hardly any grip on it), the engine blows, wear per lap
		internal const int SRX_TIRE = 0x111f0, SRX_ENGINE = 0x11100, SRX_CAR_NUMBER = 0x2dc;
		// the code checked: pit side and what he asks for, may ask, may pit, wish, parked and end of the stop, out, answer, menu, flags, last failure, ear, has to stop, flat, wheel size, first wheel, new tire, rubber, kind of stop,
		// told, seconds of the stop, engine blows, tire goes, crew, out, pit, caution, the two behind the ear, his entry, number of cars, observer, damage, engine state, edge, fork, car number, refused, wear per lap
		private static readonly int[] SigRva4 = { 0x1da4c, 0x1dabc, 0x1dab3, 0x1e274, 0x1e2cd, 0x1da03, 0x1d8ef, 0x1d1ac, 0x1e97a, 0x1e999, 0x1e9db, 0x19e20, 0x19e78, 0x19e95, 0x51d94, 0xb3b80, 0xb3aeb, 0x20d86, 0x20f15, 0x21ee5, 0x11100, 0x111f0, 0x10f80, 0x104c60, 0x104e40, 0x104d60, 0x1013d0, 0x101b30, 0xf67f6, 0xf67c9, 0x108e36, 0x51c74, 0x51cb5, 0x2cc9e, 0x1ef9f, 0x51d18, 0x1dae9, 0xcb1b };
		private static readonly string[] Sig4 = { "8b83200f00003983fc0e0000", "80bb000f000000", "803db013210000", "8b9378110000", "c6831d12000001c783b00e0000000080bf", "80bb2012000000", "39bb7c110000", "488d91c00e0000", "833de319210003", "8983f40d0000", "488b8bc0110000", "c6811e12000000", "4881c138020000", "4881c1e8030000", "4881c1a8030000", "c6813802000000e9", "c781dc0300000000803f", "83bff80d000001", "4038b7e0110000", "f30f1080e0170000f30f5880dc170000f30f5880e4170000", "f30f1015e8df1e0033d2c7810c1400000000e143c7818c1400000000e143c781a41400000000e143c781bc1400000000e143c6813e14000001e9822e0400", "899128190000c7812c1900000000a040c3", "48895c24184889742420574881ec000100000f29b424f000", "488b49104885c97407488b0148ff6020c3cccccc", "405356574883ec50488b", "405355564883ec50", "80793000750fc6413001488b4908488b0148ff6020", "40534883ec500fb7410e488bd966", "428b443b14a806", "413bbf105c0000", "4c8b9128290000", "488db124030000", "898340140000", "4c8d055f242000488d152c071c00", "0f2f83f80e0000", "8b9bdc020000", "c6806d13000000", "f30f1005f9212200" };
		internal static bool Stops { get; private set; }      // tire failures, DNFs and stops know this engine
		private static bool Same(IntPtr b, int[] at, string[] code, string what)
		{
			for (int i = 0; i < code.Length; i++)
				for (int k = 0; k < code[i].Length / 2; k++)
					if (Marshal.ReadByte(b, at[i] + k) != Convert.ToByte(code[i].Substring(k * 2, 2), 16)) { Entrypoint.Log(what + " are off in this race: SRX's engine is another build (code at " + at[i].ToString("x") + ")"); return false; }
			return true;
		}

		// false = an SRX engine these parts do not know: they stay out of its races
		internal static bool Ok { get; private set; }

		// from PitRoad.Ready, each time another engine is found
		internal static void Use(bool srx, IntPtr b)
		{
			if (!srx) { Heat(); Ok = Stops = true; return; }
			Srx(); Ok = Stops = false;
			if (!Same(b, SigRva, Sig, "AI mistakes, rivals and contact")) return;
			Ok = true; Stops = Same(b, SigRva4, Sig4, "tire failures, DNFs and pit calls");
		}
	}
}
