#!/usr/bin/env python3
"""Generate crisp 1792 historical flag textures (192x128 PNG) for GrandStrategy1792.

Covers all 79 countries in src/Game.Godot/assets/data/economy_1792.json.
Output: src/Game.Godot/assets/flags/<TAG>.png
"""
import json
import math
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
ECON_PATH = ROOT / "src" / "Game.Godot" / "assets" / "data" / "economy_1792.json"
OUT_DIR = ROOT / "src" / "Game.Godot" / "assets" / "flags"
W, H = 192, 128


def new_flag(bg="#882222"):
    im = Image.new("RGBA", (W, H), bg)
    return im, ImageDraw.Draw(im)


def h_stripes(colors):
    im, d = new_flag(colors[0])
    n = len(colors)
    for i, c in enumerate(colors):
        y0 = int(round(i * H / n))
        y1 = int(round((i + 1) * H / n))
        d.rectangle([0, y0, W, y1], fill=c)
    return im, d


def v_stripes(colors):
    im, d = new_flag(colors[0])
    n = len(colors)
    for i, c in enumerate(colors):
        x0 = int(round(i * W / n))
        x1 = int(round((i + 1) * W / n))
        d.rectangle([x0, 0, x1, H], fill=c)
    return im, d


def draw_star(d, cx, cy, r_out, r_in, fill, points=5, rot=-math.pi / 2):
    pts = []
    for i in range(points * 2):
        r = r_out if i % 2 == 0 else r_in
        a = rot + i * math.pi / points
        pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    d.polygon(pts, fill=fill)


def draw_crescent_star(d, cx, cy, r, fg="#ffffff", bg="#a81c24", star_pts=8, star_off=0.72):
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=fg)
    r2 = r * 0.80
    dx = r * 0.24
    d.ellipse([cx + dx - r2, cy - r2, cx + dx + r2, cy + r2], fill=bg)
    draw_star(d, cx + r * star_off, cy, r * 0.34, r * 0.14, fg, points=star_pts, rot=0)


