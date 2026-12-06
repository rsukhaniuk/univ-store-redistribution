namespace StoreRedistribution.Core.Planning;

internal static class Neighbours
{
    public static Dictionary<int, List<int>> Build(PlanningInput input, int count) =>
        input.Stores.Keys.ToDictionary(s => s, s => input.Stores.Keys.Where(o => o != s)
            .OrderBy(o => input.Km(s, o)).Take(count).ToList());
}
