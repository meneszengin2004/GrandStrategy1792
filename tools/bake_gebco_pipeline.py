#!/usr/bin/env python3
"""
GrandStrategy1792 — Bolum 4.4 Harita Uretim Hatti (GEBCO / ETOPO -> Miller -> R16 Chunks + Normal + Adjacency)

Kullanim:
  python tools/bake_gebco_pipeline.py \
      --dem GEBCO_2026.tif \
      --ids src/Game.Godot/assets/map/clean/ids.png \
      --out src/Game.Godot/assets/map/pipeline_out \
      --chunks-x 32 --chunks-y 16 --tile-size 256
"""
import argparse, json, math, os
from collections import defaultdict
import numpy as np
from PIL import Image
from scipy import ndimage

try:
    import tifffile
except ImportError:
    tifffile = None


def miller_y_raw(lat_deg: float) -> float:
    phi = math.radians(max(-85.0, min(85.0, lat_deg)))
    return 1.25 * math.log(math.tan(math.pi / 4.0 + 0.4 * phi))


def build_miller_lat_lut(h: int, lat_top: float = 78.0, lat_bot: float = -56.0) -> np.ndarray:
    my_top = miller_y_raw(lat_top)
    my_bot = miller_y_raw(lat_bot)
    t = np.linspace(0.0, 1.0, h, dtype=np.float64)
    my = my_top + (my_bot - my_top) * t
    return np.degrees((np.arctan(np.exp(my * 0.8)) - math.pi / 4.0) / 0.4)


def project_dem_to_miller(dem_path: str, out_w: int, out_h: int) -> np.ndarray:
    if tifffile is None:
        raise RuntimeError("tifffile kurulu degil: pip install tifffile imagecodecs")
    dem = tifffile.imread(dem_path).astype(np.float32)  # (H, W), 90N..-90S, -180..180
    src_h, src_w = dem.shape
    lats = build_miller_lat_lut(out_h)
    src_y = np.clip((90.0 - lats) / 180.0 * (src_h - 1), 0, src_h - 1).astype(np.float32)
    src_x = np.linspace(0, src_w - 1, out_w, dtype=np.float32)
    yy, xx = np.meshgrid(src_y, src_x, indexing="ij")
    projected = ndimage.map_coordinates(dem, [yy, xx], order=1, mode="nearest")
    return projected


def apply_1792_historical_mask(elev_m: np.ndarray, mask_dir: str | None) -> np.ndarray:
    """
    Ataturk/Keban baraj golu, Nasr Golu, kuculmus Aral Golu ve modern kiyi dolgulari
    icin opsiyonel 1792 duzeltme maskesi (ayni cozunurlukte float32 GeoTIFF/NPY).
    """
    if not mask_dir or not os.path.isdir(mask_dir):
        return elev_m
    override = os.path.join(mask_dir, "elev_override_1792.npy")
    if os.path.exists(override):
        ov = np.load(override).astype(np.float32)
        valid = np.isfinite(ov)
        elev_m[valid] = ov[valid]
    return elev_m


def bake_r16_chunks(elev_m: np.ndarray, out_dir: str, cx: int, cy: int, tile_size: int) -> None:
    os.makedirs(out_dir, exist_ok=True)
    # R16 unsigned 16-bit encoding: [-11000m .. +9000m] -> [0 .. 65535]
    r16 = np.clip((elev_m + 11000.0) / 20000.0 * 65535.0, 0, 65535).astype(np.uint16)
    h, w = r16.shape
    cw, ch = w // cx, h // cy
    meta = {"chunksX": cx, "chunksY": cy, "chunkPx": [cw, ch], "encoding": "uint16 [-11000..9000m]"}
    for j in range(cy):
        for i in range(cx):
            tile = r16[j * ch:(j + 1) * ch, i * cw:(i + 1) * cw]
            if tile.shape != (tile_size, tile_size):
                tile = np.array(Image.fromarray(tile, mode="I;16").resize((tile_size, tile_size), Image.Resampling.BILINEAR), dtype=np.uint16)
            tile.tofile(os.path.join(out_dir, f"dem_{i:02d}_{j:02d}.r16"))
    # LOD 1 & LOD 2 pyramids
    for lod, scale in [(1, 2), (2, 4)]:
        lod_img = r16[::scale, ::scale]
        lod_img.tofile(os.path.join(out_dir, f"dem_lod{lod}_{lod_img.shape[1]}x{lod_img.shape[0]}.r16"))
    with open(os.path.join(out_dir, "chunks_meta.json"), "w", encoding="utf-8") as f:
        json.dump(meta, f, indent=2)


