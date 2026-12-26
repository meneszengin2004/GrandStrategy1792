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
import argparse
import json
import math
import os
from collections import defaultdict
import numpy as np
from PIL import Image
from scipy import ndimage

try:
    import tifffile
except ImportError:
    tifffile = None

WORLD_W = 8000.0
WORLD_H = 5000.0
DEFAULT_TOP_PAD = 280.0


def miller_y_raw(lat_deg: float) -> float:
    phi = math.radians(max(-85.0, min(85.0, lat_deg)))
    return 1.25 * math.log(math.tan(math.pi / 4.0 + 0.4 * phi))


def build_miller_lat_lut(
    h: int,
    lat_top: float = 78.0,
    lat_bot: float = -56.0,
    top_pad: float = DEFAULT_TOP_PAD,
) -> np.ndarray:
    """
    terrain3d.gdshader ve Map3DPrototype.cs ile birebir ayni Miller enlem LUT'u:
    y_world = muv.y * (WORLD_H + top_pad) - top_pad
    """
    my_top = miller_y_raw(lat_top)
    my_bot = miller_y_raw(lat_bot)
    total_h = WORLD_H + top_pad
    y_world = np.linspace(0.0, total_h, h, dtype=np.float64) - top_pad
    t = np.clip(y_world / WORLD_H, 0.0, 1.0)
    my = my_top + (my_bot - my_top) * t
    return np.degrees((np.arctan(np.exp(my * 0.8)) - math.pi / 4.0) / 0.4)


def project_dem_to_miller(dem_path: str, out_w: int, out_h: int, top_pad: float = DEFAULT_TOP_PAD) -> np.ndarray:
    if tifffile is None:
        raise RuntimeError("tifffile kurulu degil: pip install tifffile imagecodecs")
    dem = tifffile.imread(dem_path).astype(np.float32)  # (H, W), 90N..-90S, -180..180
    src_h, src_w = dem.shape
    lats = build_miller_lat_lut(out_h, top_pad=top_pad)
    src_y = np.clip((90.0 - lats) / 180.0 * (src_h - 1), 0, src_h - 1).astype(np.float32)
    src_x = np.linspace(0, src_w - 1, out_w, dtype=np.float32)
    yy, xx = np.meshgrid(src_y, src_x, indexing="ij")
    projected = ndimage.map_coordinates(dem, [yy, xx], order=1, mode="nearest")
    return projected


def apply_1792_historical_mask(elev_m: np.ndarray, mask_dir: str | None) -> np.ndarray:
    """
    Ataturk/Keban baraj golu, Nasr Golu, kuculmus Aral Golu ve modern kiyi dolgulari
    icin opsiyonel 1792 duzeltme maskesi (ayni cozunurlukte float32 NPY).
    """
    if not mask_dir or not os.path.isdir(mask_dir):
        return elev_m
    override = os.path.join(mask_dir, "elev_override_1792.npy")
    if os.path.exists(override):
        ov = np.load(override).astype(np.float32)
        if ov.shape != elev_m.shape:
            raise ValueError(f"elev_override_1792.npy boyutu {ov.shape}, DEM boyutu {elev_m.shape} ile uyusmuyor.")
        valid = np.isfinite(ov)
        elev_m[valid] = ov[valid]
    return elev_m


def bake_r16_chunks(elev_m: np.ndarray, out_dir: str, cx: int, cy: int, tile_size: int) -> None:
    os.makedirs(out_dir, exist_ok=True)
    # R16 unsigned 16-bit encoding: [-11000m .. +9000m] -> [0 .. 65535]
    r16 = np.clip((elev_m + 11000.0) / 20000.0 * 65535.0, 0, 65535).astype(np.uint16)
    h, w = r16.shape
    meta = {
        "sourceSize": [w, h],
        "chunksX": cx,
        "chunksY": cy,
        "tileSize": tile_size,
        "topPadUnits": DEFAULT_TOP_PAD,
        "encoding": "uint16 [-11000..9000m]",
    }
    for j in range(cy):
        y0 = round(j * h / cy)
        y1 = round((j + 1) * h / cy)
        for i in range(cx):
            x0 = round(i * w / cx)
            x1 = round((i + 1) * w / cx)
            tile = r16[y0:y1, x0:x1]
            if tile.shape != (tile_size, tile_size):
                tile = np.array(
                    Image.fromarray(tile, mode="I;16").resize((tile_size, tile_size), Image.Resampling.BILINEAR),
                    dtype=np.uint16,
                )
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


