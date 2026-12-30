using SportsCenter.Api;
using Xunit;

namespace SportsCenter.Tests;

public class SourceCheckTests
{
    private static async Task<(int Code, string Text)> Check(string? page, params string[] args)
    {
        var web = new FakeFetcher();
        if (page is not null)
        {
            web.Pages["https://site.test/"] = page;
        }

        var output = new StringWriter();
        return (await SourceCheck.RunAsync(args, web, output), output.ToString());
    }

    [Fact]
    public async Task Prints_games_and_why_a_stream_is_refused()
    {
        var start = DateTimeOffset.UtcNow.AddHours(-1).ToString("O");
        var page = Bench.Feed(Bench.Game("A", "live", start, ",\"playbackUrl\":\"https://cdn.test/a.m3u8\""));
        var refused = await Check(page, "https://site.test/", "json-feed");
        Assert.Equal(0, refused.Code);
        Assert.Contains("[live] Visitors at A", refused.Text);
        Assert.Contains("no stream: The stream is on cdn.test", refused.Text);
        var allowed = await Check(page, "https://site.test/", "json-feed", "--allow", "cdn.test");
        Assert.Contains("plays: hls https://cdn.test/a.m3u8", allowed.Text);
    }

    [Fact]
    public async Task Fails_clearly()
    {
        Assert.Equal(2, (await Check(null)).Code);
        Assert.Contains("HTTP 503", (await Check(null, "https://site.test/")).Text);
        var unknown = await Check(null, "https://site.test/", "nope");
        Assert.Equal(1, unknown.Code);
        Assert.Contains("no adapter called 'nope'", unknown.Text);
    }
}
