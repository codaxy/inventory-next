using Codaxy.Inventory.App.Shared.Access;
using Codaxy.Inventory.Tests.Integration.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Codaxy.Inventory.Tests.Integration;

/// <summary>
/// A forgotten permission means "everyone signed in", which every other test passes. So every
/// <c>/api</c> endpoint names one from the catalogue, but for a short list that any caller may reach.
/// </summary>
public class EndpointPermissionTests(InventoryApplication app) : IClassFixture<InventoryApplication>
{
    private static readonly string[] Open =
    [
        "api/version",
        "api/auth/",
        "api/documents/settings",
        // An employee's own records, answered for a person's session alone: see MyInventoryTests.
        "api/my-inventory",
        "api/{**path}",
    ];

    private const string V1 = "api/v1/";

    [Fact]
    public void Every_api_endpoint_requires_a_permission_from_the_catalogue()
    {
        var endpoints = app
            .Services.GetRequiredService<EndpointDataSource>()
            .Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText?.TrimStart('/').StartsWith("api/") == true)
            .ToList();

        Assert.NotEmpty(endpoints);

        var missing = endpoints
            .Where(e => !Open.Any(o => e.RoutePattern.RawText!.TrimStart('/').StartsWith(o)))
            .Where(e => !e.RoutePattern.RawText!.TrimStart('/').StartsWith(V1))
            .Where(e =>
                PermissionPolicy.Of(e.Metadata) is not { } p || !Permissions.Keys.Contains(p)
            )
            .Select(e => $"{e.DisplayName}")
            .ToList();

        Assert.Empty(missing);
    }

    /// <summary>
    /// The mirror for what other applications call: a forgotten scope there means "every key", and a
    /// permission in its place would let a session in.
    /// </summary>
    [Fact]
    public void Every_v1_endpoint_requires_a_scope_from_the_catalogue_and_no_permission()
    {
        var endpoints = app
            .Services.GetRequiredService<EndpointDataSource>()
            .Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText?.TrimStart('/').StartsWith(V1) == true)
            .ToList();

        Assert.NotEmpty(endpoints);

        var wrong = endpoints
            .Where(e =>
                ApiScopePolicy.Of(e.Metadata) is not { } s
                || !ApiScopes.Keys.Contains(s)
                || PermissionPolicy.Of(e.Metadata) is not null
            )
            .Select(e => $"{e.DisplayName}")
            .ToList();

        Assert.Empty(wrong);
    }
}
