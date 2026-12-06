namespace StoreRedistribution.Core.Simulation;

/// <summary>Per-store state for every simulated hour (filled only when requested, e.g. for the UI).</summary>
public sealed class DayTrace
{
    /// <summary>store id → hour → number of products with no stock at the start of that hour.</summary>
    public Dictionary<int, int[]> OutOfStockProducts { get; } = new();

    /// <summary>store id → number of products the store carries.</summary>
    public Dictionary<int, int> ProductCount { get; } = new();

    /// <summary>store id → hour → demand lost in that hour.</summary>
    public Dictionary<int, double[]> Lost { get; } = new();

    /// <summary>store id → hour → total stock at the start of that hour.</summary>
    public Dictionary<int, double[]> Stock { get; } = new();
}
