#!/usr/bin/env python3
"""Grand Strategy 1792 - World Small Islands & Archipelagos Baker (Faz 22).

1) Assigns existing unclaimed (PID 1) islands to their historical 1792 polities:
   808 Hawaii Kralligi, 809 Fiji Seflikleri, 810 Yeni Kaledonya (Kanak),
   811 Samoa, 812 Tonga, 813 Fransa: Kerguelen, 814 Ispanya: Kanarya Adalari

2) Sculpts 20 missing iconic small archipelagos/islands directly into ids.png
   (strictly onto ocean pixels pid == 0) + subtle volcanic/hill elevation into terrain_atlas.png:
   815 Komorlar (Comoros)
   816 Portekiz: Cape Verde (Yesil Burun)
   817 Portekiz: Azor Adalari
   818 Portekiz: Madeira
   819 Portekiz: Sao Tome ve Principe
   820 Fransa: Mauritius (Ile de France)
   821 Fransa: Reunion (Ile Bourbon)
   822 Fransa: Seyseller
   823 Sokotra (Mahra Sultanligi)
   824 Maldivler Sultanligi
   825 Andaman ve Nikobar Adalari
   826 Buyuk Britanya: St. Helena
   827 Buyuk Britanya: Bermuda
   828 Ispanya: Galapagos
   829 Tahiti Kralligi (Pomare)
   830 Vanuatu
   831 Solomon Adalari
   832 Danimarka-Norvec: Faroe Adalari
   833 Guney Georgia
   834 Tristan da Cunha

Run tools/bake_map_sdf.py and tools/bake_borders_8k.py afterwards.
"""
import math
from pathlib import Path

import numpy as np
from PIL import Image

Image.MAX_IMAGE_PIXELS = None

ROOT = Path(__file__).resolve().parents[1]
MAP = ROOT / "src" / "Game.Godot" / "assets" / "map"
IDS_PATH = MAP / "clean" / "ids.png"
TERR_PATH = MAP / "gpu" / "terrain_atlas.png"

MY_TOP = 1.754944
MY_BOT = -1.095569


def lonlat_to_px(lon: float, lat: float, W: int, H: int) -> tuple[float, float]:
    my = 1.25 * math.log(math.tan(math.pi / 4.0 + 0.4 * math.radians(lat)))
    u = (lon + 180.0) / 360.0
    yw = (my - MY_TOP) / (MY_BOT - MY_TOP) * 5000.0
    v = (yw + 280.0) / 5280.0
    return u * W, v * H


def claim_existing(pid: np.ndarray, W: int, H: int, dst_pid: int,
                   lon_min: float, lon_max: float, lat_min: float, lat_max: float,
                   name: str) -> None:
    x0, y0 = lonlat_to_px(lon_min, lat_max, W, H)
    x1, y1 = lonlat_to_px(lon_max, lat_min, W, H)
    ix0, ix1 = max(0, int(x0)), min(W, int(x1))
    iy0, iy1 = max(0, int(y0)), min(H, int(y1))
    sub = pid[iy0:iy1, ix0:ix1]
    m = sub == 1
    cnt = int(m.sum())
    if cnt > 0:
        sub[m] = dst_pid
    print(f"  CLAIM {dst_pid} ({name}): {cnt:,} px")


