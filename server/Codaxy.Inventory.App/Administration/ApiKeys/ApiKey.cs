using System.Security.Cryptography;
using System.Text;
using Codaxy.Inventory.App.Persistence;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Codaxy.Inventory.App.Administration.ApiKeys;

/// <summary>
/// What another application calls v1 with. The secret is shown once, when the key is made, and only
/// its hash is kept: a key that could be shown again could be stolen again. Never edited or deleted —
/// a wrong key is revoked and made again, and its row stays as the record of what once had access.
/// </summary>
public class ApiKey : IIdentifiable<Guid>
{
    public Guid Id { get; set; }

    /// <summary>What it is for: "Pulse". Unique among the keys not revoked.</summary>
    public string Name { get; set; } = null!;

    /// <summary>The secret's first characters, to tell keys apart on screen; they open nothing.</summary>
    public string Prefix { get; set; } = null!;

    /// <summary>
    /// SHA-256 of the secret, in hex. Unsalted and fast on purpose: the secret is 256 random bits, so
    /// there is nothing to guess, and the key is found by this on every request.
    /// </summary>
    public string Hash { get; set; } = null!;

    public List<ApiKeyScope> Scopes { get; set; } = [];

    /// <summary>The last day it works, by the server's UTC date; none, it never expires.</summary>
    public DateOnly? ExpiresOn { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>The email of whoever made it.</summary>
    public string CreatedBy { get; set; } = null!;

    public DateTimeOffset? RevokedAt { get; set; }

    /// <summary>The email of whoever revoked it.</summary>
    public string? RevokedBy { get; set; }

    /// <summary>
    /// The last day a request carried it. A day, not an instant: written once a day per key, outside
    /// the audit log (see <see cref="ApiKeyAccess"/>).
    /// </summary>
    public DateOnly? LastUsedOn { get; set; }

    public const string SecretPrefix = "inv_";

    /// <summary>How much of the secret <see cref="Prefix"/> keeps: the marker and five characters.</summary>
    private const int ShownLength = 9;

    /// <summary>A new secret: the marker, then 32 random bytes in base64url.</summary>
    public static string NewSecret() =>
        SecretPrefix + WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    public static string HashOf(string secret) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));

    public static string PrefixOf(string secret) => secret[..ShownLength];

    /// <summary><c>revoked</c>, <c>expired</c> or <c>active</c>; a key expiring today still works today.</summary>
    public static string Status(DateTimeOffset? revokedAt, DateOnly? expiresOn, DateOnly today) =>
        revokedAt is not null ? "revoked"
        : expiresOn < today ? "expired"
        : "active";
}

/// <summary>
/// One scope held by one key. An id of its own, as a role's permission has, so the audit log records
/// what a key was made with.
/// </summary>
public class ApiKeyScope : IIdentifiable<Guid>
{
    public Guid Id { get; set; }
    public Guid ApiKeyId { get; set; }
    public string Scope { get; set; } = null!;
}

public class ApiKeyConfiguration : IEntityTypeConfiguration<ApiKey>
{
    public void Configure(EntityTypeBuilder<ApiKey> builder)
    {
        builder.Property(k => k.Name).HasMaxLength(100);
        builder.Property(k => k.Prefix).HasMaxLength(20);
        builder.Property(k => k.Hash).HasMaxLength(64);
        builder.Property(k => k.CreatedBy).HasMaxLength(250);
        builder.Property(k => k.RevokedBy).HasMaxLength(250);
        builder.Property(k => k.CreatedAt).HasColumnType("timestamp with time zone");
        builder.Property(k => k.RevokedAt).HasColumnType("timestamp with time zone");
        builder.HasIndex(k => k.Hash).IsUnique();
        builder.HasMany(k => k.Scopes).WithOne().HasForeignKey(s => s.ApiKeyId);
    }
}

public class ApiKeyScopeConfiguration : IEntityTypeConfiguration<ApiKeyScope>
{
    public void Configure(EntityTypeBuilder<ApiKeyScope> builder)
    {
        builder.Property(s => s.Scope).HasMaxLength(100);
        builder.HasIndex(s => new { s.ApiKeyId, s.Scope }).IsUnique();
    }
}
