namespace Codaxy.Inventory.App.Shared.Access;

/// <param name="Key">What a key stores and a v1 endpoint requires: <c>area.action</c>.</param>
/// <param name="Permission">What a person holds to make a key with it: the permission that lets them
/// read in the application what the scope lets a key read.</param>
public sealed record ApiScope(string Key, string Name, string Description, string Permission);

/// <summary>
/// What an API key may do: every scope a v1 endpoint checks, and nothing it does not. Apart from
/// <see cref="Permissions"/>, which are a person's: a key holds no role, so no role's edit changes
/// what an integration reaches, and a key holds only the scopes ticked when it was made, so an
/// endpoint v1 gains later is closed to every key that exists.
/// </summary>
public static class ApiScopes
{
    /// <summary>What one person holds, asked for by their email.</summary>
    public const string HoldingsRead = "holdings.read";

    public static IReadOnlyList<ApiScope> All { get; } =
    [
        new(
            HoldingsRead,
            "Read holdings",
            "What one person holds — devices, furniture, software and licenses — by their email.",
            Permissions.InventoryView
        ),
    ];

    public static IReadOnlySet<string> Keys { get; } = All.Select(s => s.Key).ToHashSet();
}

/// <summary>
/// The authorization policy for one scope, named <c>scope:&lt;key&gt;</c>, answered by the
/// <see cref="Scheme"/> scheme alone: a session opens no v1 endpoint. The host registers one per
/// entry of <see cref="ApiScopes.All"/>.
/// </summary>
public static class ApiScopePolicy
{
    /// <summary>The authentication scheme a key is read by.</summary>
    public const string Scheme = "ApiKey";

    /// <summary>The claim a key's principal carries per scope it holds.</summary>
    public const string Claim = "scope";

    public const string Prefix = "scope:";

    public static string For(string scope) => Prefix + scope;

    /// <summary>The scope an endpoint requires, or null when it requires none.</summary>
    public static string? Of(EndpointMetadataCollection metadata) =>
        metadata
            .GetOrderedMetadata<Microsoft.AspNetCore.Authorization.IAuthorizeData>()
            .Select(a => a.Policy)
            .LastOrDefault(p => p?.StartsWith(Prefix, StringComparison.Ordinal) == true)
            ?[Prefix.Length..];
}
