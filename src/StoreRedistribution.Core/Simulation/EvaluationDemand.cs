using StoreRedistribution.Core.Demand;
using StoreRedistribution.Core.Models;

namespace StoreRedistribution.Core.Simulation;

/// <summary>
/// "True" demand used only to score plans. It is built from the test week itself (data the planners never see)
/// and recovers out-of-stock hours differently from the planners: by the in-stock mean of that hour during the test week.
/// </summary>
public sealed class EvaluationDemand
{
    private readonly Dictionary<Key, double[]> _testWeekProfile = new();
    private readonly LatentDemandEstimator _fallback;

    public EvaluationDemand(IEnumerable<DayRecord> testWeek, LatentDemandEstimator fallback)
    {
        _fallback = fallback;
        foreach (var g in testWeek.GroupBy(r => r.Key))
        {
            var prof = new double[24];
            for (var h = 0; h < 24; h++)
            {
                var vals = g.Where(r => !r.OutOfStock[h]).Select(r => r.Sales[h]).ToList();
                prof[h] = vals.Count > 0 ? vals.Average() : double.NaN;
            }
            _testWeekProfile[g.Key] = prof;
        }
    }

    public double[] For(DayRecord r)
    {
        var week = _testWeekProfile.GetValueOrDefault(r.Key);
        var hist = _fallback.Profile(r.Key);
        var d = new double[24];
        for (var h = 0; h < 24; h++)
        {
            if (!r.OutOfStock[h]) { d[h] = r.Sales[h]; continue; }
            var est = week is not null && !double.IsNaN(week[h]) ? week[h] : hist[h];
            d[h] = Math.Max(r.Sales[h], est);
        }
        return d;
    }
}
