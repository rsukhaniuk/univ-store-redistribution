namespace StoreRedistribution.Core.Models;

/// <summary>Model parameters. All quantities are in the dataset's normalized units.</summary>
public sealed record PlanningParameters
{
    /// <summary>Cost of one unit of demand that could not be served.</summary>
    public double ShortageCost { get; init; } = 1.0;

    /// <summary>Cost of one unit left at the end of the day (write-off risk for perishables).</summary>
    public double LeftoverCost { get; init; } = 0.3;

    /// <summary>Fixed cost of one trip between two stores.</summary>
    public double TripFixedCost { get; init; } = 0.8;

    /// <summary>Additional trip cost per kilometre.</summary>
    public double TripCostPerKm { get; init; } = 0.05;

    /// <summary>Maximum number of trips per day in the city.</summary>
    public int MaxTrips { get; init; } = 20;

    /// <summary>One transfer may take at most this share of the source store's stock.</summary>
    public double MaxShareOfSourceStock { get; init; } = 0.5;

    /// <summary>Only the nearest stores are considered as partners for a trip.</summary>
    public int NeighbourCount { get; init; } = 10;

    /// <summary>Quantity step used when searching for the transfer size.</summary>
    public double QuantityStep { get; init; } = 0.1;

    /// <summary>Hour when the plan is made (stock is taken from the source at this hour).</summary>
    public int PlanningHour { get; init; } = 6;

    /// <summary>Hour when transferred stock becomes available at the destination.</summary>
    public int ArrivalHour { get; init; } = 10;

    /// <summary>End of the simulated day (exclusive).</summary>
    public int EndHour { get; init; } = 24;

    public double TripCost(double km) => TripFixedCost + TripCostPerKm * km;
}
