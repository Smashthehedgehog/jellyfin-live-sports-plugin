using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace SportsCenter.Core;

/// <summary>Keeps the last good listing in SQLite so games survive a restart or a site outage.</summary>
public sealed class EventStore
{
    private readonly string _path;

    /// <summary>Does no file access: this runs while Jellyfin starts, where an exception would stop the whole server.</summary>
    public EventStore(string databasePath) => _path = databasePath;

    public (List<SportsEvent> Events, DateTimeOffset? RefreshedAt) Load()
    {
        using var db = Open();
        using var command = db.CreateCommand();
        command.CommandText = "SELECT json FROM events";
        var events = new List<SportsEvent>();
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                events.Add(JsonSerializer.Deserialize<SportsEvent>(reader.GetString(0))!);
            }
        }

        command.CommandText = "SELECT value FROM meta WHERE key = 'refreshed_at'";
        var refreshed = command.ExecuteScalar() as string;
        return (events, refreshed is null ? null : DateTimeOffset.Parse(refreshed, CultureInfo.InvariantCulture));
    }

    public void Replace(IEnumerable<SportsEvent> events, DateTimeOffset refreshedAt)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        Execute(db, "DELETE FROM events");
        foreach (var item in events)
        {
            Execute(db, "INSERT INTO events VALUES ($a, $b)", item.Id, JsonSerializer.Serialize(item));
        }

        Execute(db, "INSERT OR REPLACE INTO meta VALUES ($a, $b)", "refreshed_at", refreshedAt.ToString("O"));
        transaction.Commit();
    }

    private static void Execute(SqliteConnection db, string sql, string? a = null, string? b = null)
    {
        using var command = db.CreateCommand();
        command.CommandText = sql;
        if (a is not null)
        {
            command.Parameters.AddWithValue("$a", a);
            command.Parameters.AddWithValue("$b", b);
        }

        command.ExecuteNonQuery();
    }

    private SqliteConnection Open()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = _path }.ToString());
        try
        {
            db.Open();
            Execute(db, "CREATE TABLE IF NOT EXISTS events (id TEXT PRIMARY KEY, json TEXT NOT NULL)");
            Execute(db, "CREATE TABLE IF NOT EXISTS meta (key TEXT PRIMARY KEY, value TEXT NOT NULL)");
            return db;
        }
        catch
        {
            db.Dispose();
            throw;
        }
    }
}
