using System.Text.RegularExpressions;
using StoreRedistribution.Core;
using StoreRedistribution.Core.Data;
using StoreRedistribution.Core.Models;

namespace StoreRedistribution.Api.Services;

public sealed partial class ExperimentStore
{
    /// <summary>Checks uploaded files, and if they are valid saves them as a new network. Returns a summary or a list of errors.</summary>
    public IResult Upload(string rawName, IFormFileCollection files)
    {
        var errors = new List<string>();
        var name = Regex.Replace(rawName.Trim(), @"\s+", "-");
        if (name.Length is 0 or > 40 || !UploadName().IsMatch(name))
            errors.Add("Назва мережі: від 1 до 40 символів, лише літери, цифри, пробіл, «-» і «_».");

        var byName = files.GroupBy(f => Path.GetFileName(f.FileName).ToLowerInvariant()).ToDictionary(g => g.Key, g => g.First());
        foreach (var f in RequiredFiles.Where(f => !byName.ContainsKey(f)))
            errors.Add($"Не вибрано файл {f}.");
        var unknown = byName.Keys.Where(k => !RequiredFiles.Contains(k) && k != DistancesFile).ToList();
        if (unknown.Count > 0)
            errors.Add($"Невідомі файли: {string.Join(", ", unknown)}. Очікуються stores.csv, history.csv, test.csv і за бажання distances.csv.");
        if (errors.Count > 0) return Results.BadRequest(new { errors });

        T Read<T>(string file, Func<TextReader, T> read)
        {
            try
            {
                using var reader = new StreamReader(byName[file].OpenReadStream());
                return read(reader);
            }
            catch (InvalidDataException e) { errors.Add($"{file}: {e.Message}."); return default!; }
        }
        var stores = Read("stores.csv", DataIo.ReadStores);
        var history = Read("history.csv", DataIo.ReadDays);
        var test = Read("test.csv", DataIo.ReadDays);
        var roads = byName.ContainsKey(DistancesFile) ? Read(DistancesFile, DataIo.ReadDistances) : new();
        if (errors.Count > 0) return Results.BadRequest(new { errors });

        // consistency between files
        var warnings = new List<string>();
        var missingStores = history.Concat(test).Select(r => r.StoreId).Distinct().Where(id => !stores.ContainsKey(id)).Order().ToList();
        if (missingStores.Count > 0)
            errors.Add($"У продажах є магазини, яких немає в stores.csv: {Short(missingStores)}.");
        var historyProducts = history.Select(r => r.ProductId).ToHashSet();
        var newProducts = test.Select(r => r.ProductId).Distinct().Where(id => !historyProducts.Contains(id)).Order().ToList();
        if (newProducts.Count > 0)
            errors.Add($"Товари з test.csv, яких немає в історії продажів: {Short(newProducts)}.");
        var lastHistory = history.Max(r => r.Date);
        var firstTest = test.Min(r => r.Date);
        if (firstTest <= lastHistory)
            errors.Add($"Дні для планування (test.csv, з {firstTest:dd.MM.yyyy}) мають іти після історії продажів (до {lastHistory:dd.MM.yyyy}).");
        var badRoads = roads.Keys.Where(k => !stores.ContainsKey(k.Item1) || !stores.ContainsKey(k.Item2)).ToList();
        if (badRoads.Count > 0)
            errors.Add($"distances.csv: {badRoads.Count} пар магазинів, яких немає в stores.csv.");
        if (errors.Count > 0) return Results.BadRequest(new { errors });

        var historyDays = history.Select(r => r.Date).Distinct().Count();
        if (historyDays < 28)
            warnings.Add($"Історія продажів лише {historyDays} днів; для сценаріїв попиту бажано щонайменше 28.");
        if (roads.Count == 0)
            warnings.Add("Файл distances.csv не додано: відстані між магазинами рахуватимуться по прямій.");
        if (stores.Count < 2)
            warnings.Add("У мережі лише один магазин, перевозити нема куди.");

        Experiment exp;
        lock (_uploadLock)
        {
            var dir = Path.Combine(UploadRoot, name);
            if (Directory.Exists(dir)) return Results.BadRequest(new { errors = new[] { $"Мережа «{name}» уже існує. Виберіть іншу назву або видаліть її." } });

            // build the experiment and plan the first day once, so that a broken network is never saved
            exp = new Experiment(dir, history, test, stores, roads);
            try
            {
                var p = new PlanningParameters();
                var day = exp.Prepare(exp.TestDates[0], p);
                exp.Planners[^1].Plan(day.Input);
            }
            catch (Exception e)
            {
                return Results.BadRequest(new { errors = new[] { $"Дані прочитано, але план побудувати не вдалося: {e.Message}" } });
            }

            var tmp = Path.Combine(UploadRoot, $".upload-{Guid.NewGuid():N}");
            Directory.CreateDirectory(tmp);
            try
            {
                foreach (var (fileName, file) in byName)
                {
                    using var dst = File.Create(Path.Combine(tmp, fileName));
                    file.CopyTo(dst);
                }
                Directory.Move(tmp, dir);
            }
            catch
            {
                Directory.Delete(tmp, true);
                throw;
            }
            _experiments[name] = exp;
        }

        return Results.Ok(new
        {
            name,
            stores = stores.Count,
            products = historyProducts.Count,
            pairs = exp.Pairs,
            historyDays,
            historyFrom = history.Min(r => r.Date),
            historyTo = lastHistory,
            planDays = test.Select(r => r.Date).Distinct().Order().ToList(),
            roadDistances = roads.Count > 0,
            warnings,
        });

        static string Short(List<int> ids) => string.Join(", ", ids.Take(10)) + (ids.Count > 10 ? $" і ще {ids.Count - 10}" : "");
    }

    [GeneratedRegex(@"^[\p{L}\p{N}_-]+$")]
    private static partial Regex UploadName();
}
