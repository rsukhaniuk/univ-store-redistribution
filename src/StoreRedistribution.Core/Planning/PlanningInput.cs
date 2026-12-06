using StoreRedistribution.Core.Models;

namespace StoreRedistribution.Core.Planning;

/// <summary>Everything a planner may know at planning time.</summary>
public sealed class PlanningInput
{
    public required IReadOnlyDictionary<int, Store> Stores { get; init; }

    /// <summary>Stock at planning time plus deliveries still expected today, per store-product.</summary>
    public required IReadOnlyDictionary<Key, double> Supply { get; init; }

    /// <summary>Stock physically present at planning time: only this can be shipped away.</summary>
    public required IReadOnlyDictionary<Key, double> StockNow { get; init; }

    /// <summary>Demand scenarios for the rest of the day, per store-product.</summary>
    public required IReadOnlyDictionary<Key, double[]> Scenarios { get; init; }

    public required PlanningParameters Parameters { get; init; }

    /// <summary>Distances used for trip costs and for choosing neighbouring stores (straight lines if not set).</summary>
    public StoreDistances? Distances { get; init; }

    public double Km(int from, int to) => (Distances ?? new StoreDistances(Stores)).Km(from, to);
}
