using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Threading;
using System.Windows.Xps.Packaging;
using System.Xml.Linq;
using BrowserHistoryExplorer.Models;
using BrowserHistoryExplorer.Services;

namespace BrowserHistoryExplorer.Tests;

public sealed class HistoryPrintingTests
{
    [Fact]
    public void SelectEntries_AllIgnoresFiltersAndSelection()
    {
        var first = Entry("first");
        var second = Entry("second");
        Assert.Equal([second, first], HistoryPrinting.SelectEntries(
            HistoryPrintScope.All, [second, first], [first], []));
    }

    [Fact]
    public void SelectEntries_FilteredIncludesAllMatchingRowsNotJustSelection()
    {
        var first = Entry("first");
        var second = Entry("second");
        Assert.Equal([second, first], HistoryPrinting.SelectEntries(
            HistoryPrintScope.Filtered, [first, second, Entry("hidden")], [second, first], [first]));
    }

    [Fact]
    public void SelectEntries_SelectedUsesDisplayOrderAndExcludesHiddenRows()
    {
        var first = Entry("first");
        var second = Entry("second");
        var hidden = Entry("hidden");
        Assert.Equal([second, first], HistoryPrinting.SelectEntries(
            HistoryPrintScope.Selected, [hidden, first, second], [second, first], [first, hidden, second]));
        Assert.Empty(HistoryPrinting.SelectEntries(HistoryPrintScope.Selected, [first], [first], []));
    }

