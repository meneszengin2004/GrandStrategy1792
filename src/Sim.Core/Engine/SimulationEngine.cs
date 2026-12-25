using GrandStrategy.Sim.Core.Commands;
using GrandStrategy.Sim.Core.Determinism;
using GrandStrategy.Sim.Core.Math;
using GrandStrategy.Sim.Core.State;
using GrandStrategy.Sim.Core.Time;

namespace GrandStrategy.Sim.Core.Engine;

/// <summary>
/// Tek günlük deterministik simülasyon adımlarını (TickDay) yöneten ana motor.
/// </summary>
public sealed class SimulationEngine
{
    public SimState State { get; }
    public CommandQueue Commands { get; } = new();

    public SimulationEngine(SimState state)
    {
        State = state ?? throw new ArgumentNullException(nameof(state));
    }

    public ulong GetChecksum() => SimChecksum.Compute(State);

    public void TickDay()
    {
        if (State.CampaignFinished)
            return;

        // 1. Komut kabulü ve uygulanması (sabit ülke ID sırası)
        Commands.ProcessAll(State);

        // 2. Günlük temel hazine & vergi akışı (Faz 3'te tam pazar motoruna devredilir)
        foreach (var (_, country) in State.Countries)
        {
            var taxAdjustedIncome = country.DailyIncome * (Fixed64.One + (country.TaxRate - Fixed64.FromBasisPoints(2000)));
            country.Treasury = country.Treasury + (taxAdjustedIncome - country.DailyExpense);

            // 1 Ocak 1918'de "Büyük Çöküş ve Yeni Düzen" geçiş çağı bayrağı aktifleşir.
            if (State.CurrentDate.IsTransitionEra && !country.IsTransitionEraActive)
            {
                country.IsTransitionEraActive = true;
            }
        }

        // 3. Aylık küçük deterministik RNG örneği (stream ayrımı doğrulaması için)
        if (State.CurrentDate.IsFirstDayOfMonth)
        {
            _ = State.Rng.Economy.NextUInt();
        }

        // 4. Takvim ilerlemesi ve 29 Ekim 1923 kapanışı
        if (State.CurrentDate.IsEndOfCampaign)
        {
            State.CampaignFinished = true;
            return;
        }

        State.CurrentDate = State.CurrentDate.NextDay();
    }

    public void AdvanceDays(int count)
    {
        for (int i = 0; i < count; i++)
            TickDay();
    }
}
