namespace StoreRedistribution.Core.Models;

/// <summary>A store. X/Y are local coordinates in km; Lat/Lon are set when the store is bound to a map.</summary>
public sealed record Store(int Id, double X, double Y, double Lat = 0, double Lon = 0)
{
    public double DistanceKm(Store other) => Math.Sqrt((X - other.X) * (X - other.X) + (Y - other.Y) * (Y - other.Y));
}
