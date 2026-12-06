using StoreRedistribution.Api.Services;

namespace StoreRedistribution.Api.Endpoints;

/// <summary>A planned day and the weekly comparison of planners.</summary>
public static class PlanEndpoints
{
    public static IEndpointRouteBuilder MapPlanEndpoints(this IEndpointRouteBuilder app)
    {
        // exclude = trips rejected by the user, as "from-to" pairs separated by commas
        app.MapGet("/api/day", (ExperimentStore store, HttpRequest req, string? city, DateOnly? date, int? planner, string? exclude) =>
        {
            var exp = store.Get(city);
            var p = QueryParsing.Parameters(req);
            var d = date ?? exp.TestDates[0];
            if (!exp.TestDates.Contains(d)) return Results.NotFound($"no data for {d}");
            var plannerIndex = Math.Clamp(planner ?? 3, 1, exp.Planners.Count) - 1;
            return Results.Ok(store.Day(exp, d, plannerIndex, p, QueryParsing.Excluded(exclude)));
        });

        app.MapGet("/api/compare", (ExperimentStore store, HttpRequest req, string? city) =>
            store.Compare(store.Get(city), QueryParsing.Parameters(req)));

        return app;
    }
}
