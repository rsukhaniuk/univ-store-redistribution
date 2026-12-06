using System.Diagnostics;
using System.Globalization;
using System.Text;
using StoreRedistribution.Core;
using StoreRedistribution.Core.Models;

// Usage: dotnet run -c Release --project src/StoreRedistribution.Simulator -- [dataDir] [maxTrips]
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
Console.OutputEncoding = Encoding.UTF8;

var dataDir = args.Length > 0 ? args[0] : Path.Combine(FindRepoRoot(), "data", "city16");
var baseParams = new PlanningParameters { MaxTrips = args.Length > 1 ? int.Parse(args[1]) : 20 };

var sw = Stopwatch.StartNew();
var exp = new Experiment(dataDir);
Console.WriteLine($"Loaded {exp.HistoryRows:N0} history rows, {exp.TestRows:N0} test rows, {exp.Stores.Count} stores in {sw.Elapsed.TotalSeconds:F1}s");
var planners = exp.Planners;

var results = exp.RunWeek(baseParams);
var report = new StringBuilder();
report.AppendLine($"# Результати пілоту: {Path.GetFileName(dataDir)}");
report.AppendLine();
report.AppendLine($"Магазинів: {exp.Stores.Count}; пар магазин–товар у тестовому тижні: {exp.Pairs}; днів: {exp.TestDates.Count}.");
report.AppendLine($"Параметри: ціна нестачі {baseParams.ShortageCost}, ціна залишку {baseParams.LeftoverCost}, рейс {baseParams.TripFixedCost} + {baseParams.TripCostPerKm}/км, ліміт рейсів {baseParams.MaxTrips}/день, межа перевезення {baseParams.MaxShareOfSourceStock:P0} запасу, сусідів {baseParams.NeighbourCount}, план о {baseParams.PlanningHour}:00, прибуття о {baseParams.ArrivalHour}:00.");
report.AppendLine();
report.AppendLine("| Підхід | Втрачений попит | Частка обслуженого попиту | Годин без товару | Залишок на кінець дня | Рейсів | Перевезено | Вартість рейсів | Загальні втрати | Час плану, мс/день |");
report.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
foreach (var planner in planners)
{
    var (s, ms) = results[planner.Name];
    report.AppendLine($"| {planner.Name} | {s.LostDemand:F1} | {1 - s.LostDemand / s.Demand:P2} | {s.StockoutHours} | {s.Leftover:F1} | {s.Trips} | {s.MovedQuantity:F1} | {s.TransportCost:F1} | {s.TotalCost:F1} | {ms:F0} |");
}

report.AppendLine();
report.AppendLine("## Чутливість до ліміту рейсів (загальні втрати, сума за тиждень)");
report.AppendLine();
report.AppendLine("| Ліміт рейсів | " + string.Join(" | ", planners.Select(p => p.Name)) + " |");
report.AppendLine("|---|" + string.Concat(planners.Select(_ => "---|")));
foreach (var trips in new[] { 5, 10, 20, 40 })
{
    var r = trips == baseParams.MaxTrips ? results : exp.RunWeek(baseParams with { MaxTrips = trips });
    report.AppendLine($"| {trips} | " + string.Join(" | ", planners.Select(p => r[p.Name].Sum.TotalCost.ToString("F1"))) + " |");
}
report.AppendLine();
report.AppendLine("## Чутливість до ціни залишку (ціна нестачі = 1; загальні втрати, сума за тиждень)");
report.AppendLine();
report.AppendLine("| Ціна залишку | " + string.Join(" | ", planners.Select(p => p.Name)) + " |");
report.AppendLine("|---|" + string.Concat(planners.Select(_ => "---|")));
foreach (var leftover in new[] { 0.1, 0.3, 0.6 })
{
    var r = Math.Abs(leftover - baseParams.LeftoverCost) < 1e-9 ? results : exp.RunWeek(baseParams with { LeftoverCost = leftover });
    report.AppendLine($"| {leftover} | " + string.Join(" | ", planners.Select(p => r[p.Name].Sum.TotalCost.ToString("F1"))) + " |");
}

var outDir = Path.Combine(FindRepoRoot(), "data", "reports");
Directory.CreateDirectory(outDir);
var outFile = Path.Combine(outDir, $"results_{Path.GetFileName(dataDir)}.md");
File.WriteAllText(outFile, report.ToString(), new UTF8Encoding(false));
Console.WriteLine(report);
Console.WriteLine($"Saved {outFile}; total {sw.Elapsed.TotalSeconds:F1}s");

static string FindRepoRoot()
{
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "StoreRedistribution.slnx"))) dir = dir.Parent;
    return dir?.FullName ?? Directory.GetCurrentDirectory();
}
