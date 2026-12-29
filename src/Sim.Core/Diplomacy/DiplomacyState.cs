using GrandStrategy.Sim.Core.Math;

namespace GrandStrategy.Sim.Core.Diplomacy;

public sealed class War
{
    public required int Id { get; init; }
    public required int AttackerLeader { get; init; }
    public required int DefenderLeader { get; init; }
    public required int StartDay { get; init; }
    public SortedSet<int> Attackers { get; } = new();
    public SortedSet<int> Defenders { get; } = new();

    /// <summary>-100 (savunan kazanıyor) .. +100 (saldıran kazanıyor).</summary>
    public Fixed64 Score { get; set; }

    public bool Involves(int countryId) => Attackers.Contains(countryId) || Defenders.Contains(countryId);

    public bool AreEnemies(int a, int b) =>
        (Attackers.Contains(a) && Defenders.Contains(b)) || (Attackers.Contains(b) && Defenders.Contains(a));

    /// <summary>Verilen lider açısından savaş skoru (+ iyi).</summary>
    public Fixed64 ScoreFor(int countryId) => Attackers.Contains(countryId) ? Score : -Score;
}

/// <summary>İlişkiler, antlaşmalar, ateşkesler ve savaşlar. Çiftler sırasız anahtarla saklanır.</summary>
public sealed class DiplomacyState
{
    public const int MinRelation = -200;
    public const int MaxRelation = 200;

    public SortedDictionary<long, int> Relations { get; } = new();
    public SortedSet<long> Alliances { get; } = new();
    public SortedSet<long> TradeAgreements { get; } = new();
    public SortedDictionary<long, int> Truces { get; } = new(); // bitiş günü
    public SortedDictionary<long, int> LastEnvoy { get; } = new(); // son elçi günü
    public List<War> Wars { get; } = new();
    public int NextWarId { get; set; } = 1;

    public static long Key(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
    public static (int A, int B) Split(long key) => ((int)(key >> 32), (int)(key & 0xFFFFFFFF));

    public int Relation(int a, int b) => Relations.GetValueOrDefault(Key(a, b));

    public void AddRelation(int a, int b, int delta)
    {
        long key = Key(a, b);
        Relations[key] = System.Math.Clamp(Relations.GetValueOrDefault(key) + delta, MinRelation, MaxRelation);
    }

    public bool Allied(int a, int b) => Alliances.Contains(Key(a, b));
    public bool Trading(int a, int b) => TradeAgreements.Contains(Key(a, b));
    public bool HasTruce(int a, int b, int today) => Truces.TryGetValue(Key(a, b), out int until) && until > today;

    public bool IsAtWar(int countryId)
    {
        foreach (var w in Wars)
            if (w.Involves(countryId))
                return true;
        return false;
    }

    public War? WarBetween(int a, int b) => Wars.Find(w => w.AreEnemies(a, b));
    public War? FindWar(int id) => Wars.Find(w => w.Id == id);
}
