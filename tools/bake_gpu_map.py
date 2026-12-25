#!/usr/bin/env python3
"""
Grand Strategy 1792 — Faz 1 GPU Harita Pişirici (Baker)
Mevcut JSON vektör haritalarından Victoria 3 / Clausewitz tarzı GPU dokularını üretir:
  1. province_id_map.png  (RGBA8, nearest): Vilayet ID (R+G) ve Kara maskesi (B)
  2. map_sdf_atlas.png    (RGBA8, linear) : R=Kıyı SDF, G=Ülke Sınırı Mesafesi, B=Vilayet Sınırı Mesafesi, A=Kara Maskesi
  3. gpu_map_meta.json                    : ID -> ülke/vilayet/renk eşlemesi ve dünya boyutları

Kullanım:
  python tools/bake_gpu_map.py
  python tools/bake_gpu_map.py --width 8192   # 8K ultra keskin üretim
"""

import argparse
import json
import os
import time
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import distance_transform_edt, maximum_filter, minimum_filter


def parse_args():
    parser = argparse.ArgumentParser(description="1792 GPU Map Baker (ID Map + SDF Atlas)")
    parser.add_argument(
        "--project",
        type=str,
        default="src/Game.Godot",
        help="Godot proje klasörü (varsayılan: src/Game.Godot)",
    )
    parser.add_argument(
        "--width",
        type=int,
        default=4096,
        help="Çıktı doku genişliği (4096 hızlı test, 8192 final önerilir)",
    )
    parser.add_argument(
        "--top-margin",
        type=float,
        default=280.0,
        help="VectorMapController.ArcticTopMargin değeri (varsayılan: 280.0)",
    )
    return parser.parse_args()


def scale_ring(ring, sx, sy, top_margin):
    return [(pt[0] * sx, (pt[1] + top_margin) * sy) for pt in ring]


