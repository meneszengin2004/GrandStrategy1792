#!/usr/bin/env python3
"""
GrandStrategy1792 — 4x Seamless 512x512 PBR Yakin-Zoom Detay Dokulari
Cikti:
  - grass_farmland_{albedo,normal}.png  (RGBA: Albedo + Alpha=Height, RGB: Tangent Normal)
  - rock_cliff_{albedo,normal}.png
  - forest_floor_{albedo,normal}.png
  - desert_sand_{albedo,normal}.png
"""
import argparse
import os
import numpy as np
from PIL import Image
from scipy import ndimage


def periodic_value_noise(size: int, cells: int, rng: np.random.Generator) -> np.ndarray:
    grid = rng.random((cells, cells), dtype=np.float32)
    coords = np.linspace(0.0, cells, size, endpoint=False, dtype=np.float32)
    yy, xx = np.meshgrid(coords, coords, indexing="ij")
    ix = np.floor(xx).astype(np.int32) % cells
    iy = np.floor(yy).astype(np.int32) % cells
    ix1 = (ix + 1) % cells
    iy1 = (iy + 1) % cells
    fx = xx - np.floor(xx)
    fy = yy - np.floor(yy)
    fx = fx * fx * (3.0 - 2.0 * fx)
    fy = fy * fy * (3.0 - 2.0 * fy)
    a = grid[iy, ix]
    b = grid[iy, ix1]
    c = grid[iy1, ix]
    d = grid[iy1, ix1]
    return (a * (1.0 - fx) + b * fx) * (1.0 - fy) + (c * (1.0 - fx) + d * fx) * fy


