using Microsoft.Extensions.Logging.Abstractions;
using SportsCenter.Core;
using SportsCenter.Sources;

namespace SportsCenter.Api;

/// <summary>Reads one site through the same code the plugin uses and prints the result. Needs no Jellyfin.</summary>
public static class SourceCheck
{
    private const string Usage = "Usage: check <url> [adapter] [--allow host,host] [--private]";

    public static async Task<int> RunAsync(string[] args, IPageFetcher fetcher, TextWriter output)
    {
        var source = new SourceConfig { Name = "check" };
        var words = new List<string>();
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--private")
            {
                source.AllowPrivateNetwork = true;
            }
            else if (args[i] == "--allow" && i + 1 < args.Length)
            {
                source.AllowedHosts = args[++i].Split(',');
            }
            else
            {
                words.Add(args[i]);
            }
        }

        if (words.Count is 0 or > 2 || words.Any(w => w.StartsWith('-')) || !Uri.TryCreate(words[0], UriKind.Absolute, out _))
        {
            await output.WriteLineAsync(Usage);
            return 2;
        }

        source.BaseUrl = words[0];
        source.Adapter = words.ElementAtOrDefault(1) ?? source.Adapter;
        var scratch = Directory.CreateTempSubdirectory("sports-check");
        try
        {
            var options = new SportsOptions { Sources = [source] };
            var service = new SportsService(
                () => options,
                new SourceRegistry(fetcher, TimeProvider.System),
                new EventStore(Path.Combine(scratch.FullName, "events.db")),
                TimeProvider.System,
                NullLogger<SportsService>.Instance);
            await service.RefreshAsync(CancellationToken.None);

            var games = service.GetEvents();
            await output.WriteLineAsync($"{source.BaseUrl} read with {source.Adapter}: {games.Count} games");
            if (service.GetSourceStates()[0].LastError is { } error)
            {
                await output.WriteLineAsync($"Problem: {error}");
            }

            foreach (var game in games)
            {
                var name = game.HomeTeam.Length > 0 ? $"{game.AwayTeam} at {game.HomeTeam}" : game.Title;
                await output.WriteLineAsync($"\n[{game.Status}] {name}  ({game.Category}, {game.StartTime?.ToString("u") ?? "no start time"})");
                if (game.Status is EventStatus.Upcoming or EventStatus.Finished)
                {
                    continue;
                }

                var play = await service.GetPlaybackAsync(game.Id, CancellationToken.None);
                await output.WriteLineAsync(play!.PlaybackAvailable ? $"  plays: {play.StreamType} {play.PlaybackUrl}" : $"  no stream: {play.Reason}");
            }

            return games.Count > 0 ? 0 : 1;
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            scratch.Delete(true);
        }
    }
}
