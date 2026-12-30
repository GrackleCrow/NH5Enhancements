#!/usr/bin/env python3
"""NH5 Enhancements - gets the "Boogity, boogity, boogity" start calls and the two flat tire sounds out of YOUR OWN copy of NASCAR '15 and puts them where
NH5 Enhancements plays them: NASCAR Heat 5/H5TrackLoader/sounds. Nothing in NASCAR '15 is changed. The sounds are for your own game: please don't share them.

  python3 get-nascar15-sounds.py                              finds both games in your Steam libraries
  python3 get-nascar15-sounds.py "/path/NASCAR 15" "/path/NASCAR Heat 5"
  python3 get-nascar15-sounds.py --remove                     takes the files away again (your own calls.txt stays if you changed it)

Python 3.6 or newer, nothing else. On Windows double-click get-nascar15-sounds.bat instead."""
import glob, mmap, os, re, struct, sys

HERE = os.path.dirname(os.path.abspath(__file__))
TIRES = {"dam_tyre_blow": "tire_blow", "dam_tyre_flap": "tire_flap"}

def steam_libraries():
    home = os.path.expanduser("~")
    roots = [home + "/.local/share/Steam", home + "/.steam/steam", home + "/.steam/root", home + "/.var/app/com.valvesoftware.Steam/.local/share/Steam",
             home + "/snap/steam/common/.local/share/Steam", "C:/Program Files (x86)/Steam"]
    found = []
    for r in roots:
        libs = [r]
        try:
            with open(r + "/steamapps/libraryfolders.vdf", encoding="utf-8", errors="replace") as f:
                libs += [p.replace("\\\\", "\\") for p in re.findall(r'"path"\s+"([^"]+)"', f.read())]
        except OSError:
            pass
        for l in libs:
            l = os.path.realpath(l)
            if os.path.isdir(l) and l not in found: found.append(l)
    return found

def find_game(name, test):
    for l in steam_libraries():
        p = os.path.join(l, "steamapps", "common", name)
        if test(p): return p
    return None

def is_n15(p): return bool(glob.glob(os.path.join(glob.escape(p), "data", "ARCHIVE*.AR")))
def is_heat5(p): return os.path.isfile(os.path.join(p, "NASCARHeat5.exe"))

def sounds(m):
    """every (name, first byte, size) of the MPEG sounds in the FMOD sound banks (FSB5) inside an archive"""
    at = m.find(b"FSB5")
    while at >= 0:
        nxt = at + 4
        try:
            version, count, heads, names, data, mode = struct.unpack_from("<6I", m, at + 4)
            size = 60 if version == 1 else 64
            total = size + heads + names + data
            if version <= 1 and mode == 11 and 0 < count < 20000 and names and at + total <= len(m):
                p, offs = at + size, []
                for _ in range(count):
                    v, = struct.unpack_from("<Q", m, p); p += 8
                    offs.append((v >> 6 & 0xFFFFFFF) * 16)
                    more = v & 1
                    while more:
                        c, = struct.unpack_from("<I", m, p); p += 4 + (c >> 1 & 0xFFFFFF)
                        more = c & 1
                table, body = at + size + heads, at + size + heads + names
                for i in range(count):
                    q = table + struct.unpack_from("<I", m, table + 4 * i)[0]
                    end = m.find(b"\0", q, body) if q < body else -1
                    if end < 0: continue
                    name = m[q:end].decode("ascii", "replace")
                    yield name, body + offs[i], (offs[i + 1] if i + 1 < count else data) - offs[i]
                nxt = at + total
        except struct.error:
            pass
        at = m.find(b"FSB5", nxt)

RATES = {3: (44100, 48000, 32000), 2: (22050, 24000, 16000), 0: (11025, 12000, 8000)}
BITS = {(1, 3): (0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320), (1, 2): (0, 32, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320, 384),
        (2, 3): (0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160), (2, 2): (0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160)}

