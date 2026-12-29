using GrandStrategy.Sim.Core.Math;

namespace GrandStrategy.Sim.Core.Economy;

/// <summary>Tek bir dünya pazarı: her mal için fiyat ve başlangıç talep katsayısı.</summary>
public sealed class MarketState
{
    public Fixed64[] Prices { get; } = new Fixed64[Goods.Count];

    /// <summary>Senaryo başında kişi başı talep (birim / 1 milyar kişi); ilk hesapta doldurulur.</summary>
    public long[] DemandPerBillion { get; } = new long[Goods.Count];

    public bool Calibrated { get; set; }

    public MarketState()
    {
        for (int i = 0; i < Goods.Count; i++)
            Prices[i] = Goods.BasePrice((Good)i);
    }
}
