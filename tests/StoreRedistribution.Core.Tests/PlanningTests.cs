using StoreRedistribution.Core.Models;
using StoreRedistribution.Core.Planning;

namespace StoreRedistribution.Core.Tests;

public class PlanningTests
{
    [Fact]
    public void Best_quantity_moves_stock_from_surplus_to_deficit()
    {
        var p = new PlanningParameters { LeftoverCost = 0.3, ShortageCost = 1.0 };
        double[] lowDemand = [1, 1, 1, 1];
        double[] highDemand = [5, 5, 5, 5];

        var (q, gain) = StochasticGreedyPlanner.BestQuantity(lowDemand, 6, highDemand, 1, cap: 3, p);

        Assert.True(q > 0);
        Assert.True(q <= 3 + 1e-9);
        Assert.True(gain > 0);
    }

    [Fact]
    public void Best_quantity_is_zero_when_destination_already_has_enough()
    {
        var p = new PlanningParameters();
        double[] demand = [2, 2, 2, 2];

        var (q, gain) = StochasticGreedyPlanner.BestQuantity(demand, 2, demand, 10, cap: 1, p);

        Assert.Equal(0, q);
        Assert.Equal(0, gain);
    }

    [Fact]
    public void Greedy_planner_respects_the_trip_limit_and_never_ships_more_than_the_cap()
    {
        var p = new PlanningParameters { MaxTrips = 2, NeighbourCount = 5, TripFixedCost = 0.01, TripCostPerKm = 0 };
        var stores = Enumerable.Range(1, 6).ToDictionary(i => i, i => new Store(i, i, 0));
        var supply = new Dictionary<Key, double>();
        var scen = new Dictionary<Key, double[]>();
        foreach (var s in stores.Keys)
        {
            var k = new Key(s, 1);
            supply[k] = s <= 3 ? 10 : 0;          // three full stores, three empty ones
            scen[k] = [4, 5, 6];
        }
        var input = new PlanningInput { Stores = stores, Supply = supply, StockNow = supply, Scenarios = scen, Parameters = p };

        var plan = new StochasticGreedyPlanner().Plan(input);

        Assert.True(plan.Select(t => (t.FromStore, t.ToStore)).Distinct().Count() <= 2);
        Assert.All(plan, t => Assert.True(t.Quantity <= p.MaxShareOfSourceStock * 10 + 1e-9));
        Assert.All(plan, t => Assert.True(t.FromStore <= 3 && t.ToStore >= 4));
    }
}
