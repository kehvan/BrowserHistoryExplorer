using System.IO;
using System.Security.Cryptography;
using BrowserHistoryExplorer.Models;
using BrowserHistoryExplorer.Services;
using Microsoft.Data.Sqlite;

namespace BrowserHistoryExplorer.Tests;

public sealed class HistoryReaderTests : IDisposable
{
    // Chromium counts microseconds from 1601-01-01; this is the Unix epoch on that scale.
    private const long UnixEpochInChromeTime = 11_644_473_600_000_000;

    private readonly string _directory = Directory.CreateTempSubdirectory("BrowserHistoryExplorerTests-").FullName;

    private string HistoryPath => Path.Combine(_directory, "History");

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void Read_OpensARenamedReadOnlySavedCopyWithoutChangingIt()
    {
        using (var browser = OpenHistory())
        {
            InsertVisit(browser);
        }

        var savedPath = Path.Combine(_directory, "Saved Chrome history.sqlite");
        File.Copy(HistoryPath, savedPath);
        var before = SHA256.HashData(File.ReadAllBytes(savedPath));
        File.SetAttributes(savedPath, FileAttributes.ReadOnly);
        try
        {
            Assert.Single(HistoryReader.Read(savedPath));
            Assert.Equal(before, SHA256.HashData(File.ReadAllBytes(savedPath)));
        }
        finally
        {
            File.SetAttributes(savedPath, FileAttributes.Normal);
        }
    }

    [Fact]
    public void Read_ReturnsEveryVisitNewestFirstWithItsPageDetails()
    {
        var oldest = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
        var middle = new DateTimeOffset(2026, 12, 2, 9, 30, 0, TimeSpan.Zero);
        var newest = new DateTimeOffset(2026, 12, 3, 17, 45, 10, TimeSpan.Zero);

        using (var browser = OpenHistory())
        {
            Execute(browser, $"""
                INSERT INTO urls(id, url, title, visit_count, typed_count, last_visit_time) VALUES
                    (1, 'https://example.com/', 'Example', 2, 1, 0),
                    (2, 'https://contoso.com/docs', NULL, 1, 0, 0);
                INSERT INTO visits(url, visit_time, transition, visit_duration) VALUES
                    (2, {ChromeTime(middle)}, 0, 0),
                    (1, {ChromeTime(oldest)}, {unchecked((int)0x80000001)}, 3725000000),
                    (1, {ChromeTime(newest)}, 8, 0);
                """);
        }

        var entries = HistoryReader.Read(HistoryPath);

        Assert.Equal(
            [newest.LocalDateTime, middle.LocalDateTime, oldest.LocalDateTime],
            entries.Select(entry => entry.VisitTime));

        var first = entries[2];
        Assert.Equal("Example", first.Title);
        Assert.Equal("https://example.com/", first.Url);
        Assert.Equal(2, first.VisitCount);
        Assert.Equal(1, first.TypedCount);
        Assert.Equal("Typed", first.Transition);
        Assert.Equal("1:02:05", first.DurationText);

        Assert.Equal("", entries[1].Title);
        Assert.Equal("Reload", entries[0].Transition);
    }

    [Fact]
    public void Read_SucceedsWhileTheBrowserHoldsAnExclusiveLock()
    {
        using var browser = OpenHistory();
        InsertVisit(browser);
        Execute(browser, "PRAGMA locking_mode=EXCLUSIVE; BEGIN EXCLUSIVE;");

        var entries = HistoryReader.Read(HistoryPath);

        Assert.Single(entries);
    }

    [Fact]
    public void Read_IncludesVisitsStillInTheWriteAheadLog()
    {
        using var browser = OpenHistory(journalMode: "WAL");
        InsertVisit(browser);
        Assert.True(File.Exists(HistoryPath + "-wal"));

        var entries = HistoryReader.Read(HistoryPath);

        Assert.Single(entries);
    }

    [Fact]
    public void Read_LeavesNoCopyOfTheHistoryBehind()
    {
        using (var browser = OpenHistory())
        {
            InsertVisit(browser);
        }

        var before = TempCopies();
        HistoryReader.Read(HistoryPath);

        Assert.Equal(before, TempCopies());

        static string[] TempCopies() => Directory.GetDirectories(Path.GetTempPath(), "BrowserHistoryExplorer-*");
    }

    private SqliteConnection OpenHistory(string journalMode = "DELETE")
    {
        var connectionString = new SqliteConnectionStringBuilder { DataSource = HistoryPath, Pooling = false }.ToString();
        var connection = new SqliteConnection(connectionString);
        connection.Open();
        Execute(connection, $"""
            PRAGMA journal_mode={journalMode};
            CREATE TABLE urls(
                id INTEGER PRIMARY KEY AUTOINCREMENT, url LONGVARCHAR, title LONGVARCHAR,
                visit_count INTEGER DEFAULT 0 NOT NULL, typed_count INTEGER DEFAULT 0 NOT NULL,
                last_visit_time INTEGER NOT NULL, hidden INTEGER DEFAULT 0 NOT NULL);
            CREATE TABLE visits(
                id INTEGER PRIMARY KEY AUTOINCREMENT, url INTEGER NOT NULL, visit_time INTEGER NOT NULL,
                from_visit INTEGER, transition INTEGER DEFAULT 0 NOT NULL, segment_id INTEGER,
                visit_duration INTEGER DEFAULT 0 NOT NULL);
            """);
        return connection;
    }

    private static void InsertVisit(SqliteConnection connection) =>
        Execute(connection, $"""
            INSERT INTO urls(id, url, title, last_visit_time) VALUES (1, 'https://example.com/', 'Example', 0);
            INSERT INTO visits(url, visit_time) VALUES (1, {ChromeTime(DateTimeOffset.UtcNow)});
            """);

    private static void Execute(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static long ChromeTime(DateTimeOffset time) =>
        UnixEpochInChromeTime + time.ToUnixTimeMilliseconds() * 1000;
}
