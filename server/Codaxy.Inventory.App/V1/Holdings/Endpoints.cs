using Codaxy.Inventory.App.Shared.Access;

namespace Codaxy.Inventory.App.V1.Holdings;

public static class Endpoints
{
    public static void Map(RouteGroupBuilder v1)
    {
        var holdings = v1.MapGroup("/holdings").RequireScope(ApiScopes.HoldingsRead);

        Query.Endpoint.Map(holdings);
    }
}
