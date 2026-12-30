namespace SportsCenter.Core;

/// <summary>
/// THE ONE PLACE TO SET WEBSITES IN CODE. Listed in order: the first is the primary, the rest are
/// fallbacks used only when the ones above fail or list no games.
/// Sources saved in the Jellyfin plugin page (or config/sports-sources.json) take precedence over these.
/// </summary>
public static class SportsSourceSettings
{
    public const string PrimaryUrl = "";
    public const string Fallback1Url = "";
    public const string Fallback2Url = "";

    /// <summary>Which adapter reads the sites above. See README, "Source adapters".</summary>
    public const string DefaultAdapter = "schema-org";

    public const int RefreshIntervalMinutes = 5;
    public const bool EnableLiveGames = true;
    public const bool EnableUpcomingGames = true;

    public static SourceConfig[] DefaultSources() =>
    [
        new() { Name = "Primary", BaseUrl = PrimaryUrl, Adapter = DefaultAdapter },
        new() { Name = "Fallback 1", BaseUrl = Fallback1Url, Adapter = DefaultAdapter },
        new() { Name = "Fallback 2", BaseUrl = Fallback2Url, Adapter = DefaultAdapter },
    ];
}

public class SourceConfig
{
    public string Name { get; set; } = "";

    public string BaseUrl { get; set; } = "";

    public string Adapter { get; set; } = SportsSourceSettings.DefaultAdapter;

    public bool Enabled { get; set; } = true;

    /// <summary>Extra hosts this source may use, e.g. its video CDN. The site's own host is always allowed.</summary>
    public string[] AllowedHosts { get; set; } = [];

    /// <summary>Permits http:// and private addresses. Only for a feed you run yourself on your network.</summary>
    public bool AllowPrivateNetwork { get; set; }

    public bool IsConfigured => Enabled && !string.IsNullOrWhiteSpace(BaseUrl);
}

public class SportsOptions
{
    public SourceConfig[] Sources { get; set; } = [];

    public int RefreshIntervalMinutes { get; set; } = SportsSourceSettings.RefreshIntervalMinutes;

    public bool EnableLiveGames { get; set; } = SportsSourceSettings.EnableLiveGames;

    public bool EnableUpcomingGames { get; set; } = SportsSourceSettings.EnableUpcomingGames;

    /// <summary>Configured sources, or the ones in <see cref="SportsSourceSettings"/> when none are.</summary>
    public IEnumerable<SourceConfig> ActiveSources() =>
        (Sources.Any(s => !string.IsNullOrWhiteSpace(s.BaseUrl)) ? Sources : SportsSourceSettings.DefaultSources())
        .Where(s => s.IsConfigured);
}
