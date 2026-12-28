#!/usr/bin/env python3
"""Grand Strategy 1792 - 8K Multi-Tier Cartographic Border Baker (Victoria 3 / Copperplate style).

Generates borders_overlay.png (8192x5407 RGBA) directly from:
  - src/Game.Godot/assets/map/clean/ids.png
  - src/Game.Godot/assets/map/world_1792_provinces.json
  - src/Game.Godot/scripts/Map3DPrototype.cs (NormalizeCountryName + SetExtra)

Tiers:
  1) Zero sea bleed (hard mask on pid >= 1)
  2) International land borders: razor-thin anti-aliased espresso-sepia core + subtle warm halo
  3) Internal province (eyalet) borders: continuous delicate engraved hairline (triple-junction safe)
  4) Colonial/unclaimed frontiers: fine stippled warm-sepia line
  5) Coastline ink: thin land-side engraved shoreline (prevents thick marker islands)
"""
import json
import os
import re
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import distance_transform_edt

Image.MAX_IMAGE_PIXELS = None

ROOT = Path(__file__).resolve().parents[1]
MAP = ROOT / "src" / "Game.Godot" / "assets" / "map"
CLEAN = MAP / "clean"
CS = ROOT / "src" / "Game.Godot" / "scripts" / "Map3DPrototype.cs"


