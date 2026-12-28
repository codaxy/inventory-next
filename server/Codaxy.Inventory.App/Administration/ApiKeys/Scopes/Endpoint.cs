using Codaxy.Inventory.App.Shared.Access;

namespace Codaxy.Inventory.App.Administration.ApiKeys.Scopes;

/// <summary>Every scope a key can be made with, in the catalogue's order.</summary>
public static class Endpoint
{
    public static void Map(RouteGroupBuilder keys) => keys.MapGet("/scopes", Handle);

    private static IReadOnlyList<ApiScope> Handle() => ApiScopes.All;
}
