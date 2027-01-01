using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace GrandStrategy.Sim.Core.Governance;

public sealed class GovernanceState
{
    public required string CountryCode { get; init; }
    public RegimeType Regime { get; set; }
    public LegitimacyTriad Legitimacy { get; set; } = new(Fixed64.FromInt(70), Fixed64.FromInt(60), Fixed64.FromInt(60));
    public int Stability { get; set; } = 60;
    public int CrisisMeter { get; set; } = 0;         // 0..100
    public CrisisType ActiveCrisis { get; set; } = CrisisType.None;
    public int MaxReformSlots { get; set; } = 2;
    public int RandomSeed { get; set; } = 17920110;

    public Dictionary<Guid, CharacterRecord> Characters { get; } = new();
    public Dictionary<string, FactionRecord> Factions { get; } = new();
    public Dictionary<string, Guid?> CabinetSeats { get; } = new();
    public Dictionary<string, string> ActiveLaws { get; } = new();
    public Dictionary<InstitutionType, InstitutionRecord> Institutions { get; } = new();
    public List<ReformSlot> ActiveReforms { get; } = new();
    public HashSet<string> EnactedDecisions { get; } = new();

    /// <summary>Deterministik SHA-256 checksum (çok rejimli CI testleri için).</summary>
    public string ComputeChecksum()
    {
        var sb = new StringBuilder();
        sb.Append(CountryCode).Append('|').Append((int)Regime).Append('|')
          .Append(Legitimacy.DynastyOrConstitution.Raw).Append('|')
          .Append(Legitimacy.InstitutionalCapacity.Raw).Append('|')
          .Append(Legitimacy.ProvincialConsent.Raw).Append('|')
          .Append(Stability).Append('|').Append(CrisisMeter).Append('|');

        foreach (var kv in CabinetSeats.OrderBy(k => k.Key, StringComparer.Ordinal))
            sb.Append(kv.Key).Append('=').Append(kv.Value?.ToString() ?? "VACANT").Append(';');

        foreach (var kv in Factions.OrderBy(k => k.Key, StringComparer.Ordinal))
            sb.Append(kv.Key).Append(':').Append(kv.Value.Satisfaction).Append('/').Append(kv.Value.Radicalism).Append(';');

        foreach (var r in ActiveReforms.OrderBy(x => x.SlotIndex))
            sb.Append(r.TargetLawId).Append('@').Append((int)r.Stage).Append(':').Append(r.ProgressPercent).Append(';');

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
        return Convert.ToHexString(bytes);
    }
}