def main():
    t0 = time.time()
    args = parse_args()
    proj = Path(args.project)
    map_dir = proj / "assets" / "map"
    out_dir = map_dir / "gpu"
    out_dir.mkdir(parents=True, exist_ok=True)

    prov_path = map_dir / "world_1792_provinces.json"
    base_path = map_dir / "base_land_vector.json"

    if not prov_path.exists():
        raise FileNotFoundError(f"Bulunamadı: {prov_path}")

    print(f"[1/6] JSON yükleniyor: {prov_path}")
    with open(prov_path, "r", encoding="utf-8") as f:
        prov_doc = json.load(f)

    world_w = float(prov_doc.get("worldWidth", 8000.0))
    world_h = float(prov_doc.get("worldHeight", 5000.0))
    top_margin = float(args.top_margin)
    total_h = world_h + top_margin

    tex_w = int(args.width)
    tex_h = int(round(tex_w * (total_h / world_w)))
    sx = tex_w / world_w
    sy = tex_h / total_h
    print(f"      Dünya: {world_w:.0f}x{total_h:.0f} -> Doku: {tex_w}x{tex_h} (ölçek: {sx:.4f})")

    # 1. Temel kıta kara maskesi (sahipsiz topraklar dahil)
    print("[2/6] Temel kıtalar ve vilayet ID haritası rasterize ediliyor...")
    land_img = Image.new("L", (tex_w, tex_h), 0)
    land_draw = ImageDraw.Draw(land_img)

    if base_path.exists():
        with open(base_path, "r", encoding="utf-8") as f:
            base_doc = json.load(f)
        for ring in base_doc.get("rings", []):
            if len(ring) >= 3:
                land_draw.polygon(scale_ring(ring, sx, sy, top_margin), fill=255)

    # Vilayet ID haritası: 0=okyanus, 1=sahipsiz kara, 2..N=vilayetler
    # Ülke ID haritası   : 0=okyanus, 1=sahipsiz kara, 2..M=ülkeler
    prov_id_img = Image.new("I", (tex_w, tex_h), 0)
    prov_draw = ImageDraw.Draw(prov_id_img)

    country_id_img = Image.new("I", (tex_w, tex_h), 0)
    country_draw = ImageDraw.Draw(country_id_img)

    # Sahipsiz karayı ID=1 olarak işaretle
    land_arr_base = np.array(land_img, dtype=np.uint8) > 0
    prov_arr = np.zeros((tex_h, tex_w), dtype=np.int32)
    country_arr = np.zeros((tex_h, tex_w), dtype=np.int32)
    prov_arr[land_arr_base] = 1
    country_arr[land_arr_base] = 1

    # PIL üzerinden hızlı çizim için geçici görüntülere aktar
    prov_id_img = Image.fromarray(prov_arr, mode="I")
    country_id_img = Image.fromarray(country_arr, mode="I")
    prov_draw = ImageDraw.Draw(prov_id_img)
    country_draw = ImageDraw.Draw(country_id_img)

    country_to_id = {}
    provinces_meta = []
    next_country_id = 2
    next_prov_id = 2

    for p in prov_doc.get("provinces", []):
        country = p.get("country", "")
        name = p.get("name", "")
        capital = p.get("capital", "")
        color = p.get("color", "#8f8470")

        if country not in country_to_id:
            country_to_id[country] = next_country_id
            next_country_id += 1
        cid = country_to_id[country]
        pid = next_prov_id
        next_prov_id += 1

        rings = p.get("rings", [])
        for ring in rings:
            if len(ring) < 3:
                continue
            pts = scale_ring(ring, sx, sy, top_margin)
            prov_draw.polygon(pts, fill=pid)
            country_draw.polygon(pts, fill=cid)
            land_draw.polygon(pts, fill=255)

        provinces_meta.append({
            "id": pid,
            "countryId": cid,
            "country": country,
            "name": name,
            "capital": capital,
            "color": color,
        })

    prov_arr = np.array(prov_id_img, dtype=np.int32)
    country_arr = np.array(country_id_img, dtype=np.int32)
    land_mask = (np.array(land_img, dtype=np.uint8) > 0) | (prov_arr > 0)

    print(f"      {len(provinces_meta)} vilayet, {len(country_to_id)} devlet işlendi.")

    # 2. Province ID Map (RGB8 lossless): R = id & 255, G = (id >> 8) & 255, B = 255 if land else 0
    print("[3/6] province_id_map.png kaydediliyor...")
    id_rgb = np.zeros((tex_h, tex_w, 3), dtype=np.uint8)
    id_rgb[:, :, 0] = (prov_arr & 0xFF).astype(np.uint8)
    id_rgb[:, :, 1] = ((prov_arr >> 8) & 0xFF).astype(np.uint8)
    id_rgb[:, :, 2] = np.where(land_mask, 255, 0).astype(np.uint8)
    Image.fromarray(id_rgb, mode="RGB").save(out_dir / "province_id_map.png", optimize=False)

    # 3. Coastline Signed Distance Field (R kanalı)
    print("[4/6] Kıyı SDF (Coast SDF) hesaplanıyor...")
    dist_inland = distance_transform_edt(land_mask).astype(np.float32)
    dist_ocean = distance_transform_edt(~land_mask).astype(np.float32)
    coast_sdf_px = dist_inland - dist_ocean

    # 4096px'te +/- 64px aralığını [0..1] içine haritala (0.5 = tam kıyı çizgisi)
    coast_range_px = 64.0 * (tex_w / 4096.0)
    coast_r = np.clip(0.5 + (coast_sdf_px / (2.0 * coast_range_px)), 0.0, 1.0)

    # 4. Country Border Distance Field (G kanalı) — Victoria 3 suluboya iç kenar şeridi
    print("[5/6] Ülke ve vilayet sınır SDF'leri hesaplanıyor...")
    # 3x3 komşulukta farklı ülke ID'sine komşu olan pikseller = ülke sınırı (kıyılar dahil)
    c_min = minimum_filter(country_arr, size=3, mode="nearest")
    c_max = maximum_filter(country_arr, size=3, mode="nearest")
    is_country_border = (c_min != c_max) | (~land_mask)

    country_dist_px = distance_transform_edt(~is_country_border).astype(np.float32)
    country_range_px = 28.0 * (tex_w / 4096.0)
    country_g = np.clip(country_dist_px / country_range_px, 0.0, 1.0)

    # 5. Internal Province Border Distance Field (B kanalı)
    p_min = minimum_filter(prov_arr, size=3, mode="nearest")
    p_max = maximum_filter(prov_arr, size=3, mode="nearest")
    is_prov_border = (p_min != p_max) | (~land_mask)

    prov_dist_px = distance_transform_edt(~is_prov_border).astype(np.float32)
    prov_range_px = 10.0 * (tex_w / 4096.0)
    prov_b = np.clip(prov_dist_px / prov_range_px, 0.0, 1.0)

    # 6. SDF Atlas (RGBA8) kaydet
    print("[6/6] map_sdf_atlas.png ve gpu_map_meta.json kaydediliyor...")
    sdf_rgba = np.zeros((tex_h, tex_w, 4), dtype=np.uint8)
    sdf_rgba[:, :, 0] = np.round(coast_r * 255.0).astype(np.uint8)
    sdf_rgba[:, :, 1] = np.round(country_g * 255.0).astype(np.uint8)
    sdf_rgba[:, :, 2] = np.round(prov_b * 255.0).astype(np.uint8)
    sdf_rgba[:, :, 3] = np.where(land_mask, 255, 0).astype(np.uint8)
    Image.fromarray(sdf_rgba, mode="RGBA").save(out_dir / "map_sdf_atlas.png", optimize=False)

    meta = {
        "worldWidth": world_w,
        "worldHeight": world_h,
        "topMargin": top_margin,
        "texWidth": tex_w,
        "texHeight": tex_h,
        "coastRangePx": coast_range_px,
        "countryRangePx": country_range_px,
        "provRangePx": prov_range_px,
        "provinces": provinces_meta,
    }
    with open(out_dir / "gpu_map_meta.json", "w", encoding="utf-8") as f:
        json.dump(meta, f, ensure_ascii=False, indent=2)

    elapsed = time.time() - t0
    print(f"TAMAMLANDI! ({elapsed:.2f} sn) -> {out_dir}")


if __name__ == "__main__":
    main()
