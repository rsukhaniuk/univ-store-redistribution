using StoreRedistribution.Core.Models;

namespace StoreRedistribution.Core.Planning;

/// <summary>
/// Baseline 2: a rule of thumb on point forecasts. For each product, stock above the mean forecast is
/// moved to stores where stock is below it, largest surplus to largest deficit, among nearby stores.
/// Trips are chosen by moved volume; costs and uncertainty are ignored.
/// </summary>
public sealed class SimpleRulePlanner : IPlanner
{
    public string Name => "2. Просте правило";

    public IReadOnlyList<Transfer> Plan(PlanningInput input)
    {
        var p = input.Parameters;
        var neighbours = Neighbours.Build(input, p.NeighbourCount);
        var byPair = new Dictionary<(int, int), List<Transfer>>();

        foreach (var product in input.Supply.Keys.GroupBy(k => k.ProductId))
        {
            var balance = product.ToDictionary(k => k.StoreId,
                k => input.Supply[k] - input.Scenarios[k].Average());
            foreach (var dst in balance.Where(b => b.Value < 0).OrderBy(b => b.Value).Select(b => b.Key).ToList())
            {
                var src = neighbours[dst].Where(s => balance.TryGetValue(s, out var v) && v > 0)
                    .OrderByDescending(s => balance[s]).FirstOrDefault(-1);
                if (src < 0) continue;
                var cap = p.MaxShareOfSourceStock * input.StockNow[new Key(src, product.Key)];
                var q = Round(Math.Min(Math.Min(balance[src], -balance[dst]), cap), p.QuantityStep);
                if (q <= 0) continue;
                balance[src] -= q;
                balance[dst] += q;
                if (!byPair.TryGetValue((src, dst), out var list)) byPair[(src, dst)] = list = new();
                list.Add(new Transfer(src, dst, product.Key, q));
            }
        }

        return byPair.OrderByDescending(kv => kv.Value.Sum(t => t.Quantity))
            .Take(p.MaxTrips)
            .SelectMany(kv => kv.Value)
            .ToList();
    }

    private static double Round(double q, double step) => Math.Floor(q / step + 1e-9) * step;
}
