using StoreRedistribution.Api.Services;
using StoreRedistribution.Core.Models;

namespace StoreRedistribution.Api.Endpoints;

/// <summary>Networks: list, description, upload and deletion.</summary>
public static class NetworkEndpoints
{
    public static IEndpointRouteBuilder MapNetworkEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/cities", (ExperimentStore store) => store.Cities());

        app.MapGet("/api/meta", (ExperimentStore store, string? city) =>
        {
            var exp = store.Get(city);
            var p = new PlanningParameters();
            return new
            {
                city = Path.GetFileName(exp.DataDir),
                stores = exp.Stores.Values.OrderBy(s => s.Id).Select(s => new { s.Id, s.X, s.Y, s.Lat, s.Lon }),
                roadDistances = exp.Distances.IsRoad,
                dates = exp.TestDates,
                planners = exp.Planners.Select((pl, i) => new { id = i + 1, name = pl.Name }),
                pairs = exp.Pairs,
                historyRows = exp.HistoryRows,
                parameters = p,
            };
        });

        // stores.csv, history.csv, test.csv and optionally distances.csv
        app.MapPost("/api/datasets", async (ExperimentStore store, HttpRequest req) =>
        {
            if (!req.HasFormContentType) return Results.BadRequest(new { errors = new[] { "очікується форма з файлами" } });
            var form = await req.ReadFormAsync();
            return store.Upload(form["name"].ToString(), form.Files);
        });

        app.MapDelete("/api/datasets/{name}", (ExperimentStore store, string name) =>
            store.Delete(name) ? Results.NoContent() : Results.BadRequest(new { errors = new[] { "можна видаляти лише завантажені мережі" } }));

        return app;
    }
}
