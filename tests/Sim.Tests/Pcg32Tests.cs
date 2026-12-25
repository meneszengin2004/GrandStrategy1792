using GrandStrategy.Sim.Core.Rng;
using Xunit;

namespace GrandStrategy.Sim.Tests;

public class Pcg32Tests
{
    [Fact]
    public void SameSeedAndStream_ProduceIdenticalSequence()
    {
        var a = new Pcg32(17920110UL, 1);
        var b = new Pcg32(17920110UL, 1);

        for (int i = 0; i < 10_000; i++)
            Assert.Equal(a.NextUInt(), b.NextUInt());
    }

    [Fact]
    public void DifferentStreams_ProduceDifferentSequence()
    {
        var a = new Pcg32(17920110UL, 1);
        var b = new Pcg32(17920110UL, 2);
        Assert.NotEqual(a.NextUInt(), b.NextUInt());
    }
}
