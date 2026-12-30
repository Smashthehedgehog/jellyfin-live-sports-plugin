using System.Net;
using System.Net.Sockets;

namespace SportsCenter.Core;

/// <summary>Decides which URLs a source may use. Scraped URLs are untrusted, so everything passes through here.</summary>
public static class UrlPolicy
{
    private static readonly IPNetwork[] Blocked = new[]
    {
        "0.0.0.0/8", "10.0.0.0/8", "100.64.0.0/10", "127.0.0.0/8", "169.254.0.0/16", "172.16.0.0/12",
        "192.0.0.0/24", "192.0.2.0/24", "192.168.0.0/16", "198.18.0.0/15", "198.51.100.0/24",
        "203.0.113.0/24", "224.0.0.0/3",
        "::/127", "64:ff9b::/96", "64:ff9b:1::/48", "100::/64", "2001:db8::/32", "2002::/16", "fc00::/7", "fe80::/10", "ff00::/8",
    }.Select(n => IPNetwork.Parse(n)).ToArray();

    public static bool IsPublicAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        return !Blocked.Any(n => n.BaseAddress.AddressFamily == address.AddressFamily && n.Contains(address));
    }

    /// <summary>True when the URL is safe in form and its host is the source's own or on its allowlist.</summary>
    public static bool IsAllowed(Uri url, SourceConfig source)
    {
        if (!url.IsAbsoluteUri || url.UserInfo.Length > 0)
        {
            return false;
        }

        var schemeOk = url.Scheme == Uri.UriSchemeHttps || (source.AllowPrivateNetwork && url.Scheme == Uri.UriSchemeHttp);
        return schemeOk && Uri.TryCreate(source.BaseUrl, UriKind.Absolute, out var home)
            && source.AllowedHosts.Append(home.IdnHost).Any(h => HostMatches(url.IdnHost, h.Trim()));
    }

    /// <summary>Resolves a scraped link; null unless it is a plain http(s) URL.</summary>
    public static string? CleanLink(string? raw, Uri baseUri) =>
        !string.IsNullOrWhiteSpace(raw) && Uri.TryCreate(baseUri, raw.Trim(), out var url)
        && (url.Scheme == Uri.UriSchemeHttps || url.Scheme == Uri.UriSchemeHttp) && url.UserInfo.Length == 0
            ? url.AbsoluteUri
            : null;

    private static bool HostMatches(string host, string allowed) =>
        allowed.Length > 0 && (host.Equals(allowed, StringComparison.OrdinalIgnoreCase)
        || (!IPAddress.TryParse(host, out _) && host.EndsWith("." + allowed, StringComparison.OrdinalIgnoreCase)));

    /// <summary>
    /// Connects only to addresses that passed the check. Checking at connect time, not before it,
    /// means a hostname cannot pass and then re-resolve to an internal address.
    /// </summary>
    internal static async ValueTask<Stream> ConnectAsync(DnsEndPoint endpoint, bool allowPrivate, CancellationToken ct)
    {
        var addresses = await Dns.GetHostAddressesAsync(endpoint.Host, ct).ConfigureAwait(false);
        var usable = allowPrivate ? addresses : addresses.Where(IsPublicAddress).ToArray();
        if (usable.Length == 0)
        {
            throw new HttpRequestException("Blocked: the host resolves to a private or reserved address.");
        }

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(usable, endpoint.Port, ct).ConfigureAwait(false);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
