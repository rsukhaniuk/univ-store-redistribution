using StoreRedistribution.Core.Demand;
using static StoreRedistribution.Core.Tests.TestData;

namespace StoreRedistribution.Core.Tests;

public class DemandTests
{
    [Fact]
    public void Latent_demand_replaces_out_of_stock_hours_with_the_in_stock_profile()
    {
        var history = new[]
        {
            Day(1, 7, 0, Hours((12, 2.0), (13, 4.0))),
            Day(1, 7, 1, Hours((12, 2.0), (13, 4.0))),
        };
        var estimator = new LatentDemandEstimator(history);

        var soldOut = Day(1, 7, 2, Hours((12, 2.0)), OutFrom(13));
        var demand = estimator.Recover(soldOut);

        Assert.Equal(2.0, demand[12], 6);
        Assert.Equal(4.0, demand[13], 6); // zero sales while out of stock are not read as zero demand
    }

    [Fact]
    public void Newsvendor_expectations_match_hand_calculation()
    {
        double[] scenarios = [1, 2, 3, 4];

        Assert.Equal((0 + 0 + 0.5 + 1.5) / 4, Newsvendor.ExpectedShortage(scenarios, 2.5), 6);
        Assert.Equal((1.5 + 0.5 + 0 + 0) / 4, Newsvendor.ExpectedLeftover(scenarios, 2.5), 6);
        Assert.Equal(0.5, Newsvendor.ShortageProbability(scenarios, 2.5), 6);
    }
}
