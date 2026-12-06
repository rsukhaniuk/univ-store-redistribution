namespace StoreRedistribution.Core.Simulation;

/// <summary>Result of simulating one day under one plan.</summary>
public sealed record DayResult
{
    public double Demand { get; init; }
    public double LostDemand { get; init; }
    public double Leftover { get; init; }
    public int StockoutHours { get; init; }
    public int Trips { get; init; }
    public double MovedQuantity { get; init; }
    public double TransportCost { get; init; }
    public double TotalCost { get; init; }
}