def sculpt_island(pid: np.ndarray, terr: np.ndarray, W: int, H: int, tW: int, tH: int,
                  dst_pid: int, lobes: list[tuple[float, float, float, float, float]],
                  elev_peak: int, biome_rgb: tuple[int, int, int], name: str) -> None:
    """lobes: list of (lon, lat, rx_px, ry_px, angle_deg) at 8K ids.png scale."""
    total_px = 0
    for idx, (lo, la, rx, ry, ang_deg) in enumerate(lobes):
        cx, cy = lonlat_to_px(lo, la, W, H)
        pad = int(max(rx, ry) * 1.45) + 4
        x0, x1 = max(0, int(cx - pad)), min(W, int(cx + pad))
        y0, y1 = max(0, int(cy - pad)), min(H, int(cy + pad))
        if x1 <= x0 or y1 <= y0:
            continue
        yy, xx = np.mgrid[y0:y1, x0:x1]
        dx = xx - cx
        dy = yy - cy
        a = math.radians(ang_deg)
        ca, sa = math.cos(a), math.sin(a)
        u = (dx * ca + dy * sa) / max(rx, 0.5)
        v = (-dx * sa + dy * ca) / max(ry, 0.5)
        r = np.sqrt(u * u + v * v)
        # Organic coastline wobble unique per lobe
        th = np.arctan2(v, u)
        phase = dst_pid * 0.7 + idx * 1.9
        wobble = (
            0.14 * np.sin(th * 3.0 + phase)
            + 0.08 * np.sin(th * 5.0 - phase * 1.3)
            + 0.05 * np.cos(th * 7.0 + phase * 0.7)
        )
        mask_raw = r <= (1.0 + wobble)
        sub_pid = pid[y0:y1, x0:x1]
        mask = mask_raw & (sub_pid == 0)
        if not mask.any():
            continue
        sub_pid[mask] = dst_pid
        total_px += int(mask.sum())

        # Paint matching gentle volcanic elevation into terrain_atlas.png (4K)
        tx0, tx1 = max(0, int(x0 * tW / W)), min(tW, int(math.ceil(x1 * tW / W)))
        ty0, ty1 = max(0, int(y0 * tH / H)), min(tH, int(math.ceil(y1 * tH / H)))
        if tx1 > tx0 and ty1 > ty0:
            tyy, txx = np.mgrid[ty0:ty1, tx0:tx1]
            tdx = (txx * (W / tW)) - cx
            tdy = (tyy * (H / tH)) - cy
            tu = (tdx * ca + tdy * sa) / max(rx, 0.5)
            tv = (-tdx * sa + tdy * ca) / max(ry, 0.5)
            tr = np.sqrt(tu * tu + tv * tv)
            tth = np.arctan2(tv, tu)
            twob = (
                0.14 * np.sin(tth * 3.0 + phase)
                + 0.08 * np.sin(tth * 5.0 - phase * 1.3)
                + 0.05 * np.cos(tth * 7.0 + phase * 0.7)
            )
            t_in = tr <= (1.08 + twob)
            if t_in.any():
                prof = np.clip(1.0 - (tr / np.maximum(1.0 + twob, 0.25)), 0.0, 1.0)
                ev = np.round((prof ** 0.75) * elev_peak).astype(np.uint8)
                tsub = terr[ty0:ty1, tx0:tx1]
                tsub[t_in, 0] = np.maximum(tsub[t_in, 0], ev[t_in])
                tsub[t_in, 1] = np.where(tsub[t_in, 1] < 10, biome_rgb[0], tsub[t_in, 1])
                tsub[t_in, 2] = np.where(tsub[t_in, 2] < 10, biome_rgb[1], tsub[t_in, 2])
                tsub[t_in, 3] = np.maximum(tsub[t_in, 3], np.uint8(255))

    print(f"  SCULPT {dst_pid} ({name}): {total_px:,} px ({len(lobes)} islands)")


