using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using HtmlAgilityPack;
using SportsCenter.Core;

namespace SportsCenter.Sources;

/// <summary>
/// Reads the schema.org SportsEvent data (JSON-LD) that sites publish for search engines. It depends on a
/// public standard, not on a page's layout. Streams come only from a VideoObject the site itself published.
/// </summary>
public sealed class SchemaOrgAdapter(SourceConfig config, IPageFetcher fetcher, TimeProvider clock) : ISportsSource
{
    private static readonly JsonDocumentOptions Lenient = new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };

    public Task<IReadOnlyList<SportsEvent>> GetEventsAsync(CancellationToken cancellationToken) =>
        ReadPageAsync(new Uri(config.BaseUrl), cancellationToken);

    public async Task<SportsEvent?> GetEventDetailsAsync(SportsEvent listed, CancellationToken cancellationToken)
    {
        if (listed.EventUrl is null)
        {
            return null;
        }

        var events = await ReadPageAsync(new Uri(listed.EventUrl), cancellationToken).ConfigureAwait(false);
        return events.FirstOrDefault(e => e.ComputeId() == listed.Id);
    }

    private static IEnumerable<JsonObject> Walk(JsonNode? node)
    {
        switch (node)
        {
            case JsonArray array:
                foreach (var found in array.SelectMany(Walk))
                {
                    yield return found;
                }

                break;
            case JsonObject obj:
                yield return obj;
                // A superEvent is the league or tournament around a game, not another game.
                foreach (var found in obj.Where(p => p.Key != "superEvent").SelectMany(p => Walk(p.Value)))
                {
                    yield return found;
                }

                break;
        }
    }

    private static bool IsType(JsonObject obj, string type) => obj["@type"] switch
    {
        JsonArray types => types.Any(t => t?.ToString() == type),
        { } single => single.ToString() == type,
        null => false,
    };

    /// <summary>Reads text whether it is a plain string, a list, or an object with a name or url.</summary>
    private static string Text(JsonNode? node) => node switch
    {
        JsonArray { Count: > 0 } array => Text(array[0]),
        JsonObject obj => Text(obj["name"] ?? obj["url"] ?? obj["contentUrl"]),
        JsonValue value => WebUtility.HtmlDecode(value.ToString()).Trim(),
        _ => "",
    };

    private static string? Image(JsonObject? team) => team is null ? null : (team["logo"] ?? team["image"]) switch
    {
        JsonObject image => Text(image["url"] ?? image["contentUrl"]),
        var other => Text(other),
    };

    private async Task<IReadOnlyList<SportsEvent>> ReadPageAsync(Uri page, CancellationToken ct)
    {
        var html = new HtmlDocument();
        html.LoadHtml(await fetcher.GetAsync(page, config, ct).ConfigureAwait(false));

        var events = new List<SportsEvent>();
        foreach (var script in html.DocumentNode.SelectNodes("//script[@type='application/ld+json']")?.AsEnumerable() ?? [])
        {
            JsonNode? data;
            try
            {
                data = JsonNode.Parse(script.InnerText, documentOptions: Lenient);
            }
            catch (JsonException)
            {
                continue; // One broken block should not hide the others.
            }

            events.AddRange(Walk(data).Where(o => IsType(o, "SportsEvent")).Select(o => Map(o, page)).OfType<SportsEvent>());
        }

        return events;
    }

    private SportsEvent? Map(JsonObject item, Uri page)
    {
        var declared = Text(item["eventStatus"]);
        if (declared.EndsWith("EventCancelled", StringComparison.Ordinal) || declared.EndsWith("EventPostponed", StringComparison.Ordinal))
        {
            return null;
        }

        var competitors = item["competitor"] as JsonArray;
        var home = (item["homeTeam"] ?? (competitors?.Count == 2 ? competitors[0] : null));
        var away = (item["awayTeam"] ?? (competitors?.Count == 2 ? competitors[1] : null));
        var related = Walk(item).ToList();
        var video = related.FirstOrDefault(o => IsType(o, "VideoObject"));
        var stream = UrlPolicy.CleanLink(Text(video?["contentUrl"]), page);
        var embed = UrlPolicy.CleanLink(Text(video?["embedUrl"]), page);
        var start = ParseTime(item["startDate"]);

        return new SportsEvent
        {
            Title = Text(item["name"]),
            Sport = Text(item["sport"]).Split('/')[^1],
            League = Text(item["superEvent"] ?? item["organizer"]),
            HomeTeam = Text(home),
            AwayTeam = Text(away),
            HomeLogo = UrlPolicy.CleanLink(Image(home as JsonObject), page),
            AwayLogo = UrlPolicy.CleanLink(Image(away as JsonObject), page),
            StartTime = start,
            Status = Status(item, related, start),
            EventUrl = UrlPolicy.CleanLink(Text(item["url"]), page),
            PlaybackUrl = stream ?? embed,
            StreamType = stream is not null ? Text(video?["encodingFormat"]) : embed is not null ? StreamTypes.Embed : null,
        };
    }

    /// <summary>Live needs the site's own live-broadcast flag; a start time in the past is not enough.</summary>
    private string Status(JsonObject item, List<JsonObject> related, DateTimeOffset? start)
    {
        var now = clock.GetUtcNow();
        if (ParseTime(item["endDate"]) <= now)
        {
            return EventStatus.Finished;
        }

        if (start > now)
        {
            return EventStatus.Upcoming;
        }

        var onAir = related.Any(o => string.Equals(o["isLiveBroadcast"]?.ToString(), "true", StringComparison.OrdinalIgnoreCase)
            && !(ParseTime(o["startDate"]) > now) && !(ParseTime(o["endDate"]) <= now));
        return onAir ? EventStatus.Live : EventStatus.Unknown;
    }

    /// <summary>Times without an offset are read as UTC. A bare date has no usable start time.</summary>
    private static DateTimeOffset? ParseTime(JsonNode? node)
    {
        var text = Text(node);
        return text.Contains('T') && DateTimeOffset.TryParse(
            text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var time) ? time : null;
    }
}
