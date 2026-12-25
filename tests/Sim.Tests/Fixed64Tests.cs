using GrandStrategy.Sim.Core.Math;
using Xunit;

namespace GrandStrategy.Sim.Tests;

public class Fixed64Tests
{
    [Fact]
    public void BasicArithmetic_IsExact()
    {
        var a = Fixed64.FromInt(10);
        var b = Fixed64.FromBasisPoints(2500); // 0.25
        Assert.Equal(Fixed64.FromBasisPoints(25_000), a * b);
        Assert.Equal(Fixed64.FromInt(40), a / b);
    }

    [Fact]
    public void Clamp_RespectsBounds()
    {
        var result = Fixed64.Clamp(Fixed64.FromInt(100), Fixed64.Zero, Fixed64.One);
        Assert.Equal(Fixed64.One, result);
    }
}
