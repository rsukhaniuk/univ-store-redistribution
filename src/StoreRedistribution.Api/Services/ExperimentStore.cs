using System.Collections.Concurrent;
using StoreRedistribution.Core;
using StoreRedistribution.Core.Models;

namespace StoreRedistribution.Api.Services;

/// <summary>Loads networks lazily, caches computed days and weekly comparisons, accepts uploaded networks.</summary>
public sealed partial class ExperimentStore(IConfiguration config)
{
    private static readonly string[] RequiredFiles = ["stores.csv", "history.csv", "test.csv"];
    private const string DistancesFile = "distances.csv";

    private readonly ConcurrentDictionary<string, Experiment> _experiments = new();
    private readonly ConcurrentDictionary<string, object> _cache = new();
    private readonly Lock _uploadLock = new();

    private string DataRoot => config["DataRoot"] ?? FindDataRoot();

    /// <summary>Networks uploaded by the user. The system starts empty: the prepared cities in data/city* are only sample files to upload.</summary>
    private string UploadRoot => Directory.CreateDirectory(Path.Combine(DataRoot, "uploads")).FullName;

    public IEnumerable<string> Cities() =>
        Directory.GetDirectories(UploadRoot)
            .Where(d => !Path.GetFileName(d).StartsWith('.') && RequiredFiles.All(f => File.Exists(Path.Combine(d, f))))
            .OrderBy(Directory.GetCreationTimeUtc)
            .Select(d => Path.GetFileName(d));

    public Experiment Get(string? city)
    {
        var name = city ?? Cities().FirstOrDefault() ?? throw new BadHttpRequestException("no network uploaded yet");
        if (!Cities().Contains(name)) throw new BadHttpRequestException($"unknown network {name}");
        return _experiments.GetOrAdd(name, n => new Experiment(Path.Combine(UploadRoot, n)));
    }

    public object Compare(Experiment exp, PlanningParameters p) =>
        _cache.GetOrAdd($"cmp|{exp.DataDir}|{p}", _ =>
        {
            var week = exp.RunWeek(p);
            return exp.Planners.Select((pl, i) => new
            {
                id = i + 1,
                name = pl.Name,
                result = week[pl.Name].Sum,
                servedShare = 1 - week[pl.Name].Sum.LostDemand / week[pl.Name].Sum.Demand,
                planMs = week[pl.Name].PlanMs,
            }).ToList();
        });

    public object Day(Experiment exp, DateOnly date, int plannerIndex, PlanningParameters p, HashSet<(int From, int To)> excluded)
    {
        var ex = string.Join(",", excluded.OrderBy(x => x).Select(x => $"{x.From}-{x.To}"));
        return _cache.GetOrAdd($"day|{exp.DataDir}|{date}|{plannerIndex}|{p}|{ex}", _ => DayReport.Build(exp, date, plannerIndex, p, excluded));
    }

    /// <summary>Deletes an uploaded network.</summary>
    public bool Delete(string name)
    {
        if (!Cities().Contains(name)) return false;
        _experiments.TryRemove(name, out _);
        var dir = Path.Combine(UploadRoot, name);
        foreach (var k in _cache.Keys.Where(k => k.Contains($"|{dir}|"))) _cache.TryRemove(k, out _);
        Directory.Delete(dir, true);
        return true;
    }

    private static string FindDataRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "StoreRedistribution.slnx"))) dir = dir.Parent;
        return Path.Combine(dir?.FullName ?? Directory.GetCurrentDirectory(), "data");
    }
}
