using Codaxy.Inventory.App.Administration.Users;
using Codaxy.Inventory.App.Licenses.Licenses;
using Codaxy.Inventory.App.Persistence;
using Codaxy.Inventory.App.Shared.Access;
using Codaxy.Inventory.App.Shared.Validation;
using Microsoft.AspNetCore.Mvc;

namespace Codaxy.Inventory.App.Administration.ApiKeys.Create;

/// <summary>Makes a key and answers its secret — here and never again.</summary>
public static class Endpoint
{
    public static void Map(RouteGroupBuilder keys) => keys.MapPost("/", Handle);

    /// <param name="Secret">What the caller sends as <c>Authorization: Bearer</c>. Not stored.</param>
    public sealed record Response(ApiKeyItem Key, string Secret);

    private static async Task<IResult> Handle(
        [FromBody] NewApiKeyForm form,
        UserAccess access,
        InventoryContext context,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var errors = MiniValidator.Errors(form);
        var today = Expiry.Today(clock);
        var manager = (await access.CurrentAsync(cancellationToken))!;

        var scopes = (form.Scopes ?? []).Distinct().ToList();
        if (scopes.Count == 0)
            errors["scopes"] = ["Choose what the key may do."];
        else if (scopes.Except(ApiScopes.Keys).ToList() is { Count: > 0 } unknown)
            errors["scopes"] = [$"There is no scope {string.Join(", ", unknown)}."];
        // Nobody grants what they do not hold: a key would otherwise read for its maker what their
        // role does not let them.
        else if (
            ApiScopes.All.FirstOrDefault(s =>
                scopes.Contains(s.Key) && !manager.Has(s.Permission)
            ) is
            { } beyond
        )
            errors["scopes"] =
            [
                $"You cannot grant {beyond.Key}: it needs {beyond.Permission}, which you do not hold.",
            ];

        if (form.ExpiresOn < today)
            errors["expiresOn"] = ["A key cannot expire in the past."];

        if (errors.Count > 0)
            return Results.ValidationProblem(errors);

        var name = form.Name!.Trim();

        // Among the keys not revoked: a wrong key is revoked and made again, under its own name.
        if (
            await Unique.CheckAsync(
                context.ApiKeys.Where(k => k.RevokedAt == null),
                k => k.Name,
                name,
                "name",
                "A key with this name already exists.",
                cancellationToken
            ) is
            { } taken
        )
            return taken;

        var secret = ApiKey.NewSecret();
        var key = new ApiKey
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            Prefix = ApiKey.PrefixOf(secret),
            Hash = ApiKey.HashOf(secret),
            ExpiresOn = form.ExpiresOn,
            CreatedAt = clock.GetUtcNow(),
            CreatedBy = manager.Email,
        };
        context.ApiKeys.Add(key);
        context.ApiKeyScopes.AddRange(
            scopes.Select(s => new ApiKeyScope
            {
                Id = Guid.CreateVersion7(),
                ApiKeyId = key.Id,
                Scope = s,
            })
        );
        await context.SaveChangesAsync(cancellationToken);

        var item = ApiKeys.Item(
            new(
                key.Id,
                key.Name,
                key.Prefix,
                [.. scopes.Order()],
                key.ExpiresOn,
                key.CreatedAt,
                key.CreatedBy,
                null,
                null,
                null
            ),
            today
        );
        return Results.Created(
            $"/api/administration/api-keys/{key.Id}",
            new Response(item, secret)
        );
    }
}
