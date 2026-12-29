#!/usr/bin/env python3
"""Fetch real historical 1792 flag images from Wikimedia Commons API.

Saves crisp 192x128 RGBA PNG flags to src/Game.Godot/assets/flags/<TAG>.png.
"""
import io
import json
import time
import urllib.parse
import urllib.request
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
OUT_DIR = ROOT / "src" / "Game.Godot" / "assets" / "flags"
UA = "Mozilla/5.0 (compatible; Google-Agent; +https://developers.google.com/crawling/docs/crawlers-fetchers/google-agent)"
W, H = 192, 128

# Historically accurate 1792 Wikimedia Commons filenames (with fallbacks)
FLAG_MAP = {
    # Great Powers (Tier 1)
    "OTT": ["File:Flag_of_the_Ottoman_Empire_(1793–1844).svg", "File:Flag_of_Ottoman_Empire_(1517-1793).svg"],
    "FRA": ["File:Flag_of_France_(1790–1794).svg", "File:Flag_of_France.svg"],
    "GBR": ["File:Flag_of_Great_Britain_(1707–1800).svg", "File:Flag_of_the_United_Kingdom.svg"],
    "RUS": ["File:Flag_of_Russia.svg"],
    "HAB": ["File:Flag_of_the_Habsburg_Monarchy.svg"],
    "PRU": ["File:Flag_of_the_Kingdom_of_Prussia_(1750-1801).svg", "File:Flag_of_the_Kingdom_of_Prussia_(1803-1892).svg"],
    "SPA": ["File:Flag_of_Spain_(1785–1873,_1875–1931).svg", "File:Flag_of_Spain_(1785-1873_and_1875-1931).svg"],
    "QNG": ["File:Flag_of_the_Qing_Dynasty_(1862-1889).svg", "File:Flag_of_China_(1889–1912).svg"],

    # Tier 2
    "PLC": ["File:Flag_of_the_Polish-Lithuanian_Commonwealth_(2-3).svg", "File:Banner_of_Poland-Lithuania.svg"],
    "USA": ["File:Flag_of_the_United_States_(1777–1795).svg"],
    "PRT": ["File:Flag_of_Portugal_(1750).svg", "File:Flag_of_Portugal_(1750–1816).svg"],
    "SWE": ["File:Flag_of_Sweden_(1562–1815).svg", "File:Flag_of_Sweden.svg"],
    "DAN": ["File:Flag_of_Denmark.svg"],
    "NED": ["File:Statenvlag.svg", "File:Flag_of_the_Netherlands.svg"],
    "PER": ["File:Flag_of_the_Zand_dynasty.svg", "File:Flag_of_Persia_(1736-1796).svg", "File:Flag_of_Qajar_dynasty_(1796-1907).svg"],
    "JAP": ["File:Tokugawa_Shogunate_flag.svg", "File:Flag_of_Tokugawa_Shogunate.svg", "File:Flag_of_Japan.svg"],
    "MAR": ["File:Flag_of_the_Maratha_Empire.svg", "File:Zari_Patka.svg"],
    "MYS": ["File:Flag_of_the_Kingdom_of_Mysore.svg", "File:Flag_of_Mysore.svg"],

    # Europe Tier 3
    "NAP": ["File:Flag_of_the_Kingdom_of_Naples_(1738).svg", "File:Flag_of_the_Kingdom_of_the_Two_Sicilies_(1738).svg"],
    "SAR": ["File:Flag_of_the_Kingdom_of_Sardinia_(1785–1802).svg", "File:Flag_of_the_Kingdom_of_Sardinia.svg"],
    "PAP": ["File:Flag_of_the_Papal_States_(before_1808).svg", "File:Flag_of_the_Papal_States_(1808–1870).svg"],
    "VEN": ["File:Flag_of_Republic_of_Venice.svg", "File:Flag_of_Most_Serene_Republic_of_Venice.svg"],
    "TUS": ["File:Flag_of_the_Grand_Duchy_of_Tuscany_(1765-1800).svg", "File:Flag_of_the_Grand_Duchy_of_Tuscany_(1815-1840).svg"],
    "BAV": ["File:Flag_of_Bavaria_(lozengy).svg"],
    "SAX": ["File:Flag_of_the_Electorate_of_Saxony.svg", "File:Flag_of_Saxony.svg"],
    "HAN": ["File:Flag_of_the_Electorate_of_Hanover_(1692).svg", "File:Flag_of_Hanover.svg"],
    "WUR": ["File:Flag_of_Württemberg.svg", "File:Flag_of_Wurttemberg.svg"],
    "SUI": ["File:Flag_of_Switzerland.svg"],
    "WAL": ["File:Flag_of_Wallachia.svg", "File:Flag_of_Wallachia_(1834-1848).svg"],
    "MOL": ["File:Flag_of_Moldavia.svg", "File:Flag_of_Moldavia_(1834-1861).svg"],
    "RAG": ["File:Flag_of_the_Republic_of_Ragusa.svg"],

    # North Africa / Middle East
    "MOR": ["File:Flag_of_Morocco_(1666–1915).svg", "File:Flag_of_Morocco.svg"],
    "ALG": ["File:Flag_of_Ottoman_Algeria.svg", "File:Flag_of_the_Regency_of_Algiers.svg", "File:Flag_of_Algiers_(1516-1830).svg"],
    "TUN": ["File:Flag_of_Tunisia_(1827–1999).svg", "File:Flag_of_Tunisia.svg"],
    "TRP": ["File:Flag_of_Ottoman_Tripolitania.svg", "File:Flag_of_Tripolitania_(1771-1911).svg"],
    "NEJ": ["File:Flag_of_the_Emirate_of_Diriyah.svg", "File:Flag_of_Diriyah.svg"],
    "ETH": ["File:Flag_of_Ethiopia_(1897–1974).svg", "File:Flag_of_Ethiopia.svg"],

    # Asia
    "AFG": ["File:Flag_of_Durrani_Empire.svg", "File:Flag_of_the_Durrani_Empire.svg"],
    "KOR": ["File:Flag_of_the_king_of_Joseon.svg", "File:Flag_of_Joseon.svg"],
    "DAI": ["File:Flag_of_the_Tay_Son_dynasty.svg", "File:Long_tinh_flag.svg"],
    "BUR": ["File:Flag_of_Konbaung_Dynasty.svg", "File:Flag_of_Burma_(1752-1885).svg"],
    "SIA": ["File:Flag_of_Siam_(1782).svg", "File:Flag_of_Siam_(1817).svg"],
    "NEP": ["File:Flag_of_Nepal_(19th_century).svg", "File:Flag_of_Nepal.svg"],
    "BEN": ["File:Flag_of_the_Nawab_of_Bengal.svg", "File:Flag_of_the_British_East_India_Company_(1707).svg"],
    "HYD": ["File:Flag_of_Hyderabad_State.svg", "File:Flag_of_the_Nizam_of_Hyderabad.svg"],
    "AVD": ["File:Flag_of_Awadh.svg", "File:Flag_of_Oudh.svg"],
    "LAH": ["File:Flag_of_the_Sikh_Empire.svg"],

    # British Colonies (1707-1801 Red Ensign / EIC)
    "IRE": ["File:Flag_of_Ireland_(1783–1922).svg", "File:Saint_Patrick%27s_Saltire.svg"],
    "BIN": ["File:Flag_of_the_British_East_India_Company_(1707).svg"],
    "MAD": ["File:Flag_of_the_British_East_India_Company_(1707).svg"],
    "QUE": ["File:British_Red_Ensign_(1707–1800).svg", "File:Flag_of_Great_Britain_(1707–1800).svg"],
    "RUP": ["File:Flag_of_the_Hudson's_Bay_Company_(1707-1801).svg", "File:British_Red_Ensign_(1707–1800).svg"],
    "ACA": ["File:British_Red_Ensign_(1707–1800).svg"],
    "GUY": ["File:British_Red_Ensign_(1707–1800).svg"],
    "BAH": ["File:British_Red_Ensign_(1707–1800).svg"],
    "TCA": ["File:British_Red_Ensign_(1707–1800).svg"],
    "DOM": ["File:British_Red_Ensign_(1707–1800).svg"],
    "AIA": ["File:British_Red_Ensign_(1707–1800).svg"],

    # Spanish Colonies (1785 real ensign / Cross of Burgundy)
    "NSP": ["File:Flag_of_New_Spain.svg", "File:Flag_of_Cross_of_Burgundy.svg"],
    "NGR": ["File:Flag_of_Cross_of_Burgundy.svg", "File:Flag_of_Spain_(1785–1873,_1875–1931).svg"],
    "PEU": ["File:Flag_of_Cross_of_Burgundy.svg"],
    "RDP": ["File:Flag_of_Cross_of_Burgundy.svg"],
    "CHL": ["File:Flag_of_Cross_of_Burgundy.svg"],
    "FLA": ["File:Flag_of_Cross_of_Burgundy.svg"],
    "LOU": ["File:Flag_of_Spain_(1785–1873,_1875–1931).svg"],
    "PHI": ["File:Flag_of_Cross_of_Burgundy.svg"],
    "SGU": ["File:Flag_of_Spain_(1785–1873,_1875–1931).svg"],

    # Portuguese Colonies
    "BRA": ["File:Flag_of_Portugal_(1750).svg"],
    "PEA": ["File:Flag_of_Portugal_(1750).svg"],
    "PGU": ["File:Flag_of_Portugal_(1750).svg"],
    "GOA": ["File:Flag_of_Portugal_(1750).svg"],

    # Dutch Colonies (VOC flag!)
    "DEI": ["File:Flag_of_the_Dutch_East_India_Company.svg", "File:Statenvlag.svg"],
    "CEY": ["File:Flag_of_the_Dutch_East_India_Company.svg"],
    "ANT": ["File:Statenvlag.svg"],
    "CAP": ["File:Flag_of_the_Dutch_East_India_Company.svg"],

    # French Colonies (1790-1794)
    "SDM": ["File:Flag_of_France_(1790–1794).svg"],
    "SMA": ["File:Flag_of_France_(1790–1794).svg"],
    "SBH": ["File:Flag_of_Sweden_(1562–1815).svg", "File:Flag_of_France_(1790–1794).svg"],
    "SEN": ["File:Flag_of_France_(1790–1794).svg"],
}

