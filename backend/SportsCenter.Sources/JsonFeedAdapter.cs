using System.Text.Json;
using SportsCenter.Core;

namespace SportsCenter.Sources;

/// <summary>Reads a JSON feed in Sports Center's own format: <c>{ "events": [ ... ] }</c>, documented in the README.</summary>
public sealed class JsonFeedAdapter(SourceConfig config, IPageFetcher fetcher) : ISportsSource
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    private sealed record Feed(SportsEvent[]? Events);

    public async Task<IReadOnlyList<SportsEvent>> GetEventsAsync(CancellationToken cancellationToken)
    {
        var url = new Uri(config.BaseUrl);
        var json = await fetcher.GetAsync(url, config, cancellationToken).ConfigureAwait(false);
        var feed = JsonSerializer.Deserialize<Feed>(json, Options);
        if (feed?.Events is null)
        {
            throw new FormatException("The feed has no \"events\" list.");
        }

        // A feed can send an explicit null for any text field.
        return feed.Events.Select(e => e with
        {
            Title = string.IsNullOrWhiteSpace(e.Title) ? $"{e.AwayTeam} at {e.HomeTeam}" : e.Title,
            Sport = e.Sport ?? "",
            League = e.League ?? "",
            HomeTeam = e.HomeTeam ?? "",
            AwayTeam = e.AwayTeam ?? "",
            Status = EventStatus.Normalize(e.Status),
            HomeLogo = UrlPolicy.CleanLink(e.HomeLogo, url),
            AwayLogo = UrlPolicy.CleanLink(e.AwayLogo, url),
            EventUrl = UrlPolicy.CleanLink(e.EventUrl, url),
            PlaybackUrl = UrlPolicy.CleanLink(e.PlaybackUrl, url),
        }).ToList();
    }

    public Task<SportsEvent?> GetEventDetailsAsync(SportsEvent listed, CancellationToken cancellationToken) =>
        Task.FromResult<SportsEvent?>(null);
}
