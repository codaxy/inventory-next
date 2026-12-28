using System.Net;
using System.Net.Http.Json;
using Codaxy.Inventory.App.Administration.Roles;
using Codaxy.Inventory.App.Persistence;
using Codaxy.Inventory.App.Shared.Access;
using Codaxy.Inventory.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Response = Codaxy.Inventory.App.V1.Holdings.Query.Endpoint.Response;

namespace Codaxy.Inventory.Tests.Integration;

/// <summary>Mia and her things, as <see cref="MyInventoryApplication"/> has them, read with a key.</summary>
public class V1HoldingsTests(MyInventoryApplication app) : IClassFixture<MyInventoryApplication>
{
    private const string Url = "/api/v1/holdings/query";

    private static DateOnly Today => MyInventoryApplication.Today;

    private async Task<HttpClient> Keyed(string name, DateOnly? expiresOn = null) =>
        app.WithKey((await app.KeyAsync(name, expiresOn, ApiScopes.HoldingsRead)).Secret);

    private static Task<HttpResponseMessage> Ask(HttpClient client, string email) =>
        client.PostAsJsonAsync(Url, new { email });

    [Fact]
    public async Task A_key_reads_what_a_person_holds_by_their_email_whatever_its_case()
    {
        var client = await Keyed("Reads holdings");

        var response = await Ask(client, "  MIA.Employee@codaxy.com ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var holdings = (await response.Content.ReadFromJsonAsync<Response>())!;
        Assert.Equal("Mia Employee", holdings.Person!.Name);
        Assert.Contains(holdings.Devices, d => d.Id == app.Laptop);
        Assert.Contains(holdings.Devices, d => d.Id == app.Monitor);
        Assert.DoesNotContain(holdings.Devices, d => d.Id == app.OthersDevice);
        Assert.NotEmpty(holdings.Software);
        Assert.All(holdings.Devices, d => Assert.Equal("device", d.Kind));
        // Its type's icon rides along, for the caller to draw its own glyph by.
        Assert.Equal("laptop", holdings.Devices.Single(d => d.Id == app.Laptop).Icon);
        Assert.All(holdings.Software, s => Assert.Equal("seat", s.Kind));
    }

    [Fact]
    public async Task A_thing_carries_the_date_behind_its_standing_and_where_it_went()
    {
        var holdings = await (
            await Ask(await Keyed("Reads dates"), MyInventoryApplication.Mia)
        ).Content.ReadFromJsonAsync<Response>();

        var laptop = holdings!.Devices.Single(d => d.Id == app.Laptop);
        Assert.Equal("soon", laptop.Status);
        Assert.Equal(Today.AddDays(10), laptop.EndsOn);

        // A warranty long over says nothing as a standing, and its date is still the date.
        var tablet = holdings.Devices.Single(d => d.Id == app.Tablet);
        Assert.Null(tablet.Status);
        Assert.Equal(Today.AddDays(-1000), tablet.EndsOn);

        var writtenOff = holdings.Devices.Single(d => d.Id == app.WrittenOff);
        Assert.Equal("Written off", writtenOff.Gone);
        Assert.Null(writtenOff.Status);

        Assert.Contains(
            holdings.Software,
            s => s.Status == "ended" && s.EndsOn == Today.AddDays(-30)
        );
    }

    [Fact]
    public async Task A_thing_says_where_it_is_even_when_everything_is_in_one_place()
    {
        var mias = await (
            await Ask(await Keyed("Reads places"), MyInventoryApplication.Mia)
        ).Content.ReadFromJsonAsync<Response>();
        string? Place(Guid id) => mias!.Devices.Single(d => d.Id == id).Place;

        Assert.Equal(("Office", "Home"), (Place(app.Laptop), Place(app.Monitor)));
        // Nowhere recorded, and a disposal location, are no place.
        Assert.Null(Place(app.Tablet));
        Assert.Null(Place(app.WrittenOff));

        // Her page leaves the place off her one device; a caller is told it.
        var umas = await (
            await Ask(await Keyed("Reads one place"), MyInventoryApplication.Uma)
        ).Content.ReadFromJsonAsync<Response>();
        Assert.Equal("Office", Assert.Single(umas!.Devices).Place);
    }

    [Fact]
    public async Task The_information_register_is_not_part_of_it()
    {
        var body = await (
            await Ask(await Keyed("Reads no register"), MyInventoryApplication.Mia)
        ).Content.ReadAsStringAsync();

        Assert.DoesNotContain("information", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_person_turned_off_from_signing_in_is_still_answered_for()
    {
        var holdings = await (
            await Ask(await Keyed("Reads Uma"), MyInventoryApplication.Uma)
        ).Content.ReadFromJsonAsync<Response>();

        Assert.Equal(app.UmasDevice, Assert.Single(holdings!.Devices).Id);
    }

    [Fact]
    public async Task An_address_nobody_is_kept_under_answers_nobody_not_a_missing_page()
    {
        var response = await Ask(await Keyed("Reads nobody"), "nobody.here@codaxy.com");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var holdings = (await response.Content.ReadFromJsonAsync<Response>())!;
        Assert.Null(holdings.Person);
        Assert.Empty(holdings.Devices);
        Assert.Empty(holdings.Furniture);
        Assert.Empty(holdings.Software);
        Assert.Empty(holdings.Licenses);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not an address")]
    public async Task An_email_is_required_and_must_be_one(string? email)
    {
        var response = await Ask(await Keyed($"Validates {email ?? "null"}"), email!);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Without_a_key_or_with_one_nobody_issued_it_is_unauthorized()
    {
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await Ask(app.Client(), MyInventoryApplication.Mia)).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (
                await Ask(app.WithKey("inv_" + new string('a', 43)), MyInventoryApplication.Mia)
            ).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await Ask(app.WithKey("not-a-key"), MyInventoryApplication.Mia)).StatusCode
        );
    }

    [Fact]
    public async Task A_session_does_not_open_v1_whatever_its_role()
    {
        var systemAdmin = await app.ClientAsync("root@codaxy.com", BuiltInRoles.SystemAdmin);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await Ask(systemAdmin, MyInventoryApplication.Mia)).StatusCode
        );
    }

