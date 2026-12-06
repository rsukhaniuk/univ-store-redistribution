using StoreRedistribution.Core.Models;
using StoreRedistribution.Core.Simulation;
using static StoreRedistribution.Core.Tests.TestData;

namespace StoreRedistribution.Core.Tests;

public class SimulationTests
{
    [Fact]
    public void Stock_is_reconstructed_from_sales_until_the_first_stockout_and_a_restock_is_a_delivery()
    {
        var sales = Hours((6, 1), (7, 1), (8, 1), (15, 2), (16, 2));
        var oos = new bool[24];
        for (var h = 9; h < 15; h++) oos[h] = true;   // sold out 9:00-14:59, restocked at 15:00
        for (var h = 17; h < 24; h++) oos[h] = true;  // sold out again at 17:00
        var r = Day(1, 1, 0, sales, oos);

        var (stock, deliveries) = StockReconstruction.Reconstruct(r, 6, 24, new Random(1));

        Assert.Equal(3.0, stock, 6);
        var d = Assert.Single(deliveries);
        Assert.Equal(15, d.Hour);
        Assert.Equal(4.0, d.Quantity, 6);
    }

    [Fact]
    public void Simulator_conserves_stock_and_cannot_ship_more_than_available()
    {
        var p = new PlanningParameters { PlanningHour = 6, ArrivalHour = 10, EndHour = 24 };
        var stores = new Dictionary<int, Store> { [1] = new(1, 0, 0), [2] = new(2, 1, 0) };
        var a = new Key(1, 1);
        var b = new Key(2, 1);
        var stock = new Dictionary<Key, double> { [a] = 5, [b] = 0 };
        var deliveries = new Dictionary<Key, List<Delivery>> { [a] = [], [b] = [] };
        var demand = new Dictionary<Key, double[]> { [a] = Hours((12, 1)), [b] = Hours((12, 3)) };
        Transfer[] plan = [new(1, 2, 1, 100)]; // asks for far more than store 1 has

        var res = DaySimulator.Run(stock, deliveries, demand, plan, stores, p);

        Assert.Equal(4.0, res.Demand, 6);
        Assert.Equal(1, res.Trips);
        Assert.Equal(1.0, res.LostDemand, 6);                     // store 1 shipped everything and missed its own demand
        Assert.Equal(5 - (4 - res.LostDemand), res.Leftover, 6);  // stock in = sold + leftover
    }
}
