using StoreRedistribution.Core.Models;

namespace StoreRedistribution.Core.Demand;

/// <summary>
/// Demand scenarios for a planning day: recovered demand of the most recent history days,
/// summed over the part of the day that is still ahead.
/// </summary>
public sealed class ScenarioGenerator
{
    private readonly Dictionary<Key, List<(DateOnly Date, double[] Demand)>> _byKey = new();
    private readonly LatentDemandEstimator _estimator;

    public ScenarioGenerator(IEnumerable<DayRecord> history, LatentDemandEstimator estimator)
    {
        _estimator = estimator;
        foreach (var r in history)
        {
            if (!_byKey.TryGetValue(r.Key, out var list))
                _byKey[r.Key] = list = new();
            list.Add((r.Date, estimator.Recover(r)));
        }
        foreach (var list in _byKey.Values)
            list.Sort((a, b) => a.Date.CompareTo(b.Date));
    }

    public int HistoryDays { get; init; } = 28;

    /// <summary>Total demand from <paramref name="fromHour"/> to <paramref name="toHour"/> in each scenario (sorted ascending).</summary>
    public double[] Scenarios(Key key, DateOnly before, int fromHour, int toHour)
    {
        if (!_byKey.TryGetValue(key, out var list) || list.Count == 0)
        {
            var p = _estimator.Profile(key);
            return [Sum(p, fromHour, toHour)];
        }
        var result = list.Where(x => x.Date < before)
            .TakeLast(HistoryDays)
            .Select(x => Sum(x.Demand, fromHour, toHour))
            .ToArray();
        if (result.Length == 0)
            result = [Sum(_estimator.Profile(key), fromHour, toHour)];
        Array.Sort(result);
        return result;
    }

    private static double Sum(double[] a, int from, int to)
    {
        double s = 0;
        for (var h = from; h < to; h++) s += a[h];
        return s;
    }
}
