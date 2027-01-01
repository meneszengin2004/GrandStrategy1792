# Grand Strategy 1792 — Faz 1: Evrensel Yönetim Çekirdeği

Bu paket, **Birleşik Ana Siyaset Planı (35 sayfa)** içindeki **Faz 1** çıktısını içerir:
- `src/Sim.Core/Governance/` — 11 deterministik C# dosyası (`Fixed64`, `LegitimacyTriad`, `CharacterRecord`, `FactionRecord`, `ReformSlot`, `InstitutionRecord`, `GovernanceLocale`, `GovernanceState`, 6 doğrulanabilir `IGovernanceCommand`, `GovernanceCalculator`).
- `src/Sim.Data/governance/` — 6 evrensel 1792 devlet paketi (`OTT.json` [23 isim / 8 Dîvân makamı ile `YonetimVeSiyaset.zip` kaynaklı], `USA.json` [tekil Başkan kartlı], `GBR.json`, `FRA.json`, `JAP.json`, `QNG.json`).
- `src/Game.GodotBridge/Governance/` — Godot 4 UI'nın güvenle okuyacağı `GovernanceSnapshot` ve `GovernanceBridge`.

## Kurulum (PowerShell)
```powershell
$repo = Join-Path ([Environment]::GetFolderPath("Desktop")) "GrandStrategy1792"
Expand-Archive -Force ".\GrandStrategy1792_Faz1_Governance_Core.zip" -DestinationPath $repo
Set-Location $repo
dotnet build src/Sim.Core/Sim.Core.csproj
dotnet build src/Game.GodotBridge/Game.GodotBridge.csproj
```

## Doğrulama Notları
- `Sim.Core/Governance` içinde sıfır Godot bağımlılığı ve sıfır `float`/`double` hesaplama vardır (`Fixed64` deterministik ölçek = `10_000`).
- `GovernanceState.ComputeChecksum()` aynı seed ve komut dizisiyle her çalıştırmada birebir aynı SHA-256 üretir.
- `USA.json` içinde `"mergeExecutiveCards": true` tanımlıdır; Godot 4 arayüzü Başkan için tekil birleşik kart açacaktır.
