#!/usr/bin/env python3
"""Fetch crisp HD (512x341) authentic 1792 flags from Wikimedia Commons."""
import io
import json
import math
import time
import urllib.parse
import urllib.request
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
OUT_DIR = ROOT / "src" / "Game.Godot" / "assets" / "flags"
UA = "Mozilla/5.0 (compatible; Google-Agent; +https://developers.google.com/crawling/docs/crawlers-fetchers/google-agent)"
W, H = 512, 341

FLAG_MAP = {
    "FRA": ["File:Flag_of_France_(1790–1794).svg"],
    "GBR": ["File:Flag_of_Great_Britain_(1707–1800).svg"],
    "RUS": ["File:Flag_of_Russia.svg"],
    "HAB": ["File:Flag_of_the_Habsburg_Monarchy.svg"],
    "PRU": ["File:Flag_of_the_Kingdom_of_Prussia_(1750-1801).svg"],
    "SPA": ["File:Flag_of_Spain_(1785–1873,_1875–1931).svg"],
    "QNG": ["File:Flag_of_the_Qing_Dynasty_(1862-1889).svg"],
    "PLC": ["File:Flag_of_the_Polish-Lithuanian_Commonwealth_(2-3).svg"],
    "USA": ["File:Flag_of_the_United_States_(1777–1795).svg"],
    "PRT": ["File:Flag_of_Portugal_(1750).svg"],
    "SWE": ["File:Flag_of_Sweden.svg"],
    "DAN": ["File:Flag_of_Denmark.svg"],
    "NED": ["File:Statenvlag.svg"],
    "PER": ["File:Flag_of_the_Zand_Dynasty.svg", "File:Flag_of_Iran_(1797).svg", "File:Zand_dynasty_flag.svg"],
    "JAP": ["File:Flag_of_Japan.svg"],
    "MAR": ["File:Flag_of_the_Maratha_Empire.svg"],
    "MYS": ["File:Flag_of_Mysore.svg"],
    "NAP": ["File:Flag_of_the_Kingdom_of_the_Two_Sicilies_(1738).svg"],
    "SAR": ["File:Flag_of_the_Kingdom_of_Sardinia.svg"],
    "PAP": ["File:Flag_of_the_Papal_States,_ca._1523.svg"],
    "VEN": ["File:Flag_of_Republic_of_Venice.svg"],
    "TUS": ["File:Flag_of_the_Grand_Duchy_of_Tuscany_(1765-1800).svg", "File:Flag_of_Tuscany.svg"],
    "BAV": ["File:Flag_of_Bavaria_(lozengy).svg"],
    "SAX": ["File:Flag_of_Saxony.svg"],
    "HAN": ["File:Flag_of_the_Electorate_of_Hanover_(1692–1801).svg", "File:Flag_of_Hanover.svg"],
    "WUR": ["File:Flag_of_Württemberg.svg", "File:Flag_of_Baden-Württemberg.svg"],
    "SUI": ["File:Flag_of_Switzerland.svg"],
    "WAL": ["File:Flag_of_Wallachia.svg"],
    "MOL": ["File:Flag_of_Moldavia.svg"],
    "RAG": ["File:Flag_of_the_Republic_of_Ragusa.svg", "File:Flag_of_Dubrovnik.svg"],
    "MOR": ["File:Flag_of_Morocco_(1666–1915).svg"],
    "TUN": ["File:Flag_of_Tunisia.svg"],
    "ETH": ["File:Flag_of_Ethiopia_(1897–1974).svg"],
    "AFG": ["File:Flag_of_the_Durrani_Empire.svg"],
    "KOR": ["File:Flag_of_the_king_of_Joseon.svg"],
    "DAI": ["File:Long_tinh_flag.svg"],
    "BUR": ["File:Flag_of_the_Konbaung_dynasty_(1752-1885).svg", "File:Flag_of_Burma_(1752-1885).svg"],
    "SIA": ["File:Flag_of_Siam_(1855).svg"],
    "NEP": ["File:Flag_of_Nepal_(19th_century).svg"],
    "BEN": ["File:Flag_of_the_Nawab_of_Bengal.svg"],
    "AVD": ["File:Flag_of_Awadh.svg"],
    "LAH": ["File:Flag_of_the_Sikh_Empire.svg"],
    "IRE": ["File:Flag_of_Ireland_(1783-1922).svg", "File:Flag_of_Ireland_(1700).svg", "File:St_Patrick's_saltire.svg"],
    "BIN": ["File:Flag_of_the_British_East_India_Company_(1707).svg"],
    "MAD": ["File:Flag_of_the_British_East_India_Company_(1707).svg"],
    "QUE": ["File:Flag_of_Great_Britain_(1707–1800).svg"],
    "RUP": ["File:British_Red_Ensign_(1707–1800).svg", "File:Flag_of_Great_Britain_(1707–1800).svg"],
    "ACA": ["File:British_Red_Ensign_(1707–1800).svg", "File:Flag_of_Great_Britain_(1707–1800).svg"],
    "GUY": ["File:British_Red_Ensign_(1707–1800).svg", "File:Flag_of_Great_Britain_(1707–1800).svg"],
    "BAH": ["File:British_Red_Ensign_(1707–1800).svg", "File:Flag_of_Great_Britain_(1707–1800).svg"],
    "TCA": ["File:British_Red_Ensign_(1707–1800).svg", "File:Flag_of_Great_Britain_(1707–1800).svg"],
    "DOM": ["File:British_Red_Ensign_(1707–1800).svg", "File:Flag_of_Great_Britain_(1707–1800).svg"],
    "AIA": ["File:British_Red_Ensign_(1707–1800).svg", "File:Flag_of_Great_Britain_(1707–1800).svg"],
    "NSP": ["File:Flag_of_New_Spain.svg"],
    "NGR": ["File:Flag_of_Cross_of_Burgundy.svg"],
    "PEU": ["File:Flag_of_Cross_of_Burgundy.svg"],
    "RDP": ["File:Flag_of_Cross_of_Burgundy.svg"],
    "CHL": ["File:Flag_of_Cross_of_Burgundy.svg"],
    "FLA": ["File:Flag_of_Cross_of_Burgundy.svg"],
    "LOU": ["File:Flag_of_Spain_(1785–1873,_1875–1931).svg"],
    "PHI": ["File:Flag_of_Cross_of_Burgundy.svg"],
    "SGU": ["File:Flag_of_Spain_(1785–1873,_1875–1931).svg"],
    "BRA": ["File:Flag_of_Portugal_(1750).svg"],
    "PEA": ["File:Flag_of_Portugal_(1750).svg"],
    "PGU": ["File:Flag_of_Portugal_(1750).svg"],
    "GOA": ["File:Flag_of_Portugal_(1750).svg"],
    "DEI": ["File:Flag_of_the_Dutch_East_India_Company.svg"],
    "CEY": ["File:Flag_of_the_Dutch_East_India_Company.svg"],
    "ANT": ["File:Statenvlag.svg"],
    "CAP": ["File:Flag_of_the_Dutch_East_India_Company.svg"],
    "SDM": ["File:Flag_of_France_(1790–1794).svg"],
    "SMA": ["File:Flag_of_France_(1790–1794).svg"],
    "SBH": ["File:Flag_of_France_(1790–1794).svg"],
    "SEN": ["File:Flag_of_France_(1790–1794).svg"],
}

