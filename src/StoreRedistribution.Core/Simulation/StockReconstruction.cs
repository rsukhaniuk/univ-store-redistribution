using StoreRedistribution.Core.Models;

namespace StoreRedistribution.Core.Simulation;

/// <summary>
/// Reconstructs the stock situation of a real day from the data: stock at the planning hour equals what
/// was sold until the first out-of-stock hour; a return to "in stock" later in the day is treated as a
/// delivery of what was sold afterwards. If the day ends in stock, the unknown leftover is modelled as a
/// random share of the day's sales (seeded, so every planner sees the same situation).
/// </summary>
public static class StockReconstruction
{
    public static (double Stock, List<Delivery> Deliveries) Reconstruct(DayRecord r, int fromHour, int endHour, Random rng,
        double minLeftoverShare = 0.1, double maxLeftoverShare = 0.8)
    {
        var deliveries = new List<Delivery>();
        double stock = 0;
        var h = fromHour;
        var first = true;
        while (h < endHour)
        {
            // skip out-of-stock hours
            while (h < endHour && r.OutOfStock[h]) h++;
            if (h >= endHour) break;
            var start = h;
            double sold = 0;
            while (h < endHour && !r.OutOfStock[h]) { sold += r.Sales[h]; h++; }
            var endsInStock = h >= endHour;
            var qty = sold + (endsInStock ? sold * (minLeftoverShare + rng.NextDouble() * (maxLeftoverShare - minLeftoverShare)) : 0);
            if (first && start == fromHour) stock = qty;
            else deliveries.Add(new Delivery(start, qty));
            first = false;
        }
        return (stock, deliveries);
    }
}
