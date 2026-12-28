#!/usr/bin/env python3
"""Grand Strategy 1792 - Faz 23:
1) East Africa, Horn of Africa, Zanzibar & Mozambique 1792 historical fixes
   and new polities (PIDs 835..841).
2) Split huge single-province countries in South America (842..853),
   North America (854..862), Dutch East Indies & Afghanistan (863..866).

Strictly preserves ocean pixels (pid == 0). Uses smooth organic sine-warped
multi-vertex splits (no boxy straight rectangles).

Run tools/bake_map_sdf.py and tools/bake_borders_8k.py afterwards.
"""
import math
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import gaussian_filter

Image.MAX_IMAGE_PIXELS = None

ROOT = Path(__file__).resolve().parents[1]
MAP = ROOT / "src" / "Game.Godot" / "assets" / "map"
IDS_PATH = MAP / "clean" / "ids.png"

MY_TOP = 1.754944
MY_BOT = -1.095569


def lonlat_to_px(lon: float, lat: float, W: int, H: int) -> tuple[float, float]:
    my = 1.25 * math.log(math.tan(math.pi / 4.0 + 0.4 * math.radians(lat)))
    u = (lon + 180.0) / 360.0
    yw = (my - MY_TOP) / (MY_BOT - MY_TOP) * 5000.0
    v = (yw + 280.0) / 5280.0
    return u * W, v * H


def px_to_lonlat_grid(ix0: int, ix1: int, iy0: int, iy1: int, W: int, H: int):
    xs = np.arange(ix0, ix1, dtype=np.float32)
    ys = np.arange(iy0, iy1, dtype=np.float32)
    lon_1d = xs / W * 360.0 - 180.0
    v_1d = ys / H
    yw_1d = v_1d * 5280.0 - 280.0
    my_1d = MY_TOP + yw_1d / 5000.0 * (MY_BOT - MY_TOP)
    lat_1d = np.degrees(2.5 * (np.arctan(np.exp(0.8 * my_1d)) - math.pi / 4.0))
    return lon_1d[None, :], lat_1d[:, None]


def organic_warp_xy(pts: list[tuple[float, float]], W: int, H: int,
                    amp_deg: float = 0.22, freq: float = 0.35, seed: int = 0) -> list[tuple[float, float]]:
    """Convert polygon (lon, lat) vertices into organically wobbled pixel coordinates."""
    out = []
    n = len(pts)
    for i in range(n):
        x0, y0 = pts[i]
        x1, y1 = pts[(i + 1) % n]
        dist = math.hypot(x1 - x0, y1 - y0)
        steps = max(4, int(dist / 0.8))
        nx, ny = -(y1 - y0) / (dist + 1e-6), (x1 - x0) / (dist + 1e-6)
        for s in range(steps):
            t = s / steps
            lon = x0 + (x1 - x0) * t
            lat = y0 + (y1 - y0) * t
            # Fade wobble smoothly at vertices so corners stay tight
            env = math.sin(math.pi * t)
            w = (math.sin((lon * freq + lat * freq * 1.17 + seed) * 3.1) * 0.65 +
                 math.cos((lat * freq * 1.43 - lon * freq * 0.89 + seed * 1.7) * 5.2) * 0.35)
            lon_w = lon + nx * w * amp_deg * env
            lat_w = lat + ny * w * amp_deg * env
            out.append(lonlat_to_px(lon_w, lat_w, W, H))
    return out


