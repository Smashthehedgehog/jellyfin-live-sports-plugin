using SportsCenter.Core;
using SportsCenter.Sources;
using Xunit;

namespace SportsCenter.Tests;

public class AdapterTests
{
    private static readonly FakeClock Clock = new(new DateTimeOffset(2026, 1, 11, 1, 30, 0, TimeSpan.Zero));

    private static async Task<IReadOnlyList<SportsEvent>> Read(string adapter, string url, string fixture)
    {
        var web = new FakeFetcher();
        web.Pages[url] = Bench.Fixture(fixture);
        var config = new SourceConfig { Name = "S", BaseUrl = url, Adapter = adapter };
        return await new SourceRegistry(web, Clock).Create(config).GetEventsAsync(default);
    }

    [Fact]
    public async Task SchemaOrg_extracts_a_live_game()
    {
        var events = await Read("schema-org", "https://fixture.test/", "schedule.html");
        var game = events.Single(e => e.HomeTeam == "Summit Rams");
        Assert.Equal("Harbor Gulls", game.AwayTeam);
        Assert.Equal("Basketball", game.Sport);
        Assert.Equal("Test League", game.League);
        Assert.Equal(EventStatus.Live, game.Status);
        Assert.Equal(new DateTimeOffset(2026, 1, 11, 1, 0, 0, TimeSpan.Zero), game.StartTime);
        Assert.Equal("https://fixture.test/games/1", game.EventUrl);
        Assert.Equal("https://fixture.test/img/rams.png", game.HomeLogo);
        Assert.Null(game.AwayLogo); // javascript: links are dropped
        Assert.Equal("https://cdn.fixture.test/live/1.m3u8", game.PlaybackUrl);
    }

    [Fact]
    public async Task SchemaOrg_statuses_follow_the_site_not_the_clock()
    {
        var events = await Read("schema-org", "https://fixture.test/", "schedule.html");
        var cup = events.Single(e => e.Title == "Tom & Co Cup Final");
        Assert.Equal((EventStatus.Upcoming, "Soccer", "River FC", "Lake FC"), (cup.Status, cup.Sport, cup.HomeTeam, cup.AwayTeam));
        Assert.Equal(EventStatus.Unknown, events.Single(e => e.Title.StartsWith("Started")).Status);
        Assert.Equal(EventStatus.Finished, events.Single(e => e.Title == "Over").Status);
        Assert.Equal(4, events.Count); // not the cancelled game, nor the league wrapping the first one
    }

    [Fact]
    public async Task JsonFeed_normalizes_fields()
    {
        var events = await Read("json-feed", "https://feed.test/", "feed.json");
        Assert.Equal((EventStatus.Live, "Coast Seals at Pine Owls", "2-1"), (events[0].Status, events[0].Title, events[0].Score));
        Assert.Equal((EventStatus.Upcoming, "", null), (events[2].Status, events[2].Sport, events[2].EventUrl));
    }

    [Theory]
    [InlineData(null, "https://x.test/a.m3u8?t=1", "hls")]
    [InlineData(null, "https://x.test/a.mpd", "dash")]
    [InlineData("video/mp4", "https://x.test/a", "video")]
    [InlineData("embed", "https://x.test/player", "embed")]
    [InlineData(null, "https://x.test/page.html", null)]
    public void Detects_stream_type(string? declared, string url, string? expected) => Assert.Equal(expected, StreamTypes.Detect(declared, url));

    [Theory]
    [InlineData("Football", "nfl", "NFL")]
    [InlineData("American Football", "NCAA Division I", "College Football")]
    [InlineData("Soccer", "Any League", "Soccer")]
    [InlineData("", "", "Other")]
    public void Groups_into_categories(string sport, string league, string expected) =>
        Assert.Equal(expected, new SportsEvent { Sport = sport, League = league }.Category);
}
