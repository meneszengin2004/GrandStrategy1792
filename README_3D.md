# 3D harita prototipi

1. Zip'i depo kökünde aç (yalnız yeni dosya ekler, mevcutları değiştirmez).
2. Godot 4.8 (.NET) ile projeyi aç, derle.
3. `scenes/Map3D.tscn` sahnesini açıp F6 ile çalıştır.

Kontroller: ok tuşları veya sağ tık sürükleme ile gezinme, tekerlek ile yakınlaşma.

Harita verisi değişirse: `python tools/bake_clean_map.py`
(gerekli: `pip install numpy scipy pillow shapely`)

Dışa aktarırken: `assets/map/clean/borders.bin` dosyasının pakete girmesi için
Project > Export > Resources bölümündeki "include" filtresine `*.bin` ekle.

Henüz yok: ülke/şehir isimleri, harita modları, seçim paneli, nehirler,
yatay dünya sarması. Bunlar mevcut 2D sahnede duruyor.
