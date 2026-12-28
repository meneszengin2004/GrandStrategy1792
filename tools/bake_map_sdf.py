#!/usr/bin/env python3
"""coast.png ve rim.png mesafe dokularini ids.png'den uretir (terrain3d.gdshader bunlari okur).

Depo kokunden:  python tools/bake_map_sdf.py
Gerekli:        pip install numpy scipy pillow

coast.png (L, 4096)   0.366 = kiyi cizgisi. Karada 36 px'de 1.0, denizde 60 px'de 0.0.
                      Shader vertex() ve C# SampleLandY ayni kodlamayi kullanir.
rim.png   (RGB, 4096) R = vilayet kenarina uzaklik (kiyi dahil) / 16 px
                      G = YALNIZCA kara uzerindeki ulke sinirina uzaklik / 47 px (kiyi dahil DEGIL)
                      B = kiyiya uzaklik (karada) / 24 px

bake_clean_map.py calistirilirsa ARDINDAN bu betik de calistirilmalidir.
"""
import json
import re
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import distance_transform_edt, gaussian_filter, maximum_filter, minimum_filter

Image.MAX_IMAGE_PIXELS = None
ROOT = Path(__file__).resolve().parents[1]
MAP = ROOT / "src/Game.Godot/assets/map"
CLEAN = MAP / "clean"
CS = ROOT / "src/Game.Godot/scripts/Map3DPrototype.cs"

SHORE = 0.366
LAND_RANGE, SEA_RANGE = 36.0, 60.0
PROV_RANGE, NATION_RANGE, COAST_RANGE = 16.0, 47.0, 24.0


def country_table() -> np.ndarray:
    """Eyalet ID -> ulke numarasi. Kaynak: dunya JSON'u + Map3DPrototype.cs'deki SetExtra ve ad takma adlari."""
    doc = json.loads((MAP / "world_1792_provinces.json").read_text(encoding="utf-8"))
    cs = CS.read_text(encoding="utf-8")

    alias = {}
    body = cs[cs.index("NormalizeCountryName(string raw)"):]
    body = body[:body.index("_ => raw")]
    for lhs, target in re.findall(r'((?:"[^"]*"(?:\s+or\s+)?)+)\s*=>\s*"([^"]*)"', body):
        for source in re.findall(r'"([^"]*)"', lhs):
            alias[source] = target

    names = {i + 2: p["country"] for i, p in enumerate(doc["provinces"])}
    for pid, name in re.findall(r'SetExtra\((\d+),\s*"([^"•]+?)\s+•', cs):
        names[int(pid)] = name.strip()

    numbers = {}
    table = np.zeros(65536, np.int32)
    table[1] = 1  # sahipsiz kara
    for pid, name in names.items():
        name = alias.get(name, name)
        name = name.replace(" (Osmanlı Vasalı)", "")
        table[pid] = numbers.setdefault(name, len(numbers) + 2)
    return table


def to_u8(a: np.ndarray) -> np.ndarray:
    return np.round(np.clip(a, 0.0, 1.0) * 255.0).astype(np.uint8)


def main() -> None:
    rgb = np.array(Image.open(CLEAN / "ids.png").convert("RGB"))
    pid8 = rgb[..., 0].astype(np.int32) | (rgb[..., 1].astype(np.int32) << 8)
    del rgb
    h8, w8 = pid8.shape
    w, h = w8 // 2, round(h8 / 2)

    unknown = sorted(int(p) for p in np.unique(pid8) if p >= 2 and country_table()[p] == 0)
    if unknown:
        raise SystemExit(f"Ulkesi bilinmeyen eyalet ID'leri: {unknown}")

    pid = np.array(Image.fromarray(pid8.astype(np.int32)).resize((w, h), Image.NEAREST))
    coverage = np.array(Image.fromarray((pid8 > 0).astype(np.float32)).resize((w, h), Image.BOX))
    del pid8

    # --- coast.png: isaretli mesafe, hafif yumusatilmis (piksel merdivenlerini giderir) ---
    land = coverage >= 0.5
    signed = np.where(land, distance_transform_edt(land) - 0.5,
                      -(distance_transform_edt(~land) - 0.5)).astype(np.float32)
    signed += np.where(np.abs(signed) <= 0.5, coverage - 0.5, 0.0).astype(np.float32)
    smooth = gaussian_filter(signed, sigma=1.1)
    # Isaret her teksel icin maskeyle ayni kalir: kucuk ada, gol ve dar su yollari kaybolmaz
    smooth = np.where(land, np.maximum(smooth, 0.12), np.minimum(smooth, -0.12))
    coast = np.where(smooth >= 0.0, SHORE + (1.0 - SHORE) * smooth / LAND_RANGE,
                     SHORE * (1.0 + smooth / SEA_RANGE))
    Image.fromarray(to_u8(coast), mode="L").save(CLEAN / "coast.png", optimize=True)

    # --- rim.png ---
    owned = pid >= 2
    prov_edge = (maximum_filter(pid, 3) != minimum_filter(pid, 3))
    r = np.where(owned, distance_transform_edt(~prov_edge) / PROV_RANGE, 0.0)

    cty = country_table()[pid]
    big = 1 << 30
    # Kiyida kucultulmus ID 0 (deniz) kalabilir; bunlar sinir sayilmaz
    solid = land & (pid > 0)
    hi = maximum_filter(np.where(solid, cty, 0), 3)
    lo = minimum_filter(np.where(solid, cty, big), 3)
    # Sahipsiz kara (1) kiyilarda ince bir sacak birakiyor; kiyiya yapisik bu kenarlar ulke siniri degil
    near_sea = maximum_filter((~land).astype(np.uint8), 9) > 0
    nation_edge = solid & (hi != lo) & ~((lo == 1) & near_sea)
    g = distance_transform_edt(~nation_edge) / NATION_RANGE  # denizde de surekli: kiyida kanama yok

    b = np.where(land, distance_transform_edt(land) / COAST_RANGE, 0.0)
    out = np.dstack([to_u8(r), to_u8(g), to_u8(b)])
    Image.fromarray(out, mode="RGB").save(CLEAN / "rim.png", optimize=True)

    agree = float(((coast > SHORE) == land).mean())
    print(f"coast.png / rim.png yazildi ({w}x{h}). Kiyi-ID uyumu: %{agree * 100:.3f}")


if __name__ == "__main__":
    main()