    [Fact]
    public void Window_UsesFullRowMultiselectionAndAllThreePrintScopesWithColumnFiltering()
    {
        RunSta(() =>
        {
            var window = new MainWindow();
            try
            {
                var grid = (DataGrid)window.FindName("HistoryGrid");
                var scopes = (ComboBox)window.FindName("PrintScopeBox");
                Assert.Equal(DataGridSelectionMode.Extended, grid.SelectionMode);
                Assert.Equal(DataGridSelectionUnit.FullRow, grid.SelectionUnit);
                Assert.Equal(Enum.GetValues<HistoryPrintScope>(),
                    scopes.Items.Cast<ComboBoxItem>().Select(item => (HistoryPrintScope)item.Tag));
                Assert.NotNull(window.FindName("OpenFileButton"));
                var entries = new List<HistoryEntry> { Entry("keep-one"), Entry("hide"), Entry("keep-two") };
                typeof(MainWindow).GetMethod("ShowEntries", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(window, [entries]);
                var titleFilter = grid.Columns.Select(column => column.Header).OfType<ColumnFilter>()
                    .Single(filter => filter.Column == HistoryColumn.Title);
                titleFilter.Text = "keep";
                typeof(MainWindow).GetMethod("ApplyFilters", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(window, null);
                grid.SelectedItems.Add(entries[2]);
                grid.SelectedItems.Add(entries[0]);

                var printed = HistoryPrinting.SelectEntries(HistoryPrintScope.Selected,
                    entries, ((ListCollectionView)grid.ItemsSource).Cast<HistoryEntry>(),
                    grid.SelectedItems.Cast<HistoryEntry>());
                Assert.Equal([entries[0], entries[2]], printed);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void Window_PrintIntentFollowsFiltersSelectionAndExplicitClearing()
    {
        RunSta(() =>
        {
            var window = new MainWindow();
            try
            {
                var grid = (DataGrid)window.FindName("HistoryGrid");
                var scopes = (ComboBox)window.FindName("PrintScopeBox");
                var entries = new List<HistoryEntry>
                {
                    Entry("keep-one"), Entry("hide"), Entry("keep-two"), Entry("keep-three"),
                };
                typeof(MainWindow).GetMethod("ShowEntries", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(window, [entries]);
                var titleFilter = grid.Columns.Select(column => column.Header).OfType<ColumnFilter>()
                    .Single(filter => filter.Column == HistoryColumn.Title);
                var refresh = typeof(MainWindow).GetMethod("ApplyFilters", BindingFlags.Instance | BindingFlags.NonPublic)!;
                HistoryPrintScope Scope() => (HistoryPrintScope)((ComboBoxItem)scopes.SelectedItem).Tag;

                Assert.Equal(HistoryPrintScope.All, Scope());
                titleFilter.Text = "keep";
                Assert.Equal(HistoryPrintScope.Filtered, Scope());
                refresh.Invoke(window, null);
                Assert.Equal(HistoryPrintScope.Filtered, Scope());

                grid.SelectedItems.Add(entries[0]);
                grid.SelectedItems.Add(entries[3]);
                Assert.Equal(HistoryPrintScope.Selected, Scope());
                Assert.Equal(2, grid.SelectedItems.Count);
                grid.SelectedItems.Remove(entries[0]);
                Assert.Equal(HistoryPrintScope.Selected, Scope());
                grid.SelectedItems.Clear();
                Assert.Equal(HistoryPrintScope.All, Scope());
                Assert.Equal("keep", titleFilter.Text);

                grid.SelectedItems.Add(entries[2]);
                titleFilter.Text = "keep-";
                Assert.Equal(HistoryPrintScope.Filtered, Scope());
                refresh.Invoke(window, null);
                Assert.Equal(HistoryPrintScope.Filtered, Scope());

                grid.UnselectAll();
                grid.SelectedItems.Add(entries[0]);
                grid.SelectedItems.Add(entries[2]);
                Assert.Equal(HistoryPrintScope.Selected, Scope());
                ((Button)window.FindName("ClearSelectionButton")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Assert.Equal(HistoryPrintScope.All, Scope());
                Assert.Empty(grid.SelectedItems);

                titleFilter.Text = "keep";
                grid.SelectedItems.Add(entries[0]);
                ((Button)window.FindName("ClearFiltersButton")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Assert.Equal(HistoryPrintScope.All, Scope());
                Assert.Equal("", titleFilter.Text);

                titleFilter.Text = "hide";
                titleFilter.Text = "";
                Assert.Equal(HistoryPrintScope.All, Scope());
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void Window_ManualPrintScopeIsPreservedWhenPendingFiltersRefresh()
    {
        RunSta(() =>
        {
            var window = new MainWindow();
            try
            {
                var grid = (DataGrid)window.FindName("HistoryGrid");
                var scopes = (ComboBox)window.FindName("PrintScopeBox");
                typeof(MainWindow).GetMethod("ShowEntries", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(window, [new List<HistoryEntry> { Entry("keep"), Entry("hide") }]);
                var filter = (ColumnFilter)grid.Columns[1].Header;
                filter.Text = "keep";
                scopes.SelectedIndex = 0;
                typeof(MainWindow).GetMethod("ApplyFilters", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(window, null);
                Assert.Equal(HistoryPrintScope.All, ((ComboBoxItem)scopes.SelectedItem).Tag);
                Assert.Single(grid.Items.Cast<HistoryEntry>());
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void CreateDocument_PrintsAllFieldsAndPaginatesLongContentThroughTheLastVisit()
    {
        RunSta(() =>
        {
            var entries = Enumerable.Range(0, 40).Select(i => Entry($"VisitMarker{i:D3}")).ToList();
            entries.Insert(0, Entry("LongTitleStart " + new string('x', 12000) + " LongTitleEnd",
                "https://example.test/UrlStart" + new string('y', 12000) + "UrlEnd"));
            var document = HistoryPrinting.CreateDocument("Saved History source", "Entire history", entries, new Size(600, 800));
            var text = new TextRange(document.ContentStart, document.ContentEnd).Text;
            foreach (var field in new[] { "Saved History source", "41 visits", "Visit Time:", "Title:", "URL:",
                "Visit Count: 12", "Typed Count: 3", "Transition: Typed", "Duration: 0:01:15" })
            {
                Assert.Contains(field, text);
            }

            var paginator = ((IDocumentPaginatorSource)document).DocumentPaginator;
            paginator.ComputePageCount();
            Assert.True(paginator.PageCount > 1);
            var path = Path.Combine(Path.GetTempPath(), $"BrowserHistoryExplorerPrint-{Guid.NewGuid():N}.xps");
            try
            {
                using (var xps = new XpsDocument(path, FileAccess.ReadWrite))
                {
                    XpsDocument.CreateXpsDocumentWriter(xps).Write(paginator);
                }

                using var archive = ZipFile.OpenRead(path);
                var pages = archive.Entries.Where(entry => entry.FullName.EndsWith(".fpage", StringComparison.OrdinalIgnoreCase)).ToList();
                Assert.Equal(paginator.PageCount, pages.Count);
                var printedText = string.Concat(pages.SelectMany(page =>
                {
                    using var stream = page.Open();
                    return XDocument.Load(stream).Descendants()
                        .Where(element => element.Name.LocalName == "Glyphs")
                        .Select(element => (string?)element.Attribute("UnicodeString") ?? "").ToArray();
                }));
                foreach (var marker in new[] { "LongTitleStart", "LongTitleEnd", "UrlStart", "UrlEnd", "VisitMarker039" })
                {
                    Assert.Contains(marker, printedText);
                }
            }
            finally
            {
                File.Delete(path);
            }
        });
    }

    private static HistoryEntry Entry(string title, string url = "https://example.test/") =>
        new(new DateTime(2026, 12, 17, 8, 0, 0), title, url, 12, 3, "Typed", TimeSpan.FromSeconds(75));

    private static void RunSta(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { error = ex; }
            finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null)
        {
            ExceptionDispatchInfo.Capture(error).Throw();
        }
    }
}
