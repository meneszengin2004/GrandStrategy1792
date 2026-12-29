#!/usr/bin/env python3
"""Tek eyaletli devlet analizi (Afrika / Asya / Avrupa / Amerika / Okyanusya).

ids.png + world_1792_provinces.json + Map3DPrototype.cs (SetExtra, NormalizeCountryName)
kaynaklarindan her devletin eyalet sayisini ve yaklasik yuzolcumunu hesaplar.
Ayrica ids.png'de pikseli olup adi kayitli olmayan PID'leri ve adi olup pikseli
olmayan kayitlari raporlar.

Depo kokunden:  python3 tools/analyze_single_province_1792.py [--md docs/research/tek_eyaletli_devletler_1792.md]
"""
import argparse
import json
import math
import re
from collections import defaultdict
from pathlib import Path

import numpy as np
from PIL import Image

Image.MAX_IMAGE_PIXELS = None

ROOT = Path(__file__).resolve().parents[1]
MAP = ROOT / "src/Game.Godot/assets/map"
CS = ROOT / "src/Game.Godot/scripts/Map3DPrototype.cs"
MY_TOP, MY_BOT = 1.754944, -1.095569
EARTH_R = 6371.0


def load_names() -> tuple[dict[int, tuple[str, str]], dict[str, str]]:
    doc = json.loads((MAP / "world_1792_provinces.json").read_text(encoding="utf-8"))
    cs = CS.read_text(encoding="utf-8")
    body = cs[cs.index("NormalizeCountryName(string raw)"):]
    body = body[: body.index("_ => raw")]
    alias = {}
    for lhs, target in re.findall(r'((?:"[^"]*"(?:\s+or\s+)?)+)\s*=>\s*"([^"]*)"', body):
        for source in re.findall(r'"([^"]*)"', lhs):
            alias[source] = target
    names = {i + 2: (p["country"], p["name"]) for i, p in enumerate(doc["provinces"])}
    for pid, label in re.findall(r'SetExtra\((\d+),\s*"([^"]+)"', cs):
        country, _, prov = label.partition("•")
        names[int(pid)] = (country.strip(), prov.strip())
    out = {}
    for pid, (country, prov) in names.items():
        country = alias.get(country, country).replace(" (Osmanlı Vasalı)", "")
        out[pid] = (country, prov)
    return out, alias


def row_lat_area(width: int, height: int) -> tuple[np.ndarray, np.ndarray]:
    """Her piksel satiri icin enlem (derece) ve piksel basina km2."""
    edges = np.arange(height + 1) / height
    yw = edges * 5280.0 - 280.0
    my = MY_TOP + yw / 5000.0 * (MY_BOT - MY_TOP)
    lat = 2.5 * (np.arctan(np.exp(0.8 * my)) - math.pi / 4.0)  # radyan
    dlon = 2.0 * math.pi / width
    area = EARTH_R**2 * dlon * np.abs(np.sin(lat[:-1]) - np.sin(lat[1:]))
    return np.degrees((lat[:-1] + lat[1:]) / 2.0), area


def continent(lon: float, lat: float) -> str:
    if lon < -140:
        return "Okyanusya"
    if lon < -30:
        return "Amerika"
    if (lon > 110 and lat < -8) or (lon > 140 and lat < 12) or lon > 165:
        return "Okyanusya"
    if lat > 36 and -25 <= lon < 45 and not (lon > 26 and lat < 42):
        return "Avrupa"
    if -26 <= lon < 63 and lat < 37.5 and not (lon > 34 and lat > 12) and not (lon > 43.5 and lat > -1 and lat < 12 and lon > 52):
        return "Afrika"
    return "Asya"


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("--md", type=Path, default=None)
    args = ap.parse_args()

    img = np.asarray(Image.open(MAP / "clean/ids.png").convert("RGB"))
    pid = img[:, :, 0].astype(np.uint32) | (img[:, :, 1].astype(np.uint32) << 8)
    h, w = pid.shape
    lat_row, area_row = row_lat_area(w, h)
    lon_col = (np.arange(w) + 0.5) / w * 360.0 - 180.0

    n = int(pid.max()) + 1
    area = np.zeros(n)
    count = np.zeros(n)
    sum_lat = np.zeros(n)
    sum_sin = np.zeros(n)
    sum_cos = np.zeros(n)
    sin_col = np.sin(np.radians(lon_col))
    cos_col = np.cos(np.radians(lon_col))
    for y in range(h):
        row = pid[y]
        c = np.bincount(row, minlength=n)
        count += c
        area += c * area_row[y]
        sum_lat += c * lat_row[y]
        sum_sin += np.bincount(row, weights=sin_col, minlength=n)
        sum_cos += np.bincount(row, weights=cos_col, minlength=n)

    names, _ = load_names()
    present = [p for p in range(2, n) if count[p] > 0]
    unnamed = [p for p in present if p not in names]
    ghost = sorted(p for p in names if p >= n or count[p] == 0)

    by_country = defaultdict(list)
    for p in present:
        if p in names:
            by_country[names[p][0]].append(p)

    singles = []
    for country, pids in by_country.items():
        if len(pids) != 1:
            continue
        p = pids[0]
        lat = sum_lat[p] / count[p]
        lon = math.degrees(math.atan2(sum_sin[p], sum_cos[p]))
        singles.append((continent(lon, lat), area[p], country, names[p][1], p, lon, lat))
    singles.sort(key=lambda s: (s[0], -s[1]))

    def priority(km2: float) -> str:
        if km2 >= 600_000:
            return "P0 (böl)"
        if km2 >= 250_000:
            return "P1 (bölünebilir)"
        return "P2 (tek eyalet uygun)"

    lines = [
        "# Tek eyaletli devletler — 1792",
        "",
        f"`tools/analyze_single_province_1792.py` çıktısı. Haritada {len(present)} eyalet, "
        f"{len(by_country)} devlet/bölge var; {len(singles)} tanesi tek eyaletli.",
        "",
        "Yüzölçümü ids.png piksellerinden (Miller ters projeksiyonu) hesaplanır ve yaklaşıktır.",
        "Öncelik yalnızca yüzölçümüne bakar: P0 ≥ 600.000 km², P1 ≥ 250.000 km². Tarihsel bir yargı değildir.",
        "",
    ]
    for cont in ["Avrupa", "Asya", "Afrika", "Amerika", "Okyanusya"]:
        rows = [s for s in singles if s[0] == cont]
        if not rows:
            continue
        lines += [f"## {cont} ({len(rows)})", "", "| Devlet | Eyalet | PID | km² | Öncelik |", "|---|---|---:|---:|---|"]
        for _, km2, country, prov, p, _, _ in rows:
            lines.append(f"| {country} | {prov} | {p} | {km2:,.0f} | {priority(km2)} |".replace(",", "."))
        lines.append("")
    lines += ["## Veri tutarlılığı", ""]
    lines.append(f"- ids.png'de pikseli olup kaydı olmayan PID: {unnamed or 'yok'}")
    lines.append(f"- Kaydı olup ids.png'de pikseli olmayan PID sayısı: {len(ghost)} (eski/birleştirilmiş kayıtlar)")
    text = "\n".join(lines) + "\n"
    if args.md:
        args.md.parent.mkdir(parents=True, exist_ok=True)
        args.md.write_text(text, encoding="utf-8")
    print(text)


if __name__ == "__main__":
    main()
