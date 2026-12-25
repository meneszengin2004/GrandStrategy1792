using GrandStrategy.Sim.Core.Time;
using Xunit;

namespace GrandStrategy.Sim.Tests;

public class SimDateTests
{
    [Fact]
    public void CampaignSpan_IsExactly48139Days()
    {
        Assert.Equal(new DateOnly(1792, 1, 10), SimDate.Start.ToCalendarDate());
        Assert.Equal(new DateOnly(1923, 10, 29), SimDate.End.ToCalendarDate());
        Assert.Equal(48_139, SimDate.TotalCampaignDays);
    }
}
