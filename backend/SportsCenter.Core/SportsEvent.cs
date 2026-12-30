using System.Security.Cryptography;
using System.Text;

namespace SportsCenter.Core;

public static class EventStatus
{
    public const string Upcoming = "upcoming";
    public const string Live = "live";
    public const string Halftime = "halftime";
    public const string Paused = "paused";
    public const string Finished = "finished";
    public const string Unknown = "unknown";

    public static bool IsInPlay(string status) => status is Live or Halftime or Paused;

    /// <summary>Maps a source's own wording onto the supported statuses.</summary>
    public static string Normalize(string? raw) => raw?.Trim().ToLowerInvariant() switch
    {
        "live" or "in progress" or "in_progress" or "inprogress" or "in-progress" => Live,
        "halftime" or "half-time" or "half time" or "ht" => Halftime,
        "paused" or "delayed" or "suspended" or "interrupted" => Paused,
        "finished" or "final" or "ended" or "ft" or "full time" or "completed" => Finished,
        "upcoming" or "scheduled" or "pre" or "not started" => Upcoming,
        _ => Unknown,
    };
}

public static class StreamTypes
{
    public const string Hls = "hls";
    public const string Dash = "dash";
    public const string Video = "video";
    public const string Embed = "embed";

    /// <summary>Uses the declared type when it is one we support, otherwise the URL's file extension.</summary>
    public static string? Detect(string? declared, string url)
    {
        switch (declared?.Trim().ToLowerInvariant())
        {
            case Hls or "application/x-mpegurl" or "application/vnd.apple.mpegurl": return Hls;
            case Dash or "application/dash+xml": return Dash;
            case Video or "mp4" or "video/mp4" or "video/webm": return Video;
            case Embed or "iframe": return Embed;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return null;
        }

        return Path.GetExtension(uri.AbsolutePath).ToLowerInvariant() switch
        {
            ".m3u8" => Hls,
            ".mpd" => Dash,
            ".mp4" or ".webm" => Video,
            _ => null,
        };
    }
}

public sealed record SportsEvent
{
    public string Id { get; init; } = "";
    public string Title { get; init; } = "";
    public string Sport { get; init; } = "";
    public string League { get; init; } = "";
    public string HomeTeam { get; init; } = "";
    public string AwayTeam { get; init; } = "";
    public string? HomeLogo { get; init; }
    public string? AwayLogo { get; init; }
    public DateTimeOffset? StartTime { get; init; }
    public string Status { get; init; } = EventStatus.Unknown;
    public string? Score { get; init; }
    public string? EventUrl { get; init; }
    public string? PlaybackUrl { get; init; }
    public string? StreamType { get; init; }
    public string SourceName { get; init; } = "";

    /// <summary>The dashboard group: the big US leagues by name, everything else by sport.</summary>
    public string Category =>
        League.ToUpperInvariant() is "NFL" or "NBA" or "MLB" or "NHL" ? League.ToUpperInvariant()
        : Sport.Contains("football", StringComparison.OrdinalIgnoreCase)
            && (League.Contains("ncaa", StringComparison.OrdinalIgnoreCase) || League.Contains("college", StringComparison.OrdinalIgnoreCase)) ? "College Football"
        : Sport.Length > 0 ? Sport : "Other";

    /// <summary>
    /// Built from the matchup and start time rather than the source's own id. The same game therefore
    /// has the same id on the primary and fallback sources, and duplicate listings collapse.
    /// </summary>
    public string ComputeId()
    {
        var who = HomeTeam.Length > 0 && AwayTeam.Length > 0 ? $"{HomeTeam}|{AwayTeam}" : Title;
        var when = StartTime?.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm") ?? EventUrl ?? "";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{who}|{when}".ToLowerInvariant()));
        return Convert.ToHexStringLower(hash)[..16];
    }

    /// <summary>
    /// A cached "upcoming" game whose start time has passed is not assumed to be live. It becomes
    /// "unknown" until a source confirms it.
    /// </summary>
    public SportsEvent AsOf(DateTimeOffset now) =>
        Status == EventStatus.Upcoming && StartTime <= now ? this with { Status = EventStatus.Unknown } : this;
}
