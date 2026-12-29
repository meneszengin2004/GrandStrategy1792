using GrandStrategy.Sim.Core.Diplomacy;
using GrandStrategy.Sim.Core.Economy;
using GrandStrategy.Sim.Core.Math;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.Sim.Core.Commands;

public sealed record SetMobilizationCommand(int IssuedByCountryId, MobilizationLevel Level) : ICommand
{
    public bool CanExecute(SimState state, out string? failureReason)
    {
        failureReason = null;
        if (!state.Countries.TryGetValue(IssuedByCountryId, out var c))
            failureReason = "Ülke bulunamadı.";
        else if (c.Mobilization == Level)
            failureReason = "Ordu zaten bu düzeyde.";
        return failureReason == null;
    }

    public void Execute(SimState state)
    {
        state.Countries[IssuedByCountryId].Mobilization = Level;
        EconomySystem.UpdateBudgets(state);
    }
}

public sealed record InvestProvinceCommand(int IssuedByCountryId, int Pid) : ICommand
{
    public static Fixed64 Cost(ProvinceState p) => Fixed64.FromInt(3000L * p.Development + p.Population / 500);

    public bool CanExecute(SimState state, out string? failureReason)
    {
        failureReason = null;
        if (!state.Countries.TryGetValue(IssuedByCountryId, out var c) || !state.Provinces.TryGetValue(Pid, out var p))
            failureReason = "Eyalet bulunamadı.";
        else if (p.OwnerId != IssuedByCountryId)
            failureReason = "Bu eyalet sizin değil.";
        else if (p.Development >= ProvinceState.MaxDevelopment)
            failureReason = "Gelişmişlik en üst düzeyde.";
        else if (c.Treasury < Cost(p))
            failureReason = "Hazine yetersiz.";
        return failureReason == null;
    }

    public void Execute(SimState state)
    {
        var p = state.Provinces[Pid];
        state.Countries[IssuedByCountryId].Treasury -= Cost(p);
        p.Development++;
        EconomySystem.UpdateBudgets(state);
    }
}

/// <summary>İlişkiyi geliştirmek için elçi gönderir (30 günde bir).</summary>
public sealed record SendEnvoyCommand(int IssuedByCountryId, int TargetId) : ICommand
{
    public static readonly Fixed64 Cost = Fixed64.FromInt(4000);
    public const int CooldownDays = 30;

    public bool CanExecute(SimState state, out string? failureReason)
    {
        failureReason = null;
        var d = state.Diplomacy;
        if (IssuedByCountryId == TargetId
            || !state.Countries.TryGetValue(IssuedByCountryId, out var c)
            || !state.Countries.ContainsKey(TargetId))
            failureReason = "Geçersiz hedef.";
        else if (d.WarBetween(IssuedByCountryId, TargetId) != null)
            failureReason = "Savaştaki devlete elçi gönderilemez.";
        else if (d.LastEnvoy.TryGetValue(DiplomacyState.Key(IssuedByCountryId, TargetId), out int day)
                 && state.CurrentDate.DayIndex - day < CooldownDays)
            failureReason = "Elçi henüz dönmedi (30 gün).";
        else if (c.Treasury < Cost)
            failureReason = "Hazine yetersiz.";
        return failureReason == null;
    }

    public void Execute(SimState state)
    {
        state.Countries[IssuedByCountryId].Treasury -= Cost;
        state.Diplomacy.AddRelation(IssuedByCountryId, TargetId, 15);
        state.Diplomacy.LastEnvoy[DiplomacyState.Key(IssuedByCountryId, TargetId)] = state.CurrentDate.DayIndex;
    }
}

public enum TreatyType
{
    Alliance,
    Trade
}

public sealed record ProposeTreatyCommand(int IssuedByCountryId, int TargetId, TreatyType Type) : ICommand
{
    public bool CanExecute(SimState state, out string? failureReason)
    {
        failureReason = null;
        var d = state.Diplomacy;
        if (IssuedByCountryId == TargetId
            || !state.Countries.TryGetValue(IssuedByCountryId, out var from)
            || !state.Countries.TryGetValue(TargetId, out var to))
            failureReason = "Geçersiz hedef.";
        else if (d.WarBetween(IssuedByCountryId, TargetId) != null)
            failureReason = "Savaş sürüyor.";
        else if (Type == TreatyType.Alliance && (from.IsSubject || to.IsSubject))
            failureReason = "Bağlı devletler ittifak kuramaz.";
        else if (Type == TreatyType.Alliance ? d.Allied(IssuedByCountryId, TargetId) : d.Trading(IssuedByCountryId, TargetId))
            failureReason = "Antlaşma zaten var.";
        else
        {
            int score = Type == TreatyType.Alliance
                ? DiplomacyRules.AllianceAcceptance(state, IssuedByCountryId, TargetId)
                : DiplomacyRules.TradeAcceptance(state, IssuedByCountryId, TargetId);
            if (score < 0)
                failureReason = $"Reddeder ({score} puan).";
        }
        return failureReason == null;
    }

    public void Execute(SimState state)
    {
        long key = DiplomacyState.Key(IssuedByCountryId, TargetId);
        var set = Type == TreatyType.Alliance ? state.Diplomacy.Alliances : state.Diplomacy.TradeAgreements;
        set.Add(key);
        state.AddNews($"ANTLAŞMA: {state.Countries[IssuedByCountryId].DisplayName} – {state.Countries[TargetId].DisplayName} " +
                      (Type == TreatyType.Alliance ? "ittifak kurdu." : "ticaret antlaşması imzaladı."));
        EconomySystem.UpdateBudgets(state);
    }
}

public sealed record BreakTreatyCommand(int IssuedByCountryId, int TargetId, TreatyType Type) : ICommand
{
    public bool CanExecute(SimState state, out string? failureReason)
    {
        bool exists = Type == TreatyType.Alliance
            ? state.Diplomacy.Allied(IssuedByCountryId, TargetId)
            : state.Diplomacy.Trading(IssuedByCountryId, TargetId);
        failureReason = exists ? null : "Böyle bir antlaşma yok.";
        return exists;
    }

    public void Execute(SimState state)
    {
        long key = DiplomacyState.Key(IssuedByCountryId, TargetId);
        (Type == TreatyType.Alliance ? state.Diplomacy.Alliances : state.Diplomacy.TradeAgreements).Remove(key);
        state.Diplomacy.AddRelation(IssuedByCountryId, TargetId, -30);
        EconomySystem.UpdateBudgets(state);
    }
}

public sealed record DeclareWarCommand(int IssuedByCountryId, int TargetId) : ICommand
{
    public bool CanExecute(SimState state, out string? failureReason) =>
        DiplomacyRules.CanDeclareWar(state, IssuedByCountryId, TargetId, out failureReason);

    public void Execute(SimState state)
    {
        DiplomacyRules.DeclareWar(state, IssuedByCountryId, TargetId);
        EconomySystem.UpdateBudgets(state);
    }
}

public sealed record OfferPeaceCommand(int IssuedByCountryId, int WarId, PeaceTerm Term) : ICommand
{
    public bool CanExecute(SimState state, out string? failureReason)
    {
        var war = state.Diplomacy.FindWar(WarId);
        if (war == null)
        {
            failureReason = "Savaş bulunamadı.";
            return false;
        }
        return DiplomacyRules.CanMakePeace(state, IssuedByCountryId, war, Term, out failureReason);
    }

    public void Execute(SimState state)
    {
        DiplomacyRules.MakePeace(state, IssuedByCountryId, state.Diplomacy.FindWar(WarId)!, Term);
        EconomySystem.UpdateBudgets(state);
    }
}
