using System.Net;
using System.Net.Sockets;
using System.Text;
using SportsCenter.Core;
using Xunit;

namespace SportsCenter.Tests;

public class SecurityTests
{
    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("10.21.0.5")]
    [InlineData("172.17.0.1")]
    [InlineData("192.168.1.10")]
    [InlineData("169.254.169.254")]
    [InlineData("100.64.0.1")]
    [InlineData("0.0.0.0")]
    [InlineData("::1")]
    [InlineData("::ffff:192.168.1.1")]
    [InlineData("fd00::1")]
    [InlineData("fe80::1")]
    [InlineData("64:ff9b::7f00:1")]
    public void Private_addresses_are_blocked(string ip) => Assert.False(UrlPolicy.IsPublicAddress(IPAddress.Parse(ip)));

    [Theory]
    [InlineData("1.1.1.1")]
    [InlineData("2606:4700:4700::1111")]
    public void Public_addresses_pass(string ip) => Assert.True(UrlPolicy.IsPublicAddress(IPAddress.Parse(ip)));

    [Theory]
    [InlineData("https://site.test/a", true)]
    [InlineData("https://www.site.test/a", true)]
    [InlineData("https://cdn.test/a", true)]
    [InlineData("https://notsite.test/a", false)]
    [InlineData("https://site.test.evil.test/a", false)]
    [InlineData("http://site.test/a", false)]
    [InlineData("https://user:pw@site.test/a", false)]
    [InlineData("file:///etc/passwd", false)]
    public void Only_allowed_hosts_pass(string url, bool ok) => Assert.Equal(
        ok, UrlPolicy.IsAllowed(new Uri(url), new SourceConfig { BaseUrl = "https://site.test/", AllowedHosts = ["cdn.test"] }));

    [Fact]
    public async Task Fetcher_refuses_a_name_that_resolves_to_this_machine()
    {
        using var fetcher = new SafeFetcher();
        var ex = await Assert.ThrowsAsync<HttpRequestException>(
            () => fetcher.GetAsync(new Uri("https://localhost/"), new SourceConfig { BaseUrl = "https://localhost/" }, default));
        Assert.Contains("private or reserved", ex.ToString());
    }

    [Theory]
    [InlineData("HTTP/1.1 302 Found\r\nLocation: http://169.254.169.254/latest\r\nContent-Length: 0\r\n\r\n", "not allowed")]
    [InlineData("HTTP/1.1 302 Found\r\nLocation: /again\r\nContent-Length: 0\r\n\r\n", "too many times")]
    [InlineData("HTTP/1.1 403 Forbidden\r\nContent-Length: 0\r\n\r\n", "HTTP 403")]
    [InlineData("BIG", "larger than 5 MB")]
    public async Task Fetcher_stops_on_bad_responses(string response, string expected)
    {
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        _ = Task.Run(async () =>
        {
            while (true)
            {
                using var client = await server.AcceptTcpClientAsync();
                var stream = client.GetStream();
                _ = await stream.ReadAsync(new byte[4096]);
                var body = response == "BIG" ? "HTTP/1.1 200 OK\r\nConnection: close\r\n\r\n" + new string('x', 6_000_000)
                    : response.Replace("\r\n\r\n", "\r\nConnection: close\r\n\r\n");
                try
                {
                    await stream.WriteAsync(Encoding.ASCII.GetBytes(body));
                }
                catch (IOException)
                {
                    // The fetcher hung up, which is the point of the size cap.
                }
            }
        });
        var url = $"http://127.0.0.1:{((IPEndPoint)server.LocalEndpoint).Port}/";
        using var fetcher = new SafeFetcher();
        var ex = await Assert.ThrowsAsync<HttpRequestException>(
            () => fetcher.GetAsync(new Uri(url), new SourceConfig { BaseUrl = url, AllowPrivateNetwork = true }, default));
        Assert.Contains(expected, ex.Message);
    }
}
