using StoreRedistribution.Core.Models;

namespace StoreRedistribution.Core.Demand;

/// <summary>Expected shortage, leftover and cost of holding a given supply against a set of demand scenarios.</summary>
public static class Newsvendor
{
    public static double ExpectedShortage(double[] scenarios, double supply)
    {
        double s = 0;
        foreach (var d in scenarios) if (d > supply) s += d - supply;
        return s / scenarios.Length;
    }

    public static double ExpectedLeftover(double[] scenarios, double supply)
    {
        double s = 0;
        foreach (var d in scenarios) if (supply > d) s += supply - d;
        return s / scenarios.Length;
    }

    public static double ShortageProbability(double[] scenarios, double supply) =>
        scenarios.Count(d => d > supply) / (double)scenarios.Length;

    public static double ExpectedCost(double[] scenarios, double supply, PlanningParameters p) =>
        p.ShortageCost * ExpectedShortage(scenarios, supply) + p.LeftoverCost * ExpectedLeftover(scenarios, supply);
}