def paint_poly(pid: np.ndarray, W: int, H: int, src_pids: set[int], dst_pid: int,
               poly_lonlat: list[tuple[float, float]], name: str,
               amp_deg: float = 0.22, seed: int = 1) -> int:
    """Paint dst_pid strictly where pid is in src_pids AND inside organic polygon."""
    pts_px = organic_warp_xy(poly_lonlat, W, H, amp_deg=amp_deg, seed=seed)
    xs = [p[0] for p in pts_px]
    ys = [p[1] for p in pts_px]
    ix0 = max(0, int(math.floor(min(xs))) - 2)
    ix1 = min(W, int(math.ceil(max(xs))) + 3)
    iy0 = max(0, int(math.floor(min(ys))) - 2)
    iy1 = min(H, int(math.ceil(max(ys))) + 3)
    if ix1 <= ix0 or iy1 <= iy0:
        print(f"  WARN {dst_pid} ({name}): empty bbox")
        return 0

    mask_im = Image.new("L", (ix1 - ix0, iy1 - iy0), 0)
    draw = ImageDraw.Draw(mask_im)
    shifted = [(x - ix0, y - iy0) for x, y in pts_px]
    draw.polygon(shifted, fill=255)
    pmask = np.array(mask_im) > 127

    sub = pid[iy0:iy1, ix0:ix1]
    src_mask = np.zeros_like(sub, dtype=bool)
    for sp in src_pids:
        src_mask |= (sub == sp)
    apply_mask = pmask & src_mask & (sub != 0)
    cnt = int(apply_mask.sum())
    if cnt > 0:
        sub[apply_mask] = dst_pid
    print(f"  {dst_pid:3d} ({name}): {cnt:,} px")
    return cnt


