using System.IO;
using BrowserHistoryExplorer.Models;
using Microsoft.Data.Sqlite;

namespace BrowserHistoryExplorer.Services;

/// <summary>Reads the visits recorded in a Chrome or Edge "History" SQLite database.</summary>
public static class HistoryReader
{
    private static readonly DateTime ChromeEpoch = new(1601, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly long MaxChromeMicroseconds = (DateTime.MaxValue.Ticks - ChromeEpoch.Ticks) / 10;

    public static List<HistoryEntry> Read(string historyPath)
    {
        // A running browser keeps History locked, so SQLite cannot query it in place.
        // Work on a private copy instead, which also keeps the network I/O to one sequential read.
        var tempDirectory = Directory.CreateTempSubdirectory("BrowserHistoryExplorer-").FullName;
        try
        {
            var localCopy = Path.Combine(tempDirectory, "History");
            CopyShared(historyPath, localCopy);

            // Visits not yet checkpointed into the main file live in the write-ahead log.
            var writeAheadLog = historyPath + "-wal";
            if (File.Exists(writeAheadLog))
            {
                CopyShared(writeAheadLog, localCopy + "-wal");
            }

            return Query(localCopy);
        }
        finally
        {
            DeleteQuietly(tempDirectory);
        }
    }

    private static void CopyShared(string source, string destination)
    {
        // File.Copy can fail with a sharing violation while the browser has the file open for writing.
        using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        input.CopyTo(output);
    }

    private static void DeleteQuietly(string directory)
    {
        // Cleanup must not replace the result (or the real error) of the read itself.
        try
        {
            Directory.Delete(directory, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static List<HistoryEntry> Query(string databasePath)
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            // Read-write so SQLite can replay a copied write-ahead log; pooling off so the copy can be deleted.
            Mode = SqliteOpenMode.ReadWrite,
            Pooling = false,
        }.ToString();

        using var connection = new SqliteConnection(connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT v.visit_time, u.title, u.url, u.visit_count, u.typed_count, v.transition, v.visit_duration
            FROM visits v
            JOIN urls u ON u.id = v.url
            ORDER BY v.visit_time DESC
            """;

        var entries = new List<HistoryEntry>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            entries.Add(new HistoryEntry(
                visitTime: FromChromeTime(reader.GetInt64(0)),
                title: reader.IsDBNull(1) ? "" : reader.GetString(1),
                url: reader.IsDBNull(2) ? "" : reader.GetString(2),
                visitCount: reader.GetInt32(3),
                typedCount: reader.GetInt32(4),
                transition: DescribeTransition(reader.GetInt64(5)),
                duration: FromChromeDuration(reader.IsDBNull(6) ? 0 : reader.GetInt64(6))));
        }

        return entries;
    }

    /// <summary>Chromium timestamps are microseconds since 1601-01-01 UTC.</summary>
    private static DateTime? FromChromeTime(long microseconds) =>
        microseconds > 0 && microseconds <= MaxChromeMicroseconds
            ? ChromeEpoch.AddTicks(microseconds * 10).ToLocalTime()
            : null;

    private static TimeSpan FromChromeDuration(long microseconds) =>
        microseconds > 0 && microseconds <= TimeSpan.MaxValue.Ticks / 10
            ? TimeSpan.FromTicks(microseconds * 10)
            : TimeSpan.Zero;

    /// <summary>The low byte of a transition is its core type; the higher bits are qualifier flags.</summary>
    private static string DescribeTransition(long transition) => (transition & 0xFF) switch
    {
        0 => "Link",
        1 => "Typed",
        2 => "Bookmark",
        3 => "Subframe",
        4 => "Manual subframe",
        5 => "Generated",
        6 => "Start page",
        7 => "Form submit",
        8 => "Reload",
        9 => "Keyword",
        10 => "Keyword generated",
        var other => $"Other ({other})",
    };
}