def periodic_fbm(size: int, base_cells: int, octaves: int, seed: int, ridged: bool = False) -> np.ndarray:
    rng = np.random.default_rng(seed)
    acc = np.zeros((size, size), dtype=np.float32)
    amp = 0.55
    norm = 0.0
    cells = base_cells
    for _ in range(octaves):
        n = periodic_value_noise(size, min(cells, size // 2), rng)
        if ridged:
            n = 1.0 - np.abs(n * 2.0 - 1.0)
            n = n * n
        acc += n * amp
        norm += amp
        amp *= 0.50
        cells *= 2
    return np.clip(acc / max(norm, 1e-6), 0.0, 1.0)


def periodic_voronoi(size: int, cells: int, seed: int) -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    rng = np.random.default_rng(seed)
    px = (np.arange(cells)[None, :] + rng.uniform(0.12, 0.88, (cells, cells))).astype(np.float32)
    py = (np.arange(cells)[:, None] + rng.uniform(0.12, 0.88, (cells, cells))).astype(np.float32)
    cid = rng.random((cells, cells), dtype=np.float32)

    coords = np.linspace(0.0, cells, size, endpoint=False, dtype=np.float32)
    yy, xx = np.meshgrid(coords, coords, indexing="ij")
    gx = np.floor(xx).astype(np.int32)
    gy = np.floor(yy).astype(np.int32)

    d1 = np.full((size, size), 1e6, dtype=np.float32)
    d2 = np.full((size, size), 1e6, dtype=np.float32)
    best_id = np.zeros((size, size), dtype=np.float32)

    for oy in (-1, 0, 1):
        for ox in (-1, 0, 1):
            nx = (gx + ox) % cells
            ny = (gy + oy) % cells
            dx = (px[ny, nx] + (gx + ox - nx)) - xx
            dy = (py[ny, nx] + (gy + oy - ny)) - yy
            dist = np.sqrt(dx * dx + dy * dy)
            better1 = dist < d1
            d2 = np.where(better1, d1, np.minimum(d2, dist))
            d1 = np.where(better1, dist, d1)
            best_id = np.where(better1, cid[ny, nx], best_id)

    edge = np.clip((d2 - d1) * 2.8, 0.0, 1.0)
    return np.clip(d1, 0.0, 1.0), edge, best_id


def save_pbr_pair(out_dir: str, name: str, rgb: np.ndarray, height: np.ndarray, normal_strength: float) -> None:
    h = np.clip(height, 0.0, 1.0).astype(np.float32)
    rgba = np.concatenate([np.clip(rgb, 0.0, 1.0), h[..., None]], axis=-1)
    Image.fromarray((rgba * 255.0 + 0.5).astype(np.uint8), "RGBA").save(
        os.path.join(out_dir, f"{name}_albedo.png"), compress_level=6
    )

    # Periodic Sobel -> R=X, G=Z, B=Up (Y-up dunya detayi icin)
    gx = ndimage.sobel(h, axis=1, mode="wrap") / 8.0
    gz = ndimage.sobel(h, axis=0, mode="wrap") / 8.0
    nx = -gx * normal_strength
    nz = -gz * normal_strength
    ny = np.ones_like(h)
    inv = 1.0 / (np.sqrt(nx * nx + nz * nz + ny * ny) + 1e-8)
    nrgb = np.stack([
        np.clip((nx * inv * 0.5 + 0.5) * 255.0, 0, 255),
        np.clip((nz * inv * 0.5 + 0.5) * 255.0, 0, 255),
        np.clip((ny * inv * 0.5 + 0.5) * 255.0, 0, 255),
    ], axis=-1).astype(np.uint8)
    Image.fromarray(nrgb, "RGB").save(
        os.path.join(out_dir, f"{name}_normal.png"), compress_level=6
    )


def bake_grass_farmland(size: int, out_dir: str) -> None:
    # 18. yy kirsal tarim parselleri + cit agaclari + surulmus saban izleri
    d1, edge, cid = periodic_voronoi(size, 10, seed=1792)
    fbm_lo = periodic_fbm(size, 8, 4, seed=101)
    fbm_hi = periodic_fbm(size, 32, 3, seed=102)

    u = np.linspace(0.0, 2.0 * np.pi, size, endpoint=False, dtype=np.float32)
    yy, xx = np.meshgrid(u, u, indexing="ij")
    furrow_a = np.sin(xx * 24.0 + fbm_lo * 2.2) * 0.5 + 0.5
    furrow_b = np.sin(yy * 24.0 + fbm_lo * 2.2) * 0.5 + 0.5
    furrow = np.where(cid > 0.5, furrow_a, furrow_b)

    hedge = np.clip(1.0 - edge * 3.8, 0.0, 1.0)
    hedge = ndimage.gaussian_filter(hedge, sigma=1.1, mode="wrap")

    # Parsel renk cesitliligi: bugday altini, taze cayir, surulmus toprak, zeytinlik
    c_meadow = np.array([0.46, 0.56, 0.30], dtype=np.float32)
    c_wheat  = np.array([0.66, 0.61, 0.34], dtype=np.float32)
    c_soil   = np.array([0.45, 0.39, 0.28], dtype=np.float32)
    c_hedge  = np.array([0.22, 0.34, 0.16], dtype=np.float32)

    t1 = np.clip((cid - 0.15) * 1.8, 0.0, 1.0)[..., None]
    t2 = np.clip((cid - 0.72) * 3.5, 0.0, 1.0)[..., None]
    rgb = c_meadow * (1.0 - t1) + c_wheat * t1
    rgb = rgb * (1.0 - t2 * 0.55) + c_soil * (t2 * 0.55)
    rgb *= (0.86 + furrow[..., None] * 0.14 + (fbm_hi[..., None] - 0.5) * 0.22)
    rgb = rgb * (1.0 - hedge[..., None] * 0.72) + c_hedge * (hedge[..., None] * 0.72)

    height = np.clip(0.32 + furrow * 0.14 + fbm_hi * 0.18 + hedge * 0.42, 0.0, 1.0)
    save_pbr_pair(out_dir, "grass_farmland", rgb, height, normal_strength=6.5)


def bake_rock_cliff(size: int, out_dir: str) -> None:
    # Katmanli Alp graniti + Voronoi kaya yuzeyleri + keskin yariklar
    d1, edge, cid = periodic_voronoi(size, 14, seed=201)
    ridge_a = periodic_fbm(size, 8, 5, seed=202, ridged=True)
    ridge_b = periodic_fbm(size, 24, 4, seed=203, ridged=True)
    grain = periodic_fbm(size, 48, 3, seed=204)

    u = np.linspace(0.0, 2.0 * np.pi, size, endpoint=False, dtype=np.float32)
    yy, xx = np.meshgrid(u, u, indexing="ij")
    strata = np.sin(yy * 10.0 + ridge_a * 5.0 + np.sin(xx * 3.0) * 1.2) * 0.5 + 0.5

    cracks = np.clip(edge * 2.2, 0.0, 1.0)
    height = np.clip(ridge_a * 0.44 + ridge_b * 0.26 + strata * 0.16 + cracks * 0.24 - 0.08, 0.0, 1.0)

    c_dark = np.array([0.24, 0.23, 0.22], dtype=np.float32)
    c_mid  = np.array([0.46, 0.44, 0.40], dtype=np.float32)
    c_hi   = np.array([0.66, 0.63, 0.58], dtype=np.float32)

    h3 = height[..., None]
    rgb = c_dark * (1.0 - h3) + c_mid * h3
    rgb = rgb * (1.0 - np.clip(h3 - 0.55, 0.0, 1.0) * 1.6) + c_hi * np.clip(h3 - 0.55, 0.0, 1.0) * 1.6
    # Yarik AO koyulastirmasi + hafif liken tonu
    crevice = np.clip(1.0 - cracks, 0.0, 1.0)[..., None]
    rgb *= (1.0 - crevice * 0.42) * (0.90 + grain[..., None] * 0.20)
    save_pbr_pair(out_dir, "rock_cliff", rgb, height, normal_strength=11.0)


def bake_forest_floor(size: int, out_dir: str) -> None:
    # Sik cam/mese kanopi kumeleri + yosunlu orman tabani
    d1, edge, cid = periodic_voronoi(size, 22, seed=301)
    d2, _, cid2 = periodic_voronoi(size, 36, seed=302)
    fbm_hi = periodic_fbm(size, 32, 4, seed=303)

    canopy1 = np.clip(1.0 - d1 * 1.35, 0.0, 1.0)
    canopy2 = np.clip(1.0 - d2 * 1.40, 0.0, 1.0)
    canopy = np.maximum(canopy1, canopy2 * 0.85)
    height = np.clip(canopy * 0.72 + fbm_hi * 0.34, 0.0, 1.0)

    c_shadow = np.array([0.11, 0.17, 0.09], dtype=np.float32)
    c_pine   = np.array([0.20, 0.33, 0.15], dtype=np.float32)
    c_sun    = np.array([0.34, 0.46, 0.20], dtype=np.float32)

    h3 = height[..., None]
    rgb = c_shadow * (1.0 - h3) + c_pine * h3
    rgb = rgb * (1.0 - np.clip(h3 - 0.52, 0.0, 1.0) * 1.5) + c_sun * np.clip(h3 - 0.52, 0.0, 1.0) * 1.5
    rgb *= (0.85 + cid[..., None] * 0.25 + (fbm_hi[..., None] - 0.5) * 0.16)
    save_pbr_pair(out_dir, "forest_floor", rgb, height, normal_strength=9.5)


def bake_desert_sand(size: int, out_dir: str) -> None:
    # Ruzgarla sekillenmis keskin col kumullari + cakilli reg zemini
    fbm_lo = periodic_fbm(size, 6, 4, seed=401)
    fbm_hi = periodic_fbm(size, 32, 3, seed=402)
    u = np.linspace(0.0, 2.0 * np.pi, size, endpoint=False, dtype=np.float32)
    yy, xx = np.meshgrid(u, u, indexing="ij")

    # Asimetrik ruzgar kumulu sirtlari
    phase = xx * 10.0 + yy * 4.0 + fbm_lo * 5.2
    ripple = 0.5 + 0.5 * np.sin(phase + 0.42 * np.sin(phase))
    micro_rip = 0.5 + 0.5 * np.sin(xx * 34.0 + yy * 14.0 + fbm_lo * 8.0)
    height = np.clip(ripple * 0.58 + micro_rip * 0.16 + fbm_hi * 0.26, 0.0, 1.0)

    c_trough = np.array([0.58, 0.46, 0.30], dtype=np.float32)
    c_crest  = np.array([0.82, 0.70, 0.49], dtype=np.float32)
    h3 = height[..., None]
    rgb = c_trough * (1.0 - h3) + c_crest * h3
    rgb *= (0.92 + fbm_hi[..., None] * 0.16)
    save_pbr_pair(out_dir, "desert_sand", rgb, height, normal_strength=7.5)


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True)
    ap.add_argument("--size", type=int, default=512)
    args = ap.parse_args()
    os.makedirs(args.out, exist_ok=True)
    bake_grass_farmland(args.size, args.out)
    bake_rock_cliff(args.size, args.out)
    bake_forest_floor(args.size, args.out)
    bake_desert_sand(args.size, args.out)
    print(f"4 PBR detay seti uretildi ({args.size}x{args.size}): {args.out}")


if __name__ == "__main__":
    main()