_url_cache: dict[str, bytes] = {}


def fetch_commons_thumb(filename: str) -> bytes | None:
    if filename in _url_cache:
        return _url_cache[filename]
    q = urllib.parse.quote(filename, safe=":()_-,.'")
    api = f"https://commons.wikimedia.org/w/api.php?action=query&titles={q}&prop=imageinfo&iiprop=url&iiurlwidth=320&format=json"
    req = urllib.request.Request(api, headers={"User-Agent": UA})
    try:
        with urllib.request.urlopen(req, timeout=12) as r:
            data = json.loads(r.read().decode("utf-8"))
        pages = data.get("query", {}).get("pages", {})
        for pid, pinfo in pages.items():
            if pid == "-1":
                return None
            ii = pinfo.get("imageinfo", [])
            if not ii:
                return None
            turl = ii[0].get("thumburl") or ii[0].get("url")
            if not turl:
                return None
            req2 = urllib.request.Request(turl, headers={"User-Agent": UA})
            with urllib.request.urlopen(req2, timeout=15) as r2:
                raw = r2.read()
            if len(raw) > 200:
                _url_cache[filename] = raw
                return raw
    except Exception:
        return None
    return None


def normalize_flag(raw: bytes) -> Image.Image:
    im = Image.open(io.BytesIO(raw)).convert("RGBA")
    # Place on white/dark transparent? Cover-fit cleanly to 192x128 preserving aspect as best as possible
    bg = Image.new("RGBA", (W, H), (245, 240, 230, 255))
    iw, ih = im.size
    scale = max(W / iw, H / ih)
    nw, nh = max(1, int(round(iw * scale))), max(1, int(round(ih * scale)))
    # If aspect ratio is very different (like Nepal pennant), fit instead of crop
    if max((iw / ih) / (W / H), (W / H) / (iw / ih)) > 1.45:
        scale = min(W / iw, H / ih)
        nw, nh = max(1, int(round(iw * scale))), max(1, int(round(ih * scale)))
        bg = Image.new("RGBA", (W, H), (20, 16, 12, 255))
    resized = im.resize((nw, nh), Image.LANCZOS)
    ox, oy = (W - nw) // 2, (H - nh) // 2
    bg.paste(resized, (ox, oy), resized)
    d = ImageDraw.Draw(bg)
    d.rectangle([0, 0, W - 1, H - 1], outline=(24, 18, 12, 220), width=2)
    return bg