def load_province_names(provinces_json: str | None) -> dict[int, str]:
    if not provinces_json or not os.path.isfile(provinces_json):
        return {}
    with open(provinces_json, "r", encoding="utf-8") as f:
        doc = json.load(f)
    names: dict[int, str] = {}
    for idx, p in enumerate(doc.get("provinces", []), start=2):
        country = p.get("country", "").strip()
        pname = p.get("name", "").strip()
        names[idx] = f"{country} - {pname}" if country and pname else (pname or country or f"Province {idx}")
    return names


def build_ocean_mask(ids: np.ndarray, ocean_min_px: int = 15000) -> tuple[np.ndarray, int]:
    """
    id == 0 su kutlelerini bilesenlere ayirir; yalnizca harita kenarina dokunan veya
    ocean_min_px pikselden buyuk deniz/okyanus bilesenlerini kiyi sayar.
    Boylece kucuk ic goller kara ici vilayetleri yanlislikla coastal=True yapmaz.
    """
    water = ids == 0
    labeled, num = ndimage.label(water)
    if num == 0:
        return water, 0
    counts = np.bincount(labeled.ravel())
    border_labels = set(np.unique(np.concatenate([
        labeled[0, :], labeled[-1, :], labeled[:, 0], labeled[:, -1]
    ])))
    border_labels.discard(0)

    ocean_labels = [
        lbl for lbl in range(1, num + 1)
        if counts[lbl] >= ocean_min_px or lbl in border_labels
    ]
    ocean_mask = np.isin(labeled, ocean_labels)
    ignored_lakes = num - len(ocean_labels)
    return ocean_mask, ignored_lakes


