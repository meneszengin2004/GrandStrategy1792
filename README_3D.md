# GrandStrategy1792 — 3D Harita (10 Ocak 1792)

## Çalıştırma ve Kontroller
Godot editöründe `res://scenes/Map3D.tscn` sahnesini açıp çalıştırın (`F6`).
Hazır olduğunuzda `project.godot` içindeki `run/main_scene` değerini `res://scenes/Map3D.tscn` yaparak varsayılan sahneye geçebilirsiniz (`Main.tscn` eski 2D vektör prototipini kullandığından `VectorMapController.cs` dosyasını hemen silmeyin).

- **Kamera:** `WASD` / yön tuşları (`Shift` hızlandırır), sağ tık sürükleme, fare tekerleği zoom
- **Seçim:** Vilayete sol tık (durum çubuğunda isim, arazi tipi ve ETOPO 2022 rakımı görünür)
- **Harita modları:** `[1]` Siyasi Hibrit, `[2]` Fiziki Arazi, `[3]` Kâğıt Atlas (yumuşak geçiş + vinyet)

## Veri ve Projeksiyon
- **Yükseklik & Batimetri:** NOAA NCEI **ETOPO 2022** 60 yay-saniyesi Global Relief Model (`DOI: 10.25921/fd45-gt74`, `CC0-1.0`).
- **Projeksiyon:** Miller silindirik (`k = 0.4`, boylam `-180°..+180°`, enlem `78°K..-56°G`, `TOP = 280.0`, 15 başkentte `0.19 px RMSE`).
- **Yeniden üretim:**
  ```bash
  pip install numpy scipy pillow tifffile imagecodecs
  python tools/bake_etopo2022.py --tif ETOPO_2022_v1_60s_N90W180_surface.tif
  ```

## Üretilen Dosyalar
- `src/Game.Godot/assets/map/gpu/terrain_atlas.png` (`4096×2704`, RGBA: `R`=yükseklik, `G`=çöl/bozkır, `B`=orman, `A`=kar)
- `src/Game.Godot/assets/map/clean/bathy.png` (`2048×1352`, L: kıta sahanlığı ve okyanus derinliği)
- `src/Game.Godot/assets/map/clean/` (`ids.png`, `country.png`, `rim.png`, `coast.png`, `borders.bin`)
