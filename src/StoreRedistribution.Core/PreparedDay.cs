using StoreRedistribution.Core.Models;
using StoreRedistribution.Core.Planning;

namespace StoreRedistribution.Core;

/// <summary>Everything prepared for one test day: reconstructed stock, deliveries, scoring demand and planner input.</summary>
public sealed class PreparedDay
{
    public required DateOnly Date { get; init; }
    public required Dictionary<Key, double> Stock { get; init; }
    public required Dictionary<Key, List<Delivery>> Deliveries { get; init; }
    public required Dictionary<Key, double[]> TrueDemand { get; init; }
    public required PlanningInput Input { get; init; }
}
