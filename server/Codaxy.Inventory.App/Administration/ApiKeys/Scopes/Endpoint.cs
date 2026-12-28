using Codaxy.Inventory.App.Administration.Users;
using Codaxy.Inventory.App.Shared.Access;

namespace Codaxy.Inventory.App.Administration.ApiKeys.Scopes;

/// <summary>
/// Every scope a key can be made with, in the catalogue's order, and whether the reader may grant it:
/// nobody grants what they do not hold.
/// </summary>
public static class Endpoint
{
    public static void Map(RouteGroupBuilder keys) => keys.MapGet("/scopes", Handle);

    public sealed record Entry(string Key, string Name, string Description, bool Grantable);

    private static async Task<IReadOnlyList<Entry>> Handle(
        UserAccess access,
        CancellationToken cancellationToken
    )
    {
        var reader = (await access.CurrentAsync(cancellationToken))!;
        return ApiScopes
            .All.Select(s => new Entry(s.Key, s.Name, s.Description, reader.Has(s.Permission)))
            .ToList();
    }
}
