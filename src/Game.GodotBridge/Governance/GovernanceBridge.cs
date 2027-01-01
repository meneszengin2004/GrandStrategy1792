using System.Linq;
using GrandStrategy.Sim.Core.Governance;

namespace GrandStrategy.GodotBridge.Governance;

public sealed class GovernanceBridge
{
    private readonly GovernanceState _state;
    private readonly GovernanceLocale _locale;

    public GovernanceBridge(GovernanceState state, GovernanceLocale locale)
    {
        _state = state;
        _locale = locale;
    }

    public CommandResult Execute(IGovernanceCommand command)
    {
        var check = command.Validate(_state);
        if (!check.IsOk) return check;
        command.Apply(_state);
        return CommandResult.Ok();
    }

    public GovernanceSnapshot BuildSnapshot()
    {
        var comp = _state.Legitimacy.ComputeComposite(
            Fixed64.FromBasisPoints(3400),
            Fixed64.FromBasisPoints(3300),
            Fixed64.FromBasisPoints(3300),
            _state.ActiveCrisis == CrisisType.None ? Fixed64.Zero : Fixed64.FromInt(10));

        var cabinet = _locale.CabinetSeats.Select(seat =>
        {
            _state.CabinetSeats.TryGetValue(seat.Id, out var holderId);
            var ch = holderId.HasValue && _state.Characters.TryGetValue(holderId.Value, out var rec) ? rec : null;
            return new CabinetSlotSnapshot(
                seat.Id, seat.Title, ch is null,
                ch?.Name, ch?.Admin, ch?.Loyalty, ch?.PortraitSeed);
        }).ToList();

        var factions = _state.Factions.Values
            .Select(f => new FactionSnapshot(
                f.Id, f.DisplayName, f.CloutPercent.ToDoubleForDisplayOnly(),
                f.Satisfaction, f.Radicalism, f.InGovernment))
            .ToList();

        var reforms = _state.ActiveReforms
            .Select(r => new ReformSnapshot(r.SlotIndex, r.LawCategory, r.TargetLawId, r.Stage, r.ProgressPercent))
            .ToList();

        return new GovernanceSnapshot(
            _state.CountryCode, _state.Regime, _locale.MergeExecutiveCards,
            _state.Legitimacy.DynastyOrConstitution.ToDoubleForDisplayOnly(),
            _state.Legitimacy.InstitutionalCapacity.ToDoubleForDisplayOnly(),
            _state.Legitimacy.ProvincialConsent.ToDoubleForDisplayOnly(),
            comp.ToDoubleForDisplayOnly(),
            _state.Stability, _state.CrisisMeter, _state.ActiveCrisis,
            cabinet, factions, reforms);
    }
}
