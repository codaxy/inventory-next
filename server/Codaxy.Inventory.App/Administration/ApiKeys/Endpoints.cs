using Codaxy.Inventory.App.Shared.Access;

namespace Codaxy.Inventory.App.Administration.ApiKeys;

public static class Endpoints
{
    public static void Map(RouteGroupBuilder api)
    {
        // Which applications hold a key is as much the job as issuing one.
        var keys = api.MapGroup("/administration/api-keys")
            .RequirePermissions(Permissions.ApiKeysManage, Permissions.ApiKeysManage);

        List.Endpoint.Map(keys);
        Scopes.Endpoint.Map(keys);
        Get.Endpoint.Map(keys);
        Create.Endpoint.Map(keys);
        Revoke.Endpoint.Map(keys);
    }
}
