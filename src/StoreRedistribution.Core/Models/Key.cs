namespace StoreRedistribution.Core.Models;

/// <summary>Store-product pair.</summary>
public readonly record struct Key(int StoreId, int ProductId);
