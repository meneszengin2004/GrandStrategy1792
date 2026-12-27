#!/usr/bin/env python3
"""Grand Strategy 1792 - 8K Multi-Tier Cartographic Border Baker (Victoria 3 / Copperplate style).
Generates borders_overlay.png (8192x5407 RGBA) directly from ids.png + country.png with:
  1) Zero sea bleed (0 pixels on pid == 0)
  2) International land borders: crisp anti-aliased espresso-sepia core + subtle warm umber halo
  3) Internal province borders: delicate engraved dashed hairline (triple-junction safe)
  4) Colonial/unclaimed frontiers: fine stippled frontier line
  5) Coastline ink: crisp land-side engraved shoreline
"""
import os
import numpy as np
from PIL import Image
from scipy.ndimage import distance_transform_edt, binary_dilation

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CLEAN = os.path.join(ROOT, "src", "Game.Godot", "assets", "map", "clean")

def smoothstep(edge0: float, edge1: float, x: np.ndarray) -> np.ndarray:
    t = np.clip((x - edge0) / max(edge1 - edge0, 1e-6), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)

def main():
    ids_path = os.path.join(CLEAN, "ids.png")
    cnt_path = os.path.join(CLEAN, "country.png")
    out_path = os.path.join(CLEAN, "borders_overlay.png")

    print("Loading ids.png and country.png...")
    ids_arr = np.array(Image.open(ids_path).convert("RGB"))
    pid = ids_arr[:, :, 0].astype(np.int32) + (ids_arr[:, :, 1].astype(np.int32) << 8)
    del ids_arr

    cnt_arr = np.array(Image.open(cnt_path).convert("RGB"))
    cid = (cnt_arr[:, :, 0].astype(np.int32) << 16) | (cnt_arr[:, :, 1].astype(np.int32) << 8) | cnt_arr[:, :, 2].astype(np.int32)
    del cnt_arr

    H, W = pid.shape
    print(f"Canvas: {W}x{H}")

    land = pid >= 1
    claimed = pid >= 2
    unclaimed = pid == 1
    sea = pid == 0

    # --- Detect exact 4-neighbor transition masks on land ---
    int_edge = np.zeros((H, W), dtype=bool)
    prov_edge = np.zeros((H, W), dtype=bool)
    front_edge = np.zeros((H, W), dtype=bool)
    coast_edge = np.zeros((H, W), dtype=bool)

    # Horizontal pairs (left, right)
    cl_l, cl_r = claimed[:, :-1], claimed[:, 1:]
    c_diff = cid[:, :-1] != cid[:, 1:]
    p_diff = pid[:, :-1] != pid[:, 1:]
    both_cl = cl_l & cl_r

    m_int_h = both_cl & c_diff
    m_prv_h = both_cl & (~c_diff) & p_diff
    m_frn_h = (cl_l & unclaimed[:, 1:]) | (unclaimed[:, :-1] & cl_r)
    m_cst_h = (land[:, :-1] & sea[:, 1:]) | (sea[:, :-1] & land[:, 1:])

    int_edge[:, :-1] |= m_int_h
    int_edge[:, 1:]  |= m_int_h
    prov_edge[:, :-1] |= m_prv_h
    prov_edge[:, 1:]  |= m_prv_h
    front_edge[:, :-1] |= m_frn_h
    front_edge[:, 1:]  |= m_frn_h
    coast_edge[:, :-1] |= m_cst_h & land[:, :-1]
    coast_edge[:, 1:]  |= m_cst_h & land[:, 1:]

    # Vertical pairs (top, bottom)
    cl_t, cl_b = claimed[:-1, :], claimed[1:, :]
    c_diff_v = cid[:-1, :] != cid[1:, :]
    p_diff_v = pid[:-1, :] != pid[1:, :]
    both_cl_v = cl_t & cl_b

    m_int_v = both_cl_v & c_diff_v
    m_prv_v = both_cl_v & (~c_diff_v) & p_diff_v
    m_frn_v = (cl_t & unclaimed[1:, :]) | (unclaimed[:-1, :] & cl_b)
    m_cst_v = (land[:-1, :] & sea[1:, :]) | (sea[:-1, :] & land[1:, :])

    int_edge[:-1, :] |= m_int_v
    int_edge[1:, :]  |= m_int_v
    prov_edge[:-1, :] |= m_prv_v
    prov_edge[1:, :]  |= m_prv_v
    front_edge[:-1, :] |= m_frn_v
    front_edge[1:, :]  |= m_frn_v
    coast_edge[:-1, :] |= m_cst_v & land[:-1, :]
    coast_edge[1:, :]  |= m_cst_v & land[1:, :]

    # Compute local orientation for clean dashed lines (vertical vs horizontal edges)
    prov_h = np.zeros((H, W), dtype=bool)
    prov_h[:, :-1] |= m_prv_h
    prov_h[:, 1:]  |= m_prv_h
    prov_v = np.zeros((H, W), dtype=bool)
    prov_v[:-1, :] |= m_prv_v
    prov_v[1:, :]  |= m_prv_v

    # Compute Euclidean distances (only compute inside needed land regions)
    print("Computing Euclidean distance transforms (this takes ~10-20s at 8K)...")
    d_int = distance_transform_edt(~int_edge).astype(np.float32)
    d_prv = distance_transform_edt(~prov_edge).astype(np.float32)
    d_frn = distance_transform_edt(~front_edge).astype(np.float32)
    d_cst = distance_transform_edt(~coast_edge).astype(np.float32)

    # Free raw bool masks
    del int_edge, prov_edge, front_edge, coast_edge

    # --- Output premultiplied RGBA accumulator (float32) ---
    out_rgb = np.zeros((H, W, 3), dtype=np.float32)
    out_a = np.zeros((H, W), dtype=np.float32)

    def blend_over(col_rgb, alpha_map):
        nonlocal out_rgb, out_a
        a = np.clip(alpha_map, 0.0, 1.0)
        # Standard Porter-Duff src over dst
        inv_src = 1.0 - a
        new_a = a + out_a * inv_src
        safe_a = np.maximum(new_a, 1e-6)
        for c in range(3):
            out_rgb[:, :, c] = (col_rgb[c] * a + out_rgb[:, :, c] * out_a * inv_src) / safe_a
        out_a = new_a

    # 1) Colonial / Unclaimed frontier (stippled warm sepia hairline on land)
    yy, xx = np.indices((H, W), dtype=np.int32)
    frn_dash = (((xx + yy) % 14) < 6).astype(np.float32)
    frn_alpha = (1.0 - smoothstep(0.45, 1.35, d_frn)) * frn_dash * land * 0.44
    blend_over((76.0, 58.0, 42.0), frn_alpha)
    del d_frn, frn_dash, frn_alpha

    # 2) Internal province borders (delicate engraved dashed hairline, masked away from international borders)
    # Propagate dominant dash phase cleanly using x+y modulo oriented slightly by horizontal/vertical density
    dash_phase_diag = ((xx + yy) % 16) < 9
    dash_phase_hv = (yy % 14) < 8
    dash_mask = np.where(binary_dilation(prov_h & ~prov_v, iterations=1), dash_phase_hv, dash_phase_diag).astype(np.float32)
    # Suppress dash right on top of international borders to prevent triple-junction blobs
    junction_suppress = smoothstep(1.6, 3.0, d_int)
    prv_alpha = (1.0 - smoothstep(0.45, 1.35, d_prv)) * dash_mask * junction_suppress * claimed * 0.54
    blend_over((52.0, 38.0, 27.0), prv_alpha)
    del d_prv, dash_mask, dash_phase_diag, dash_phase_hv, prov_h, prov_v, junction_suppress, prv_alpha

    # 3) Engraved coastline (strictly on land pixels => ZERO sea bleed!)
    cst_alpha = (1.0 - smoothstep(0.35, 1.45, d_cst)) * land * 0.80
    blend_over((36.0, 31.0, 26.0), cst_alpha)
    del d_cst, cst_alpha

    # 4) International border subtle antique outer halo (warm umber wash, strictly on claimed land)
    int_halo = (1.0 - smoothstep(1.4, 3.8, d_int)) * claimed * 0.24
    blend_over((62.0, 42.0, 28.0), int_halo)
    del int_halo

    # 5) International border crisp engraved espresso-sepia ink core (strictly on claimed land)
    int_core = (1.0 - smoothstep(0.85, 1.90, d_int)) * claimed * 0.92
    blend_over((29.0, 20.0, 14.0), int_core)
    del d_int, int_core

    # Final hard safety clip: NEVER emit a single pixel onto ocean (pid == 0)
    out_a *= land

    rgba = np.zeros((H, W, 4), dtype=np.uint8)
    rgba[:, :, :3] = np.clip(np.round(out_rgb), 0, 255).astype(np.uint8)
    rgba[:, :, 3] = np.clip(np.round(out_a * 255.0), 0, 255).astype(np.uint8)

    Image.fromarray(rgba, mode="RGBA").save(out_path, optimize=False)
    on_sea = int(((rgba[:, :, 3] > 0) & sea).sum())
    print(f"Saved {out_path}")
    print(f"  alpha > 0:   {(rgba[:,:,3] > 0).sum():,} px ({100*(rgba[:,:,3]>0).mean():.3f}%)")
    print(f"  alpha > 64:  {(rgba[:,:,3] > 64).sum():,} px ({100*(rgba[:,:,3]>64).mean():.3f}%)")
    print(f"  alpha > 180: {(rgba[:,:,3] > 180).sum():,} px ({100*(rgba[:,:,3]>180).mean():.3f}%)")
    print(f"  SEA BLEED (pid==0, a>0): {on_sea} px")

if __name__ == "__main__":
    main()
