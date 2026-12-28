using Codaxy.Inventory.App.Licenses.Licenses;
using Codaxy.Inventory.App.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Codaxy.Inventory.App.Administration.ApiKeys.Get;

/// <summary>A key's page: what the list shows of it. Never the secret, which nothing keeps.</summary>
public static class Endpoint
{
    public static void Map(RouteGroupBuilder keys) => keys.MapGet("/{id:guid}", Handle);

    private static async Task<IResult> Handle(
        Guid id,
        InventoryContext context,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var row = await context
            .ApiKeys.AsNoTracking()
            .Where(k => k.Id == id)
            .Select(ApiKeys.ToRow)
            .FirstOrDefaultAsync(cancellationToken);

        return row is null
            ? Results.NotFound()
            : Results.Ok(ApiKeys.Item(row, Expiry.Today(clock)));
    }
}
