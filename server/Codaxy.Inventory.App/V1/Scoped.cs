using Codaxy.Inventory.App.Shared.Access;

namespace Codaxy.Inventory.App.V1;

public static class Scoped
{
    /// <summary>
    /// Puts a v1 group behind <paramref name="scope"/>: a key holding it, and nothing else — the
    /// policy names the key's scheme alone, so a session's cookie is not read here.
    /// </summary>
    public static RouteGroupBuilder RequireScope(this RouteGroupBuilder group, string scope)
    {
        if (!ApiScopes.Keys.Contains(scope))
            throw new InvalidOperationException($"There is no scope {scope}.");

        group.RequireAuthorization(ApiScopePolicy.For(scope));
        return group;
    }
}
