using Codaxy.Inventory.App.Administration.Users;
using Codaxy.Inventory.App.Licenses.Licenses;
using Codaxy.Inventory.App.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Codaxy.Inventory.App.Administration.ApiKeys.Revoke;

/// <summary>Ends a key on its next request. There is no way back: a key is made again.</summary>
public static class Endpoint
{
    public static void Map(RouteGroupBuilder keys) => keys.MapPost("/{id:guid}/revoke", Handle);

    private static async Task<IResult> Handle(
        Guid id,
        UserAccess access,
        InventoryContext context,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var key = await context.ApiKeys.FirstOrDefaultAsync(k => k.Id == id, cancellationToken);
        if (key is null)
            return Results.NotFound();

        if (key.RevokedAt is not null)
            return ApiKeys.Conflict("This key is already revoked.");

        var manager = (await access.CurrentAsync(cancellationToken))!;
        key.RevokedAt = clock.GetUtcNow();
        key.RevokedBy = manager.Email;
        await context.SaveChangesAsync(cancellationToken);

        var row = await context
            .ApiKeys.AsNoTracking()
            .Where(k => k.Id == id)
            .Select(ApiKeys.ToRow)
            .SingleAsync(cancellationToken);
        return Results.Ok(ApiKeys.Item(row, Expiry.Today(clock)));
    }
}
