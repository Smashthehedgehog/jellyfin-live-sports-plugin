using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace SportsCenter.Api;

/// <summary>Accepts a request when Jellyfin itself recognises the token it carries. No separate accounts exist.</summary>
public sealed class JellyfinAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IHttpClientFactory clients,
    IMemoryCache cache)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public new const string Scheme = "Jellyfin";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith("MediaBrowser ", StringComparison.OrdinalIgnoreCase))
        {
            return AuthenticateResult.NoResult();
        }

        // Hashed so live tokens are not kept in memory as cache keys.
        var key = "auth:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(header)));
        if (!cache.TryGetValue(key, out bool _))
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "Users/Me");
            request.Headers.TryAddWithoutValidation("Authorization", header);
            try
            {
                using var response = await clients.CreateClient(Scheme).SendAsync(request, Context.RequestAborted);
                if (response.StatusCode != HttpStatusCode.OK)
                {
                    return AuthenticateResult.Fail("Jellyfin did not accept the sign-in.");
                }
            }
            catch (HttpRequestException ex)
            {
                Logger.LogWarning(ex, "Could not reach Jellyfin to check a sign-in");
                return AuthenticateResult.Fail("Jellyfin is not reachable.");
            }

            cache.Set(key, true, TimeSpan.FromMinutes(5));
        }

        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, "jellyfin-user")], Scheme);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme));
    }
}
