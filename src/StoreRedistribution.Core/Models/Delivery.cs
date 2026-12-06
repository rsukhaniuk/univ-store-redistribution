namespace StoreRedistribution.Core.Models;

/// <summary>Stock arriving at a store during the day (e.g. a delivery from a warehouse or a supplier).</summary>
public sealed record Delivery(int Hour, double Quantity);