def draw_nordic_cross(d, bg, cross, inner=None):
    d.rectangle([0, 0, W, H], fill=bg)
    cx = int(W * 0.36)
    cy = H // 2
    t = 24
    d.rectangle([cx - t // 2, 0, cx + t // 2, H], fill=cross)
    d.rectangle([0, cy - t // 2, W, cy + t // 2], fill=cross)
    if inner:
        ti = 12
        d.rectangle([cx - ti // 2, 0, cx + ti // 2, H], fill=inner)
        d.rectangle([0, cy - ti // 2, W, cy + ti // 2], fill=inner)


def draw_union_jack_1792(im, x0=0, y0=0, w=W, h=H):
    """Great Britain 1707-1801 King's Colours (no St. Patrick's saltire)."""
    d = ImageDraw.Draw(im)
    d.rectangle([x0, y0, x0 + w, y0 + h], fill="#012169")
    # White saltire
    sw = max(6, int(min(w, h) * 0.19))
    d.line([(x0, y0), (x0 + w, y0 + h)], fill="#ffffff", width=sw)
    d.line([(x0 + w, y0), (x0, y0 + h)], fill="#ffffff", width=sw)
    # Red St. George cross with white fimbriation
    cw = max(8, int(min(w, h) * 0.28))
    cr = max(5, int(min(w, h) * 0.17))
    cx, cy = x0 + w // 2, y0 + h // 2
    d.rectangle([x0, cy - cw // 2, x0 + w, cy + cw // 2], fill="#ffffff")
    d.rectangle([cx - cw // 2, y0, cx + cw // 2, y0 + h], fill="#ffffff")
    d.rectangle([x0, cy - cr // 2, x0 + w, cy + cr // 2], fill="#c8102e")
    d.rectangle([cx - cr // 2, y0, cx + cr // 2, y0 + h], fill="#c8102e")


def draw_canton_crest(d, cx, cy, r, fill, outline="#4a3210"):
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=fill, outline=outline, width=2)


def add_subtle_cloth_finish(im: Image.Image) -> Image.Image:
    """Add gentle woven sheen + subtle vignette so flags feel painted, not flat."""
    arr = np.array(im, dtype=np.float32)
    yy, xx = np.mgrid[0:H, 0:W]
    # Soft diagonal wave sheen
    wave = np.sin(xx / 28.0 + yy / 65.0) * 8.0 + np.sin(xx / 11.0) * 2.5
    # Subtle edge vignette
    dx = (xx - W / 2.0) / (W / 2.0)
    dy = (yy - H / 2.0) / (H / 2.0)
    vig = np.clip(1.0 - (dx * dx + dy * dy) * 0.10, 0.86, 1.0)
    for c in range(3):
        arr[:, :, c] = np.clip((arr[:, :, c] + wave) * vig, 0, 255)
    out = Image.fromarray(arr.astype(np.uint8), mode="RGBA")
    # Crisp dark hairline inner border
    d = ImageDraw.Draw(out)
    d.rectangle([0, 0, W - 1, H - 1], outline=(24, 18, 12, 220), width=2)
    return out


def build_flag(tag: str) -> Image.Image:
    # --- TIER 1 GREAT POWERS ---
    if tag == "OTT":
        # 1792 Ottoman red naval/imperial ensign (crescent & 8-pointed star)
        im, d = new_flag("#a81c24")
        draw_crescent_star(d, W * 0.44, H * 0.50, 32, fg="#f7f1e3", bg="#a81c24", star_pts=8, star_off=0.95)
    elif tag == "FRA":
        # 1792 Kingdom of France / Constitutional tricolour (red-white-blue or blue-white-red)
        im, d = v_stripes(["#002395", "#f6f5f0", "#ed2939"])
    elif tag == "GBR":
        im, _ = new_flag("#012169")
        draw_union_jack_1792(im)
    elif tag == "RUS":
        im, d = h_stripes(["#f5f5f5", "#0039a6", "#d52b1e"])
    elif tag == "HAB":
        # Habsburg imperial black-gold bicolour
        im, d = h_stripes(["#1f1d1a", "#e8b923"])
        draw_canton_crest(d, W // 2, H // 2, 16, "#a61e22", "#e8b923")
    elif tag == "PRU":
        im, d = h_stripes(["#f5f4f0", "#f5f4f0", "#f5f4f0"])
        d.rectangle([0, 0, W, 14], fill="#1b1c1e")
        d.rectangle([0, H - 14, W, H], fill="#1b1c1e")
        # Stylized black eagle silhouette
        cx, cy = W // 2, H // 2
        d.ellipse([cx - 18, cy - 22, cx + 18, cy + 20], fill="#18191b")
        d.polygon([(cx - 42, cy - 8), (cx - 14, cy - 16), (cx - 14, cy + 12)], fill="#18191b")
        d.polygon([(cx + 42, cy - 8), (cx + 14, cy - 16), (cx + 14, cy + 12)], fill="#18191b")
        d.ellipse([cx - 8, cy - 32, cx + 8, cy - 18], fill="#18191b")
        d.ellipse([cx - 4, cy - 40, cx + 4, cy - 32], fill="#d4a017")
    elif tag == "SPA":
        # 1785 Spanish naval/national ensign
        im, d = h_stripes(["#aa151b", "#f1bf00", "#f1bf00", "#aa151b"])
        draw_canton_crest(d, int(W * 0.30), H // 2, 16, "#aa151b", "#f1bf00")
        d.ellipse([int(W * 0.30) - 9, H // 2 - 9, int(W * 0.30) + 9, H // 2 + 9], fill="#f7e7b4")
    elif tag == "QNG":
        # Qing yellow imperial banner with stylised dragon coil & red sun pearl
        im, d = new_flag("#e4b429")
        d.ellipse([28, 22, 62, 56], fill="#c82822")
        d.arc([42, 26, 152, 108], start=190, end=30, fill="#1f4c8f", width=11)
        d.arc([64, 38, 160, 106], start=10, end=170, fill="#1f4c8f", width=9)
        d.polygon([(140, 44), (166, 36), (156, 58)], fill="#1f4c8f")

    # --- TIER 2 ---
    elif tag == "PLC":
        im, d = h_stripes(["#b81d2a", "#f5f4f0", "#b81d2a"])
        draw_canton_crest(d, W // 2, H // 2, 15, "#f5f4f0", "#b81d2a")
    elif tag == "USA":
        # 1792 15-stripe / 15-star US flag
        cols = ["#b22234" if i % 2 == 0 else "#f6f5f0" for i in range(13)]
        im, d = h_stripes(cols)
        d.rectangle([0, 0, int(W * 0.42), int(H * 7 / 13)], fill="#3c3b6e")
        for r in range(3):
            for c in range(5):
                draw_star(d, 11 + c * 14, 11 + r * 17, 4.2, 1.8, "#ffffff")
    elif tag == "PRT":
        im, d = new_flag("#f5f4f0")
        cx, cy = W // 2, H // 2
        d.rectangle([cx - 24, cy - 30, cx + 24, cy + 16], fill="#c8102e")
        d.ellipse([cx - 24, cy - 10, cx + 24, cy + 32], fill="#c8102e")
        d.rectangle([cx - 14, cy - 18, cx + 14, cy + 16], fill="#f5f4f0")
        d.ellipse([cx - 14, cy - 4, cx + 14, cy + 20], fill="#f5f4f0")
        for sx, sy in [(cx, cy - 8), (cx, cy + 10), (cx - 8, cy + 1), (cx + 8, cy + 1), (cx, cy + 1)]:
            d.ellipse([sx - 3, sy - 4, sx + 3, sy + 4], fill="#003893")
        d.rectangle([cx - 18, cy - 40, cx + 18, cy - 31], fill="#e8b923")
    elif tag == "SWE":
        im, d = new_flag("#005293")
        draw_nordic_cross(d, "#005293", "#fecb00")
    elif tag == "DAN":
        im, d = new_flag("#c8102e")
        draw_nordic_cross(d, "#c8102e", "#f7f5f0")
    elif tag == "NED":
        im, d = h_stripes(["#ae1c28", "#f6f5f0", "#21468b"])
    elif tag == "PER":
        im, d = h_stripes(["#239f40", "#f4f2eb", "#da0000"])
        d.ellipse([W // 2 - 14, H // 2 - 14, W // 2 + 14, H // 2 + 14], fill="#d9a62e")
    elif tag == "JAP":
        im, d = new_flag("#f4efe4")
        d.ellipse([W // 2 - 28, H // 2 - 28, W // 2 + 28, H // 2 + 28], fill="#1f1d1a")
        d.ellipse([W // 2 - 20, H // 2 - 20, W // 2 + 20, H // 2 + 20], fill="#d6b45a")
        d.ellipse([W // 2 - 12, H // 2 - 12, W // 2 + 12, H // 2 + 12], fill="#1f1d1a")
    elif tag == "MAR":
        im, d = new_flag("#e8751a")
        d.polygon([(0, 0), (W, 0), (W * 0.84, H * 0.5), (W, H), (0, H)], fill="#f28c28")
        d.polygon([(W * 0.84, H * 0.5), (W, 0), (W, H)], fill="#b84a10")
        draw_canton_crest(d, W // 2 - 12, H // 2, 22, "#f8d249", "#9a3c0c")
    elif tag == "MYS":
        im, d = h_stripes(["#1f6f43", "#c8102e"])
        d.ellipse([W // 2 - 18, H // 2 - 18, W // 2 + 18, H // 2 + 18], fill="#e8b923")

    # --- EUROPE T3 ---
    elif tag == "NAP":
        im, d = new_flag("#f6f5f0")
        draw_canton_crest(d, W // 2, H // 2, 22, "#d4a017", "#1f4c8f")
        d.ellipse([W // 2 - 12, H // 2 - 12, W // 2 + 12, H // 2 + 12], fill="#c8102e")
    elif tag == "SAR":
        im, d = new_flag("#0f3a7d")
        d.rectangle([0, 0, 72, 48], fill="#c8102e")
        d.rectangle([30, 0, 42, 48], fill="#f7f5f0")
        d.rectangle([0, 18, 72, 30], fill="#f7f5f0")
    elif tag == "PAP":
        im, d = v_stripes(["#e8b923", "#f6f5f0"])
        draw_canton_crest(d, int(W * 0.75), H // 2, 16, "#d4a017", "#9a7412")
    elif tag == "VEN":
        im, d = new_flag("#a61c24")
        d.rectangle([8, 8, W - 8, H - 8], outline="#e8b923", width=4)
        d.ellipse([W // 2 - 22, H // 2 - 18, W // 2 + 22, H // 2 + 18], fill="#e8b923")
    elif tag == "TUS":
        im, d = h_stripes(["#c8102e", "#f6f5f0", "#c8102e"])
        draw_canton_crest(d, W // 2, H // 2, 15, "#e8b923", "#8a1c22")
    elif tag == "BAV":
        im, d = new_flag("#f6f5f0")
        for x in range(-32, W + 32, 32):
            for y in range(-32, H + 32, 32):
                d.polygon([(x, y), (x + 16, y - 16), (x + 32, y), (x + 16, y + 16)], fill="#2f80c4")
    elif tag == "SAX":
        im, d = h_stripes(["#f6f5f0", "#1f7a3f"])
    elif tag == "HAN":
        im, d = h_stripes(["#e8b923", "#f6f5f0"])
        d.ellipse([W // 2 - 18, H // 2 - 18, W // 2 + 18, H // 2 + 18], fill="#c8102e")
    elif tag == "WUR":
        im, d = h_stripes(["#1f1d1a", "#c8102e"])
    elif tag == "SUI":
        im, d = new_flag("#d52b1e")
        d.rectangle([W // 2 - 12, H // 2 - 34, W // 2 + 12, H // 2 + 34], fill="#ffffff")
        d.rectangle([W // 2 - 34, H // 2 - 12, W // 2 + 34, H // 2 + 12], fill="#ffffff")
    elif tag == "WAL":
        im, d = h_stripes(["#26539c", "#e8b923", "#c8102e"])
        draw_canton_crest(d, W // 2, H // 2, 13, "#1f1d1a", "#e8b923")
    elif tag == "MOL":
        im, d = new_flag("#3b648f")
        d.rectangle([10, 10, W - 10, H - 10], outline="#d4a017", width=3)
        draw_canton_crest(d, W // 2, H // 2, 18, "#8c2424", "#e8b923")
    elif tag == "RAG":
        im, d = new_flag("#f4efe4")
        d.rectangle([0, 0, W, 16], fill="#1f4c8f")
        d.rectangle([0, H - 16, W, H], fill="#1f4c8f")
        draw_canton_crest(d, W // 2, H // 2, 20, "#a61c24", "#e8b923")

    # --- NORTH AFRICA & MIDDLE EAST ---
    elif tag == "MOR":
        im, d = new_flag("#c1272d")
        draw_star(d, W // 2, H // 2, 24, 10, "#006233", points=5)
    elif tag == "ALG":
        im, d = h_stripes(["#a81c24", "#e8b923", "#a81c24"])
        draw_crescent_star(d, W // 2, H // 2, 18, fg="#1f1d1a", bg="#e8b923", star_pts=6, star_off=0.75)
    elif tag == "TUN":
        im, d = new_flag("#a81c24")
        d.ellipse([W // 2 - 28, H // 2 - 28, W // 2 + 28, H // 2 + 28], fill="#f7f5f0")
        draw_crescent_star(d, W // 2 - 3, H // 2, 18, fg="#a81c24", bg="#f7f5f0", star_pts=5, star_off=0.80)
    elif tag == "TRP":
        im, d = new_flag("#1e6e43")
        draw_crescent_star(d, W // 2 - 20, H // 2, 16, fg="#f5f4f0", bg="#1e6e43", star_pts=5, star_off=0.75)
        draw_crescent_star(d, W // 2 + 20, H // 2, 16, fg="#f5f4f0", bg="#1e6e43", star_pts=5, star_off=0.75)
    elif tag == "NEJ":
        im, d = new_flag("#186a3b")
        d.rectangle([0, 0, 26, H], fill="#f5f4f0")
        d.line([(56, H // 2 + 10), (146, H // 2 + 10)], fill="#f5f4f0", width=6)
    elif tag == "ETH":
        im, d = h_stripes(["#238840", "#f2c926", "#c8102e"])
    elif tag == "AFG":
        im, d = new_flag("#1f1d1a")
        d.rectangle([0, 0, 24, H], fill="#c8102e")
        d.rectangle([W - 24, 0, W, H], fill="#1f7a3f")
        draw_canton_crest(d, W // 2, H // 2, 18, "#e8b923", "#1f1d1a")

    # --- ASIA ---
    elif tag == "KOR":
        im, d = new_flag("#f5efe4")
        d.ellipse([W // 2 - 26, H // 2 - 26, W // 2 + 26, H // 2 + 26], fill="#c8102e")
        d.pieslice([W // 2 - 26, H // 2 - 26, W // 2 + 26, H // 2 + 26], start=0, end=180, fill="#003478")
    elif tag == "DAI":
        im, d = new_flag("#e8b923")
        d.ellipse([W // 2 - 22, H // 2 - 22, W // 2 + 22, H // 2 + 22], fill="#c8102e")
    elif tag == "BUR":
        im, d = new_flag("#f5f4f0")
        d.ellipse([W // 2 - 26, H // 2 - 26, W // 2 + 26, H // 2 + 26], fill="#1f7a3f")
        d.ellipse([W // 2 - 14, H // 2 - 14, W // 2 + 14, H // 2 + 14], fill="#e8b923")
    elif tag == "SIA":
        im, d = new_flag("#b81d2a")
        d.ellipse([W // 2 - 22, H // 2 - 18, W // 2 + 22, H // 2 + 18], fill="#f5f4f0")
    elif tag == "NEP":
        im, d = new_flag("#c8102e")
        d.rectangle([0, 0, W, H], fill="#1e2430")
        d.polygon([(0, 0), (118, H // 2), (0, H)], fill="#c8102e", outline="#003893")
        draw_star(d, 38, H // 2 + 18, 13, 6, "#f5f4f0", points=8)
    elif tag == "BEN":
        im, d = h_stripes(["#1f6f43", "#d9a62e", "#1f6f43"])
    elif tag == "HYD":
        im, d = h_stripes(["#e8b923", "#1f1d1a", "#f5f4f0", "#e8b923"])
    elif tag == "AVD":
        im, d = new_flag("#2d6e46")
        draw_crescent_star(d, W // 2, H // 2, 22, fg="#e8b923", bg="#2d6e46", star_pts=6, star_off=0.8)
    elif tag == "LAH":
        im, d = new_flag("#d98b26")
        draw_canton_crest(d, W // 2, H // 2, 20, "#1f4c8f", "#f5f4f0")

    # --- BRITISH COLONIES ---
    elif tag in {"IRE", "BIN", "MAD", "QUE", "RUP", "ACA", "GUY", "BAH", "TCA", "DOM", "AIA"}:
        im, d = new_flag("#b81d2a")
        draw_union_jack_1792(im, 0, 0, 92, 60)
        badge = {
            "IRE": "#1f7a3f", "BIN": "#e8b923", "MAD": "#d97724", "QUE": "#5b5696",
            "RUP": "#a86b58", "ACA": "#7c9086", "GUY": "#2b6f9e", "BAH": "#28a9b8",
            "TCA": "#3f8ca8", "DOM": "#6b4f8c", "AIA": "#5c9e82",
        }[tag]
        draw_canton_crest(d, int(W * 0.74), int(H * 0.60), 17, badge, "#f5f4f0")

    # --- SPANISH COLONIES ---
    elif tag in {"NSP", "NGR", "PEU", "RDP", "CHL", "FLA", "LOU", "PHI", "SGU"}:
        im, d = h_stripes(["#aa151b", "#f1bf00", "#f1bf00", "#aa151b"])
        badge = {
            "NSP": "#1f7a3f", "NGR": "#c99132", "PEU": "#5d9aa6", "RDP": "#3b75b8",
            "CHL": "#c47451", "FLA": "#4d8cd4", "LOU": "#b56852", "PHI": "#6d598a",
            "SGU": "#3d8754",
        }[tag]
        draw_canton_crest(d, int(W * 0.30), H // 2, 16, badge, "#aa151b")

    # --- PORTUGUESE COLONIES ---
    elif tag in {"BRA", "PEA", "PGU", "GOA"}:
        im, d = new_flag("#f4f2eb")
        accent = {"BRA": "#238840", "PEA": "#3b7a57", "PGU": "#7c6d42", "GOA": "#c97b32"}[tag]
        d.rectangle([0, 0, W, 16], fill=accent)
        d.rectangle([0, H - 16, W, H], fill=accent)
        draw_canton_crest(d, W // 2, H // 2, 22, "#003893", "#e8b923")

    # --- DUTCH COLONIES ---
    elif tag in {"DEI", "CEY", "ANT", "CAP"}:
        im, d = h_stripes(["#ae1c28", "#f6f5f0", "#21468b"])
        badge = {"DEI": "#cf7b34", "CEY": "#2d8a68", "ANT": "#3b75b8", "CAP": "#4f8a48"}[tag]
        draw_canton_crest(d, W // 2, H // 2, 14, badge, "#f6f5f0")

    # --- FRENCH COLONIES ---
    elif tag in {"SDM", "SMA", "SBH", "SEN"}:
        im, d = v_stripes(["#002395", "#f6f5f0", "#ed2939"])
        badge = {"SDM": "#4a789c", "SMA": "#5a9c7a", "SBH": "#b88a44", "SEN": "#2f8c54"}[tag]
        draw_canton_crest(d, W // 2, H // 2, 13, badge, "#f6f5f0")

    else:
        im, d = h_stripes(["#3c5a7a", "#d9c7a3", "#7a3b3b"])
        draw_canton_crest(d, W // 2, H // 2, 14, "#e8b923", "#2b2118")

    return add_subtle_cloth_finish(im)


def main() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    data = json.loads(ECON_PATH.read_text(encoding="utf-8"))
    countries = data.get("countries", data.get("Countries", []))
    tags = [c["tag"] for c in countries if c.get("tag")]

    sheet_cols = 10
    sheet_rows = math.ceil(len(tags) / sheet_cols)
    cell_w, cell_h = 100, 74
    sheet = Image.new("RGBA", (sheet_cols * cell_w, sheet_rows * cell_h), (24, 22, 20, 255))
    sd = ImageDraw.Draw(sheet)

    for idx, tag in enumerate(tags):
        im = build_flag(tag)
        im.save(OUT_DIR / f"{tag}.png", optimize=True)
        # Paste into contact sheet
        thumb = im.resize((90, 60), Image.LANCZOS)
        gx = (idx % sheet_cols) * cell_w + 5
        gy = (idx // sheet_cols) * cell_h + 2
        sheet.paste(thumb, (gx, gy), thumb)
        sd.text((gx + 2, gy + 61), tag, fill=(235, 225, 200))

    preview = ROOT / "artifacts_flags_preview.png"
    sheet.save(preview)
    print(f"Generated {len(tags)} flags in {OUT_DIR}")


if __name__ == "__main__":
    main()
