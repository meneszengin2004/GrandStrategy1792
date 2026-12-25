using GrandStrategy.Sim.Core.Math;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.Sim.Core.Commands;

public sealed record SetTaxRateCommand(int IssuedByCountryId, Fixed64 NewTaxRate) : ICommand
{
    private static readonly Fixed64 MinTax = Fixed64.FromBasisPoints(500);  // %5
    private static readonly Fixed64 MaxTax = Fixed64.FromBasisPoints(6000); // %60

    public bool CanExecute(SimState state, out string? failureReason)
    {
        if (!state.Countries.ContainsKey(IssuedByCountryId))
        {
            failureReason = "Ülke bulunamadı.";
            return false;
        }
        if (NewTaxRate < MinTax || NewTaxRate > MaxTax)
        {
            failureReason = "Vergi oranı %5 ile %60 arasında olmalıdır.";
            return false;
        }
        failureReason = null;
        return true;
    }

    public void Execute(SimState state)
    {
        var country = state.Countries[IssuedByCountryId];
        country.TaxRate = NewTaxRate;
    }
}
