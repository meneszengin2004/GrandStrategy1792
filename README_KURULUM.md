# GrandStrategy1792 — YÖNETİM (6 Sekme + 3B III. Selim) Godot 4 Paketi

## İçerik
- `src/Game.Godot/scripts/Ui/Politics/`
  - `PoliticsWindow.cs` (ana kabuk, `YÖNETİM` başlığı, 6 sekme)
  - `PoliticsUi.cs` (koyu obsidyen / bordo deri / bronz tema + `Cinzel` & `Cormorant Garamond` font yükleyici)
  - `Selim3DViewport.cs` (gerçek zamanlı Godot 4 `SubViewport` 3B vitrin — `selim_iii.glb` varsa doğrudan yükler; yoksa `selim_iii_3d.png` 3B renderını canlı ışık ve fare paralaksıyla döndürür)
  - `YonetimState.cs` (6 sekmenin canlı oyun-içi durumu)
  - `GovernmentTab.cs`, `FactionsTab.cs`, `LawsTab.cs`, `InstitutionsTab.cs`, `ProvincesTab.cs`, `DecisionsTab.cs`
- `src/Game.Godot/assets/fonts/` (`Cinzel-Bold.ttf`, `Cinzel-Regular.ttf`, `CormorantGaramond-*.ttf`)
- `src/Game.Godot/assets/flags/` (`ott_imperial_1783.png`, `ott_vizier_1783.png`, `ott_bashaw_1783.png`)
- `src/Game.Godot/assets/portraits/` (`selim_iii_3d.png`, `koca_yusuf_pasa.png`, 7 vezir portresi)
- `src/Game.Godot/assets/models/` (opsiyonel gerçek `selim_iii.glb` dosyanı buraya bırakabilirsin)

## Kurulum (PowerShell)
Zip'i proje kök klasörüne (`GrandStrategy1792`) çıkart ve üzerine yaz:
```powershell
Expand-Archive -Path "$HOME\Downloads\yonetim_godot4_paketi.zip" -DestinationPath "." -Force
```
Godot editöründe projeyi açıp yeni `.png` / `.ttf` varlıklarının import olmasını bekle, ardından `dotnet build` ve `F5` ile çalıştır.
