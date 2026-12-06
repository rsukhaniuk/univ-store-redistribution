using StoreRedistribution.Core.Demand;
using StoreRedistribution.Core.Models;

namespace StoreRedistribution.Core.Planning;

/// <summary>
/// The proposed day planner: on demand scenarios, each candidate trip is valued by the expected
/// reduction of shortage and leftover costs at both stores minus the trip cost; trips are taken greedily
/// by net gain within the trip limit, re-evaluating the stores affected after each choice.
/// </summary>
public sealed class StochasticGreedyPlanner : IPlanner
{
    public string Name => "3. План за ймовірностями";

    public IReadOnlyList<Transfer> Plan(PlanningInput input)
    {
        var p = input.Parameters;
        var supply = input.Supply.ToDictionary(kv => kv.Key, kv => kv.Value);
        var stockNow = input.StockNow.ToDictionary(kv => kv.Key, kv => kv.Value);
        var neighbours = Neighbours.Build(input, p.NeighbourCount);
        var productsAt = supply.Keys.GroupBy(k => k.StoreId).ToDictionary(g => g.Key, g => g.Select(k => k.ProductId).ToHashSet());
        var result = new List<Transfer>();
        var pairs = productsAt.Keys
            .SelectMany(src => neighbours[src].Where(productsAt.ContainsKey).Select(dst => (src, dst)))
            .ToList();
        var cache = new Dictionary<(int, int), TripValue>();

        for (var trip = 0; trip < p.MaxTrips; trip++)
        {
            TripValue? best = null;
            foreach (var pair in pairs)
            {
                if (!cache.TryGetValue(pair, out var v))
                    cache[pair] = v = Evaluate(pair.src, pair.dst, productsAt, supply, stockNow, input);
                if (v.NetGain > 0 && (best is null || v.NetGain > best.NetGain)) best = v;
            }
            if (best is null) break;

            foreach (var t in best.Transfers)
            {
                supply[new Key(t.FromStore, t.ProductId)] -= t.Quantity;
                supply[new Key(t.ToStore, t.ProductId)] += t.Quantity;
                stockNow[new Key(t.FromStore, t.ProductId)] -= t.Quantity;
                result.Add(t);
            }
            // a pair is used once a day; values involving the two stores must be recomputed
            pairs.Remove((best.From, best.To));
            foreach (var key in cache.Keys.Where(k => k.Item1 == best.From || k.Item2 == best.From
                                                     || k.Item1 == best.To || k.Item2 == best.To).ToList())
                cache.Remove(key);
        }
        return result;
    }

    private sealed record TripValue(int From, int To, double NetGain, List<Transfer> Transfers);

    private static TripValue Evaluate(int src, int dst, Dictionary<int, HashSet<int>> productsAt,
        Dictionary<Key, double> supply, Dictionary<Key, double> stockNow, PlanningInput input)
    {
        var p = input.Parameters;
        double gain = 0;
        var transfers = new List<Transfer>();
        foreach (var product in productsAt[src])
        {
            if (!productsAt[dst].Contains(product)) continue;
            var ks = new Key(src, product);
            var kd = new Key(dst, product);
            var (q, g) = BestQuantity(input.Scenarios[ks], supply[ks], input.Scenarios[kd], supply[kd],
                p.MaxShareOfSourceStock * stockNow[ks], p);
            if (q <= 0) continue;
            gain += g;
            transfers.Add(new Transfer(src, dst, product, q));
        }
        var net = gain - p.TripCost(input.Km(src, dst));
        return new TripValue(src, dst, net, transfers);
    }

    /// <summary>Quantity that maximizes the expected cost reduction of moving stock from source to destination.</summary>
    public static (double Quantity, double Gain) BestQuantity(double[] srcScen, double srcSupply,
        double[] dstScen, double dstSupply, double cap, PlanningParameters p)
    {
        if (cap < p.QuantityStep) return (0, 0);
        var baseCost = Newsvendor.ExpectedCost(srcScen, srcSupply, p) + Newsvendor.ExpectedCost(dstScen, dstSupply, p);
        double bestQ = 0, bestGain = 0;
        for (var q = p.QuantityStep; q <= cap + 1e-9; q += p.QuantityStep)
        {
            var cost = Newsvendor.ExpectedCost(srcScen, srcSupply - q, p) + Newsvendor.ExpectedCost(dstScen, dstSupply + q, p);
            var gain = baseCost - cost;
            if (gain > bestGain + 1e-12) { bestGain = gain; bestQ = q; }
        }
        return (Math.Round(bestQ, 6), bestGain);
    }
}
