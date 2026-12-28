namespace Codaxy.Inventory.App;

public static class InventoryApi
{
    /// <summary>
    /// The menu's endpoints, under <c>/api</c>, every one behind a session: the menu's sections in
    /// its order, and the Dashboard, which is in none; each maps its own items behind its
    /// permissions. Then an employee's own inventory, behind being them rather than a permission, and
    /// what serves no one item and any session may read: the printed documents' settings.
    /// </summary>
    public static void MapInventoryApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").RequireAuthorization();

        Dashboard.Endpoints.Map(api);
        Company.Endpoints.Map(api);
        ElectronicDevices.Endpoints.Map(api);
        Licenses.Endpoints.Map(api);
        Furnitures.Endpoints.Map(api);
        Informations.Endpoints.Map(api);
        Infrastructure.Endpoints.Map(api);
        Administration.Endpoints.Map(api);
        MyInventory.Endpoints.Map(api);
        Shared.Documents.Settings.Endpoint.Map(api);
    }

    /// <summary>
    /// What other applications call, under <c>/api/v1</c>, every endpoint behind an API key and a
    /// scope. Apart from the group above on purpose: a session opens nothing here, and a key nothing
    /// there.
    /// </summary>
    public static void MapInventoryApiV1(this IEndpointRouteBuilder app)
    {
        var v1 = app.MapGroup("/api/v1");

        V1.Holdings.Endpoints.Map(v1);
    }
}
