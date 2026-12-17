using System.Globalization;

namespace BrowserHistoryExplorer.Models;

public enum HistoryColumn
{
    VisitTime,
    Title,
    Url,
    VisitCount,
    TypedCount,
    Transition,
    Duration,
}

/// <summary>A single page visit, with the text shown in (and filtered against) each grid column.</summary>
public sealed class HistoryEntry
{
    public HistoryEntry(DateTime? visitTime, string title, string url, int visitCount, int typedCount, string transition, TimeSpan duration)
    {
        VisitTime = visitTime;
        VisitTimeText = visitTime?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) ?? "";
        Title = title;
        Url = url;
        VisitCount = visitCount;
        TypedCount = typedCount;
        Transition = transition;
        Duration = duration;
        DurationText = duration > TimeSpan.Zero
            ? $"{(int)duration.TotalHours}:{duration.Minutes:00}:{duration.Seconds:00}"
            : "";
    }

    /// <summary>Local time of the visit, or null when the stored timestamp is missing or invalid.</summary>
    public DateTime? VisitTime { get; }
    public string VisitTimeText { get; }
    public string Title { get; }
    public string Url { get; }
    public int VisitCount { get; }
    public int TypedCount { get; }
    public string Transition { get; }
    public TimeSpan Duration { get; }
    public string DurationText { get; }

    public string GetText(HistoryColumn column) => column switch
    {
        HistoryColumn.VisitTime => VisitTimeText,
        HistoryColumn.Title => Title,
        HistoryColumn.Url => Url,
        HistoryColumn.VisitCount => VisitCount.ToString(CultureInfo.InvariantCulture),
        HistoryColumn.TypedCount => TypedCount.ToString(CultureInfo.InvariantCulture),
        HistoryColumn.Transition => Transition,
        HistoryColumn.Duration => DurationText,
        _ => throw new ArgumentOutOfRangeException(nameof(column), column, null),
    };
}
