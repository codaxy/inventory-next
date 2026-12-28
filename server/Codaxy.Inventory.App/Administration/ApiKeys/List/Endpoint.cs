using Codaxy.Inventory.App.Licenses.Licenses;
using Codaxy.Inventory.App.Persistence;
using Codaxy.Inventory.App.Shared.Paging;
using Codaxy.Inventory.App.Shared.Search;
using Microsoft.EntityFrameworkCore;

namespace Codaxy.Inventory.App.Administration.ApiKeys.List;

public static class Endpoint
{
    public static void Map(RouteGroupBuilder keys) => keys.MapGet("/", Handle);

    /// <param name="Sort"><c>name</c> (default), <c>created</c>, <c>expires</c>, <c>lastUsed</c>; <c>-</c> for descending.</param>
    /// <param name="Status">Only the <c>active</c>, the <c>expired</c> or the <c>revoked</c>.</param>
    public sealed record Query(string? Q, string? Status, string? Sort, int? Page, int? PageSize);

    private static async Task<IResult> Handle(
        [AsParameters] Query query,
        InventoryContext context,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        if (Paging.Read(query.Page, query.PageSize, out var window) is { } problem)
            return problem;

        if (
            query.Sort
            is not (
                null
                or "name"
                or "-name"
                or "created"
                or "-created"
                or "expires"
                or "-expires"
                or "lastUsed"
                or "-lastUsed"
            )
        )
            return ApiKeys.Problem("sort", "Sort by name, created, expires or lastUsed.");

        if (query.Status is not (null or "active" or "expired" or "revoked"))
            return ApiKeys.Problem("status", "The status is active, expired or revoked.");

        var today = Expiry.Today(clock);
        var page = await Rows(context, query, today)
            .Select(ApiKeys.ToRow)
            .ToPageAsync(window, cancellationToken);

        return Results.Ok(
            new Page<ApiKeyItem>([.. page.Items.Select(r => ApiKeys.Item(r, today))], page.Total)
        );
    }

    private static IOrderedQueryable<ApiKey> Rows(
        InventoryContext context,
        Query query,
        DateOnly today
    )
    {
        var keys = context.ApiKeys.AsNoTracking();
        foreach (var term in FreeText.Terms(query.Q))
        {
            if (FreeText.Id(term) is { } id)
            {
                keys = keys.Where(k => k.Id == id);
                continue;
            }

            var pattern = FreeText.Pattern(term);
            keys = keys.Where(k =>
                EF.Functions.ILike(k.Name, pattern, FreeText.Escape)
                || EF.Functions.ILike(k.Prefix, pattern, FreeText.Escape)
                || EF.Functions.ILike(k.CreatedBy, pattern, FreeText.Escape)
            );
        }

        keys = query.Status switch
        {
            "revoked" => keys.Where(k => k.RevokedAt != null),
            "expired" => keys.Where(k => k.RevokedAt == null && k.ExpiresOn < today),
            "active" => keys.Where(k =>
                k.RevokedAt == null && (k.ExpiresOn == null || k.ExpiresOn >= today)
            ),
            _ => keys,
        };

        // A key that never expires sorts after every date, one never used before every date.
        var ordered = query.Sort switch
        {
            "-name" => keys.OrderByDescending(k => k.Name),
            "created" => keys.OrderBy(k => k.CreatedAt),
            "-created" => keys.OrderByDescending(k => k.CreatedAt),
            "expires" => keys.OrderBy(k => k.ExpiresOn == null).ThenBy(k => k.ExpiresOn),
            "-expires" => keys.OrderByDescending(k => k.ExpiresOn == null)
                .ThenByDescending(k => k.ExpiresOn),
            "lastUsed" => keys.OrderBy(k => k.LastUsedOn != null).ThenBy(k => k.LastUsedOn),
            "-lastUsed" => keys.OrderByDescending(k => k.LastUsedOn != null)
                .ThenByDescending(k => k.LastUsedOn),
            _ => keys.OrderBy(k => k.Name),
        };
        return ordered.ThenBy(k => k.Id);
    }
}
