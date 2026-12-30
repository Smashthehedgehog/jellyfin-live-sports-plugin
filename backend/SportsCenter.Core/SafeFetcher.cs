using System.Net;
using System.Text;

namespace SportsCenter.Core;

public interface IPageFetcher
{
    Task<string> GetAsync(Uri url, SourceConfig source, CancellationToken cancellationToken);
}

/// <summary>Fetches pages as text with a timeout, a size cap and the host rules in <see cref="UrlPolicy"/>.</summary>
public sealed class SafeFetcher : IPageFetcher, IDisposable
{
    private const int MaxBytes = 5 * 1024 * 1024;
    private const int MaxRedirects = 3;

    private readonly HttpClient _public = CreateClient(allowPrivate: false);
    private readonly HttpClient _private = CreateClient(allowPrivate: true);

    public async Task<string> GetAsync(Uri url, SourceConfig source, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            return await GetCoreAsync(url, source, timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new HttpRequestException("The site took too long to respond.");
        }
    }

    public void Dispose()
    {
        _public.Dispose();
        _private.Dispose();
    }

    private static HttpClient CreateClient(bool allowPrivate)
    {
        var client = new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            UseCookies = false,
            AutomaticDecompression = DecompressionMethods.All,
            ConnectCallback = (context, ct) => UrlPolicy.ConnectAsync(context.DnsEndPoint, allowPrivate, ct),
        });
        client.DefaultRequestHeaders.UserAgent.ParseAdd("JellyfinSportsCenter/1.0");
        return client;
    }

    private async Task<string> GetCoreAsync(Uri url, SourceConfig source, CancellationToken ct)
    {
        for (var hop = 0; hop <= MaxRedirects; hop++)
        {
            if (!UrlPolicy.IsAllowed(url, source))
            {
                throw new HttpRequestException("Blocked: the address is not https or its host is not allowed for this source.");
            }

            var client = source.AllowPrivateNetwork ? _private : _public;
            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            if ((int)response.StatusCode is >= 300 and < 400 && response.Headers.Location is { } next)
            {
                url = new Uri(url, next);
                continue;
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException($"The site answered HTTP {(int)response.StatusCode}.");
            }

            return await ReadCappedAsync(response.Content, ct).ConfigureAwait(false);
        }

        throw new HttpRequestException("The site redirected too many times.");
    }

    private static async Task<string> ReadCappedAsync(HttpContent content, CancellationToken ct)
    {
        await using var stream = await content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, ct).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > MaxBytes)
            {
                throw new HttpRequestException("The response was larger than 5 MB.");
            }

            buffer.Write(chunk, 0, read);
        }

        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }
}
