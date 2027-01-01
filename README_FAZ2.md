# Grand Strategy 1792 — Faz 2: Evrensel Koyu-Bronz Godot 4 Arayüzü + 41 SVG İkon

## İçerik
- `src/Game.Godot/assets/ui/icons_v3/*.svg` — 41 yeni vektör bronz SVG ikon (7 sekme, 6 meşruiyet/kriz, 8 zümre, 10 kurum/yasa, 10 eylem/nitelik).
- `src/Game.Godot/scripts/Ui/Governance/`:
  - `GovernanceTheme.cs` — Obsidyen/espresso/bordo/bronz tasarım belirteçleri ve SVG/Font yükleyici.
  - `GovernanceLocaleLoader.cs` — `src/Sim.Data/governance/*.json` okuyucusu.
  - `GovernanceSampleData.cs` — 6 devlet için canlı test verisi (`OTT`, `USA`, `GBR`, `FRA`, `JAP`, `QNG`).
  - `GovernanceScreen.cs` — 3 sütunlu ana pencere, 7 ana sekme, 18 alt başlık, sağda *Tezkire-i Ahvâl* ve canlı ülke değiştirici (`F1–F7` / `ESC`).

## GameHud.cs veya Map3D içine Bağlama (Tek Satır)
```csharp
AddChild(new GrandStrategy.GodotClient.Governance.GovernanceScreen());
```
(Butonla açıp kapatmak için bir `GovernanceScreen` alanı tutup `Visible = !Visible;` yapmanız yeterlidir.)
