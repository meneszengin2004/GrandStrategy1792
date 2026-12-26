#!/usr/bin/env python3
"""
NOAA ETOPO 2022 (60 yay-saniyesi) GeoTIFF -> GrandStrategy1792 3D harita dokulari.

Uretilen dosyalar:
  src/Game.Godot/assets/map/gpu/terrain_atlas.png   (4096x2704 RGBA)
  src/Game.Godot/assets/map/clean/bathy.png         (2048x1352 L)

Kullanim (depo kokunden):
  python tools/bake_etopo2022.py --tif ETOPO_2022_v1_60s_N90W180_surface.tif

Gerekli:
  pip install numpy scipy pillow tifffile imagecodecs

Veri kaynagi:
  NOAA NCEI ETOPO 2022 Global Relief Model (DOI: 10.25921/fd45-gt74, CC0-1.0)
"""
import argparse
import os
from pathlib import Path
import numpy as np
import tifffile
from PIL import Image
from scipy.ndimage import gaussian_filter, map_coordinates

WW, WH, TOP = 8000.0, 5000.0, 280.0
K = 0.4
LAT_TOP, LAT_BOT = 78.0, -56.0


def miller_y(lat_deg):
    return np.log(np.tan(np.pi / 4.0 + K * np.radians(lat_deg)))


def inv_miller_y(ym):
    return np.degrees((np.arctan(np.exp(ym)) - np.pi / 4.0) / K)


def sample_etopo(etopo, w, h):
    ym_top, ym_bot = miller_y(LAT_TOP), miller_y(LAT_BOT)
    a = WH / (ym_bot - ym_top)
    b = -a * ym_top

    col = np.arange(w, dtype=np.float64) + 0.5
    row = np.arange(h, dtype=np.float64) + 0.5
    lon = ((col * (WW / w)) / WW) * 360.0 - 180.0
    lat = inv_miller_y(((row * ((WH + TOP) / h) - TOP) - b) / a)

    ey = np.clip((90.0 - lat) * 60.0 - 0.5, 0.0, etopo.shape[0] - 1.001)
    ex = np.mod((lon + 180.0) * 60.0 - 0.5, etopo.shape[1])

    out = np.empty((h, w), dtype=np.float32)
    for r0 in range(0, h, 256):
        r1 = min(h, r0 + 256)
        out[r0:r1] = map_coordinates(
            etopo,
            [np.broadcast_to(ey[r0:r1, None], (r1 - r0, w)), np.broadcast_to(ex[None, :], (r1 - r0, w))],
            order=1,
            mode="nearest",
        )
    return out, lon, lat


