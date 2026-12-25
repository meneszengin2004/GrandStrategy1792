namespace GrandStrategy.Sim.Core.State;

public readonly record struct CountryId(int Value) : IComparable<CountryId>
{
    public int CompareTo(CountryId other) => Value.CompareTo(other.Value);
    public override string ToString() => Value.ToString();
}
