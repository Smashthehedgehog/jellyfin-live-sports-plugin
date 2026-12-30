using System.Collections.Concurrent;
using Microsoft.Extensions.Logging.Abstractions;
using SportsCenter.Core;
using SportsCenter.Sources;

namespace SportsCenter.Tests;

internal sealed class FakeClock(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}

/// <summary>Serves saved pages by URL. A URL with no page fails like a site that is down.</summary>
internal sealed class FakeFetcher : IPageFetcher
{
    public ConcurrentDictionary<string, string> Pages { get; } = new();

    public List<string> Requests { get; } = [];

    public Task<string> GetAsync(Uri url, SourceConfig source, CancellationToken cancellationToken)
    {
        Requests.Add(url.AbsoluteUri);
        return Pages.TryGetValue(url.AbsoluteUri, out var page)
            ? Task.FromResult(page)
            : throw new HttpRequestException("The site answered HTTP 503.");
    }
}

internal sealed class Bench : IDisposable
{
    public const string Primary = "https://primary.test/";
    public const string Second = "https://second.test/";
    public const string Third = "https://third.test/";

    private readonly string _dir = Directory.CreateTempSubdirectory("sports").FullName;

    public Bench()
    {
        Service = NewService();
    }

    public FakeClock Clock { get; } = new(new DateTimeOffset(2026, 1, 11, 1, 30, 0, TimeSpan.Zero));

    public FakeFetcher Web { get; } = new();

    public SportsOptions Options { get; } = new()
    {
        Sources = new[] { Primary, Second, Third }.Select((u, i) => new SourceConfig { Name = $"S{i + 1}", BaseUrl = u, Adapter = "json-feed" }).ToArray(),
    };

    public SportsService Service { get; }

    public string DatabasePath => Path.Combine(_dir, "events.db");

    public static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", name));

    public static string Feed(params string[] events) => $"{{\"events\":[{string.Join(',', events)}]}}";

    public static string Game(string home, string status = "live", string start = "2026-01-11T01:00:00Z", string extra = "") =>
        $$"""{"homeTeam":"{{home}}","awayTeam":"Visitors","league":"L","sport":"Soccer","startTime":"{{start}}","status":"{{status}}"{{extra}}}""";

    /// <summary>A second service on the same database, as after a restart.</summary>
    public SportsService NewService() => new(
        () => Options, new SourceRegistry(Web, Clock), new EventStore(DatabasePath), Clock, NullLogger<SportsService>.Instance);

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, true);
    }
}
