using Microsoft.AspNetCore.Http.Features;
using StoreRedistribution.Api.Endpoints;
using StoreRedistribution.Api.Services;

const long MaxUpload = 500L * 1024 * 1024; // history.csv of one city is ~75 MB

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<ExperimentStore>();
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = MaxUpload);
builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = MaxUpload);
var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles(); // the built Angular app can be served from wwwroot

app.MapNetworkEndpoints();
app.MapPlanEndpoints();

app.MapFallbackToFile("index.html");
app.Run();
