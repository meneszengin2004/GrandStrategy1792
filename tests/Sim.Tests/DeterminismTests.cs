using GrandStrategy.Sim.Core.Commands;
using GrandStrategy.Sim.Core.Engine;
using GrandStrategy.Sim.Core.Math;
using GrandStrategy.Sim.Core.State;
using Xunit;

namespace GrandStrategy.Sim.Tests;

public class DeterminismTests
{
    [Fact]
    public void TwoRunsWithSameSeedAndCommands_ProduceIdenticalChecksum()
    {
        ulong RunOnce()
        {
            var engine = new SimulationEngine(SimState.CreateDefault1792(1792UL));
            for (int day = 0; day < 1000; day++)
            {
                if (day == 120)
                    engine.Commands.Enqueue(new SetTaxRateCommand(1, Fixed64.FromBasisPoints(2600)));
                engine.TickDay();
            }
            return engine.GetChecksum();
        }

        Assert.Equal(RunOnce(), RunOnce());
    }
}
