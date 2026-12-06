using StoreRedistribution.Core.Models;

namespace StoreRedistribution.Core.Tests;

/// <summary>Small hand-made days for the tests.</summary>
internal static class TestData
{
    public static DayRecord Day(int store, int product, int day, double[] sales, bool[]? oos = null) =>
        new(store, product, DateOnly.FromDayNumber(739000 + day), day % 7, 1.0, false, sales, oos ?? new bool[24]);

    public static double[] Hours(params (int Hour, double Value)[] values)
    {
        var a = new double[24];
        foreach (var (h, v) in values) a[h] = v;
        return a;
    }

    public static bool[] OutFrom(int hour)
    {
        var a = new bool[24];
        for (var h = hour; h < 24; h++) a[h] = true;
        return a;
    }
}
