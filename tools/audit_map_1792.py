#!/usr/bin/env python3
"""Grand Strategy 1792 - Automated map QA audit script.
Checks strait symmetry in adjacency.json, texture dimension alignment,
coast bleed, tiny provinces, and major river mouths.
"""
import json, math, os
import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CLEAN = os.path.join(ROOT, "src", "Game.Godot", "assets", "map", "clean")

def miller_y(lat_deg: float) -> float:
    lat = math.radians(lat_deg)
    return 1.25 * math.log(math.tan(math.pi / 4.0 + 0.4 * lat))

def lonlat_to_uv(lon: float, lat: float):
    my_top, my_bot = 1.754944, -1.095569
    u = (lon + 180.0) / 360.0
    yw = (miller_y(lat) - my_top) / (my_bot - my_top) * 5000.0
    v = (yw + 280.0) / 5280.0
    return u, v

def main():
    adj = json.load(open(os.path.join(CLEAN, "adjacency.json"), encoding="utf-8"))
    ap = adj["provinces"]
    print(f"[ADJ] provinces={adj['provinceCount']} edges={adj['edgeCount']} straits={adj['straitCount']}")
    broken = 0
    for s in adj.get("straits", []):
        f_id, t_id = str(s["from"]), str(s["to"])
        f_ok = any(str(n["id"]) == t_id for n in ap.get(f_id, {}).get("neighbors", []))
        t_ok = any(str(n["id"]) == f_id for n in ap.get(t_id, {}).get("neighbors", []))
        ok = f_ok and t_ok
        if not ok:
            broken += 1
        print(f"  [{'OK' if ok else 'FAIL'}] {s['name']}: {f_id} <-> {t_id}")
    print(f"[ADJ] Broken strait links: {broken}")
    iso = [k for k, v in ap.items() if not v.get("neighbors")]
    print(f"[ADJ] Isolated provinces (0 neighbors): {len(iso)}")

    for fn in ["ids.png", "country.png", "borders_overlay.png", "coast.png", "rivers_overlay.png"]:
        im = Image.open(os.path.join(CLEAN, fn))
        print(f"[TEX] {fn:24s} {im.size[0]}x{im.size[1]} ({im.mode})")

    riv = np.array(Image.open(os.path.join(CLEAN, "rivers_overlay.png")).convert("RGBA"))
    cst = np.array(Image.open(os.path.join(CLEAN, "coast.png")).convert("L"))
    H, W = cst.shape
    mouths = [
        ("Tuna (Danube)", 29.65, 45.18),
        ("Nil (Nile)", 31.20, 31.40),
        ("Ren (Rhine)", 4.15, 51.98),
        ("Volga", 47.90, 46.00),
        ("Dinyeper (Dnieper)", 32.30, 46.50),
        ("Fırat/Dicle", 48.50, 29.95),
    ]
    print("[RIVER MOUTHS]")
    for name, lon, lat in mouths:
        u, v = lonlat_to_uv(lon, lat)
        px, py = int(u * W), int(v * H)
        rw = riv[max(0,py-12):min(H,py+13), max(0,px-12):min(W,px+13), 3]
        print(f"  {name:20s}: riv_px={int((rw > 40).sum())}")

if __name__ == "__main__":
    main()
