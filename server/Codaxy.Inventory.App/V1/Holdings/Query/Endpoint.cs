using System.ComponentModel.DataAnnotations;
using Codaxy.Inventory.App.Administration.Users;
using Codaxy.Inventory.App.Licenses.Licenses;
using Codaxy.Inventory.App.MyInventory;
using Codaxy.Inventory.App.Persistence;
using Codaxy.Inventory.App.Shared.Settings;
using Codaxy.Inventory.App.Shared.Validation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Codaxy.Inventory.App.V1.Holdings.Query;

/// <summary>
/// What one person holds, asked for by their email: their devices, furniture, the software they use
/// and the licenses in their name — what their own page shows, less the information register.
/// A <c>POST</c> although it reads: an address in a URL lands in every proxy's access log.
/// </summary>
public static class Endpoint
{
    public static void Map(RouteGroupBuilder holdings) => holdings.MapPost("/query", Handle);

    public sealed record Request(
        [property:
            Required(ErrorMessage = "Give the person's email."),
            EmailAddress(ErrorMessage = "That is not an email address."),
            StringLength(250, ErrorMessage = "An email is at most 250 characters.")
        ]
            string? Email
    );

    public sealed record Person(string Name);

    /// <summary>
    /// One thing held. The records of v1 are its contract and change only with a new version;
    /// <see cref="Thing"/> is a page's card and changes with the page, so it is not sent as it is.
    /// </summary>
    /// <param name="Kind"><c>device</c>, <c>furniture</c>, <c>seat</c> or <c>license</c>.</param>
    /// <param name="Title">What it is: "Laptop", or the software's name.</param>
    /// <param name="Subtitle">What names it next: the make and model, the device a seat is on.</param>
    /// <param name="InventoryNumber">Its own; a seat's is its license's.</param>
    /// <param name="Status"><c>ok</c>, <c>soon</c> or <c>ended</c> — a warranty's or a
    /// subscription's standing, where it says something; a device's ended warranty says nothing.</param>
    /// <param name="EndsOn">The date behind the status, whatever the status: a device's warranty, a
    /// subscription's expiry.</param>
    /// <param name="Icon">Its type's icon, a key of <c>TypeIcons</c>, for a device or a piece of
    /// furniture whose type has one. A caller draws its own glyph for the key, and a generic one
    /// for a key it does not know: the set grows.</param>
    /// <param name="Gone">Where it went, written off or sold; it is still recorded as theirs.</param>
    /// <param name="Place">Where a device or a piece of furniture is, wherever their other things
    /// are; none where no place is recorded or it is gone.</param>
    public sealed record Item(
        string Kind,
        Guid Id,
        string Title,
        string? Subtitle,
        string Name,
        int? InventoryNumber,
        string? SerialNumber,
        string? Status,
        DateOnly? EndsOn,
        string? Gone,
        string? Place,
        string? Icon
    );

    /// <param name="Person">None when Inventory keeps nobody under the address: the lists are then
    /// empty, and the answer is still a 200 — a 404 is what a wrong address of the API answers.</param>
    public sealed record Response(
        Person? Person,
        IReadOnlyList<Item> Devices,
        IReadOnlyList<Item> Furniture,
        IReadOnlyList<Item> Software,
        IReadOnlyList<Item> Licenses
    );

    private static async Task<IResult> Handle(
        [FromBody] Request request,
        InventoryContext context,
        SettingStore settings,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        if (!MiniValidator.IsValid(request, out var problem))
            return problem;

        // As people are kept: trimmed, whatever the case. Whether the person may sign in here is
        // not asked — that decides who opens Inventory, and the key's scope is what allows this.
        var key = AppUser.Normalize(request.Email!);
        var person = await context
            .Persons.AsNoTracking()
            .Where(p => p.EmailKey == key)
            .Select(p => new { p.Id, p.Name })
            .FirstOrDefaultAsync(cancellationToken);

        if (person is null)
            return Results.Ok(new Response(null, [], [], [], []));

        var today = Expiry.Today(clock);
        var warnings = await Mine.WarningsAsync(
            context,
            settings,
            person.Id,
            today,
            cancellationToken
        );
        var things = await Mine.ThingsAsync(context, person.Id, warnings, today, cancellationToken);

        return Results.Ok(
            new Response(
                new(person.Name),
                [.. things.Devices.Select(ToItem)],
                [.. things.Furniture.Select(ToItem)],
                [.. things.Software.Select(ToItem)],
                [.. things.Licenses.Select(ToItem)]
            )
        );
    }

    private static Item ToItem(Thing thing) =>
        new(
            thing.Kind,
            thing.Id,
            thing.Title,
            thing.Subtitle,
            thing.Name,
            thing.Number,
            thing.Serial,
            thing.Status,
            thing.Ends,
            thing.Gone,
            thing.Location,
            thing.Icon
        );
}
