using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Threading;
using BrowserHistoryExplorer.Models;
using BrowserHistoryExplorer.Services;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;

namespace BrowserHistoryExplorer;

public partial class MainWindow : Window
{
    private readonly List<ColumnFilter> _filters;
    private readonly DispatcherTimer _filterTimer;
    private ListCollectionView? _view;
    private int _totalCount;
    private List<HistoryEntry> _entries = [];
    private List<string> _domainUsers = [];
    private string _loadedSource = "";
    private string? _profileDevice;
    private int _profileRequest;
    private bool _busy;
    private bool _loadingProfiles;
    private bool _updatingGrid;
    private HelpWindow? _helpWindow;

    public MainWindow()
    {
        InitializeComponent();

        BrowserBox.ItemsSource = Browser.All;
        BrowserBox.SelectedIndex = 0;

        // Re-filtering a large history on every keystroke is sluggish, so wait for a pause in typing.
        _filterTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _filterTimer.Tick += (_, _) => ApplyFilters();

        _filters = HistoryGrid.Columns.Select(column => column.Header).OfType<ColumnFilter>().ToList();
        foreach (var filter in _filters)
        {
            filter.PropertyChanged += (_, _) =>
            {
                SetPrintScope(_filters.Any(item => item.Text.Length > 0)
                    ? HistoryPrintScope.Filtered : HistoryPrintScope.All);
                _filterTimer.Stop();
                _filterTimer.Start();
            };
        }
    }

