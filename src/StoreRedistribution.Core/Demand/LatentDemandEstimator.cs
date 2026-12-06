using StoreRedistribution.Core.Models;

namespace StoreRedistribution.Core.Demand;

/// <summary>
/// Recovers latent (censored) demand: in hours when the product was out of stock, observed sales
/// understate demand, so they are replaced by the typical in-stock sales of that store-product at that hour.
/// </summary>
public sealed class LatentDemandEstimator
{
    private readonly Dictionary<Key, double[]> _profiles = new();
    private readonly Dictionary<int, double[]> _productProfiles = new();

    public LatentDemandEstimator(IEnumerable<DayRecord> history)
    {
        var sums = new Dictionary<Key, (double[] Sum, int[] Count)>();
        var productSums = new Dictionary<int, (double[] Sum, int[] Count)>();
        foreach (var r in history)
        {
            if (!sums.TryGetValue(r.Key, out var acc))
                sums[r.Key] = acc = (new double[24], new int[24]);
            if (!productSums.TryGetValue(r.ProductId, out var pacc))
                productSums[r.ProductId] = pacc = (new double[24], new int[24]);
            for (var h = 0; h < 24; h++)
            {
                if (r.OutOfStock[h]) continue;
                acc.Sum[h] += r.Sales[h];
                acc.Count[h]++;
                pacc.Sum[h] += r.Sales[h];
                pacc.Count[h]++;
            }
        }

        foreach (var (pid, acc) in productSums)
            _productProfiles[pid] = Enumerable.Range(0, 24).Select(h => acc.Count[h] > 0 ? acc.Sum[h] / acc.Count[h] : 0).ToArray();

        foreach (var (key, acc) in sums)
        {
            var fallback = _productProfiles[key.ProductId];
            _profiles[key] = Enumerable.Range(0, 24)
                .Select(h => acc.Count[h] > 0 ? acc.Sum[h] / acc.Count[h] : fallback[h])
                .ToArray();
        }
    }

    /// <summary>Typical in-stock hourly sales of the store-product (falls back to the product average).</summary>
    public double[] Profile(Key key) =>
        _profiles.TryGetValue(key, out var p) ? p
        : _productProfiles.TryGetValue(key.ProductId, out var pp) ? pp
        : new double[24];

    /// <summary>Hourly demand of a day: observed sales when in stock, the profile when out of stock.</summary>
    public double[] Recover(DayRecord r)
    {
        var profile = Profile(r.Key);
        var d = new double[24];
        for (var h = 0; h < 24; h++)
            d[h] = r.OutOfStock[h] ? Math.Max(r.Sales[h], profile[h]) : r.Sales[h];
        return d;
    }
}
