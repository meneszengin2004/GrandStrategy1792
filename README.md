# 1792–1923 Küresel Büyük Strateji — Faz 0 İskelet

Bu paket, **Ana Tasarım ve Teknik Mimari Belgesi** kapsamındaki **Faz 0 (F0.1–F0.6)** görevlerinin saf **.NET 10 / C#** başlangıç iskeletini içerir.

## Çalıştırma (Yerel Bilgisayarda)

```bash
dotnet restore
dotnet build
dotnet test
```

## Proje Yapısı

- `src/Sim.Core` — Godot referansı **sıfır** olan saf simülasyon çekirdeği (`Fixed64`, `Pcg32`, `SimDate`, `ICommand`, `SimState`, `SimChecksum`, `SimulationEngine`).
- `src/Sim.Data` — Veri odaklı JSON şemaları ve 1792 başlangıç örnek verisi (Osmanlı İmparatorluğu dahil).
- `src/Game.GodotBridge` — Godot 4.8 (.NET) ile arka plan simülasyon thread'i arasındaki iş parçacığı güvenli köprü iskeleti.
- `tests/Sim.Tests` — `Fixed64`, `Pcg32`, `SimDate` (48.139 gün doğrulaması) ve bit-düzeyinde determinizm testleri (xUnit).
