using StoreRedistribution.Core.Data;
using StoreRedistribution.Core.Demand;
using StoreRedistribution.Core.Models;
using StoreRedistribution.Core.Planning;
using StoreRedistribution.Core.Simulation;

namespace StoreRedistribution.Core;

/// <summary>Loads a city, prepares test days and runs planners on them. Shared by the console runner and the web API.</summary>
public sealed class Experiment
{
    public string DataDir { get; }
    public IReadOnlyDictionary<int, Store> Stores { get; }
    public StoreDistances Distances { get; }
    public IReadOnlyList<DateOnly> TestDates { get; }
    public IReadOnlyList<IPlanner> Planners { get; } = [new NoTransferPlanner(), new SimpleRulePlanner(), new StochasticGreedyPlanner()];
    public int HistoryRows { get; }
    public int TestRows { get; }
    public int Pairs { get; }

    private readonly List<DayRecord> _test;
    private readonly ScenarioGenerator _scenarios;
    private readonly EvaluationDemand _evaluation;

    public Experiment(string dataDir)
        : this(dataDir,
            DataIo.ReadDays(Path.Combine(dataDir, "history.csv")),
            DataIo.ReadDays(Path.Combine(dataDir, "test.csv")),
            DataIo.ReadStores(Path.Combine(dataDir, "stores.csv")),
            DataIo.ReadDistances(Path.Combine(dataDir, "distances.csv")))
    {
    }

    /// <summary>Builds an experiment from data that has already been read (used when files are uploaded).</summary>
    public Experiment(string dataDir, List<DayRecord> history, List<DayRecord> test,
        Dictionary<int, Store> stores, Dictionary<(int, int), double> roadKm)
    {
        DataDir = dataDir;
        _test = test;
        Stores = stores;
        Distances = new StoreDistances(Stores, roadKm);
        var estimator = new LatentDemandEstimator(history);
        _scenarios = new ScenarioGenerator(history, estimator);
        _evaluation = new EvaluationDemand(_test, estimator);
        TestDates = _test.Select(r => r.Date).Distinct().Order().ToList();
        HistoryRows = history.Count;
        TestRows = _test.Count;
        Pairs = _test.Select(r => r.Key).Distinct().Count();
    }

    public PreparedDay Prepare(DateOnly date, PlanningParameters p)
    {
        var stock = new Dictionary<Key, double>();
        var deliveries = new Dictionary<Key, List<Delivery>>();
        var truth = new Dictionary<Key, double[]>();
        var scen = new Dictionary<Key, double[]>();
        foreach (var r in _test.Where(r => r.Date == date))
        {
            // deterministic seed (HashCode.Combine is randomized per process, which would make runs irreproducible)
            var seed = unchecked(r.StoreId * 73856093 ^ r.ProductId * 19349663 ^ r.Date.DayNumber * 83492791);
            var rng = new Random(seed);
            var (s, d) = StockReconstruction.Reconstruct(r, p.PlanningHour, p.EndHour, rng);
            stock[r.Key] = s;
            deliveries[r.Key] = d;
            truth[r.Key] = _evaluation.For(r);
            scen[r.Key] = _scenarios.Scenarios(r.Key, r.Date, p.PlanningHour, p.EndHour);
        }
        return new PreparedDay
        {
            Date = date,
            Stock = stock,
            Deliveries = deliveries,
            TrueDemand = truth,
            Input = new PlanningInput
            {
                Stores = Stores,
                Supply = stock.ToDictionary(kv => kv.Key, kv => kv.Value + deliveries[kv.Key].Sum(x => x.Quantity)),
                StockNow = stock,
                Scenarios = scen,
                Parameters = p,
                Distances = Distances,
            },
        };
    }

    public static DayResult Add(DayResult a, DayResult b) => new()
    {
        Demand = a.Demand + b.Demand,
        LostDemand = a.LostDemand + b.LostDemand,
        Leftover = a.Leftover + b.Leftover,
        StockoutHours = a.StockoutHours + b.StockoutHours,
        Trips = a.Trips + b.Trips,
        MovedQuantity = a.MovedQuantity + b.MovedQuantity,
        TransportCost = a.TransportCost + b.TransportCost,
        TotalCost = a.TotalCost + b.TotalCost,
    };

    /// <summary>Weekly totals and average planning time per planner.</summary>
    public Dictionary<string, (DayResult Sum, double PlanMs)> RunWeek(PlanningParameters p)
    {
        var acc = Planners.ToDictionary(pl => pl.Name, _ => (Sum: new DayResult(), PlanMs: 0.0));
        foreach (var date in TestDates)
        {
            var day = Prepare(date, p);
            foreach (var planner in Planners)
            {
                var t = System.Diagnostics.Stopwatch.StartNew();
                var plan = planner.Plan(day.Input);
                var ms = t.Elapsed.TotalMilliseconds;
                var res = DaySimulator.Run(day.Stock, day.Deliveries, day.TrueDemand, plan, Stores, p, distances: Distances);
                var (sum, planMs) = acc[planner.Name];
                acc[planner.Name] = (Add(sum, res), planMs + ms);
            }
        }
        return acc.ToDictionary(kv => kv.Key, kv => (kv.Value.Sum, kv.Value.PlanMs / TestDates.Count));
    }
}
