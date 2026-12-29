using GrandStrategy.Sim.Core.Commands;
using GrandStrategy.Sim.Core.Determinism;
using GrandStrategy.Sim.Core.Diplomacy;
using GrandStrategy.Sim.Core.Economy;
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

    /// <summary>
    /// Oyuncu komutunu günler arasında hemen uygular (oyun duraklatılmışken de geri bildirim için).
    /// </summary>
    public bool TryExecute(ICommand command, out string? failureReason)
    {
        if (!command.CanExecute(State, out failureReason))
            return false;
        Commands.Enqueue(command);
        Commands.ProcessAll(State);
        return true;
    }

    public void TickDay()
    {
        if (State.CampaignFinished)
            return;

        // 1. Komut kabulü ve uygulanması (sabit ülke ID sırası)
        Commands.ProcessAll(State);

        // 2. Günlük hazine akışı (gelir/gider aylık ekonomi adımında hesaplanır)
        foreach (var (_, country) in State.Countries)
        {
            country.Treasury += country.DailyIncome - country.DailyExpense;

            // 1 Ocak 1918'de "Büyük Çöküş ve Yeni Düzen" geçiş çağı bayrağı aktifleşir.
            if (State.CurrentDate.IsTransitionEra && !country.IsTransitionEraActive)
            {
                country.IsTransitionEraActive = true;
            }
        }

        // 3. Tarihli olaylar ve aylık ekonomi → savaş → yapay zekâ adımları
        AiSystem.RunHistoricalEvents(State);
        if (State.CurrentDate.IsFirstDayOfMonth)
        {
            WarSystem.MonthlyTick(State);
            EconomySystem.MonthlyTick(State);
            AiSystem.MonthlyTick(State);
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
