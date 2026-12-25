using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.Sim.Core.Commands;

public sealed class CommandQueue
{
    private readonly List<ICommand> _pending = new();
    private readonly List<ICommand> _history = new();

    public IReadOnlyList<ICommand> History => _history;

    public void Enqueue(ICommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        _pending.Add(command);
    }

    public int ProcessAll(SimState state)
    {
        // Determinizm: ülke kimliğine göre sabit sırada yürüt.
        _pending.Sort((a, b) => a.IssuedByCountryId.CompareTo(b.IssuedByCountryId));

        int executed = 0;
        foreach (var cmd in _pending)
        {
            if (cmd.CanExecute(state, out _))
            {
                cmd.Execute(state);
                _history.Add(cmd);
                executed++;
            }
        }
        _pending.Clear();
        return executed;
    }
}