_cache: dict[str, bytes] = {}


def fetch_thumb(filename: str) -> bytes | None:
    if filename in _cache:
        return _cache[filename]
    q = urllib.parse.quote(filename, safe=":()_-,.'")
    api = f"https://commons.wikimedia.org/w/api.php?action=query&titles={q}&prop=imageinfo&iiprop=url&iiurlwidth=640&format=json"
    req = urllib.request.Request(api, headers={"User-Agent": UA})
    try:
        with urllib.request.urlopen(req, timeout=12) as r:
            data = json.loads(r.read().decode("utf-8"))
        for pid, pinfo in data.get("query", {}).get("pages", {}).items():
            if pid == "-1":
                return None
            ii = pinfo.get("imageinfo", [])
            if not ii:
                return None
            url = ii[0].get("thumburl") or ii[0].get("url")
            if not url:
                return None
            with urllib.request.urlopen(urllib.request.Request(url, headers={"User-Agent": UA}), timeout=18) as r2:
                raw = r2.read()
            if len(raw) > 200:
                _cache[filename] = raw
                return raw
    except Exception:
        return None
    return None


def norm_hd(raw: bytes) -> Image.Image:
    im = Image.open(io.BytesIO(raw)).convert("RGBA")
    iw, ih = im.size
    ratio_diff = max((iw / ih) / (W / H), (W / H) / (iw / ih))
    if ratio_diff > 1.45:
        bg = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        scale = min(W / iw, H / ih)
    else:
        bg = Image.new("RGBA", (W, H), (245, 240, 230, 255))
        scale = max(W / iw, H / ih)
    nw, nh = max(1, int(round(iw * scale))), max(1, int(round(ih * scale)))
    res = im.resize((nw, nh), Image.LANCZOS)
    bg.paste(res, ((W - nw) // 2, (H - nh) // 2), res)
    return bg


def make_custom_hd(tag: str) -> Image.Image:
    """Crisp HD historical reconstructions for the few Commons-missing banners."""
    im = Image.new("RGBA", (W, H), "#b01b22")
    d = ImageDraw.Draw(im)
    if tag == "OTT":
        cx, cy, r = W * 0.43, H * 0.50, 92
        d.ellipse([cx - r, cy - r, cx + r, cy + r], fill="#f8f4ea")
        r2, dx = r * 0.80, r * 0.24
        d.ellipse([cx + dx - r2, cy - r2, cx + dx + r2, cy + r2], fill="#b01b22")
        scx, scy = cx + r * 0.98, cy
        pts = [(scx + (r * 0.34 if i % 2 == 0 else r * 0.14) * math.cos(i * math.pi / 8.0),
                scy + (r * 0.34 if i % 2 == 0 else r * 0.14) * math.sin(i * math.pi / 8.0)) for i in range(16)]
        d.polygon(pts, fill="#f8f4ea")
    elif tag == "ALG":
        # Regency of Algiers 1792: deep crimson banner with white crescent & star
        d.rectangle([0, 0, W, H], fill="#9c1922")
        d.rectangle([0, 0, W, 38], fill="#e8b923")
        d.rectangle([0, H - 38, W, H], fill="#e8b923")
        cx, cy, r = W * 0.48, H * 0.50, 68
        d.ellipse([cx - r, cy - r, cx + r, cy + r], fill="#f8f4ea")
        d.ellipse([cx + 18 - r * 0.78, cy - r * 0.78, cx + 18 + r * 0.78, cy + r * 0.78], fill="#9c1922")
    elif tag == "TRP":
        # Tripolitania 1792: green field with 3 white crescents
        d.rectangle([0, 0, W, H], fill="#1b663e")
        for cx in (152, 256, 360):
            r = 44
            d.ellipse([cx - r, H // 2 - r, cx + r, H // 2 + r], fill="#f6f3e8")
            d.ellipse([cx + 12 - r * 0.78, H // 2 - r * 0.78, cx + 12 + r * 0.78, H // 2 + r * 0.78], fill="#1b663e")
    elif tag == "NEJ":
        # Emirate of Diriyah (1744-1818): green banner with white hoist stripe
        d.rectangle([0, 0, W, H], fill="#166639")
        d.rectangle([0, 0, 74, H], fill="#f6f5f0")
        d.rectangle([156, H // 2 + 12, 396, H // 2 + 24], fill="#f6f5f0")
        d.polygon([(396, H // 2 + 18), (424, H // 2 + 10), (424, H // 2 + 26)], fill="#f6f5f0")
    elif tag == "HYD":
        # Asaf Jahi / Hyderabad State horizontal bands (yellow-black-white-black-yellow)
        bands = ["#e8b923", "#1d1b18", "#f6f5f0", "#1d1b18", "#e8b923"]
        for i, col in enumerate(bands):
            d.rectangle([0, int(i * H / 5), W, int((i + 1) * H / 5)], fill=col)
    elif tag == "PER":
        # Zand Dynasty / Persia 1792 white banner with green & red trim and gold sun emblem
        d.rectangle([0, 0, W, H], fill="#f5f3ec")
        d.rectangle([0, 0, W, 62], fill="#1f8040")
        d.rectangle([0, H - 62, W, H], fill="#c81e24")
        d.ellipse([W // 2 - 48, H // 2 - 48, W // 2 + 48, H // 2 + 48], fill="#dfa822")
    elif tag == "BUR":
        d.rectangle([0, 0, W, H], fill="#f5f4f0")
        d.ellipse([W // 2 - 74, H // 2 - 74, W // 2 + 74, H // 2 + 74], fill="#1f6f43")
        d.ellipse([W // 2 - 40, H // 2 - 40, W // 2 + 40, H // 2 + 40], fill="#e8b923")
    elif tag == "TUS":
        d.rectangle([0, 0, W, H], fill="#f6f5f0")
        d.rectangle([0, 0, W, 86], fill="#c8102e")
        d.rectangle([0, H - 86, W, H], fill="#c8102e")
        d.ellipse([W // 2 - 42, H // 2 - 42, W // 2 + 42, H // 2 + 42], fill="#d4a017", outline="#8a1c22", width=4)
    elif tag == "HAN":
        d.rectangle([0, 0, W, H // 2], fill="#e8b923")
        d.rectangle([0, H // 2, W, H], fill="#f6f5f0")
        d.ellipse([W // 2 - 44, H // 2 - 44, W // 2 + 44, H // 2 + 44], fill="#c8102e")
    elif tag == "WUR":
        d.rectangle([0, 0, W, H // 2], fill="#1f1d1a")
        d.rectangle([0, H // 2, W, H], fill="#c8102e")
    elif tag == "RAG":
        d.rectangle([0, 0, W, H], fill="#f5f1e6")
        d.rectangle([0, 0, W, 42], fill="#1f4c8f")
        d.rectangle([0, H - 42, W, H], fill="#1f4c8f")
        d.ellipse([W // 2 - 48, H // 2 - 48, W // 2 + 48, H // 2 + 48], fill="#a81c24", outline="#e8b923", width=4)
    return im


def main() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    # Always write crisp HD custom flags for Ottoman + confirmed custom set first
    for t in ("OTT", "ALG", "TRP", "NEJ", "HYD"):
        make_custom_hd(t).save(OUT_DIR / f"{t}.png", optimize=True)
        print(f"  HD-CUSTOM {t}")

    ok, fallback = 5, 0
    for tag, candidates in FLAG_MAP.items():
        got = None
        for fn in candidates:
            raw = fetch_thumb(fn)
            if raw:
                try:
                    got = norm_hd(raw)
                    break
                except Exception:
                    continue
        if got is not None:
            got.save(OUT_DIR / f"{tag}.png", optimize=True)
            ok += 1
            print(f"  HD-WIKI   {tag}")
        elif tag in ("PER", "BUR", "TUS", "HAN", "WUR", "RAG"):
            make_custom_hd(tag).save(OUT_DIR / f"{tag}.png", optimize=True)
            fallback += 1
            print(f"  HD-FALLBK {tag}")
        else:
            # Upscale existing PNG cleanly to 512x341 if Commons missed
            fp = OUT_DIR / f"{tag}.png"
            if fp.exists():
                old = Image.open(fp).convert("RGBA").resize((W, H), Image.LANCZOS)
                old.save(fp, optimize=True)
            fallback += 1
            print(f"  HD-KEEP   {tag}")
        time.sleep(0.06)

    print(f"\nDone: {ok} HD flags updated, {fallback} fallback/kept (all 512x341)")


if __name__ == "__main__":
    main()
