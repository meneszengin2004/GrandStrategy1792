using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.Sim.Core.Commands;

/// <summary>
/// Oyuncu ve yapay zekânın simülasyon durumunu değiştirme tek yoludur.
/// </summary>
public interface ICommand
{
    int IssuedByCountryId { get; }
    bool CanExecute(SimState state, out string? failureReason);
    void Execute(SimState state);
}
