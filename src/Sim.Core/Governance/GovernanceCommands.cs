using System;
using System.Linq;

namespace GrandStrategy.Sim.Core.Governance;

public readonly record struct CommandResult(bool IsOk, string? ErrorCode = null)
{
    public static CommandResult Ok() => new(true, null);
    public static CommandResult Reject(string code) => new(false, code);
}

public interface IGovernanceCommand
{
    CommandResult Validate(GovernanceState state);
    void Apply(GovernanceState state);
}

/// <summary>1. Kabine veya valilik koltuÄŸuna karakter atama.</summary>
public sealed class AppointCharacterCommand : IGovernanceCommand
{
    public required Guid CharacterId { get; init; }
    public required string SeatId { get; init; }

    public CommandResult Validate(GovernanceState state)
    {
        if (!state.CabinetSeats.ContainsKey(SeatId))
            return CommandResult.Reject("UNKNOWN_SEAT");
        if (!state.Characters.TryGetValue(CharacterId, out var ch) || !ch.IsAlive)
            return CommandResult.Reject("CHARACTER_UNAVAILABLE");
        if (ch.Role == CharacterRole.Exiled)
            return CommandResult.Reject("CHARACTER_EXILED");
        if (ch.AssignedSeatId == SeatId)
            return CommandResult.Reject("ALREADY_ASSIGNED");
        return CommandResult.Ok();
    }

    public void Apply(GovernanceState state)
    {
        if (state.CabinetSeats[SeatId] is Guid oldId && state.Characters.TryGetValue(oldId, out var oldHolder))
        {
            oldHolder.AssignedSeatId = null;
            oldHolder.Role = CharacterRole.ReserveCandidate;
            if (state.Factions.TryGetValue(oldHolder.FactionId, out var oldFac))
                oldFac.Satisfaction = System.Math.Clamp(oldFac.Satisfaction - 6, -100, 100);
        }

        var next = state.Characters[CharacterId];
        if (next.AssignedSeatId is string prevSeat && state.CabinetSeats.ContainsKey(prevSeat))
            state.CabinetSeats[prevSeat] = null;

        next.AssignedSeatId = SeatId;
        next.Role = CharacterRole.Minister;
        state.CabinetSeats[SeatId] = CharacterId;

        if (state.Factions.TryGetValue(next.FactionId, out var nextFac))
            nextFac.Satisfaction = System.Math.Clamp(nextFac.Satisfaction + 5, -100, 100);
    }
}

/// <summary>2. Karakteri gÃ¶revden alma (vekÃ¢let moduna dÃ¼ÅŸÃ¼rÃ¼r).</summary>
public sealed class DismissCharacterCommand : IGovernanceCommand
{
    public required string SeatId { get; init; }

    public CommandResult Validate(GovernanceState state)
    {
        if (!state.CabinetSeats.TryGetValue(SeatId, out var holderId) || holderId is null)
            return CommandResult.Reject("SEAT_ALREADY_VACANT");
        return CommandResult.Ok();
    }

    public void Apply(GovernanceState state)
    {
        var holderId = state.CabinetSeats[SeatId]!.Value;
        state.CabinetSeats[SeatId] = null;
        if (state.Characters.TryGetValue(holderId, out var ch))
        {
            ch.AssignedSeatId = null;
            ch.Role = CharacterRole.ReserveCandidate;
            if (state.Factions.TryGetValue(ch.FactionId, out var fac))
                fac.Satisfaction = System.Math.Clamp(fac.Satisfaction - 8, -100, 100);
        }
    }
}

/// <summary>3. 4 aÅŸamalÄ± reform hattÄ±na yeni yasa ekleme.</summary>
public sealed class StartLawReformCommand : IGovernanceCommand
{
    public required string LawCategory { get; init; }
    public required string TargetLawId { get; init; }

