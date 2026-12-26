# GrandStrategy1792 — Veri Kaynakları ve Lisanslar

Bu dosya projede kullanılan ve planlanan coğrafi/tarihsel veri setlerinin lisanslarını, atıf metinlerini ve 1792 tarihsel temizlik kurallarını kaydeder.

## 1. Veri Kaynakları ve Lisans Tablosu

| Veri Seti | Kullanım | Lisans / Koşul | Atıf / Kaynak |
| --- | --- | --- | --- |
| **GEBCO_2026 Grid (15 yay-saniyesi)** | Kara ve deniz yüksekliği tek kaynak (`4 GB` sıkıştırılmış / `7.2 GB` açılmış GeoTIFF) | **Kamu malı**, ücretsiz kullanım (kullanım ve feragat koşullarına tabi) | `GEBCO Bathymetric Compilation Group 2026 (2026). The GEBCO_2026 Grid - a continuous terrain model for oceans and land at 15 arc-second intervals. doi:10.5285/4f68d5c7-45eb-f999-e063-7086abc036fa` |
| **NOAA ETOPO 2022 (60s)** | Mevcut kabartma ve batimetri kaynağı (`terrain_atlas.png`, `bathy.png`) | **Kamu malı (`CC0-1.0`)** | `DOI: 10.25921/fd45-gt74` |
| **Natural Earth (1:50m nehirler)** | Nehirler (`rivers_overlay.png`), kıyı ve göl referansı | **Kamu malı** — ticari kullanım, değişiklik ve yeniden dağıtım serbest, izin gerekmez | İsteğe bağlı: `Made with Natural Earth.` (https://www.naturalearthdata.com/about/terms-of-use/) |
| **`aourednik/historical-basemaps`** | Yalnız sınır **referansı** | **GPL-3.0** — ticari/kapalı kaynak oyuna gömülmez | https://github.com/aourednik/historical-basemaps (yalnız görsel karşılaştırma) |
| **SRTM (isteğe bağlı)** | Yalnız Anadolu/Balkan yakın planı | İndirme sırasında güncel kaynak koşulu ayrıca doğrulanacak | GEBCO_2026 (15s) çoğu durumda tek başına yeterlidir |
| **İklim / arazi örtüsü / tarihsel nüfus** | Biyom ve POP tohumlama | Her veri setinin lisansı eklenmeden önce tek tek doğrulanacak | — |

## 2. 1792 Tarihsel Coğrafya Temizlik Listesi

Vilayet poligonları dönem atlaslarından ve salnamelerden özgün olarak çizilir. Modern coğrafya öğeleri `tools/bake_gebco_pipeline.py --mask-dir` (`elev_override_1792.npy`) ile temizlenmelidir:

- **Atatürk ve Keban baraj gölleri** (Fırat havzası — 1792'de göl değil, vadi/nehir yatağı)
- **Nasır Gölü** (Yukarı Mısır/Nubya — 1792'de Nil vadisi)
- **Aral Gölü** (1792'de küçülmemiş tam tarihsel kıyı sınırı)
- **Modern kıyı dolguları** (İstanbul, İzmir, Hollanda polder genişlemeleri vb.)

## 3. Üretim Hattı Notu

- `GEBCO_2026` indirme sayfası: https://www.gebco.net/data-products/gridded-bathymetry-data
- Dönüştürme komutu:
  ```bash
  python tools/bake_gebco_pipeline.py --dem GEBCO_2026.tif --ids src/Game.Godot/assets/map/clean/ids.png --out src/Game.Godot/assets/map/pipeline_out --chunks-x 32 --chunks-y 16 --tile-size 256
  ```