def frame(d, i):
    """length of the MPEG frame that starts at i, 0 = none does"""
    if i + 4 > len(d) or d[i] != 0xFF or d[i + 1] & 0xE0 != 0xE0: return 0
    ver, layer, bits, rate = d[i + 1] >> 3 & 3, 4 - (d[i + 1] >> 1 & 3), d[i + 2] >> 4, d[i + 2] >> 2 & 3
    if ver == 1 or layer not in (2, 3) or bits in (0, 15) or rate == 3: return 0
    k = 72 if ver != 3 and layer == 3 else 144
    return k * BITS[(1 if ver == 3 else 2, layer)][bits] * 1000 // RATES[ver][rate] + (d[i + 2] >> 1 & 1)

def mp3(d):
    """the frames without the filling FMOD puts between them = a normal .mp3 file"""
    out, i = bytearray(), 0
    while i < len(d):
        n = frame(d, i)
        if n and i + n <= len(d):
            out += d[i:i + n]; i += n
        else: i += 1
    return bytes(out)

def main(args):
    remove = "--remove" in args
    args = [a for a in args if a != "--remove"]
    n15 = args[0] if args and not remove else None
    heat = args[-1] if (len(args) > 1 or remove and args) else None
    heat = heat or find_game("NASCAR Heat 5", is_heat5)
    if not heat or not is_heat5(heat): return "NASCAR Heat 5 was not found. Give both folders:\n  python3 get-nascar15-sounds.py \"/path/NASCAR 15\" \"/path/NASCAR Heat 5\""
    out = os.path.join(heat, "H5TrackLoader", "sounds"); calls = os.path.join(out, "start_call")
    with open(os.path.join(HERE, "calls.txt"), encoding="utf-8") as f: stock = f.read()
    listed = set()
    for line in map(str.strip, stock.splitlines()):
        if line.startswith("#") or ":" not in line or line.startswith("volume"): continue
        listed.update(x.strip() for x in line.split(":", 1)[1].split(",") if x.strip())
    want = {"boogity_" + x for x in listed} | set(TIRES)
    target = lambda n: os.path.join(out, TIRES[n] + ".mp3") if n in TIRES else os.path.join(calls, n[8:] + ".mp3")
    txt = os.path.join(calls, "calls.txt")
    if remove:
        n = 0
        for w in want:
            if os.path.isfile(target(w)): os.remove(target(w)); n += 1
        if os.path.isfile(txt):
            with open(txt, encoding="utf-8", errors="replace") as f: same = f.read() == stock
            if same: os.remove(txt)
        print("%d sounds removed." % n); return None
    n15 = n15 or find_game("NASCAR 15", is_n15)
    if not n15 or not is_n15(n15): return "NASCAR '15 was not found. Give both folders:\n  python3 get-nascar15-sounds.py \"/path/NASCAR 15\" \"/path/NASCAR Heat 5\""
    if not os.path.isdir(os.path.join(heat, "H5TrackLoader")): return "H5 Core is not installed in " + heat + ": install NH5 Enhancements first."
    print("NASCAR '15:    " + n15 + "\nNASCAR Heat 5: " + heat)
    os.makedirs(calls, exist_ok=True)
    left = set(want)
    for a in sorted(glob.glob(os.path.join(glob.escape(n15), "data", "ARCHIVE*.AR")), key=lambda p: (len(p), p)):
        if not left: break
        if os.path.getsize(a) < 64: continue
        print("reading " + os.path.basename(a) + " ...", flush=True)
        with open(a, "rb") as f, mmap.mmap(f.fileno(), 0, access=mmap.ACCESS_READ) as m:
            for name, at, size in sounds(m):
                if name not in left: continue
                d = mp3(m[at:at + size])
                if len(d) < 1000: continue
                with open(target(name), "wb") as o: o.write(d)
                left.discard(name)
                if not left: break
    if len(left) == len(want): return "No sounds found: this copy of NASCAR '15 stores them in another way."
    print("%d of %d sounds written to %s" % (len(want) - len(left), len(want), out))
    if left: print("not found: " + ", ".join(sorted(left)))
    if os.path.isfile(txt): print("your calls.txt was kept")
    else:
        with open(txt, "w", encoding="utf-8", newline="\n") as f: f.write(stock)
    print("Done. They play the next time Heat 5 starts.")
    return None

if __name__ == "__main__":
    try: e = main(sys.argv[1:])
    except (OSError, ValueError) as x: e = "Stopped: %s" % x
    if e: print(e, file=sys.stderr); sys.exit(1)