    public CommandResult Validate(GovernanceState state)
    {
        if (state.ActiveReforms.Count >= state.MaxReformSlots)
            return CommandResult.Reject("NO_FREE_REFORM_SLOT");
        if (state.ActiveReforms.Any(r => r.LawCategory == LawCategory))
            return CommandResult.Reject("CATEGORY_ALREADY_IN_PROGRESS");
        if (state.ActiveLaws.TryGetValue(LawCategory, out var current) && current == TargetLawId)
            return CommandResult.Reject("LAW_ALREADY_ACTIVE");
        return CommandResult.Ok();
    }

    public void Apply(GovernanceState state)
    {
        state.ActiveReforms.Add(new ReformSlot
        {
            SlotIndex = state.ActiveReforms.Count,
            LawCategory = LawCategory,
            TargetLawId = TargetLawId,
            Stage = ReformStage.Draft,
            ProgressPercent = 0
        });
    }
}

/// <summary>4. MÃ¼zakere/TaÅŸra Direnci olayÄ±nÄ± Ã§Ã¶zme (taviz, baskÄ±, bÃ¼tÃ§e).</summary>
public sealed class ResolveReformEventCommand : IGovernanceCommand
{
    public required int SlotIndex { get; init; }
    public required int ChoiceId { get; init; } // 0 = Taviz, 1 = BaskÄ±, 2 = Geri Ã‡ek

    public CommandResult Validate(GovernanceState state)
    {
        var slot = state.ActiveReforms.FirstOrDefault(r => r.SlotIndex == SlotIndex);
        if (slot is null) return CommandResult.Reject("SLOT_NOT_FOUND");
        return CommandResult.Ok();
    }

    public void Apply(GovernanceState state)
    {
        var slot = state.ActiveReforms.First(r => r.SlotIndex == SlotIndex);
        slot.HasActiveEvent = false;
        slot.PendingEventId = null;

        switch (ChoiceId)
        {
            case 0: slot.ConcessionBonusPercent += 12; break;
            case 1:
                slot.ProgressPercent = System.Math.Min(100, slot.ProgressPercent + 18);
                state.CrisisMeter = System.Math.Clamp(state.CrisisMeter + 8, 0, 100);
                break;
            case 2:
                state.ActiveReforms.Remove(slot);
                break;
        }
    }
}

/// <summary>5. Kurum hedef seviyesini deÄŸiÅŸtirme (1..5).</summary>
public sealed class SetInstitutionLevelCommand : IGovernanceCommand
{
    public required InstitutionType Institution { get; init; }
    public required int TargetLevel { get; init; }

    public CommandResult Validate(GovernanceState state)
    {
        if (TargetLevel < 1 || TargetLevel > 5)
            return CommandResult.Reject("INVALID_LEVEL");
        if (!state.Institutions.ContainsKey(Institution))
            return CommandResult.Reject("INSTITUTION_MISSING");
        return CommandResult.Ok();
    }

    public void Apply(GovernanceState state)
    {
        var inst = state.Institutions[Institution];
        inst.TargetLevel = TargetLevel;
        inst.TransitionMonthsLeft = inst.CurrentLevel == TargetLevel ? 0 : 6;
    }
}

/// <summary>6. Ã–zel karar veya ferman yÃ¼rÃ¼rlÃ¼ÄŸe koyma.</summary>
public sealed class EnactDecisionCommand : IGovernanceCommand
{
    public required string DecisionId { get; init; }
    public int ConsentDelta { get; init; } = 0;
    public int CrisisDelta { get; init; } = 0;

    public CommandResult Validate(GovernanceState state)
    {
        if (state.EnactedDecisions.Contains(DecisionId))
            return CommandResult.Reject("DECISION_ALREADY_ENACTED");
        return CommandResult.Ok();
    }

    public void Apply(GovernanceState state)
    {
        state.EnactedDecisions.Add(DecisionId);
        state.Legitimacy = state.Legitimacy with
        {
            ProvincialConsent = Fixed64.Clamp(
                state.Legitimacy.ProvincialConsent + Fixed64.FromInt(ConsentDelta),
                Fixed64.Zero, Fixed64.Hundred)
        };
        state.CrisisMeter = System.Math.Clamp(state.CrisisMeter + CrisisDelta, 0, 100);
    }
}