def smoothstep(edge0: float, edge1: float, x: np.ndarray) -> np.ndarray:
    t = np.clip((x - edge0) / max(edge1 - edge0, 1e-6), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def build_country_table() -> np.ndarray:
    """Eyalet ID -> ulke numarasi. Kaynak: world_1792_provinces.json + Map3DPrototype.cs."""
    doc = json.loads((MAP / "world_1792_provinces.json").read_text(encoding="utf-8"))
    cs = CS.read_text(encoding="utf-8")

    alias = {}
    body = cs[cs.index("NormalizeCountryName(string raw)"):]
    body = body[:body.index("_ => raw")]
    for lhs, target in re.findall(r'((?:"[^"]*"(?:\s+or\s+)?)+)\s*=>\s*"([^"]*)"', body):
        for source in re.findall(r'"([^"]*)"', lhs):
            alias[source] = target

    names = {i + 2: p["country"] for i, p in enumerate(doc["provinces"])}
    for pid, name in re.findall(r'SetExtra\((\d+),\s*"([^"•]+?)\s+•', cs):
        names[int(pid)] = name.strip()

    numbers = {}
    table = np.zeros(65536, np.int32)
    table[1] = 1  # sahipsiz kara
    for pid, name in names.items():
        name = alias.get(name, name)
        name = name.replace(" (Osmanlı Vasalı)", "")
        table[pid] = numbers.setdefault(name, len(numbers) + 2)
    return table


def main() -> None:
    ids_path = CLEAN / "ids.png"
    out_path = CLEAN / "borders_overlay.png"

    print(f"Loading {ids_path}...")
    ids_arr = np.array(Image.open(ids_path).convert("RGB"))
    pid = ids_arr[:, :, 0].astype(np.int32) | (ids_arr[:, :, 1].astype(np.int32) << 8)
    del ids_arr

    H, W = pid.shape
    print(f"Canvas: {W}x{H}")

    table = build_country_table()
    cid = table[pid]

    unknown = sorted(int(p) for p in np.unique(pid) if p >= 2 and table[p] == 0)
    if unknown:
        print(f"WARNING: {len(unknown)} PIDs missing country mapping: {unknown[:15]}")

    land = pid >= 1
    claimed = pid >= 2
    unclaimed = pid == 1
    sea = pid == 0

    # --- Detect exact 4-neighbor transition masks on land ---
    int_edge = np.zeros((H, W), dtype=bool)
    prov_edge = np.zeros((H, W), dtype=bool)
    front_edge = np.zeros((H, W), dtype=bool)
    coast_edge = np.zeros((H, W), dtype=bool)

    # Horizontal pairs (left, right)
    cl_l, cl_r = claimed[:, :-1], claimed[:, 1:]
    c_diff = cid[:, :-1] != cid[:, 1:]
    p_diff = pid[:, :-1] != pid[:, 1:]
    both_cl = cl_l & cl_r

    m_int_h = both_cl & c_diff
    m_prv_h = both_cl & (~c_diff) & p_diff
    m_frn_h = (cl_l & unclaimed[:, 1:]) | (unclaimed[:, :-1] & cl_r)
    m_cst_h = (land[:, :-1] & sea[:, 1:]) | (sea[:, :-1] & land[:, 1:])

    int_edge[:, :-1] |= m_int_h
    int_edge[:, 1:]  |= m_int_h
    prov_edge[:, :-1] |= m_prv_h
    prov_edge[:, 1:]  |= m_prv_h
    front_edge[:, :-1] |= m_frn_h
    front_edge[:, 1:]  |= m_frn_h
    coast_edge[:, :-1] |= m_cst_h & land[:, :-1]
    coast_edge[:, 1:]  |= m_cst_h & land[:, 1:]

    # Vertical pairs (top, bottom)
    cl_t, cl_b = claimed[:-1, :], claimed[1:, :]
    c_diff_v = cid[:-1, :] != cid[1:, :]
    p_diff_v = pid[:-1, :] != pid[1:, :]
    both_cl_v = cl_t & cl_b

    m_int_v = both_cl_v & c_diff_v
    m_prv_v = both_cl_v & (~c_diff_v) & p_diff_v
    m_frn_v = (cl_t & unclaimed[1:, :]) | (unclaimed[:-1, :] & cl_b)
    m_cst_v = (land[:-1, :] & sea[1:, :]) | (sea[:-1, :] & land[1:, :])

    int_edge[:-1, :] |= m_int_v
    int_edge[1:, :]  |= m_int_v
    prov_edge[:-1, :] |= m_prv_v
    prov_edge[1:, :]  |= m_prv_v
    front_edge[:-1, :] |= m_frn_v
    front_edge[1:, :]  |= m_frn_v
    coast_edge[:-1, :] |= m_cst_v & land[:-1, :]
    coast_edge[1:, :]  |= m_cst_v & land[1:, :]

    print(
        f"Edge pixels: int={int_edge.sum():,}, prov={prov_edge.sum():,}, "
        f"front={front_edge.sum():,}, coast={coast_edge.sum():,}"
    )

    # --- Euclidean distance transforms ---
    print("Computing Euclidean distance transforms at 8K...")
    d_int = distance_transform_edt(~int_edge).astype(np.float32)
    del int_edge
    d_prv = distance_transform_edt(~prov_edge).astype(np.float32)
    del prov_edge
    d_frn = distance_transform_edt(~front_edge).astype(np.float32)
    del front_edge
    d_cst = distance_transform_edt(~coast_edge).astype(np.float32)
    del coast_edge

    # --- Porter-Duff RGBA accumulator ---
    out_rgb = np.zeros((H, W, 3), dtype=np.float32)
    out_a = np.zeros((H, W), dtype=np.float32)

    def blend_over(col_rgb, alpha_map):
        nonlocal out_rgb, out_a
        a = np.clip(alpha_map, 0.0, 1.0)
        inv_src = 1.0 - a
        new_a = a + out_a * inv_src
        safe_a = np.maximum(new_a, 1e-6)
        for c in range(3):
            out_rgb[:, :, c] = (col_rgb[c] * a + out_rgb[:, :, c] * out_a * inv_src) / safe_a
        out_a = new_a

    # 1) Colonial / unclaimed frontier (fine stippled warm-sepia hairline)
    yy, xx = np.indices((H, W), dtype=np.int32)
    frn_stipple = (((xx + yy) % 12) < 5).astype(np.float32)
    frn_alpha = (1.0 - smoothstep(0.28, 0.95, d_frn)) * frn_stipple * land * 0.42
    blend_over((78.0, 60.0, 44.0), frn_alpha)
    del d_frn, frn_stipple, frn_alpha, yy, xx

    # 2) Internal province (eyalet) borders:
    #    Continuous crisp engraved hairline (Victoria 3 state-line aesthetic).
    #    Suppressed close to international borders to prevent triple-junction blobs.
    junction_suppress = smoothstep(1.15, 2.25, d_int)
    prv_alpha = (1.0 - smoothstep(0.32, 0.98, d_prv)) * junction_suppress * claimed * 0.56
    blend_over((60.0, 45.0, 34.0), prv_alpha)
    del d_prv, junction_suppress, prv_alpha

    # 3) Engraved coastline (thin land-side shoreline, ZERO sea bleed)
    cst_alpha = (1.0 - smoothstep(0.25, 0.95, d_cst)) * land * 0.68
    blend_over((42.0, 36.0, 30.0), cst_alpha)
    del d_cst, cst_alpha

    # 4) International border subtle antique halo (whisper-thin, strictly claimed land)
    int_halo = (1.0 - smoothstep(0.95, 2.35, d_int)) * claimed * 0.14
    blend_over((68.0, 48.0, 33.0), int_halo)
    del int_halo

    # 5) International border razor-thin espresso-sepia ink core
    int_core = (1.0 - smoothstep(0.45, 1.15, d_int)) * claimed * 0.96
    blend_over((30.0, 21.0, 15.0), int_core)
    del d_int, int_core

    # Final hard safety clip: NEVER emit a single pixel onto ocean (pid == 0)
    out_a *= land

    rgba = np.zeros((H, W, 4), dtype=np.uint8)
    rgba[:, :, :3] = np.clip(np.round(out_rgb), 0, 255).astype(np.uint8)
    rgba[:, :, 3] = np.clip(np.round(out_a * 255.0), 0, 255).astype(np.uint8)

    Image.fromarray(rgba, mode="RGBA").save(out_path, optimize=False)
    on_sea = int(((rgba[:, :, 3] > 0) & sea).sum())
    print(f"Saved {out_path}")
    print(f"  alpha max:   {int(rgba[:,:,3].max())}")
    print(f"  alpha > 0:   {(rgba[:,:,3] > 0).sum():,} px ({100*(rgba[:,:,3]>0).mean():.3f}%)")
    print(f"  alpha > 64:  {(rgba[:,:,3] > 64).sum():,} px ({100*(rgba[:,:,3]>64).mean():.3f}%)")
    print(f"  alpha > 180: {(rgba[:,:,3] > 180).sum():,} px ({100*(rgba[:,:,3]>180).mean():.3f}%)")
    print(f"  SEA BLEED (pid==0, a>0): {on_sea} px")


if __name__ == "__main__":
    main()