def main() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    ok, missed = [], []
    for tag, candidates in FLAG_MAP.items():
        got = None
        used = None
        for fn in candidates:
            raw = fetch_commons_thumb(fn)
            if raw:
                try:
                    got = normalize_flag(raw)
                    used = fn
                    break
                except Exception:
                    continue
        if got is not None:
            got.save(OUT_DIR / f"{tag}.png", optimize=True)
            ok.append((tag, used))
            print(f"  OK   {tag:4s} <- {used}")
        else:
            missed.append(tag)
            print(f"  MISS {tag:4s}")
        time.sleep(0.08)

    # Build contact sheet preview
    tags = sorted(FLAG_MAP.keys())
    cols = 10
    rows = (len(tags) + cols - 1) // cols
    sheet = Image.new("RGBA", (cols * 100, rows * 74), (24, 22, 20, 255))
    sd = ImageDraw.Draw(sheet)
    for i, tag in enumerate(tags):
        fp = OUT_DIR / f"{tag}.png"
        if not fp.exists():
            continue
        th = Image.open(fp).convert("RGBA").resize((90, 60), Image.LANCZOS)
        gx = (i % cols) * 100 + 5
        gy = (i // cols) * 74 + 2
        sheet.paste(th, (gx, gy), th)
        sd.text((gx + 2, gy + 61), tag, fill=(235, 225, 200))
    sheet.save(ROOT / "real_flags_preview.png")
    print(f"\nDone: {len(ok)} real Wikimedia flags downloaded, {len(missed)} missed: {missed}")


if __name__ == "__main__":
    main()
