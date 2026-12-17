using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using BrowserHistoryExplorer.Models;

namespace BrowserHistoryExplorer.Services;

public enum HistoryPrintScope
{
    All,
    Filtered,
    Selected,
}

public static class HistoryPrinting
{
    public static List<HistoryEntry> SelectEntries(
        HistoryPrintScope scope,
        IEnumerable<HistoryEntry> all,
        IEnumerable<HistoryEntry> filtered,
        IEnumerable<HistoryEntry> selected) => scope switch
        {
            HistoryPrintScope.All => all.ToList(),
            HistoryPrintScope.Filtered => filtered.ToList(),
            HistoryPrintScope.Selected => SelectInDisplayOrder(filtered, selected),
            _ => throw new ArgumentOutOfRangeException(nameof(scope)),
        };

    private static List<HistoryEntry> SelectInDisplayOrder(
        IEnumerable<HistoryEntry> filtered, IEnumerable<HistoryEntry> selected)
    {
        var selection = selected.ToHashSet();
        return filtered.Where(selection.Contains).ToList();
    }

    public static FlowDocument CreateDocument(
        string source, string scope, IReadOnlyList<HistoryEntry> entries, Size pageSize)
    {
        var document = new FlowDocument
        {
            PageWidth = pageSize.Width,
            PageHeight = pageSize.Height,
            PagePadding = new Thickness(30),
            ColumnWidth = double.PositiveInfinity,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 10,
        };
        document.Blocks.Add(new Paragraph(new Run("Browser History Explorer"))
        {
            FontSize = 18,
            FontWeight = FontWeights.Bold,
        });
        document.Blocks.Add(new Paragraph(new Run(
            $"{source}\n{scope} - {entries.Count:N0} visits\nPrinted {DateTime.Now:yyyy-MM-dd HH:mm:ss}; visit times are local.")));

        // Flowing paragraphs paginate long titles and URLs instead of clipping grid cells.
        for (var index = 0; index < entries.Count; index++)
        {
            var entry = entries[index];
            var section = new Section { Margin = new Thickness(0, 0, 0, 12) };
            section.Blocks.Add(new Paragraph(new Run($"{index + 1}. Visit Time: {entry.VisitTimeText}"))
            {
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 2),
            });
            section.Blocks.Add(new Paragraph(new Run($"Title: {entry.Title}"))
            {
                Margin = new Thickness(0, 0, 0, 2),
            });
            section.Blocks.Add(new Paragraph(new Run($"URL: {entry.Url}"))
            {
                Margin = new Thickness(0, 0, 0, 2),
            });
            section.Blocks.Add(new Paragraph(new Run(
                $"Visit Count: {entry.VisitCount}    Typed Count: {entry.TypedCount}    Transition: {entry.Transition}    Duration: {entry.DurationText}"))
            {
                Margin = new Thickness(0),
            });
            document.Blocks.Add(section);
        }

        return document;
    }
}