def bake_normal_map(elev_m: np.ndarray, out_path: str, strength: float = 0.0022) -> None:
    gx = ndimage.sobel(elev_m, axis=1, mode="wrap") / 8.0
    gy = ndimage.sobel(elev_m, axis=0, mode="nearest") / 8.0
    nx, nz = -gx * strength, -gy * strength
    ny = np.ones_like(elev_m)
    inv = 1.0 / (np.sqrt(nx * nx + ny * ny + nz * nz) + 1e-8)
    rgb = np.stack([
        np.clip((nx * inv * 0.5 + 0.5) * 255.0, 0, 255),
        np.clip((ny * inv * 0.5 + 0.5) * 255.0, 0, 255),
        np.clip((nz * inv * 0.5 + 0.5) * 255.0, 0, 255),
    ], axis=-1).astype(np.uint8)
    Image.fromarray(rgb, "RGB").save(out_path, optimize=False, compress_level=6)


def bake_r16_id_map_and_adjacency(ids_png: str, out_dir: str) -> None:
    rgb = np.array(Image.open(ids_png).convert("RGB"), dtype=np.uint32)
    ids = (rgb[..., 0] + rgb[..., 1] * 256).astype(np.uint16)
    ids.tofile(os.path.join(out_dir, f"id_map_{ids.shape[1]}x{ids.shape[0]}.r16"))

    edge_counts = defaultdict(int)
    coastal = set()
    for a, b in [(ids[:, :-1], ids[:, 1:]), (ids[:-1, :], ids[1:, :])]:
        m = a != b
        av, bv = a[m], b[m]
        coastal.update(int(x) for x in np.unique(av[bv == 0]) if x >= 2)
        coastal.update(int(x) for x in np.unique(bv[av == 0]) if x >= 2)
        pm = (av >= 2) & (bv >= 2)
        if np.any(pm):
            p0 = np.minimum(av[pm], bv[pm]).astype(np.uint64)
            p1 = np.maximum(av[pm], bv[pm]).astype(np.uint64)
            vals, cnts = np.unique((p0 << np.uint64(16)) | p1, return_counts=True)
            for v, c in zip(vals.tolist(), cnts.tolist()):
                edge_counts[(v >> 16, v & 0xFFFF)] += c

    adj = defaultdict(list)
    for (a, b), c in edge_counts.items():
        if c >= 2:
            adj[a].append({"id": b, "borderPx": c})
            adj[b].append({"id": a, "borderPx": c})
    with open(os.path.join(out_dir, "adjacency.json"), "w", encoding="utf-8") as f:
        json.dump({"coastal": sorted(coastal), "adj": {str(k): v for k, v in sorted(adj.items())}}, f)


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("--dem", required=True, help="GEBCO_2026.tif veya ETOPO_2022.tif")
    ap.add_argument("--ids", required=True, help="8K ids.png yolu")
    ap.add_argument("--out", required=True, help="Cikti klasoru")
    ap.add_argument("--mask-dir", default=None, help="Opsiyonel 1792 tarihsel duzeltme maskesi klasoru")
    ap.add_argument("--chunks-x", type=int, default=32)
    ap.add_argument("--chunks-y", type=int, default=16)
    ap.add_argument("--tile-size", type=int, default=256)
    args = ap.parse_args()

    os.makedirs(args.out, exist_ok=True)
    out_w = args.chunks_x * args.tile_size
    out_h = args.chunks_y * args.tile_size
    print(f"[1/4] DEM projeksiyonu -> Miller {out_w}x{out_h}...")
    elev = project_dem_to_miller(args.dem, out_w, out_h)
    elev = apply_1792_historical_mask(elev, args.mask_dir)
    print(f"[2/4] {args.chunks_x}x{args.chunks_y} R16 chunk + LOD piramidi...")
    bake_r16_chunks(elev, os.path.join(args.out, "chunks"), args.chunks_x, args.chunks_y, args.tile_size)
    print("[3/4] Tangent-space normal haritasi...")
    bake_normal_map(elev, os.path.join(args.out, "terrain_normal.png"))
    print("[4/4] R16_UINT id-map + adjacency.json...")
    bake_r16_id_map_and_adjacency(args.ids, args.out)
    print("Tamamlandi:", args.out)


if __name__ == "__main__":
    main()