def bake_r16_id_map_and_adjacency(
    ids_png: str,
    out_dir: str,
    provinces_json: str | None = None,
    ocean_min_px: int = 15000,
    min_border_px: int = 2,
) -> None:
    rgb = np.array(Image.open(ids_png).convert("RGB"), dtype=np.uint32)
    ids = (rgb[..., 0] + rgb[..., 1] * 256).astype(np.uint16)
    h, w = ids.shape
    ids.tofile(os.path.join(out_dir, f"id_map_{w}x{h}.r16"))

    ocean_mask, ignored_lakes = build_ocean_mask(ids, ocean_min_px=ocean_min_px)

    present_ids = sorted(int(x) for x in np.unique(ids) if x >= 2)
    edge_counts: dict[tuple[int, int], int] = defaultdict(int)
    coastal: set[int] = set()

    for (a, b), (oa, ob) in [
        ((ids[:, :-1], ids[:, 1:]), (ocean_mask[:, :-1], ocean_mask[:, 1:])),
        ((ids[:-1, :], ids[1:, :]), (ocean_mask[:-1, :], ocean_mask[1:, :])),
    ]:
        m = a != b
        av, bv = a[m], b[m]
        oav, obv = oa[m], ob[m]
        coastal.update(int(x) for x in np.unique(av[(av >= 2) & obv]))
        coastal.update(int(x) for x in np.unique(bv[(bv >= 2) & oav]))

        pm = (av >= 2) & (bv >= 2)
        if np.any(pm):
            p0 = np.minimum(av[pm], bv[pm]).astype(np.uint64)
            p1 = np.maximum(av[pm], bv[pm]).astype(np.uint64)
            vals, cnts = np.unique((p0 << np.uint64(16)) | p1, return_counts=True)
            for v, c in zip(vals.tolist(), cnts.tolist()):
                edge_counts[(v >> 16, v & 0xFFFF)] += c

    adj: dict[int, list[dict[str, int]]] = {pid: [] for pid in present_ids}
    edge_count = 0
    tiny_edges = []
    for (a, b), c in edge_counts.items():
        if c >= min_border_px:
            adj[a].append({"id": b, "borderPx": c})
            adj[b].append({"id": a, "borderPx": c})
            edge_count += 1
            if c < 10:
                tiny_edges.append((a, b, c))

    prov_names = load_province_names(provinces_json)
    provinces_out = {}
    isolated = []
    for pid in present_ids:
        nbs = sorted(adj[pid], key=lambda item: (-item["borderPx"], item["id"]))
        if not nbs:
            isolated.append(pid)
        entry = {
            "coastal": pid in coastal,
            "neighbors": nbs,
        }
        if pid in prov_names:
            entry = {"name": prov_names[pid], **entry}
        provinces_out[str(pid)] = entry

    payload = {
        "source": os.path.basename(ids_png),
        "resolution": [w, h],
        "provinceCount": len(present_ids),
        "coastalCount": len(coastal),
        "edgeCount": edge_count,
        "provinces": provinces_out,
    }
    with open(os.path.join(out_dir, "adjacency.json"), "w", encoding="utf-8") as f:
        json.dump(payload, f, ensure_ascii=False)

    print(
        f"    -> {len(present_ids)} vilayet, {len(coastal)} kiyi, {edge_count} komsuluk "
        f"(yoksayilan ic gol bileseni: {ignored_lakes})"
    )
    if isolated:
        print(f"    [UYARI] Komsu bulunmayan ({len(isolated)}) vilayet ID'si: {isolated[:15]}")
    if tiny_edges:
        print(f"    [UYARI] 10 pikselden kisa ({len(tiny_edges)}) sinir temasi (olasi kose/deniz temasi): {tiny_edges[:10]}")


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("--dem", default=None, help="GEBCO_2026.tif veya ETOPO_2022.tif (--adjacency-only disinda zorunlu)")
    ap.add_argument("--ids", required=True, help="8K ids.png yolu")
    ap.add_argument("--out", required=True, help="Cikti klasoru")
    ap.add_argument("--provinces-json", default=None, help="Opsiyonel world_1792_provinces.json (vilayet adlari icin)")
    ap.add_argument("--mask-dir", default=None, help="Opsiyonel 1792 tarihsel duzeltme maskesi klasoru")
    ap.add_argument("--chunks-x", type=int, default=32)
    ap.add_argument("--chunks-y", type=int, default=16)
    ap.add_argument("--tile-size", type=int, default=256)
    ap.add_argument("--out-w", type=int, default=0, help="DEM cikti genisligi (0 = ids.png ile esitle)")
    ap.add_argument("--out-h", type=int, default=0, help="DEM cikti yuksekligi (0 = ids.png ile esitle)")
    ap.add_argument("--top-pad", type=float, default=DEFAULT_TOP_PAD, help="Ust bosluk birimi (varsayilan 280)")
    ap.add_argument("--ocean-min-px", type=int, default=15000, help="Okyanus/deniz sayilacak minimum su kutlesi (px)")
    ap.add_argument("--adjacency-only", action="store_true", help="Yalnizca id_map + adjacency.json uret ve dogrula")
    args = ap.parse_args()

    os.makedirs(args.out, exist_ok=True)

    provinces_json = args.provinces_json
    if provinces_json is None:
        auto_pjson = os.path.normpath(os.path.join(os.path.dirname(args.ids), "..", "world_1792_provinces.json"))
        if os.path.isfile(auto_pjson):
            provinces_json = auto_pjson

    if not args.adjacency_only:
        if not args.dem:
            raise ValueError("--dem zorunludur (yalnizca komsuluk icin --adjacency-only kullanin).")
        with Image.open(args.ids) as im:
            ids_w, ids_h = im.size
        out_w = args.out_w if args.out_w > 0 else ids_w
        out_h = args.out_h if args.out_h > 0 else ids_h

        print(f"[1/4] DEM projeksiyonu -> Miller {out_w}x{out_h} (top_pad={args.top_pad})...")
        elev = project_dem_to_miller(args.dem, out_w, out_h, top_pad=args.top_pad)
        elev = apply_1792_historical_mask(elev, args.mask_dir)
        print(f"[2/4] {args.chunks_x}x{args.chunks_y} R16 chunk + LOD piramidi...")
        bake_r16_chunks(elev, os.path.join(args.out, "chunks"), args.chunks_x, args.chunks_y, args.tile_size)
        print("[3/4] Tangent-space normal haritasi...")
        bake_normal_map(elev, os.path.join(args.out, "terrain_normal.png"))

    print("[4/4] R16_UINT id-map + kanonik adjacency.json + topoloji dogrulama...")
    bake_r16_id_map_and_adjacency(
        args.ids,
        args.out,
        provinces_json=provinces_json,
        ocean_min_px=args.ocean_min_px,
    )
    print("Tamamlandi:", args.out)


if __name__ == "__main__":
    main()