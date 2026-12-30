# Add your own source

A source is a website or feed that lists games. Sports Center ships with none, so this is the main way to make it useful.

**First, check that the source is allowed to show the games.** Official leagues, broadcasters, public feeds with permission and your own
streams are fine. Free sites that restream paid broadcasts are not, and will not be merged here.

## Do you need to write code?

| Your source | What to do |
| --- | --- |
| Publishes [schema.org SportsEvent](https://schema.org/SportsEvent) data in its pages | Nothing. Choose "Website with schema.org event data". |
| Is something you can write a script for | Have the script output the [JSON feed format](../README.md#source-adapters) and choose "Sports Center JSON feed". Any language works. |
| Has its own page layout or API | Write an adapter, below. It is one small C# class. |

To find out whether the first row applies, run the checker. It needs only Docker:

```
docker compose -f tests/local/docker-compose.yml run --rm --build check https://example.com/schedule schema-org
```

## Write an adapter

This example reads a made-up page that lists games like this:

```html
<li class="game" data-start="2026-01-10T19:00:00-06:00" data-status="live" data-stream="/live/1.m3u8">
  <a href="/games/1"><b class="away">Harbor Gulls</b> at <b class="home">Summit Rams</b></a>
</li>
```

### 1. Save a copy of the real page

Put it in `tests/backend/fixtures/example-league.html`. Your test reads this copy, so it keeps working when the site is down. Remove anything
personal first, and never commit a HAR file: it can contain your login cookies.

### 2. Add the class

`backend/SportsCenter.Sources/ExampleLeagueAdapter.cs`:

```csharp
using System.Globalization;
using HtmlAgilityPack;
using SportsCenter.Core;

namespace SportsCenter.Sources;

/// <summary>Reads the schedule page of Example League.</summary>
public sealed class ExampleLeagueAdapter(SourceConfig config, IPageFetcher fetcher) : ISportsSource
{
    public async Task<IReadOnlyList<SportsEvent>> GetEventsAsync(CancellationToken cancellationToken)
    {
        var page = new Uri(config.BaseUrl);
        var html = new HtmlDocument();
        html.LoadHtml(await fetcher.GetAsync(page, config, cancellationToken).ConfigureAwait(false));

        var games = html.DocumentNode.SelectNodes("//li[@class='game']");
        return games is null ? [] : games.Select(game => Map(game, page)).ToList();
    }

    // Only needed when a stream is published on the game's own page instead of in the list.
    public Task<SportsEvent?> GetEventDetailsAsync(SportsEvent listed, CancellationToken cancellationToken) =>
        Task.FromResult<SportsEvent?>(null);

    private static SportsEvent Map(HtmlNode game, Uri page)
    {
        var home = Text(game, ".//b[@class='home']");
        var away = Text(game, ".//b[@class='away']");
        return new SportsEvent
        {
            Title = $"{away} at {home}",
            HomeTeam = home,
            AwayTeam = away,
            Sport = "Basketball",
            League = "Example League",
            StartTime = DateTimeOffset.TryParse(
                game.GetAttributeValue("data-start", ""), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var start) ? start : null,
            Status = EventStatus.Normalize(game.GetAttributeValue("data-status", "")),
            EventUrl = UrlPolicy.CleanLink(game.SelectSingleNode(".//a")?.GetAttributeValue("href", ""), page),
            PlaybackUrl = UrlPolicy.CleanLink(game.GetAttributeValue("data-stream", ""), page),
        };
    }

    private static string Text(HtmlNode node, string path) =>
        HtmlEntity.DeEntitize(node.SelectSingleNode(path)?.InnerText ?? "").Trim();
}
```

What to know when filling in a `SportsEvent`:

- **Leave `Id` and `SourceName` empty.** Sports Center sets them.
- **`Status` must come from the source.** `EventStatus.Normalize` understands common wording and turns anything else into "unknown". Do not
  mark a game live because its start time has passed.
- **Pass every link through `UrlPolicy.CleanLink`.** Pages are untrusted, and it drops anything that is not a plain web link.
- **`StreamType` is only needed** when the URL does not end in `.m3u8`, `.mpd`, `.mp4` or `.webm`. Use `StreamTypes.Embed` for a provider's own player.
- **If the page is not what you expected, throw a `FormatException`** with a short message. It appears in Settings, and the next source is tried.

### 3. Register it

In `backend/SportsCenter.Sources/SourceRegistry.cs`, add a line above the last one:

```csharp
"example-league" => new ExampleLeagueAdapter(config, fetcher),
```

In `backend/SportsCenter.Jellyfin/configPage.html`, add it to the "How to read it" list, next to the other options:

```js
+ '<option value="example-league">Example League</option>'
```

### 4. Test it

`tests/backend/ExampleLeagueTests.cs`:

```csharp
using SportsCenter.Core;
using SportsCenter.Sources;
using Xunit;

namespace SportsCenter.Tests;

public class ExampleLeagueTests
{
    [Fact]
    public async Task Reads_the_schedule_page()
    {
        const string Url = "https://example.com/schedule";
        var web = new FakeFetcher();
        web.Pages[Url] = Bench.Fixture("example-league.html");
        var source = new SourceConfig { Name = "S", BaseUrl = Url, Adapter = "example-league" };

        var events = await new SourceRegistry(web, TimeProvider.System).Create(source).GetEventsAsync(default);

        var game = Assert.Single(events);
        Assert.Equal(("Summit Rams", "Harbor Gulls", EventStatus.Live), (game.HomeTeam, game.AwayTeam, game.Status));
        Assert.Equal("https://example.com/live/1.m3u8", game.PlaybackUrl);
    }
}
```

Run `dotnet test tests/backend`. Without the .NET 10 SDK installed, Docker can do it:

```
docker run --rm -v "${PWD}:/src" -w /src mcr.microsoft.com/dotnet/sdk:10.0 dotnet test tests/backend
```

Then try the real site, using your adapter's name:

```
docker compose -f tests/local/docker-compose.yml run --rm --build check https://example.com/schedule example-league
```

### 5. See it in Jellyfin

Start the [test server](../README.md#try-it-on-your-computer-first), open Dashboard, Sports Center, enter the address and choose your adapter.

## What the fetcher allows

Always use the `fetcher` you are given, not your own `HttpClient`. It protects the home networks this runs on:

- `https` only, and only the source's own host plus its "Extra allowed hosts". Streams follow the same rule.
- No private or local addresses, unless the user ticks "my own feed".
- 15 seconds and 5 MB per page. It does not run the page's JavaScript, so a site that builds its list with scripts needs its API instead.
- Every refresh repeats your requests, every 5 minutes by default. Aim for one or two pages; some sites block after about ten quick requests.

It also does not sign in, solve CAPTCHAs or get around paywalls or DRM, and adapters must not either.
