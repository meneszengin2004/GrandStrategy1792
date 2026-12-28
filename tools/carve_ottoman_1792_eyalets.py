#!/usr/bin/env python3
"""Grand Strategy 1792 - Organic historical 1792 Ottoman eyalet carver & Cyprus fix.

Starts from clean ids.png and:
  1) Fixes PID 33 (Kibris): removes ALL Anatolian mainland pixels (Anamur/Silifke + Kas patch)
     and reassigns them to PID 19 (Karaman / Konya Eyaleti).
  2) Carves 10 new organically-shaped historical PIDs (785..794) using smooth multi-vertex
     geographic polygons with gentle organic boundary wobble (no rectangular boxes!).
  3) Preserves 100% of sea pixels (pid == 0) and 100% of foreign nations.

Run tools/bake_map_sdf.py and tools/bake_borders_8k.py afterwards.
"""
import math
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import label

Image.MAX_IMAGE_PIXELS = None

ROOT = Path(__file__).resolve().parents[1]
CLEAN = ROOT / "src" / "Game.Godot" / "assets" / "map" / "clean"
IDS_PATH = CLEAN / "ids.png"

MY_TOP = 1.754944
MY_BOT = -1.095569


def uv_grid_to_lonlat(H: int, W: int):
    u = (np.arange(W, dtype=np.float64) + 0.5) / W
    v = (np.arange(H, dtype=np.float64) + 0.5) / H
    lon = u * 360.0 - 180.0
    yw = v * 5280.0 - 280.0
    my = MY_TOP + (yw / 5000.0) * (MY_BOT - MY_TOP)
    lat = np.degrees((np.arctan(np.exp(my * 0.8)) - math.pi / 4.0) / 0.4)
    return lon, lat


def organic_warp(lon2d: np.ndarray, lat2d: np.ndarray, amp: float = 0.08):
    """Subtle deterministic terrain-like boundary wobble so edges never look like straight boxes."""
    wx = (
        0.55 * np.sin(lat2d * 4.7 + lon2d * 1.9)
        + 0.30 * np.sin(lat2d * 9.3 - lon2d * 5.1 + 1.2)
        + 0.15 * np.sin(lat2d * 17.5 + lon2d * 11.3 + 2.4)
    ) * amp
    wy = (
        0.55 * np.cos(lon2d * 4.1 - lat2d * 2.3)
        + 0.30 * np.cos(lon2d * 8.7 + lat2d * 5.9 + 0.7)
        + 0.15 * np.cos(lon2d * 15.9 - lat2d * 12.1 + 3.1)
    ) * amp
    return lon2d + wx, lat2d + wy


def point_in_poly(lon: np.ndarray, lat: np.ndarray, poly: list[tuple[float, float]]) -> np.ndarray:
    """Vectorized ray-casting point-in-polygon check."""
    inside = np.zeros(lon.shape, dtype=bool)
    n = len(poly)
    px, py = poly[n - 1]
    for i in range(n):
        qx, qy = poly[i]
        cond = (py > lat) != (qy > lat)
        # Avoid division by zero safely
        denom = (qy - py) if (qy != py) else 1e-12
        x_int = (qx - px) * (lat - py) / denom + px
        inside ^= cond & (lon < x_int)
        px, py = qx, qy
    return inside


def assign_poly(pid: np.ndarray, wlon: np.ndarray, wlat: np.ndarray,
                new_pid: int, allowed_sources: list[int],
                poly: list[tuple[float, float]], name: str) -> None:
    mask = np.isin(pid, allowed_sources) & point_in_poly(wlon, wlat, poly)
    count = int(mask.sum())
    if count == 0:
        raise RuntimeError(f"Region {new_pid} ({name}) matched 0 pixels!")
    pid[mask] = new_pid
    print(f"  PID {new_pid} ({name}): {count:,} px")


def clean_tiny_fragments(pid: np.ndarray, target_pid: int, fallback_pid: int, min_px: int = 35) -> None:
    m = pid == target_pid
    lbl, n = label(m)
    if n <= 1:
        return
    sizes = np.bincount(lbl.ravel())
    sizes[0] = 0
    largest = int(sizes.argmax())
    removed = 0
    for k in range(1, n + 1):
        if k != largest and sizes[k] < min_px:
            pid[lbl == k] = fallback_pid
            removed += int(sizes[k])
    if removed:
        print(f"    cleaned {removed} tiny fragment px from PID {target_pid} -> PID {fallback_pid}")


