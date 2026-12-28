using System.Net.Http.Headers;
using System.Net.Http.Json;
using Codaxy.Inventory.App.Administration.ApiKeys;
using Codaxy.Inventory.App.Administration.Roles;
using Codaxy.Inventory.App.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Created = Codaxy.Inventory.App.Administration.ApiKeys.Create.Endpoint.Response;

namespace Codaxy.Inventory.Tests.Integration.Infrastructure;

public static class ApiKeyed
{
    public const string Url = "/api/administration/api-keys";

    /// <summary>A key made the way an administrator makes one, and its secret.</summary>
    public static async Task<Created> KeyAsync(
        this InventoryApplication app,
        string name,
        DateOnly? expiresOn = null,
        params string[] scopes
    )
    {
        var admin = await app.ClientAsync("root@codaxy.com", BuiltInRoles.SystemAdmin);
        var created = await admin.PostAsJsonAsync(
            $"{Url}/",
            new
            {
                name,
                scopes,
                expiresOn,
            }
        );
        created.EnsureSuccessStatusCode();
        return (await created.Content.ReadFromJsonAsync<Created>())!;
    }

    /// <summary>A client with no session, sending <paramref name="secret"/> as its key.</summary>
    public static HttpClient WithKey(this InventoryApplication app, string secret)
    {
        var client = app.Client();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            secret
        );
        return client;
    }

    /// <summary>
    /// A key written straight to the database, for what the screen refuses to make: one already past
    /// its last day, or holding no scope.
    /// </summary>
    public static async Task<string> RawKeyAsync(
        this InventoryApplication app,
        string name,
        DateOnly? expiresOn,
        params string[] scopes
    )
    {
        using var scope = app.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<InventoryContext>();
        var secret = ApiKey.NewSecret();
        var key = new ApiKey
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            Prefix = ApiKey.PrefixOf(secret),
            Hash = ApiKey.HashOf(secret),
            ExpiresOn = expiresOn,
            CreatedAt = DateTimeOffset.UtcNow,
            CreatedBy = "test@codaxy.com",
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
        await context.SaveChangesAsync();
        return secret;
    }
}
