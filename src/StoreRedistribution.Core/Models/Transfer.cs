namespace StoreRedistribution.Core.Models;

/// <summary>A planned movement of one product between two stores.</summary>
public sealed record Transfer(int FromStore, int ToStore, int ProductId, double Quantity);
