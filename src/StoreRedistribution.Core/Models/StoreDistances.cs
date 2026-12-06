namespace StoreRedistribution.Core.Models;

/// <summary>Distances between stores: road distances when available, straight lines otherwise.</summary>
public sealed class StoreDistances(IReadOnlyDictionary<int, Store> stores, IReadOnlyDictionary<(int, int), double>? roadKm = null)
{
    public bool IsRoad => roadKm is { Count: > 0 };

    public double Km(int from, int to) =>
        roadKm is not null && roadKm.TryGetValue((from, to), out var km) ? km : stores[from].DistanceKm(stores[to]);
}