def main() -> None:
    print(f"Loading {IDS_PATH}...")
    rgb = np.array(Image.open(IDS_PATH).convert("RGB"))
    pid = rgb[:, :, 0].astype(np.int32) | (rgb[:, :, 1].astype(np.int32) << 8)
    H, W = pid.shape
    ocean_before = int((pid == 0).sum())
    print(f"Initial: {W}x{H}, unique PIDs={len(np.unique(pid))}, max PID={pid.max()}, ocean={ocean_before:,}")

    # =========================================================================
    # 1. EAST AFRICA, HORN OF AFRICA, ZANZIBAR & MOZAMBIQUE (1792)
    # =========================================================================
    print("\n[1] East Africa / Horn / Zanzibar / Mozambique...")

    # 835: Kilwa Sultanligi (Southern Tanzanian coast, split from Zanzibar 166)
    paint_poly(pid, W, H, {166, 1}, 835, [
        (38.0, -11.2), (41.5, -11.2), (41.5, -8.3), (38.8, -8.5), (38.1, -9.6),
    ], "Kilwa Sultanligi", amp_deg=0.14, seed=11)

    # 836: Geledi Sultanligi (Southern Somalia: Mogadishu, Marka, Barawa, Shabelle)
    # Takes over the southern Somali strip of Zanzibar 166 + inland unclaimed
    paint_poly(pid, W, H, {166, 1}, 836, [
        (41.2, -0.5), (42.8, -0.9), (45.8, 1.3), (47.8, 3.6),
        (47.2, 4.9), (44.0, 4.7), (42.4, 3.2), (41.4, 1.2),
    ], "Geledi Sultanligi", amp_deg=0.18, seed=12)

    # 837: Hobyo & Ajuuran (Central Somali coast & inland)
    paint_poly(pid, W, H, {166, 1}, 837, [
        (44.2, 4.6), (47.2, 4.8), (50.6, 6.2), (51.0, 8.8),
        (48.0, 8.9), (45.3, 7.6), (44.4, 6.1),
    ], "Hobyo ve Ajuuran", amp_deg=0.18, seed=13)

    # 838: Majeerteen Sultanligi (NE Horn / Puntland / Guardafui)
    paint_poly(pid, W, H, {166, 1}, 838, [
        (48.3, 8.8), (52.5, 8.8), (52.5, 12.6), (48.7, 12.0), (48.1, 10.2),
    ], "Majeerteen Sultanligi", amp_deg=0.16, seed=14)

    # 839: Warsangali Sultanligi (Northern Somali Gulf of Aden coast)
    paint_poly(pid, W, H, {166, 1}, 839, [
        (45.2, 9.0), (48.4, 8.9), (48.8, 11.9), (45.1, 11.2),
    ], "Warsangali Sultanligi", amp_deg=0.16, seed=15)

    # 840: Harar Emirligi (Inland between Ethiopia 169, Awsa 168 & Somali states)
    paint_poly(pid, W, H, {1}, 840, [
        (40.2, 6.8), (44.3, 6.5), (45.4, 9.1), (42.8, 9.8), (40.3, 9.1),
    ], "Harar Emirligi", amp_deg=0.18, seed=16)

    # Clean up any leftover northern tip of Zanzibar 166 above lat 0.0 -> Geledi (836)
    lon_g, lat_g = px_to_lonlat_grid(0, W, 0, H, W, H)
    # Use bounding box slice for speed
    x0, y0 = lonlat_to_px(40.0, 13.0, W, H)
    x1, y1 = lonlat_to_px(52.5, -0.5, W, H)
    ix0, ix1 = max(0, int(x0)), min(W, int(x1))
    iy0, iy1 = max(0, int(y0)), min(H, int(y1))
    sub = pid[iy0:iy1, ix0:ix1]
    _, lat_sub = px_to_lonlat_grid(ix0, ix1, iy0, iy1, W, H)
    stray_z = (sub == 166) & (lat_sub >= -0.3)
    cnt_sz = int(stray_z.sum())
    if cnt_sz > 0:
        sub[stray_z] = 836
        print(f"  CLEANUP Zanzibar stray north of 0.3S -> Geledi (836): {cnt_sz:,} px")

    # 165: Expand Portekiz Dogu Afrikasi (Mocambique & Nampula, North) along coast
    paint_poly(pid, W, H, {1}, 165, [
        (36.0, -18.3), (38.8, -18.1), (41.2, -16.8), (41.4, -10.6),
        (38.5, -10.8), (37.0, -13.5), (35.5, -16.0),
    ], "Portekiz Dogu Afrikasi - Mocambique (Kuzey)", amp_deg=0.18, seed=17)

    # 841: Portekiz Dogu Afrikasi - Sofala & Inhambane (South)
    paint_poly(pid, W, H, {1, 165}, 841, [
        (32.5, -24.6), (36.2, -24.4), (37.8, -21.0), (38.2, -18.0),
        (34.3, -18.1), (33.0, -20.8), (32.2, -23.0),
    ], "Portekiz Dogu Afrikasi - Sofala & Inhambane (Guney)", amp_deg=0.18, seed=18)

    # =========================================================================
    # 2. SOUTH AMERICA SINGLE-PROVINCE SPLITS
    # =========================================================================
    print("\n[2] South America single-province splits...")

    # Yeni Granada (66) -> 842 Venezuela, 843 Quito (Ecuador), 844 Panama
    paint_poly(pid, W, H, {66}, 842, [
        (-73.4, 12.6), (-59.5, 12.6), (-59.5, 1.0), (-67.0, 1.2),
        (-70.2, 5.2), (-72.2, 7.6), (-72.4, 10.2),
    ], "Yeni Granada - Karakas (Venezuela)", amp_deg=0.28, seed=21)

    paint_poly(pid, W, H, {66}, 843, [
        (-82.0, 1.4), (-75.2, 0.8), (-74.0, -5.5), (-82.0, -5.5),
    ], "Yeni Granada - Quito (Ekvador)", amp_deg=0.25, seed=22)

    paint_poly(pid, W, H, {66}, 844, [
        (-83.5, 10.2), (-77.2, 9.6), (-77.4, 6.8), (-83.5, 6.8),
    ], "Yeni Granada - Panama", amp_deg=0.18, seed=23)

    # Peru (74) -> 845 Trujillo (North), 846 Cuzco & Arequipa (South), 847 Sili (Santiago)
    paint_poly(pid, W, H, {74}, 845, [
        (-82.5, -2.5), (-72.0, -2.5), (-72.5, -8.8), (-82.5, -9.2),
    ], "Peru - Trujillo (Kuzey)", amp_deg=0.25, seed=24)

    paint_poly(pid, W, H, {74}, 846, [
        (-77.5, -13.6), (-68.5, -13.2), (-68.0, -23.5), (-74.5, -23.5), (-77.5, -17.5),
    ], "Peru - Cuzco & Arequipa (Guney)", amp_deg=0.25, seed=25)

    paint_poly(pid, W, H, {74}, 847, [
        (-76.5, -22.8), (-66.5, -22.8), (-66.5, -43.0), (-76.5, -43.0),
    ], "Sili Genel Kaptanligi (Santiago)", amp_deg=0.22, seed=26)

    # Brezilya (68) -> 848 Bahia, 849 Sao Paulo & Guney, 850 Mato Grosso & Goias
    paint_poly(pid, W, H, {68}, 848, [
        (-46.8, -8.5), (-34.0, -8.5), (-34.0, -17.2), (-44.5, -17.5), (-46.8, -14.2),
    ], "Brezilya - Bahia (Salvador)", amp_deg=0.30, seed=27)

    paint_poly(pid, W, H, {68}, 849, [
        (-56.0, -22.2), (-44.8, -22.8), (-44.8, -34.5), (-56.5, -34.5),
    ], "Brezilya - Sao Paulo & Rio Grande", amp_deg=0.28, seed=28)

    paint_poly(pid, W, H, {68}, 850, [
        (-74.0, -5.0), (-47.0, -6.5), (-46.5, -21.0), (-58.0, -22.5), (-74.0, -15.0),
    ], "Brezilya - Mato Grosso & Goias", amp_deg=0.32, seed=29)

    # Rio de la Plata (73) -> 851 Tucuman & Mendoza (West)
    paint_poly(pid, W, H, {73}, 851, [
        (-71.0, -25.0), (-62.8, -25.0), (-63.2, -37.0), (-71.0, -37.0),
    ], "Rio de la Plata - Tucuman & Mendoza", amp_deg=0.26, seed=30)

    # Tehuelce (759) -> 852 Guney Patagonya (Santa Cruz)
    paint_poly(pid, W, H, {759}, 852, [
        (-74.5, -45.0), (-62.0, -45.0), (-62.0, -54.0), (-74.5, -54.0),
    ], "Tehuelce - Guney Patagonya (Santa Cruz)", amp_deg=0.25, seed=31)

    # Mapuche (758) -> 853 Bati Patagonya (Aysen)
    paint_poly(pid, W, H, {758}, 853, [
        (-77.5, -43.5), (-68.5, -43.5), (-68.5, -54.0), (-77.5, -54.0),
    ], "Mapuche - Bati Patagonya (Aysen)", amp_deg=0.24, seed=32)

    # =========================================================================
    # 3. NORTH AMERICA SINGLE-PROVINCE SPLITS
    # =========================================================================
    print("\n[3] North America single-province splits...")

    # Quebec (199) -> 854 Yukari Kanada (Ontario), 855 New Brunswick & Gaspe
    paint_poly(pid, W, H, {199}, 854, [
        (-92.0, 52.0), (-74.8, 52.0), (-74.6, 41.5), (-92.0, 41.5),
    ], "Quebec - Yukari Kanada (Ontario)", amp_deg=0.28, seed=41)

    paint_poly(pid, W, H, {199}, 855, [
        (-69.2, 49.5), (-61.0, 49.5), (-61.0, 43.5), (-69.2, 44.5),
    ], "Quebec - New Brunswick & Gaspe", amp_deg=0.22, seed=42)

    # Rupert Topragi (770) -> 856 Ungava & Dogu Hudson
    paint_poly(pid, W, H, {770}, 856, [
        (-81.5, 64.0), (-54.0, 64.0), (-54.0, 49.5), (-79.5, 49.5),
    ], "Rupert Topragi - Ungava & Dogu Hudson", amp_deg=0.32, seed=43)

    # Rupert Topragi Bati (210) -> 857 Yeni Kaledonya (BC)
    paint_poly(pid, W, H, {210}, 857, [
        (-142.0, 64.0), (-110.0, 64.0), (-110.0, 49.2), (-142.0, 49.2),
    ], "Rupert Topragi - Yeni Kaledonya (BC)", amp_deg=0.32, seed=44)

    # Luisiana (223) -> 858 Yukari Luisiana (Arkansas & Natchez)
    paint_poly(pid, W, H, {223}, 858, [
        (-98.0, 40.5), (-87.0, 40.5), (-87.0, 32.0), (-98.0, 32.0),
    ], "Luisiana - Yukari Luisiana (Arkansas)", amp_deg=0.22, seed=45)

    # Yeni Ispanya (769) -> 859 Kaliforniya (Alta & Baja), 860 Sonora & Chihuahua
    paint_poly(pid, W, H, {769}, 859, [
        (-125.5, 43.0), (-113.5, 43.0), (-108.5, 22.0), (-125.5, 22.0),
    ], "Yeni Ispanya - Kaliforniya", amp_deg=0.24, seed=46)

    paint_poly(pid, W, H, {769}, 860, [
        (-114.2, 37.0), (-104.2, 37.0), (-103.8, 22.5), (-114.2, 22.5),
    ], "Yeni Ispanya - Sonora & Chihuahua", amp_deg=0.26, seed=47)

    # Yeni Ispanya (132) -> 861 Yucatan & Tabasco, 862 Guatemala (Orta Amerika)
    paint_poly(pid, W, H, {132}, 861, [
        (-93.2, 22.5), (-86.0, 22.5), (-86.0, 17.5), (-93.2, 17.5),
    ], "Yeni Ispanya - Yucatan & Tabasco", amp_deg=0.20, seed=48)

    paint_poly(pid, W, H, {132}, 862, [
        (-93.5, 17.8), (-81.5, 17.8), (-81.5, 7.5), (-93.5, 7.5),
    ], "Yeni Ispanya - Guatemala (Orta Amerika)", amp_deg=0.20, seed=49)

    # =========================================================================
    # 4. BONUS: DUTCH EAST INDIES (76) & AFGHANISTAN (129)
    # =========================================================================
    print("\n[4] Dutch East Indies & Afghanistan splits...")

    paint_poly(pid, W, H, {76}, 863, [
        (94.5, 6.5), (106.5, 6.5), (106.5, -6.2), (94.5, -6.2),
    ], "Hollanda Dogu Hint - Sumatra", amp_deg=0.15, seed=51)

    paint_poly(pid, W, H, {76}, 864, [
        (108.0, 7.5), (119.5, 7.5), (119.5, -4.5), (108.0, -4.5),
    ], "Hollanda Dogu Hint - Kalimantan (Borneo)", amp_deg=0.15, seed=52)

    paint_poly(pid, W, H, {76}, 865, [
        (118.2, 5.5), (141.5, 5.5), (141.5, -10.5), (118.2, -10.5),
    ], "Hollanda Dogu Hint - Sulawesi & Moluklar", amp_deg=0.15, seed=53)

    # Afganistan (Durrani) (129) -> 866 Herat & Kandahar (West/South)
    paint_poly(pid, W, H, {129}, 866, [
        (59.5, 38.0), (66.5, 38.0), (66.8, 28.0), (59.5, 28.0),
    ], "Afganistan (Durrani) - Herat & Kandahar", amp_deg=0.28, seed=54)

    # Verify ocean pixels untouched
    ocean_after = int((pid == 0).sum())
    assert ocean_after == ocean_before, f"Ocean changed! {ocean_before} -> {ocean_after}"

    out_rgb = np.zeros_like(rgb)
    out_rgb[:, :, 0] = (pid & 0xFF).astype(np.uint8)
    out_rgb[:, :, 1] = ((pid >> 8) & 0xFF).astype(np.uint8)
    out_rgb[:, :, 2] = 0
    Image.fromarray(out_rgb, mode="RGB").save(IDS_PATH, optimize=False)
    print(f"\nSaved {IDS_PATH}: unique PIDs={len(np.unique(pid))}, max PID={pid.max()}, ocean delta=0")


if __name__ == "__main__":
    main()
