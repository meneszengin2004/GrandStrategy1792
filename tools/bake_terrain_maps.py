#!/usr/bin/env python3
"""
Grand Strategy 1792 — Faz 2 Fiziki Arazi (Heightmap + Biyom Atlası) Pişirici
Üretilen doku: src/Game.Godot/assets/map/gpu/terrain_atlas.png (RGBA8, yatayda 180° kesintisiz sarmalı)
  - R: Yükseklik Haritası (Heightmap 0..1 — shader bu kanaldan gerçek zamanlı NW hillshading hesaplar)
  - G: Kuraklık / Çöl faktörü (0..1 — Sahra, Arabistan, Gobi, Thar, Avustralya Outback, Kalahari, Atacama...)
  - B: Orman / Bitki örtüsü yoğunluğu (0..1 — Amazon, Kongo, Tayga, Avrupa, Muson Asya...)
  - A: Soğuk / Tundra / Yüksek Dağ Karı (0..1 — Kutup kuşağı, Sibirya, Grönland, Himalaya/Alp/And zirveleri)

Kullanım:
  python tools/bake_terrain_maps.py
"""

import argparse
import json
import math
import time
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import distance_transform_edt, gaussian_filter


def miller_y(lat_deg: float) -> float:
    lat = math.radians(max(-80.0, min(84.0, lat_deg)))
    return 1.25 * math.log(math.tan(math.pi / 4.0 + 0.4 * lat))


def inv_miller_y_array(my: np.ndarray) -> np.ndarray:
    return np.degrees(2.5 * (np.arctan(np.exp(0.8 * my)) - math.pi / 4.0))


def tileable_fbm(h: int, w: int, seed: int = 1792) -> np.ndarray:
    """Yatayda (X ekseninde) %100 kesintisiz çok ölçekli fraktal gürültü üretir."""
    rng = np.random.default_rng(seed)
    acc = np.zeros((h, w), dtype=np.float32)
    amp = 0.55
    total_amp = 0.0
    for grid_h, grid_w in [(12, 24), (24, 48), (48, 96), (96, 192), (192, 384)]:
        base = rng.random((grid_h, grid_w), dtype=np.float32)
        # Yatayda wrap-safe bilinear büyütme için kenarlara 1 piksel sar
        padded = np.concatenate([base[:, -1:], base, base[:, :1]], axis=1)
        im = Image.fromarray((padded * 255.0).astype(np.uint8), mode="L")
        pad_w_scaled = int(round(w * (grid_w + 2) / grid_w))
        im = im.resize((pad_w_scaled, h), resample=Image.Resampling.BILINEAR)
        arr = np.asarray(im, dtype=np.float32) / 255.0
        margin = int(round(w / grid_w))
        cropped = arr[:, margin : margin + w]
        if cropped.shape[1] != w:
            cropped = np.asarray(
                Image.fromarray((cropped * 255.0).astype(np.uint8)).resize((w, h), Image.Resampling.BILINEAR),
                dtype=np.float32,
            ) / 255.0
        acc += cropped * amp
        total_amp += amp
        amp *= 0.52
    return np.clip(acc / max(total_amp, 1e-6), 0.0, 1.0)


def gauss_ellipses(lon_grid: np.ndarray, lat_grid: np.ndarray, specs: list[tuple[float, float, float, float, float]]) -> np.ndarray:
    """(lon0, lat0, rad_lon, rad_lat, weight) listesini küresel sarma (wrap) ile toplar."""
    out = np.zeros_like(lon_grid, dtype=np.float32)
    for lon0, lat0, r_lon, r_lat, weight in specs:
        dlon = np.abs(lon_grid - lon0)
        dlon = np.minimum(dlon, 360.0 - dlon)
        dlat = lat_grid - lat0
        d2 = (dlon / r_lon) ** 2 + (dlat / r_lat) ** 2
        out += np.exp(-d2 * 1.45).astype(np.float32) * weight
    return out


