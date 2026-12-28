using System.Net;
using System.Net.Http.Json;
using Codaxy.Inventory.App.Administration.ApiKeys;
using Codaxy.Inventory.App.Administration.Roles;
using Codaxy.Inventory.App.Persistence;
using Codaxy.Inventory.App.Shared.Access;
using Codaxy.Inventory.App.Shared.Paging;
using Codaxy.Inventory.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Created = Codaxy.Inventory.App.Administration.ApiKeys.Create.Endpoint.Response;
using ScopeEntry = Codaxy.Inventory.App.Administration.ApiKeys.Scopes.Endpoint.Entry;

namespace Codaxy.Inventory.Tests.Integration;

public class ApiKeyTests(RoleApplication app) : IClassFixture<RoleApplication>
{
    private const string Url = ApiKeyed.Url;

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private Task<HttpClient> SystemAdmin() =>
        app.ClientAsync("root@codaxy.com", BuiltInRoles.SystemAdmin);

    private static object Form(string name, DateOnly? expiresOn = null, params string[] scopes) =>
        new
        {
            name,
            scopes = scopes.Length == 0 ? [ApiScopes.HoldingsRead] : scopes,
            expiresOn,
        };

    [Fact]
    public async Task A_key_is_made_with_its_secret_answered_once_and_kept_only_as_a_hash()
    {
        var client = await SystemAdmin();
        var response = await client.PostAsJsonAsync(
            $"{Url}/",
            Form(" Made once ", Today.AddDays(30))
        );

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<Created>())!;
        Assert.StartsWith(ApiKey.SecretPrefix, created.Secret);
        Assert.Equal("Made once", created.Key.Name);
        Assert.Equal("active", created.Key.Status);
        Assert.Equal([ApiScopes.HoldingsRead], created.Key.Scopes);
        Assert.Equal(Today.AddDays(30), created.Key.ExpiresOn);
        Assert.Equal("root@codaxy.com", created.Key.CreatedBy);
        Assert.StartsWith(created.Key.Prefix, created.Secret);

        using var scope = app.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<InventoryContext>();
        var stored = await context.ApiKeys.SingleAsync(k => k.Id == created.Key.Id);
        Assert.Equal(ApiKey.HashOf(created.Secret), stored.Hash);

