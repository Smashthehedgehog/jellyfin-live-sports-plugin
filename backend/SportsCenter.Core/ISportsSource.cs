namespace SportsCenter.Core;

/// <summary>Reads one website. Everything specific to a site's layout lives behind this interface.</summary>
public interface ISportsSource
{
    Task<IReadOnlyList<SportsEvent>> GetEventsAsync(CancellationToken cancellationToken);

    /// <summary>Called when a selected game has no playback URL in the listing. Returns null if there is nothing to add.</summary>
    Task<SportsEvent?> GetEventDetailsAsync(SportsEvent listed, CancellationToken cancellationToken);
}

public interface ISourceRegistry
{
    ISportsSource Create(SourceConfig config);
}