def main() -> None:
    print(f"Loading {IDS_PATH} and {TERR_PATH}...")
    rgb = np.array(Image.open(IDS_PATH).convert("RGB"))
    pid = rgb[:, :, 0].astype(np.int32) | (rgb[:, :, 1].astype(np.int32) << 8)
    H, W = pid.shape

    terr = np.array(Image.open(TERR_PATH).convert("RGBA"))
    tH, tW = terr.shape[:2]

    print("\n1) Claiming existing unclaimed (PID 1) islands...")
    claim_existing(pid, W, H, 808, -160.5, -154.0, 18.5, 22.8, "Hawaii Kralligi")
    claim_existing(pid, W, H, 809, 176.5, 180.0, -19.5, -16.0, "Fiji Seflikleri")
    claim_existing(pid, W, H, 810, 163.5, 168.5, -23.0, -19.5, "Yeni Kaledonya (Kanak)")
    claim_existing(pid, W, H, 811, -173.5, -171.0, -14.5, -13.2, "Samoa")
    claim_existing(pid, W, H, 812, -176.2, -174.0, -22.2, -19.8, "Tonga")
    claim_existing(pid, W, H, 813, 68.0, 71.0, -50.2, -48.2, "Fransa: Kerguelen Adalari")
    claim_existing(pid, W, H, 814, -18.5, -13.2, 27.3, 29.6, "Ispanya: Kanarya Adalari")

    print("\n2) Sculpting 20 missing world small islands & archipelagos...")
    TROP = (64, 128)
    TEMP = (84, 118)
    COLD = (118, 126)

    # 815: Komorlar (Comoros) - Grande Comore, Moheli, Anjouan, Mayotte
    sculpt_island(pid, terr, W, H, tW, tH, 815, [
        (43.35, -11.65, 8.5, 15.0, -18),
        (43.75, -12.30, 7.0, 5.0, 12),
        (44.45, -12.22, 8.0, 6.5, -35),
        (45.15, -12.82, 6.8, 10.5, 8),
    ], 42, (*TROP, 0), "Komorlar (Comoros)")

    # 816: Cape Verde (Yesil Burun) - Barlavento & Sotavento
    sculpt_island(pid, terr, W, H, tW, tH, 816, [
        (-25.15, 17.05, 8.5, 5.8, -22),  # Santo Antao
        (-24.98, 16.85, 6.0, 4.5, 10),   # Sao Vicente
        (-24.30, 16.58, 7.5, 4.5, 5),    # Sao Nicolau
        (-22.92, 16.72, 5.2, 8.5, 4),    # Sal
        (-22.80, 16.10, 7.8, 7.0, -10),  # Boa Vista
        (-23.62, 15.08, 9.5, 12.5, -15), # Santiago
        (-24.35, 14.95, 7.5, 7.5, 0),    # Fogo
        (-23.18, 15.22, 5.5, 6.5, 12),   # Maio
    ], 44, (*TROP, 0), "Portekiz: Cape Verde")

    # 817: Azor Adalari (Azores)
    sculpt_island(pid, terr, W, H, tW, tH, 817, [
        (-25.48, 37.78, 12.5, 5.5, -12), # Sao Miguel
        (-27.22, 38.72, 8.5, 5.8, 10),   # Terceira
        (-28.32, 38.48, 9.0, 4.8, -5),   # Pico
        (-28.72, 38.58, 6.2, 4.5, 15),   # Faial
        (-25.08, 36.98, 5.2, 4.2, 0),    # Santa Maria
        (-28.05, 39.06, 5.5, 4.0, -25),  # Graciosa
    ], 46, (*TEMP, 0), "Portekiz: Azor Adalari")

    # 818: Madeira
    sculpt_island(pid, terr, W, H, tW, tH, 818, [
        (-16.95, 32.75, 13.0, 6.8, -14),
        (-16.33, 33.07, 5.5, 4.2, 22),
    ], 45, (*TEMP, 0), "Portekiz: Madeira")

    # 819: Sao Tome ve Principe
    sculpt_island(pid, terr, W, H, tW, tH, 819, [
        (6.61, 0.25, 8.5, 11.5, 15),
        (7.38, 1.62, 6.0, 6.5, -12),
    ], 44, (*TROP, 0), "Portekiz: Sao Tome ve Principe")

    # 820: Mauritius (Ile de France)
    sculpt_island(pid, terr, W, H, tW, tH, 820, [
        (57.55, -20.25, 11.0, 13.5, 10),
        (63.42, -19.72, 5.8, 4.2, -15), # Rodrigues
    ], 40, (*TROP, 0), "Fransa: Mauritius")

    # 821: Reunion (Ile Bourbon)
    sculpt_island(pid, terr, W, H, tW, tH, 821, [
        (55.53, -21.12, 12.5, 11.0, -20),
    ], 50, (*TROP, 0), "Fransa: Reunion")

    # 822: Seyseller (Seychelles)
    sculpt_island(pid, terr, W, H, tW, tH, 822, [
        (55.45, -4.68, 6.5, 9.5, -18), # Mahe
        (55.72, -4.32, 5.0, 4.0, 28),  # Praslin
        (55.83, -4.36, 3.8, 3.8, 0),   # La Digue
    ], 34, (*TROP, 0), "Fransa: Seyseller")

    # 823: Sokotra (Mahra Sultanligi)
    sculpt_island(pid, terr, W, H, tW, tH, 823, [
        (53.90, 12.50, 22.0, 9.5, 6),
    ], 42, (*TEMP, 0), "Sokotra (Mahra Sultanligi)")

    # 824: Maldivler Sultanligi
    sculpt_island(pid, terr, W, H, tW, tH, 824, [
        (73.02, 6.35, 4.8, 8.5, 8),
        (72.95, 5.15, 5.2, 8.0, -6),
        (73.45, 4.18, 5.5, 9.0, 4),
        (72.92, 3.15, 5.0, 7.5, -10),
        (73.45, 1.95, 4.8, 7.8, 6),
        (73.12, 0.48, 5.5, 7.0, 0),
        (73.10, -0.62, 4.2, 4.2, 12),
    ], 22, (*TROP, 0), "Maldivler Sultanligi")

    # 825: Andaman ve Nikobar Adalari
    sculpt_island(pid, terr, W, H, tW, tH, 825, [
        (92.92, 13.15, 7.5, 17.5, 10),  # North Andaman
        (92.82, 12.45, 8.5, 19.0, 8),   # Middle Andaman
        (92.72, 11.75, 7.5, 16.5, 12),  # South Andaman
        (92.52, 10.75, 6.5, 11.0, 5),   # Little Andaman
        (92.75, 9.18, 5.2, 5.8, 0),     # Car Nicobar
        (93.80, 7.02, 7.2, 13.0, -14),  # Great Nicobar
    ], 36, (*TROP, 0), "Andaman ve Nikobar Adalari")

    # 826: St. Helena
    sculpt_island(pid, terr, W, H, tW, tH, 826, [
        (-5.70, -15.96, 6.5, 5.2, -15),
    ], 36, (*TEMP, 0), "Buyuk Britanya: St. Helena")

    # 827: Bermuda
    sculpt_island(pid, terr, W, H, tW, tH, 827, [
        (-64.75, 32.31, 7.5, 4.2, -28),
    ], 24, (*TROP, 0), "Buyuk Britanya: Bermuda")

    # 828: Galapagos
    sculpt_island(pid, terr, W, H, tW, tH, 828, [
        (-91.15, -0.45, 9.5, 19.5, -18), # Isabela
        (-91.55, -0.38, 6.5, 6.5, 12),   # Fernandina
        (-90.35, -0.62, 7.2, 6.5, 5),    # Santa Cruz
        (-90.75, -0.22, 6.2, 5.0, -25),  # Santiago
        (-89.45, -0.85, 7.8, 4.8, -32),  # San Cristobal
    ], 42, (*TEMP, 0), "Ispanya: Galapagos")

    # 829: Tahiti Kralligi (Pomare)
    sculpt_island(pid, terr, W, H, tW, tH, 829, [
        (-149.45, -17.65, 10.5, 8.2, -25), # Tahiti
        (-149.85, -17.53, 5.2, 4.2, 10),   # Moorea
        (-151.45, -16.75, 4.8, 4.5, -12),  # Raiatea
    ], 46, (*TROP, 0), "Tahiti Kralligi (Pomare)")

    # 830: Vanuatu
    sculpt_island(pid, terr, W, H, tW, tH, 830, [
        (166.95, -15.25, 9.5, 16.5, -18), # Espiritu Santo
        (167.45, -16.25, 7.5, 14.0, -24), # Malekula
        (168.38, -17.72, 7.5, 6.5, 12),   # Efate
        (169.08, -18.82, 6.5, 8.5, -15),  # Erromango
        (169.35, -19.55, 6.5, 6.2, 5),    # Tanna
    ], 40, (*TROP, 0), "Vanuatu")

    # 831: Solomon Adalari
    sculpt_island(pid, terr, W, H, tW, tH, 831, [
        (155.35, -6.22, 10.5, 15.5, -35), # Bougainville
        (156.95, -7.08, 12.5, 6.5, -32),  # Choiseul
        (157.65, -8.25, 11.5, 6.5, -30),  # New Georgia
        (159.15, -7.95, 13.5, 5.5, -36),  # Santa Isabel
        (160.15, -9.55, 14.5, 7.5, -28),  # Guadalcanal
        (160.95, -8.98, 13.5, 6.5, -34),  # Malaita
        (161.85, -10.55, 11.5, 5.5, -28), # Makira
    ], 44, (*TROP, 0), "Solomon Adalari")

    # 832: Faroe Adalari
    sculpt_island(pid, terr, W, H, tW, tH, 832, [
        (-6.98, 62.12, 8.5, 13.5, -22),
        (-6.68, 62.18, 6.5, 11.0, -18),
        (-6.80, 61.55, 6.0, 9.5, -20),
    ], 40, (*COLD, 0), "Danimarka-Norvec: Faroe Adalari")

    # 833: Guney Georgia
    sculpt_island(pid, terr, W, H, tW, tH, 833, [
        (-36.50, -54.42, 24.0, 8.5, -32),
    ], 46, (*COLD, 0), "Guney Georgia")

    # 834: Tristan da Cunha
    sculpt_island(pid, terr, W, H, tW, tH, 834, [
        (-12.28, -37.10, 6.8, 6.5, 0),
    ], 42, (*COLD, 0), "Tristan da Cunha")

    # Write updated ids.png & terrain_atlas.png
    out_rgb = np.zeros_like(rgb)
    out_rgb[:, :, 0] = (pid & 0xFF).astype(np.uint8)
    out_rgb[:, :, 1] = ((pid >> 8) & 0xFF).astype(np.uint8)
    out_rgb[:, :, 2] = 0
    Image.fromarray(out_rgb, mode="RGB").save(IDS_PATH, optimize=False)
    Image.fromarray(terr, mode="RGBA").save(TERR_PATH, optimize=False)
    print(f"\nSaved {IDS_PATH} (unique PIDs: {len(np.unique(pid))}, max PID: {pid.max()})")
    print(f"Saved {TERR_PATH}")


if __name__ == "__main__":
    main()
