using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;

namespace Codaxy.Inventory.App.Administration.ApiKeys;

/// <summary>What making a key takes; nothing of it changes afterwards.</summary>
/// <param name="ExpiresOn">The last day it works; none, it never expires.</param>
public sealed record NewApiKeyForm(
    [property:
        Required(ErrorMessage = "Give the key a name."),
        StringLength(100, ErrorMessage = "A name is at most 100 characters.")
    ]
        string? Name,
    IReadOnlyList<string>? Scopes,
    DateOnly? ExpiresOn
);

/// <summary>A key as the list shows it: never the secret, never the hash.</summary>
/// <param name="Status"><c>active</c>, <c>expired</c> or <c>revoked</c>.</param>
public sealed record ApiKeyItem(
    Guid Id,
    string Name,
    string Prefix,
    IReadOnlyList<string> Scopes,
    DateOnly? ExpiresOn,
    DateTimeOffset CreatedAt,
    string CreatedBy,
    DateTimeOffset? RevokedAt,
    string? RevokedBy,
    DateOnly? LastUsedOn,
    string Status
);

internal static class ApiKeys
{
    public static IResult Conflict(string title) =>
        Results.Problem(title: title, statusCode: StatusCodes.Status409Conflict);

    public static IResult Problem(string field, string message) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });

    /// <summary>A row as the database reads it; <see cref="Item"/> adds what today decides.</summary>
    public sealed record Row(
        Guid Id,
        string Name,
        string Prefix,
        List<string> Scopes,
        DateOnly? ExpiresOn,
        DateTimeOffset CreatedAt,
        string CreatedBy,
        DateTimeOffset? RevokedAt,
        string? RevokedBy,
        DateOnly? LastUsedOn
    );

    public static readonly Expression<Func<ApiKey, Row>> ToRow = k => new Row(
        k.Id,
        k.Name,
        k.Prefix,
        k.Scopes.OrderBy(s => s.Scope).Select(s => s.Scope).ToList(),
        k.ExpiresOn,
        k.CreatedAt,
        k.CreatedBy,
        k.RevokedAt,
        k.RevokedBy,
        k.LastUsedOn
    );

    public static ApiKeyItem Item(Row row, DateOnly today) =>
        new(
            row.Id,
            row.Name,
            row.Prefix,
            row.Scopes,
            row.ExpiresOn,
            row.CreatedAt,
            row.CreatedBy,
            row.RevokedAt,
            row.RevokedBy,
            row.LastUsedOn,
            ApiKey.Status(row.RevokedAt, row.ExpiresOn, today)
        );
}
