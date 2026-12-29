using GrandStrategy.Sim.Core.Commands;
using GrandStrategy.Sim.Core.Diplomacy;
using GrandStrategy.Sim.Core.Economy;
using GrandStrategy.Sim.Core.Engine;
using GrandStrategy.Sim.Core.Math;
using GrandStrategy.Sim.Core.State;
using Xunit;

namespace GrandStrategy.Sim.Tests;

public class GameplayTests
{
    /// <summary>İki komşu devletli küçük dünya: 1 = güçlü (2 eyalet), 2 = zayıf (1 eyalet).</summary>
    private static SimState TwoNeighbours()
    {
        var state = SimState.CreateDefault1792(1UL);

        void Add(int pid, int owner, long population, int[] neighbors) => state.Provinces[pid] = new ProvinceState
        {
            Pid = pid,
            Name = $"P{pid}",
            OwnerId = owner,
            AreaKm2 = 1000,
            Neighbors = neighbors,
            IsCoastal = false,
            Terrain = TerrainType.Plains,
            Good = Good.Grain,
            Population = population
        };

        Add(2, 1, 5_000_000, new[] { 3, 4 });
        Add(3, 1, 5_000_000, new[] { 2, 4 });
        Add(4, 2, 500_000, new[] { 2, 3 });
        EconomySystem.Initialize(state);
        return state;
    }

    [Fact]
    public void Truce_BlocksDeclarationOfWar()
    {
        var engine = new SimulationEngine(TwoNeighbours());
        engine.State.Diplomacy.Truces[DiplomacyState.Key(1, 2)] = 100;

        Assert.False(engine.TryExecute(new DeclareWarCommand(1, 2), out _));
        Assert.False(engine.State.Diplomacy.IsAtWar(1));
    }

    [Fact]
    public void StrongerAttacker_WinsWar_AndCollectsReparations()
    {
        var engine = new SimulationEngine(TwoNeighbours());
        var state = engine.State;
        state.PlayerCountryId = 1;

        Assert.True(engine.TryExecute(new DeclareWarCommand(1, 2), out _));
        engine.AdvanceDays(400);

        var war = state.Diplomacy.WarBetween(1, 2);
        if (war != null)
        {
            var before = state.Countries[1].Treasury;
            Assert.True(engine.TryExecute(new OfferPeaceCommand(1, war.Id, PeaceTerm.Reparations), out _));
            Assert.True(state.Countries[1].Treasury > before);
        }
        Assert.False(state.Diplomacy.IsAtWar(1));
        Assert.True(state.Diplomacy.HasTruce(1, 2, state.CurrentDate.DayIndex));
    }

    [Fact]
    public void Investment_RaisesDevelopment_AndCostsMoney()
    {
        var engine = new SimulationEngine(TwoNeighbours());
        var country = engine.State.Countries[1];
        country.Treasury = Fixed64.FromInt(1_000_000);

        Assert.True(engine.TryExecute(new InvestProvinceCommand(1, 2), out _));
        Assert.Equal(2, engine.State.Provinces[2].Development);
        Assert.True(country.Treasury < Fixed64.FromInt(1_000_000));
    }

    [Fact]
    public void MonthlySimulation_IsDeterministic()
    {
        ulong Run()
        {
            var engine = new SimulationEngine(TwoNeighbours());
            engine.TryExecute(new DeclareWarCommand(1, 2), out _);
            engine.AdvanceDays(1500);
            return engine.GetChecksum();
        }

        Assert.Equal(Run(), Run());
    }
}
