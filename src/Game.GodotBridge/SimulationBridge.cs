using System.Collections.Concurrent;
using GrandStrategy.Sim.Core.Commands;
using GrandStrategy.Sim.Core.Engine;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotBridge;

/// <summary>
/// Godot 4.8 UI/Harita katmanı ile Sim.Core arasındaki iş parçacığı güvenli köprü.
/// </summary>
public sealed class SimulationBridge
{
    private readonly SimulationEngine _engine;
    private readonly ConcurrentQueue<ICommand> _incoming = new();
    private readonly object _stateLock = new();

    public bool IsPaused { get; set; } = true;
    public int SpeedLevel { get; set; } = 1; // 1x - 5x

    public SimulationBridge(ulong seed)
    {
        _engine = new SimulationEngine(SimState.CreateDefault1792(seed));
    }

    public void SubmitCommand(ICommand command) => _incoming.Enqueue(command);

    public void StepSingleDay()
    {
        lock (_stateLock)
        {
            while (_incoming.TryDequeue(out var cmd))
                _engine.Commands.Enqueue(cmd);

            _engine.TickDay();
        }
    }

    public string GetCurrentDateText()
    {
        lock (_stateLock)
            return _engine.State.CurrentDate.ToString();
    }

    public ulong GetChecksum()
    {
        lock (_stateLock)
            return _engine.GetChecksum();
    }
}
