using System;

namespace GrandStrategy.Sim.Core.Governance;

/// <summary>
/// Deterministik sabit noktalı sayı (10000 = 1.0000).
/// Çok oyunculu ve tekrar oynatma (replay) checksum tutarlılığı için double/float yerine kullanılır.
/// </summary>
public readonly record struct Fixed64(long Raw) : IComparable<Fixed64>
{
    public const long Scale = 10_000L;

    public static readonly Fixed64 Zero = new(0);
    public static readonly Fixed64 One = new(Scale);
    public static readonly Fixed64 Hundred = new(100L * Scale);

    public static Fixed64 FromInt(int value) => new((long)value * Scale);
    public static Fixed64 FromPercent(int percent) => new((long)percent * (Scale / 100));
    public static Fixed64 FromBasisPoints(long bp) => new(bp); // 100 bp = 0.01

    public int ToIntTruncated() => (int)(Raw / Scale);
    public double ToDoubleForDisplayOnly() => (double)Raw / Scale;

    public static Fixed64 operator +(Fixed64 a, Fixed64 b) => new(a.Raw + b.Raw);
    public static Fixed64 operator -(Fixed64 a, Fixed64 b) => new(a.Raw - b.Raw);
    public static Fixed64 operator -(Fixed64 a) => new(-a.Raw);
    public static Fixed64 operator *(Fixed64 a, Fixed64 b) => new((a.Raw * b.Raw) / Scale);
    public static Fixed64 operator /(Fixed64 a, Fixed64 b) => b.Raw == 0 ? Zero : new((a.Raw * Scale) / b.Raw);

    public static bool operator <(Fixed64 a, Fixed64 b) => a.Raw < b.Raw;
    public static bool operator >(Fixed64 a, Fixed64 b) => a.Raw > b.Raw;
    public static bool operator <=(Fixed64 a, Fixed64 b) => a.Raw <= b.Raw;
    public static bool operator >=(Fixed64 a, Fixed64 b) => a.Raw >= b.Raw;

    public static Fixed64 Clamp(Fixed64 v, Fixed64 min, Fixed64 max)
    {
        if (v.Raw < min.Raw) return min;
        if (v.Raw > max.Raw) return max;
        return v;
    }

    public int CompareTo(Fixed64 other) => Raw.CompareTo(other.Raw);
    public override string ToString() => $"{(double)Raw / Scale:0.00}";
}
