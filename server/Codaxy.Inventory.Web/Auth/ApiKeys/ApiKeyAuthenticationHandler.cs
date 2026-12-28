using System.Security.Claims;
using System.Text.Encodings.Web;
using Codaxy.Inventory.App.Administration.ApiKeys;
using Codaxy.Inventory.App.Shared.Access;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Codaxy.Inventory.Web.Auth.ApiKeys;

/// <summary>
/// Reads an API key from <c>Authorization: Bearer</c> and answers who it is: the key, by its id and
/// name, with a claim per scope. No email claim, so nothing here is taken for a person — the
/// permission handler finds no user behind it, and a save would be audited as <c>system</c>.
/// </summary>
public sealed class ApiKeyAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    ApiKeyAccess keys
) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string IdClaim = "api_key";

    private const string Bearer = "Bearer ";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith(Bearer, StringComparison.OrdinalIgnoreCase))
            return AuthenticateResult.NoResult();

        var secret = header[Bearer.Length..].Trim();
        if (await keys.ForAsync(secret, Context.RequestAborted) is not { } key)
            // One answer for a key that is unknown, revoked or expired: which it is tells a caller
            // holding a stolen key something, and the owner reads it on the keys' screen.
            return AuthenticateResult.Fail("The API key is not valid.");

        var identity = new ClaimsIdentity(
            [
                new Claim(IdClaim, key.Id.ToString()),
                new Claim(ClaimTypes.Name, key.Name),
                .. key.Scopes.Select(s => new Claim(ApiScopePolicy.Claim, s)),
            ],
            Scheme.Name,
            ClaimTypes.Name,
            roleType: null
        );

        return AuthenticateResult.Success(
            new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)
        );
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers[HeaderNames.WWWAuthenticate] = "Bearer";
        return Task.CompletedTask;
    }

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }
}
