using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace SportsCenter.Core;

public sealed record SourceState(string Name, bool Active, DateTimeOffset? LastSuccess, string? LastError);

public sealed record PlaybackInfo(string EventId, bool PlaybackAvailable, string? StreamType, string? PlaybackUrl, string Source, string? Reason);

/// <summary>Holds the current listing, refreshes it from the first source that works, and resolves playback.</summary>
public sealed class SportsService(
    Func<SportsOptions> options,
    ISourceRegistry registry,
    EventStore store,
    TimeProvider clock,
    ILogger<SportsService> logger)
{
    private static readonly TimeSpan Retention = TimeSpan.FromHours(24);
    private static readonly TimeSpan DetailsLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan ManualRefreshGap = TimeSpan.FromSeconds(30);

    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private readonly ConcurrentDictionary<string, SourceState> _states = new();
    private readonly ConcurrentDictionary<string, (DateTimeOffset At, SportsEvent? Details)> _details = new();
    private volatile IReadOnlyList<SportsEvent> _events = [];
    private DateTimeOffset _lastAttempt = DateTimeOffset.MinValue;

    public DateTimeOffset? RefreshedAt { get; private set; }

    public TimeSpan RefreshInterval => TimeSpan.FromMinutes(Math.Clamp(options().RefreshIntervalMinutes, 1, 1440));

    public void LoadCache()
    {
        var (events, refreshedAt) = store.Load();
        _events = events;
        RefreshedAt = refreshedAt;
    }

    public IReadOnlyList<SportsEvent> GetEvents()
    {
        var now = clock.GetUtcNow();
        var o = options();
        return _events
            .Where(e => e.StartTime is not { } start || start > now - Retention)
            .Select(e => e.AsOf(now))
            .Where(e => EventStatus.IsInPlay(e.Status) ? o.EnableLiveGames : e.Status != EventStatus.Upcoming || o.EnableUpcomingGames)
            .OrderBy(e => e.StartTime ?? DateTimeOffset.MaxValue)
            .ToList();
    }

    public SportsEvent? GetEvent(string id) => GetEvents().FirstOrDefault(e => e.Id == id);

    public IReadOnlyList<SportsEvent> Search(string query)
    {
        var words = query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return GetEvents().Where(e =>
        {
            var text = $"{e.Title} {e.HomeTeam} {e.AwayTeam} {e.League} {e.Sport}";
            return words.All(w => text.Contains(w, StringComparison.OrdinalIgnoreCase));
        }).ToList();
    }

    public IReadOnlyList<SourceState> GetSourceStates() =>
        options().ActiveSources().Select(s => _states.GetValueOrDefault(s.Name) ?? new SourceState(s.Name, false, null, null)).ToList();

    /// <summary>Returns false when a manual refresh is asked for again too soon.</summary>
    public async Task<bool> TryManualRefreshAsync(CancellationToken ct)
    {
        if (clock.GetUtcNow() - _lastAttempt < ManualRefreshGap)
        {
            return false;
        }

        await RefreshAsync(ct).ConfigureAwait(false);
        return true;
    }

    /// <summary>Tries sources in order. If every one fails, the previous listing is kept.</summary>
    public async Task RefreshAsync(CancellationToken ct)
    {
        await _refreshLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            _lastAttempt = clock.GetUtcNow();
            var sources = options().ActiveSources().ToList();
            var answered = sources.Count == 0;
            foreach (var source in sources)
            {
                if (await TryFetchAsync(source, ct).ConfigureAwait(false) is not { } events)
                {
                    continue;
                }

                answered = true;
                if (events.Count > 0)
                {
                    Publish(events, source.Name);
                    return;
                }
            }

            // Nothing configured, or every reachable site agrees nothing is on. Not the same as all of them being down.
            if (answered)
            {
                Publish([], null);
            }
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    public async Task<PlaybackInfo?> GetPlaybackAsync(string id, CancellationToken ct)
    {
        if (GetEvent(id) is not { } item)
        {
            return null;
        }

        var source = options().ActiveSources().FirstOrDefault(s => s.Name == item.SourceName);
        if (source is null)
        {
            return Unavailable("The source for this game is no longer configured.");
        }

        if (item.PlaybackUrl is null)
        {
            item = await GetDetailsAsync(item, source, ct).ConfigureAwait(false) ?? item;
        }

        if (item.PlaybackUrl is null)
        {
            return Unavailable("The source has not published a stream for this game yet.");
        }

        if (!Uri.TryCreate(item.PlaybackUrl, UriKind.Absolute, out var url) || !UrlPolicy.IsAllowed(url, source))
        {
            logger.LogWarning("Playback host {Host} is not allowed for source {Source}", url?.Host, source.Name);
            return Unavailable($"The stream is on {url?.Host ?? "an unreadable address"}, which is not allowed for this source. An administrator can add it under Extra allowed hosts.");
        }

        return StreamTypes.Detect(item.StreamType, item.PlaybackUrl) is { } type
            ? new PlaybackInfo(id, true, type, item.PlaybackUrl, source.Name, null)
            : Unavailable("The stream is in a format Sports Center cannot play.");

        PlaybackInfo Unavailable(string reason) => new(id, false, null, null, item.SourceName, reason);
    }

    private async Task<IReadOnlyList<SportsEvent>?> TryFetchAsync(SourceConfig source, CancellationToken ct)
    {
        var previous = _states.GetValueOrDefault(source.Name);
        try
        {
            var events = await registry.Create(source).GetEventsAsync(ct).ConfigureAwait(false);
            _states[source.Name] = new SourceState(source.Name, false, clock.GetUtcNow(), events.Count == 0 ? "No games listed." : null);
            return events;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // An adapter reads untrusted pages; whatever it throws must not stop the next source.
            logger.LogWarning(ex, "Source {Source} failed", source.Name);
            var message = ex is HttpRequestException or FormatException ? ex.Message : "The site's response could not be read.";
            _states[source.Name] = new SourceState(source.Name, false, previous?.LastSuccess, message);
            return null;
        }
    }

    private void Publish(IReadOnlyList<SportsEvent> events, string? sourceName)
    {
        var unique = events
            .Where(e => e.Title.Length > 0 || e.HomeTeam.Length > 0)
            .Select(e => e with { Id = e.ComputeId(), SourceName = sourceName! })
            .DistinctBy(e => e.Id)
            .ToList();
        var now = clock.GetUtcNow();
        _events = unique;
        RefreshedAt = now;
        _details.Clear();
        foreach (var state in _states.Values)
        {
            _states[state.Name] = state with { Active = state.Name == sourceName };
        }

        try
        {
            store.Replace(unique, now);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not save the listing; it will not survive a restart");
        }

        logger.LogInformation("Listed {Count} games from {Source}", unique.Count, sourceName ?? "no source");
    }

    private async Task<SportsEvent?> GetDetailsAsync(SportsEvent item, SourceConfig source, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (_details.TryGetValue(item.Id, out var cached) && now - cached.At < DetailsLifetime)
        {
            return cached.Details;
        }

        SportsEvent? details = null;
        try
        {
            details = await registry.Create(source).GetEventDetailsAsync(item, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Could not read details for a game from {Source}", source.Name);
        }

        _details[item.Id] = (now, details);
        return details;
    }
}