def main() -> None:
    print(f"Loading {IDS_PATH}...")
    rgb = np.array(Image.open(IDS_PATH).convert("RGB"))
    pid = rgb[:, :, 0].astype(np.int32) | (rgb[:, :, 1].astype(np.int32) << 8)
    H, W = pid.shape
    lon, lat = uv_grid_to_lonlat(H, W)

    # Bounding box for entire Ottoman world: lon [15..52], lat [18..49]
    x0 = int(np.searchsorted(lon, 15.0))
    x1 = int(np.searchsorted(lon, 52.0))
    y0 = int(np.searchsorted(-lat, -49.0))
    y1 = int(np.searchsorted(-lat, -18.0))
    lon_sub = np.broadcast_to(lon[x0:x1][None, :], (y1 - y0, x1 - x0))
    lat_sub = np.broadcast_to(lat[y0:y1][:, None], (y1 - y0, x1 - x0))
    p_sub = pid[y0:y1, x0:x1]
    orig_sea_count = int((p_sub == 0).sum())

    # 1) FIX CYPRUS (PID 33): zero pixels on Anatolian mainland!
    print("\n1) Fixing Cyprus (PID 33)...")
    cyp_bad = (p_sub == 33) & (lat_sub >= 35.75)
    print(f"  Moved {int(cyp_bad.sum()):,} Anatolian/stray px from PID 33 (Kibris) -> PID 19 (Karaman)")
    p_sub[cyp_bad] = 19
    print(f"  Remaining Cyprus island (PID 33): {int((p_sub == 33).sum()):,} px")

    # Precompute gentle organic warped lon/lat for natural winding borders
    wlon, wlat = organic_warp(lon_sub, lat_sub, amp=0.10)
    wlon_fine, wlat_fine = organic_warp(lon_sub, lat_sub, amp=0.04)

    # 2) CARVE 10 ORGANIC HISTORICAL 1792 EYALETS / VASSALS
    print("\n2) Carving 10 organic historical 1792 eyalets / vassals...")

    # 785: Silistre (Ozi) Eyaleti - East Bulgaria, Dobruca, Danube south bank & coastal strip
    poly_silistre = [
        (25.70, 43.95), (26.35, 44.10), (27.15, 44.28), (27.75, 44.55),
        (28.35, 45.22), (29.85, 45.45), (29.80, 42.45), (27.60, 42.45),
        (26.75, 42.68), (26.05, 43.10), (25.60, 43.55),
    ]
    assign_poly(p_sub, wlon, wlat, 785, [4, 6, 12], poly_silistre, "Silistre (Ozi) Eyaleti")
    clean_tiny_fragments(p_sub, 785, 12)

    # 786: Maras (Dulkadir) Eyaleti - Maras, Malatya, Gaziantep, Kadirli
    poly_maras = [
        (36.35, 37.90), (36.85, 38.45), (37.65, 38.68), (38.55, 38.52),
        (38.80, 37.95), (38.40, 37.35), (37.65, 36.88), (36.85, 36.85),
        (36.30, 37.28),
    ]
    assign_poly(p_sub, wlon, wlat, 786, [23, 24, 26], poly_maras, "Maras (Dulkadir) Eyaleti")
    clean_tiny_fragments(p_sub, 786, 23)

    # 787: Kars Eyaleti - Kars, Kagizman, Zarsat
    poly_kars = [
        (42.20, 40.25), (42.55, 40.98), (43.55, 41.05), (44.05, 40.55),
        (43.95, 39.88), (42.95, 39.82), (42.35, 39.95),
    ]
    assign_poly(p_sub, wlon, wlat, 787, [22], poly_kars, "Kars Eyaleti")
    clean_tiny_fragments(p_sub, 787, 22)

    # 788: Cildir (Ahiska) Eyaleti - Artvin, Ardahan, Oltu, Ahiska
    poly_cildir = [
        (41.25, 41.55), (42.45, 41.95), (43.80, 41.80), (43.65, 40.95),
        (42.35, 40.92), (41.45, 40.82),
    ]
    assign_poly(p_sub, wlon, wlat, 788, [21, 22], poly_cildir, "Cildir (Ahiska) Eyaleti")
    clean_tiny_fragments(p_sub, 788, 22)

    # 789: Rakka Eyaleti - Urfa, Rakka, Birecik, Deyrizor, Harran (Middle Euphrates)
    poly_rakka = [
        (37.85, 37.25), (38.45, 37.48), (39.55, 37.38), (40.55, 36.85),
        (40.65, 35.85), (39.85, 35.30), (38.70, 35.42), (37.95, 35.92),
        (37.75, 36.68),
    ]
    assign_poly(p_sub, wlon, wlat, 789, [24, 26], poly_rakka, "Rakka Eyaleti")
    clean_tiny_fragments(p_sub, 789, 26)

    # 790: Trablussam Eyaleti - Lazkiye, Tartus, Trablussam coastal mountains
    poly_trablussam = [
        (35.35, 35.92), (36.38, 35.85), (36.42, 35.05), (36.28, 34.25),
        (35.25, 34.12),
    ]
    assign_poly(p_sub, wlon_fine, wlat_fine, 790, [26, 27], poly_trablussam, "Trablussam Eyaleti")
    clean_tiny_fragments(p_sub, 790, 26)

    # 791: Sayda Eyaleti - Beyrut, Sayda, Sur, Akka, Taberiye
    poly_sayda = [
        (34.70, 34.15), (35.95, 34.18), (35.80, 33.25), (35.62, 32.55),
        (34.40, 32.45),
    ]
    assign_poly(p_sub, wlon_fine, wlat_fine, 791, [27], poly_sayda, "Sayda Eyaleti")
    clean_tiny_fragments(p_sub, 791, 27)

    # 792: Sehrizor Eyaleti - Kerkuk, Suleymaniye, Koysancak, Revandiz (Zagros foothills)
    poly_sehrizor = [
        (43.95, 36.45), (44.85, 36.95), (46.25, 36.55), (46.40, 35.10),
        (45.65, 34.45), (44.35, 34.55), (43.82, 35.25), (43.78, 35.95),
    ]
    assign_poly(p_sub, wlon, wlat, 792, [28, 29], poly_sehrizor, "Sehrizor Eyaleti")
    clean_tiny_fragments(p_sub, 792, 28)

    # 793: Habes ve Cidde Eyaleti - Jeddah Red Sea coastal strip
    poly_cidde = [
        (38.00, 22.95), (39.62, 22.75), (39.55, 21.15), (39.95, 19.65),
        (37.60, 19.40),
    ]
    assign_poly(p_sub, wlon_fine, wlat_fine, 793, [32], poly_cidde, "Habes ve Cidde Eyaleti")
    clean_tiny_fragments(p_sub, 793, 32)

    # 794: Ragusa Cumhuriyeti - Dubrovnik Adriatic coastal enclave
    poly_ragusa = [
        (17.30, 42.96), (17.95, 42.98), (18.45, 42.68), (18.55, 42.32),
        (17.45, 42.30),
    ]
    assign_poly(p_sub, wlon_fine, wlat_fine, 794, [8, 9], poly_ragusa, "Ragusa Cumhuriyeti")
    clean_tiny_fragments(p_sub, 794, 9)

    assert int((p_sub == 0).sum()) == orig_sea_count, "Sea pixels were modified!"
    print("\nSafety check PASSED: 0 sea pixels modified.")

    out_rgb = np.zeros_like(rgb)
    out_rgb[:, :, 0] = (pid & 0xFF).astype(np.uint8)
    out_rgb[:, :, 1] = ((pid >> 8) & 0xFF).astype(np.uint8)
    out_rgb[:, :, 2] = 0
    Image.fromarray(out_rgb, mode="RGB").save(IDS_PATH, optimize=False)
    print(f"Saved updated {IDS_PATH} (unique PIDs: {len(np.unique(pid))}, max PID: {pid.max()})")


if __name__ == "__main__":
    main()
