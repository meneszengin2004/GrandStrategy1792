#!/usr/bin/env python3
"""Grand Strategy 1792 - Global 1792 Map Audit Fixes & Historical States (Faz 20).

Applies verified cross-sea island splits, stray-fragment cleanups, and adds missing
1792 historical polities directly to src/Game.Godot/assets/map/clean/ids.png:

  Cross-sea / disconnected fixes:
    - PID  60 (Malay Sultanliklari) Borneo half -> PID  75 (Brunei)
    - PID 183 (Hive Hanligi) stray 38 px Caspian tip -> PID 1 (unclaimed/steppe)
    - PID 665 (Guangdong) Taiwan island -> PID 795 (Qing Hanedani - Tayvan / Formosa)
    - PID 199 (Quebec) Newfoundland -> PID 796 (Buyuk Britanya - Newfoundland)
    - PID 631 (Gotaland) Rugen/Pomerania -> PID 797 (Isvec Kralligi - Isvec Pomeranyasi)
    - PID 670 (Yunnan) western Tibet belt -> PID 798 (Qing Hanedani - Guney Tibet & Lhasa)
    - PID  37 (Tohoku) Hokkaido -> PID 799 (Ainu / Ezo - Hokkaido)
    - PID 776 (Heilongjiang) Sakhalin -> PID 800 (Qing Hanedani - Sahalin / Kuyi)
    - PID 771 (Lena) Kuril Islands -> PID 801 (Rus Imparatorlugu - Kuril Adalari)
    - PID  73 (Rio de la Plata) Falklands -> PID 802 (Ispanya Kralligi - Malvinas / Falkland)
    - PID  74 (Peru) Chiloe -> PID 803 (Ispanya Kralligi - Chiloe)
    - PID 751 (Kuba) Hispaniola east -> PID 804 (Ispanya Kralligi - Santo Domingo)
    - PID 750 (British West Indies) Belize -> PID 805 (Buyuk Britanya - Belize)
    - PID 750 (British West Indies) Mosquito Coast -> PID 806 (Miskito Kralligi)

  New 1792 independent kingdom:
    - PID 807: Butan Kralligi (Punakha / Thimphu)

Zero sea pixels (pid == 0) are ever modified.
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


def lon_lat_mask(pid, lon1d, lat1d, src_pid: int, lon_min, lon_max, lat_min, lat_max):
    x0 = int(np.searchsorted(lon1d, lon_min))
    x1 = int(np.searchsorted(lon1d, lon_max))
    y0 = int(np.searchsorted(-lat1d, -lat_max))
    y1 = int(np.searchsorted(-lat1d, -lat_min))
    sub = pid[y0:y1, x0:x1]
    return (y0, y1, x0, x1), (sub == src_pid)


def reassign_box(pid, lon1d, lat1d, src_pid: int, dst_pid: int,
                 lon_min, lon_max, lat_min, lat_max, desc: str):
    (y0, y1, x0, x1), m = lon_lat_mask(pid, lon1d, lat1d, src_pid, lon_min, lon_max, lat_min, lat_max)
    cnt = int(m.sum())
    if cnt == 0:
        print(f"  WARN: {desc} matched 0 px (skipped)")
        return
    pid[y0:y1, x0:x1][m] = dst_pid
    print(f"  PID {src_pid:3d} -> {dst_pid:3d} ({desc}): {cnt:,} px")


def point_in_poly(lon: np.ndarray, lat: np.ndarray, poly: list[tuple[float, float]]) -> np.ndarray:
    inside = np.zeros(lon.shape, dtype=bool)
    n = len(poly)
    px, py = poly[n - 1]
    for i in range(n):
        qx, qy = poly[i]
        cond = (py > lat) != (qy > lat)
        denom = (qy - py) if (qy != py) else 1e-12
        x_int = (qx - px) * (lat - py) / denom + px
        inside ^= cond & (lon < x_int)
        px, py = qx, qy
    return inside


def main() -> None:
    print(f"Loading {IDS_PATH}...")
    rgb = np.array(Image.open(IDS_PATH).convert("RGB"))
    pid = rgb[:, :, 0].astype(np.int32) | (rgb[:, :, 1].astype(np.int32) << 8)
    H, W = pid.shape
    orig_sea = int((pid == 0).sum())
    lon, lat = uv_grid_to_lonlat(H, W)

    print("\nApplying Faz 20 global 1792 map fixes & historical states...")

    # 1) Malay Sultanliklari (60) Borneo half -> existing Brunei (75)
    reassign_box(pid, lon, lat, 60, 75, 108.0, 120.0, -4.0, 8.0, "Borneo -> Brunei")

    # 2) Hive Hanligi (183) stray Caspian west coast fragment -> PID 1 (unclaimed)
    # 2) Hive Hanligi (183): ONLY remove isolated tiny stray fragments (<100 px)
    _m183 = pid == 183
    _lbl183, _n183 = label(_m183)
    _sz183 = np.bincount(_lbl183.ravel()); _sz183[0] = 0
    _rm183 = 0
    for _k in range(1, _n183 + 1):
        if _sz183[_k] < 100:
            pid[_lbl183 == _k] = 1
            _rm183 += int(_sz183[_k])
    print(f"  PID 183 -> 1 (Hive isolated stray fragments <100px): {_rm183:,} px")

    # 3) Taiwan (Formosa) off Guangdong (665) -> 795
    reassign_box(pid, lon, lat, 665, 795, 119.5, 123.0, 21.5, 26.0, "Qing: Tayvan (Formosa)")

    # 4) Newfoundland off Quebec (199) -> 796
    # 4) Newfoundland island off Quebec (199) -> 796 (connected island component only, leaves Labrador intact)
    _m199 = pid == 199
    _lbl199, _n199 = label(_m199)
    _sz199 = np.bincount(_lbl199.ravel()); _sz199[0] = 0
    _order199 = np.argsort(_sz199)[::-1]
    if len(_order199) > 1 and _sz199[_order199[1]] > 5000:
        pid[_lbl199 == _order199[1]] = 796
        print(f"  PID 199 -> 796 (Britanya: Newfoundland island): {int(_sz199[_order199[1]]):,} px")

    # 5) Swedish Pomerania (Rugen/Vorpommern) off Gotaland (631) -> 797
    reassign_box(pid, lon, lat, 631, 797, 11.5, 15.0, 53.2, 55.0, "Isvec: Isvec Pomeranyasi")

    # 6) Southern Tibet / Lhasa off Yunnan (670) -> 798
    reassign_box(pid, lon, lat, 670, 798, 84.0, 97.45, 26.0, 30.2, "Qing: Guney Tibet & Lhasa")

    # 7) Hokkaido (Ezo / Ainu) off Tohoku (37) -> 799
    reassign_box(pid, lon, lat, 37, 799, 139.0, 146.5, 41.3, 46.0, "Ainu (Ezo): Hokkaido")

    # 8) Sakhalin Island off Heilongjiang (776) -> 800
    reassign_box(pid, lon, lat, 776, 800, 141.2, 145.5, 45.5, 55.0, "Qing: Sahalin (Kuyi)")

    # 9) Kuril Islands off Lena/Siberia (771) -> 801
    reassign_box(pid, lon, lat, 771, 801, 144.0, 156.5, 43.0, 51.0, "Rusya: Kuril Adalari")

    # 10) Malvinas (Falkland) off Rio de la Plata (73) -> 802
    reassign_box(pid, lon, lat, 73, 802, -62.0, -56.5, -53.2, -50.5, "Ispanya: Malvinas (Falkland)")

    # 11) Chiloe off Peru (74) -> 803
    reassign_box(pid, lon, lat, 74, 803, -76.5, -70.0, -45.5, -38.5, "Ispanya: Chiloe")

    # 12) Santo Domingo (Hispaniola east) off Cuba (751) -> 804
    reassign_box(pid, lon, lat, 751, 804, -72.0, -67.5, 17.2, 20.5, "Ispanya: Santo Domingo")

    # 13) Belize off British West Indies (750) -> 805
    reassign_box(pid, lon, lat, 750, 805, -90.5, -86.5, 15.5, 19.0, "Britanya: Belize")

    # 14) Miskito Kingdom off British West Indies (750) -> 806
    reassign_box(pid, lon, lat, 750, 806, -86.0, -82.0, 11.0, 15.8, "Miskito Kralligi")

    # 15) Butan Kralligi (Punakha / Thimphu) - organic Himalayan polygon from 798 & 130
    x0 = int(np.searchsorted(lon, 88.2))
    x1 = int(np.searchsorted(lon, 92.6))
    y0 = int(np.searchsorted(-lat, -28.6))
    y1 = int(np.searchsorted(-lat, -26.4))
    lon_s = np.broadcast_to(lon[x0:x1][None, :], (y1 - y0, x1 - x0))
    lat_s = np.broadcast_to(lat[y0:y1][:, None], (y1 - y0, x1 - x0))
    wlon = lon_s + 0.06 * np.sin(lat_s * 5.2 + lon_s * 2.1)
    wlat = lat_s + 0.06 * np.cos(lon_s * 4.7 - lat_s * 2.5)
    poly_bhutan = [
        (88.75, 27.15), (89.10, 27.95), (90.25, 28.22), (91.65, 27.92),
        (92.15, 27.25), (91.60, 26.78), (89.95, 26.72), (88.90, 26.85),
    ]
    sub = pid[y0:y1, x0:x1]
    m_bhu = np.isin(sub, [798, 130, 1]) & point_in_poly(wlon, wlat, poly_bhutan)
    cnt_bhu = int(m_bhu.sum())
    if cnt_bhu > 0:
        sub[m_bhu] = 807
        print(f"  NEW PID 807 (Butan Kralligi - Punakha): {cnt_bhu:,} px")

    # Safety assertion: zero sea pixels modified!
    assert int((pid == 0).sum()) == orig_sea, "Sea pixels were modified!"
    print("\nSafety check PASSED: 0 sea pixels modified.")

    out_rgb = np.zeros_like(rgb)
    out_rgb[:, :, 0] = (pid & 0xFF).astype(np.uint8)
    out_rgb[:, :, 1] = ((pid >> 8) & 0xFF).astype(np.uint8)
    out_rgb[:, :, 2] = 0
    Image.fromarray(out_rgb, mode="RGB").save(IDS_PATH, optimize=False)
    print(f"Saved updated {IDS_PATH} (unique PIDs: {len(np.unique(pid))}, max PID: {pid.max()})")


if __name__ == "__main__":
    main()
