using System.Globalization;
using StoreRedistribution.Core.Models;

namespace StoreRedistribution.Core.Data;

/// <summary>Reads the CSV files produced by scripts/prepare_city.py (or uploaded through the web UI).</summary>
/// <remarks>Error messages are in Ukrainian because they are shown to the user when a file is uploaded.</remarks>
public static class DataIo
{
    public static List<DayRecord> ReadDays(string path)
    {
        using var reader = new StreamReader(path);
        return ReadDays(reader);
    }

    public static List<DayRecord> ReadDays(TextReader reader)
    {
        var result = new List<DayRecord>();
        var header = reader.ReadLine() ?? throw new InvalidDataException("файл порожній");
        var cols = header.Trim().TrimStart('\uFEFF').Split(',');
        int Col(string name) => Array.IndexOf(cols, name) is var i and >= 0 ? i : throw new InvalidDataException($"немає колонки «{name}»");
        int store = Col("store_id"), product = Col("product_id"), dt = Col("dt"), wd = Col("weekday"),
            disc = Col("discount"), hol = Col("holiday"), s0 = Col("s0"), o0 = Col("o0");
        for (var h = 1; h < 24; h++) { Col($"s{h}"); Col($"o{h}"); }

        var lineNo = 1;
        while (reader.ReadLine() is { } line)
        {
            lineNo++;
            if (line.Length == 0) continue;
            var f = line.Split(',');
            if (f.Length < cols.Length) throw new InvalidDataException($"рядок {lineNo}: {f.Length} значень замість {cols.Length}");
            try
            {
                var sales = new double[24];
                var oos = new bool[24];
                for (var h = 0; h < 24; h++)
                {
                    sales[h] = double.Parse(f[s0 + h], CultureInfo.InvariantCulture);
                    if (sales[h] < 0) throw new FormatException($"від'ємні продажі в колонці s{h}");
                    oos[h] = f[o0 + h] == "1";
                }
                result.Add(new DayRecord(
                    int.Parse(f[store], CultureInfo.InvariantCulture),
                    int.Parse(f[product], CultureInfo.InvariantCulture),
                    DateOnly.ParseExact(f[dt], "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    int.Parse(f[wd], CultureInfo.InvariantCulture),
                    double.Parse(f[disc], CultureInfo.InvariantCulture),
                    f[hol] == "1",
                    sales,
                    oos));
            }
            catch (FormatException e)
            {
                throw new InvalidDataException($"рядок {lineNo}: неправильне значення ({e.Message})");
            }
        }
        if (result.Count == 0) throw new InvalidDataException("у файлі немає жодного рядка з даними");
        return result;
    }

    public static Dictionary<int, Store> ReadStores(string path)
    {
        using var reader = new StreamReader(path);
        return ReadStores(reader);
    }

    /// <summary>
    /// Columns: store_id, lat, lon and optionally x_km, y_km (local coordinates in km).
    /// When x_km/y_km are absent they are computed from lat/lon around the network's centre.
    /// </summary>
    public static Dictionary<int, Store> ReadStores(TextReader reader)
    {
        var header = reader.ReadLine() ?? throw new InvalidDataException("файл порожній");
        var cols = header.Trim().TrimStart('\uFEFF').Split(',');
        int Col(string name) => Array.IndexOf(cols, name);
        int id = Col("store_id"), x = Col("x_km"), y = Col("y_km"), lat = Col("lat"), lon = Col("lon");
        if (id < 0) throw new InvalidDataException("немає колонки «store_id»");
        if (lat < 0 || lon < 0) throw new InvalidDataException("немає колонок «lat» і «lon» (координати магазинів)");
        var hasXy = x >= 0 && y >= 0;

        var rows = new List<(int Id, double X, double Y, double Lat, double Lon)>();
        var lineNo = 1;
        while (reader.ReadLine() is { } line)
        {
            lineNo++;
            if (line.Length == 0) continue;
            var f = line.Split(',');
            try
            {
                double D(int i) => double.Parse(f[i], CultureInfo.InvariantCulture);
                var r = (int.Parse(f[id], CultureInfo.InvariantCulture), hasXy ? D(x) : 0, hasXy ? D(y) : 0, D(lat), D(lon));
                if (Math.Abs(r.Item4) > 90 || Math.Abs(r.Item5) > 180) throw new FormatException("координати поза межами");
                rows.Add(r);
            }
            catch (Exception e) when (e is FormatException or IndexOutOfRangeException)
            {
                throw new InvalidDataException($"рядок {lineNo}: неправильне значення ({e.Message})");
            }
        }
        if (rows.Count == 0) throw new InvalidDataException("у файлі немає жодного магазину");
        var dup = rows.GroupBy(r => r.Id).FirstOrDefault(g => g.Count() > 1);
        if (dup is not null) throw new InvalidDataException($"магазин {dup.Key} записано двічі");

        if (!hasXy)
        {
            // equirectangular projection around the mean point: accurate enough within one city
            double lat0 = rows.Average(r => r.Lat), lon0 = rows.Average(r => r.Lon);
            const double kmPerDeg = 111.32;
            rows = rows.Select(r => (r.Id, (r.Lon - lon0) * kmPerDeg * Math.Cos(lat0 * Math.PI / 180), (r.Lat - lat0) * kmPerDeg, r.Lat, r.Lon)).ToList();
        }
        return rows.Select(r => new Store(r.Id, r.X, r.Y, r.Lat, r.Lon)).ToDictionary(s => s.Id);
    }

    /// <summary>Road distances (from, to → km) produced by scripts/city_map.py; empty if the file is absent.</summary>
    public static Dictionary<(int, int), double> ReadDistances(string path)
    {
        if (!File.Exists(path)) return new();
        using var reader = new StreamReader(path);
        return ReadDistances(reader);
    }

    public static Dictionary<(int, int), double> ReadDistances(TextReader reader)
    {
        var result = new Dictionary<(int, int), double>();
        var header = reader.ReadLine() ?? throw new InvalidDataException("файл порожній");
        var cols = header.Trim().TrimStart('\uFEFF').Split(',');
        if (cols.Length < 3 || cols[0] != "from" || cols[1] != "to")
            throw new InvalidDataException("перші колонки мають бути «from», «to», «road_km»");
        var lineNo = 1;
        while (reader.ReadLine() is { } line)
        {
            lineNo++;
            if (line.Length == 0) continue;
            var f = line.Split(',');
            try
            {
                result[(int.Parse(f[0], CultureInfo.InvariantCulture), int.Parse(f[1], CultureInfo.InvariantCulture))] =
                    double.Parse(f[2], CultureInfo.InvariantCulture);
            }
            catch (Exception e) when (e is FormatException or IndexOutOfRangeException)
            {
                throw new InvalidDataException($"рядок {lineNo}: неправильне значення ({e.Message})");
            }
        }
        return result;
    }
}
