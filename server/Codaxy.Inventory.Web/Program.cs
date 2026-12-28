using Codaxy.Inventory.App;
using Codaxy.Inventory.Web.Auth;
using Codaxy.Inventory.Web.Printing;
using Codaxy.Inventory.Web.Setup;
using Codaxy.Inventory.Web.Version;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

// Run once by the image's build, not by the server: see BrowserInstall.
if (args is [BrowserInstall.Command, var browserDirectory])
{
    await BrowserInstall.RunAsync(browserDirectory);
    return;
}

var builder = WebApplication.CreateBuilder(args);

builder.AddInventoryServerLog();

builder
    .Services.AddInventoryOptions(builder.Configuration)
    .AddInventoryPersistence(builder.Configuration)
    .AddInventoryDataProtection(builder.Configuration)
    .AddInventoryAuthentication(builder.Configuration)
    .AddInventoryEmail(builder.Configuration)
    .AddInventoryExpiryAlerts(builder.Configuration)
    .AddInventoryRateLimiting(builder.Configuration)
    .AddInventoryHttpLogging()
    .AddInventoryPrinting(builder.Configuration)
    .AddInventoryHealthChecks();

var app = builder.Build();

app.MigrateAndSeed();

app.UseHttpLogging();
app.UseNoStoreForApi();
app.UseRateLimiter();
app.UseDefaultFiles();
app.UseStaticFiles(CachingSetup.StaticFiles);
app.UseAuthentication();
app.UseAuthorization();

// Liveness asks whether the process is up, readiness whether it can serve: a database that is down
// must not restart the container, and must stop traffic arriving.
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready");
app.MapAuth();
app.MapVersion();
app.MapInventoryApi();
app.MapInventoryApiV1();

// Every path the client routes to returns the shell. An unknown /api path is a 404, not the shell:
// served the page, a fetch fails parsing HTML as JSON and says nothing about the missing route.
app.MapFallback("/api/{**path}", () => Results.NotFound());
app.MapFallbackToFile("index.html", CachingSetup.StaticFiles);

app.Run();

public partial class Program;
