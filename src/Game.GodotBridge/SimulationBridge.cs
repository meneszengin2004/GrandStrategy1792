using GrandStrategy.Sim.Core.Commands;
using GrandStrategy.Sim.Core.Engine;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotBridge;

/// <summary>
/// Godot UI/harita katmanı ile Sim.Core arasındaki köprü. Ana iş parçacığında kullanılır:
/// gerçek zamanı oyun gününe çevirir ve oyuncu komutlarını hemen uygular.
/// </summary>
public sealed class SimulationBridge
{
    private static readonly double[] DaysPerSecond = { 1, 3, 8, 20, 60 };

    private readonly SimulationEngine _engine;
    private double _pending;

    public bool IsPaused { get; set; } = true;
    public int SpeedLevel { get; set; } = 2; // 1x - 5x
    public SimState State => _engine.State;

    public SimulationBridge(SimState state) => _engine = new SimulationEngine(state);

    public bool TryExecute(ICommand command, out string? failureReason) => _engine.TryExecute(command, out failureReason);

    /// <summary>Geçen süreye göre günleri ilerletir; ilerleyen gün sayısını döndürür.</summary>
    public int Advance(double seconds)
    {
        if (IsPaused || State.CampaignFinished)
            return 0;

        _pending += seconds * DaysPerSecond[System.Math.Clamp(SpeedLevel, 1, 5) - 1];
        // Kare takılırsa birikmiş yüzlerce günü tek seferde oynatma.
        int days = (int)System.Math.Min(_pending, 10);
        _pending = System.Math.Min(_pending - days, 1.0);
        for (int i = 0; i < days; i++)
            _engine.TickDay();
        return days;
    }

    public ulong GetChecksum() => _engine.GetChecksum();
}
