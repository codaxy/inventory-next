using Codaxy.Inventory.App.Licenses.Licenses;
using Codaxy.Inventory.App.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Codaxy.Inventory.App.Administration.ApiKeys;

/// <summary>A key that may be used now, and what it may do.</summary>
public sealed record ApiKeyGrant(Guid Id, string Name, IReadOnlySet<string> Scopes);

/// <summary>
/// Reads a key from the database, every request and uncached: revoking one applies on the next.
/// </summary>
public sealed class ApiKeyAccess(InventoryContext context, TimeProvider clock)
{
    /// <summary>
    /// The key <paramref name="secret"/> is, where it is neither revoked nor past its last day; none
    /// otherwise, and none says which.
    /// </summary>
    public async Task<ApiKeyGrant?> ForAsync(
        string secret,
        CancellationToken cancellation = default
    )
    {
        // Anything else is not a key of ours: no query for it.
        if (!secret.StartsWith(ApiKey.SecretPrefix, StringComparison.Ordinal))
            return null;

        var hash = ApiKey.HashOf(secret);
        var today = Expiry.Today(clock);

        var key = await context
            .ApiKeys.AsNoTracking()
            .Where(k =>
                k.Hash == hash
                && k.RevokedAt == null
                && (k.ExpiresOn == null || k.ExpiresOn >= today)
            )
            .Select(k => new
            {
                k.Id,
                k.Name,
                k.LastUsedOn,
                Scopes = k.Scopes.Select(s => s.Scope).ToList(),
            })
            .FirstOrDefaultAsync(cancellation);

        if (key is null)
            return null;

        // Once a day per key, and by ExecuteUpdate: a tracked save would put a row in the audit log
        // for every day a key is used, and nobody made that change.
        if (key.LastUsedOn != today)
            await context
                .ApiKeys.Where(k =>
                    k.Id == key.Id && (k.LastUsedOn == null || k.LastUsedOn < today)
                )
                .ExecuteUpdateAsync(k => k.SetProperty(x => x.LastUsedOn, today), cancellation);

        return new(key.Id, key.Name, key.Scopes.ToHashSet());
    }
}