def main():
    t0 = time.perf_counter()
    parser = argparse.ArgumentParser(description="Faz 2 Fiziki Arazi & Heightmap Atlası Pişirici")
    parser.add_argument("--project", default="src/Game.Godot", help="Godot proje klasörü")
    parser.add_argument("--width", type=int, default=2048, help="Atlas genişliği (varsayılan 2048)")
    args = parser.parse_args()

    proj = Path(args.project)
    map_dir = proj / "assets" / "map"
    gpu_dir = map_dir / "gpu"
    gpu_dir.mkdir(parents=True, exist_ok=True)

    meta_path = gpu_dir / "gpu_map_meta.json"
    world_w = 8000.0
    world_h = 5000.0
    top_margin = 280.0
    if meta_path.exists():
        with meta_path.open("r", encoding="utf-8") as f:
            meta = json.load(f)
            world_w = float(meta.get("worldWidth", world_w))
            world_h = float(meta.get("worldHeight", world_h))
            top_margin = float(meta.get("topMargin", top_margin))

    total_h = world_h + top_margin
    tex_w = args.width
    tex_h = int(round(tex_w * (total_h / world_w)))
    sx = tex_w / world_w
    sy = tex_h / total_h

    print(f"[1/5] Arazi atlası hazırlanıyor: {tex_w}x{tex_h} (dünya {int(world_w)}x{int(total_h)})")

    # Koordinat ızgaraları (enlem / boylam)
    xs = (np.arange(tex_w, dtype=np.float32) + 0.5) / tex_w
    ys_world = ((np.arange(tex_h, dtype=np.float32) + 0.5) / tex_h) * total_h - top_margin
    lon_1d = xs * 360.0 - 180.0
    my_top = miller_y(78.0)
    my_bot = miller_y(-56.0)
    my_1d = my_top - (ys_world / world_h) * (my_top - my_bot)
    lat_1d = inv_miller_y_array(my_1d)
    lon_grid = np.broadcast_to(lon_1d[None, :], (tex_h, tex_w))
    lat_grid = np.broadcast_to(lat_1d[:, None], (tex_h, tex_w))

    # 1. Kara maskesi (base_land_vector.json veya province_id_map.png)
    print("[2/5] Kıyı uzaklığı, dağ sırtları ve nehir vadileri rasterize ediliyor...")
    land_img = Image.new("L", (tex_w, tex_h), 0)
    land_draw = ImageDraw.Draw(land_img)
    base_land_path = map_dir / "base_land_vector.json"
    if base_land_path.exists():
        with base_land_path.open("r", encoding="utf-8") as f:
            bdata = json.load(f)
        for ring in bdata.get("rings", []):
            if len(ring) < 3:
                continue
            pts = [(p[0] * sx, (p[1] + top_margin) * sy) for p in ring]
            land_draw.polygon(pts, fill=255)
    elif (gpu_dir / "province_id_map.png").exists():
        id_im = Image.open(gpu_dir / "province_id_map.png").resize((tex_w, tex_h), Image.Resampling.NEAREST)
        id_arr = np.asarray(id_im)
        mask = ((id_arr[:, :, 0].astype(np.int32) + id_arr[:, :, 1].astype(np.int32) * 256) >= 1)
        land_img = Image.fromarray((mask.astype(np.uint8) * 255), mode="L")
    land_mask = (np.asarray(land_img, dtype=np.float32) / 255.0) > 0.5

    # Kıyıdan iç kesimlere mesafe (yumuşak kıtasal yükselti tabanı)
    inland_dist = distance_transform_edt(land_mask).astype(np.float32)
    inland_norm = np.clip(inland_dist / (tex_w * 0.038), 0.0, 1.0)

    # Dağ sırtları (mountains_1792.json -> gerçek yükseklik zirveleri)
    mtn_img = Image.new("L", (tex_w, tex_h), 0)
    mtn_draw = ImageDraw.Draw(mtn_img)
    mtn_path = map_dir / "mountains_1792.json"
    if mtn_path.exists():
        with mtn_path.open("r", encoding="utf-8") as f:
            mdata = json.load(f)
        for rng in mdata.get("ranges", []):
            scale = float(rng.get("scale", 1.0))
            val = int(np.clip(150 + scale * 55, 130, 255))
            w_px = max(2, int(round(scale * 3.0 * (tex_w / 2048.0))))
            for sp in rng.get("spines", []):
                if len(sp) < 2:
                    continue
                pts = [(p[0] * sx, (p[1] + top_margin) * sy) for p in sp]
                mtn_draw.line(pts, fill=val, width=w_px)
    mtn_raw = np.asarray(mtn_img, dtype=np.float32) / 255.0

    # Çok ölçekli Gaussian ile gerçekçi dağ etekleri + keskin sırtlar (yatayda kesintisiz sarmalı!)
    s_fac = tex_w / 2048.0
    mtn_ridge = gaussian_filter(mtn_raw, sigma=2.2 * s_fac, mode=("nearest", "wrap")) * 1.35
    mtn_foot  = gaussian_filter(mtn_raw, sigma=7.5 * s_fac, mode=("nearest", "wrap")) * 0.95
    mtn_mass  = gaussian_filter(mtn_raw, sigma=18.0 * s_fac, mode=("nearest", "wrap")) * 0.55
    mtn_elev  = np.clip(mtn_ridge + mtn_foot * 0.65 + mtn_mass * 0.45, 0.0, 1.0)

    # Nehir vadileri (rivers_1792.json -> hafif vadi çöküntüsü + verimlilik artışı)
    riv_img = Image.new("L", (tex_w, tex_h), 0)
    riv_draw = ImageDraw.Draw(riv_img)
    riv_path = map_dir / "rivers_1792.json"
    if riv_path.exists():
        with riv_path.open("r", encoding="utf-8") as f:
            rdata = json.load(f)
        for rv in rdata.get("rivers", []):
            pts_raw = rv.get("pts", [])
            if len(pts_raw) < 2:
                continue
            tier = int(rv.get("tier", 2))
            w_px = max(1, int(round((2.6 if tier == 1 else 1.5) * s_fac)))
            pts = [(p[0] * sx, (p[1] + top_margin) * sy) for p in pts_raw]
            riv_draw.line(pts, fill=255 if tier == 1 else 170, width=w_px)
    riv_soft = gaussian_filter(np.asarray(riv_img, dtype=np.float32) / 255.0, sigma=2.8 * s_fac, mode=("nearest", "wrap"))

    print("[3/5] Küresel yükseklik (Heightmap) ve yaylalar hesaplanıyor...")
    fbm_a = tileable_fbm(tex_h, tex_w, seed=1792)
    fbm_b = tileable_fbm(tex_h, tex_w, seed=1815)

    # Büyük coğrafi platolar ve dağ kütleleri (lon, lat, r_lon, r_lat, weight)
    plateaus = gauss_ellipses(lon_grid, lat_grid, [
        (88.0,  33.0, 13.0,  6.5, 0.58),  # Tibet Platosu & Himalayalar
        (74.0,  38.0,  9.0,  5.5, 0.44),  # Pamir / Tanrı Dağları
        (34.5,  39.0,  7.5,  3.2, 0.28),  # Anadolu Yaylası
        (53.0,  33.0,  8.5,  5.0, 0.30),  # İran Platosu & Zagros
        (44.5,  42.0,  5.0,  2.4, 0.34),  # Kafkaslar
        (10.5,  46.5,  6.0,  2.5, 0.34),  # Alpler
        (22.5,  44.5,  5.5,  3.0, 0.22),  # Karpatlar / Balkanlar
        (39.0,   9.5,  5.5,  5.0, 0.34),  # Etiyopya Yaylası
        (33.0,  -4.0,  6.0,  9.0, 0.24),  # Doğu Afrika Rift Yaylası
        (25.0, -27.5,  7.5,  5.5, 0.22),  # Güney Afrika Yüksek Platosu
        (-69.5, -18.0, 4.5, 16.0, 0.46),  # And Dağları / Altiplano
        (-74.0,   3.0, 4.5,  9.0, 0.34),  # Kuzey Andlar
        (-102.0, 22.0, 5.5,  7.0, 0.28),  # Meksika Platosu
        (-112.0, 42.0, 8.5, 11.0, 0.36),  # Kayalık Dağlar / Batı ABD
        (100.0,  46.0, 14.0, 5.5, 0.24),  # Moğolistan Yaylası
        (77.5,  17.5,  5.5,  6.5, 0.20),  # Dekkan Platosu
        (-4.0,  40.5,  5.5,  3.0, 0.22),  # İberya Meseta
        (14.0,  64.0,  5.5,  6.0, 0.24),  # İskandinav Dağları
        (59.5,  60.0,  3.5,  9.5, 0.24),  # Ural Dağları
    ])

    elev = (
        0.10
        + inland_norm * 0.14
        + plateaus * 0.72
        + mtn_elev * 0.62
        + (fbm_a - 0.5) * 0.18
        - riv_soft * 0.08
    )
    elev = np.where(land_mask, np.clip(elev, 0.04, 1.0), 0.0).astype(np.float32)

    print("[4/5] 1792 iklim ve biyom haritası (çöl, orman, bozkır, tundra) üretiliyor...")
    # G: Kuraklık / Çöl faktörü
    arid = gauss_ellipses(lon_grid, lat_grid, [
        (12.0,  23.5, 22.0,  8.5, 0.96),  # Sahra Çölü (Batı-Orta)
        (30.0,  23.0, 11.0,  7.5, 0.92),  # Doğu Sahra / Nubya
        (45.5,  24.5, 10.5,  8.0, 0.94),  # Arabistan Çölü
        (56.5,  31.5,  8.0,  5.5, 0.72),  # İran / Lut & Kebir Çölleri
        (63.0,  41.5, 11.5,  5.5, 0.68),  # Karakum / Kızılkum / Orta Asya Stepi
        (71.0,  27.0,  5.0,  4.2, 0.76),  # Thar Çölü
        (85.0,  40.5, 11.0,  4.5, 0.80),  # Taklamakan
        (104.0, 43.0, 12.0,  4.8, 0.72),  # Gobi Çölü
        (132.0, -25.0, 14.5, 7.5, 0.88),  # Avustralya Outback
        (19.0, -24.5,  6.5,  6.5, 0.72),  # Kalahari / Namib
        (-70.0, -23.0, 3.2,  9.0, 0.80),  # Atacama
        (-68.5, -43.5, 4.5,  7.5, 0.52),  # Patagonya Bozkırı
        (-111.0, 31.5, 7.5,  7.0, 0.74),  # Sonora / Mojave
        (-102.0, 41.0, 7.5,  8.5, 0.36),  # Büyük Ovalar (Bozkır)
        (47.0,  47.5, 12.0,  4.5, 0.42),  # Pontik-Hazar Bozkırı
        (33.5,  38.8,  5.0,  2.2, 0.34),  # İç Anadolu Bozkırı
        (46.0,   7.5,  6.0,  5.5, 0.62),  # Somali Kurak Kuşağı
    ])
    arid = np.clip(arid + (fbm_b - 0.5) * 0.24 - riv_soft * 0.42, 0.0, 1.0)
    arid = np.where(land_mask, arid, 0.0).astype(np.float32)

    # B: Orman / Bitki Örtüsü Yoğunluğu
    veg = gauss_ellipses(lon_grid, lat_grid, [
        (-62.0,  -4.0, 15.0, 10.5, 0.96), # Amazon Yağmur Ormanı
        (21.0,    0.5, 11.5,  8.0, 0.92), # Kongo Havzası
        (107.0,  11.0, 12.0, 12.0, 0.86), # Güneydoğu Asya & Endonezya
        (114.0,  27.5, 10.5,  8.5, 0.68), # Güney Çin
        (137.5,  36.5,  5.5,  6.0, 0.72), # Japonya
        (80.0,   20.0,  9.5,  8.5, 0.58), # Hindistan Muson Ormanları
        (14.0,   50.5, 17.0,  8.0, 0.62), # Orta / Batı Avrupa Ormanları
        (36.0,   58.0, 18.0,  7.0, 0.72), # Avrupa Rusyası Orman Kuşağı
        (95.0,   60.5, 38.0,  6.5, 0.76), # Sibirya Taygası
        (-102.0, 56.5, 26.0,  7.0, 0.74), # Kanada Boreal Ormanı
        (-81.0,  37.5, 12.0,  9.0, 0.72), # Doğu Kuzey Amerika
        (-123.0, 48.0,  5.0,  8.5, 0.78), # Pasifik Kuzeybatı
        (148.0, -34.0,  5.5,  7.0, 0.55), # Doğu Avustralya Kıyı Ormanı
        (172.0, -41.0,  5.0,  6.0, 0.70), # Yeni Zelanda
        (36.0,   41.2,  6.5,  1.6, 0.64), # Karadeniz / Kafkas Ormanları
    ])
    veg = np.clip(veg + (fbm_a - 0.5) * 0.24 + riv_soft * 0.35 - arid * 0.85, 0.0, 1.0)
    veg = np.where(land_mask, veg, 0.0).astype(np.float32)

    # A: Soğuk / Tundra / Yüksek Zirve Karı
    polar_north = np.clip((lat_grid - 61.5) / 11.5, 0.0, 1.0)
    greenland = gauss_ellipses(lon_grid, lat_grid, [(-42.0, 72.0, 16.0, 9.5, 0.95)])
    polar_south = np.clip((-lat_grid - 50.0) / 10.0, 0.0, 1.0)
    alpine_snow = np.clip((elev - 0.66) / 0.26, 0.0, 1.0)
    cold = np.clip(
        np.maximum.reduce([polar_north * 0.92, greenland, polar_south * 0.75, alpine_snow])
        + (fbm_b - 0.5) * 0.14,
        0.0,
        1.0,
    )
    cold = np.where(land_mask, cold, 0.0).astype(np.float32)

    # Yumuşak geçişler için son hafif pürüzsüzleştirme
    elev = gaussian_filter(elev, sigma=0.8 * s_fac, mode=("nearest", "wrap"))
    arid = gaussian_filter(arid, sigma=1.6 * s_fac, mode=("nearest", "wrap"))
    veg  = gaussian_filter(veg,  sigma=1.6 * s_fac, mode=("nearest", "wrap"))
    cold = gaussian_filter(cold, sigma=1.4 * s_fac, mode=("nearest", "wrap"))

    print("[5/5] terrain_atlas.png kaydediliyor...")
    rgba = np.stack([
        np.clip(elev * 255.0, 0, 255).astype(np.uint8),
        np.clip(arid * 255.0, 0, 255).astype(np.uint8),
        np.clip(veg  * 255.0, 0, 255).astype(np.uint8),
        np.clip(cold * 255.0, 0, 255).astype(np.uint8),
    ], axis=-1)

    out_path = gpu_dir / "terrain_atlas.png"
    Image.fromarray(rgba, mode="RGBA").save(out_path, optimize=True)
    dt = time.perf_counter() - t0
    print(f"TAMAMLANDI! ({dt:.2f} sn) -> {out_path} ({out_path.stat().st_size / 1024:.1f} KB)")


if __name__ == "__main__":
    main()
