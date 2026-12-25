namespace GrandStrategy.Sim.Core.Rng;

/// <summary>
/// Deterministik PCG32 (XSH-RR) rastgele sayı üreteci.
/// Durum boyutu yalnızca 16 bayttır (state + inc).
/// </summary>
public struct Pcg32
{
    private ulong _state;
    private ulong _inc; // Daima tek sayı: (stream << 1) | 1

    public readonly ulong State => _state;
    public readonly ulong Inc => _inc;

    public Pcg32(ulong seed, ulong stream)
    {
        _inc = (stream << 1) | 1UL;
        _state = 0UL;
        NextUInt();
        _state = unchecked(_state + seed);
        NextUInt();
    }

    public static Pcg32 Restore(ulong state, ulong inc) => new()
    {
        _state = state,
        _inc = inc | 1UL
    };

    public uint NextUInt()
    {
        ulong oldState = _state;
        _state = unchecked(oldState * 6364136223846793005UL + _inc);
        uint xorshifted = (uint)(((oldState >> 18) ^ oldState) >> 27);
        int rot = (int)(oldState >> 59);
        return (xorshifted >> rot) | (xorshifted << ((-rot) & 31));
    }

    /// <summary>
    /// [0, bound) aralığında yanlılık-giderilmiş (rejection sampling) rastgele tamsayı üretir.
    /// </summary>
    public uint NextBounded(uint bound)
    {
        if (bound == 0)
            throw new ArgumentOutOfRangeException(nameof(bound), "Üst sınır sıfırdan büyük olmalı.");
        uint threshold = unchecked((uint)(-(int)bound)) % bound;
        while (true)
        {
            uint r = NextUInt();
            if (r >= threshold)
                return r % bound;
        }
    }

    public bool RollBasisPoints(uint chanceBps)
    {
        if (chanceBps >= 10_000) return true;
        if (chanceBps == 0) return false;
        return NextBounded(10_000) < chanceBps;
    }
}
