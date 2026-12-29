using GrandStrategy.Sim.Core.Economy;

namespace GrandStrategy.Sim.Core.State;

public enum TerrainType
{
    Plains,
    Forest,
    Arid,
    Mountain,
    Polar
}

/// <summary>Bir harita eyaletinin (PID) oynanış durumu.</summary>
public sealed class ProvinceState
{
    public required int Pid { get; init; }
    public required string Name { get; init; }
    public required int OwnerId { get; set; }
    public required int AreaKm2 { get; init; }
    public required int[] Neighbors { get; init; }
    public required bool IsCoastal { get; init; }
    public required TerrainType Terrain { get; init; }
    public required Good Good { get; init; }
    public long Population { get; set; }
    public int Development { get; set; } = 1; // 1..10
    public const int MaxDevelopment = 10;
}
