#!/usr/bin/env python3
"""
Temiz eyalet haritasi + ortak (tek) yumusak sinirlar.
Depo kokunden:  python tools/bake_clean_map.py
Gerekli:        pip install numpy scipy pillow shapely

Cikti (src/Game.Godot/assets/map/clean/):
  ids.png      R+G*256 = eyalet ID (0 deniz, 1 sahipsiz kara)
  country.png  R+G*256 = ulke ID
  rim.png      ulke sinirina uzaklik (renkli ic kenar icin)
  borders.bin  her sinir TEK kez: tur (0 kiyi, 1 ulke, 2 eyalet) + noktalar
"""
import json, struct, argparse
from collections import defaultdict
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import distance_transform_edt, gaussian_filter
from shapely.geometry import LineString

ap = argparse.ArgumentParser()
ap.add_argument("--width", type=int, default=8192)
ap.add_argument("--gap", type=float, default=5.0, help="kapatilacak bosluk (harita birimi)")
args = ap.parse_args()

MAP = Path("src/Game.Godot/assets/map")
OUT = MAP / "clean"
OUT.mkdir(exist_ok=True)
doc = json.loads((MAP / "world_1792_provinces.json").read_text(encoding="utf-8"))
base = json.loads((MAP / "base_land_vector.json").read_text(encoding="utf-8"))

WW, WH, TOP = doc["worldWidth"], doc["worldHeight"], 280.0
W = args.width
H = round(W * (WH + TOP) / WW)
sx, sy = W / WW, H / (WH + TOP)
px = lambda ring: [(x * sx, (y + TOP) * sy) for x, y in ring]

def area(r):
    return abs(sum(r[i][0] * r[i-1][1] - r[i-1][0] * r[i][1] for i in range(len(r)))) / 2

# 1) Tek raster: her pikselin tek sahibi olur, cakisma imkansizlasir.
img = Image.new("I", (W, H), 0)
d = ImageDraw.Draw(img)
for r in base["rings"]:
    if len(r) >= 3:
        d.polygon(px(r), fill=1)

countries = {}
country_of = [0, 1]
rings = []
for pid, p in enumerate(doc["provinces"], start=2):
    country_of.append(countries.setdefault(p["country"], len(countries) + 2))
    rings += [(area(r), pid, r) for r in p["rings"] if len(r) >= 3]
for _, pid, r in sorted(rings, key=lambda t: -t[0]):   # kucukler ustte kalsin
    d.polygon(px(r), fill=pid)
ids = np.array(img, dtype=np.int32)

# 2) Eyaletler arasindaki ince bosluklari en yakin eyalete ver.
dist, (iy, ix) = distance_transform_edt(ids < 2, return_distances=True, return_indices=True)
fill = (ids == 1) & (dist <= args.gap * sx)
ids[fill] = ids[iy[fill], ix[fill]]
del dist, iy, ix

lost = sorted(set(range(2, len(country_of))) - set(np.unique(ids).tolist()))
print("rasterde hic pikseli kalmayan eyalet:", [doc["provinces"][i-2]["name"] for i in lost])

lut = np.array(country_of, dtype=np.int32)
cty = lut[ids]

def save_id(a, name):
    rgb = np.zeros((H, W, 3), np.uint8)
    rgb[..., 0] = a & 255
    rgb[..., 1] = a >> 8
    Image.fromarray(rgb).save(OUT / name)

save_id(ids, "ids.png")
save_id(cty, "country.png")

# 3) Ulke ic kenari icin uzaklik alani (yari cozunurluk yeterli).
half = cty[::2, ::2]
edge = np.zeros(half.shape, bool)
edge[:, 1:] |= half[:, 1:] != half[:, :-1]
edge[1:, :] |= half[1:, :] != half[:-1, :]
rim = np.clip(distance_transform_edt(~edge) / (13 * W / 8192), 0, 1)
Image.fromarray((rim * 255).astype(np.uint8)).save(OUT / "rim.png")

# Yumusak kiyi maskesi: 3D yukseklik denize basamaksiz insin.
soft = gaussian_filter((ids[::2, ::2] > 0).astype(np.float32), sigma=5 * W / 8192)
Image.fromarray((soft * 255).astype(np.uint8)).save(OUT / "coast.png")

# 4) Piksel kenarlarindan zincir cikar: iki komsunun sinirini bir kez uret.
adj = defaultdict(list)   # (a,b) -> kose ciftleri
def collect(a, b, p0, p1):
    for u, v, q, r in zip(a.tolist(), b.tolist(), p0.tolist(), p1.tolist()):
        adj[(min(u, v), max(u, v))].append((q, r))

S = W + 1   # kose indeksi = y*S + x
ys, xs = np.nonzero(ids[:, 1:] != ids[:, :-1])
collect(ids[ys, xs], ids[ys, xs+1], ys*S + xs+1, (ys+1)*S + xs+1)
ys, xs = np.nonzero(ids[1:, :] != ids[:-1, :])
collect(ids[ys, xs], ids[ys+1, xs], (ys+1)*S + xs, (ys+1)*S + xs+1)

def chains(edges):
    g = defaultdict(list)
    for q, r in edges:
        g[q].append(r); g[r].append(q)
    used = set()
    def walk(s, n):
        path = [s, n]; used.add((min(s, n), max(s, n)))
        while len(g[n]) == 2:
            a, b = g[n]
            m = a if a != path[-2] else b
            k = (min(n, m), max(n, m))
            if k in used: break
            used.add(k); path.append(m); n = m
        return path
    for start_only_ends in (True, False):   # once uclar, sonra kapali halkalar
        for s in list(g):
            if start_only_ends and len(g[s]) == 2: continue
            for n in g[s]:
                if (min(s, n), max(s, n)) not in used:
                    yield walk(s, n)

def chaikin(p, closed, n=3):
    for _ in range(n):
        q = p[:-1] * .75 + p[1:] * .25
        r = p[:-1] * .25 + p[1:] * .75
        m = np.empty((len(q) * 2, 2)); m[0::2] = q; m[1::2] = r
        p = np.vstack([m, m[:1]]) if closed else np.vstack([p[:1], m, p[-1:]])
    return p

out = []
for (a, b), edges in adj.items():
    kind = 0 if a == 0 else 1 if country_of[a] != country_of[b] else 2
    for c in chains(edges):
        if len(c) < 3: continue
        p = np.array([(v % S, v // S) for v in c], float)
        closed = c[0] == c[-1]
        s = np.array(LineString(p).simplify(1.6).coords)   # merdiven basamaklarini sil
        if len(s) < 2 or (closed and len(s) < 4): continue
        if len(s) > 2: s = np.array(LineString(s).segmentize(7).coords)  # uzun kenarlarda kose kesmeyi sinirla
        s = chaikin(s, closed)                             # koseleri yumusat
        s = np.array(LineString(s).simplify(0.25).coords)
        world = np.column_stack([s[:, 0] / sx, s[:, 1] / sy - TOP]).astype("<f4")
        out.append((kind, world))

with open(OUT / "borders.bin", "wb") as f:
    f.write(struct.pack("<i", len(out)))
    for kind, w in out:
        f.write(struct.pack("<Bi", kind, len(w))); f.write(w.tobytes())
print(f"{len(out)} sinir parcasi, {sum(len(w) for _, w in out)} nokta -> {OUT}")
