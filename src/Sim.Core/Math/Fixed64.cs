using System.Globalization;

namespace GrandStrategy.Sim.Core.Math;

/// <summary>
/// Deterministik sabit noktalı sayı (Q48.16).
/// Sim.Core içinde float/double kullanımı yasaktır.
/// </summary>
public readonly struct Fixed64 : IEquatable<Fixed64>, IComparable<Fixed64>
{
    public const int Shift = 16;
    public const long OneRaw = 1L << Shift;

    public static readonly Fixed64 Zero = new(0);
    public static readonly Fixed64 One = new(OneRaw);
    public static readonly Fixed64 Half = new(OneRaw >> 1);
    public static readonly Fixed64 MaxValue = new(long.MaxValue);
    public static readonly Fixed64 MinValue = new(long.MinValue);

    public readonly long Raw;

    private Fixed64(long raw) => Raw = raw;

    public static Fixed64 FromRaw(long raw) => new(raw);
    public static Fixed64 FromInt(long value) => new(checked(value << Shift));

    /// <summary>
    /// Yüzde değerinden sabit noktalı oran üretir. Örn: FromBasisPoints(1250) = 0.1250 (%12.5).
    /// </summary>
    public static Fixed64 FromBasisPoints(long bps) =>
        new((long)(((Int128)bps << Shift) / 10_000));

    public static Fixed64 FromRatio(long numerator, long denominator)
    {
        if (denominator == 0)
            throw new DivideByZeroException("Fixed64 ratio paydası sıfır olamaz.");
        return new((long)(((Int128)numerator << Shift) / denominator));
    }

    public long ToIntTruncated() => Raw >> Shift;

    public static Fixed64 operator +(Fixed64 a, Fixed64 b) => new(checked(a.Raw + b.Raw));
    public static Fixed64 operator -(Fixed64 a, Fixed64 b) => new(checked(a.Raw - b.Raw));
    public static Fixed64 operator -(Fixed64 a) => new(checked(-a.Raw));

    public static Fixed64 operator *(Fixed64 a, Fixed64 b) =>
        new((long)(((Int128)a.Raw * b.Raw) >> Shift));

    public static Fixed64 operator /(Fixed64 a, Fixed64 b)
    {
        if (b.Raw == 0)
            throw new DivideByZeroException("Fixed64 sıfıra bölünemez.");
        return new((long)(((Int128)a.Raw << Shift) / b.Raw));
    }

    public static bool operator ==(Fixed64 a, Fixed64 b) => a.Raw == b.Raw;
    public static bool operator !=(Fixed64 a, Fixed64 b) => a.Raw != b.Raw;
    public static bool operator <(Fixed64 a, Fixed64 b) => a.Raw < b.Raw;
    public static bool operator >(Fixed64 a, Fixed64 b) => a.Raw > b.Raw;
    public static bool operator <=(Fixed64 a, Fixed64 b) => a.Raw <= b.Raw;
    public static bool operator >=(Fixed64 a, Fixed64 b) => a.Raw >= b.Raw;

    public static Fixed64 Clamp(Fixed64 value, Fixed64 min, Fixed64 max)
    {
        if (value < min) return min;
        if (value > max) return max;
        return value;
    }

    public bool Equals(Fixed64 other) => Raw == other.Raw;
    public override bool Equals(object? obj) => obj is Fixed64 other && Equals(other);
    public override int GetHashCode() => Raw.GetHashCode();
    public int CompareTo(Fixed64 other) => Raw.CompareTo(other.Raw);

    public override string ToString()
    {
        bool negative = Raw < 0;
        ulong absRaw = negative ? unchecked((ulong)(-Raw)) : (ulong)Raw;
        ulong whole = absRaw >> Shift;
        ulong frac = ((absRaw & ((1UL << Shift) - 1)) * 10_000UL) >> Shift;
        return string.Create(CultureInfo.InvariantCulture,
            $"{(negative ? "-" : "")}{whole}.{frac:D4}");
    }
}
