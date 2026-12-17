using BrowserHistoryExplorer.Models;

namespace BrowserHistoryExplorer.Tests;

public class ColumnFilterTests
{
    private static readonly HistoryEntry Entry = new(
        visitTime: new DateTime(2026, 12, 17, 7, 5, 0),
        title: "Quarterly Report",
        url: "https://intranet.example/reports/q4",
        visitCount: 12,
        typedCount: 0,
        transition: "Link",
        duration: TimeSpan.FromSeconds(75));

    [Theory]
    [InlineData(HistoryColumn.Title, "", true)]
    [InlineData(HistoryColumn.Title, "REPORT", true)]
    [InlineData(HistoryColumn.Title, "invoice", false)]
    [InlineData(HistoryColumn.Url, "reports/Q4", true)]
    [InlineData(HistoryColumn.Url, "Quarterly", false)]
    [InlineData(HistoryColumn.VisitTime, "2026-12-17 07", true)]
    [InlineData(HistoryColumn.VisitCount, "12", true)]
    [InlineData(HistoryColumn.TypedCount, "12", false)]
    [InlineData(HistoryColumn.Duration, "0:01:15", true)]
    public void Matches_ComparesTheColumnsDisplayedTextIgnoringCase(HistoryColumn column, string text, bool expected)
    {
        var filter = new ColumnFilter { Column = column, Text = text };

        Assert.Equal(expected, filter.Matches(Entry));
    }
}
