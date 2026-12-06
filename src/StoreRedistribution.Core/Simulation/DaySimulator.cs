using StoreRedistribution.Core.Models;

namespace StoreRedistribution.Core.Simulation;

/// <summary>Plays a day hour by hour: demand is served from stock, transfers leave at planning time and arrive later.</summary>
public static class DaySimulator
{
    public static DayResult Run(
        IReadOnlyDictionary<Key, double> stockAtPlanning,
        IReadOnlyDictionary<Key, List<Delivery>> deliveries,
        IReadOnlyDictionary<Key, double[]> trueDemand,
        IReadOnlyList<Transfer> transfers,
        IReadOnlyDictionary<int, Store> stores,
        PlanningParameters p,
        DayTrace? trace = null,
        StoreDistances? distances = null)
    {
        distances ??= new StoreDistances(stores);
        if (trace is not null)
            foreach (var g in trueDemand.Keys.GroupBy(k => k.StoreId))
            {
                trace.ProductCount[g.Key] = g.Count();
                trace.OutOfStockProducts[g.Key] = new int[24];
                trace.Lost[g.Key] = new double[24];
                trace.Stock[g.Key] = new double[24];
            }
        var stock = stockAtPlanning.ToDictionary(kv => kv.Key, kv => kv.Value);
        var incoming = new Dictionary<Key, double>();
        foreach (var t in transfers)
        {
            var from = new Key(t.FromStore, t.ProductId);
            var to = new Key(t.ToStore, t.ProductId);
            var q = Math.Min(t.Quantity, stock.GetValueOrDefault(from)); // cannot ship what is not there
            stock[from] = stock.GetValueOrDefault(from) - q;
            incoming[to] = incoming.GetValueOrDefault(to) + q;
        }

        double demandTotal = 0, lost = 0;
        var stockoutHours = 0;
        for (var h = p.PlanningHour; h < p.EndHour; h++)
        {
            if (h == p.ArrivalHour)
                foreach (var (k, q) in incoming) stock[k] = stock.GetValueOrDefault(k) + q;
            foreach (var (k, list) in deliveries)
                foreach (var d in list)
                    if (d.Hour == h) stock[k] = stock.GetValueOrDefault(k) + d.Quantity;

            foreach (var (k, demand) in trueDemand)
            {
                var have = stock.GetValueOrDefault(k);
                var want = demand[h];
                demandTotal += want;
                if (trace is not null) trace.Stock[k.StoreId][h] += have;
                if (have <= 1e-9)
                {
                    stockoutHours++;
                    lost += want;
                    if (trace is not null) { trace.OutOfStockProducts[k.StoreId][h]++; trace.Lost[k.StoreId][h] += want; }
                    continue;
                }
                var sold = Math.Min(have, want);
                lost += want - sold;
                if (trace is not null) trace.Lost[k.StoreId][h] += want - sold;
                stock[k] = have - sold;
            }
        }

        var leftover = stock.Values.Sum();
        var trips = transfers.Select(t => (t.FromStore, t.ToStore)).Distinct().ToList();
        var transport = trips.Sum(t => p.TripCost(distances.Km(t.FromStore, t.ToStore)));
        return new DayResult
        {
            Demand = demandTotal,
            LostDemand = lost,
            Leftover = leftover,
            StockoutHours = stockoutHours,
            Trips = trips.Count,
            MovedQuantity = transfers.Sum(t => t.Quantity),
            TransportCost = transport,
            TotalCost = p.ShortageCost * lost + p.LeftoverCost * leftover + transport,
        };
    }
}