def gauss2d(lon2d, lat2d, lon0, lat0, slon, slat, amp=1.0):
    return (amp * np.exp(-0.5 * (((lon2d - lon0) / slon) ** 2 + ((lat2d - lat0) / slat) ** 2))).astype(np.float32)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--tif", required=True, help="ETOPO_2022_v1_60s_N90W180_surface.tif yolu")
    ap.add_argument("--height-sigma", type=float, default=1.65)
    ap.add_argument("--bathy-sigma", type=float, default=1.15)
    args = ap.parse_args()

    root = Path(__file__).resolve().parent.parent
    coast_path = root / "src/Game.Godot/assets/map/clean/coast.png"
    out_terrain = root / "src/Game.Godot/assets/map/gpu/terrain_atlas.png"
    out_bathy = root / "src/Game.Godot/assets/map/clean/bathy.png"
    out_terrain.parent.mkdir(parents=True, exist_ok=True)
    out_bathy.parent.mkdir(parents=True, exist_ok=True)

    print("1) ETOPO 2022 GeoTIFF okunuyor...")
    etopo = tifffile.imread(args.tif)
    etopo = np.where(np.isfinite(etopo) & (etopo > -20000), etopo, 0.0).astype(np.float32)

    # --- terrain_atlas.png (4096x2704) ---
    w, h = 4096, 2704
    print(f"2) Arazi yukseklik dokusu uretiliyor ({w}x{h})...")
    elev, lon, lat = sample_etopo(etopo, w, h)
    coast = np.asarray(Image.open(coast_path).convert("L").resize((w, h), Image.BILINEAR), dtype=np.float32) / 255.0
    land_mask = coast > 0.10

    coast_ramp = np.clip(gaussian_filter(np.clip((coast - 0.15) / 0.70, 0.0, 1.0), sigma=2.2), 0.0, 1.0)
    land_m_smooth = gaussian_filter(np.maximum(elev, 0.0), sigma=args.height_sigma)
    r_ch = np.where(land_mask, np.clip((land_m_smooth / 8850.0) ** 0.78, 0.0, 1.0) * np.clip(coast_ramp * 1.15, 0.0, 1.0), 0.0)

    lat2d, lon2d = lat[:, None], lon[None, :]
    g_ch = (
        gauss2d(lon2d, lat2d, 10, 23, 22, 8.5, 1.15) + gauss2d(lon2d, lat2d, 46, 22, 9.5, 7.5, 1.05)
        + gauss2d(lon2d, lat2d, 58, 32, 8.5, 5.5, 0.85) + gauss2d(lon2d, lat2d, 62, 42, 10, 5.0, 0.80)
        + gauss2d(lon2d, lat2d, 34, 41, 6.0, 2.2, 0.45) + gauss2d(lon2d, lat2d, 84, 39, 9.0, 3.8, 0.95)
        + gauss2d(lon2d, lat2d, 104, 42, 13, 4.5, 0.90) + gauss2d(lon2d, lat2d, 71, 26, 4.5, 4.0, 0.80)
        + gauss2d(lon2d, lat2d, -112, 33, 8.0, 6.0, 0.85) + gauss2d(lon2d, lat2d, -70, -24, 3.0, 8.0, 0.85)
        + gauss2d(lon2d, lat2d, -67, -42, 4.5, 9.0, 0.65) + gauss2d(lon2d, lat2d, 18, -24, 6.0, 6.5, 0.85)
        + gauss2d(lon2d, lat2d, 132, -25, 14, 7.5, 1.05) + gauss2d(lon2d, lat2d, 47, 7, 5.0, 5.5, 0.72)
    )
    g_ch = np.where(land_mask, np.clip(g_ch, 0.0, 1.0) * (1.0 - np.clip((land_m_smooth - 2400.0) / 2200.0, 0.0, 0.85)), 0.0)

    b_ch = (
        gauss2d(lon2d, lat2d, 15, 51, 18, 9.0, 0.78) + gauss2d(lon2d, lat2d, 75, 60, 52, 8.0, 0.86)
        + gauss2d(lon2d, lat2d, -92, 53, 28, 7.5, 0.80) + gauss2d(lon2d, lat2d, -82, 36, 13, 7.5, 0.78)
        + gauss2d(lon2d, lat2d, -62, -4, 15, 9.5, 0.98) + gauss2d(lon2d, lat2d, 22, 0, 11, 7.5, 0.92)
        + gauss2d(lon2d, lat2d, 107, 6, 14, 11, 0.88) + gauss2d(lon2d, lat2d, 114, 30, 12, 8.5, 0.72)
        + gauss2d(lon2d, lat2d, 138, 37, 4.5, 6.0, 0.78) + gauss2d(lon2d, lat2d, 39, 41, 4.5, 1.5, 0.65)
        + gauss2d(lon2d, lat2d, 44, 42, 4.0, 1.6, 0.60) + gauss2d(lon2d, lat2d, 146, -30, 5.5, 8.5, 0.52)
        + gauss2d(lon2d, lat2d, 172, -42, 3.0, 4.5, 0.70) + gauss2d(lon2d, lat2d, 78, 16, 6.0, 8.0, 0.55)
    )
    b_ch = np.where(land_mask, np.clip(b_ch, 0.0, 1.0) * (1.0 - g_ch * 0.88) * (1.0 - np.clip((land_m_smooth - 2600.0) / 1800.0, 0.0, 0.9)), 0.0)

    snowline = np.interp(
        np.abs(lat2d),
        [0, 15, 30, 40, 46, 55, 65, 72, 90],
        [5100, 4900, 4400, 3500, 2750, 1950, 1000, 300, 0],
    ).astype(np.float32)
    greenland = gauss2d(lon2d, lat2d, -42, 72, 13, 8.0, 1.0)
    a_ch = np.maximum(
        np.clip((land_m_smooth - snowline) / 1100.0, 0.0, 1.0),
        greenland * np.clip((land_m_smooth - 400.0) / 800.0, 0.0, 1.0),
    )
    a_ch = np.where(land_mask, np.clip(a_ch, 0.0, 1.0), 0.0)

    rgba = np.stack([(c * 255.0 + 0.5).astype(np.uint8) for c in (r_ch, g_ch, b_ch, a_ch)], axis=-1)
    Image.fromarray(rgba, mode="RGBA").save(out_terrain, optimize=True)
    print(f"   Kaydedildi: {out_terrain} ({os.path.getsize(out_terrain)/(1024*1024):.2f} MB)")

    # --- bathy.png (2048x1352) ---
    bw, bh = 2048, 1352
    print(f"3) Batimetri dokusu uretiliyor ({bw}x{bh})...")
    belev, _, _ = sample_etopo(etopo, bw, bh)
    bcoast = np.asarray(Image.open(coast_path).convert("L").resize((bw, bh), Image.BILINEAR), dtype=np.float32) / 255.0
    depth_smooth = gaussian_filter(np.maximum(-belev, 0.0), sigma=args.bathy_sigma)
    bathy = np.where(bcoast < 0.72, np.clip((depth_smooth / 6200.0) ** 0.44, 0.0, 1.0), 0.0)
    Image.fromarray((bathy * 255.0 + 0.5).astype(np.uint8), mode="L").save(out_bathy, optimize=True)
    print(f"   Kaydedildi: {out_bathy} ({os.path.getsize(out_bathy)/1024:.1f} KB)")


if __name__ == "__main__":
    main()
