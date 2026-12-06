namespace StoreRedistribution.Core.Models;

/// <summary>One store, one product, one day: hourly sales and hourly out-of-stock flags.</summary>
public sealed record DayRecord(
    int StoreId,
    int ProductId,
    DateOnly Date,
    int Weekday,
    double Discount,
    bool Holiday,
    double[] Sales,
    bool[] OutOfStock)
{
    public Key Key => new(StoreId, ProductId);
}
