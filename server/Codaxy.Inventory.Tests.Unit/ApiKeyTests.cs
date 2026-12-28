using Codaxy.Inventory.App.Administration.ApiKeys;
using Codaxy.Inventory.App.Shared.Access;

namespace Codaxy.Inventory.Tests.Unit;

public class ApiKeyTests
{
    private static readonly DateOnly Today = new(2026, 3, 10);

    [Fact]
    public void Scope_keys_are_unique()
    {
        Assert.Equal(ApiScopes.All.Count, ApiScopes.Keys.Count);
    }

    [Fact]
    public void Every_scope_names_a_permission_the_catalogue_has()
    {
        Assert.All(ApiScopes.All, s => Assert.Contains(s.Permission, Permissions.Keys));
    }

    [Fact]
    public void A_secret_is_marked_long_and_never_the_same_twice()
    {
        var first = ApiKey.NewSecret();
        var second = ApiKey.NewSecret();

        Assert.StartsWith(ApiKey.SecretPrefix, first);
        // 32 bytes in base64url, unpadded, after the marker.
        Assert.Equal(ApiKey.SecretPrefix.Length + 43, first.Length);
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void A_hash_is_the_secret_s_alone_and_the_prefix_gives_little_of_it_away()
    {
        var secret = ApiKey.NewSecret();

        Assert.Equal(ApiKey.HashOf(secret), ApiKey.HashOf(secret));
        Assert.NotEqual(ApiKey.HashOf(secret), ApiKey.HashOf(secret + "x"));
        Assert.Equal(64, ApiKey.HashOf(secret).Length);
        Assert.Equal(secret[..9], ApiKey.PrefixOf(secret));
    }

    [Fact]
    public void A_key_is_active_through_its_last_day_expired_after_and_revoked_whatever_its_date()
    {
        var revokedAt = new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);

        Assert.Equal("active", ApiKey.Status(null, null, Today));
        Assert.Equal("active", ApiKey.Status(null, Today, Today));
        Assert.Equal("expired", ApiKey.Status(null, Today.AddDays(-1), Today));
        Assert.Equal("revoked", ApiKey.Status(revokedAt, Today.AddDays(30), Today));
        Assert.Equal("revoked", ApiKey.Status(revokedAt, Today.AddDays(-1), Today));
    }
}