        // Nothing the application keeps or answers afterwards holds the secret: not the list, not
        // the audit log, which stores every column of the row.
        var list = await client.GetStringAsync($"{Url}/?q=Made");
        Assert.DoesNotContain(created.Secret, list);
        Assert.DoesNotContain(stored.Hash, list);
        var audited = await context
            .AuditLogs.Where(a => a.EntityId == created.Key.Id)
            .Select(a => a.NewValuesJson)
            .ToListAsync();
        Assert.NotEmpty(audited);
        Assert.All(audited, json => Assert.DoesNotContain(created.Secret, json));
    }

    [Fact]
    public async Task A_key_s_page_shows_what_the_list_does_and_a_missing_one_is_not_found()
    {
        var client = await SystemAdmin();
        var created = await app.KeyAsync("Has a page", Today.AddDays(90), ApiScopes.HoldingsRead);

        var item = await client.GetFromJsonAsync<ApiKeyItem>($"{Url}/{created.Key.Id}");
        Assert.Equal(created.Key.Id, item!.Id);
        Assert.Equal("Has a page", item.Name);
        Assert.Equal(created.Key.Prefix, item.Prefix);
        Assert.Equal(Today.AddDays(90), item.ExpiresOn);
        Assert.Equal([ApiScopes.HoldingsRead], item.Scopes);
        Assert.Equal("active", item.Status);
        Assert.DoesNotContain(
            created.Secret,
            await client.GetStringAsync($"{Url}/{created.Key.Id}")
        );

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.GetAsync($"{Url}/{Guid.CreateVersion7()}")).StatusCode
        );
    }

    [Fact]
    public async Task A_key_with_no_date_never_expires()
    {
        var created = await app.KeyAsync("Never expires", null, ApiScopes.HoldingsRead);

        Assert.Null(created.Key.ExpiresOn);
        Assert.Equal("active", created.Key.Status);
    }

    [Theory]
    [InlineData(BuiltInRoles.Admin)]
    [InlineData(BuiltInRoles.Supervisor)]
    public async Task Only_a_role_holding_the_permission_reads_or_makes_keys(string role)
    {
        var client = await app.ClientAsync($"{role.ToLowerInvariant()}.keys@codaxy.com", role);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"{Url}/")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"{Url}/scopes")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await client.PostAsJsonAsync($"{Url}/", Form("Refused"))).StatusCode
        );
    }

    [Fact]
    public async Task A_key_needs_a_name_a_scope_the_catalogue_has_and_a_day_not_yet_past()
    {
        var client = await SystemAdmin();

        async Task<string> Refused(object form)
        {
            var response = await client.PostAsJsonAsync($"{Url}/", form);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            return await response.Content.ReadAsStringAsync();
        }

        Assert.Contains(
            "\"name\"",
            await Refused(new { scopes = new[] { ApiScopes.HoldingsRead } })
        );
        Assert.Contains("\"scopes\"", await Refused(new { name = "No scope" }));
        Assert.Contains(
            "\"scopes\"",
            await Refused(Form("Unknown scope", null, "everything.write"))
        );
        Assert.Contains("\"expiresOn\"", await Refused(Form("Already over", Today.AddDays(-1))));

        // Expiring today is a day it still works.
        var today = await client.PostAsJsonAsync($"{Url}/", Form("Ends today", Today));
        Assert.Equal(HttpStatusCode.Created, today.StatusCode);
    }

    [Fact]
    public async Task A_name_is_taken_until_its_key_is_revoked()
    {
        var client = await SystemAdmin();
        var first = await app.KeyAsync("Taken", null, ApiScopes.HoldingsRead);

        var second = await client.PostAsJsonAsync($"{Url}/", Form(" taken "));
        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
        Assert.Contains("\"name\"", await second.Content.ReadAsStringAsync());

        (await client.PostAsync($"{Url}/{first.Key.Id}/revoke", null)).EnsureSuccessStatusCode();

        var again = await client.PostAsJsonAsync($"{Url}/", Form("Taken"));
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
    }

    [Fact]
    public async Task An_expired_key_holds_its_name_until_it_is_revoked()
    {
        var client = await SystemAdmin();
        await app.RawKeyAsync("Lapsed", Today.AddDays(-1), ApiScopes.HoldingsRead);

        var taken = await client.PostAsJsonAsync($"{Url}/", Form("Lapsed"));
        Assert.Equal(HttpStatusCode.BadRequest, taken.StatusCode);

        var expired = Assert.Single(
            (
                await client.GetFromJsonAsync<Page<ApiKeyItem>>($"{Url}/?q=Lapsed&status=expired")
            )!.Items
        );
        var revoked = await client.PostAsync($"{Url}/{expired.Id}/revoke", null);
        Assert.Equal(HttpStatusCode.OK, revoked.StatusCode);
        Assert.Equal("revoked", (await revoked.Content.ReadFromJsonAsync<ApiKeyItem>())!.Status);

        var again = await client.PostAsJsonAsync($"{Url}/", Form("Lapsed"));
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
    }

    [Fact]
    public async Task Revoking_says_who_and_when_and_cannot_be_done_twice()
    {
        var client = await SystemAdmin();
        var created = await app.KeyAsync("To revoke", null, ApiScopes.HoldingsRead);

        var revoked = await client.PostAsync($"{Url}/{created.Key.Id}/revoke", null);
        Assert.Equal(HttpStatusCode.OK, revoked.StatusCode);
        var item = (await revoked.Content.ReadFromJsonAsync<ApiKeyItem>())!;
        Assert.Equal("revoked", item.Status);
        Assert.NotNull(item.RevokedAt);
        Assert.Equal("root@codaxy.com", item.RevokedBy);

        Assert.Equal(
            HttpStatusCode.Conflict,
            (await client.PostAsync($"{Url}/{created.Key.Id}/revoke", null)).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.PostAsync($"{Url}/{Guid.CreateVersion7()}/revoke", null)).StatusCode
        );
    }

    [Fact]
    public async Task The_list_pages_searches_and_narrows_by_status()
    {
        var client = await SystemAdmin();
        var active = await app.KeyAsync("Listed active", null, ApiScopes.HoldingsRead);
        var revoked = await app.KeyAsync("Listed revoked", null, ApiScopes.HoldingsRead);
        (await client.PostAsync($"{Url}/{revoked.Key.Id}/revoke", null)).EnsureSuccessStatusCode();
        await app.RawKeyAsync("Listed expired", Today.AddDays(-1), ApiScopes.HoldingsRead);

        async Task<Page<ApiKeyItem>> List(string query) =>
            (await client.GetFromJsonAsync<Page<ApiKeyItem>>($"{Url}/?{query}"))!;

        var all = await List("q=Listed&sort=name");
        Assert.Equal(3, all.Total);
        Assert.Equal(
            ["Listed active", "Listed expired", "Listed revoked"],
            all.Items.Select(k => k.Name)
        );
        Assert.Equal(["active", "expired", "revoked"], all.Items.Select(k => k.Status));

        Assert.Equal(
            "Listed active",
            Assert.Single((await List("q=Listed&status=active")).Items).Name
        );
        Assert.Equal(
            "Listed expired",
            Assert.Single((await List("q=Listed&status=expired")).Items).Name
        );
        Assert.Equal(
            "Listed revoked",
            Assert.Single((await List("q=Listed&status=revoked")).Items).Name
        );
        Assert.Equal(active.Key.Id, Assert.Single((await List($"q={active.Key.Id}")).Items).Id);

        // The boundaries every paged list answers alike.
        var first = await List("q=Listed&sort=-name&page=1&pageSize=2");
        Assert.Equal(["Listed revoked", "Listed expired"], first.Items.Select(k => k.Name));
        var last = await List("q=Listed&sort=-name&page=2&pageSize=2");
        Assert.Equal("Listed active", Assert.Single(last.Items).Name);
        var past = await List("q=Listed&page=9&pageSize=2");
        Assert.Empty(past.Items);
        Assert.Equal(3, past.Total);

        foreach (
            var sort in new[]
            {
                "created",
                "-created",
                "expires",
                "-expires",
                "lastUsed",
                "-lastUsed",
            }
        )
            Assert.Equal(3, (await List($"q=Listed&sort={sort}")).Total);

        foreach (var bad in new[] { "pageSize=101", "page=0", "sort=secret", "status=stolen" })
            Assert.Equal(
                HttpStatusCode.BadRequest,
                (await client.GetAsync($"{Url}/?{bad}")).StatusCode
            );
    }

    [Fact]
    public async Task The_scopes_a_key_can_hold_are_the_catalogue()
    {
        var scopes = await (await SystemAdmin()).GetFromJsonAsync<List<ScopeEntry>>(
            $"{Url}/scopes"
        );

        Assert.Equal(ApiScopes.All.Select(s => s.Key), scopes!.Select(s => s.Key));
        Assert.All(scopes!, s => Assert.True(s.Grantable));
    }

    [Fact]
    public async Task Nobody_makes_a_key_that_reads_what_they_cannot()
    {
        await app.RoleAsync("Key keeper", Permissions.ApiKeysManage);
        var client = await app.ClientAsync("key.keeper@codaxy.com", "Key keeper");

        var scopes = await client.GetFromJsonAsync<List<ScopeEntry>>($"{Url}/scopes");
        Assert.False(scopes!.Single(s => s.Key == ApiScopes.HoldingsRead).Grantable);

        var refused = await client.PostAsJsonAsync($"{Url}/", Form("Reads beyond"));
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("\"scopes\"", await refused.Content.ReadAsStringAsync());

        // The permission behind the scope is all that was missing, and applies on the next request.
        await app.RoleAsync("Key keeper", Permissions.ApiKeysManage, Permissions.InventoryView);
        var made = await client.PostAsJsonAsync($"{Url}/", Form("Reads as much"));
        Assert.Equal(HttpStatusCode.Created, made.StatusCode);
    }
}
