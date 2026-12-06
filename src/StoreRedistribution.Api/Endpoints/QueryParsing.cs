using System.Globalization;
using StoreRedistribution.Core.Models;

namespace StoreRedistribution.Api.Endpoints;

/// <summary>Reads planning settings from the query string.</summary>
public static class QueryParsing
{
    /// <summary>Planning parameters from the query string; anything missing or invalid keeps its default.</summary>
    public static PlanningParameters Parameters(HttpRequest r)
    {
        var d = new PlanningParameters();
        double D(string key, double def, double min, double max) =>
            double.TryParse(r.Query[key], NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v)
                ? Math.Clamp(v, min, max) : def;
        return d with
        {
            MaxTrips = (int)D("maxTrips", d.MaxTrips, 0, 500),
            ShortageCost = D("shortageCost", d.ShortageCost, 0, 100),
            LeftoverCost = D("leftoverCost", d.LeftoverCost, 0, 100),
            TripFixedCost = D("tripFixedCost", d.TripFixedCost, 0, 100),
            TripCostPerKm = D("tripCostPerKm", d.TripCostPerKm, 0, 10),
            MaxShareOfSourceStock = D("maxShare", d.MaxShareOfSourceStock, 0.05, 1),
        };
    }

    /// <summary>Trips rejected by the user: "from-to" pairs separated by commas.</summary>
    public static HashSet<(int From, int To)> Excluded(string? s)
    {
        var set = new HashSet<(int, int)>();
        foreach (var part in (s ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var ft = part.Split('-');
            if (ft.Length == 2 && int.TryParse(ft[0], out var f) && int.TryParse(ft[1], out var t)) set.Add((f, t));
        }
        return set;
    }
}
