using System;
using System.Collections.Generic;

namespace GrandStrategy.Sim.Core.Governance;

public sealed class CharacterRecord
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Key { get; init; }          // Ör. "selim_iii", "koca_yusuf"
    public required string Name { get; set; }
    public string Title { get; set; } = string.Empty;
    public required string CulturePack { get; init; }  // Ör. "ottoman_1792", "north_america_1792"
    public string? PresetId { get; init; }             // Tarihi el yapımı 3B yüz varsa
    public int PortraitSeed { get; init; }             // Deterministik prosedürel 3B seed

    public CharacterRole Role { get; set; }
    public string? AssignedSeatId { get; set; }        // Ör. "sadrazam", "treasury", null = boşta
    public string FactionId { get; set; } = "neutral";
    public StanceType Stance { get; set; } = StanceType.Neutral;

    public int Age { get; set; }
    public int Health { get; set; } = 85;              // 0..100
    public bool IsAlive { get; set; } = true;

    public int Admin { get; set; } = 5;                // 1..10
    public int Diplomacy { get; set; } = 5;            // 1..10
    public int Military { get; set; } = 5;             // 1..10
    public int ReformDrive { get; set; } = 50;         // 0..100
    public int Loyalty { get; set; } = 75;             // 0..100

    public List<string> Traits { get; init; } = new();
    public string Bio { get; set; } = string.Empty;
    public string Duty { get; set; } = string.Empty;
}