    [Theory]
    [InlineData("/api/my-inventory")]
    [InlineData("/api/auth/me")]
    [InlineData("/api/company/people/")]
    [InlineData("/api/administration/api-keys/")]
    [InlineData("/api/administration/users/")]
    public async Task A_key_opens_nothing_but_v1(string path)
    {
        var client = await Keyed($"Opens nothing at {path}");

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(path)).StatusCode);
    }

    [Fact]
    public async Task A_revoked_key_stops_on_its_next_request()
    {
        var created = await app.KeyAsync("Revoked mid-flight", null, ApiScopes.HoldingsRead);
        var client = app.WithKey(created.Secret);
        Assert.Equal(HttpStatusCode.OK, (await Ask(client, MyInventoryApplication.Mia)).StatusCode);

        var admin = await app.ClientAsync("root@codaxy.com", BuiltInRoles.SystemAdmin);
        (
            await admin.PostAsync($"{ApiKeyed.Url}/{created.Key.Id}/revoke", null)
        ).EnsureSuccessStatusCode();

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await Ask(client, MyInventoryApplication.Mia)).StatusCode
        );
    }

    [Fact]
    public async Task A_key_works_through_its_last_day_and_not_after()
    {
        var today = await Keyed("Ends today", Today);
        Assert.Equal(HttpStatusCode.OK, (await Ask(today, MyInventoryApplication.Mia)).StatusCode);

        var yesterday = app.WithKey(
            await app.RawKeyAsync("Ended yesterday", Today.AddDays(-1), ApiScopes.HoldingsRead)
        );
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await Ask(yesterday, MyInventoryApplication.Mia)).StatusCode
        );
    }

    [Fact]
    public async Task A_key_without_the_scope_is_forbidden()
    {
        var scopeless = app.WithKey(await app.RawKeyAsync("Holds no scope", null));

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await Ask(scopeless, MyInventoryApplication.Mia)).StatusCode
        );
    }

    [Fact]
    public async Task Using_a_key_records_the_day_and_leaves_the_audit_log_alone()
    {
        var created = await app.KeyAsync("Used today", null, ApiScopes.HoldingsRead);
        Assert.Null(created.Key.LastUsedOn);

        var client = app.WithKey(created.Secret);
        (await Ask(client, MyInventoryApplication.Mia)).EnsureSuccessStatusCode();
        (await Ask(client, MyInventoryApplication.Mia)).EnsureSuccessStatusCode();

        using var scope = app.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<InventoryContext>();
        var stored = await context.ApiKeys.AsNoTracking().SingleAsync(k => k.Id == created.Key.Id);
        Assert.Equal(Today, stored.LastUsedOn);
        Assert.Equal(
            ["Create"],
            await context
                .AuditLogs.Where(a => a.EntityId == created.Key.Id)
                .Select(a => a.ActionType)
                .ToListAsync()
        );
    }
}
