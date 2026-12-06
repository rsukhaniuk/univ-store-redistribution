using StoreRedistribution.Core;
using StoreRedistribution.Core.Demand;
using StoreRedistribution.Core.Models;
using StoreRedistribution.Core.Simulation;

namespace StoreRedistribution.Api.Services;

/// <summary>Everything the UI shows for one day: the proposed trips with shortage risks and the day simulated without and with the plan.</summary>
public static class DayReport
{
    public static object Build(Experiment exp, DateOnly date, int plannerIndex, PlanningParameters p, HashSet<(int From, int To)> excluded)
    {
        var day = exp.Prepare(date, p);
        var planner = exp.Planners[plannerIndex];
        var plan = planner.Plan(day.Input);
        // the user may reject some trips of the proposed plan; the day is simulated with the approved ones only
        var approved = plan.Where(t => !excluded.Contains((t.FromStore, t.ToStore))).ToList();

        var baseTrace = new DayTrace();
        var planTrace = new DayTrace();
        var baseResult = DaySimulator.Run(day.Stock, day.Deliveries, day.TrueDemand, [], exp.Stores, p, baseTrace, exp.Distances);
        var planResult = DaySimulator.Run(day.Stock, day.Deliveries, day.TrueDemand, approved, exp.Stores, p, planTrace, exp.Distances);

        // shortage risk before and after the whole proposed plan, for every store-product the plan touches
        var supplyAfter = day.Input.Supply.ToDictionary(kv => kv.Key, kv => kv.Value);
        foreach (var t in plan)
        {
            supplyAfter[new Key(t.FromStore, t.ProductId)] -= t.Quantity;
            supplyAfter[new Key(t.ToStore, t.ProductId)] += t.Quantity;
        }
        double Risk(Key k, IReadOnlyDictionary<Key, double> s) => Newsvendor.ShortageProbability(day.Input.Scenarios[k], s[k]);

        var trips = plan.GroupBy(t => (t.FromStore, t.ToStore)).Select(g =>
        {
            var km = exp.Distances.Km(g.Key.FromStore, g.Key.ToStore);
            return new
            {
                from = g.Key.FromStore,
                to = g.Key.ToStore,
                approved = !excluded.Contains(g.Key),
                km = Math.Round(km, 2),
                cost = Math.Round(p.TripCost(km), 3),
                quantity = Math.Round(g.Sum(t => t.Quantity), 3),
                transfers = g.Select(t =>
                {
                    var ks = new Key(t.FromStore, t.ProductId);
                    var kd = new Key(t.ToStore, t.ProductId);
                    return new
                    {
                        productId = t.ProductId,
                        quantity = Math.Round(t.Quantity, 3),
                        destinationRiskBefore = Risk(kd, day.Input.Supply),
                        destinationRiskAfter = Risk(kd, supplyAfter),
                        sourceRiskBefore = Risk(ks, day.Input.Supply),
                        sourceRiskAfter = Risk(ks, supplyAfter),
                        destinationExpectedDemand = Math.Round(day.Input.Scenarios[kd].Average(), 3),
                        destinationSupply = Math.Round(day.Input.Supply[kd], 3),
                        sourceExpectedDemand = Math.Round(day.Input.Scenarios[ks].Average(), 3),
                        sourceSupply = Math.Round(day.Input.Supply[ks], 3),
                    };
                }).OrderByDescending(x => x.destinationRiskBefore - x.destinationRiskAfter).ToList(),
            };
        }).OrderByDescending(t => t.quantity).ToList();

        var hours = Enumerable.Range(p.PlanningHour, p.EndHour - p.PlanningHour).ToArray();
        var stores = exp.Stores.Keys.Where(baseTrace.ProductCount.ContainsKey).Order().Select(id => new
        {
            id,
            products = baseTrace.ProductCount[id],
            outOfStockBase = hours.Select(h => baseTrace.OutOfStockProducts[id][h]),
            outOfStockPlan = hours.Select(h => planTrace.OutOfStockProducts[id][h]),
            lostBase = hours.Select(h => Math.Round(baseTrace.Lost[id][h], 3)),
            lostPlan = hours.Select(h => Math.Round(planTrace.Lost[id][h], 3)),
        }).ToList();

        return new
        {
            date,
            planner = new { id = plannerIndex + 1, name = planner.Name },
            arrivalHour = p.ArrivalHour,
            hours,
            baseline = baseResult,
            result = planResult,
            trips,
            stores,
        };
    }
}
