using System.Globalization;

namespace GrandStrategy.Sim.Core.Time;

/// <summary>
/// 10 Ocak 1792 (0. gün) ile 29 Ekim 1923 (48.138. gün) arası deterministik oyun takvimi.
/// Başlangıç ve bitiş günleri dahil toplam 48.139 oyun günü içerir.
/// </summary>
public readonly struct SimDate : IEquatable<SimDate>, IComparable<SimDate>
{
    public static readonly DateOnly StartDate = new(1792, 1, 10);
    public static readonly DateOnly EndDate = new(1923, 10, 29);

    /// <summary>Başlangıç ve bitiş dahil toplam oyun günü sayısı (48.139).</summary>
    public const int TotalCampaignDays = 48_139;

    /// <summary>0 = 10 Ocak 1792, 48138 = 29 Ekim 1923.</summary>
    public readonly int DayIndex;

    public SimDate(int dayIndex)
    {
        if (dayIndex < 0)
            throw new ArgumentOutOfRangeException(nameof(dayIndex));
        DayIndex = dayIndex;
    }

    public DateOnly ToCalendarDate() => StartDate.AddDays(DayIndex);
    public SimDate NextDay() => new(DayIndex + 1);

    public bool IsEndOfCampaign => DayIndex >= TotalCampaignDays - 1;
    public bool IsTransitionEra => ToCalendarDate() >= new DateOnly(1918, 1, 1);

    public bool IsFirstDayOfMonth => ToCalendarDate().Day == 1;
    public bool IsFirstDayOfYear
    {
        get
        {
            var d = ToCalendarDate();
            return d.Month == 1 && d.Day == 1;
        }
    }

    public static SimDate Start => new(0);
    public static SimDate End => new(TotalCampaignDays - 1);

    public bool Equals(SimDate other) => DayIndex == other.DayIndex;
    public override bool Equals(object? obj) => obj is SimDate other && Equals(other);
    public override int GetHashCode() => DayIndex;
    public int CompareTo(SimDate other) => DayIndex.CompareTo(other.DayIndex);

    public override string ToString() =>
        ToCalendarDate().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
