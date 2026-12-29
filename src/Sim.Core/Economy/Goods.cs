using GrandStrategy.Sim.Core.Math;

namespace GrandStrategy.Sim.Core.Economy;

public enum Good
{
    Grain,
    Livestock,
    Timber,
    Wool,
    Cotton,
    Silk,
    Sugar,
    Tobacco,
    Coffee,
    Tea,
    Spices,
    Furs,
    Iron,
    Silver,
    Salt
}

public static class Goods
{
    public const int Count = 15;

    private static readonly int[] BasePrices = { 8, 9, 7, 10, 12, 20, 16, 14, 16, 15, 22, 18, 14, 24, 9 };

    private static readonly string[] Names =
    {
        "Tahıl", "Hayvancılık", "Kereste", "Yün", "Pamuk", "İpek", "Şeker", "Tütün",
        "Kahve", "Çay", "Baharat", "Kürk", "Demir", "Gümüş", "Tuz"
    };

    public static Fixed64 BasePrice(Good good) => Fixed64.FromInt(BasePrices[(int)good]);
    public static string NameTr(Good good) => Names[(int)good];

    /// <summary>Savaşta talebi artan stratejik mallar.</summary>
    public static bool IsWarGood(Good good) => good is Good.Grain or Good.Iron or Good.Timber;
}
