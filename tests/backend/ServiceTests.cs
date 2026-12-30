using SportsCenter.Core;
using Xunit;

namespace SportsCenter.Tests;

public sealed class ServiceTests : IDisposable
{
    private readonly Bench _b = new();

    public void Dispose() => _b.Dispose();

    private Task Refresh() => _b.Service.RefreshAsync(default);

    [Fact]
    public async Task Uses_only_the_primary_when_it_has_games()
    {
        _b.Web.Pages[Bench.Primary] = Bench.Feed(Bench.Game("A"));
        _b.Web.Pages[Bench.Second] = Bench.Feed(Bench.Game("B"));
        await Refresh();
        Assert.Equal("A", Assert.Single(_b.Service.GetEvents()).HomeTeam);
        Assert.Equal([Bench.Primary], _b.Web.Requests);
    }

    [Theory]
    [InlineData(null)] // down
    [InlineData("<html>")] // unreadable
    [InlineData("{\"events\":[]}")] // empty
    public async Task Falls_back_in_order(string? primaryPage)
    {
        if (primaryPage is not null)
        {
            _b.Web.Pages[Bench.Primary] = primaryPage;
        }

        _b.Web.Pages[Bench.Third] = Bench.Feed(Bench.Game("C"));
        await Refresh();
        Assert.Equal("S3", Assert.Single(_b.Service.GetEvents()).SourceName);
        Assert.Equal([Bench.Primary, Bench.Second, Bench.Third], _b.Web.Requests);
        Assert.True(_b.Service.GetSourceStates()[2].Active);
        Assert.NotNull(_b.Service.GetSourceStates()[0].LastError);
    }

    [Fact]
    public async Task Returns_to_the_primary_with_the_same_ids_when_it_recovers()
    {
        _b.Web.Pages[Bench.Second] = Bench.Feed(Bench.Game("A"));
        await Refresh();
        var id = _b.Service.GetEvents()[0].Id;
        _b.Web.Pages[Bench.Primary] = Bench.Feed(Bench.Game("A"));
        await Refresh();
        Assert.Equal((id, "S1"), (_b.Service.GetEvents()[0].Id, _b.Service.GetEvents()[0].SourceName));
    }

    [Fact]
    public async Task Keeps_games_through_an_outage_and_a_restart()
    {
        _b.Web.Pages[Bench.Primary] = Bench.Feed(Bench.Game("A"));
        await Refresh();
        _b.Web.Pages.Clear();
        await Refresh();
        Assert.Single(_b.Service.GetEvents());

        var restarted = _b.NewService();
        restarted.LoadCache();
        Assert.Single(restarted.GetEvents());
        Assert.NotNull(restarted.RefreshedAt);
    }

    [Fact]
    public async Task Expires_old_games_and_never_guesses_live()
    {
        _b.Web.Pages[Bench.Primary] = Bench.Feed(Bench.Game("A", "upcoming", "2026-01-11T02:00:00Z"));
        await Refresh();
        Assert.Equal(EventStatus.Upcoming, _b.Service.GetEvents()[0].Status);
        _b.Clock.Now += TimeSpan.FromHours(1);
        Assert.Equal(EventStatus.Unknown, _b.Service.GetEvents()[0].Status);
        _b.Clock.Now += TimeSpan.FromHours(24);
        Assert.Empty(_b.Service.GetEvents());
    }

    [Fact]
    public async Task Collapses_duplicates()
    {
        _b.Web.Pages[Bench.Primary] = Bench.Fixture("feed.json");
        await Refresh();
        Assert.Equal(2, _b.Service.GetEvents().Count);
    }

    [Fact]
    public async Task Search_matches_every_word_across_fields()
    {
        _b.Web.Pages[Bench.Primary] = Bench.Feed(Bench.Game("Rams"), Bench.Game("Gulls"));
        await Refresh();
        Assert.Equal("Rams", Assert.Single(_b.Service.Search("soccer RAMS")).HomeTeam);
        Assert.Empty(_b.Service.Search("hockey rams"));
    }

    [Fact]
    public async Task Manual_refresh_is_rate_limited()
    {
        Assert.True(await _b.Service.TryManualRefreshAsync(default));
        Assert.False(await _b.Service.TryManualRefreshAsync(default));
        _b.Clock.Now += TimeSpan.FromSeconds(31);
        Assert.True(await _b.Service.TryManualRefreshAsync(default));
    }

    [Theory]
    [InlineData("https://primary.test/a.m3u8", true, "hls")]
    [InlineData("https://cdn.other.test/a.m3u8", false, null)] // host not on the allowlist
    [InlineData("http://primary.test/a.m3u8", false, null)] // not https
    [InlineData("https://primary.test/watch", false, null)] // unknown format
    public async Task Playback_only_returns_allowed_playable_streams(string url, bool ok, string? type)
    {
        _b.Web.Pages[Bench.Primary] = Bench.Feed(Bench.Game("A", extra: $",\"playbackUrl\":\"{url}\""));
        await Refresh();
        var info = await _b.Service.GetPlaybackAsync(_b.Service.GetEvents()[0].Id, default);
        Assert.Equal((ok, type, ok ? url : null), (info!.PlaybackAvailable, info.StreamType, info.PlaybackUrl));
        Assert.Equal(ok, info.Reason is null);
        Assert.Null(await _b.Service.GetPlaybackAsync("nope", default));
    }

    [Fact]
    public async Task Playback_reads_the_event_page_once_when_the_listing_has_no_stream()
    {
        const string Listing = """<script type="application/ld+json">{"@type":"SportsEvent","name":"G","startDate":"2026-01-11T01:00:00Z","url":"/g"X}</script>""";
        _b.Options.Sources[0].Adapter = "schema-org";
        _b.Web.Pages[Bench.Primary] = Listing.Replace("X", "");
        _b.Web.Pages["https://primary.test/g"] = Listing.Replace("X", ""","video":{"@type":"VideoObject","embedUrl":"https://primary.test/embed/g"}""");
        await Refresh();
        var id = _b.Service.GetEvents()[0].Id;
        var first = await _b.Service.GetPlaybackAsync(id, default);
        await _b.Service.GetPlaybackAsync(id, default);
        Assert.Equal(("embed", "https://primary.test/embed/g"), (first!.StreamType, first.PlaybackUrl));
        Assert.Equal(1, _b.Web.Requests.Count(r => r.EndsWith("/g")));
    }

    [Fact]
    public async Task Clears_games_when_sources_are_removed()
    {
        _b.Web.Pages[Bench.Primary] = Bench.Feed(Bench.Game("A"));
        await Refresh();
        foreach (var s in _b.Options.Sources)
        {
            s.Enabled = false;
        }

        await Refresh();
        Assert.Empty(_b.Service.GetEvents());
    }

    [Fact]
    public async Task A_damaged_cache_file_does_not_stop_games_from_listing()
    {
        File.WriteAllText(_b.DatabasePath, new string('x', 4096));
        _b.Web.Pages[Bench.Primary] = Bench.Feed(Bench.Game("A"));
        await _b.NewService().RefreshAsync(default);
        await Refresh();
        Assert.Single(_b.Service.GetEvents());
    }
}