    private void HistoryGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_updatingGrid)
        {
            SetPrintScope(HistoryGrid.SelectedItems.Count > 0
                ? HistoryPrintScope.Selected : HistoryPrintScope.All);
        }
    }

    private void SetPrintScope(HistoryPrintScope scope)
    {
        PrintScopeBox.SelectedItem = PrintScopeBox.Items.Cast<ComboBoxItem>()
            .Single(item => item.Tag is HistoryPrintScope value && value == scope);
    }

    private void ClearSelectionButton_Click(object sender, RoutedEventArgs e)
    {
        HistoryGrid.UnselectAll();
        SetPrintScope(HistoryPrintScope.All);
    }

    private void Help_Executed(object sender, ExecutedRoutedEventArgs e)
    {
        if (_helpWindow is null)
        {
            _helpWindow = new HelpWindow { Owner = this };
            _helpWindow.Closed += (_, _) => _helpWindow = null;
            _helpWindow.Show();
        }
        else
        {
            _helpWindow.Activate();
        }
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        SetBusy(true, "Loading devices and users from Active Directory…");
        try
        {
            var (devices, users) = await Task.Run(() =>
                (ActiveDirectoryService.GetComputerNames(), ActiveDirectoryService.GetUserLoginNames()));

            DeviceBox.ItemsSource = devices;
            _domainUsers = users;
            UserBox.ItemsSource = _domainUsers;
            StatusText.Text = $"Found {devices.Count:N0} devices and {users.Count:N0} users in Active Directory.";
        }
        catch (Exception ex)
        {
            // Directory failures surface as unrelated COM, LDAP and AD exception types; none should end the app.
            StatusText.Text = $"Active Directory lookup failed: {ex.Message.Trim()} Device and user names can still be typed in.";
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void DeviceBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DeviceBox.SelectedItem is string device)
        {
            await RefreshDeviceUsersAsync(device);
        }
    }

    private async void DeviceBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        await RefreshDeviceUsersAsync(DeviceBox.Text.Trim());
    }

    private async Task RefreshDeviceUsersAsync(string device)
    {
        if (_busy || string.Equals(device, _profileDevice, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var request = ++_profileRequest;
        _profileDevice = device;
        UserBox.ItemsSource = null;
        UserBox.Text = "";
        if (device.Length == 0)
        {
            _loadingProfiles = false;
            UserBox.ItemsSource = _domainUsers;
            UpdateControls();
            StatusText.Text = "Showing all Active Directory users.";
            return;
        }

        _loadingProfiles = true;
        UpdateControls();
        StatusText.Text = $"Finding user profiles on {device}...";
        try
        {
            var profiles = await Task.Run(() => DeviceProfileService.GetProfiles(device));
            if (request != _profileRequest)
            {
                return;
            }

            UserBox.ItemsSource = profiles;
            StatusText.Text = $"Found {profiles.Count:N0} user profiles on {device}. Select a user or type a profile folder name.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            if (request != _profileRequest)
            {
                return;
            }

            _profileDevice = null;
            StatusText.Text = $"Could not list profiles on {device}: {ex.Message} You can still type a profile folder name.";
            ShowWarning(StatusText.Text);
        }
        finally
        {
            if (request == _profileRequest)
            {
                _loadingProfiles = false;
                UpdateControls();
            }
        }
    }

    private async void LoadButton_Click(object sender, RoutedEventArgs e)
    {
        var browser = (Browser)BrowserBox.SelectedItem;
        var device = DeviceBox.Text.Trim();
        var user = UserBox.Text.Trim();

        string path;
        try
        {
            path = HistoryLocation.GetHistoryPath(device, user, browser);
        }
        catch (ArgumentException ex)
        {
            ShowWarning(ex.Message);
            return;
        }

        await LoadHistoryAsync(path, $"{browser.Name} history of {user} on {device}");
    }

    private async void OpenFileButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Open Chrome or Edge History file",
            Filter = "All files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false,
        };
        if (dialog.ShowDialog(this) == true)
        {
            await LoadHistoryAsync(dialog.FileName, dialog.FileName);
        }
    }

    private async Task LoadHistoryAsync(string path, string source)
    {
        SetBusy(true, $"Reading {path}");
        try
        {
            var entries = await Task.Run(() => HistoryReader.Read(path));
            ShowEntries(entries);
            _loadedSource = source;
            StatusText.Text = source;
            StatusText.ToolTip = source;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SqliteException)
        {
            // Never leave the previous device's history on screen under the new selection.
            ShowEntries([]);
            _loadedSource = "";
            StatusText.ToolTip = null;
            StatusText.Text = "The history could not be loaded.";
            ShowWarning(ex switch
            {
                FileNotFoundException or DirectoryNotFoundException =>
                    $"The History file was not found.\n\n{path}",
                UnauthorizedAccessException =>
                    $"Access was denied. Check your permissions for this file. Remote device access requires administrator rights.\n\n{path}",
                SqliteException =>
                    $"The History file could not be read as a SQLite database.\n\n{ex.Message}",
                _ => $"The history could not be read.\n\n{path}\n\n{ex.Message}",
            });
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void PrintButton_Click(object sender, RoutedEventArgs e)
    {
        var selected = HistoryGrid.SelectedItems.Cast<HistoryEntry>().ToList();
        if (_filterTimer.IsEnabled)
        {
            ApplyFilters();
        }
        if (_view is null || PrintScopeBox.SelectedItem is not ComboBoxItem { Tag: HistoryPrintScope scope } option)
        {
            ShowWarning("Load a History file before printing.");
            return;
        }

        IEnumerable<HistoryEntry> allEntries = _entries;
        if (scope == HistoryPrintScope.All)
        {
            var all = new ListCollectionView(_entries);
            using (all.DeferRefresh())
            {
                foreach (var sort in _view.SortDescriptions)
                {
                    all.SortDescriptions.Add(sort);
                }
            }
            allEntries = all.Cast<HistoryEntry>();
        }

        var entries = HistoryPrinting.SelectEntries(
            scope, allEntries, _view.Cast<HistoryEntry>(), selected);
        if (entries.Count == 0)
        {
            ShowWarning(scope == HistoryPrintScope.Selected
                ? "Select one or more rows in the grid to print."
                : "There are no visits to print for this scope.");
            return;
        }

        try
        {
            var dialog = new PrintDialog();
            if (dialog.ShowDialog() != true)
            {
                return;
            }

            SetBusy(true, $"Preparing {entries.Count:N0} visits for printing...");
            var document = HistoryPrinting.CreateDocument(
                _loadedSource, option.Content?.ToString() ?? scope.ToString(), entries,
                new Size(dialog.PrintableAreaWidth, dialog.PrintableAreaHeight));
            dialog.PrintDocument(((IDocumentPaginatorSource)document).DocumentPaginator, "Browser History Explorer");
            StatusText.Text = $"Submitted {entries.Count:N0} visits to the printer.";
        }
        catch (Exception ex) when (ex is System.Printing.PrintSystemException or IOException
            or UnauthorizedAccessException or InvalidOperationException)
        {
            StatusText.Text = "Printing failed.";
            ShowWarning($"The history could not be printed.\n\n{ex.Message}");
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void ClearFiltersButton_Click(object sender, RoutedEventArgs e)
    {
        foreach (var filter in _filters)
        {
            filter.Text = "";
        }

        ApplyFilters();
        SetPrintScope(HistoryPrintScope.All);
    }

    private void ShowEntries(List<HistoryEntry> entries)
    {
        _entries = entries;
        _totalCount = entries.Count;
        _view = new ListCollectionView(entries)
        {
            Filter = item => _filters.TrueForAll(filter => filter.Matches((HistoryEntry)item)),
        };
        _updatingGrid = true;
        try
        {
            HistoryGrid.ItemsSource = _view;
        }
        finally
        {
            _updatingGrid = false;
        }
        SetPrintScope(_filters.Any(filter => filter.Text.Length > 0)
            ? HistoryPrintScope.Filtered : HistoryPrintScope.All);
        UpdateCount();
    }

    private void ApplyFilters()
    {
        _filterTimer.Stop();
        _updatingGrid = true;
        try
        {
            _view?.Refresh();
        }
        finally
        {
            _updatingGrid = false;
        }
        UpdateCount();
    }

    private void UpdateCount() =>
        CountText.Text = _view is null ? "" : $"Showing {_view.Count:N0} of {_totalCount:N0} visits";

    private void SetBusy(bool busy, string? status = null)
    {
        _busy = busy;
        UpdateControls();
        BusyIndicator.IsIndeterminate = busy;
        BusyIndicator.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        if (status is not null)
        {
            StatusText.Text = status;
        }
    }

    private void UpdateControls()
    {
        LoadButton.IsEnabled = !_busy && !_loadingProfiles;
        UserBox.IsEnabled = !_busy && !_loadingProfiles;
        DeviceBox.IsEnabled = !_busy;
        BrowserBox.IsEnabled = !_busy;
        OpenFileButton.IsEnabled = !_busy && !_loadingProfiles;
        PrintButton.IsEnabled = !_busy && !_loadingProfiles;
    }

    private void ShowWarning(string message) =>
        MessageBox.Show(this, message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
}
